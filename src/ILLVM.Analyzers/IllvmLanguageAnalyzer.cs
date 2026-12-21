using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace ILLVM.Analyzers;

/// <summary>
/// ILLVM 实时 Roslyn 代码分析器：
/// 在 Visual Studio 编辑器中实时拦截 ILLVM 明确禁止的语法（值类型装箱、运行时反射 typeof、dynamic、捕获外部变量的闭包），
/// 无需等到后端编译阶段即可看到红线提示。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IllvmLanguageAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor NoBoxingRule = new(
        id: "ILLVM002",
        title: "禁止值类型装箱",
        messageFormat: "ILLVM 禁止值类型 '{0}' 装箱为 '{1}'（无 GC 策略）",
        category: "ILLVM",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoReflectionRule = new(
        id: "ILLVM004",
        title: "禁止运行时反射",
        messageFormat: "ILLVM 已禁用运行时反射（'{0}'）",
        category: "ILLVM",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoDynamicRule = new(
        id: "ILLVM005",
        title: "禁止 dynamic 动态绑定",
        messageFormat: "ILLVM 静态 AOT 编译不支持 'dynamic' 动态类型",
        category: "ILLVM",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NoCapturingClosureRule = new(
        id: "ILLVM006",
        title: "禁止捕获外部变量的闭包",
        messageFormat: "ILLVM 禁止 Lambda/匿名方法捕获外部变量 '{0}'（无隐式 DisplayClass 堆分配）；请改用 static Lambda 或显式实例方法",
        category: "ILLVM",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(NoBoxingRule, NoReflectionRule, NoDynamicRule, NoCapturingClosureRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
        context.RegisterSyntaxNodeAction(AnalyzeTypeOf, SyntaxKind.TypeOfExpression);
        context.RegisterSyntaxNodeAction(AnalyzeIdentifierForDynamic, SyntaxKind.IdentifierName);
        context.RegisterSyntaxNodeAction(AnalyzeLambda,
            SyntaxKind.SimpleLambdaExpression,
            SyntaxKind.ParenthesizedLambdaExpression,
            SyntaxKind.AnonymousMethodExpression);
    }

    private static void AnalyzeConversion(OperationAnalysisContext context)
    {
        var conv = (IConversionOperation)context.Operation;
        var fromType = conv.Operand.Type;
        var toType = conv.Type;
        if (fromType == null || toType == null) return;
        if (fromType.TypeKind == TypeKind.Error || toType.TypeKind == TypeKind.Error) return;
        if (toType.TypeKind == TypeKind.Pointer || toType.TypeKind == TypeKind.FunctionPointer) return;

        // 值类型转 object / ValueType / 非泛型接口 -> 隐式装箱
        if (fromType.IsValueType && !toType.IsValueType && toType.TypeKind != TypeKind.TypeParameter)
        {
            // 允许 Nullable<T> 内部的无装箱情况，其余全部拦截
            context.ReportDiagnostic(Diagnostic.Create(
                NoBoxingRule,
                conv.Syntax.GetLocation(),
                fromType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                toType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
        }
    }

    private static void AnalyzeTypeOf(SyntaxNodeAnalysisContext context)
    {
        var node = (TypeOfExpressionSyntax)context.Node;
        context.ReportDiagnostic(Diagnostic.Create(
            NoReflectionRule,
            node.GetLocation(),
            node.ToString()));
    }

    private static void AnalyzeIdentifierForDynamic(SyntaxNodeAnalysisContext context)
    {
        var id = (IdentifierNameSyntax)context.Node;
        if (id.Identifier.Text != "dynamic") return;
        var typeInfo = context.SemanticModel.GetTypeInfo(id, context.CancellationToken);
        if (typeInfo.Type?.TypeKind == TypeKind.Dynamic)
        {
            context.ReportDiagnostic(Diagnostic.Create(NoDynamicRule, id.GetLocation()));
        }
    }

    private static void AnalyzeLambda(SyntaxNodeAnalysisContext context)
    {
        var dataFlow = context.SemanticModel.AnalyzeDataFlow(context.Node);
        if (dataFlow == null || !dataFlow.Succeeded) return;

        foreach (var captured in dataFlow.CapturedInside)
        {
            if (captured is ILocalSymbol or IParameterSymbol)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    NoCapturingClosureRule,
                    context.Node.GetLocation(),
                    captured.Name));
                return;
            }
        }
    }
}
