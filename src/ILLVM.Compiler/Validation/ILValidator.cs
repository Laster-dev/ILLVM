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
    public static List<Diagnostic> Validate(IEnumerable<SpecializedMethod> methods, bool forbidBoxing = false)
    {
        var diagnostics = new List<Diagnostic>();

        foreach (var spec in methods)
        {
            var method = spec.Definition;
            if (!method.HasBody) continue;

            // ExceptionHandlerType.Filter ('catch ... when') is natively lowered via TLS EH dispatch + endfilter.

            foreach (var instr in method.Body.Instructions)
            {
                switch (instr.OpCode.Code)
                {
                    case Code.Box:
                    case Code.Unbox:
                    case Code.Unbox_Any:
                        if (!forbidBoxing)
                            break;
                        // 在泛型方法里对引用类型实参（where T : class）生成的 box/unbox.any 在 ECMA-335 中是零开销空操作
                        if (instr.Operand is TypeReference tr && !spec.Context.Substitute(tr).IsValueType)
                            break;
                        // Roslyn 对 ref T 泛型接口调用生成的零装箱类型探测习语：box T; brtrue/brfalse（编译期常量折叠为非空）
                        if (instr.OpCode.Code == Code.Box &&
                            instr.Operand is GenericParameter &&
                            instr.Next?.OpCode.Code is Code.Brtrue or Code.Brtrue_S or Code.Brfalse or Code.Brfalse_S)
                            break;
                        // RyuJIT 风格零装箱 Enum.HasFlag 习语：box TEnum; constrained. TEnum; callvirt Enum::HasFlag
                        if (IsZeroBoxEnumHasFlag(instr))
                            break;
                        diagnostics.Add(CreateDiag(
                            method, instr, "ILLVM002",
                            $"Boxing/unboxing ('{instr.OpCode.Name}') is forbidden under --no-boxing [in '{method.FullName}', type '{(instr.Operand as TypeReference)?.FullName}']."));
                        break;

                    case Code.Ldtoken:
                        if (instr.Operand is TypeReference)
                            break; // 第一层闭世界静态 Type 标识（typeof(T)，按需零开销）
                        if (instr.Operand is FieldReference fr && fr.Resolve() is { HasFieldRVA: true })
                            break; // 编译期静态只读数据段（InitializeArray / RuntimeHelpers.CreateSpan<T>）
                        diagnostics.Add(CreateDiag(
                            method, instr, "ILLVM004",
                            $"Runtime reflection / metadata token ('ldtoken') for non-type member is forbidden in ILLVM."));
                        break;
                }
            }
        }

        // ARC 强引用循环静态检测：仅发出 ILLVM010 警告，不中断原生 AOT 编译
        foreach (var warning in ValidateArcCycles(methods))
            Console.Error.WriteLine(warning.ToString());

        return diagnostics;
    }

    /// <summary>
    /// 识别 Roslyn 对 enum.HasFlag(flag) 生成的零装箱模式：
    /// 1) box TEnum; constrained. TEnum; callvirt Enum::HasFlag（地址化接收者）
    /// 2) box TEnum; call/callvirt Enum::HasFlag（非受限调用的 rhs 实参）
    /// 3) box TEnum; &lt;单指令压栈&gt;; box TEnum; call/callvirt Enum::HasFlag（非受限调用的 lhs 接收者）
    /// </summary>
    internal static bool IsZeroBoxEnumHasFlag(Instruction instr)
    {
        if (instr.OpCode.Code != Code.Box || instr.Operand is not TypeReference boxType)
            return false;
        var next = instr.Next;
        if (next == null)
            return false;

        // 模式 1：box TEnum; constrained. TEnum; callvirt Enum::HasFlag
        if (next.OpCode.Code == Code.Constrained)
            return IsEnumHasFlagCall(next.Next);

        // 模式 2：box TEnum; call/callvirt Enum::HasFlag（rhs 参数）
        if (IsEnumHasFlagCall(next))
            return true;

        // 模式 3：box TEnum; <simple 0-pop 1-push>; box TEnum; call/callvirt Enum::HasFlag（lhs 接收者）
        if (IsSimpleZeroPopPush(next) &&
            next.Next?.OpCode.Code == Code.Box &&
            next.Next.Operand is TypeReference rhsBoxType &&
            rhsBoxType.FullName == boxType.FullName &&
            IsEnumHasFlagCall(next.Next.Next))
        {
            return true;
        }

        return false;
    }

    internal static bool IsEnumHasFlagCall(Instruction? instr) =>
        instr?.OpCode.Code is Code.Call or Code.Callvirt &&
        instr.Operand is MethodReference mr &&
        mr.Name == "HasFlag" &&
        mr.DeclaringType.FullName == "System.Enum";

    private static bool IsSimpleZeroPopPush(Instruction instr) =>
        instr.OpCode.Code is
            Code.Ldc_I4_M1 or Code.Ldc_I4_0 or Code.Ldc_I4_1 or Code.Ldc_I4_2 or
            Code.Ldc_I4_3 or Code.Ldc_I4_4 or Code.Ldc_I4_5 or Code.Ldc_I4_6 or
            Code.Ldc_I4_7 or Code.Ldc_I4_8 or Code.Ldc_I4_S or Code.Ldc_I4 or Code.Ldc_I8 or
            Code.Ldloc_0 or Code.Ldloc_1 or Code.Ldloc_2 or Code.Ldloc_3 or Code.Ldloc_S or Code.Ldloc or
            Code.Ldarg_0 or Code.Ldarg_1 or Code.Ldarg_2 or Code.Ldarg_3 or Code.Ldarg_S or Code.Ldarg or
            Code.Ldsfld;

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
