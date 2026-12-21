using ILLVM.Compiler.Analysis;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Validation;

/// <summary>编译诊断级别。</summary>
public enum DiagnosticSeverity
{
    Error,
    Warning
}

/// <summary>
/// 编译诊断信息，格式化为 Visual Studio 错误列表可识别的 "file(line,col): error|warning CODE: message"。
/// </summary>
public sealed record Diagnostic(
    string Code,
    string Message,
    string? FilePath = null,
    int Line = 0,
    int Column = 0,
    DiagnosticSeverity Severity = DiagnosticSeverity.Error)
{
    public override string ToString()
    {
        var level = Severity == DiagnosticSeverity.Warning ? "warning" : "error";
        if (!string.IsNullOrEmpty(FilePath))
            return $"{FilePath}({Line},{Column}): {level} {Code}: {Message}";
        return $"{level} {Code}: {Message}";
    }
}

/// <summary>
/// IL 合法性静态校验器：在代码生成前拦截 ILLVM 明确放弃的特性（异常处理、值类型装箱拆箱、运行时反射等）。
/// </summary>
public static class ILValidator
{
    /// <summary>扫描所有可达的特化方法，返回违反 ILLVM 约束的诊断列表。</summary>
    public static List<Diagnostic> Validate(IEnumerable<SpecializedMethod> methods)
    {
        var diagnostics = new List<Diagnostic>();

        foreach (var spec in methods)
        {
            var method = spec.Definition;
            if (!method.HasBody) continue;

            if (method.Body.HasExceptionHandlers)
            {
                foreach (var eh in method.Body.ExceptionHandlers)
                {
                    if (eh.HandlerType == ExceptionHandlerType.Filter)
                    {
                        diagnostics.Add(CreateDiag(
                            method,
                            eh.FilterStart,
                            "ILLVM001",
                            $"Exception filters ('catch ... when') in '{method.FullName}' are not supported yet in ILLVM."));
                    }
                }
            }

            foreach (var instr in method.Body.Instructions)
            {
                switch (instr.OpCode.Code)
                {
                    case Code.Box:
                    case Code.Unbox:
                    case Code.Unbox_Any:
                        // 在泛型方法里对引用类型实参（where T : class）生成的 box/unbox.any 在 ECMA-335 中是零开销空操作
                        if (instr.Operand is TypeReference tr && !spec.Context.Substitute(tr).IsValueType)
                            break;
                        // Roslyn 对 ref T 泛型接口调用生成的零装箱类型探测习语：box T; brtrue/brfalse（编译期常量折叠为非空）
                        if (instr.OpCode.Code == Code.Box &&
                            instr.Operand is GenericParameter &&
                            instr.Next?.OpCode.Code is Code.Brtrue or Code.Brtrue_S or Code.Brfalse or Code.Brfalse_S)
                            break;
                        diagnostics.Add(CreateDiag(
                            method, instr, "ILLVM002",
                            $"Boxing/unboxing ('{instr.OpCode.Name}') is forbidden in ILLVM (no-GC policy) [in '{method.FullName}', type '{(instr.Operand as TypeReference)?.FullName}']."));
                        break;

                    case Code.Ldtoken:
                        diagnostics.Add(CreateDiag(
                            method, instr, "ILLVM004",
                            $"Runtime reflection / metadata token ('ldtoken') is forbidden in ILLVM."));
                        break;
                }
            }
        }

        // ARC 强引用循环静态检测：仅发出 ILLVM010 警告，不中断原生 AOT 编译
        foreach (var warning in ValidateArcCycles(methods))
            Console.Error.WriteLine(warning.ToString());

        return diagnostics;
    }

    /// <summary>扫描可达类型图，返回所有潜在 ARC 强引用循环的 ILLVM010 警告诊断列表。</summary>
    public static List<Diagnostic> ValidateArcCycles(IEnumerable<SpecializedMethod> methods) =>
        ArcCycleDetector.DetectCycles(methods);

    private static Diagnostic CreateDiag(MethodDefinition method, Instruction? instr, string code, string message)
    {
        if (instr != null && method.DebugInformation.HasSequencePoints)
        {
            var sp = method.DebugInformation.GetSequencePoint(instr);
            if (sp == null)
            {
                // Find nearest preceding sequence point
                foreach (var candidate in method.DebugInformation.SequencePoints)
                {
                    if (candidate.Offset <= instr.Offset && !candidate.IsHidden)
                        sp = candidate;
                }
            }
            if (sp != null && !sp.IsHidden)
            {
                return new Diagnostic(code, message, sp.Document.Url, sp.StartLine, sp.StartColumn);
            }
        }
        return new Diagnostic(code, message);
    }
}
