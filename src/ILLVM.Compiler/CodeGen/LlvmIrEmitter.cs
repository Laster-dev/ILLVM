using System.Text;
using ILLVM.Compiler.Analysis;
using ILLVM.Compiler.Toolchain;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// 单个可独立编译的 LLVM IR 翻译单元分片（用于多核并行 clang -c 与 ThinLTO 后端并行代码生成）。
/// </summary>
public sealed record LlvmIrShard(string Name, string Content);

/// <summary>
/// LLVM IR 模块代码生成输出：
/// - 单 TU 模式（小模块或开启 CodeView 调试信息时）：<see cref="FullIr"/> 非空，<see cref="Shards"/> 为空。
/// - 多 TU 分片模式（大模块 Release 构建）：<see cref="Shards"/> 含确定性拆分后的翻译单元；
///   <see cref="FullIr"/> 仅在调用方显式要求写出完整 .ll 文件时按需构建。
/// </summary>
public sealed class LlvmIrModuleOutput
{
    public string? FullIr { get; }
    public IReadOnlyList<LlvmIrShard> Shards { get; }
    public int FunctionCount { get; }
    public bool IsSharded => Shards.Count > 1;

    private readonly Func<string>? _fullIrFactory;

    public LlvmIrModuleOutput(string fullIr, int functionCount)
    {
        FullIr = fullIr;
        Shards = [];
        FunctionCount = functionCount;
    }

    public LlvmIrModuleOutput(IReadOnlyList<LlvmIrShard> shards, int functionCount, Func<string> fullIrFactory)
    {
        Shards = shards;
        FunctionCount = functionCount;
        _fullIrFactory = fullIrFactory;
    }

    public string GetOrBuildFullIr() => FullIr ?? _fullIrFactory!();
}

/// <summary>
/// LLVM IR 模块代码生成总协调器：
/// 串联 IrModuleContext（类型/VTable/全局/析构/接口分发）、MethodCompiler（方法体与 ARC）
/// 以及 DebugInfoEmitter（CodeView 调试元数据），输出完整可编译的 .ll 模块或确定性多 TU 分片。
/// </summary>
public sealed class LlvmIrEmitter
{
    /// <summary>启用多 TU 并行编译的函数数量阈值。</summary>
    public const int DefaultShardFunctionThreshold = 256;

    private readonly bool _emitDebugInfo;
    private readonly string _optLevel;
    private readonly bool _debugArc;
    private readonly TargetPlatform _target;

    public LlvmIrEmitter(
        bool emitDebugInfo = false,
        string optLevel = "-O2",
        bool debugArc = true,
        TargetPlatform? target = null)
    {
        _emitDebugInfo = emitDebugInfo;
        _optLevel = optLevel;
        _debugArc = debugArc;
        _target = target ?? TargetPlatform.Default;
    }

    public string Emit(ReachabilityResult reachability)
    {
        var mod = BuildModuleContext(reachability);
        return BuildMonolithicIr(mod, ApplyPreserveMostCalls(mod.Funcs), ApplyPreserveMostCalls(mod.HelperFuncs), _target.LlvmTriple);
    }

    /// <summary>
    /// 生成 LLVM IR；当函数数量达到阈值且未启用 CodeView 调试信息时，
    /// 按符号 FNV-1a 哈希确定性拆分为多个独立翻译单元以启用多核并行编译与 ThinLTO 后端并行代码生成。
    /// </summary>
    public LlvmIrModuleOutput EmitModule(ReachabilityResult reachability, bool includeFullIr = false)
    {
        var mod = BuildModuleContext(reachability);
        string funcsIr = ApplyPreserveMostCalls(mod.Funcs);
        string helpersIr = ApplyPreserveMostCalls(mod.HelperFuncs);

        if (_emitDebugInfo)
        {
            string fullIr = BuildMonolithicIr(mod, funcsIr, helpersIr, _target.LlvmTriple);
            return new LlvmIrModuleOutput(fullIr, CountFunctionDefinitions(funcsIr) + CountFunctionDefinitions(helpersIr));
        }

        var functions = ParseFunctionBlocks(funcsIr, sourceId: 0);
        if (helpersIr.Length > 0)
            functions.AddRange(ParseFunctionBlocks(helpersIr, sourceId: 1));

        if (functions.Count < DefaultShardFunctionThreshold)
        {
            string fullIr = BuildMonolithicIr(mod, funcsIr, helpersIr, _target.LlvmTriple);
            return new LlvmIrModuleOutput(fullIr, functions.Count);
        }

        var shards = BuildDeterministicShards(mod, funcsIr, helpersIr, functions, _target.LlvmTriple);
        string? eagerFullIr = includeFullIr ? BuildMonolithicIr(mod, funcsIr, helpersIr, _target.LlvmTriple) : null;
        if (eagerFullIr != null)
            return new LlvmIrModuleOutput(shards, functions.Count, () => eagerFullIr);

        return new LlvmIrModuleOutput(shards, functions.Count, () => BuildMonolithicIr(mod, funcsIr, helpersIr, _target.LlvmTriple));
    }

    private IrModuleContext BuildModuleContext(ReachabilityResult reachability)
    {
        var delegateTargets = GenericCanonAnalyzer.CollectDelegateTargets(reachability);
        var mod = new IrModuleContext(_emitDebugInfo)
        {
            EmitTypeNames = reachability.NeedsTypeNames,
            IsX86_64 = _target.LlvmTriple.StartsWith("x86_64", StringComparison.OrdinalIgnoreCase),
            EmbeddedResources = reachability.EmbeddedResources,
            ReachableMethodKeys = reachability.ReachableMethodKeys,
            ConstructedTypeKeys = reachability.ConstructedTypeKeys,
            DelegateTargetSymbols = delegateTargets,
            FeatureSwitches = reachability.FeatureSwitches,
            HelperFnAttrs = _optLevel switch
            {
                "-Oz" => "minsize optsize nounwind",
                "-Os" => "optsize nounwind",
                _ => "nounwind"
            }
        };
        mod.Types.CalledVirtualSignatureKeys = reachability.CalledVirtualSignatureKeys;

        // 1. 计算所有可达特化类型的内存布局与 VTable
        foreach (var specType in reachability.ReachableTypes)
            mod.Types.GetOrCreateLayout(specType);

        // 1.5 闭世界分层所有权分析（CWSO: Layer 1 Acyclic / Layer 2 Dominated Back-Edge / Layer 3 SCC Group-RC）
        var ownership = OwnershipAnalyzer.Analyze(reachability, mod.Types);
        mod.Ownership = ownership;
        Console.WriteLine($"[ILLVM CWSO] Layer1(Acyclic)={ownership.AcyclicTypeCount}, Layer2(AutoWeakenedEdges)={ownership.WeakenedEdgeCount}, Layer3(GroupRC)={ownership.GroupRcTypeCount}");

        // 1.6 闭世界引用类型泛型 __Canon 代码共享分析
        mod.CanonMethodRedirects = GenericCanonAnalyzer.Analyze(reachability, delegateTargets, ownership);
        mod.CanonTargetSymbols = mod.CanonMethodRedirects != null
            ? new HashSet<string>(mod.CanonMethodRedirects.Values, StringComparer.Ordinal)
            : null;

        // 2. 生成类型定义、VTable 全局常量与静态字段
        mod.EmitTypeDefinitions();
        mod.EmitVTableGlobals();
        mod.RegisterBoxedValueTypes(reachability.BoxedValueTypes);
        mod.EmitStaticFields(reachability.StaticFields);

        // 3. 声明运行时函数与外部 P/Invoke 函数
        mod.EmitRuntimeDeclarations();
        foreach (var pinvoke in reachability.PInvokeMethods)
            mod.EmitPInvokeDeclaration(pinvoke);

        // 4. 自动生成每个 class 的 ARC 析构函数与闭世界接口分发桩
        foreach (var layout in mod.Types.OrderedLayouts)
            if (!layout.IsValueType && !layout.Type.IsInterface && !layout.Type.IsAbstract && !TypeLayoutEngine.IsDelegateType(layout.Type))
                mod.EmitClassDestructor(layout);

        foreach (var ifaceCall in reachability.InterfaceCalls)
            mod.EmitInterfaceDispatchThunk(ifaceCall);

        mod.RegisterStaticConstructors(reachability.StaticConstructors);

        // 4.5 闭世界过程间逃逸分析与 NoThrow 静态分析
        var escapeAnalysis = EscapeAnalyzer.Analyze(reachability, mod.Types);
        var noThrowMethods = NoThrowAnalyzer.Analyze(reachability);

        // 5. 编译所有可达的特化托管方法（跳过已合并到 __Canon 规范代表的重复泛型方法）
        var methodCompiler = new MethodCompiler(mod, escapeAnalysis, noThrowMethods, _optLevel, ownership);
        foreach (var method in reachability.ManagedMethods)
        {
            if (mod.CanonMethodRedirects != null &&
                mod.CanonMethodRedirects.ContainsKey(LlvmTypeMapper.MangleMethodName(method)))
                continue;
            methodCompiler.EmitMethod(method);
        }

        // 6. 生成原生入口包装函数 @illvm_user_main 与按需类型辅助函数
        mod.EmitNativeMain(reachability.EntryPoint, reachability.StaticConstructors, reachability.StaticFields, releaseStaticsOnExit: _debugArc, moduleInitializers: reachability.ModuleInitializers);
        mod.FinalizeTypeHelpers(reachability);
        mod.EmitMemberwiseCloneSupport();

        return mod;
    }

    private static string BuildMonolithicIr(IrModuleContext mod, string funcsIr, string helpersIr, string targetTriple)
    {
        var sb = new StringBuilder(mod.TypeDefs.Length + mod.Globals.Length + mod.Decls.Length + funcsIr.Length + helpersIr.Length + 512);
        sb.AppendLine("; Generated by ILLVM Compiler (Atomic ARC + Zero-CRT)");
        sb.Append("target triple = \"");
        sb.Append(targetTriple);
        sb.AppendLine("\"");
        sb.AppendLine();

        sb.AppendLine("; === Type Definitions ===");
        sb.Append(mod.TypeDefs);
        sb.AppendLine();

        if (mod.Globals.Length > 0)
        {
            sb.AppendLine("; === Globals, VTables & Immortal String Literals ===");
            sb.Append(mod.Globals);
            sb.AppendLine();
        }

        sb.AppendLine("; === External Declarations ===");
        sb.Append(mod.Decls);
        sb.AppendLine();

        sb.AppendLine("; === Functions ===");
        sb.Append(funcsIr);
        if (helpersIr.Length > 0)
        {
            sb.AppendLine("; === Static Subtype Helpers ===");
            sb.Append(helpersIr);
        }

        mod.EmitAttributeGroups(sb);
        mod.DebugInfo.EmitModuleFooter(sb);
        return sb.ToString();
    }

    private static IReadOnlyList<LlvmIrShard> BuildDeterministicShards(
        IrModuleContext mod,
        string funcsIr,
        string helpersIr,
        List<IrFunctionBlock> functions,
        string targetTriple)
    {
        // 确定性分片数仅取决于函数数量（与构建机 CPU 核数无关，保证输出字节级可重现）
        int shardCount = functions.Count switch
        {
            >= 2048 => 16,
            >= 1024 => 8,
            _ => 4
        };

        string[] sources = [funcsIr, helpersIr];
        var globalsText = mod.Globals.ToString();
        var globalBlocks = ParseGlobalBlocks(globalsText);
        var globalBySymbol = new Dictionary<string, IrGlobalBlock>(globalBlocks.Count, StringComparer.Ordinal);
        foreach (var g in globalBlocks)
            globalBySymbol[g.Symbol] = g;

        var funcBySymbol = new Dictionary<string, IrFunctionBlock>(functions.Count, StringComparer.Ordinal);
        var funcShard = new Dictionary<string, int>(functions.Count, StringComparer.Ordinal);
        var buckets = new List<IrFunctionBlock>[shardCount];
        for (int i = 0; i < shardCount; i++)
            buckets[i] = [];

        foreach (var fn in functions)
        {
            int shardIdx = GetDeterministicShardIndex(fn.Symbol, shardCount);
            buckets[shardIdx].Add(fn);
            funcBySymbol[fn.Symbol] = fn;
            funcShard[fn.Symbol] = shardIdx;
        }

        // 统计跨 TU 引用的全局与函数符号：仅将真正被其他分片引用的 internal/private 符号提升为 external 链接
        var globalsRefs = new HashSet<string>(StringComparer.Ordinal);
        CollectSymbolReferences(globalsText, globalsRefs);

        // 仅追踪已定义的用户函数/全局符号，避免为 LLVM 内置/运行时符号分配重复字符串；并行扫描各分片
        var globalLookup = globalBySymbol.GetAlternateLookup<ReadOnlySpan<char>>();
        var funcLookup = funcShard.GetAlternateLookup<ReadOnlySpan<char>>();

        var shardGlobalRefs = new List<string>[shardCount];
        var shardFuncRefs = new List<string>[shardCount];

        Parallel.For(0, shardCount, i =>
        {
            var bucket = buckets[i];
            if (bucket.Count == 0)
            {
                shardGlobalRefs[i] = [];
                shardFuncRefs[i] = [];
                return;
            }

            var extGlobalsSet = new HashSet<string>(StringComparer.Ordinal);
            var extFuncsSet = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fn in bucket)
            {
                var fnSpan = sources[fn.SourceId].AsSpan(fn.Start, fn.Length);
                CollectCrossShardReferences(
                    fnSpan,
                    i,
                    globalLookup,
                    funcLookup,
                    extGlobalsSet,
                    extFuncsSet);
            }

            var extGlobals = extGlobalsSet.Count > 0 ? new List<string>(extGlobalsSet) : [];
            var extFuncs = extFuncsSet.Count > 0 ? new List<string>(extFuncsSet) : [];
            extGlobals.Sort(StringComparer.Ordinal);
            extFuncs.Sort(StringComparer.Ordinal);
            shardGlobalRefs[i] = extGlobals;
            shardFuncRefs[i] = extFuncs;
        });

        var crossShardGlobals = new HashSet<string>(StringComparer.Ordinal);
        var crossShardFuncs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sym in globalsRefs)
        {
            if (funcBySymbol.ContainsKey(sym))
                crossShardFuncs.Add(sym);
        }
        for (int i = 0; i < shardCount; i++)
        {
            foreach (var sym in shardGlobalRefs[i])
                crossShardGlobals.Add(sym);
            foreach (var sym in shardFuncRefs[i])
                crossShardFuncs.Add(sym);
        }

        var typeDefs = mod.TypeDefs.ToString();
        var decls = mod.Decls.ToString();
        var funcShards = new LlvmIrShard?[shardCount];

        // 并行拼装各函数分片文本
        Parallel.For(0, shardCount, i =>
        {
            var bucket = buckets[i];
            if (bucket.Count == 0)
                return;

            int estimatedLen = typeDefs.Length + decls.Length + 4096;
            foreach (var fn in bucket)
                estimatedLen += fn.Length;

            var fsb = new StringBuilder(estimatedLen);
            string shardName = $"shard_{i:D2}";
            AppendShardHeader(fsb, shardName, typeDefs, decls, targetTriple);

            if (shardGlobalRefs[i].Count > 0)
            {
                fsb.AppendLine("; === Cross-TU Global Declarations ===");
                foreach (var sym in shardGlobalRefs[i])
                    fsb.AppendLine(globalBySymbol[sym].DeclareLine);
                fsb.AppendLine();
            }

            if (shardFuncRefs[i].Count > 0)
            {
                fsb.AppendLine("; === Cross-TU Function Declarations ===");
                foreach (var sym in shardFuncRefs[i])
                    fsb.AppendLine(funcBySymbol[sym].DeclareLine);
                fsb.AppendLine();
            }

            fsb.AppendLine("; === Functions ===");
            foreach (var fn in bucket)
            {
                var fnSpan = sources[fn.SourceId].AsSpan(fn.Start, fn.Length);
                if (fn.IsInternal && crossShardFuncs.Contains(fn.Symbol))
                {
                    fsb.Append("define ");
                    fsb.Append(fnSpan[fn.LinkageEndIndex..]);
                }
                else
                {
                    fsb.Append(fnSpan);
                }
            }

            mod.EmitAttributeGroups(fsb);
            funcShards[i] = new LlvmIrShard(shardName, fsb.ToString());
        });

        var shards = new List<LlvmIrShard>(shardCount + 1);

        // 分片 0: 全局常量、VTable、静态字段与常驻字符串池
        if (globalBlocks.Count > 0)
        {
            var gsb = new StringBuilder(typeDefs.Length + decls.Length + globalsText.Length + 4096);
            AppendShardHeader(gsb, "globals", typeDefs, decls, targetTriple);
            gsb.AppendLine("; === Globals, VTables & Immortal String Literals ===");
            foreach (var g in globalBlocks)
            {
                if (!g.IsExternal && crossShardGlobals.Contains(g.Symbol) && g.ExportedLine != null)
                    gsb.AppendLine(g.ExportedLine);
                else
                    gsb.AppendLine(g.OriginalLine);
            }
            gsb.AppendLine();

            var gExtFuncs = new List<string>();
            foreach (var sym in globalsRefs)
            {
                if (funcBySymbol.ContainsKey(sym))
                    gExtFuncs.Add(sym);
            }
            if (gExtFuncs.Count > 0)
            {
                gExtFuncs.Sort(StringComparer.Ordinal);
                gsb.AppendLine("; === Cross-TU Function Declarations ===");
                foreach (var sym in gExtFuncs)
                    gsb.AppendLine(funcBySymbol[sym].DeclareLine);
            }

            shards.Add(new LlvmIrShard("globals", gsb.ToString()));
        }

        for (int i = 0; i < shardCount; i++)
        {
            if (funcShards[i] is { } s)
                shards.Add(s);
        }

        return shards;
    }

    private static void AppendShardHeader(StringBuilder sb, string shardName, string typeDefs, string decls, string targetTriple)
    {
        sb.Append("; Generated by ILLVM Compiler (Atomic ARC + Zero-CRT, shard=");
        sb.Append(shardName);
        sb.AppendLine(")");
        sb.Append("source_filename = \"illvm_");
        sb.Append(shardName);
        sb.AppendLine(".ll\"");
        sb.Append("target triple = \"");
        sb.Append(targetTriple);
        sb.AppendLine("\"");
        sb.AppendLine();
        sb.AppendLine("; === Type Definitions ===");
        sb.Append(typeDefs);
        sb.AppendLine();
        sb.AppendLine("; === External Declarations ===");
        sb.Append(decls);
        sb.AppendLine();
    }

    private static int GetDeterministicShardIndex(string symbol, int shardCount)
    {
        // FNV-1a 32-bit：跨进程、跨平台完全确定
        uint hash = 2166136261u;
        foreach (char c in symbol)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return (int)(hash % (uint)shardCount);
    }

    private static int CountFunctionDefinitions(string ir)
    {
        int count = 0;
        var span = ir.AsSpan();
        int pos = 0;
        while (pos < span.Length)
        {
            int nl = span[pos..].IndexOf('\n');
            var line = nl >= 0 ? span.Slice(pos, nl) : span[pos..];
            if (line.StartsWith("define ", StringComparison.Ordinal))
                count++;
            if (nl < 0) break;
            pos += nl + 1;
        }
        return count;
    }

    private static List<IrFunctionBlock> ParseFunctionBlocks(string ir, int sourceId)
    {
        var list = new List<IrFunctionBlock>();
        var span = ir.AsSpan();
        int pos = 0;
        int len = span.Length;

        while (pos < len)
        {
            int nl = span[pos..].IndexOf('\n');
            int lineEnd = nl >= 0 ? pos + nl : len;
            var line = span.Slice(pos, lineEnd - pos);
            if (line.EndsWith('\r'))
                line = line[..^1];

            if (line.StartsWith("define ", StringComparison.Ordinal))
            {
                int fnStart = pos;
                int cur = nl >= 0 ? lineEnd + 1 : len;
                while (cur < len)
                {
                    int nextNl = span[cur..].IndexOf('\n');
                    int nextEnd = nextNl >= 0 ? cur + nextNl : len;
                    var bodyLine = span.Slice(cur, nextEnd - cur);
                    if (bodyLine.EndsWith('\r'))
                        bodyLine = bodyLine[..^1];
                    cur = nextNl >= 0 ? nextEnd + 1 : len;
                    if (bodyLine.Length == 1 && bodyLine[0] == '}')
                    {
                        // 吞掉函数之间紧跟的单个空行，保持输出整洁
                        if (cur < len && span[cur] == '\r') cur++;
                        if (cur < len && span[cur] == '\n') cur++;
                        break;
                    }
                }

                var headerLine = line;
                bool isInternal = false;
                int linkageEndIndex = "define ".Length;
                var afterDefine = headerLine["define ".Length..];
                if (afterDefine.StartsWith("internal ", StringComparison.Ordinal))
                {
                    isInternal = true;
                    linkageEndIndex += "internal ".Length;
                }
                else if (afterDefine.StartsWith("private ", StringComparison.Ordinal))
                {
                    isInternal = true;
                    linkageEndIndex += "private ".Length;
                }

                string symbol = ExtractDefinedSymbol(headerLine);
                string declareLine = BuildFunctionDeclareLine(headerLine[linkageEndIndex..]);
                list.Add(new IrFunctionBlock(symbol, declareLine, sourceId, fnStart, cur - fnStart, isInternal, linkageEndIndex));
                pos = cur;
            }
            else
            {
                pos = nl >= 0 ? lineEnd + 1 : len;
            }
        }

        return list;
    }

    private static string ExtractDefinedSymbol(ReadOnlySpan<char> defineHeader)
    {
        int atIdx = defineHeader.IndexOf('@');
        if (atIdx < 0)
            throw new InvalidOperationException($"Malformed LLVM IR define header: {defineHeader.ToString()}");
        return ReadSymbolToken(defineHeader, atIdx + 1, out _);
    }

    private static string BuildFunctionDeclareLine(ReadOnlySpan<char> headerAfterLinkage)
    {
        int atIdx = headerAfterLinkage.IndexOf('@');
        if (atIdx < 0)
            throw new InvalidOperationException($"Malformed LLVM IR define header: {headerAfterLinkage.ToString()}");

        int openParen = headerAfterLinkage[atIdx..].IndexOf('(');
        if (openParen < 0)
            throw new InvalidOperationException($"Missing parameter list in LLVM IR define header: {headerAfterLinkage.ToString()}");
        openParen += atIdx;

        int depth = 0;
        int closeParen = -1;
        for (int i = openParen; i < headerAfterLinkage.Length; i++)
        {
            char c = headerAfterLinkage[i];
            if (c == '(') depth++;
            else if (c == ')')
            {
                depth--;
                if (depth == 0)
                {
                    closeParen = i;
                    break;
                }
            }
        }

        if (closeParen < 0)
            throw new InvalidOperationException($"Unclosed parameter list in LLVM IR define header: {headerAfterLinkage.ToString()}");

        return string.Concat("declare ", headerAfterLinkage[..(closeParen + 1)]);
    }

    private static List<IrGlobalBlock> ParseGlobalBlocks(string globalsText)
    {
        var list = new List<IrGlobalBlock>();
        var span = globalsText.AsSpan();
        int pos = 0;
        int len = span.Length;

        while (pos < len)
        {
            int nl = span[pos..].IndexOf('\n');
            int lineEnd = nl >= 0 ? pos + nl : len;
            var line = span.Slice(pos, lineEnd - pos);
            if (line.EndsWith('\r'))
                line = line[..^1];
            pos = nl >= 0 ? lineEnd + 1 : len;

            if (line.IsEmpty || line[0] != '@')
                continue;

            string originalLine = line.ToString();
            string symbol = ReadSymbolToken(line, 1, out int afterSym);
            int eqIdx = line[afterSym..].IndexOf('=');
            if (eqIdx < 0)
                continue;

            int rhsStart = afterSym + eqIdx + 1;
            while (rhsStart < line.Length && line[rhsStart] == ' ')
                rhsStart++;

            var rhs = line[rhsStart..];
            if (rhs.StartsWith("external ", StringComparison.Ordinal))
            {
                list.Add(new IrGlobalBlock(symbol, originalLine, null, originalLine, IsExternal: true));
                continue;
            }

            // 跳过 linkage / unnamed_addr / thread_local，定位 constant 或 global 关键字
            int cursor = 0;
            int linkageRemoveStart = -1;
            int linkageRemoveEnd = -1;
            string? threadLocalToken = null;
            while (cursor < rhs.Length)
            {
                int sp = rhs[cursor..].IndexOf(' ');
                if (sp < 0) break;
                var tok = rhs.Slice(cursor, sp);
                if (tok.SequenceEqual("internal") || tok.SequenceEqual("private"))
                {
                    linkageRemoveStart = rhsStart + cursor;
                    linkageRemoveEnd = rhsStart + cursor + sp + 1;
                }
                else if (tok.SequenceEqual("thread_local") || tok.StartsWith("thread_local(", StringComparison.Ordinal))
                {
                    threadLocalToken = tok.ToString();
                }
                else if (tok.SequenceEqual("constant") || tok.SequenceEqual("global"))
                {
                    string kind = tok.ToString();
                    int typeStart = cursor + sp + 1;
                    while (typeStart < rhs.Length && rhs[typeStart] == ' ')
                        typeStart++;
                    string llvmType = ReadLlvmTypeToken(rhs[typeStart..]);
                    string tlPrefix = threadLocalToken != null ? $"{threadLocalToken} " : string.Empty;
                    string declareLine = $"@{symbol} = external {tlPrefix}{kind} {llvmType}";
                    string? exportedLine = linkageRemoveStart >= 0
                        ? string.Concat(line[..linkageRemoveStart], line[linkageRemoveEnd..])
                        : originalLine;
                    list.Add(new IrGlobalBlock(symbol, originalLine, exportedLine, declareLine, IsExternal: false));
                    break;
                }
                cursor += sp + 1;
                while (cursor < rhs.Length && rhs[cursor] == ' ')
                    cursor++;
            }
        }

        return list;
    }

    private static string ReadLlvmTypeToken(ReadOnlySpan<char> s)
    {
        int brace = 0, bracket = 0, angle = 0, paren = 0;
        for (int i = 0; i < s.Length; i++)
        {
            switch (s[i])
            {
                case '{': brace++; break;
                case '}': brace--; break;
                case '[': bracket++; break;
                case ']': bracket--; break;
                case '<': angle++; break;
                case '>': angle--; break;
                case '(': paren++; break;
                case ')': paren--; break;
                case ' ':
                case '\t':
                case ',':
                    if (brace == 0 && bracket == 0 && angle == 0 && paren == 0)
                        return s[..i].ToString();
                    break;
            }
        }
        return s.ToString();
    }

    private static void CollectCrossShardReferences(
        ReadOnlySpan<char> span,
        int currentShard,
        Dictionary<string, IrGlobalBlock>.AlternateLookup<ReadOnlySpan<char>> globalLookup,
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> funcLookup,
        HashSet<string> extGlobals,
        HashSet<string> extFuncs)
    {
        var extGlobalLookup = extGlobals.GetAlternateLookup<ReadOnlySpan<char>>();
        var extFuncLookup = extFuncs.GetAlternateLookup<ReadOnlySpan<char>>();
        int pos = 0;

        while (pos < span.Length)
        {
            int rel = span[pos..].IndexOf('@');
            if (rel < 0)
                break;
            int symStart = pos + rel + 1;
            if (symStart >= span.Length)
                break;
            char first = span[symStart];
            if (first == '"' || IsSymbolChar(first))
            {
                var symSpan = ReadSymbolSpan(span, symStart, out int nextPos);
                if (!symSpan.IsEmpty)
                {
                    if (globalLookup.TryGetValue(symSpan, out var gb))
                    {
                        if (!gb.IsExternal)
                            extGlobalLookup.Add(symSpan);
                    }
                    else if (funcLookup.TryGetValue(symSpan, out int ownerShard) && ownerShard != currentShard)
                    {
                        extFuncLookup.Add(symSpan);
                    }
                }
                pos = nextPos;
            }
            else
            {
                pos = symStart;
            }
        }
    }

    private static void CollectSymbolReferences(string text, HashSet<string> result)
    {
        var lookup = result.GetAlternateLookup<ReadOnlySpan<char>>();
        var span = text.AsSpan();
        int pos = 0;
        while (pos < span.Length)
        {
            int rel = span[pos..].IndexOf('@');
            if (rel < 0)
                break;
            int symStart = pos + rel + 1;
            if (symStart >= span.Length)
                break;
            char first = span[symStart];
            if (first == '"' || IsSymbolChar(first))
            {
                var symSpan = ReadSymbolSpan(span, symStart, out int nextPos);
                if (!symSpan.IsEmpty)
                    lookup.Add(symSpan);
                pos = nextPos;
            }
            else
            {
                pos = symStart;
            }
        }
    }

    private static ReadOnlySpan<char> ReadSymbolSpan(ReadOnlySpan<char> span, int start, out int end)
    {
        if (start < span.Length && span[start] == '"')
        {
            int i = start + 1;
            while (i < span.Length)
            {
                if (span[i] == '"' && span[i - 1] != '\\')
                {
                    end = i + 1;
                    return span[start..end];
                }
                i++;
            }
            end = span.Length;
            return span[start..];
        }

        int j = start;
        while (j < span.Length && IsSymbolChar(span[j]))
            j++;
        end = j;
        return span.Slice(start, j - start);
    }

    private static string ReadSymbolToken(ReadOnlySpan<char> span, int start, out int end)
        => ReadSymbolSpan(span, start, out end).ToString();

    private static bool IsSymbolChar(char c)
        => (c >= 'a' && c <= 'z') ||
           (c >= 'A' && c <= 'Z') ||
           (c >= '0' && c <= '9') ||
           c is '_' or '.' or '-' or '$';

    /// <summary>
    /// 单遍扫描重写高频 ARC/EH 调用为 preserve_mostcc，避免多次全量 string.Replace() 的重复内存分配。
    /// </summary>
    private static string ApplyPreserveMostCalls(StringBuilder src)
    {
        if (src.Length == 0)
            return string.Empty;

        string input = src.ToString();
        var span = input.AsSpan();
        StringBuilder? sb = null;
        int lastCopied = 0;
        int pos = 0;

        while (pos < span.Length)
        {
            int rel = span[pos..].IndexOf("call ", StringComparison.Ordinal);
            if (rel < 0)
                break;

            int idx = pos + rel;
            var tail = span[(idx + 5)..];
            bool match =
                tail.StartsWith("void @illvm_arc_retain(", StringComparison.Ordinal) ||
                tail.StartsWith("void @illvm_arc_release(", StringComparison.Ordinal) ||
                tail.StartsWith("void @illvm_arc_release_2(", StringComparison.Ordinal) ||
                tail.StartsWith("void @illvm_arc_release_3(", StringComparison.Ordinal) ||
                tail.StartsWith("void @illvm_arc_release_4(", StringComparison.Ordinal) ||
                tail.StartsWith("ptr @illvm_eh_peek()", StringComparison.Ordinal) ||
                tail.StartsWith("i1 @illvm_eh_has()", StringComparison.Ordinal);

            if (match)
            {
                sb ??= new StringBuilder(input.Length + input.Length / 16);
                sb.Append(span[lastCopied..idx]);
                sb.Append("call preserve_mostcc ");
                lastCopied = idx + 5;
            }

            pos = idx + 5;
        }

        if (sb == null)
            return input;

        sb.Append(span[lastCopied..]);
        return sb.ToString();
    }

    private readonly record struct IrFunctionBlock(
        string Symbol,
        string DeclareLine,
        int SourceId,
        int Start,
        int Length,
        bool IsInternal,
        int LinkageEndIndex);

    private readonly record struct IrGlobalBlock(
        string Symbol,
        string OriginalLine,
        string? ExportedLine,
        string DeclareLine,
        bool IsExternal);
}
