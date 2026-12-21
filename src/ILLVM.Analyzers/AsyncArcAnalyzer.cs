using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ILLVM.Analyzers;

/// <summary>
/// ILLVM011 异步 ARC 安全诊断分析器：
/// 检测被丢弃（既未 await、未赋值、也未传入 TaskScope/组合器）的火发即忘 Task/ValueTask 调用，
/// 防止无 GC 环境下孤儿异步任务或未观察异常悄然滞留。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncArcAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor UnobservedTaskRule = new(
        id: "ILLVM011",
        title: "未观察的异步任务（fire-and-forget）",
        messageFormat: "异步调用 '{0}' 返回的 '{1}' 未被 await、保存或纳入 TaskScope；在无 GC 的 ARC 运行时下可能导致未观察异常或状态机生命周期脱离控制",
        category: "ILLVM.Async",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(UnobservedTaskRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeExpressionStatement, OperationKind.ExpressionStatement);
    }

    private static void AnalyzeExpressionStatement(OperationAnalysisContext context)
    {
        var stmt = (IExpressionStatementOperation)context.Operation;
        var expr = stmt.Operation;
        if (expr == null) return;

        // 显式丢弃 `_ = FooAsync();` 视为开发者有意忽略
        if (expr is ISimpleAssignmentOperation assign && assign.Target is IDiscardOperation)
            return;

        if (expr is IInvocationOperation inv && IsTaskLikeType(inv.Type))
        {
            // TaskScope.Track / TaskScope.Run 已纳入结构化作用域管理，不告警
            if (inv.TargetMethod.ContainingType?.Name == "TaskScope")
                return;

            context.ReportDiagnostic(Diagnostic.Create(
                UnobservedTaskRule,
                inv.Syntax.GetLocation(),
                inv.TargetMethod.Name,
                inv.Type!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    private static bool IsTaskLikeType(ITypeSymbol? type)
    {
        if (type == null) return false;
        var ns = type.ContainingNamespace?.ToDisplayString();
        if (ns != "System.Threading.Tasks") return false;
        return type.Name is "Task" or "ValueTask";
    }
}
