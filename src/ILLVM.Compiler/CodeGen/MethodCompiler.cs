using System.Globalization;
using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// 单个特化方法的 IL -> LLVM IR 编译器：
/// 负责基本块划分、工作表评估栈类型分析、ARC 全路径 retain/release 织入、
/// IL 指令翻译、零开销泛型内建方法展开与源码行号 !dbg 绑定。
/// </summary>
public sealed class MethodCompiler
{
    private readonly struct StackSlot : IEquatable<StackSlot>
    {
        public string LlvmType { get; }
        public bool IsArc { get; }
        public TypeReference? KnownTypeRef { get; }
        public bool IsBorrowed { get; }
        public int BorrowedLocalIndex { get; }
        public StackSlot(string llvmType, bool isArc, TypeReference? knownTypeRef = null, bool isBorrowed = false, int borrowedLocalIndex = -1)
        {
            LlvmType = llvmType;
            IsArc = isArc;
            KnownTypeRef = knownTypeRef;
            IsBorrowed = isBorrowed;
            BorrowedLocalIndex = borrowedLocalIndex;
        }
        public bool Equals(StackSlot other) => LlvmType == other.LlvmType && IsArc == other.IsArc;
        public override bool Equals(object? obj) => obj is StackSlot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(LlvmType, IsArc);
        public static bool operator ==(StackSlot a, StackSlot b) => a.Equals(b);
        public static bool operator !=(StackSlot a, StackSlot b) => !a.Equals(b);
    }

    private readonly IrModuleContext _mod;
    private readonly TypeLayoutEngine _types;
    private readonly StringBuilder _funcs;
    private readonly EscapeAnalysisResult? _escapeAnalysis;
    private readonly HashSet<string>? _noThrowMethods;
    private readonly OwnershipAnalysisResult? _ownership;
    private readonly string _optLevel;
    private int _nextTempId;
    private int _nextLabelId;
    private bool _needsEhUnwind;
    private readonly Dictionary<string, string> _ehDispBlocks = new(StringComparer.Ordinal);
    private readonly List<(string Label, int Offset, List<StackSlot> ActiveStack)> _ehDispBlockList = new();
    private bool _useSharedEpilogue;
    private bool _emittedSharedEpilogueJump;
    private bool _hasCatchHandlers;
    private bool _hasFinallyHandlers;
    private List<int> _savedEhHandlerIndices = new();
    private Dictionary<ExceptionHandler, List<(int LeaveId, int TargetOffset)>> _finallyLeaves = new();
    private Dictionary<int, TypeLayoutInfo> _stackNewobjSlots = new();
    private TypeReference? _constrainedType;
    private bool _isVolatile;
    private int? _unalignedAlign;
    private bool[] _borrowedArgs = [];
    private bool[] _argHasAlloca = [];
    private bool[] _addressTakenLocals = [];
    private Dictionary<int, List<StackSlot>>? _currentEntryStacks;
    private bool _currentMethodIsCtor;
    private readonly HashSet<string> _usedTargetFeatures = new(StringComparer.Ordinal);

    private bool ConsumeVolatile() { var v = _isVolatile; _isVolatile = false; return v; }
    private int? ConsumeUnaligned() { var a = _unalignedAlign; _unalignedAlign = null; return a; }

    public MethodCompiler(
        IrModuleContext moduleContext,
        EscapeAnalysisResult? escapeAnalysis = null,
        HashSet<string>? noThrowMethods = null,
        string optLevel = "-O2",
        OwnershipAnalysisResult? ownership = null)
    {
        _mod = moduleContext;
        _types = moduleContext.Types;
        _funcs = new StringBuilder(8192);
        _escapeAnalysis = escapeAnalysis;
        _noThrowMethods = noThrowMethods;
        _optLevel = optLevel;
        _ownership = ownership ?? moduleContext.Ownership;
    }

    public void EmitMethod(SpecializedMethod method)
    {
        _nextTempId = 0;
        _nextLabelId = 0;
        _needsEhUnwind = false;
        _ehDispBlocks.Clear();
        _ehDispBlockList.Clear();
        _useSharedEpilogue = false;
        _emittedSharedEpilogueJump = false;
        _constrainedType = null;
        _isVolatile = false;
        _unalignedAlign = null;
        _usedTargetFeatures.Clear();
        var def = method.Definition;
        _currentMethodIsCtor = def.IsConstructor;
        var ctx = method.Context;
        var fnName = LlvmTypeMapper.MangleMethodName(method);
        var concreteRetType = ctx.Substitute(def.ReturnType);
        var retType = _types.MapType(concreteRetType);

        var handlers = def.Body.HasExceptionHandlers ? def.Body.ExceptionHandlers.ToList() : new List<ExceptionHandler>();
        _hasCatchHandlers = handlers.Any(h => h.HandlerType is ExceptionHandlerType.Catch or ExceptionHandlerType.Filter);
        _hasFinallyHandlers = handlers.Any(h => h.HandlerType == ExceptionHandlerType.Finally);
        _savedEhHandlerIndices = new List<int>();
        for (int i = 0; i < handlers.Count; i++)
        {
            if (handlers[i].HandlerType is ExceptionHandlerType.Finally or ExceptionHandlerType.Fault or ExceptionHandlerType.Filter)
                _savedEhHandlerIndices.Add(i);
        }
        _finallyLeaves = CollectFinallyLeaveTargets(def.Body.Instructions, handlers);

        int totalArgs = IrModuleContext.GetTotalArgCount(def);
        var paramDefs = new List<string>(totalArgs);
        for (int i = 0; i < totalArgs; i++)
        {
            var (pt, _, _) = _mod.GetArgInfo(method, i);
            paramDefs.Add($"{pt} %arg.{i}");
        }

        var body = def.Body;
        var instructions = body.Instructions;

        // 若方法本身是被常量折叠的 [FeatureSwitchDefinition] / OperatingSystem.Is*() getter，直接发射常量返回体
        if (_mod.FeatureSwitches?.TryEvaluateConstantBoolCall(def) is bool foldedGetterVal)
        {
            _funcs.Clear();
            bool isExportedFolded = def.CustomAttributes.Any(a => a.AttributeType.Name == "UnmanagedCallersOnlyAttribute");
            if (!isExportedFolded)
                paramDefs.Add("ptr swifterror %eh.err");
            string linkageFolded = isExportedFolded ? "" : "internal ";
            bool canUnnamedFolded = !isExportedFolded && (_mod.DelegateTargetSymbols == null || !_mod.DelegateTargetSymbols.Contains(fnName));
            string unnamedFolded = canUnnamedFolded ? " unnamed_addr" : "";
            string fnAttrsFolded = _optLevel switch
            {
                "-Oz" => " minsize optsize nounwind",
                "-Os" => " optsize nounwind",
                _ => " nounwind"
            };
            _funcs.AppendLine($"define {linkageFolded}{retType} @{fnName}({string.Join(", ", paramDefs)}){unnamedFolded}{fnAttrsFolded} {{");
            _funcs.AppendLine("entry:");
            _funcs.AppendLine($"  ret {retType} {(foldedGetterVal ? 1 : 0)}");
            _funcs.AppendLine("}");
            _funcs.AppendLine();
            _mod.Funcs.Append(_funcs);
            return;
        }

        var reachableOffsets = _mod.FeatureSwitches?.ComputeReachableOffsets(def);

        // 1. 识别所有基本块入口偏移量（包含 try/catch/finally 边界）
        var leaders = CollectBasicBlockLeaders(instructions, handlers);

        // 2. 通过工作表算法分析每个可达指令的评估栈状态（与 ReachabilityAnalyzer 共享死分支剪枝结果）
        var entryStacks = AnalyzeStackTypes(method, handlers, reachableOffsets, out var usedStackSlots);
        _currentEntryStacks = entryStacks;
        if (_hasCatchHandlers)
            usedStackSlots.Add((0, new StackSlot("ptr", true)));

        // 3. 可选生成 CodeView 方法调试元数据
        int subprogramId = -1;
        int subprogramFileId = -1;
        int subprogramLine = 1;
        int entryDbgLoc = -1;
        if (_mod.DebugInfo.Enabled && def.DebugInformation.HasSequencePoints)
        {
            var firstSp = def.DebugInformation.SequencePoints.FirstOrDefault(sp => !sp.IsHidden);
            if (firstSp != null)
            {
                subprogramFileId = _mod.DebugInfo.GetOrCreateDIFile(firstSp.Document.Url);
                subprogramLine = firstSp.StartLine;
                subprogramId = _mod.DebugInfo.CreateDISubprogram(def.Name, fnName, subprogramFileId, subprogramLine);
                entryDbgLoc = _mod.DebugInfo.GetOrCreateDILocation(subprogramId, firstSp.StartLine, firstSp.StartColumn);
            }
        }

        var localNames = CollectLocalVariableNames(def);

        // 识别只读借用参数（方法体内无 starg/ldarga 写操作的参数：调用方保证其整个被调期间存活，免除入口 retain 与退出 release）
        // 以及未被取地址的局部变量（ldloca 未触及的 ARC 局部变量可按借用语义压入评估栈，在 stloc 覆写前再按需物化）
        var mutatedArgs = new bool[totalArgs];
        _addressTakenLocals = new bool[body.Variables.Count];
        foreach (var instr in instructions)
        {
            if (instr.OpCode.Code is Code.Starg or Code.Starg_S or Code.Ldarga or Code.Ldarga_S)
            {
                int aIdx = instr.Operand is ParameterDefinition pd
                    ? ResolveArgIndex(def, pd)
                    : Convert.ToInt32(instr.Operand);
                if (aIdx >= 0 && aIdx < totalArgs)
                    mutatedArgs[aIdx] = true;
            }
            else if (instr.OpCode.Code is Code.Ldloca or Code.Ldloca_S)
            {
                int lIdx = instr.Operand is VariableDefinition vd
                    ? vd.Index
                    : Convert.ToInt32(instr.Operand);
                if (lIdx >= 0 && lIdx < _addressTakenLocals.Length)
                    _addressTakenLocals[lIdx] = true;
            }
        }
        _borrowedArgs = new bool[totalArgs];
        _argHasAlloca = new bool[totalArgs];
        var borrowedArcArgNames = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < totalArgs; i++)
        {
            _borrowedArgs[i] = !mutatedArgs[i];
            if (_borrowedArgs[i])
            {
                var (_, isArcArg, _) = _mod.GetArgInfo(method, i);
                if (isArcArg) borrowedArcArgNames.Add($"%arg.{i}");
            }
        }

        _funcs.Clear();
        string dbgHeader = subprogramId >= 0 ? $" !dbg !{subprogramId}" : "";
        bool isExported = def.CustomAttributes.Any(a => a.AttributeType.Name == "UnmanagedCallersOnlyAttribute");
        if (!isExported)
            paramDefs.Add("ptr swifterror %eh.err");
        string linkage = isExported ? "" : "internal ";
        bool canUnnamedAddr = !isExported && (_mod.DelegateTargetSymbols == null || !_mod.DelegateTargetSymbols.Contains(fnName));
        string unnamedAddr = canUnnamedAddr ? " unnamed_addr" : "";
        string fnAttrs = _optLevel switch
        {
            "-Oz" => " minsize optsize nounwind",
            "-Os" => " optsize nounwind",
            _ => " nounwind"
        };
        _funcs.Append($"define {linkage}{retType} @{fnName}({string.Join(", ", paramDefs)}){unnamedAddr}{fnAttrs}");
        int fnAttrGroupInsertPos = _funcs.Length;
        _funcs.AppendLine($"{dbgHeader} {{");
        _funcs.AppendLine("entry:");
        if (isExported)
        {
            _funcs.AppendLine("  %eh.err = alloca swifterror ptr");
            _funcs.AppendLine("  store ptr null, ptr %eh.err");
        }
        int entryBlockStart = _funcs.Length;

        // 分配参数槽位（只读借用参数免除入口 retain/退出 release；Release 模式下非聚合借用参数更直接免除 %p.i alloca）
        for (int i = 0; i < totalArgs; i++)
        {
            var (pt, isArc, cecilType) = _mod.GetArgInfo(method, i);
            bool borrowed = _borrowedArgs[i];
            bool needsAlloca = !borrowed || subprogramId >= 0 || (LlvmTypeMapper.IsAggregate(pt) && HasStructArcFields(cecilType));
            _argHasAlloca[i] = needsAlloca;
            if (needsAlloca)
            {
                _funcs.AppendLine($"  %p.{i} = alloca {pt}");
                _funcs.AppendLine($"  store {pt} %arg.{i}, ptr %p.{i}");
            }
            if (!borrowed)
            {
                if (isArc)
                    _funcs.AppendLine($"  call void @illvm_arc_retain(ptr %arg.{i})");
                else if (LlvmTypeMapper.IsAggregate(pt) && HasStructArcFields(cecilType))
                    EmitRetainStructArcFields(cecilType, $"%p.{i}");
            }

            if (subprogramId >= 0)
            {
                string pName = (def.HasThis && i == 0) ? "this" : def.Parameters[def.HasThis ? i - 1 : i].Name;
                if (!string.IsNullOrEmpty(pName))
                {
                    int diTy = _mod.DebugInfo.GetOrCreateDIType(pt, LlvmTypeMapper.IsUnsigned(cecilType), cecilType.MetadataType == MetadataType.String);
                    int diVar = _mod.DebugInfo.CreateDILocalVariable(pName, subprogramId, subprogramFileId, subprogramLine, diTy, argIndex: i + 1);
                    _funcs.AppendLine($"  call void @llvm.dbg.declare(metadata ptr %p.{i}, metadata !{diVar}, metadata !DIExpression())");
                }
            }
        }

        // 分配局部变量槽位（零初始化）
        for (int i = 0; i < body.Variables.Count; i++)
        {
            var vt = ctx.Substitute(body.Variables[i].VariableType);
            var lt = _types.MapType(vt);
            _funcs.AppendLine($"  %l.{i} = alloca {lt}");
            _funcs.AppendLine($"  store {lt} {IrModuleContext.ZeroLiteral(lt)}, ptr %l.{i}");

            if (subprogramId >= 0 && localNames.TryGetValue(i, out var lName) && !string.IsNullOrEmpty(lName) && !lName.StartsWith('<'))
            {
                int diTy = _mod.DebugInfo.GetOrCreateDIType(lt, LlvmTypeMapper.IsUnsigned(vt), vt.MetadataType == MetadataType.String);
                int diVar = _mod.DebugInfo.CreateDILocalVariable(lName, subprogramId, subprogramFileId, subprogramLine, diTy);
                _funcs.AppendLine($"  call void @llvm.dbg.declare(metadata ptr %l.{i}, metadata !{diVar}, metadata !DIExpression())");
            }
        }

        if (_hasCatchHandlers)
        {
            _funcs.AppendLine("  %eh.caught = alloca ptr");
            _funcs.AppendLine("  store ptr null, ptr %eh.caught");
        }
        if (_hasFinallyHandlers)
        {
            _funcs.AppendLine("  %eh.leave_target = alloca i32");
            _funcs.AppendLine("  store i32 0, ptr %eh.leave_target");
        }
        foreach (var hIdx in _savedEhHandlerIndices)
        {
            _funcs.AppendLine($"  %eh.saved.{hIdx} = alloca ptr");
            _funcs.AppendLine($"  store ptr null, ptr %eh.saved.{hIdx}");
        }

        // 若方法存在多个 ret 且需要释放 ARC 局部/参数/栈对象，启用共享 epilogue 块消除重复清理机器码
        int retCount = 0;
        for (int i = 0; i < instructions.Count; i++)
            if (instructions[i].OpCode.Code == Code.Ret) retCount++;
        if (retCount > 1 && HasAnyCleanupSlots(method))
        {
            _useSharedEpilogue = true;
            if (retType != "void")
                _funcs.AppendLine($"  %ret.slot = alloca {retType}");
        }

        // 分配评估栈槽位（按深度 + LLVM 类型去重）
        foreach (var (depth, llvmType) in usedStackSlots
            .Select(x => (x.Depth, x.Slot.LlvmType))
            .Distinct()
            .OrderBy(x => x.Depth)
            .ThenBy(x => x.LlvmType))
        {
            _funcs.AppendLine($"  {StackSlotName(depth, llvmType)} = alloca {llvmType}");
        }

        // 逃逸分析优化：为局部不逃逸的 class newobj 在函数入口预分配栈槽位（零堆分配）
        _stackNewobjSlots = new Dictionary<int, TypeLayoutInfo>();
        if (_escapeAnalysis != null && _escapeAnalysis.StackAllocatableNewobjs.TryGetValue(method.Key, out var stackOffsets))
        {
            foreach (var instr in instructions)
            {
                if (instr.OpCode.Code == Code.Newobj &&
                    stackOffsets.Contains(instr.Offset) &&
                    instr.Operand is MethodReference ctorRef)
                {
                    var concreteDecl = ctx.Substitute(ctorRef.DeclaringType);
                    var layout = _types.GetOrCreateLayout(concreteDecl);
                    if (!layout.IsValueType)
                    {
                        _stackNewobjSlots[instr.Offset] = layout;
                        _funcs.AppendLine($"  %ea.{instr.Offset:X} = alloca {layout.LlvmTypeName}");
                        _funcs.AppendLine($"  %ea.{instr.Offset:X}.init = alloca i1");
                        _funcs.AppendLine($"  store i1 false, ptr %ea.{instr.Offset:X}.init");
                    }
                }
            }
        }

        if (instructions.Count > 0)
        {
            _funcs.AppendLine($"  br label %bb_{instructions[0].Offset:X}");
        }
        else
        {
            EmitReleaseAllSlots(method);
            _funcs.AppendLine(retType == "void" ? "  ret void" : $"  ret {retType} {IrModuleContext.ZeroLiteral(retType)}");
        }

        if (entryDbgLoc >= 0)
            DebugInfoEmitter.AttachDbgToRange(_funcs, entryBlockStart, entryDbgLoc);

        // 4. 逐基本块发射指令
        var currentStack = new List<StackSlot>();
        bool blockTerminated = true;
        int currentDbgLoc = entryDbgLoc;

        for (int idx = 0; idx < instructions.Count; idx++)
        {
            var instr = instructions[idx];
            if (!entryStacks.TryGetValue(instr.Offset, out var expectedStack))
                continue;

            if (subprogramId >= 0)
            {
                var sp = def.DebugInformation.GetSequencePoint(instr);
                if (sp != null && !sp.IsHidden)
                    currentDbgLoc = _mod.DebugInfo.GetOrCreateDILocation(subprogramId, sp.StartLine, sp.StartColumn);
            }

            if (leaders.Contains(instr.Offset))
            {
                if (!blockTerminated)
                {
                    int brStart = _funcs.Length;
                    MaterializeBorrowedStack(currentStack);
                    _funcs.AppendLine($"  br label %bb_{instr.Offset:X}");
                    if (currentDbgLoc >= 0)
                        DebugInfoEmitter.AttachDbgToRange(_funcs, brStart, currentDbgLoc);
                }
                _funcs.AppendLine($"bb_{instr.Offset:X}:");
                currentStack = new List<StackSlot>(expectedStack);
                blockTerminated = false;
            }
            else if (blockTerminated)
            {
                continue;
            }

            int instrStart = _funcs.Length;
            blockTerminated = EmitInstruction(method, instr, idx, instructions, currentStack, handlers);
            if (currentDbgLoc >= 0)
                DebugInfoEmitter.AttachDbgToRange(_funcs, instrStart, currentDbgLoc);
        }

        if (_emittedSharedEpilogueJump)
        {
            _funcs.AppendLine("bb_epilogue:");
            int epiStart = _funcs.Length;
            EmitReleaseAllSlots(method);
            if (retType == "void")
            {
                _funcs.AppendLine("  ret void");
            }
            else
            {
                var rv = NextTemp();
                _funcs.AppendLine($"  {rv} = load {retType}, ptr %ret.slot");
                _funcs.AppendLine($"  ret {retType} {rv}");
            }
            if (entryDbgLoc >= 0)
                DebugInfoEmitter.AttachDbgToRange(_funcs, epiStart, entryDbgLoc);
        }

        // 发射去重并下沉到函数尾部的冷异常分发块（减少重复代码并改善热路径 I-cache 局部性）
        for (int i = 0; i < _ehDispBlockList.Count; i++)
        {
            var (dispLabel, dispOffset, dispStack) = _ehDispBlockList[i];
            _funcs.AppendLine($"{dispLabel}:");
            int dispStart = _funcs.Length;
            EmitExceptionDispatch(method, dispOffset, dispStack, handlers, excludeHandler: null);
            if (entryDbgLoc >= 0)
                DebugInfoEmitter.AttachDbgToRange(_funcs, dispStart, entryDbgLoc);
        }

        if (_needsEhUnwind)
        {
            _funcs.AppendLine("bb_eh_unwind:");
            int unwindStart = _funcs.Length;
            if (_emittedSharedEpilogueJump)
            {
                if (retType != "void")
                    _funcs.AppendLine($"  store {retType} {IrModuleContext.ZeroLiteral(retType)}, ptr %ret.slot");
                _funcs.AppendLine("  br label %bb_epilogue");
            }
            else
            {
                EmitReleaseAllSlots(method);
                _funcs.AppendLine(retType == "void" ? "  ret void" : $"  ret {retType} {IrModuleContext.ZeroLiteral(retType)}");
            }
            if (entryDbgLoc >= 0)
                DebugInfoEmitter.AttachDbgToRange(_funcs, unwindStart, entryDbgLoc);
        }

        _funcs.AppendLine("}");
        _funcs.AppendLine();

        if (_usedTargetFeatures.Count > 0)
        {
            int attrGroupId = _mod.GetOrCreateTargetFeatureAttrGroup(_usedTargetFeatures);
            _funcs.Insert(fnAttrGroupInsertPos, $" #{attrGroupId}");
        }

        // 函数级 ARC 窥孔优化：消除冗余配对 retain/release 及永生全局常量/null 的无效 ARC 调用
        var rawFnIr = _funcs.ToString();
        var optFnIr = ArcPeepholeOptimizer.OptimizeFunction(rawFnIr, borrowedArcArgNames);
        _mod.Funcs.Append(optFnIr);
    }

    private static Dictionary<int, string> CollectLocalVariableNames(MethodDefinition def)
    {
        var names = new Dictionary<int, string>();
        if (def.DebugInformation?.Scope == null) return names;

        void Walk(ScopeDebugInformation scope)
        {
            foreach (var v in scope.Variables)
                names.TryAdd(v.Index, v.Name);
            foreach (var child in scope.Scopes)
                Walk(child);
        }

        Walk(def.DebugInformation.Scope);
        return names;
    }

    private static Dictionary<ExceptionHandler, List<(int LeaveId, int TargetOffset)>> CollectFinallyLeaveTargets(
        Mono.Collections.Generic.Collection<Instruction> instructions,
        List<ExceptionHandler> handlers)
    {
        var map = new Dictionary<ExceptionHandler, List<(int LeaveId, int TargetOffset)>>();
        var finHandlers = handlers.Where(h => h.HandlerType == ExceptionHandlerType.Finally).ToList();
        if (finHandlers.Count == 0) return map;

        foreach (var fin in finHandlers)
            map[fin] = new List<(int LeaveId, int TargetOffset)>();

        foreach (var instr in instructions)
        {
            if (instr.OpCode.Code is not (Code.Leave or Code.Leave_S)) continue;
            int targetOff = ((Instruction)instr.Operand).Offset;
            foreach (var fin in finHandlers)
            {
                if (IsInsideTry(fin, instr.Offset) && !IsInsideTry(fin, targetOff))
                {
                    var list = map[fin];
                    if (!list.Any(x => x.TargetOffset == targetOff))
                        list.Add((list.Count + 1, targetOff));
                }
            }
        }
        return map;
    }

    private static bool IsInsideTry(ExceptionHandler eh, int offset) =>
        offset >= eh.TryStart.Offset && offset < eh.TryEnd.Offset;

    private static bool IsInsideHandler(ExceptionHandler eh, int offset) =>
        offset >= eh.HandlerStart.Offset && (eh.HandlerEnd == null || offset < eh.HandlerEnd.Offset);

    private static bool IsInsideFilter(ExceptionHandler eh, int offset) =>
        eh.HandlerType == ExceptionHandlerType.Filter &&
        eh.FilterStart != null &&
        offset >= eh.FilterStart.Offset &&
        offset < eh.HandlerStart.Offset;

    private static HashSet<int> CollectBasicBlockLeaders(
        Mono.Collections.Generic.Collection<Instruction> instructions,
        List<ExceptionHandler> handlers)
    {
        var leaders = new HashSet<int>();
        if (instructions.Count > 0)
            leaders.Add(instructions[0].Offset);

        foreach (var eh in handlers)
        {
            leaders.Add(eh.TryStart.Offset);
            if (eh.TryEnd != null) leaders.Add(eh.TryEnd.Offset);
            if (eh.FilterStart != null) leaders.Add(eh.FilterStart.Offset);
            leaders.Add(eh.HandlerStart.Offset);
            if (eh.HandlerEnd != null) leaders.Add(eh.HandlerEnd.Offset);
        }

        foreach (var instr in instructions)
        {
            if (instr.Operand is Instruction target)
            {
                leaders.Add(target.Offset);
                if (instr.Next != null)
                    leaders.Add(instr.Next.Offset);
            }
            else if (instr.Operand is Instruction[] switchTargets)
            {
                foreach (var st in switchTargets)
                    leaders.Add(st.Offset);
                if (instr.Next != null)
                    leaders.Add(instr.Next.Offset);
            }
            else if (instr.OpCode.Code is Code.Ret or Code.Throw or Code.Rethrow or Code.Endfinally or Code.Endfilter && instr.Next != null)
            {
                leaders.Add(instr.Next.Offset);
            }
        }
        return leaders;
    }

    private void EmitBatchReleasePtrs(List<string> ptrs)
    {
        int idx = 0;
        while (ptrs.Count - idx >= 4)
        {
            _funcs.AppendLine($"  call void @illvm_arc_release_4(ptr {ptrs[idx]}, ptr {ptrs[idx + 1]}, ptr {ptrs[idx + 2]}, ptr {ptrs[idx + 3]})");
            idx += 4;
        }
        int rem = ptrs.Count - idx;
        if (rem == 3)
            _funcs.AppendLine($"  call void @illvm_arc_release_3(ptr {ptrs[idx]}, ptr {ptrs[idx + 1]}, ptr {ptrs[idx + 2]})");
        else if (rem == 2)
            _funcs.AppendLine($"  call void @illvm_arc_release_2(ptr {ptrs[idx]}, ptr {ptrs[idx + 1]})");
        else if (rem == 1)
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {ptrs[idx]})");
        ptrs.Clear();
    }

    /// <summary>释放函数内所有局部槽位（含 struct 内部 ARC 字段）与参数槽位的 ARC 引用（自动批量合并为 release_2/3/4）。</summary>
    private void EmitReleaseAllSlots(SpecializedMethod method)
    {
        var def = method.Definition;
        _currentMethodIsCtor = def.IsConstructor;
        var ctx = method.Context;
        var batch = new List<string>(4);

        for (int i = 0; i < def.Body.Variables.Count; i++)
        {
            var vt = ctx.Substitute(def.Body.Variables[i].VariableType);
            if (TypeLayoutEngine.IsArcManaged(vt))
            {
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = load ptr, ptr %l.{i}");
                batch.Add(tmp);
                if (batch.Count == 4) EmitBatchReleasePtrs(batch);
            }
            else if (TypeLayoutEngine.IsUserStruct(vt))
            {
                EmitBatchReleasePtrs(batch);
                EmitReleaseStructArcFields(vt, $"%l.{i}");
            }
        }

        if (_hasCatchHandlers)
        {
            var tmp = NextTemp();
            _funcs.AppendLine($"  {tmp} = load ptr, ptr %eh.caught");
            batch.Add(tmp);
            if (batch.Count == 4) EmitBatchReleasePtrs(batch);
        }

        foreach (var hIdx in _savedEhHandlerIndices)
        {
            var tmp = NextTemp();
            _funcs.AppendLine($"  {tmp} = load ptr, ptr %eh.saved.{hIdx}");
            batch.Add(tmp);
            if (batch.Count == 4) EmitBatchReleasePtrs(batch);
        }

        int totalArgs = IrModuleContext.GetTotalArgCount(def);
        for (int i = 0; i < totalArgs; i++)
        {
            if (i < _borrowedArgs.Length && _borrowedArgs[i])
                continue;
            var (pt, isArc, cecilType) = _mod.GetArgInfo(method, i);
            if (isArc)
            {
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = load ptr, ptr %p.{i}");
                batch.Add(tmp);
                if (batch.Count == 4) EmitBatchReleasePtrs(batch);
            }
            else if (LlvmTypeMapper.IsAggregate(pt) && HasStructArcFields(cecilType))
            {
                EmitBatchReleasePtrs(batch);
                EmitReleaseStructArcFields(cecilType, $"%p.{i}");
            }
        }
        EmitBatchReleasePtrs(batch);

        // 确定性析构所有已初始化的栈分配 class 实例（先调 IDisposable.Dispose，再释放其内部 ARC 字段）
        foreach (var (ilOffset, layout) in _stackNewobjSlots)
        {
            bool hasDtorWork = _mod.HasDestructorWork(layout);
            var disposeMethod = InterfaceDispatchResolver.FindDisposeMethod(layout.SpecType);
            if (!hasDtorWork && disposeMethod == null) continue;
            var isInit = NextTemp();
            var dtorLbl = $"ea_exit_dtor_{_nextLabelId++}";
            var contLbl = $"ea_exit_cont_{_nextLabelId++}";
            _funcs.AppendLine($"  {isInit} = load i1, ptr %ea.{ilOffset:X}.init");
            _funcs.AppendLine($"  br i1 {isInit}, label %{dtorLbl}, label %{contLbl}");
            _funcs.AppendLine($"{dtorLbl}:");
            if (disposeMethod != null)
                _funcs.AppendLine($"  call void @{_mod.ResolveMethodSymbol(disposeMethod)}(ptr %ea.{ilOffset:X}, ptr swifterror %eh.err)");
            if (hasDtorWork)
                _funcs.AppendLine($"  call void @{layout.DestroyFunctionName}(ptr %ea.{ilOffset:X})");
            _funcs.AppendLine($"  store i1 false, ptr %ea.{ilOffset:X}.init");
            _funcs.AppendLine($"  br label %{contLbl}");
            _funcs.AppendLine($"{contLbl}:");
        }
    }

    private static TypeReference MakeTypeRef(SpecializedType st)
    {
        if (st.TypeArgs.Length == 0) return st.Definition;
        var git = new GenericInstanceType(st.Definition);
        foreach (var a in st.TypeArgs) git.GenericArguments.Add(a);
        return git;
    }

    private bool HasStructArcFields(TypeReference type)
    {
        if (!TypeLayoutEngine.IsUserStruct(type)) return false;
        var resolved = type.Resolve();
        if (resolved == null || resolved.IsEnum) return false;
        var layout = _types.GetOrCreateLayout(type);
        foreach (var sf in layout.InstanceFields)
        {
            if (sf.IsArcManaged || HasStructArcFields(sf.ConcreteFieldType))
                return true;
        }
        return false;
    }

    /// <summary>递归 retain struct（及其嵌套 struct）内所有 ARC 引用字段。</summary>
    private void EmitRetainStructArcFields(TypeReference structType, string structPtrExpr)
    {
        var resolvedStruct = structType.Resolve();
        if (resolvedStruct == null || resolvedStruct.IsEnum) return;
        var sLayout = _types.GetOrCreateLayout(structType);
        foreach (var sf in sLayout.InstanceFields)
        {
            if (sf.IsArcManaged)
            {
                var fp = NextTemp();
                var fv = NextTemp();
                _funcs.AppendLine($"  {fp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {sf.LlvmFieldIndex}");
                _funcs.AppendLine($"  {fv} = load ptr, ptr {fp}");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {fv})");
            }
            else if (LlvmTypeMapper.IsAggregate(sf.LlvmType))
            {
                var fp = NextTemp();
                _funcs.AppendLine($"  {fp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {sf.LlvmFieldIndex}");
                EmitRetainStructArcFields(sf.ConcreteFieldType, fp);
            }
        }
        EmitInlineArrayArcOp(sLayout, structPtrExpr, retain: true);
    }

    /// <summary>递归释放按值保存在寄存器中的 struct 副本内的所有 ARC 引用字段。</summary>
    private void EmitReleaseStructValueArcFields(TypeReference structType, string structValExpr)
    {
        if (!HasStructArcFields(structType)) return;
        var layout = _types.GetOrCreateLayout(structType);
        var tmp = NextTemp();
        _funcs.AppendLine($"  {tmp} = alloca {layout.LlvmTypeName}");
        _funcs.AppendLine($"  store {layout.LlvmTypeName} {structValExpr}, ptr {tmp}");
        EmitReleaseStructArcFields(structType, tmp);
    }

    /// <summary>递归释放 struct（及其嵌套 struct）内所有 ARC 引用字段。</summary>
    private void EmitReleaseStructArcFields(TypeReference structType, string structPtrExpr)
    {
        var resolvedStruct = structType.Resolve();
        if (resolvedStruct == null || resolvedStruct.IsEnum) return;
        var sLayout = _types.GetOrCreateLayout(structType);
        foreach (var sf in sLayout.InstanceFields)
        {
            if (sf.IsArcManaged)
            {
                var fp = NextTemp();
                var fv = NextTemp();
                _funcs.AppendLine($"  {fp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {sf.LlvmFieldIndex}");
                _funcs.AppendLine($"  {fv} = load ptr, ptr {fp}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {fv})");
            }
            else if (LlvmTypeMapper.IsAggregate(sf.LlvmType))
            {
                var fp = NextTemp();
                _funcs.AppendLine($"  {fp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {sf.LlvmFieldIndex}");
                EmitReleaseStructArcFields(sf.ConcreteFieldType, fp);
            }
        }
        EmitInlineArrayArcOp(sLayout, structPtrExpr, retain: false);
    }

    private void EmitInlineArrayArcOp(TypeLayoutInfo sLayout, string structPtrExpr, bool retain)
    {
        if (!sLayout.IsValueType || sLayout.InlineArrayLength <= 1 || sLayout.InstanceFields.Count != 1)
            return;
        var elem = sLayout.InstanceFields[0];
        bool isManaged = elem.IsArcManaged;
        bool isNestedStruct = !isManaged && LlvmTypeMapper.IsAggregate(elem.LlvmType);
        if (!isManaged && !isNestedStruct) return;
        for (int k = 0; k < sLayout.InlineArrayLength - 1; k++)
        {
            var ep = NextTemp();
            _funcs.AppendLine($"  {ep} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 1, i32 {k}");
            if (isManaged)
            {
                var ev = NextTemp();
                _funcs.AppendLine($"  {ev} = load ptr, ptr {ep}");
                _funcs.AppendLine(retain ? $"  call void @illvm_arc_retain(ptr {ev})" : $"  call void @illvm_arc_release(ptr {ev})");
            }
            else if (retain)
            {
                EmitRetainStructArcFields(elem.ConcreteFieldType, ep);
            }
            else
            {
                EmitReleaseStructArcFields(elem.ConcreteFieldType, ep);
            }
        }
    }

    /// <summary>生成无装箱值类型字段逐项结构相等比较，返回 i1 SSA 值。</summary>
    private string EmitValueTypeFieldsEqual(TypeReference vt, string lhsPtr, string rhsPtr)
    {
        var resolvedVt = vt.Resolve();
        if (TypeLayoutEngine.IsUserStruct(vt) && (resolvedVt == null || !resolvedVt.IsEnum))
        {
            var sLayout = _types.GetOrCreateLayout(vt);
            string acc = "true";
            foreach (var sf in sLayout.InstanceFields)
            {
                var lp = NextTemp();
                var rp = NextTemp();
                _funcs.AppendLine($"  {lp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {lhsPtr}, i32 0, i32 {sf.LlvmFieldIndex}");
                _funcs.AppendLine($"  {rp} = getelementptr inbounds {sLayout.LlvmTypeName}, ptr {rhsPtr}, i32 0, i32 {sf.LlvmFieldIndex}");
                var feq = EmitValueTypeFieldsEqual(sf.ConcreteFieldType, lp, rp);
                if (acc == "true")
                {
                    acc = feq;
                }
                else
                {
                    var nextAcc = NextTemp();
                    _funcs.AppendLine($"  {nextAcc} = and i1 {acc}, {feq}");
                    acc = nextAcc;
                }
            }
            return acc;
        }

        var ft = _types.MapType(vt);
        if (LlvmTypeMapper.IsAggregate(ft))
            return "true";
        var lv = NextTemp();
        var rv = NextTemp();
        var eq = NextTemp();
        _funcs.AppendLine($"  {lv} = load {ft}, ptr {lhsPtr}");
        _funcs.AppendLine($"  {rv} = load {ft}, ptr {rhsPtr}");
        if (ft is "float" or "double")
            _funcs.AppendLine($"  {eq} = fcmp oeq {ft} {lv}, {rv}");
        else
            _funcs.AppendLine($"  {eq} = icmp eq {ft} {lv}, {rv}");
        return eq;
    }

    private bool EmitInstruction(
        SpecializedMethod method,
        Instruction instr,
        int instrIndex,
        Mono.Collections.Generic.Collection<Instruction> instructions,
        List<StackSlot> stack,
        List<ExceptionHandler> handlers)
    {
        var def = method.Definition;
        _currentMethodIsCtor = def.IsConstructor;
        var ctx = method.Context;

        switch (instr.OpCode.Code)
        {
            case Code.Nop:
            case Code.Break:
            case Code.Tail:
            case Code.Readonly:
            case Code.Castclass:
                return false;

            case Code.Unbox:
            {
                var target = ctx.Substitute((TypeReference)instr.Operand);
                var (objVal, _) = Pop(stack);
                var boxInfo = _mod.GetOrCreateBoxType(target);
                var pay = NextTemp();
                _funcs.AppendLine($"  {pay} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {objVal}, i32 0, i32 1");
                Push(stack, new StackSlot("ptr", false), pay);
                return false;
            }

            case Code.Unbox_Any:
            {
                var target = ctx.Substitute((TypeReference)instr.Operand);
                if (!IsValueTypeReference(target))
                    return false;

                var (objVal, objSlot) = Pop(stack);
                if (target is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
                {
                    var innerType = ngit.GenericArguments[0];
                    var nLayout = _types.GetOrCreateLayout(target);
                    var boxInfo = _mod.GetOrCreateBoxType(innerType);
                    var hasValField = nLayout.InstanceFields.First(f => f.LlvmType == "i1" || f.Field.Name.Contains("hasValue", StringComparison.OrdinalIgnoreCase));
                    var valField = nLayout.InstanceFields.First(f => f != hasValField);

                    var resAlloca = NextTemp();
                    var isNull = NextTemp();
                    int id = _nextLabelId++;
                    _funcs.AppendLine($"  {resAlloca} = alloca {nLayout.LlvmTypeName}");
                    _funcs.AppendLine($"  store {nLayout.LlvmTypeName} zeroinitializer, ptr {resAlloca}");
                    _funcs.AppendLine($"  {isNull} = icmp eq ptr {objVal}, null");
                    _funcs.AppendLine($"  br i1 {isNull}, label %bb_unbox_end_{id}, label %bb_unbox_val_{id}");
                    _funcs.AppendLine($"bb_unbox_val_{id}:");
                    var payPtr = NextTemp();
                    var innerVal = NextTemp();
                    var hvPtr = NextTemp();
                    var vPtr = NextTemp();
                    _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {objVal}, i32 0, i32 1");
                    _funcs.AppendLine($"  {innerVal} = load {boxInfo.PayloadLlvmType}, ptr {payPtr}");
                    if (LlvmTypeMapper.IsAggregate(boxInfo.PayloadLlvmType) && HasStructArcFields(innerType))
                        EmitRetainStructArcFields(innerType, payPtr);
                    _funcs.AppendLine($"  {hvPtr} = getelementptr inbounds {nLayout.LlvmTypeName}, ptr {resAlloca}, i32 0, i32 {hasValField.LlvmFieldIndex}");
                    _funcs.AppendLine($"  store {hasValField.LlvmType} 1, ptr {hvPtr}");
                    _funcs.AppendLine($"  {vPtr} = getelementptr inbounds {nLayout.LlvmTypeName}, ptr {resAlloca}, i32 0, i32 {valField.LlvmFieldIndex}");
                    _funcs.AppendLine($"  store {valField.LlvmType} {innerVal}, ptr {vPtr}");
                    if (objSlot.IsArc)
                        _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
                    _funcs.AppendLine($"  br label %bb_unbox_end_{id}");
                    _funcs.AppendLine($"bb_unbox_end_{id}:");
                    var loaded = NextTemp();
                    _funcs.AppendLine($"  {loaded} = load {nLayout.LlvmTypeName}, ptr {resAlloca}");
                    Push(stack, new StackSlot(nLayout.LlvmTypeName, false), loaded);
                    return false;
                }

                var bInfo = _mod.GetOrCreateBoxType(target);
                var pPtr = NextTemp();
                var rawVal = NextTemp();
                _funcs.AppendLine($"  {pPtr} = getelementptr inbounds {bInfo.BoxLlvmType}, ptr {objVal}, i32 0, i32 1");
                _funcs.AppendLine($"  {rawVal} = load {bInfo.PayloadLlvmType}, ptr {pPtr}");
                if (LlvmTypeMapper.IsAggregate(bInfo.PayloadLlvmType) && HasStructArcFields(target))
                    EmitRetainStructArcFields(target, pPtr);
                if (objSlot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
                var widenedType = WidenToStackType(bInfo.PayloadLlvmType);
                bool unsigned = LlvmTypeMapper.IsUnsigned(target);
                var coerced = CoerceValue(rawVal, bInfo.PayloadLlvmType, widenedType, unsigned);
                Push(stack, new StackSlot(widenedType, false), coerced);
                return false;
            }

            case Code.Box:
            {
                var boxTarget = ctx.Substitute((TypeReference)instr.Operand);
                if (!IsValueTypeReference(boxTarget))
                    return false;

                // RyuJIT 风格零装箱 Enum.HasFlag：保留未装箱枚举值供后续 constrained. callvirt Enum::HasFlag 直接位运算
                if (ILLVM.Compiler.Validation.ILValidator.IsZeroBoxEnumHasFlag(instr))
                    return false;

                // Roslyn 泛型非空探测习语：box T; brtrue/brfalse（零分配常量折叠；排除 Nullable<T>，其 HasValue==false 时必须装箱为 null）
                bool isNullableBox = boxTarget is GenericInstanceType ngCheck &&
                    ngCheck.ElementType.FullName == "System.Nullable`1" &&
                    ngCheck.GenericArguments.Count == 1;
                if (!isNullableBox &&
                    instr.Operand is GenericParameter &&
                    instr.Next?.OpCode.Code is Code.Brtrue or Code.Brtrue_S or Code.Brfalse or Code.Brfalse_S)
                {
                    var (bVal, bSlot) = Pop(stack);
                    if (LlvmTypeMapper.IsAggregate(bSlot.LlvmType) && HasStructArcFields(boxTarget))
                        EmitReleaseStructValueArcFields(boxTarget, bVal);
                    Push(stack, new StackSlot("ptr", false), "inttoptr (i64 1 to ptr)");
                    return false;
                }

                // ECMA-335 Nullable<T> 装箱：HasValue == false -> null，HasValue == true -> Box<T>
                if (boxTarget is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
                {
                    var (nVal, _) = Pop(stack);
                    var innerType = ngit.GenericArguments[0];
                    var nLayout = _types.GetOrCreateLayout(boxTarget);
                    var boxInfo = _mod.GetOrCreateBoxType(innerType);
                    var hasValField = nLayout.InstanceFields.First(f => f.LlvmType == "i1" || f.Field.Name.Contains("hasValue", StringComparison.OrdinalIgnoreCase));
                    var valField = nLayout.InstanceFields.First(f => f != hasValField);

                    var nAlloca = NextTemp();
                    var hvPtr = NextTemp();
                    var hvRaw = NextTemp();
                    var hvBool = NextTemp();
                    int id = _nextLabelId++;
                    _funcs.AppendLine($"  {nAlloca} = alloca {nLayout.LlvmTypeName}");
                    _funcs.AppendLine($"  store {nLayout.LlvmTypeName} {nVal}, ptr {nAlloca}");
                    _funcs.AppendLine($"  {hvPtr} = getelementptr inbounds {nLayout.LlvmTypeName}, ptr {nAlloca}, i32 0, i32 {hasValField.LlvmFieldIndex}");
                    _funcs.AppendLine($"  {hvRaw} = load {hasValField.LlvmType}, ptr {hvPtr}");
                    _funcs.AppendLine(hasValField.LlvmType == "i1"
                        ? $"  {hvBool} = icmp ne i1 {hvRaw}, false"
                        : $"  {hvBool} = icmp ne {hasValField.LlvmType} {hvRaw}, 0");
                    _funcs.AppendLine($"  br i1 {hvBool}, label %bb_box_some_{id}, label %bb_box_none_{id}");
                    int depth = stack.Count;
                    stack.Add(new StackSlot("ptr", true));
                    _funcs.AppendLine($"bb_box_some_{id}:");
                    var vPtr = NextTemp();
                    var innerVal = NextTemp();
                    var szPtr = NextTemp();
                    var szVal = NextTemp();
                    var boxPtr = NextTemp();
                    var payPtr = NextTemp();
                    _funcs.AppendLine($"  {vPtr} = getelementptr inbounds {nLayout.LlvmTypeName}, ptr {nAlloca}, i32 0, i32 {valField.LlvmFieldIndex}");
                    _funcs.AppendLine($"  {innerVal} = load {valField.LlvmType}, ptr {vPtr}");
                    _funcs.AppendLine($"  {szPtr} = getelementptr {boxInfo.BoxLlvmType}, ptr null, i32 1");
                    _funcs.AppendLine($"  {szVal} = ptrtoint ptr {szPtr} to i64");
                    _funcs.AppendLine($"  {boxPtr} = call ptr @illvm_arc_alloc(i64 {szVal}, ptr {boxInfo.VTableGlobalName})");
                    _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {boxPtr}, i32 0, i32 1");
                    _funcs.AppendLine($"  store {boxInfo.PayloadLlvmType} {innerVal}, ptr {payPtr}");
                    _funcs.AppendLine($"  store ptr {boxPtr}, ptr {StackSlotName(depth, "ptr")}");
                    _funcs.AppendLine($"  br label %bb_box_end_{id}");
                    _funcs.AppendLine($"bb_box_none_{id}:");
                    _funcs.AppendLine($"  store ptr null, ptr {StackSlotName(depth, "ptr")}");
                    _funcs.AppendLine($"  br label %bb_box_end_{id}");
                    _funcs.AppendLine($"bb_box_end_{id}:");
                    return false;
                }

                // 确定性无 GC ARC 装箱：分配 %IllvmBox_<T> = { %IllvmObjectHeader, T }
                {
                    var (bVal, bSlot) = Pop(stack);
                    var boxInfo = _mod.GetOrCreateBoxType(boxTarget);
                    var szPtr = NextTemp();
                    var szVal = NextTemp();
                    var boxPtr = NextTemp();
                    var payPtr = NextTemp();
                    _funcs.AppendLine($"  {szPtr} = getelementptr {boxInfo.BoxLlvmType}, ptr null, i32 1");
                    _funcs.AppendLine($"  {szVal} = ptrtoint ptr {szPtr} to i64");
                    _funcs.AppendLine($"  {boxPtr} = call ptr @illvm_arc_alloc(i64 {szVal}, ptr {boxInfo.VTableGlobalName})");
                    _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {boxPtr}, i32 0, i32 1");
                    var storeVal = CoerceValue(bVal, bSlot.LlvmType, boxInfo.PayloadLlvmType, unsigned: false);
                    _funcs.AppendLine($"  store {boxInfo.PayloadLlvmType} {storeVal}, ptr {payPtr}");
                    Push(stack, new StackSlot("ptr", true), boxPtr);
                    return false;
                }
            }

            case Code.Volatile:
                _isVolatile = true;
                return false;

            case Code.Unaligned:
                _unalignedAlign = Convert.ToInt32(instr.Operand);
                return false;

            case Code.Isinst:
            {
                var targetType = ctx.Substitute((TypeReference)instr.Operand);
                var helper = _mod.GetOrEmitIsInstanceHelper(targetType);
                var (objVal, objSlot) = Pop(stack);
                var ok = NextTemp();
                int id = _nextLabelId++;
                _funcs.AppendLine($"  {ok} = call i1 @{helper}(ptr {objVal})");
                _funcs.AppendLine($"  br i1 {ok}, label %bb_is_ok_{id}, label %bb_is_no_{id}");
                _funcs.AppendLine($"bb_is_ok_{id}:");
                int depth = stack.Count;
                stack.Add(new StackSlot("ptr", objSlot.IsArc, isBorrowed: objSlot.IsBorrowed, borrowedLocalIndex: objSlot.BorrowedLocalIndex));
                _funcs.AppendLine($"  store ptr {objVal}, ptr {StackSlotName(depth, "ptr")}");
                _funcs.AppendLine($"  br label %bb_is_end_{id}");
                _funcs.AppendLine($"bb_is_no_{id}:");
                if (objSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
                _funcs.AppendLine($"  store ptr null, ptr {StackSlotName(depth, "ptr")}");
                _funcs.AppendLine($"  br label %bb_is_end_{id}");
                _funcs.AppendLine($"bb_is_end_{id}:");
                return false;
            }

            case Code.Throw:
            {
                var (exVal, exSlot) = Pop(stack);
                EnsureOwned(exVal, exSlot);
                _funcs.AppendLine($"  store ptr {exVal}, ptr %eh.err");
                EmitExceptionDispatch(method, instr.Offset, stack, handlers, excludeHandler: null);
                return true;
            }

            case Code.Rethrow:
            {
                var exVal = NextTemp();
                _funcs.AppendLine($"  {exVal} = load ptr, ptr %eh.caught");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {exVal})");
                _funcs.AppendLine($"  store ptr {exVal}, ptr %eh.err");
                EmitExceptionDispatch(method, instr.Offset, stack, handlers, excludeHandler: null);
                return true;
            }

            case Code.Leave:
            case Code.Leave_S:
            {
                EmitReleaseActiveStack(stack);
                stack.Clear();
                int targetOff = ((Instruction)instr.Operand).Offset;
                var fin = handlers.FirstOrDefault(h =>
                    h.HandlerType == ExceptionHandlerType.Finally &&
                    IsInsideTry(h, instr.Offset) &&
                    !IsInsideTry(h, targetOff));
                if (fin != null && _finallyLeaves.TryGetValue(fin, out var leaveList))
                {
                    int leaveId = leaveList.First(x => x.TargetOffset == targetOff).LeaveId;
                    _funcs.AppendLine($"  store i32 {leaveId}, ptr %eh.leave_target");
                    _funcs.AppendLine($"  br label %bb_{fin.HandlerStart.Offset:X}");
                }
                else
                {
                    _funcs.AppendLine($"  br label %bb_{targetOff:X}");
                }
                return true;
            }

            case Code.Endfilter:
            {
                var (filterVal, _) = Pop(stack);
                int handlerIdx = -1;
                ExceptionHandler? activeHandler = null;
                for (int i = 0; i < handlers.Count; i++)
                {
                    var h = handlers[i];
                    if (h.HandlerType == ExceptionHandlerType.Filter &&
                        h.FilterStart != null &&
                        instr.Offset >= h.FilterStart.Offset &&
                        instr.Offset < h.HandlerStart.Offset)
                    {
                        handlerIdx = i;
                        activeHandler = h;
                        break;
                    }
                }
                if (activeHandler == null)
                {
                    _needsEhUnwind = true;
                    _funcs.AppendLine("  br label %bb_eh_unwind");
                    return true;
                }
                var saved = NextTemp();
                _funcs.AppendLine($"  {saved} = load ptr, ptr %eh.saved.{handlerIdx}");
                _funcs.AppendLine($"  store ptr null, ptr %eh.saved.{handlerIdx}");
                var cond = NextTemp();
                int id = _nextLabelId++;
                _funcs.AppendLine($"  {cond} = icmp ne i32 {filterVal}, 0");
                _funcs.AppendLine($"  br i1 {cond}, label %bb_filter_accept_{id}, label %bb_filter_reject_{id}");
                _funcs.AppendLine($"bb_filter_accept_{id}:");
                var oldCaught = NextTemp();
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {saved})");
                _funcs.AppendLine($"  {oldCaught} = load ptr, ptr %eh.caught");
                _funcs.AppendLine($"  store ptr {saved}, ptr %eh.caught");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldCaught})");
                _funcs.AppendLine($"  store ptr {saved}, ptr {StackSlotName(0, "ptr")}");
                _funcs.AppendLine($"  br label %bb_{activeHandler.HandlerStart.Offset:X}");
                _funcs.AppendLine($"bb_filter_reject_{id}:");
                _funcs.AppendLine($"  store ptr {saved}, ptr %eh.err");
                EmitExceptionDispatch(method, activeHandler.TryStart.Offset, stack, handlers, excludeHandler: activeHandler);
                return true;
            }

            case Code.Endfinally:
            {
                int handlerIdx = -1;
                ExceptionHandler? activeHandler = null;
                for (int i = 0; i < handlers.Count; i++)
                {
                    var h = handlers[i];
                    if (h.HandlerType is ExceptionHandlerType.Finally or ExceptionHandlerType.Fault &&
                        IsInsideHandler(h, instr.Offset))
                    {
                        handlerIdx = i;
                        activeHandler = h;
                        break;
                    }
                }

                if (activeHandler != null && activeHandler.HandlerType == ExceptionHandlerType.Fault)
                {
                    // fault 块仅在异常展开时进入，执行完毕后将暂存异常放回 TLS 并继续向外展开
                    var restored = NextTemp();
                    _funcs.AppendLine($"  {restored} = load ptr, ptr %eh.saved.{handlerIdx}");
                    _funcs.AppendLine($"  store ptr null, ptr %eh.saved.{handlerIdx}");
                    _funcs.AppendLine($"  store ptr {restored}, ptr %eh.err");
                    EmitExceptionDispatch(method, activeHandler.TryStart.Offset, stack, handlers, excludeHandler: activeHandler);
                    return true;
                }

                var fin = activeHandler;
                var lv = NextTemp();
                int id = _nextLabelId++;
                _funcs.AppendLine($"  {lv} = load i32, ptr %eh.leave_target");
                _funcs.AppendLine($"  switch i32 {lv}, label %bb_eh_after_fin_{id} [");
                var chainedTargets = new List<(int LeaveId, ExceptionHandler OuterFin, int OuterLeaveId)>();
                if (fin != null && _finallyLeaves.TryGetValue(fin, out var leaveList))
                {
                    foreach (var (leaveId, targetOff) in leaveList)
                    {
                        var outerFin = handlers.FirstOrDefault(h =>
                            h != fin &&
                            h.HandlerType == ExceptionHandlerType.Finally &&
                            IsInsideTry(h, fin.HandlerStart.Offset) &&
                            !IsInsideTry(h, targetOff));
                        if (outerFin != null && _finallyLeaves.TryGetValue(outerFin, out var outerList))
                        {
                            int outerLeaveId = outerList.First(x => x.TargetOffset == targetOff).LeaveId;
                            _funcs.AppendLine($"    i32 {leaveId}, label %bb_eh_chain_{id}_{leaveId}");
                            chainedTargets.Add((leaveId, outerFin, outerLeaveId));
                        }
                        else
                        {
                            _funcs.AppendLine($"    i32 {leaveId}, label %bb_{targetOff:X}");
                        }
                    }
                }
                _funcs.AppendLine("  ]");
                foreach (var (leaveId, outerFin, outerLeaveId) in chainedTargets)
                {
                    _funcs.AppendLine($"bb_eh_chain_{id}_{leaveId}:");
                    _funcs.AppendLine($"  store i32 {outerLeaveId}, ptr %eh.leave_target");
                    _funcs.AppendLine($"  br label %bb_{outerFin.HandlerStart.Offset:X}");
                }
                _funcs.AppendLine($"bb_eh_after_fin_{id}:");
                if (handlerIdx >= 0)
                {
                    var restored = NextTemp();
                    _funcs.AppendLine($"  {restored} = load ptr, ptr %eh.saved.{handlerIdx}");
                    _funcs.AppendLine($"  store ptr null, ptr %eh.saved.{handlerIdx}");
                    _funcs.AppendLine($"  store ptr {restored}, ptr %eh.err");
                }
                int searchOffset = fin != null ? fin.TryStart.Offset : instr.Offset;
                EmitExceptionDispatch(method, searchOffset, stack, handlers, excludeHandler: fin);
                return true;
            }

            // Constants
            case Code.Ldc_I4_M1: Push(stack, new StackSlot("i32", false), "-1"); return false;
            case Code.Ldc_I4_0: Push(stack, new StackSlot("i32", false), "0"); return false;
            case Code.Ldc_I4_1: Push(stack, new StackSlot("i32", false), "1"); return false;
            case Code.Ldc_I4_2: Push(stack, new StackSlot("i32", false), "2"); return false;
            case Code.Ldc_I4_3: Push(stack, new StackSlot("i32", false), "3"); return false;
            case Code.Ldc_I4_4: Push(stack, new StackSlot("i32", false), "4"); return false;
            case Code.Ldc_I4_5: Push(stack, new StackSlot("i32", false), "5"); return false;
            case Code.Ldc_I4_6: Push(stack, new StackSlot("i32", false), "6"); return false;
            case Code.Ldc_I4_7: Push(stack, new StackSlot("i32", false), "7"); return false;
            case Code.Ldc_I4_8: Push(stack, new StackSlot("i32", false), "8"); return false;
            case Code.Ldc_I4_S: Push(stack, new StackSlot("i32", false), ((sbyte)instr.Operand).ToString(CultureInfo.InvariantCulture)); return false;
            case Code.Ldc_I4: Push(stack, new StackSlot("i32", false), ((int)instr.Operand).ToString(CultureInfo.InvariantCulture)); return false;
            case Code.Ldc_I8: Push(stack, new StackSlot("i64", false), ((long)instr.Operand).ToString(CultureInfo.InvariantCulture)); return false;
            case Code.Ldc_R4: Push(stack, new StackSlot("float", false), FormatDouble((float)instr.Operand)); return false;
            case Code.Ldc_R8: Push(stack, new StackSlot("double", false), FormatDouble((double)instr.Operand)); return false;
            case Code.Ldnull: Push(stack, new StackSlot("ptr", false), "null"); return false;
            case Code.Ldstr:
            {
                var sym = _mod.InternString((string)instr.Operand);
                Push(stack, new StackSlot("ptr", false), sym);
                return false;
            }
            case Code.Ldftn:
            {
                var mr = (MethodReference)instr.Operand;
                var resolved = mr.Resolve() ?? throw new InvalidOperationException($"Cannot resolve ldftn target '{mr.FullName}'.");
                bool isPInvoke = resolved.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(resolved);
                if (isPInvoke)
                {
                    Push(stack, new StackSlot("ptr", false), "@" + ReachabilityAnalyzer.GetPInvokeEntryPoint(resolved));
                    return false;
                }
                var concreteDecl = ctx.Substitute(mr.DeclaringType);
                var tArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                TypeReference[] mArgs = mr is GenericInstanceMethod gim
                    ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
                    : [];
                var specTarget = new SpecializedMethod(resolved, tArgs, mArgs);
                var fnSym = "@" + _mod.ResolveMethodSymbol(specTarget);
                _mod.RecordDelegateTarget(fnSym, concreteDecl);
                Push(stack, new StackSlot("ptr", false), fnSym);
                return false;
            }
            case Code.Ldvirtftn:
            {
                var (objVal, objSlot) = Pop(stack);
                var mr = (MethodReference)instr.Operand;
                var resolved = mr.Resolve() ?? throw new InvalidOperationException($"Cannot resolve ldvirtftn target '{mr.FullName}'.");
                var concreteDecl = ctx.Substitute(mr.DeclaringType);
                var tArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                TypeReference[] mArgs = mr is GenericInstanceMethod gim
                    ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
                    : [];
                var specTarget = new SpecializedMethod(resolved, tArgs, mArgs);

                string fnResult;
                if ((resolved.DeclaringType.IsInterface && !resolved.IsStatic) ||
                    (resolved.DeclaringType.FullName == "System.Object" && resolved.IsVirtual) ||
                    (resolved.IsVirtual && !resolved.IsFinal && !resolved.IsStatic && resolved.HasGenericParameters &&
                     !resolved.DeclaringType.IsValueType && resolved.DeclaringType.FullName != "System.Object"))
                {
                    fnResult = "@" + IrModuleContext.MangleInterfaceDispatchName(specTarget);
                }
                else if (resolved.IsVirtual && !resolved.IsFinal && !resolved.DeclaringType.IsValueType && resolved.DeclaringType.FullName != "System.Object")
                {
                    var declLayout = _types.GetOrCreateLayout(concreteDecl);
                    var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(resolved, specTarget.Context);
                    int slotIdx = declLayout.VTableSlotLookup[sigKey];
                    foreach (var l in _types.OrderedLayouts)
                    {
                        if (!l.IsValueType && !l.Type.IsInterface && !l.Type.IsAbstract && l.VTableSlotLookup.TryGetValue(sigKey, out int sIdx))
                        {
                            var impl = l.VTableSlots[sIdx].Implementation;
                            if (!impl.Definition.IsAbstract && impl.Definition.HasBody)
                            {
                                TypeReference implDecl = impl.Definition.DeclaringType;
                                if (impl.TypeArgs.Length > 0)
                                {
                                    var git = new GenericInstanceType(impl.Definition.DeclaringType);
                                    foreach (var ta in impl.TypeArgs) git.GenericArguments.Add(ta);
                                    implDecl = git;
                                }
                                _mod.RecordDelegateTarget("@" + _mod.ResolveMethodSymbol(impl), implDecl);
                            }
                        }
                    }
                    var vtFieldPtr = NextTemp();
                    var vtPtr = NextTemp();
                    var fnSlotPtr = NextTemp();
                    var fnPtr = NextTemp();
                    _funcs.AppendLine($"  {vtFieldPtr} = getelementptr inbounds %IllvmObjectHeader, ptr {objVal}, i32 0, i32 0");
                    _funcs.AppendLine($"  {vtPtr} = load ptr, ptr {vtFieldPtr}");
                    _funcs.AppendLine($"  {fnSlotPtr} = getelementptr inbounds {declLayout.VTableTypeName}, ptr {vtPtr}, i32 0, i32 {3 + slotIdx}");
                    _funcs.AppendLine($"  {fnPtr} = load ptr, ptr {fnSlotPtr}");
                    fnResult = fnPtr;
                }
                else
                {
                    fnResult = "@" + _mod.ResolveMethodSymbol(specTarget);
                }

                if (objSlot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
                Push(stack, new StackSlot("ptr", false), fnResult);
                return false;
            }

            // Arguments
            case Code.Ldarg_0: EmitLoadArg(method, 0, stack); return false;
            case Code.Ldarg_1: EmitLoadArg(method, 1, stack); return false;
            case Code.Ldarg_2: EmitLoadArg(method, 2, stack); return false;
            case Code.Ldarg_3: EmitLoadArg(method, 3, stack); return false;
            case Code.Ldarg_S:
            case Code.Ldarg:
                EmitLoadArg(method, ResolveArgIndex(def, (ParameterDefinition)instr.Operand), stack);
                return false;
            case Code.Ldarga_S:
            case Code.Ldarga:
                Push(stack, new StackSlot("ptr", false), $"%p.{ResolveArgIndex(def, (ParameterDefinition)instr.Operand)}");
                return false;
            case Code.Starg_S:
            case Code.Starg:
                EmitStoreArg(method, ResolveArgIndex(def, (ParameterDefinition)instr.Operand), stack);
                return false;

            // Locals
            case Code.Ldloc_0: EmitLoadLocal(method, 0, stack); return false;
            case Code.Ldloc_1: EmitLoadLocal(method, 1, stack); return false;
            case Code.Ldloc_2: EmitLoadLocal(method, 2, stack); return false;
            case Code.Ldloc_3: EmitLoadLocal(method, 3, stack); return false;
            case Code.Ldloc_S:
            case Code.Ldloc:
                EmitLoadLocal(method, ((VariableDefinition)instr.Operand).Index, stack);
                return false;
            case Code.Ldloca_S:
            case Code.Ldloca:
                Push(stack, new StackSlot("ptr", false), $"%l.{((VariableDefinition)instr.Operand).Index}");
                return false;
            case Code.Stloc_0: EmitStoreLocal(method, 0, stack); return false;
            case Code.Stloc_1: EmitStoreLocal(method, 1, stack); return false;
            case Code.Stloc_2: EmitStoreLocal(method, 2, stack); return false;
            case Code.Stloc_3: EmitStoreLocal(method, 3, stack); return false;
            case Code.Stloc_S:
            case Code.Stloc:
                EmitStoreLocal(method, ((VariableDefinition)instr.Operand).Index, stack);
                return false;

            // Indirect loads / stores
            case Code.Ldind_I1: EmitLdind(stack, "i8", unsigned: false); return false;
            case Code.Ldind_U1: EmitLdind(stack, "i8", unsigned: true); return false;
            case Code.Ldind_I2: EmitLdind(stack, "i16", unsigned: false); return false;
            case Code.Ldind_U2: EmitLdind(stack, "i16", unsigned: true); return false;
            case Code.Ldind_I4: EmitLdind(stack, "i32", unsigned: false); return false;
            case Code.Ldind_U4: EmitLdind(stack, "i32", unsigned: true); return false;
            case Code.Ldind_I8: EmitLdind(stack, "i64", unsigned: false); return false;
            case Code.Ldind_R4: EmitLdind(stack, "float", unsigned: false); return false;
            case Code.Ldind_R8: EmitLdind(stack, "double", unsigned: false); return false;
            case Code.Ldind_I: EmitLdind(stack, "ptr", unsigned: false); return false;
            case Code.Ldind_Ref:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var (addr, addrSlot) = Pop(stack);
                var val = NextTemp();
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                _funcs.AppendLine($"  {val} = load {volStr}ptr, ptr {addr}{alignStr}");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {val})");
                if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
                Push(stack, new StackSlot("ptr", true), val);
                return false;
            }
            case Code.Ldobj:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(tr);
                bool isArc = TypeLayoutEngine.IsArcManaged(tr);
                var (addr, addrSlot) = Pop(stack);
                var val = NextTemp();
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                _funcs.AppendLine($"  {val} = load {volStr}{lt}, ptr {addr}{alignStr}");
                if (isArc) _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {val})");
                else if (HasStructArcFields(tr)) EmitRetainStructArcFields(tr, addr);
                if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
                var st = WidenToStackType(lt);
                Push(stack, new StackSlot(st, isArc), CoerceValue(val, lt, st, LlvmTypeMapper.IsUnsigned(tr)));
                return false;
            }

            case Code.Stind_I1: EmitStind(stack, "i8"); return false;
            case Code.Stind_I2: EmitStind(stack, "i16"); return false;
            case Code.Stind_I4: EmitStind(stack, "i32"); return false;
            case Code.Stind_I8: EmitStind(stack, "i64"); return false;
            case Code.Stind_R4: EmitStind(stack, "float"); return false;
            case Code.Stind_R8: EmitStind(stack, "double"); return false;
            case Code.Stind_I: EmitStind(stack, "ptr"); return false;
            case Code.Stind_Ref:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var (val, valSlot) = Pop(stack);
                var (addr, addrSlot) = Pop(stack);
                EnsureOwned(val, valSlot);
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                var old = NextTemp();
                _funcs.AppendLine($"  {old} = load ptr, ptr {addr}{alignStr}");
                _funcs.AppendLine($"  store {volStr}ptr {val}, ptr {addr}{alignStr}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
                if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
                return false;
            }
            case Code.Stobj:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(tr);
                bool isArc = TypeLayoutEngine.IsArcManaged(tr);
                var (val, valSlot) = Pop(stack);
                var (addr, addrSlot) = Pop(stack);
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                if (isArc)
                {
                    EnsureOwned(val, valSlot);
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load ptr, ptr {addr}{alignStr}");
                    _funcs.AppendLine($"  store {volStr}ptr {val}, ptr {addr}{alignStr}");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
                }
                else if (HasStructArcFields(tr))
                {
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load {lt}, ptr {addr}{alignStr}");
                    var coerced = CoerceValue(val, valSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(tr));
                    _funcs.AppendLine($"  store {volStr}{lt} {coerced}, ptr {addr}{alignStr}");
                    EmitReleaseStructValueArcFields(tr, old);
                }
                else
                {
                    var coerced = CoerceValue(val, valSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(tr));
                    _funcs.AppendLine($"  store {volStr}{lt} {coerced}, ptr {addr}{alignStr}");
                }
                if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
                return false;
            }

            case Code.Cpobj:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(tr);
                bool isArc = TypeLayoutEngine.IsArcManaged(tr);
                var (srcVal, srcSlot) = Pop(stack);
                var (dstVal, dstSlot) = Pop(stack);
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                var val = NextTemp();
                _funcs.AppendLine($"  {val} = load {volStr}{lt}, ptr {srcVal}{alignStr}");
                if (isArc)
                {
                    _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {val})");
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load ptr, ptr {dstVal}{alignStr}");
                    _funcs.AppendLine($"  store {volStr}ptr {val}, ptr {dstVal}{alignStr}");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
                }
                else if (HasStructArcFields(tr))
                {
                    EmitRetainStructArcFields(tr, srcVal);
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load {lt}, ptr {dstVal}{alignStr}");
                    _funcs.AppendLine($"  store {volStr}{lt} {val}, ptr {dstVal}{alignStr}");
                    EmitReleaseStructValueArcFields(tr, old);
                }
                else
                {
                    _funcs.AppendLine($"  store {volStr}{lt} {val}, ptr {dstVal}{alignStr}");
                }
                if (srcSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {srcVal})");
                if (dstSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {dstVal})");
                return false;
            }

            case Code.Initobj:
            {
                bool isVol = ConsumeVolatile();
                int? align = ConsumeUnaligned();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(tr);
                bool isArc = TypeLayoutEngine.IsArcManaged(tr);
                var (addr, addrSlot) = Pop(stack);
                var volStr = isVol ? "volatile " : "";
                var alignStr = align.HasValue ? $", align {align.Value}" : "";
                if (isArc)
                {
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load ptr, ptr {addr}{alignStr}");
                    _funcs.AppendLine($"  store {volStr}ptr null, ptr {addr}{alignStr}");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
                }
                else if (HasStructArcFields(tr))
                {
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load {lt}, ptr {addr}{alignStr}");
                    _funcs.AppendLine($"  store {volStr}{lt} {IrModuleContext.ZeroLiteral(lt)}, ptr {addr}{alignStr}");
                    EmitReleaseStructValueArcFields(tr, old);
                }
                else
                {
                    _funcs.AppendLine($"  store {volStr}{lt} {IrModuleContext.ZeroLiteral(lt)}, ptr {addr}{alignStr}");
                }
                if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
                return false;
            }

            case Code.Cpblk:
            {
                bool isVol = ConsumeVolatile();
                ConsumeUnaligned();
                var (sizeVal, sizeSlot) = Pop(stack);
                var (srcVal, srcSlot) = Pop(stack);
                var (dstVal, dstSlot) = Pop(stack);
                var size64 = CoerceValue(sizeVal, sizeSlot.LlvmType, "i64", unsigned: true);
                _mod.DeclareRaw("llvm.memcpy.p0.p0.i64", "declare void @llvm.memcpy.p0.p0.i64(ptr, ptr, i64, i1)");
                _funcs.AppendLine($"  call void @llvm.memcpy.p0.p0.i64(ptr {dstVal}, ptr {srcVal}, i64 {size64}, i1 {(isVol ? "true" : "false")})");
                if (srcSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {srcVal})");
                if (dstSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {dstVal})");
                return false;
            }

            case Code.Initblk:
            {
                bool isVol = ConsumeVolatile();
                ConsumeUnaligned();
                var (sizeVal, sizeSlot) = Pop(stack);
                var (fillVal, fillSlot) = Pop(stack);
                var (dstVal, dstSlot) = Pop(stack);
                var fill8 = CoerceValue(fillVal, fillSlot.LlvmType, "i8", unsigned: true);
                var size64 = CoerceValue(sizeVal, sizeSlot.LlvmType, "i64", unsigned: true);
                _mod.DeclareRaw("llvm.memset.p0.i64", "declare void @llvm.memset.p0.i64(ptr, i8, i64, i1)");
                _funcs.AppendLine($"  call void @llvm.memset.p0.i64(ptr {dstVal}, i8 {fill8}, i64 {size64}, i1 {(isVol ? "true" : "false")})");
                if (dstSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {dstVal})");
                return false;
            }

            case Code.Sizeof:
            {
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(tr);
                if (lt == "void")
                {
                    Push(stack, new StackSlot("i32", false), "0");
                    return false;
                }
                var szPtr = NextTemp();
                var sz64 = NextTemp();
                var sz32 = NextTemp();
                _funcs.AppendLine($"  {szPtr} = getelementptr {lt}, ptr null, i32 1");
                _funcs.AppendLine($"  {sz64} = ptrtoint ptr {szPtr} to i64");
                _funcs.AppendLine($"  {sz32} = trunc i64 {sz64} to i32");
                Push(stack, new StackSlot("i32", false), sz32);
                return false;
            }

            case Code.Ldtoken:
            {
                if (instr.Operand is TypeReference tokenType)
                {
                    var concreteToken = ctx.Substitute(tokenType);
                    var (typeGlobal, _) = _mod.GetOrCreateTypeGlobal(concreteToken);
                    Push(stack, new StackSlot("ptr", false, concreteToken), typeGlobal);
                    return false;
                }
                if (instr.Operand is FieldReference tokenField)
                {
                    var fd = tokenField.Resolve();
                    if (fd != null && fd.HasFieldRVA && fd.InitialValue != null)
                    {
                        var rvaGlobal = _mod.GetOrCreateRvaBlobGlobal(fd);
                        Push(stack, new StackSlot("ptr", false, tokenField.FieldType), rvaGlobal);
                    }
                    else
                    {
                        Push(stack, new StackSlot("ptr", false, tokenField.FieldType), "null");
                    }
                    return false;
                }
                if (instr.Operand is MethodReference tokenMethod)
                {
                    var md = tokenMethod.Resolve();
                    if (md != null && !md.IsAbstract)
                    {
                        var concreteDecl = ctx.Substitute(tokenMethod.DeclaringType);
                        var tArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                        TypeReference[] mArgs = tokenMethod is GenericInstanceMethod gim
                            ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
                            : [];
                        var specTarget = new SpecializedMethod(md, tArgs, mArgs);
                        var fnSym = "@" + _mod.ResolveMethodSymbol(specTarget);
                        Push(stack, new StackSlot("ptr", false), fnSym);
                    }
                    else
                    {
                        Push(stack, new StackSlot("ptr", false), "null");
                    }
                    return false;
                }
                throw new NotSupportedException($"Unsupported ldtoken operand: {instr.Operand}");
            }

            case Code.Localloc:
            {
                var (sizeVal, sizeSlot) = Pop(stack);
                var size64 = CoerceValue(sizeVal, sizeSlot.LlvmType, "i64", unsigned: true);
                var ptr = NextTemp();
                _funcs.AppendLine($"  {ptr} = alloca i8, i64 {size64}, align 16");
                if (def.Body.InitLocals)
                {
                    _mod.DeclareRaw("llvm.memset.p0.i64", "declare void @llvm.memset.p0.i64(ptr, i8, i64, i1)");
                    _funcs.AppendLine($"  call void @llvm.memset.p0.i64(ptr {ptr}, i8 0, i64 {size64}, i1 false)");
                }
                Push(stack, new StackSlot("ptr", false), ptr);
                return false;
            }

            // Arrays
            case Code.Newarr:
            {
                var rawElem = (TypeReference)instr.Operand;
                bool isSharedGenericElem = _mod.IsCanonTarget(_mod.ResolveMethodSymbol(method)) && ContainsAnyGenericParameter(rawElem);
                EmitNewarr(ctx.Substitute(rawElem), stack, skipRefCheck: isSharedGenericElem);
                return false;
            }
            case Code.Ldlen:
            {
                var (arrPtr, arrSlot) = Pop(stack);
                var len = NextTemp();
                _funcs.AppendLine($"  {len} = call i32 @illvm_array_length(ptr {arrPtr})");
                if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
                Push(stack, new StackSlot("i32", false), len);
                return false;
            }

            case Code.Ldelem_I1: EmitLdelem(stack, "i8", isArc: false, unsigned: false); return false;
            case Code.Ldelem_U1: EmitLdelem(stack, "i8", isArc: false, unsigned: true); return false;
            case Code.Ldelem_I2: EmitLdelem(stack, "i16", isArc: false, unsigned: false); return false;
            case Code.Ldelem_U2: EmitLdelem(stack, "i16", isArc: false, unsigned: true); return false;
            case Code.Ldelem_I4: EmitLdelem(stack, "i32", isArc: false, unsigned: false); return false;
            case Code.Ldelem_U4: EmitLdelem(stack, "i32", isArc: false, unsigned: true); return false;
            case Code.Ldelem_I8: EmitLdelem(stack, "i64", isArc: false, unsigned: false); return false;
            case Code.Ldelem_R4: EmitLdelem(stack, "float", isArc: false, unsigned: false); return false;
            case Code.Ldelem_R8: EmitLdelem(stack, "double", isArc: false, unsigned: false); return false;
            case Code.Ldelem_I: EmitLdelem(stack, "ptr", isArc: false, unsigned: false); return false;
            case Code.Ldelem_Ref: EmitLdelem(stack, "ptr", isArc: true, unsigned: false); return false;
            case Code.Ldelem_Any:
            {
                var elemType = ctx.Substitute((TypeReference)instr.Operand);
                EmitLdelem(stack, _types.MapType(elemType), TypeLayoutEngine.IsArcManaged(elemType), LlvmTypeMapper.IsUnsigned(elemType), elemType);
                return false;
            }

            case Code.Stelem_I1: EmitStelem(stack, "i8", isArc: false); return false;
            case Code.Stelem_I2: EmitStelem(stack, "i16", isArc: false); return false;
            case Code.Stelem_I4: EmitStelem(stack, "i32", isArc: false); return false;
            case Code.Stelem_I8: EmitStelem(stack, "i64", isArc: false); return false;
            case Code.Stelem_R4: EmitStelem(stack, "float", isArc: false); return false;
            case Code.Stelem_R8: EmitStelem(stack, "double", isArc: false); return false;
            case Code.Stelem_I: EmitStelem(stack, "ptr", isArc: false); return false;
            case Code.Stelem_Ref: EmitStelem(method, instr.Offset, stack, handlers, "ptr", isArc: true); return false;
            case Code.Stelem_Any:
            {
                var elemType = ctx.Substitute((TypeReference)instr.Operand);
                EmitStelem(method, instr.Offset, stack, handlers, _types.MapType(elemType), TypeLayoutEngine.IsArcManaged(elemType), elemType);
                return false;
            }
            case Code.Ldelema:
            {
                var elemType = ctx.Substitute((TypeReference)instr.Operand);
                var lt = _types.MapType(elemType);
                var (idxVal, idxSlot) = Pop(stack);
                var (arrPtr, arrSlot) = Pop(stack);
                var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);
                var basePtr = NextTemp();
                var elemPtr = NextTemp();
                _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
                _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {lt}, ptr {basePtr}, i64 {idx64}");
                if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
                Push(stack, new StackSlot("ptr", false), elemPtr);
                return false;
            }

            // Fields
            case Code.Ldfld: EmitLoadField((FieldReference)instr.Operand, ctx, stack); return false;
            case Code.Stfld: EmitStoreField((FieldReference)instr.Operand, ctx, stack); return false;
            case Code.Ldflda: EmitLoadFieldAddress((FieldReference)instr.Operand, ctx, stack); return false;
            case Code.Ldsfld: EmitLoadStaticField((FieldReference)instr.Operand, ctx, stack); return false;
            case Code.Stsfld: EmitStoreStaticField((FieldReference)instr.Operand, ctx, stack); return false;
            case Code.Ldsflda:
            {
                var fr = (FieldReference)instr.Operand;
                var fd = fr.Resolve()!;
                var decl = ctx.Substitute(fr.DeclaringType);
                var ensureCctor = _mod.GetCctorEnsureHelper(decl);
                if (ensureCctor != null)
                    _funcs.AppendLine($"  call void @{ensureCctor}(ptr swifterror %eh.err)");
                Push(stack, new StackSlot("ptr", false), LlvmTypeMapper.MangleStaticFieldName(decl, fd));
                return false;
            }

            case Code.Newobj:
            {
                var ctorRef = (MethodReference)instr.Operand;
                EmitNewobj(instr.Offset, ctorRef, ctx, stack);
                if (!IsNewobjNoThrow(ctorRef, ctx) && !CanElideTailExceptionCheck(instructions, instrIndex, stack, handlers, _types.MapType(ctx.Substitute(def.ReturnType))))
                    EmitCheckExceptionAfterCall(method, instr.Offset, stack, handlers);
                return false;
            }

            // Stack
            case Code.Pop:
            {
                var (val, slot) = Pop(stack);
                if (slot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
                else if (LlvmTypeMapper.IsAggregate(slot.LlvmType))
                {
                    var layout = _types.TryGetLayoutByLlvmName(slot.LlvmType);
                    if (layout != null && layout.IsValueType)
                    {
                        var tr = MakeTypeRef(layout.SpecType);
                        if (HasStructArcFields(tr))
                            EmitReleaseStructValueArcFields(tr, val);
                    }
                }
                return false;
            }
            case Code.Dup:
            {
                var (val, slot) = Pop(stack);
                if (slot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {val})");
                else if (LlvmTypeMapper.IsAggregate(slot.LlvmType))
                {
                    var layout = _types.TryGetLayoutByLlvmName(slot.LlvmType);
                    if (layout != null && layout.IsValueType)
                    {
                        var tr = MakeTypeRef(layout.SpecType);
                        if (HasStructArcFields(tr))
                        {
                            var tmp = NextTemp();
                            _funcs.AppendLine($"  {tmp} = alloca {slot.LlvmType}");
                            _funcs.AppendLine($"  store {slot.LlvmType} {val}, ptr {tmp}");
                            EmitRetainStructArcFields(tr, tmp);
                        }
                    }
                }
                Push(stack, slot, val);
                Push(stack, slot, val);
                return false;
            }

            // Arithmetic & Bitwise
            case Code.Add: case Code.Add_Ovf: case Code.Add_Ovf_Un: EmitBinaryOp(stack, "add", "fadd"); return false;
            case Code.Sub: case Code.Sub_Ovf: case Code.Sub_Ovf_Un: EmitBinaryOp(stack, "sub", "fsub"); return false;
            case Code.Mul: case Code.Mul_Ovf: case Code.Mul_Ovf_Un: EmitBinaryOp(stack, "mul", "fmul"); return false;
            case Code.Div: EmitBinaryOp(stack, "sdiv", "fdiv"); return false;
            case Code.Div_Un: EmitBinaryOp(stack, "udiv", "fdiv"); return false;
            case Code.Rem: EmitBinaryOp(stack, "srem", "frem"); return false;
            case Code.Rem_Un: EmitBinaryOp(stack, "urem", "frem"); return false;
            case Code.And: EmitBinaryOp(stack, "and", null); return false;
            case Code.Or: EmitBinaryOp(stack, "or", null); return false;
            case Code.Xor: EmitBinaryOp(stack, "xor", null); return false;
            case Code.Shl: EmitShiftOp(stack, "shl"); return false;
            case Code.Shr: EmitShiftOp(stack, "ashr"); return false;
            case Code.Shr_Un: EmitShiftOp(stack, "lshr"); return false;
            case Code.Neg:
            {
                var (v, slot) = Pop(stack);
                if (slot.LlvmType == "ptr")
                {
                    var i64 = NextTemp();
                    var neg = NextTemp();
                    var p = NextTemp();
                    _funcs.AppendLine($"  {i64} = ptrtoint ptr {v} to i64");
                    _funcs.AppendLine($"  {neg} = sub i64 0, {i64}");
                    _funcs.AppendLine($"  {p} = inttoptr i64 {neg} to ptr");
                    Push(stack, new StackSlot("ptr", false), p);
                    return false;
                }
                var tmp = NextTemp();
                _funcs.AppendLine(LlvmTypeMapper.IsFloatingPoint(slot.LlvmType)
                    ? $"  {tmp} = fneg {slot.LlvmType} {v}"
                    : $"  {tmp} = sub {slot.LlvmType} 0, {v}");
                Push(stack, slot, tmp);
                return false;
            }
            case Code.Not:
            {
                var (v, slot) = Pop(stack);
                if (slot.LlvmType == "ptr")
                {
                    var i64 = NextTemp();
                    var inv = NextTemp();
                    var p = NextTemp();
                    _funcs.AppendLine($"  {i64} = ptrtoint ptr {v} to i64");
                    _funcs.AppendLine($"  {inv} = xor i64 {i64}, -1");
                    _funcs.AppendLine($"  {p} = inttoptr i64 {inv} to ptr");
                    Push(stack, new StackSlot("ptr", false), p);
                    return false;
                }
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = xor {slot.LlvmType} {v}, -1");
                Push(stack, slot, tmp);
                return false;
            }

            // Conversions
            case Code.Conv_I1: case Code.Conv_Ovf_I1: case Code.Conv_Ovf_I1_Un: EmitIntConv(stack, "i8", signed: true, widenToI32: true); return false;
            case Code.Conv_U1: case Code.Conv_Ovf_U1: case Code.Conv_Ovf_U1_Un: EmitIntConv(stack, "i8", signed: false, widenToI32: true); return false;
            case Code.Conv_I2: case Code.Conv_Ovf_I2: case Code.Conv_Ovf_I2_Un: EmitIntConv(stack, "i16", signed: true, widenToI32: true); return false;
            case Code.Conv_U2: case Code.Conv_Ovf_U2: case Code.Conv_Ovf_U2_Un: EmitIntConv(stack, "i16", signed: false, widenToI32: true); return false;
            case Code.Conv_I4: case Code.Conv_Ovf_I4: case Code.Conv_Ovf_I4_Un: EmitIntConv(stack, "i32", signed: true, widenToI32: false); return false;
            case Code.Conv_U4: case Code.Conv_Ovf_U4: case Code.Conv_Ovf_U4_Un: EmitIntConv(stack, "i32", signed: false, widenToI32: false); return false;
            case Code.Conv_I8: case Code.Conv_Ovf_I8: case Code.Conv_Ovf_I8_Un: EmitIntConv(stack, "i64", signed: true, widenToI32: false); return false;
            case Code.Conv_U8: case Code.Conv_Ovf_U8: case Code.Conv_Ovf_U8_Un: EmitIntConv(stack, "i64", signed: false, widenToI32: false); return false;
            case Code.Conv_I: case Code.Conv_Ovf_I: case Code.Conv_Ovf_I_Un: EmitNativePtrConv(stack, signed: true); return false;
            case Code.Conv_U: case Code.Conv_Ovf_U: case Code.Conv_Ovf_U_Un: EmitNativePtrConv(stack, signed: false); return false;
            case Code.Conv_R4: EmitFloatConv(stack, "float", unsigned: false); return false;
            case Code.Conv_R8: EmitFloatConv(stack, "double", unsigned: false); return false;
            case Code.Conv_R_Un: EmitFloatConv(stack, "double", unsigned: true); return false;

            // Comparisons
            case Code.Ceq: EmitCompare(stack, "eq", "oeq"); return false;
            case Code.Cgt: EmitCompare(stack, "sgt", "ogt"); return false;
            case Code.Cgt_Un: EmitCompare(stack, "ugt", "ugt"); return false;
            case Code.Clt: EmitCompare(stack, "slt", "olt"); return false;
            case Code.Clt_Un: EmitCompare(stack, "ult", "ult"); return false;

            // Branches & Switch
            case Code.Br:
            case Code.Br_S:
                MaterializeBorrowedStack(stack);
                _funcs.AppendLine($"  br label %bb_{((Instruction)instr.Operand).Offset:X}");
                return true;
            case Code.Brtrue:
            case Code.Brtrue_S: return EmitCondBranch(instr, stack, branchIfTrue: true);
            case Code.Brfalse:
            case Code.Brfalse_S: return EmitCondBranch(instr, stack, branchIfTrue: false);
            case Code.Beq:
            case Code.Beq_S: return EmitBinaryBranch(instr, stack, "eq", "oeq");
            case Code.Bne_Un:
            case Code.Bne_Un_S: return EmitBinaryBranch(instr, stack, "ne", "une");
            case Code.Blt:
            case Code.Blt_S: return EmitBinaryBranch(instr, stack, "slt", "olt");
            case Code.Blt_Un:
            case Code.Blt_Un_S: return EmitBinaryBranch(instr, stack, "ult", "ult");
            case Code.Ble:
            case Code.Ble_S: return EmitBinaryBranch(instr, stack, "sle", "ole");
            case Code.Ble_Un:
            case Code.Ble_Un_S: return EmitBinaryBranch(instr, stack, "ule", "ule");
            case Code.Bgt:
            case Code.Bgt_S: return EmitBinaryBranch(instr, stack, "sgt", "ogt");
            case Code.Bgt_Un:
            case Code.Bgt_Un_S: return EmitBinaryBranch(instr, stack, "ugt", "ugt");
            case Code.Bge:
            case Code.Bge_S: return EmitBinaryBranch(instr, stack, "sge", "oge");
            case Code.Bge_Un:
            case Code.Bge_Un_S: return EmitBinaryBranch(instr, stack, "uge", "uge");
            case Code.Switch:
            {
                var targets = (Instruction[])instr.Operand;
                var nextOffset = instr.Next.Offset;
                var (val, valSlot) = Pop(stack);
                var idx32 = CoerceValue(val, valSlot.LlvmType, "i32", unsigned: true);
                MaterializeBorrowedStack(stack);
                _funcs.AppendLine($"  switch i32 {idx32}, label %bb_{nextOffset:X} [");
                for (int i = 0; i < targets.Length; i++)
                    _funcs.AppendLine($"    i32 {i}, label %bb_{targets[i].Offset:X}");
                _funcs.AppendLine("  ]");
                return true;
            }

            // Calls & Return
            case Code.Constrained:
                _constrainedType = ctx.Substitute((TypeReference)instr.Operand);
                return false;
            case Code.Call:
                if (EmitCall((MethodReference)instr.Operand, ctx, stack, isVirtualCall: false, instr) &&
                    !CanElideTailExceptionCheck(instructions, instrIndex, stack, handlers, _types.MapType(ctx.Substitute(def.ReturnType))))
                    EmitCheckExceptionAfterCall(method, instr.Offset, stack, handlers);
                return false;
            case Code.Callvirt:
                if (EmitCall((MethodReference)instr.Operand, ctx, stack, isVirtualCall: true, instr) &&
                    !CanElideTailExceptionCheck(instructions, instrIndex, stack, handlers, _types.MapType(ctx.Substitute(def.ReturnType))))
                    EmitCheckExceptionAfterCall(method, instr.Offset, stack, handlers);
                return false;
            case Code.Calli:
                if (EmitCalli((CallSite)instr.Operand, ctx, stack) &&
                    !CanElideTailExceptionCheck(instructions, instrIndex, stack, handlers, _types.MapType(ctx.Substitute(def.ReturnType))))
                    EmitCheckExceptionAfterCall(method, instr.Offset, stack, handlers);
                return false;
            case Code.Ret:
            {
                var concreteRet = ctx.Substitute(def.ReturnType);
                var retType = _types.MapType(concreteRet);
                if (_useSharedEpilogue)
                {
                    _emittedSharedEpilogueJump = true;
                    if (retType != "void")
                    {
                        var (val, valSlot) = Pop(stack);
                        if (TypeLayoutEngine.IsArcManaged(concreteRet))
                            EnsureOwned(val, valSlot);
                        var coerced = CoerceValue(val, valSlot.LlvmType, retType, LlvmTypeMapper.IsUnsigned(concreteRet));
                        _funcs.AppendLine($"  store {retType} {coerced}, ptr %ret.slot");
                    }
                    _funcs.AppendLine("  br label %bb_epilogue");
                }
                else if (retType == "void")
                {
                    EmitReleaseAllSlots(method);
                    _funcs.AppendLine("  ret void");
                }
                else
                {
                    var (val, valSlot) = Pop(stack);
                    if (TypeLayoutEngine.IsArcManaged(concreteRet))
                        EnsureOwned(val, valSlot);
                    var coerced = CoerceValue(val, valSlot.LlvmType, retType, LlvmTypeMapper.IsUnsigned(concreteRet));
                    EmitReleaseAllSlots(method);
                    _funcs.AppendLine($"  ret {retType} {coerced}");
                }
                return true;
            }

            default:
                throw new NotSupportedException(
                    $"IL opcode '{instr.OpCode.Name}' at IL_{instr.Offset:X4} in '{method.Key}' is not implemented yet.");
        }
    }

    private static bool ContainsAnyGenericParameter(TypeReference tr)
    {
        if (tr.IsGenericParameter) return true;
        if (tr is GenericInstanceType git)
        {
            foreach (var a in git.GenericArguments)
                if (ContainsAnyGenericParameter(a)) return true;
        }
        if (tr is TypeSpecification ts)
            return ContainsAnyGenericParameter(ts.ElementType);
        return false;
    }

    private void EmitNewarr(TypeReference elemType, List<StackSlot> stack, bool skipRefCheck = false)
    {
        var elemLlvm = _types.MapType(elemType);
        bool isArcElem = TypeLayoutEngine.IsArcManaged(elemType);
        var (lenVal, lenSlot) = Pop(stack);
        var len32 = CoerceValue(lenVal, lenSlot.LlvmType, "i32", unsigned: false);

        var szPtr = NextTemp();
        var sz64 = NextTemp();
        var sz32 = NextTemp();
        var arr = NextTemp();
        _funcs.AppendLine($"  {szPtr} = getelementptr {elemLlvm}, ptr null, i32 1");
        _funcs.AppendLine($"  {sz64} = ptrtoint ptr {szPtr} to i64");
        _funcs.AppendLine($"  {sz32} = trunc i64 {sz64} to i32");
        if (!isArcElem && elemType != null && TypeLayoutEngine.IsUserStruct(elemType) && HasStructArcFields(elemType))
        {
            var (retainSym, releaseSym) = _mod.GetOrEmitArrayStructHelpers(elemType);
            _funcs.AppendLine($"  {arr} = call ptr @illvm_array_alloc_ex(i32 {len32}, i32 {sz32}, ptr @{retainSym}, ptr @{releaseSym})");
        }
        else if (!skipRefCheck && isArcElem && elemType != null && elemType.FullName != "System.Object" && !elemType.IsArray && !elemType.IsGenericParameter
            && elemType.Resolve() is { IsInterface: false } elemDef && !TypeLayoutEngine.IsDelegateType(elemDef))
        {
            var checkSym = _mod.GetOrEmitArrayElemCheckHelper(elemType);
            _funcs.AppendLine($"  {arr} = call ptr @illvm_array_alloc_ref(i32 {len32}, i32 {sz32}, ptr @{checkSym})");
        }
        else if (!isArcElem && elemType != null && IrModuleContext.GetValueArrayElemTypeTag(elemType) is long primTag && primTag != 0L)
        {
            var tagPtr = NextTemp();
            _funcs.AppendLine($"  {tagPtr} = inttoptr i64 {primTag} to ptr");
            _funcs.AppendLine($"  {arr} = call ptr @illvm_array_alloc_ex(i32 {len32}, i32 {sz32}, ptr {tagPtr}, ptr null)");
        }
        else
        {
            _funcs.AppendLine($"  {arr} = call ptr @illvm_array_alloc(i32 {len32}, i32 {sz32}, i32 {(isArcElem ? 1 : 0)})");
        }
        Push(stack, new StackSlot("ptr", true), arr);
    }

    private void EmitLdelem(List<StackSlot> stack, string elemLlvm, bool isArc, bool unsigned, TypeReference? elemType = null)
    {
        var (idxVal, idxSlot) = Pop(stack);
        var (arrPtr, arrSlot) = Pop(stack);
        var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);
        var basePtr = NextTemp();
        var elemPtr = NextTemp();
        var loaded = NextTemp();
        _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
        _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {elemLlvm}, ptr {basePtr}, i64 {idx64}");
        _funcs.AppendLine($"  {loaded} = load {elemLlvm}, ptr {elemPtr}");

        if (isArc) _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
        else if (elemType != null && LlvmTypeMapper.IsAggregate(elemLlvm) && HasStructArcFields(elemType))
            EmitRetainStructArcFields(elemType, elemPtr);
        if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");

        var st = WidenToStackType(elemLlvm);
        Push(stack, new StackSlot(st, isArc), CoerceValue(loaded, elemLlvm, st, unsigned));
    }

    private void EmitStelem(List<StackSlot> stack, string elemLlvm, bool isArc, TypeReference? elemType = null)
        => EmitStelem(default!, 0, stack, [], elemLlvm, isArc, elemType);

    private void EmitStelem(
        SpecializedMethod method,
        int ilOffset,
        List<StackSlot> stack,
        List<ExceptionHandler> handlers,
        string elemLlvm,
        bool isArc,
        TypeReference? elemType = null)
    {
        var (val, valSlot) = Pop(stack);
        var (idxVal, idxSlot) = Pop(stack);
        var (arrPtr, arrSlot) = Pop(stack);
        var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);

        if (isArc)
        {
            EnsureOwned(val, valSlot);
            var intrinsicsType = method.Definition.Module.TypeSystem.Object.Resolve()?.Module.GetType("System.Runtime.CompilerServices.CompilerIntrinsics");
            var throwMismatch = intrinsicsType?.Methods.FirstOrDefault(m => m.IsStatic && m.Name == "ThrowArrayTypeMismatch");
            if (throwMismatch != null)
            {
                int id = _nextLabelId++;
                var chk = NextTemp();
                _funcs.AppendLine($"  {chk} = call i32 @illvm_array_check_elem(ptr {arrPtr}, ptr {val})");
                var okBool = NextTemp();
                _funcs.AppendLine($"  {okBool} = icmp ne i32 {chk}, 0");
                _funcs.AppendLine($"  br i1 {okBool}, label %bb_stelem_ok_{id}, label %bb_stelem_bad_{id}");
                _funcs.AppendLine($"bb_stelem_bad_{id}:");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
                if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
                var throwSym = _mod.ResolveMethodSymbol(new SpecializedMethod(throwMismatch, [], []));
                _funcs.AppendLine($"  call void @{throwSym}(ptr swifterror %eh.err)");
                EmitCheckExceptionAfterCall(method, ilOffset, stack, handlers);
                _funcs.AppendLine("  unreachable");
                _funcs.AppendLine($"bb_stelem_ok_{id}:");
            }
            var basePtr = NextTemp();
            var elemPtr = NextTemp();
            _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
            _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {elemLlvm}, ptr {basePtr}, i64 {idx64}");
            var old = NextTemp();
            _funcs.AppendLine($"  {old} = load ptr, ptr {elemPtr}");
            _funcs.AppendLine($"  store ptr {val}, ptr {elemPtr}");
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
            if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
            return;
        }

        var bPtr = NextTemp();
        var ePtr = NextTemp();
        _funcs.AppendLine($"  {bPtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
        _funcs.AppendLine($"  {ePtr} = getelementptr inbounds {elemLlvm}, ptr {bPtr}, i64 {idx64}");

        if (elemType != null && LlvmTypeMapper.IsAggregate(elemLlvm) && HasStructArcFields(elemType))
        {
            var old = NextTemp();
            var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, unsigned: false);
            _funcs.AppendLine($"  {old} = load {elemLlvm}, ptr {ePtr}");
            _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {ePtr}");
            EmitReleaseStructValueArcFields(elemType, old);
        }
        else
        {
            var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, unsigned: false);
            _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {ePtr}");
        }

        if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
    }

    private void EmitNewobj(int ilOffset, MethodReference ctorRef, GenericContext ctx, List<StackSlot> stack)
    {
        // 多维数组构造：newobj T[0...,0...]::.ctor(int32 d0, int32 d1, ...)
        if (ctx.Substitute(ctorRef.DeclaringType) is ArrayType mdArr && mdArr.Rank >= 2)
        {
            EmitMdArrayCtor(mdArr, ctorRef.Parameters.Count, stack);
            return;
        }

        var ctorDef = ctorRef.Resolve()
            ?? throw new InvalidOperationException($"Cannot resolve constructor '{ctorRef.FullName}'.");
        var concreteDecl = ctx.Substitute(ctorRef.DeclaringType);
        var ensureNewCctor = _mod.GetCctorEnsureHelper(concreteDecl);
        if (ensureNewCctor != null)
            _funcs.AppendLine($"  call void @{ensureNewCctor}(ptr swifterror %eh.err)");
        var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
        var specCtor = new SpecializedMethod(ctorDef, typeArgs, []);

        // 字符串构造函数特化：new string(char, int) / new string(char[]) / new string(char[], int, int)
        if (ctorDef.DeclaringType.FullName == "System.String")
        {
            int pCount = ctorDef.Parameters.Count;
            var args = new (string Val, StackSlot Slot)[pCount];
            for (int i = pCount - 1; i >= 0; i--) args[i] = Pop(stack);

            string strObj = NextTemp();
            if (pCount == 2 && ctorDef.Parameters[0].ParameterType.MetadataType == MetadataType.Char)
            {
                var ch = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "i32", unsigned: true);
                var cnt = CoerceValue(args[1].Val, args[1].Slot.LlvmType, "i32", unsigned: false);
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_char_count(i32 {ch}, i32 {cnt})");
            }
            else if (pCount == 1 && ctorDef.Parameters[0].ParameterType.IsArray)
            {
                var len = NextTemp();
                _funcs.AppendLine($"  {len} = call i32 @illvm_array_length(ptr {args[0].Val})");
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_chars(ptr {args[0].Val}, i32 0, i32 {len})");
                if (args[0].Slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {args[0].Val})");
            }
            else if (pCount == 3 && ctorDef.Parameters[0].ParameterType.IsArray)
            {
                var st = CoerceValue(args[1].Val, args[1].Slot.LlvmType, "i32", unsigned: false);
                var ln = CoerceValue(args[2].Val, args[2].Slot.LlvmType, "i32", unsigned: false);
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_chars(ptr {args[0].Val}, i32 {st}, i32 {ln})");
                if (args[0].Slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {args[0].Val})");
            }
            else if (pCount == 1 && ctorDef.Parameters[0].ParameterType.Name.StartsWith("ReadOnlySpan"))
            {
                var spanType = ctorDef.Parameters[0].ParameterType;
                var spanLlvm = args[0].Slot.LlvmType;
                var ptr = NextTemp();
                var ln = NextTemp();
                _funcs.AppendLine($"  {ptr} = extractvalue {spanLlvm} {args[0].Val}, 1");
                _funcs.AppendLine($"  {ln} = extractvalue {spanLlvm} {args[0].Val}, 2");
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_utf16(ptr {ptr}, i32 {ln})");
                EmitReleaseStructValueArcFields(spanType, args[0].Val);
            }
            else if (pCount == 1 && ctorDef.Parameters[0].ParameterType is PointerType ptrChar1 && ptrChar1.ElementType.MetadataType == MetadataType.Char)
            {
                var p = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "ptr", unsigned: true);
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_utf16(ptr {p}, i32 -1)");
            }
            else if (pCount == 3 && ctorDef.Parameters[0].ParameterType is PointerType ptrChar3 && ptrChar3.ElementType.MetadataType == MetadataType.Char)
            {
                var p = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "ptr", unsigned: true);
                var st64 = CoerceValue(args[1].Val, args[1].Slot.LlvmType, "i64", unsigned: false);
                var ln = CoerceValue(args[2].Val, args[2].Slot.LlvmType, "i32", unsigned: false);
                var pOff = NextTemp();
                _funcs.AppendLine($"  {pOff} = getelementptr i16, ptr {p}, i64 {st64}");
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_utf16(ptr {pOff}, i32 {ln})");
            }
            else if (pCount == 1 && ctorDef.Parameters[0].ParameterType is PointerType ptrSByte1 && ptrSByte1.ElementType.MetadataType == MetadataType.SByte)
            {
                var p = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "ptr", unsigned: true);
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_marshal_ansi_to_str(ptr {p})");
            }
            else if (pCount == 3 && ctorDef.Parameters[0].ParameterType is PointerType ptrSByte3 && ptrSByte3.ElementType.MetadataType == MetadataType.SByte)
            {
                var p = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "ptr", unsigned: true);
                var st64 = CoerceValue(args[1].Val, args[1].Slot.LlvmType, "i64", unsigned: false);
                var ln = CoerceValue(args[2].Val, args[2].Slot.LlvmType, "i32", unsigned: false);
                var pOff = NextTemp();
                _funcs.AppendLine($"  {pOff} = getelementptr i8, ptr {p}, i64 {st64}");
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_marshal_ansi_to_str_len(ptr {pOff}, i32 {ln})");
            }
            else if (pCount == 4 && ctorDef.Parameters[0].ParameterType is PointerType ptrSByte4 && ptrSByte4.ElementType.MetadataType == MetadataType.SByte)
            {
                var helperDef = ctorDef.DeclaringType.Methods.FirstOrDefault(m => m.Name == "CreateFromSByte");
                var p = CoerceValue(args[0].Val, args[0].Slot.LlvmType, "ptr", unsigned: true);
                var st = CoerceValue(args[1].Val, args[1].Slot.LlvmType, "i32", unsigned: false);
                var ln = CoerceValue(args[2].Val, args[2].Slot.LlvmType, "i32", unsigned: false);
                var enc = CoerceValue(args[3].Val, args[3].Slot.LlvmType, "ptr", unsigned: true);
                if (helperDef != null)
                {
                    var sym = LlvmTypeMapper.MangleMethodName(new SpecializedMethod(helperDef, [], []));
                    _funcs.AppendLine($"  {strObj} = call ptr @{sym}(ptr {p}, i32 {st}, i32 {ln}, ptr {enc}, ptr swifterror %eh.err)");
                }
                else
                {
                    var st64 = CoerceValue(st, "i32", "i64", unsigned: false);
                    var pOff = NextTemp();
                    _funcs.AppendLine($"  {pOff} = getelementptr i8, ptr {p}, i64 {st64}");
                    _funcs.AppendLine($"  {strObj} = call ptr @illvm_marshal_ansi_to_str_len(ptr {pOff}, i32 {ln})");
                }
                if (args[3].Slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {args[3].Val})");
            }
            else
            {
                _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_char_count(i32 0, i32 0)");
            }
            Push(stack, new StackSlot("ptr", true), strObj);
            return;
        }

        // 委托对象构造：new Delegate(object target, IntPtr fnPtr) -> 分配 %IllvmDelegate
        if (TypeLayoutEngine.IsDelegateType(ctorDef.DeclaringType))
        {
            var (fnPtrVal, _) = Pop(stack);
            var (targetVal, targetSlot) = Pop(stack); // 若为借用引用则先 retain 转为 +1 所有权再转入委托
            EnsureOwned(targetVal, targetSlot);
            var dlg = NextTemp();
            _funcs.AppendLine($"  {dlg} = call ptr @illvm_delegate_alloc(ptr {targetVal}, ptr {fnPtrVal})");
            Push(stack, new StackSlot("ptr", true), dlg);
            return;
        }

        if (ctorDef.DeclaringType.FullName is "System.IntPtr" or "System.UIntPtr" && ctorDef.Parameters.Count == 1)
        {
            var (argVal, argSlot) = Pop(stack);
            var pt = specCtor.Context.Substitute(ctorDef.Parameters[0].ParameterType);
            var ptrVal = CoerceValue(argVal, argSlot.LlvmType, "ptr", LlvmTypeMapper.IsUnsigned(pt));
            Push(stack, new StackSlot("ptr", false), ptrVal);
            return;
        }

        var layout = _types.GetOrCreateLayout(concreteDecl);

        int argCount = ctorDef.Parameters.Count;
        var popped = new (string Val, StackSlot Slot)[argCount];
        for (int i = argCount - 1; i >= 0; i--)
            popped[i] = Pop(stack);

        if (layout.IsValueType)
        {
            var tmpStruct = NextTemp();
            _funcs.AppendLine($"  {tmpStruct} = alloca {layout.LlvmTypeName}");
            _funcs.AppendLine($"  store {layout.LlvmTypeName} zeroinitializer, ptr {tmpStruct}");

            var formattedArgs = new List<string> { $"ptr {tmpStruct}" };
            for (int i = 0; i < argCount; i++)
            {
                var pt = specCtor.Context.Substitute(ctorDef.Parameters[i].ParameterType);
                var expected = _types.MapType(pt);
                var coerced = CoerceValue(popped[i].Val, popped[i].Slot.LlvmType, expected, LlvmTypeMapper.IsUnsigned(pt));
                formattedArgs.Add($"{expected} {coerced}");
            }

            formattedArgs.Add("ptr swifterror %eh.err");
            _funcs.AppendLine($"  call void @{_mod.ResolveMethodSymbol(specCtor)}({string.Join(", ", formattedArgs)})");
            for (int i = 0; i < argCount; i++)
            {
                if (popped[i].Slot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {popped[i].Val})");
                else
                {
                    var pt = specCtor.Context.Substitute(ctorDef.Parameters[i].ParameterType);
                    if (HasStructArcFields(pt))
                        EmitReleaseStructValueArcFields(pt, popped[i].Val);
                }
            }

            var loaded = NextTemp();
            _funcs.AppendLine($"  {loaded} = load {layout.LlvmTypeName}, ptr {tmpStruct}");
            Push(stack, new StackSlot(layout.LlvmTypeName, false), loaded);
        }
        else
        {
            string obj;
            if (_stackNewobjSlots.TryGetValue(ilOffset, out var stackLayout))
            {
                // 逃逸分析命中：降级为栈分配（alloca），零堆分配、零原子 ARC 计数
                obj = $"%ea.{ilOffset:X}";

                // 若在循环中重用同一栈槽位，先确定性析构上一轮迭代的对象
                bool stackHasDtorWork = _mod.HasDestructorWork(stackLayout);
                var stackDisposeMethod = InterfaceDispatchResolver.FindDisposeMethod(stackLayout.SpecType);
                if (stackHasDtorWork || stackDisposeMethod != null)
                {
                    var wasInit = NextTemp();
                    var reinitDtor = $"ea_reinit_dtor_{_nextLabelId++}";
                    var reinitCont = $"ea_reinit_cont_{_nextLabelId++}";
                    _funcs.AppendLine($"  {wasInit} = load i1, ptr %ea.{ilOffset:X}.init");
                    _funcs.AppendLine($"  br i1 {wasInit}, label %{reinitDtor}, label %{reinitCont}");
                    _funcs.AppendLine($"{reinitDtor}:");
                    if (stackDisposeMethod != null)
                        _funcs.AppendLine($"  call void @{_mod.ResolveMethodSymbol(stackDisposeMethod)}(ptr {obj}, ptr swifterror %eh.err)");
                    if (stackHasDtorWork)
                        _funcs.AppendLine($"  call void @{stackLayout.DestroyFunctionName}(ptr {obj})");
                    _funcs.AppendLine($"  store i1 false, ptr %ea.{ilOffset:X}.init");
                    _funcs.AppendLine($"  br label %{reinitCont}");
                    _funcs.AppendLine($"{reinitCont}:");
                }

                // 清零对象内存并写入常驻对象头（ref_count = -1，使 retain/release 变为零副作用）
                _funcs.AppendLine($"  store {stackLayout.LlvmTypeName} zeroinitializer, ptr {obj}");
                var hdrVt = NextTemp();
                var hdrRc = NextTemp();
                var hdrWc = NextTemp();
                _funcs.AppendLine($"  {hdrVt} = getelementptr inbounds %IllvmObjectHeader, ptr {obj}, i32 0, i32 0");
                _funcs.AppendLine($"  store ptr {stackLayout.VTableGlobalName}, ptr {hdrVt}");
                _funcs.AppendLine($"  {hdrRc} = getelementptr inbounds %IllvmObjectHeader, ptr {obj}, i32 0, i32 1");
                _funcs.AppendLine($"  store i32 -1, ptr {hdrRc}");
                _funcs.AppendLine($"  {hdrWc} = getelementptr inbounds %IllvmObjectHeader, ptr {obj}, i32 0, i32 2");
                _funcs.AppendLine($"  store i32 1, ptr {hdrWc}");
                _funcs.AppendLine($"  store i1 true, ptr %ea.{ilOffset:X}.init");
            }
            else
            {
                var szPtr = NextTemp();
                var sz = NextTemp();
                obj = NextTemp();
                _funcs.AppendLine($"  {szPtr} = getelementptr {layout.LlvmTypeName}, ptr null, i32 1");
                _funcs.AppendLine($"  {sz} = ptrtoint ptr {szPtr} to i64");
                var allocFn = (_ownership != null && _ownership.IsGroupRcType(layout.SpecType))
                    ? "@illvm_cwso_alloc"
                    : "@illvm_arc_alloc";
                _funcs.AppendLine($"  {obj} = call ptr {allocFn}(i64 {sz}, ptr {layout.VTableGlobalName})");
            }

            var formattedArgs = new List<string> { $"ptr {obj}" };
            for (int i = 0; i < argCount; i++)
            {
                var pt = specCtor.Context.Substitute(ctorDef.Parameters[i].ParameterType);
                var expected = _types.MapType(pt);
                var coerced = CoerceValue(popped[i].Val, popped[i].Slot.LlvmType, expected, LlvmTypeMapper.IsUnsigned(pt));
                formattedArgs.Add($"{expected} {coerced}");
            }

            formattedArgs.Add("ptr swifterror %eh.err");
            _funcs.AppendLine($"  call void @{_mod.ResolveMethodSymbol(specCtor)}({string.Join(", ", formattedArgs)})");
            for (int i = 0; i < argCount; i++)
            {
                if (popped[i].Slot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {popped[i].Val})");
                else
                {
                    var pt = specCtor.Context.Substitute(ctorDef.Parameters[i].ParameterType);
                    if (HasStructArcFields(pt))
                        EmitReleaseStructValueArcFields(pt, popped[i].Val);
                }
            }

            Push(stack, new StackSlot("ptr", true), obj);
        }
    }

    private void EmitLoadField(FieldReference fieldRef, GenericContext ctx, List<StackSlot> stack)
    {
        bool isVol = ConsumeVolatile();
        int? align = ConsumeUnaligned();
        var fieldInfo = _types.ResolveField(fieldRef, ctx);
        var concreteDecl = ctx.Substitute(fieldRef.DeclaringType);
        var declLayout = _types.GetOrCreateLayout(concreteDecl);
        var (targetVal, targetSlot) = Pop(stack);

        string loaded;
        bool targetIsByValStruct = declLayout.IsValueType && targetSlot.LlvmType == declLayout.LlvmTypeName;
        if (targetIsByValStruct)
        {
            loaded = NextTemp();
            _funcs.AppendLine($"  {loaded} = extractvalue {declLayout.LlvmTypeName} {targetVal}, {fieldInfo.LlvmFieldIndex}");
        }
        else
        {
            var fp = NextTemp();
            loaded = NextTemp();
            var volStr = isVol ? "volatile " : "";
            var alignStr = align.HasValue ? $", align {align.Value}" : "";
            _funcs.AppendLine($"  {fp} = getelementptr inbounds {declLayout.LlvmTypeName}, ptr {targetVal}, i32 0, i32 {fieldInfo.LlvmFieldIndex}");
            _funcs.AppendLine($"  {loaded} = load {volStr}{fieldInfo.LlvmType}, ptr {fp}{alignStr}");
        }

        // 先 retain 被读取的字段（ARC 对象或含 ARC 字段的 struct），再 release 源对象/源 struct 副本。
        // 优化：若源对象为借用引用（只读参数或未取地址局部）且字段为 initonly（readonly）且当前非构造函数，
        // 源对象存活期间该字段不可变，可直接按借用语义压栈，省去 retain + release。
        bool borrowLoadedField = fieldInfo.IsArcManaged &&
            fieldInfo.Field.IsInitOnly &&
            !_currentMethodIsCtor &&
            !declLayout.IsValueType &&
            targetSlot.IsBorrowed;

        if (fieldInfo.IsArcManaged && !borrowLoadedField)
            _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
        else if (!fieldInfo.IsArcManaged && HasStructArcFields(fieldInfo.ConcreteFieldType))
        {
            var tmpField = NextTemp();
            _funcs.AppendLine($"  {tmpField} = alloca {fieldInfo.LlvmType}");
            _funcs.AppendLine($"  store {fieldInfo.LlvmType} {loaded}, ptr {tmpField}");
            EmitRetainStructArcFields(fieldInfo.ConcreteFieldType, tmpField);
        }

        if (targetSlot.IsArc)
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {targetVal})");
        else if (targetIsByValStruct && HasStructArcFields(concreteDecl))
            EmitReleaseStructValueArcFields(concreteDecl, targetVal);

        var st = WidenToStackType(fieldInfo.LlvmType);
        Push(stack, new StackSlot(st, fieldInfo.IsArcManaged && !borrowLoadedField, isBorrowed: borrowLoadedField, borrowedLocalIndex: borrowLoadedField ? targetSlot.BorrowedLocalIndex : -1), CoerceValue(loaded, fieldInfo.LlvmType, st, LlvmTypeMapper.IsUnsigned(fieldInfo.ConcreteFieldType)));
    }

    private void EmitStoreField(FieldReference fieldRef, GenericContext ctx, List<StackSlot> stack)
    {
        bool isVol = ConsumeVolatile();
        int? align = ConsumeUnaligned();
        var volStr = isVol ? "volatile " : "";
        var alignStr = align.HasValue ? $", align {align.Value}" : "";
        var fieldInfo = _types.ResolveField(fieldRef, ctx);
        var declLayout = _types.GetOrCreateLayout(ctx.Substitute(fieldRef.DeclaringType));
        var (newVal, newSlot) = Pop(stack);
        var (targetVal, targetSlot) = Pop(stack);

        var fp = NextTemp();
        _funcs.AppendLine($"  {fp} = getelementptr inbounds {declLayout.LlvmTypeName}, ptr {targetVal}, i32 0, i32 {fieldInfo.LlvmFieldIndex}");

        if (fieldInfo.IsArcManaged)
        {
            if (_ownership != null && _ownership.IsNonOwningField(declLayout.SpecType, fieldInfo.Field))
            {
                // CWSO Layer 2: 支配证明安全的回边字段（零引用计数存储）
                _funcs.AppendLine($"  store {volStr}ptr {newVal}, ptr {fp}{alignStr}");
                if (newSlot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {newVal})");
            }
            else if (!declLayout.IsValueType && _ownership != null &&
                     _ownership.ShouldUseCwsoStoreEdge(declLayout.SpecType, fieldInfo.ConcreteFieldType))
            {
                // CWSO Layer 3: SCC 群组外部引用计数（O(1) Union-by-Size 归组，同组免计数）
                EnsureOwned(newVal, newSlot);
                _funcs.AppendLine($"  call void @illvm_cwso_store_edge(ptr {targetVal}, ptr {fp}, ptr {newVal})");
            }
            else
            {
                EnsureOwned(newVal, newSlot);
                var oldVal = NextTemp();
                _funcs.AppendLine($"  {oldVal} = load ptr, ptr {fp}{alignStr}");
                _funcs.AppendLine($"  store {volStr}ptr {newVal}, ptr {fp}{alignStr}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldVal})");
            }
        }
        else if (HasStructArcFields(fieldInfo.ConcreteFieldType))
        {
            var oldVal = NextTemp();
            _funcs.AppendLine($"  {oldVal} = load {fieldInfo.LlvmType}, ptr {fp}{alignStr}");
            var coerced = CoerceValue(newVal, newSlot.LlvmType, fieldInfo.LlvmType, LlvmTypeMapper.IsUnsigned(fieldInfo.ConcreteFieldType));
            _funcs.AppendLine($"  store {volStr}{fieldInfo.LlvmType} {coerced}, ptr {fp}{alignStr}");
            EmitReleaseStructValueArcFields(fieldInfo.ConcreteFieldType, oldVal);
        }
        else
        {
            var coerced = CoerceValue(newVal, newSlot.LlvmType, fieldInfo.LlvmType, LlvmTypeMapper.IsUnsigned(fieldInfo.ConcreteFieldType));
            _funcs.AppendLine($"  store {volStr}{fieldInfo.LlvmType} {coerced}, ptr {fp}{alignStr}");
        }

        if (targetSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {targetVal})");
    }

    private void EmitLoadFieldAddress(FieldReference fieldRef, GenericContext ctx, List<StackSlot> stack)
    {
        var fieldInfo = _types.ResolveField(fieldRef, ctx);
        var declLayout = _types.GetOrCreateLayout(ctx.Substitute(fieldRef.DeclaringType));
        var (targetVal, targetSlot) = Pop(stack);
        var fp = NextTemp();
        _funcs.AppendLine($"  {fp} = getelementptr inbounds {declLayout.LlvmTypeName}, ptr {targetVal}, i32 0, i32 {fieldInfo.LlvmFieldIndex}");
        if (targetSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {targetVal})");
        Push(stack, new StackSlot("ptr", false), fp);
    }

    private void EmitLoadStaticField(FieldReference fieldRef, GenericContext ctx, List<StackSlot> stack)
    {
        bool isVol = ConsumeVolatile();
        ConsumeUnaligned();
        var fieldDef = fieldRef.Resolve()!;
        var concreteDecl = ctx.Substitute(fieldRef.DeclaringType);
        var fieldCtx = new GenericContext(GenericContext.ExtractTypeArgs(concreteDecl), []);
        var concreteFieldType = fieldCtx.Substitute(fieldDef.FieldType);

        var sym = LlvmTypeMapper.MangleStaticFieldName(concreteDecl, fieldDef);
        var lt = _types.MapType(concreteFieldType);
        bool isArc = TypeLayoutEngine.IsArcManaged(concreteFieldType);

        var ensureCctor = _mod.GetCctorEnsureHelper(concreteDecl);
        if (ensureCctor != null)
            _funcs.AppendLine($"  call void @{ensureCctor}(ptr swifterror %eh.err)");

        var tmp = NextTemp();
        _funcs.AppendLine($"  {tmp} = load {(isVol ? "volatile " : "")}{lt}, ptr {sym}");
        if (isArc)
            _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {tmp})");
        else if (HasStructArcFields(concreteFieldType))
        {
            var tmpField = NextTemp();
            _funcs.AppendLine($"  {tmpField} = alloca {lt}");
            _funcs.AppendLine($"  store {lt} {tmp}, ptr {tmpField}");
            EmitRetainStructArcFields(concreteFieldType, tmpField);
        }

        var st = WidenToStackType(lt);
        Push(stack, new StackSlot(st, isArc), CoerceValue(tmp, lt, st, LlvmTypeMapper.IsUnsigned(concreteFieldType)));
    }

    private void EmitStoreStaticField(FieldReference fieldRef, GenericContext ctx, List<StackSlot> stack)
    {
        bool isVol = ConsumeVolatile();
        ConsumeUnaligned();
        var volStr = isVol ? "volatile " : "";
        var fieldDef = fieldRef.Resolve()!;
        var concreteDecl = ctx.Substitute(fieldRef.DeclaringType);
        var fieldCtx = new GenericContext(GenericContext.ExtractTypeArgs(concreteDecl), []);
        var concreteFieldType = fieldCtx.Substitute(fieldDef.FieldType);

        var sym = LlvmTypeMapper.MangleStaticFieldName(concreteDecl, fieldDef);
        var lt = _types.MapType(concreteFieldType);
        bool isArc = TypeLayoutEngine.IsArcManaged(concreteFieldType);

        var ensureCctor = _mod.GetCctorEnsureHelper(concreteDecl);
        if (ensureCctor != null)
            _funcs.AppendLine($"  call void @{ensureCctor}(ptr swifterror %eh.err)");

        var (newVal, newSlot) = Pop(stack);
        if (isArc)
        {
            EnsureOwned(newVal, newSlot);
            var oldVal = NextTemp();
            _funcs.AppendLine($"  {oldVal} = load ptr, ptr {sym}");
            _funcs.AppendLine($"  store {volStr}ptr {newVal}, ptr {sym}");
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldVal})");
        }
        else if (HasStructArcFields(concreteFieldType))
        {
            var oldVal = NextTemp();
            _funcs.AppendLine($"  {oldVal} = load {volStr}{lt}, ptr {sym}");
            var coerced = CoerceValue(newVal, newSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(concreteFieldType));
            _funcs.AppendLine($"  store {volStr}{lt} {coerced}, ptr {sym}");
            EmitReleaseStructValueArcFields(concreteFieldType, oldVal);
        }
        else
        {
            var coerced = CoerceValue(newVal, newSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(concreteFieldType));
            _funcs.AppendLine($"  store {volStr}{lt} {coerced}, ptr {sym}");
        }
    }

    private void EmitMdArrayCtor(ArrayType mdArr, int paramCount, List<StackSlot> stack)
    {
        int rank = mdArr.Rank;
        if (paramCount != rank)
            throw new NotSupportedException($"Multi-dimensional array constructor with {paramCount} parameters for rank {rank} is not supported (only 0-based arrays are supported).");

        var elemType = mdArr.ElementType;
        var elemLlvm = _types.MapType(elemType);
        bool isArcElem = TypeLayoutEngine.IsArcManaged(elemType);
        bool isStructWithArc = !isArcElem && TypeLayoutEngine.IsUserStruct(elemType) && HasStructArcFields(elemType);
        var (mdLlvmType, vtGlobal, dataOffset) = _mod.GetOrEmitMdArrayInfo(rank, isArcElem, isStructWithArc);

        var dims = new string[rank];
        for (int i = rank - 1; i >= 0; i--)
        {
            var (dv, ds) = Pop(stack);
            var d32 = CoerceValue(dv, ds.LlvmType, "i32", unsigned: false);
            var isNeg = NextTemp();
            var clamped = NextTemp();
            _funcs.AppendLine($"  {isNeg} = icmp slt i32 {d32}, 0");
            _funcs.AppendLine($"  {clamped} = select i1 {isNeg}, i32 0, i32 {d32}");
            dims[i] = clamped;
        }

        string total64 = "1";
        for (int i = 0; i < rank; i++)
        {
            var d64 = NextTemp();
            var prod = NextTemp();
            _funcs.AppendLine($"  {d64} = sext i32 {dims[i]} to i64");
            _funcs.AppendLine($"  {prod} = mul i64 {total64}, {d64}");
            total64 = prod;
        }

        var total32 = NextTemp();
        var szPtr = NextTemp();
        var sz64 = NextTemp();
        var sz32 = NextTemp();
        var dataBytes = NextTemp();
        var allocBytes = NextTemp();
        var arr = NextTemp();
        _funcs.AppendLine($"  {total32} = trunc i64 {total64} to i32");
        _funcs.AppendLine($"  {szPtr} = getelementptr {elemLlvm}, ptr null, i32 1");
        _funcs.AppendLine($"  {sz64} = ptrtoint ptr {szPtr} to i64");
        _funcs.AppendLine($"  {sz32} = trunc i64 {sz64} to i32");
        _funcs.AppendLine($"  {dataBytes} = mul i64 {total64}, {sz64}");
        _funcs.AppendLine($"  {allocBytes} = add i64 {dataOffset}, {dataBytes}");
        _funcs.AppendLine($"  {arr} = call ptr @illvm_arc_alloc(i64 {allocBytes}, ptr {vtGlobal})");

        var lenPtr = NextTemp();
        var eszPtr = NextTemp();
        _funcs.AppendLine($"  {lenPtr} = getelementptr inbounds {mdLlvmType}, ptr {arr}, i32 0, i32 1");
        _funcs.AppendLine($"  store i32 {total32}, ptr {lenPtr}");
        _funcs.AppendLine($"  {eszPtr} = getelementptr inbounds {mdLlvmType}, ptr {arr}, i32 0, i32 2");
        _funcs.AppendLine($"  store i32 {sz32}, ptr {eszPtr}");

        if (isStructWithArc)
        {
            var (retainSym, releaseSym) = _mod.GetOrEmitArrayStructHelpers(elemType);
            var retPtr = NextTemp();
            var relPtr = NextTemp();
            _funcs.AppendLine($"  {retPtr} = getelementptr inbounds {mdLlvmType}, ptr {arr}, i32 0, i32 3");
            _funcs.AppendLine($"  store ptr @{retainSym}, ptr {retPtr}");
            _funcs.AppendLine($"  {relPtr} = getelementptr inbounds {mdLlvmType}, ptr {arr}, i32 0, i32 4");
            _funcs.AppendLine($"  store ptr @{releaseSym}, ptr {relPtr}");
        }

        for (int i = 0; i < rank; i++)
        {
            var dp = NextTemp();
            _funcs.AppendLine($"  {dp} = getelementptr inbounds {mdLlvmType}, ptr {arr}, i32 0, i32 5, i32 {i}");
            _funcs.AppendLine($"  store i32 {dims[i]}, ptr {dp}");
        }

        Push(stack, new StackSlot("ptr", true), arr);
    }

    private string EmitMdArrayElementPtr(ArrayType mdArr, string arrPtr, string[] indices64)
    {
        int rank = mdArr.Rank;
        var elemLlvm = _types.MapType(mdArr.ElementType);
        bool isArcElem = TypeLayoutEngine.IsArcManaged(mdArr.ElementType);
        bool isStructWithArc = !isArcElem && TypeLayoutEngine.IsUserStruct(mdArr.ElementType) && HasStructArcFields(mdArr.ElementType);
        var (mdLlvmType, _, dataOffset) = _mod.GetOrEmitMdArrayInfo(rank, isArcElem, isStructWithArc);

        string flat = indices64[0];
        for (int k = 1; k < rank; k++)
        {
            var dp = NextTemp();
            var d32 = NextTemp();
            var d64 = NextTemp();
            var mul = NextTemp();
            var add = NextTemp();
            _funcs.AppendLine($"  {dp} = getelementptr inbounds {mdLlvmType}, ptr {arrPtr}, i32 0, i32 5, i32 {k}");
            _funcs.AppendLine($"  {d32} = load i32, ptr {dp}");
            _funcs.AppendLine($"  {d64} = sext i32 {d32} to i64");
            _funcs.AppendLine($"  {mul} = mul i64 {flat}, {d64}");
            _funcs.AppendLine($"  {add} = add i64 {mul}, {indices64[k]}");
            flat = add;
        }

        var basePtr = NextTemp();
        var elemPtr = NextTemp();
        _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 {dataOffset}");
        _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {elemLlvm}, ptr {basePtr}, i64 {flat}");
        return elemPtr;
    }

    private bool EmitMdArrayMethodCall(MethodReference methodRef, ArrayType mdArr, List<StackSlot> stack)
    {
        int rank = mdArr.Rank;
        var elemType = mdArr.ElementType;
        var elemLlvm = _types.MapType(elemType);
        bool isArcElem = TypeLayoutEngine.IsArcManaged(elemType);
        bool isStructWithArc = !isArcElem && TypeLayoutEngine.IsUserStruct(elemType) && HasStructArcFields(elemType);

        if (methodRef.Name == "Get" && methodRef.Parameters.Count == rank)
        {
            var idx64 = new string[rank];
            for (int i = rank - 1; i >= 0; i--)
            {
                var (iv, islot) = Pop(stack);
                idx64[i] = CoerceValue(iv, islot.LlvmType, "i64", unsigned: false);
            }
            var (arrPtr, arrSlot) = Pop(stack);
            var elemPtr = EmitMdArrayElementPtr(mdArr, arrPtr, idx64);
            var loaded = NextTemp();
            _funcs.AppendLine($"  {loaded} = load {elemLlvm}, ptr {elemPtr}");
            if (isArcElem)
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
            else if (isStructWithArc)
                EmitRetainStructArcFields(elemType, elemPtr);
            if (arrSlot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
            var st = WidenToStackType(elemLlvm);
            Push(stack, new StackSlot(st, isArcElem), CoerceValue(loaded, elemLlvm, st, LlvmTypeMapper.IsUnsigned(elemType)));
            return false;
        }
        if (methodRef.Name == "Set" && methodRef.Parameters.Count == rank + 1)
        {
            var (val, valSlot) = Pop(stack);
            var idx64 = new string[rank];
            for (int i = rank - 1; i >= 0; i--)
            {
                var (iv, islot) = Pop(stack);
                idx64[i] = CoerceValue(iv, islot.LlvmType, "i64", unsigned: false);
            }
            var (arrPtr, arrSlot) = Pop(stack);
            var elemPtr = EmitMdArrayElementPtr(mdArr, arrPtr, idx64);
            if (isArcElem)
            {
                EnsureOwned(val, valSlot);
                var old = NextTemp();
                _funcs.AppendLine($"  {old} = load ptr, ptr {elemPtr}");
                _funcs.AppendLine($"  store ptr {val}, ptr {elemPtr}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
            }
            else if (isStructWithArc)
            {
                var old = NextTemp();
                var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, unsigned: false);
                _funcs.AppendLine($"  {old} = load {elemLlvm}, ptr {elemPtr}");
                _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {elemPtr}");
                EmitReleaseStructValueArcFields(elemType, old);
            }
            else
            {
                var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, unsigned: false);
                _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {elemPtr}");
            }
            if (arrSlot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
            return false;
        }
        if (methodRef.Name == "Address" && methodRef.Parameters.Count == rank)
        {
            var idx64 = new string[rank];
            for (int i = rank - 1; i >= 0; i--)
            {
                var (iv, islot) = Pop(stack);
                idx64[i] = CoerceValue(iv, islot.LlvmType, "i64", unsigned: false);
            }
            var (arrPtr, arrSlot) = Pop(stack);
            var elemPtr = EmitMdArrayElementPtr(mdArr, arrPtr, idx64);
            if (arrSlot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrPtr})");
            Push(stack, new StackSlot("ptr", false), elemPtr);
            return false;
        }

        throw new NotSupportedException($"Multi-dimensional array method '{methodRef.FullName}' is not supported.");
    }

    private void EmitReleaseActiveStack(List<StackSlot> stack)
    {
        var batch = new List<string>(4);
        for (int i = stack.Count - 1; i >= 0; i--)
        {
            if (stack[i].IsArc)
            {
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = load ptr, ptr {StackSlotName(i, stack[i].LlvmType)}");
                batch.Add(tmp);
                if (batch.Count == 4) EmitBatchReleasePtrs(batch);
            }
            else if (LlvmTypeMapper.IsAggregate(stack[i].LlvmType))
            {
                var layout = _types.TryGetLayoutByLlvmName(stack[i].LlvmType);
                if (layout != null && layout.IsValueType)
                {
                    var tr = MakeTypeRef(layout.SpecType);
                    if (HasStructArcFields(tr))
                    {
                        EmitBatchReleasePtrs(batch);
                        EmitReleaseStructArcFields(tr, StackSlotName(i, stack[i].LlvmType));
                    }
                }
            }
        }
        EmitBatchReleasePtrs(batch);
    }

    private bool HasAnyCleanupSlots(SpecializedMethod method)
    {
        var def = method.Definition;
        _currentMethodIsCtor = def.IsConstructor;
        var ctx = method.Context;
        for (int i = 0; i < def.Body.Variables.Count; i++)
        {
            var vt = ctx.Substitute(def.Body.Variables[i].VariableType);
            if (TypeLayoutEngine.IsArcManaged(vt)) return true;
            var lt = _types.MapType(vt);
            if (LlvmTypeMapper.IsAggregate(lt) && HasStructArcFields(vt)) return true;
        }
        int totalArgs = IrModuleContext.GetTotalArgCount(def);
        for (int i = 0; i < totalArgs; i++)
        {
            if (_borrowedArgs[i]) continue;
            var (pt, isArc, cecilType) = _mod.GetArgInfo(method, i);
            if (isArc) return true;
            if (LlvmTypeMapper.IsAggregate(pt) && HasStructArcFields(cecilType)) return true;
        }
        if (_hasCatchHandlers || _savedEhHandlerIndices.Count > 0) return true;
        foreach (var (_, layout) in _stackNewobjSlots)
            if (_mod.HasDestructorWork(layout) || InterfaceDispatchResolver.FindDisposeMethod(layout.SpecType) != null) return true;
        return false;
    }

    private bool HasLiveArcStackSlots(List<StackSlot> stack)
    {
        for (int i = 0; i < stack.Count; i++)
        {
            if (stack[i].IsArc) return true;
            if (LlvmTypeMapper.IsAggregate(stack[i].LlvmType))
            {
                var layout = _types.TryGetLayoutByLlvmName(stack[i].LlvmType);
                if (layout != null && layout.IsValueType && HasStructArcFields(MakeTypeRef(layout.SpecType)))
                    return true;
            }
        }
        return false;
    }

    private static bool TryMatchTrivialFieldGetter(MethodDefinition def, out FieldReference? fieldRef)
    {
        fieldRef = null;
        var instrs = def.Body.Instructions;
        int state = 0;
        for (int i = 0; i < instrs.Count; i++)
        {
            var code = instrs[i].OpCode.Code;
            if (code == Code.Nop) continue;
            if (state == 0)
            {
                if (code == Code.Ldarg_0 || (code is Code.Ldarg or Code.Ldarg_S && instrs[i].Operand is ParameterDefinition pd && pd.Index == -1))
                {
                    state = 1;
                    continue;
                }
                return false;
            }
            if (state == 1)
            {
                if (code == Code.Ldfld && instrs[i].Operand is FieldReference fr)
                {
                    fieldRef = fr;
                    state = 2;
                    continue;
                }
                return false;
            }
            if (state == 2)
            {
                if (code == Code.Ret)
                {
                    state = 3;
                    continue;
                }
                return false;
            }
            return false;
        }
        return state == 3 && fieldRef != null;
    }

    private static bool TryMatchTrivialFieldSetter(MethodDefinition def, out FieldReference? fieldRef)
    {
        fieldRef = null;
        if (def.ReturnType.MetadataType != MetadataType.Void) return false;
        var instrs = def.Body.Instructions;
        int state = 0;
        for (int i = 0; i < instrs.Count; i++)
        {
            var code = instrs[i].OpCode.Code;
            if (code == Code.Nop) continue;
            if (state == 0)
            {
                if (code == Code.Ldarg_0 || (code is Code.Ldarg or Code.Ldarg_S && instrs[i].Operand is ParameterDefinition p0 && p0.Index == -1))
                {
                    state = 1;
                    continue;
                }
                return false;
            }
            if (state == 1)
            {
                if (code == Code.Ldarg_1 || (code is Code.Ldarg or Code.Ldarg_S && instrs[i].Operand is ParameterDefinition p1 && p1.Index == 0))
                {
                    state = 2;
                    continue;
                }
                return false;
            }
            if (state == 2)
            {
                if (code == Code.Stfld && instrs[i].Operand is FieldReference fr)
                {
                    fieldRef = fr;
                    state = 3;
                    continue;
                }
                return false;
            }
            if (state == 3)
            {
                if (code == Code.Ret)
                {
                    state = 4;
                    continue;
                }
                return false;
            }
            return false;
        }
        return state == 4 && fieldRef != null;
    }

    private bool HasEnclosingHandler(int offset, List<ExceptionHandler> handlers)
    {
        for (int i = 0; i < handlers.Count; i++)
            if (IsInsideTry(handlers[i], offset) || IsInsideFilter(handlers[i], offset)) return true;
        return false;
    }

    private bool CanElideTailExceptionCheck(
        Mono.Collections.Generic.Collection<Instruction> instructions,
        int callIndex,
        List<StackSlot> stackAfterCall,
        List<ExceptionHandler> handlers,
        string methodRetType)
    {
        if (HasEnclosingHandler(instructions[callIndex].Offset, handlers))
            return false;

        int next = callIndex + 1;
        while (next < instructions.Count && instructions[next].OpCode.Code == Code.Nop)
            next++;
        if (next >= instructions.Count)
            return false;

        var nextCode = instructions[next].OpCode.Code;
        if (nextCode == Code.Ret)
        {
            if (methodRetType == "void")
                return !HasLiveArcStackSlots(stackAfterCall);
            // 若栈上仅有本次调用的返回值（深度 1），异常时被调已返回零值，紧随其后的 ret 与 bb_eh_unwind 语义完全一致
            return stackAfterCall.Count == 1;
        }
        if (nextCode == Code.Pop && methodRetType == "void" && stackAfterCall.Count == 1)
        {
            int afterPop = next + 1;
            while (afterPop < instructions.Count && instructions[afterPop].OpCode.Code == Code.Nop)
                afterPop++;
            if (afterPop < instructions.Count && instructions[afterPop].OpCode.Code == Code.Ret)
                return true;
        }
        return false;
    }

    private string BuildEnclosingHandlersKey(int offset, List<ExceptionHandler> handlers)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < handlers.Count; i++)
        {
            if (IsInsideTry(handlers[i], offset) || IsInsideFilter(handlers[i], offset))
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(IsInsideFilter(handlers[i], offset) ? $"F{i}" : $"{i}");
            }
        }
        return sb.ToString();
    }

    private string BuildLiveArcStackKey(List<StackSlot> stack)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < stack.Count; i++)
        {
            if (stack[i].IsArc)
            {
                if (sb.Length > 0) sb.Append(',');
                sb.Append(i);
            }
            else if (LlvmTypeMapper.IsAggregate(stack[i].LlvmType))
            {
                var layout = _types.TryGetLayoutByLlvmName(stack[i].LlvmType);
                if (layout != null && layout.IsValueType && HasStructArcFields(MakeTypeRef(layout.SpecType)))
                {
                    if (sb.Length > 0) sb.Append(',');
                    sb.Append(i).Append(':').Append(stack[i].LlvmType);
                }
            }
        }
        return sb.ToString();
    }

    private void EmitCheckExceptionAfterCall(
        SpecializedMethod method, int instrOffset, List<StackSlot> stack, List<ExceptionHandler> handlers)
    {
        var ehCur = NextTemp();
        var hasEh = NextTemp();
        int id = _nextLabelId++;
        bool directToUnwind = !HasEnclosingHandler(instrOffset, handlers) && !HasLiveArcStackSlots(stack);
        string ehTarget;
        if (directToUnwind)
        {
            _needsEhUnwind = true;
            ehTarget = "bb_eh_unwind";
        }
        else
        {
            string dispKey = BuildEnclosingHandlersKey(instrOffset, handlers) + "|" + BuildLiveArcStackKey(stack);
            if (!_ehDispBlocks.TryGetValue(dispKey, out ehTarget!))
            {
                ehTarget = $"bb_eh_disp_{id}";
                _ehDispBlocks[dispKey] = ehTarget;
                _ehDispBlockList.Add((ehTarget, instrOffset, new List<StackSlot>(stack)));
            }
        }

        // Swift 风格专用错误寄存器（%r12 / swifterror）：热路径仅 1 条 3 字节 test %r12, %r12 + jnz，零函数调用、零内存访问
        _funcs.AppendLine($"  {ehCur} = load ptr, ptr %eh.err");
        _funcs.AppendLine($"  {hasEh} = icmp ne ptr {ehCur}, null");
        _funcs.AppendLine($"  br i1 {hasEh}, label %{ehTarget}, label %bb_eh_ok_{id}");
        _funcs.AppendLine($"bb_eh_ok_{id}:");
    }

    private void EmitExceptionDispatch(
        SpecializedMethod method,
        int offset,
        List<StackSlot> activeStack,
        List<ExceptionHandler> handlers,
        ExceptionHandler? excludeHandler)
    {
        EmitReleaseActiveStack(activeStack);

        int startIdx = excludeHandler != null ? handlers.IndexOf(excludeHandler) + 1 : 0;
        var enclosing = new List<(ExceptionHandler Handler, int Index)>();
        for (int i = startIdx; i < handlers.Count; i++)
        {
            var h = handlers[i];
            if (IsInsideTry(h, offset) &&
                (excludeHandler == null || (h.TryStart.Offset <= excludeHandler.TryStart.Offset && h.TryEnd.Offset >= excludeHandler.TryEnd.Offset)))
            {
                enclosing.Add((h, i));
            }
        }

        // ECMA-335 III.4.1: 若异常发生在 when 过滤器表达式内部（含过滤器内未捕获的内层 try）
        // 且没有位于该过滤器区间 [FilterStart, HandlerStart) 内部的剩余处理器，
        // 则吞掉过滤器异常、还原原始异常并按 filter 返回 0（拒绝）继续向外派发。
        int filterIdx = -1;
        int bestFilterSpan = int.MaxValue;
        for (int i = 0; i < handlers.Count; i++)
        {
            var fh = handlers[i];
            if (IsInsideFilter(fh, offset) &&
                (excludeHandler == null || (excludeHandler.TryStart.Offset >= fh.FilterStart.Offset && excludeHandler.TryEnd.Offset <= fh.HandlerStart.Offset)))
            {
                int span = fh.HandlerStart.Offset - fh.FilterStart.Offset;
                if (span < bestFilterSpan)
                {
                    bestFilterSpan = span;
                    filterIdx = i;
                }
            }
        }
        if (filterIdx >= 0)
        {
            var fh = handlers[filterIdx];
            bool hasLocalHandlerInFilter = false;
            for (int i = 0; i < enclosing.Count; i++)
            {
                var h = enclosing[i].Handler;
                if (h.TryStart.Offset >= fh.FilterStart.Offset && h.TryEnd.Offset <= fh.HandlerStart.Offset)
                {
                    hasLocalHandlerInFilter = true;
                    break;
                }
            }
            if (!hasLocalHandlerInFilter)
            {
                var filterEx = NextTemp();
                var origEx = NextTemp();
                _funcs.AppendLine($"  {filterEx} = load ptr, ptr %eh.err");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {filterEx})");
                _funcs.AppendLine($"  {origEx} = load ptr, ptr %eh.saved.{filterIdx}");
                _funcs.AppendLine($"  store ptr null, ptr %eh.saved.{filterIdx}");
                _funcs.AppendLine($"  store ptr {origEx}, ptr %eh.err");
                EmitExceptionDispatch(method, fh.TryStart.Offset, new List<StackSlot>(), handlers, excludeHandler: fh);
                return;
            }
        }

        if (enclosing.Count == 0)
        {
            _needsEhUnwind = true;
            _funcs.AppendLine("  br label %bb_eh_unwind");
            return;
        }

        var ehCur = NextTemp();
        _funcs.AppendLine($"  {ehCur} = load ptr, ptr %eh.err");

        for (int i = 0; i < enclosing.Count; i++)
        {
            var (eh, hIdx) = enclosing[i];
            if (eh.HandlerType is ExceptionHandlerType.Finally or ExceptionHandlerType.Fault)
            {
                // 进入 finally / fault 前将当前活动异常暂存并清空 %eh.err，避免块内方法调用误触发异常展开
                var saved = NextTemp();
                var oldSaved = NextTemp();
                _funcs.AppendLine($"  {saved} = load ptr, ptr %eh.err");
                _funcs.AppendLine("  store ptr null, ptr %eh.err");
                _funcs.AppendLine($"  {oldSaved} = load ptr, ptr %eh.saved.{hIdx}");
                _funcs.AppendLine($"  store ptr {saved}, ptr %eh.saved.{hIdx}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldSaved})");
                if (eh.HandlerType == ExceptionHandlerType.Finally)
                    _funcs.AppendLine("  store i32 0, ptr %eh.leave_target");
                _funcs.AppendLine($"  br label %bb_{eh.HandlerStart.Offset:X}");
                return;
            }
            if (eh.HandlerType == ExceptionHandlerType.Filter && eh.FilterStart != null)
            {
                // 进入 filter 块前暂存当前异常并清空 %eh.err，使 filter 表达式内可安全调用普通方法
                var saved = NextTemp();
                var oldSaved = NextTemp();
                _funcs.AppendLine($"  {saved} = load ptr, ptr %eh.err");
                _funcs.AppendLine("  store ptr null, ptr %eh.err");
                _funcs.AppendLine($"  {oldSaved} = load ptr, ptr %eh.saved.{hIdx}");
                _funcs.AppendLine($"  store ptr {saved}, ptr %eh.saved.{hIdx}");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldSaved})");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {saved})");
                _funcs.AppendLine($"  store ptr {saved}, ptr {StackSlotName(0, "ptr")}");
                _funcs.AppendLine($"  br label %bb_{eh.FilterStart.Offset:X}");
                return;
            }
            if (eh.HandlerType == ExceptionHandlerType.Catch)
            {
                var catchType = method.Context.Substitute(eh.CatchType);
                var isInstFn = _mod.GetOrEmitIsInstanceHelper(catchType);
                var matched = NextTemp();
                int id = _nextLabelId++;
                _funcs.AppendLine($"  {matched} = call i1 @{isInstFn}(ptr {ehCur})");
                _funcs.AppendLine($"  br i1 {matched}, label %bb_catch_take_{id}, label %bb_catch_next_{id}");
                _funcs.AppendLine($"bb_catch_take_{id}:");
                var taken = NextTemp();
                var oldCaught = NextTemp();
                _funcs.AppendLine($"  {taken} = load ptr, ptr %eh.err");
                _funcs.AppendLine("  store ptr null, ptr %eh.err");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {taken})");
                _funcs.AppendLine($"  {oldCaught} = load ptr, ptr %eh.caught");
                _funcs.AppendLine($"  store ptr {taken}, ptr %eh.caught");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldCaught})");
                _funcs.AppendLine($"  store ptr {taken}, ptr {StackSlotName(0, "ptr")}");
                _funcs.AppendLine($"  br label %bb_{eh.HandlerStart.Offset:X}");
                _funcs.AppendLine($"bb_catch_next_{id}:");
            }
        }

        _needsEhUnwind = true;
        _funcs.AppendLine("  br label %bb_eh_unwind");
    }

    private bool EmitCall(MethodReference methodRef, GenericContext ctx, List<StackSlot> stack, bool isVirtualCall, Instruction? instr = null)
    {
        var constrainedType = _constrainedType;
        _constrainedType = null;

        // 多维数组伪方法：Get / Set / Address（Mono.Cecil Resolve() 返回 null，必须在 Resolve 前拦截）
        if (ctx.Substitute(methodRef.DeclaringType) is ArrayType mdArrCall && mdArrCall.Rank >= 2)
        {
            return EmitMdArrayMethodCall(methodRef, mdArrCall, stack);
        }

        var resolved = methodRef.Resolve()
            ?? throw new InvalidOperationException($"Cannot resolve method '{methodRef.FullName}'.");

        // 编译期折叠 [FeatureSwitchDefinition] / OperatingSystem.Is*() 调用为常量 i32 0/1，无函数调用开销
        if (_mod.FeatureSwitches?.TryEvaluateConstantBoolCall(resolved) is bool foldedCallVal)
        {
            Push(stack, new StackSlot("i32", false), foldedCallVal ? "1" : "0");
            return false;
        }

        var concreteDecl = ctx.Substitute(methodRef.DeclaringType);
        var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
        TypeReference[] methodArgs = methodRef is GenericInstanceMethod gim
            ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
            : [];

        bool derefConstrainedRefThis = false;
        TypeReference? boxConstrainedValueType = null;
        if (constrainedType == null &&
            resolved.Name == "HasFlag" &&
            resolved.DeclaringType.FullName == "System.Enum" &&
            instr?.Previous?.OpCode.Code == Code.Box &&
            instr.Previous.Operand is TypeReference rawNonConstrainedEnum)
        {
            var enumType = ctx.Substitute(rawNonConstrainedEnum);
            var enumLlvm = _types.MapType(enumType);
            string opType = enumLlvm is "i64" ? "i64" : "i32";
            var (rhsVal, rhsSlot) = Pop(stack);
            var (lhsVal, lhsSlot) = Pop(stack);

            string UnboxOrCoerceEnum(string val, StackSlot slot)
            {
                if (slot.LlvmType == "ptr")
                {
                    var boxInfo = _mod.GetOrCreateBoxType(enumType);
                    var payPtr = NextTemp();
                    var raw = NextTemp();
                    _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {val}, i32 0, i32 1");
                    _funcs.AppendLine($"  {raw} = load {boxInfo.PayloadLlvmType}, ptr {payPtr}");
                    if (slot.IsArc)
                        _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
                    return CoerceValue(raw, boxInfo.PayloadLlvmType, opType, unsigned: true);
                }
                return CoerceValue(val, slot.LlvmType, opType, unsigned: true);
            }

            var lhsInt = UnboxOrCoerceEnum(lhsVal, lhsSlot);
            var rhsInt = UnboxOrCoerceEnum(rhsVal, rhsSlot);
            var masked = NextTemp();
            var eq = NextTemp();
            var res = NextTemp();
            _funcs.AppendLine($"  {masked} = and {opType} {lhsInt}, {rhsInt}");
            _funcs.AppendLine($"  {eq} = icmp eq {opType} {masked}, {rhsInt}");
            _funcs.AppendLine($"  {res} = zext i1 {eq} to i32");
            Push(stack, new StackSlot("i32", false), res);
            return false;
        }
        if (constrainedType != null)
        {
            if (resolved.IsStatic && resolved.DeclaringType.IsInterface)
            {
                var staticImpl = InterfaceDispatchResolver.FindStaticInterfaceImpl(constrainedType, methodRef, resolved, ctx);
                if (staticImpl != null)
                {
                    resolved = staticImpl.Definition;
                    concreteDecl = constrainedType;
                    typeArgs = staticImpl.TypeArgs;
                    methodArgs = staticImpl.MethodArgs;
                    isVirtualCall = false;
                }
            }
            else if (IsValueTypeReference(constrainedType))
            {
                // RyuJIT 风格零装箱 Enum.HasFlag 降级：(lhs & rhs) == rhs
                if (resolved.Name == "HasFlag" && resolved.DeclaringType.FullName == "System.Enum")
                {
                    var (rhsVal, rhsSlot) = Pop(stack);
                    var (lhsPtr, _) = Pop(stack);
                    var enumLlvm = _types.MapType(constrainedType);
                    var lhsRaw = NextTemp();
                    _funcs.AppendLine($"  {lhsRaw} = load {enumLlvm}, ptr {lhsPtr}");
                    string rhsInt;
                    string opType = enumLlvm is "i64" ? "i64" : "i32";
                    if (rhsSlot.LlvmType == "ptr")
                    {
                        var boxInfo = _mod.GetOrCreateBoxType(constrainedType);
                        var payPtr = NextTemp();
                        var rawRhs = NextTemp();
                        _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {rhsVal}, i32 0, i32 1");
                        _funcs.AppendLine($"  {rawRhs} = load {boxInfo.PayloadLlvmType}, ptr {payPtr}");
                        if (rhsSlot.IsArc)
                            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhsVal})");
                        rhsInt = CoerceValue(rawRhs, boxInfo.PayloadLlvmType, opType, unsigned: true);
                    }
                    else
                    {
                        rhsInt = CoerceValue(rhsVal, rhsSlot.LlvmType, opType, unsigned: true);
                    }
                    var lhsInt = CoerceValue(lhsRaw, enumLlvm, opType, unsigned: true);
                    var masked = NextTemp();
                    var eq = NextTemp();
                    var res = NextTemp();
                    _funcs.AppendLine($"  {masked} = and {opType} {lhsInt}, {rhsInt}");
                    _funcs.AppendLine($"  {eq} = icmp eq {opType} {masked}, {rhsInt}");
                    _funcs.AppendLine($"  {res} = zext i1 {eq} to i32");
                    Push(stack, new StackSlot("i32", false), res);
                    return false;
                }

                var vtDef = constrainedType.Resolve();
                // 编译期零反射 Enum.ToString() 内建：直接通过常量 switch 返回静态字符串字面量
                if (vtDef is { IsEnum: true } &&
                    resolved.Name == "ToString" &&
                    resolved.Parameters.Count == 0)
                {
                    var (enumPtr, _) = Pop(stack);
                    var enumLlvm = _types.MapType(constrainedType);
                    var rawVal = NextTemp();
                    _funcs.AppendLine($"  {rawVal} = load {enumLlvm}, ptr {enumPtr}");
                    bool isUnsigned = vtDef.Fields.FirstOrDefault(f => !f.IsStatic)?.FieldType.MetadataType is
                        MetadataType.Byte or MetadataType.UInt16 or MetadataType.UInt32 or MetadataType.UInt64;
                    var i64Val = CoerceValue(rawVal, enumLlvm, "i64", unsigned: isUnsigned);
                    var helper = _mod.GetOrEmitEnumToStringHelper(vtDef);
                    var strRes = NextTemp();
                    _funcs.AppendLine($"  {strRes} = call ptr @{helper}(i64 {i64Val})");
                    Push(stack, new StackSlot("ptr", true), strRes);
                    return false;
                }

                var impl = vtDef != null ? IrModuleContext.FindConstrainedImpl(vtDef, resolved) : null;
                if (impl != null)
                {
                    resolved = impl;
                    concreteDecl = constrainedType;
                    typeArgs = GenericContext.ExtractTypeArgs(constrainedType);
                    isVirtualCall = false;
                }
                else if (resolved.Name == "Equals" &&
                         resolved.Parameters.Count == 1 &&
                         resolved.Parameters[0].ParameterType.FullName == "System.Object")
                {
                    // ECMA-335 值类型默认结构相等（零装箱 this）：比较装箱实参类型与逐字段值
                    var (rhsVal, rhsSlot) = Pop(stack);
                    var (lhsPtr, _) = Pop(stack);
                    var boxInfo = _mod.GetOrCreateBoxType(constrainedType);
                    var isInstFn = _mod.GetOrEmitIsInstanceHelper(constrainedType);
                    var isSameType = NextTemp();
                    int id = _nextLabelId++;
                    _funcs.AppendLine($"  {isSameType} = call i1 @{isInstFn}(ptr {rhsVal})");
                    _funcs.AppendLine($"  br i1 {isSameType}, label %bb_vteq_cmp_{id}, label %bb_vteq_no_{id}");
                    _funcs.AppendLine($"bb_vteq_cmp_{id}:");
                    var rhsPayPtr = NextTemp();
                    _funcs.AppendLine($"  {rhsPayPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {rhsVal}, i32 0, i32 1");
                    var cmpEq = EmitValueTypeFieldsEqual(constrainedType, lhsPtr, rhsPayPtr);
                    _funcs.AppendLine($"  br label %bb_vteq_done_{id}");
                    _funcs.AppendLine($"bb_vteq_no_{id}:");
                    _funcs.AppendLine($"  br label %bb_vteq_done_{id}");
                    _funcs.AppendLine($"bb_vteq_done_{id}:");
                    var phiEq = NextTemp();
                    var res = NextTemp();
                    _funcs.AppendLine($"  {phiEq} = phi i1 [ {cmpEq}, %bb_vteq_cmp_{id} ], [ false, %bb_vteq_no_{id} ]");
                    if (rhsSlot.IsArc)
                        _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhsVal})");
                    _funcs.AppendLine($"  {res} = zext i1 {phiEq} to i32");
                    Push(stack, new StackSlot("i32", false), res);
                    return false;
                }
                else if (resolved.Name == "GetHashCode" && resolved.Parameters.Count == 0)
                {
                    // ECMA-335 值类型默认结构哈希（零装箱）：直接基于字段值计算稳定哈希
                    var (valPtr, _) = Pop(stack);
                    var vtLlvm = _types.MapType(constrainedType);
                    var loadedVal = NextTemp();
                    _funcs.AppendLine($"  {loadedVal} = load {vtLlvm}, ptr {valPtr}");
                    var hashRes = EmitFieldHashI32(constrainedType, vtLlvm, loadedVal);
                    Push(stack, new StackSlot("i32", false), hashRes);
                    return false;
                }
                else
                {
                    // ECMA-335 III.2.1: 值类型未重写目标虚方法时，装箱 this 后再执行虚分派
                    boxConstrainedValueType = constrainedType;
                }
            }
            else
            {
                derefConstrainedRefThis = true;
            }
        }

        var specCallee = new SpecializedMethod(resolved, typeArgs, methodArgs);

        bool isPInvoke = resolved.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(resolved);

        // 轻量自动属性 Getter 直接内联（ldarg.0; ldfld f; ret）：
        // 消除函数调用开销并将 ARC retain 暴露给调用方 ArcPeepholeOptimizer，使 a.Prop.SubProp 链直接退化为裸 mov 指令
        if (!isPInvoke &&
            resolved.HasThis &&
            !resolved.IsStatic &&
            resolved.Parameters.Count == 0 &&
            resolved.HasBody &&
            !resolved.Body.HasExceptionHandlers &&
            !resolved.DeclaringType.IsValueType &&
            !resolved.DeclaringType.IsInterface &&
            !derefConstrainedRefThis &&
            boxConstrainedValueType == null &&
            (!isVirtualCall || resolved.IsFinal || !resolved.IsVirtual || resolved.DeclaringType.IsSealed) &&
            TryMatchTrivialFieldGetter(resolved, out var getterFieldRef))
        {
            var fieldInfo = _types.ResolveField(getterFieldRef!, specCallee.Context);
            var declLayout = _types.GetOrCreateLayout(specCallee.Context.Substitute(getterFieldRef!.DeclaringType));
            var (thisVal, thisSlot) = Pop(stack);
            var objPtr = CoerceValue(thisVal, thisSlot.LlvmType, "ptr", unsigned: true);
            var fPtr = NextTemp();
            var loaded = NextTemp();
            _funcs.AppendLine($"  {fPtr} = getelementptr inbounds {declLayout.LlvmTypeName}, ptr {objPtr}, i32 0, i32 {fieldInfo.LlvmFieldIndex}");
            _funcs.AppendLine($"  {loaded} = load {fieldInfo.LlvmType}, ptr {fPtr}");
            if (fieldInfo.IsArcManaged)
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
            else if (LlvmTypeMapper.IsAggregate(fieldInfo.LlvmType) && HasStructArcFields(fieldInfo.ConcreteFieldType))
                EmitRetainStructArcFields(fieldInfo.ConcreteFieldType, fPtr);
            if (thisSlot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {thisVal})");
            var gRet = specCallee.Context.Substitute(resolved.ReturnType);
            var gRetLlvm = _types.MapType(gRet);
            var stackType = WidenToStackType(gRetLlvm);
            var coerced = CoerceValue(loaded, fieldInfo.LlvmType, stackType, LlvmTypeMapper.IsUnsigned(gRet));
            Push(stack, new StackSlot(stackType, TypeLayoutEngine.IsArcManaged(gRet)), coerced);
            return false;
        }

        // 轻量自动属性 Setter 直接内联（ldarg.0; ldarg.1; stfld f; ret）：
        // 消除函数调用与冗余参数所有权传递，所有权直接转入字段并释放旧值
        if (!isPInvoke &&
            resolved.HasThis &&
            !resolved.IsStatic &&
            resolved.Parameters.Count == 1 &&
            resolved.HasBody &&
            !resolved.Body.HasExceptionHandlers &&
            !resolved.DeclaringType.IsValueType &&
            !resolved.DeclaringType.IsInterface &&
            !derefConstrainedRefThis &&
            boxConstrainedValueType == null &&
            (!isVirtualCall || resolved.IsFinal || !resolved.IsVirtual || resolved.DeclaringType.IsSealed) &&
            TryMatchTrivialFieldSetter(resolved, out var setterFieldRef))
        {
            var fieldInfo = _types.ResolveField(setterFieldRef!, specCallee.Context);
            var setterDeclLayout = _types.GetOrCreateLayout(specCallee.Context.Substitute(setterFieldRef!.DeclaringType));
            bool skipSetterInline = fieldInfo.IsArcManaged && _ownership != null &&
                (_ownership.IsNonOwningField(setterDeclLayout.SpecType, fieldInfo.Field) ||
                 _ownership.ShouldUseCwsoStoreEdge(setterDeclLayout.SpecType, fieldInfo.ConcreteFieldType));
            if (!skipSetterInline && (!LlvmTypeMapper.IsAggregate(fieldInfo.LlvmType) || !HasStructArcFields(fieldInfo.ConcreteFieldType)))
            {
                var declLayout = _types.GetOrCreateLayout(specCallee.Context.Substitute(setterFieldRef!.DeclaringType));
                var (valRaw, valSlot) = Pop(stack);
                var (thisVal, thisSlot) = Pop(stack);
                var objPtr = CoerceValue(thisVal, thisSlot.LlvmType, "ptr", unsigned: true);
                var coercedVal = CoerceValue(valRaw, valSlot.LlvmType, fieldInfo.LlvmType, LlvmTypeMapper.IsUnsigned(fieldInfo.ConcreteFieldType));
                var fPtr = NextTemp();
                _funcs.AppendLine($"  {fPtr} = getelementptr inbounds {declLayout.LlvmTypeName}, ptr {objPtr}, i32 0, i32 {fieldInfo.LlvmFieldIndex}");
                if (fieldInfo.IsArcManaged)
                {
                    EnsureOwned(coercedVal, valSlot);
                    var oldVal = NextTemp();
                    _funcs.AppendLine($"  {oldVal} = load ptr, ptr {fPtr}");
                    _funcs.AppendLine($"  store ptr {coercedVal}, ptr {fPtr}");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {oldVal})");
                }
                else
                {
                    _funcs.AppendLine($"  store {fieldInfo.LlvmType} {coercedVal}, ptr {fPtr}");
                }
                if (thisSlot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {thisVal})");
                return false;
            }
        }

        // 多维数组兼容：拦截 System.Array::get_Rank / GetLength / GetLongLength / GetLowerBound / GetUpperBound
        if (!isPInvoke && resolved.DeclaringType.FullName == "System.Array")
        {
            if (resolved.Name == "get_Rank" && resolved.Parameters.Count == 0)
            {
                _mod.RequestMdArrayQueryHelpers();
                var (arrVal, arrSlot) = Pop(stack);
                var rVal = NextTemp();
                _funcs.AppendLine($"  {rVal} = call i32 @__illvm_array_rank(ptr {arrVal})");
                if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrVal})");
                Push(stack, new StackSlot("i32", false), rVal);
                return false;
            }
            if (resolved.Name is "GetLength" or "GetLongLength" or "GetLowerBound" or "GetUpperBound" &&
                resolved.Parameters.Count == 1)
            {
                _mod.RequestMdArrayQueryHelpers();
                var (dimRaw, dimSlot) = Pop(stack);
                var (arrVal, arrSlot) = Pop(stack);
                var dim32 = CoerceValue(dimRaw, dimSlot.LlvmType, "i32", unsigned: false);
                var lenVal = NextTemp();
                var ok = NextTemp();
                var id = _nextLabelId++;
                string resLlvm = resolved.Name == "GetLongLength" ? "i64" : "i32";
                var resSlot = NextTemp();
                _funcs.AppendLine($"  {resSlot} = alloca {resLlvm}");
                _funcs.AppendLine($"  {lenVal} = call i32 @__illvm_array_get_length(ptr {arrVal}, i32 {dim32})");
                _funcs.AppendLine($"  {ok} = icmp sge i32 {lenVal}, 0");
                _funcs.AppendLine($"  br i1 {ok}, label %bb_arrq_ok_{id}, label %bb_arrq_oob_{id}");
                _funcs.AppendLine($"bb_arrq_ok_{id}:");
                string okRes = resolved.Name switch
                {
                    "GetLongLength" => CoerceValue(lenVal, "i32", "i64", unsigned: false),
                    "GetLowerBound" => "0",
                    "GetUpperBound" => NextTemp(),
                    _ => lenVal
                };
                if (resolved.Name == "GetUpperBound")
                    _funcs.AppendLine($"  {okRes} = sub i32 {lenVal}, 1");
                _funcs.AppendLine($"  store {resLlvm} {okRes}, ptr {resSlot}");
                _funcs.AppendLine($"  br label %bb_arrq_done_{id}");
                _funcs.AppendLine($"bb_arrq_oob_{id}:");
                var origSym = _mod.ResolveMethodSymbol(specCallee);
                var fbRes = NextTemp();
                _funcs.AppendLine($"  {fbRes} = call {resLlvm} @{origSym}(ptr {arrVal}, i32 {dim32}, ptr swifterror %eh.err)");
                _funcs.AppendLine($"  store {resLlvm} {fbRes}, ptr {resSlot}");
                _funcs.AppendLine($"  br label %bb_arrq_done_{id}");
                _funcs.AppendLine($"bb_arrq_done_{id}:");
                var finalRes = NextTemp();
                _funcs.AppendLine($"  {finalRes} = load {resLlvm}, ptr {resSlot}");
                if (arrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {arrVal})");
                Push(stack, new StackSlot(resLlvm, false), finalRes);
                return true;
            }
        }

        // 零反射 Delegate.Method（仅在程序读取 Delegate.Method 时按需发射，返回精确 DeclaringType 的永生 RuntimeMethodInfo）
        if (resolved.Name == "get_Method" &&
            resolved.Parameters.Count == 0 &&
            (resolved.DeclaringType.FullName is "System.Delegate" or "System.MulticastDelegate"))
        {
            var (delVal, delSlot) = Pop(stack);
            var helper = _mod.RequestDelegateGetMethodHelper();
            var mi = NextTemp();
            _funcs.AppendLine($"  {mi} = call ptr @{helper}(ptr {delVal})");
            if (delSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {delVal})");
            Push(stack, new StackSlot("ptr", true), mi);
            return false;
        }

        if (resolved.Name == "GetInvocationList" &&
            resolved.Parameters.Count == 0 &&
            (resolved.DeclaringType.FullName is "System.Delegate" or "System.MulticastDelegate"))
        {
            var (delVal, delSlot) = Pop(stack);
            var arr = NextTemp();
            _funcs.AppendLine($"  {arr} = call ptr @illvm_delegate_get_invocation_list(ptr {delVal})");
            if (delSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {delVal})");
            Push(stack, new StackSlot("ptr", true), arr);
            return false;
        }

        if (resolved.Name == "get_Target" &&
            resolved.Parameters.Count == 0 &&
            (resolved.DeclaringType.FullName is "System.Delegate" or "System.MulticastDelegate"))
        {
            var (delVal, delSlot) = Pop(stack);
            var tgt = NextTemp();
            _funcs.AppendLine($"  {tgt} = call ptr @illvm_delegate_get_target(ptr {delVal})");
            if (delSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {delVal})");
            Push(stack, new StackSlot("ptr", true), tgt);
            return false;
        }

        // 零反射编译期展开 Enum.GetValues<TEnum>() / Enum.GetNames<TEnum>() / IsDefined<TEnum>() / TryParse<TEnum>()
        if (resolved.DeclaringType.FullName == "System.Enum" && methodArgs.Length == 1)
        {
            if (resolved.Name == "GetValues" && resolved.Parameters.Count == 0)
            {
                var enumType = methodArgs[0];
                var enumDef = enumType.Resolve();
                var enumLlvm = _types.MapType(enumType);
                int elemBytes = enumLlvm switch { "i8" => 1, "i16" => 2, "i64" => 8, _ => 4 };
                var fields = enumDef?.Fields.Where(f => f.IsStatic && f.HasConstant).ToList() ?? [];
                var arrPtr = NextTemp();
                _funcs.AppendLine($"  {arrPtr} = call ptr @illvm_array_alloc(i32 {fields.Count}, i32 {elemBytes}, i32 0)");
                if (fields.Count > 0)
                {
                    var basePtr = NextTemp();
                    _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
                    for (int i = 0; i < fields.Count; i++)
                    {
                        var ep = NextTemp();
                        long cv = fields[i].Constant is ulong ul ? unchecked((long)ul) : Convert.ToInt64(fields[i].Constant);
                        _funcs.AppendLine($"  {ep} = getelementptr inbounds {enumLlvm}, ptr {basePtr}, i64 {i}");
                        _funcs.AppendLine($"  store {enumLlvm} {cv}, ptr {ep}");
                    }
                }
                Push(stack, new StackSlot("ptr", true), arrPtr);
                return false;
            }
            if (resolved.Name == "GetNames" && resolved.Parameters.Count == 0)
            {
                var enumType = methodArgs[0];
                var enumDef = enumType.Resolve();
                var fields = enumDef?.Fields.Where(f => f.IsStatic && f.HasConstant).ToList() ?? [];
                var arrPtr = NextTemp();
                _funcs.AppendLine($"  {arrPtr} = call ptr @illvm_array_alloc(i32 {fields.Count}, i32 8, i32 1)");
                if (fields.Count > 0)
                {
                    var basePtr = NextTemp();
                    _funcs.AppendLine($"  {basePtr} = getelementptr inbounds i8, ptr {arrPtr}, i64 40");
                    for (int i = 0; i < fields.Count; i++)
                    {
                        var ep = NextTemp();
                        var strSym = _mod.InternString(fields[i].Name);
                        _funcs.AppendLine($"  {ep} = getelementptr inbounds ptr, ptr {basePtr}, i64 {i}");
                        _funcs.AppendLine($"  store ptr {strSym}, ptr {ep}");
                    }
                }
                Push(stack, new StackSlot("ptr", true), arrPtr);
                return false;
            }
            if (resolved.Name == "IsDefined" && resolved.Parameters.Count == 1)
            {
                var enumType = methodArgs[0];
                var enumDef = enumType.Resolve();
                var (valRaw, valSlot) = Pop(stack);
                if (enumDef != null && enumDef.IsEnum)
                {
                    bool isUnsigned = enumDef.Fields.FirstOrDefault(f => !f.IsStatic)?.FieldType.MetadataType is
                        MetadataType.Byte or MetadataType.UInt16 or MetadataType.UInt32 or MetadataType.UInt64;
                    var i64Val = CoerceValue(valRaw, valSlot.LlvmType, "i64", unsigned: isUnsigned);
                    var helper = _mod.GetOrEmitEnumIsDefinedHelper(enumDef);
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = call i32 @{helper}(i64 {i64Val})");
                    Push(stack, new StackSlot("i32", false), res);
                }
                else
                {
                    Push(stack, new StackSlot("i32", false), "0");
                }
                return false;
            }
            if (resolved.Name == "TryParse" && resolved.Parameters.Count is 2 or 3)
            {
                var enumType = methodArgs[0];
                var enumDef = enumType.Resolve();
                var enumLlvm = _types.MapType(enumType);
                var (outPtr, _) = Pop(stack);
                string ignoreCaseVal = "0";
                if (resolved.Parameters.Count == 3)
                {
                    var (icRaw, icSlot) = Pop(stack);
                    ignoreCaseVal = CoerceValue(icRaw, icSlot.LlvmType, "i32", unsigned: true);
                }
                var (inputVal, inputSlot) = Pop(stack);
                bool isSpan = resolved.Parameters[0].ParameterType.Name.StartsWith("ReadOnlySpan", StringComparison.Ordinal);

                var outI64Slot = NextTemp();
                _funcs.AppendLine($"  {outI64Slot} = alloca i64");
                _funcs.AppendLine($"  store i64 0, ptr {outI64Slot}");

                string charsPtr, charLen;
                string? spanOwnerToRelease = null;
                if (isSpan)
                {
                    var owner = NextTemp();
                    charsPtr = NextTemp();
                    charLen = NextTemp();
                    _funcs.AppendLine($"  {owner} = extractvalue {inputSlot.LlvmType} {inputVal}, 0");
                    _funcs.AppendLine($"  {charsPtr} = extractvalue {inputSlot.LlvmType} {inputVal}, 1");
                    _funcs.AppendLine($"  {charLen} = extractvalue {inputSlot.LlvmType} {inputVal}, 2");
                    spanOwnerToRelease = owner;
                }
                else
                {
                    int eid = _nextLabelId++;
                    var isNull = NextTemp();
                    var lenSlot = NextTemp();
                    var ptrSlot = NextTemp();
                    _funcs.AppendLine($"  {lenSlot} = alloca i32");
                    _funcs.AppendLine($"  {ptrSlot} = alloca ptr");
                    _funcs.AppendLine($"  store i32 0, ptr {lenSlot}");
                    _funcs.AppendLine($"  store ptr null, ptr {ptrSlot}");
                    _funcs.AppendLine($"  {isNull} = icmp eq ptr {inputVal}, null");
                    _funcs.AppendLine($"  br i1 {isNull}, label %bb_ep_done_{eid}, label %bb_ep_nonnull_{eid}");
                    _funcs.AppendLine($"bb_ep_nonnull_{eid}:");
                    var lp = NextTemp();
                    var lv = NextTemp();
                    var cp = NextTemp();
                    _funcs.AppendLine($"  {lp} = getelementptr inbounds i8, ptr {inputVal}, i64 16");
                    _funcs.AppendLine($"  {lv} = load i32, ptr {lp}");
                    _funcs.AppendLine($"  {cp} = getelementptr inbounds i8, ptr {inputVal}, i64 20");
                    _funcs.AppendLine($"  store i32 {lv}, ptr {lenSlot}");
                    _funcs.AppendLine($"  store ptr {cp}, ptr {ptrSlot}");
                    _funcs.AppendLine($"  br label %bb_ep_done_{eid}");
                    _funcs.AppendLine($"bb_ep_done_{eid}:");
                    charsPtr = NextTemp();
                    charLen = NextTemp();
                    _funcs.AppendLine($"  {charsPtr} = load ptr, ptr {ptrSlot}");
                    _funcs.AppendLine($"  {charLen} = load i32, ptr {lenSlot}");
                }

                string okVal = "0";
                if (enumDef != null && enumDef.IsEnum)
                {
                    var (tblSym, tblCount) = _mod.GetOrEmitEnumParseTable(enumDef);
                    okVal = NextTemp();
                    _funcs.AppendLine($"  {okVal} = call i32 @illvm_enum_try_parse_utf16(ptr {charsPtr}, i32 {charLen}, i32 {ignoreCaseVal}, ptr {tblSym}, i32 {tblCount}, ptr {outI64Slot})");
                }
                if (spanOwnerToRelease != null)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {spanOwnerToRelease})");
                else if (inputSlot.IsArc)
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {inputVal})");

                var parsedI64 = NextTemp();
                _funcs.AppendLine($"  {parsedI64} = load i64, ptr {outI64Slot}");
                var coerced = CoerceValue(parsedI64, "i64", enumLlvm, unsigned: false);
                _funcs.AppendLine($"  store {enumLlvm} {coerced}, ptr {outPtr}");
                Push(stack, new StackSlot("i32", false), okVal);
                return false;
            }
        }

        // 零反射泛型 Activator.CreateInstance<T>() 单态化展开为直接 newobj T::.ctor() 或 zeroinitializer
        if (resolved.DeclaringType.FullName == "System.Activator" &&
            resolved.Name == "CreateInstance" &&
            methodArgs.Length == 1)
        {
            var targetT = methodArgs[0];
            if (IsValueTypeReference(targetT))
            {
                var vtLlvm = WidenToStackType(_types.MapType(targetT));
                Push(stack, new StackSlot(vtLlvm, false), IrModuleContext.ZeroLiteral(vtLlvm));
                return false;
            }
            var tDef = targetT.Resolve();
            var ctor = tDef?.Methods.FirstOrDefault(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0);
            if (ctor != null)
            {
                var ensureCctor = _mod.GetCctorEnsureHelper(targetT);
                if (ensureCctor != null)
                    _funcs.AppendLine($"  call void @{ensureCctor}(ptr swifterror %eh.err)");
                var layout = _types.GetOrCreateLayout(targetT);
                var szPtr = NextTemp();
                var szVal = NextTemp();
                var objPtr = NextTemp();
                _funcs.AppendLine($"  {szPtr} = getelementptr {layout.LlvmTypeName}, ptr null, i32 1");
                _funcs.AppendLine($"  {szVal} = ptrtoint ptr {szPtr} to i64");
                var actAllocFn = (_ownership != null && _ownership.IsGroupRcType(layout.SpecType))
                    ? "@illvm_cwso_alloc"
                    : "@illvm_arc_alloc";
                _funcs.AppendLine($"  {objPtr} = call ptr {actAllocFn}(i64 {szVal}, ptr {layout.VTableGlobalName})");
                var specCtor = new SpecializedMethod(ctor, GenericContext.ExtractTypeArgs(targetT), []);
                _funcs.AppendLine($"  call void @{_mod.ResolveMethodSymbol(specCtor)}(ptr {objPtr}, ptr swifterror %eh.err)");
                Push(stack, new StackSlot("ptr", true), objPtr);
                return false;
            }
            Push(stack, new StackSlot("ptr", true), "null");
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.RuntimeHelpers" &&
            resolved.Name == "IsReferenceOrContainsReferences" && methodArgs.Length == 1)
        {
            bool hasRef = _types.IsReferenceOrContainsReferences(methodArgs[0]);
            Push(stack, new StackSlot("i32", false), hasRef ? "1" : "0");
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.RuntimeHelpers" &&
            resolved.Name == "CreateSpan" && methodArgs.Length == 1)
        {
            var (handleVal, handleSlot) = Pop(stack);
            var hPtr = CoerceValue(handleVal, handleSlot.LlvmType, "ptr", unsigned: true);
            var elemType = methodArgs[0];
            var elemLlvm = _types.MapType(elemType);
            var rosType = new GenericInstanceType(resolved.ReturnType.Resolve() ?? throw new InvalidOperationException());
            rosType.GenericArguments.Add(elemType);
            var rosLlvm = _types.MapType(rosType);

            var rvaLen = NextTemp();
            var rvaPtr = NextTemp();
            var elemSzPtr = NextTemp();
            var elemSz = NextTemp();
            var count64 = NextTemp();
            var count32 = NextTemp();
            var s0 = NextTemp();
            var s1 = NextTemp();
            _funcs.AppendLine($"  {rvaLen} = load i64, ptr {hPtr}");
            _funcs.AppendLine($"  {rvaPtr} = getelementptr inbounds i8, ptr {hPtr}, i64 8");
            _funcs.AppendLine($"  {elemSzPtr} = getelementptr {elemLlvm}, ptr null, i32 1");
            _funcs.AppendLine($"  {elemSz} = ptrtoint ptr {elemSzPtr} to i64");
            _funcs.AppendLine($"  {count64} = udiv i64 {rvaLen}, {elemSz}");
            _funcs.AppendLine($"  {count32} = trunc i64 {count64} to i32");
            _funcs.AppendLine($"  {s0} = insertvalue {rosLlvm} zeroinitializer, ptr {rvaPtr}, 1");
            _funcs.AppendLine($"  {s1} = insertvalue {rosLlvm} {s0}, i32 {count32}, 2");
            Push(stack, new StackSlot(rosLlvm, false, rosType), s1);
            return false;
        }

        // 零开销泛型内建方法展开
        if (_mod.IsX86_64 &&
            resolved.IsStatic &&
            resolved.DeclaringType.FullName.StartsWith("System.Runtime.Intrinsics.X86.", StringComparison.Ordinal) &&
            TryEmitX86Intrinsic(resolved, methodRef, ctx, stack))
        {
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.CompilerIntrinsics")
        {
            if (resolved.Name == "MemberwiseClone" && resolved.Parameters.Count == 1)
            {
                var (objVal, objSlot) = Pop(stack);
                _mod.RequestMemberwiseCloneSupport();
                var cloneRes = NextTemp();
                _funcs.AppendLine($"  {cloneRes} = call ptr @illvm_memberwise_clone(ptr {objVal})");
                if (objSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
                Push(stack, new StackSlot("ptr", true), cloneRes);
                return false;
            }
            if (resolved.Name == "GenericGetHashCode" && methodArgs.Length == 1)
            {
                return EmitIntrinsicHashCode(methodArgs[0], stack);
            }
            if (resolved.Name == "GenericEquals" && methodArgs.Length == 1)
            {
                return EmitIntrinsicEquals(methodArgs[0], stack);
            }
            if (resolved.Name == "GenericCompare" && methodArgs.Length == 1)
            {
                return EmitIntrinsicCompare(methodArgs[0], resolved.DeclaringType, stack);
            }
            if (resolved.Name == "GetArrayDataPointer" && methodArgs.Length == 1)
            {
                EmitIntrinsicDataPointer(stack, 40);
                return false;
            }
            if (resolved.Name == "GetStringDataPointer" && methodArgs.Length == 0)
            {
                EmitIntrinsicDataPointer(stack, 20);
                return false;
            }
            if (resolved.Name == "SpanElementAddress" && methodArgs.Length == 1)
            {
                EmitIntrinsicSpanElementAddress(methodArgs[0], stack);
                return false;
            }
            if (resolved.Name == "SpanRead" && methodArgs.Length == 1)
            {
                EmitIntrinsicSpanRead(methodArgs[0], stack);
                return false;
            }
            if (resolved.Name == "SpanWrite" && methodArgs.Length == 1)
            {
                EmitIntrinsicSpanWrite(methodArgs[0], stack);
                return false;
            }
            if (resolved.Name == "SpanTryToString" && methodArgs.Length == 1)
            {
                EmitIntrinsicSpanTryToString(methodArgs[0], stack);
                return false;
            }
            if (resolved.Name == "SpanAsRef" && methodArgs.Length == 1)
            {
                var (ptrVal, ptrSlot) = Pop(stack);
                var p = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
                Push(stack, new StackSlot("ptr", false), p);
                return false;
            }
            if (resolved.Name == "TypeImplementsInterface")
            {
                var (ifaceVal, ifaceSlot) = Pop(stack);
                var (srcVal, srcSlot) = Pop(stack);
                var s32 = CoerceValue(srcVal, srcSlot.LlvmType, "i32", unsigned: false);
                var i32 = CoerceValue(ifaceVal, ifaceSlot.LlvmType, "i32", unsigned: false);
                var helper = _mod.RequestTypeImplementsInterfaceHelper();
                var r = NextTemp();
                _funcs.AppendLine($"  {r} = call i32 @{helper}(i32 {s32}, i32 {i32})");
                Push(stack, new StackSlot("i32", false), r);
                return false;
            }
            if (resolved.Name == "GetEmbeddedResourceBytes")
            {
                var (nameVal, nameSlot) = Pop(stack);
                var helper = _mod.RequestEmbeddedResourceHelper();
                var r = NextTemp();
                _funcs.AppendLine($"  {r} = call ptr @{helper}(ptr {nameVal})");
                if (nameSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {nameVal})");
                Push(stack, new StackSlot("ptr", true), r);
                return false;
            }
            if (resolved.Name is "GetPropertiesForType" or "GetFieldsForType" or "GetConstructorsForType" or "GetMethodsForType" or "CreateInstanceByTypeId"
                && methodArgs.Length == 0)
            {
                var (tidVal, tidSlot) = Pop(stack);
                var tidI32 = CoerceValue(tidVal, tidSlot.LlvmType, "i32", false);
                string fn = resolved.Name switch
                {
                    "GetPropertiesForType" => _mod.RequestReflectionProperties(),
                    "GetFieldsForType" => _mod.RequestReflectionFields(),
                    "GetConstructorsForType" => _mod.RequestReflectionConstructors(),
                    "GetMethodsForType" => _mod.RequestReflectionMethods(),
                    _ => _mod.RequestActivatorCreateInstance()
                };
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call ptr @{fn}(i32 {tidI32})");
                Push(stack, new StackSlot("ptr", true), res);
                return false;
            }
        }

        // 第一层静态 Type 标识 + 编译期常量折叠（typeof(T) == typeof(U) / IsValueType / Name / FullName 等 0 字节蒸发）
        if (resolved.DeclaringType.FullName == "System.RuntimeTypeHandle" && resolved.Name == "get_Value" && resolved.Parameters.Count == 0)
        {
            var (addrVal, _) = Pop(stack);
            var loaded = NextTemp();
            _funcs.AppendLine($"  {loaded} = load ptr, ptr {addrVal}");
            Push(stack, new StackSlot("ptr", false), loaded);
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Type")
        {
            if (resolved.Name == "GetTypeFromHandle" && resolved.Parameters.Count == 1)
            {
                var (hVal, hSlot) = Pop(stack);
                Push(stack, new StackSlot("ptr", false, hSlot.KnownTypeRef), hVal);
                return false;
            }
            if (resolved.Name is "op_Equality" or "op_Inequality" && resolved.Parameters.Count == 2)
            {
                var (rVal, rSlot) = Pop(stack);
                var (lVal, lSlot) = Pop(stack);
                if (lSlot.KnownTypeRef != null && rSlot.KnownTypeRef != null)
                {
                    bool eq = IrModuleContext.FormatTypeKeyWithRank(lSlot.KnownTypeRef) == IrModuleContext.FormatTypeKeyWithRank(rSlot.KnownTypeRef);
                    bool res = resolved.Name == "op_Equality" ? eq : !eq;
                    Push(stack, new StackSlot("i32", false), res ? "1" : "0");
                    return false;
                }
                var cmp = NextTemp();
                var ext = NextTemp();
                _funcs.AppendLine($"  {cmp} = icmp {(resolved.Name == "op_Equality" ? "eq" : "ne")} ptr {lVal}, {rVal}");
                _funcs.AppendLine($"  {ext} = zext i1 {cmp} to i32");
                if (lSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lVal})");
                if (rSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rVal})");
                Push(stack, new StackSlot("i32", false), ext);
                return false;
            }
            if (resolved.HasThis && resolved.Parameters.Count == 0 && stack.Count > 0 && stack[^1].KnownTypeRef != null)
            {
                var kt = stack[^1].KnownTypeRef!;
                var kDef = kt.Resolve();
                bool? foldedBool = resolved.Name switch
                {
                    "get_IsValueType" => kt.IsValueType,
                    "get_IsInterface" => kDef != null && kDef.IsInterface,
                    "get_IsEnum" => kDef != null && kDef.IsEnum,
                    "get_IsAbstract" => kDef != null && kDef.IsAbstract,
                    "get_IsSealed" => kDef != null && kDef.IsSealed,
                    "get_IsArray" => kt is ArrayType,
                    "get_IsPrimitive" => kt.IsPrimitive,
                    "get_IsClass" => !kt.IsValueType && (kDef == null || !kDef.IsInterface),
                    _ => null
                };
                if (foldedBool.HasValue)
                {
                    Pop(stack);
                    Push(stack, new StackSlot("i32", false), foldedBool.Value ? "1" : "0");
                    return false;
                }
                if (resolved.Name == "get_Name")
                {
                    Pop(stack);
                    Push(stack, new StackSlot("ptr", false), _mod.InternString(kt.Name));
                    return false;
                }
                if (resolved.Name == "get_FullName")
                {
                    Pop(stack);
                    Push(stack, new StackSlot("ptr", false), _mod.InternString(kt.FullName));
                    return false;
                }
            }
            if (resolved.HasThis && resolved.Parameters.Count == 0 && resolved.Name is "get_Name" or "get_FullName")
            {
                var (tVal, tSlot) = Pop(stack);
                var helper = resolved.Name == "get_Name" ? "@illvm_type_get_name" : "@illvm_type_get_fullname";
                var r = NextTemp();
                _funcs.AppendLine($"  {r} = call ptr {helper}(ptr {tVal})");
                if (tSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {tVal})");
                Push(stack, new StackSlot("ptr", true), r);
                return false;
            }
        }

        if (resolved.DeclaringType.FullName == "System.Object" && resolved.Name == "GetType" && resolved.Parameters.Count == 0)
        {
            var (objVal, objSlot) = Pop(stack);
            if (constrainedType != null && IsValueTypeReference(constrainedType))
            {
                var (typeSym, _) = _mod.GetOrCreateTypeGlobal(constrainedType);
                Push(stack, new StackSlot("ptr", false, constrainedType), typeSym);
                return false;
            }
            bool shouldRelease = objSlot.IsArc;
            if (derefConstrainedRefThis)
            {
                var loadedObj = NextTemp();
                _funcs.AppendLine($"  {loadedObj} = load ptr, ptr {objVal}");
                objVal = loadedObj;
                shouldRelease = false;
            }
            var helper = _mod.EnsureGetTypeByIdHelper();
            var vtAddr = NextTemp();
            var vt = NextTemp();
            var tidAddr = NextTemp();
            var tid = NextTemp();
            var res = NextTemp();
            _funcs.AppendLine($"  {vtAddr} = getelementptr inbounds %IllvmObjectHeader, ptr {objVal}, i32 0, i32 0");
            _funcs.AppendLine($"  {vt} = load ptr, ptr {vtAddr}");
            _funcs.AppendLine($"  {tidAddr} = getelementptr inbounds %IllvmVTable, ptr {vt}, i32 0, i32 1");
            _funcs.AppendLine($"  {tid} = load i32, ptr {tidAddr}");
            _funcs.AppendLine($"  {res} = call ptr @{helper}(i32 {tid})");
            if (shouldRelease) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
            Push(stack, new StackSlot("ptr", false), res);
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.Unsafe" && methodArgs.Length == 2 && resolved.Name == "As")
        {
            var (pVal, pSlot) = Pop(stack);
            var p = CoerceValue(pVal, pSlot.LlvmType, "ptr", unsigned: true);
            Push(stack, new StackSlot("ptr", false), p);
            return false;
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.Unsafe" && methodArgs.Length == 1)
        {
            var elemType = methodArgs[0];
            var elemLlvm = _types.MapType(elemType);
            if (resolved.Name == "As")
            {
                var (oVal, oSlot) = Pop(stack);
                Push(stack, new StackSlot("ptr", oSlot.IsArc, oSlot.KnownTypeRef, oSlot.IsBorrowed, oSlot.BorrowedLocalIndex), oVal);
                return false;
            }
            if (resolved.Name == "SizeOf")
            {
                if (elemLlvm == "void")
                {
                    Push(stack, new StackSlot("i32", false), "0");
                    return false;
                }
                var szPtr = NextTemp();
                var sz32 = NextTemp();
                _funcs.AppendLine($"  {szPtr} = getelementptr {elemLlvm}, ptr null, i32 1");
                _funcs.AppendLine($"  {sz32} = ptrtoint ptr {szPtr} to i32");
                Push(stack, new StackSlot("i32", false), sz32);
                return false;
            }
            if (resolved.Name is "Read" or "ReadUnaligned")
            {
                var (srcVal, srcSlot) = Pop(stack);
                var srcPtr = CoerceValue(srcVal, srcSlot.LlvmType, "ptr", unsigned: true);
                var loaded = NextTemp();
                _funcs.AppendLine($"  {loaded} = load {elemLlvm}, ptr {srcPtr}");
                bool isArc = TypeLayoutEngine.IsArcManaged(elemType);
                if (isArc) _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
                else if (LlvmTypeMapper.IsAggregate(elemLlvm) && HasStructArcFields(elemType))
                    EmitRetainStructArcFields(elemType, srcPtr);
                var stackType = WidenToStackType(elemLlvm);
                Push(stack, new StackSlot(stackType, isArc), CoerceValue(loaded, elemLlvm, stackType, LlvmTypeMapper.IsUnsigned(elemType)));
                return false;
            }
            if (resolved.Name is "Write" or "WriteUnaligned")
            {
                var (val, valSlot) = Pop(stack);
                var (dstVal, dstSlot) = Pop(stack);
                var dstPtr = CoerceValue(dstVal, dstSlot.LlvmType, "ptr", unsigned: true);
                var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, LlvmTypeMapper.IsUnsigned(elemType));
                if (TypeLayoutEngine.IsArcManaged(elemType))
                {
                    EnsureOwned(coerced, valSlot);
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load ptr, ptr {dstPtr}");
                    _funcs.AppendLine($"  store ptr {coerced}, ptr {dstPtr}");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
                }
                else if (LlvmTypeMapper.IsAggregate(elemLlvm) && HasStructArcFields(elemType))
                {
                    var old = NextTemp();
                    _funcs.AppendLine($"  {old} = load {elemLlvm}, ptr {dstPtr}");
                    _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {dstPtr}");
                    EmitReleaseStructValueArcFields(elemType, old);
                }
                else
                {
                    _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {dstPtr}");
                }
                return false;
            }
            if (resolved.Name is "AsRef" or "AsPointer")
            {
                var (pVal, pSlot) = Pop(stack);
                var p = CoerceValue(pVal, pSlot.LlvmType, "ptr", unsigned: true);
                Push(stack, new StackSlot("ptr", false), p);
                return false;
            }
            if (resolved.Name == "Add")
            {
                var (offVal, offSlot) = Pop(stack);
                var (srcVal, srcSlot) = Pop(stack);
                var srcPtr = CoerceValue(srcVal, srcSlot.LlvmType, "ptr", unsigned: true);
                var off64 = CoerceValue(offVal, offSlot.LlvmType, "i64", unsigned: false);
                var gep = NextTemp();
                _funcs.AppendLine($"  {gep} = getelementptr {elemLlvm}, ptr {srcPtr}, i64 {off64}");
                Push(stack, new StackSlot("ptr", false), gep);
                return false;
            }
            if (resolved.Name == "AddByteOffset")
            {
                var (offVal, offSlot) = Pop(stack);
                var (srcVal, srcSlot) = Pop(stack);
                var srcPtr = CoerceValue(srcVal, srcSlot.LlvmType, "ptr", unsigned: true);
                var off64 = CoerceValue(offVal, offSlot.LlvmType, "i64", unsigned: false);
                var gep = NextTemp();
                _funcs.AppendLine($"  {gep} = getelementptr i8, ptr {srcPtr}, i64 {off64}");
                Push(stack, new StackSlot("ptr", false), gep);
                return false;
            }
        }

        if (resolved.DeclaringType.FullName == "System.Runtime.InteropServices.Marshal" && methodArgs.Length == 1)
        {
            if (resolved.Name == "GetFunctionPointerForDelegate")
            {
                var (delVal, delSlot) = Pop(stack);
                var regFn = _mod.GetOrEmitDelegateCallbackRegistrar(methodArgs[0]);
                var resPtr = NextTemp();
                _funcs.AppendLine($"  {resPtr} = call ptr @{regFn}(ptr {delVal})");
                if (delSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {delVal})");
                Push(stack, new StackSlot("ptr", false), resPtr);
                return false;
            }
            if (resolved.Name == "GetDelegateForFunctionPointer")
            {
                var (ptrVal, ptrSlot) = Pop(stack);
                var fnPtr = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
                var delObj = NextTemp();
                _funcs.AppendLine($"  {delObj} = call ptr @illvm_delegate_alloc(ptr null, ptr {fnPtr})");
                Push(stack, new StackSlot("ptr", true), delObj);
                return false;
            }
        }

        // 委托调用：Delegate.Invoke(args...) -> 从 %IllvmDelegate 取出 target 和 fnPtr 间接调用
        if (TypeLayoutEngine.IsDelegateType(resolved.DeclaringType) && resolved.Name == "Invoke")
        {
            EmitDelegateInvoke(specCallee, stack);
            return true;
        }

        int totalArgs = IrModuleContext.GetTotalArgCount(resolved);
        var popped = new (string Val, StackSlot Slot)[totalArgs];
        for (int i = totalArgs - 1; i >= 0; i--)
            popped[i] = Pop(stack);

        if (derefConstrainedRefThis && totalArgs > 0)
        {
            var deref = NextTemp();
            _funcs.AppendLine($"  {deref} = load ptr, ptr {popped[0].Val}");
            _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {deref})");
            popped[0] = (deref, new StackSlot("ptr", true));
        }
        else if (boxConstrainedValueType != null && totalArgs > 0)
        {
            var boxInfo = _mod.GetOrCreateBoxType(boxConstrainedValueType);
            var rawVal = NextTemp();
            var szPtr = NextTemp();
            var szVal = NextTemp();
            var boxPtr = NextTemp();
            var payPtr = NextTemp();
            _funcs.AppendLine($"  {rawVal} = load {boxInfo.PayloadLlvmType}, ptr {popped[0].Val}");
            _funcs.AppendLine($"  {szPtr} = getelementptr {boxInfo.BoxLlvmType}, ptr null, i32 1");
            _funcs.AppendLine($"  {szVal} = ptrtoint ptr {szPtr} to i64");
            _funcs.AppendLine($"  {boxPtr} = call ptr @illvm_arc_alloc(i64 {szVal}, ptr {boxInfo.VTableGlobalName})");
            _funcs.AppendLine($"  {payPtr} = getelementptr inbounds {boxInfo.BoxLlvmType}, ptr {boxPtr}, i32 0, i32 1");
            _funcs.AppendLine($"  store {boxInfo.PayloadLlvmType} {rawVal}, ptr {payPtr}");
            if (LlvmTypeMapper.IsAggregate(boxInfo.PayloadLlvmType) && HasStructArcFields(boxConstrainedValueType))
                EmitRetainStructArcFields(boxConstrainedValueType, payPtr);
            popped[0] = (boxPtr, new StackSlot("ptr", true));
        }

        bool isExternalPInvoke = isPInvoke && ReachabilityAnalyzer.IsExternalPInvoke(resolved);
        bool isUnicodePInvoke = isExternalPInvoke && ReachabilityAnalyzer.IsPInvokeUnicode(resolved);
        var marshaledTemps = isExternalPInvoke ? new List<string>() : null;
        var sbMarshalEntries = isExternalPInvoke ? new List<(string SbPtr, string NativeBuf, ReachabilityAnalyzer.PInvokeStringMarshalKind Kind, TypeDefinition SbDef)>() : null;

        var formattedArgs = new List<string>(totalArgs);
        for (int i = 0; i < totalArgs; i++)
        {
            var (expectedLlvm, _, cecilType) = _mod.GetArgInfo(specCallee, i);
            var coerced = CoerceValue(popped[i].Val, popped[i].Slot.LlvmType, expectedLlvm, LlvmTypeMapper.IsUnsigned(cecilType));
            if (isExternalPInvoke && i < resolved.Parameters.Count && cecilType.MetadataType == MetadataType.String)
            {
                var paramDef = resolved.Parameters[i];
                var kind = ReachabilityAnalyzer.GetStringMarshalKind(paramDef, paramDef, isUnicodePInvoke);
                var mTmp = NextTemp();
                var helper = kind switch
                {
                    ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf16 => "@illvm_marshal_string_to_utf16",
                    ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf8 => "@illvm_marshal_string_to_utf8",
                    _ => "@illvm_marshal_string_to_ansi"
                };
                _funcs.AppendLine($"  {mTmp} = call ptr {helper}(ptr {coerced})");
                if (kind != ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf16)
                    marshaledTemps!.Add(mTmp);
                coerced = mTmp;
            }
            else if (isExternalPInvoke && i < resolved.Parameters.Count && cecilType.FullName == "System.Text.StringBuilder")
            {
                var sbDef = cecilType.Resolve();
                if (sbDef != null)
                {
                    var paramDef = resolved.Parameters[i];
                    var kind = ReachabilityAnalyzer.GetStringMarshalKind(paramDef, paramDef, isUnicodePInvoke);
                    var capDef = sbDef.Methods.First(m => m.Name == "get_Capacity" && m.Parameters.Count == 0);
                    var toStrDef = sbDef.Methods.First(m => m.Name == "ToString" && m.Parameters.Count == 0);
                    var capSym = LlvmTypeMapper.MangleMethodName(new SpecializedMethod(capDef, [], []));
                    var toStrSym = LlvmTypeMapper.MangleMethodName(new SpecializedMethod(toStrDef, [], []));
                    var allocHelper = kind switch
                    {
                        ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf16 => "@illvm_marshal_sb_alloc_utf16",
                        ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf8 => "@illvm_marshal_sb_alloc_utf8",
                        _ => "@illvm_marshal_sb_alloc_ansi"
                    };

                    var isNull = NextTemp();
                    var lblNonNull = $"sb_nn_{_nextLabelId++}";
                    var lblDone = $"sb_done_{_nextLabelId++}";
                    var bufSlot = NextTemp();
                    _funcs.AppendLine($"  {bufSlot} = alloca ptr");
                    _funcs.AppendLine($"  store ptr null, ptr {bufSlot}");
                    _funcs.AppendLine($"  {isNull} = icmp eq ptr {coerced}, null");
                    _funcs.AppendLine($"  br i1 {isNull}, label %{lblDone}, label %{lblNonNull}");
                    _funcs.AppendLine($"{lblNonNull}:");
                    var capVal = NextTemp();
                    var initStr = NextTemp();
                    var nativeBuf = NextTemp();
                    _funcs.AppendLine($"  {capVal} = call i32 @{capSym}(ptr {coerced}, ptr swifterror %eh.err)");
                    _funcs.AppendLine($"  {initStr} = call ptr @{toStrSym}(ptr {coerced}, ptr swifterror %eh.err)");
                    _funcs.AppendLine($"  {nativeBuf} = call ptr {allocHelper}(ptr {initStr}, i32 {capVal})");
                    _funcs.AppendLine($"  call void @illvm_arc_release(ptr {initStr})");
                    _funcs.AppendLine($"  store ptr {nativeBuf}, ptr {bufSlot}");
                    _funcs.AppendLine($"  br label %{lblDone}");
                    _funcs.AppendLine($"{lblDone}:");
                    var loadedBuf = NextTemp();
                    _funcs.AppendLine($"  {loadedBuf} = load ptr, ptr {bufSlot}");
                    sbMarshalEntries!.Add((coerced, loadedBuf, kind, sbDef));
                    marshaledTemps!.Add(loadedBuf);
                    coerced = loadedBuf;
                }
            }
            if (isExternalPInvoke && LlvmTypeMapper.IsAggregate(expectedLlvm))
            {
                var pInfo = _mod.ClassifyWin64PInvokeType(cecilType);
                var tmpSlot = NextTemp();
                _funcs.AppendLine($"  {tmpSlot} = alloca {expectedLlvm}");
                _funcs.AppendLine($"  store {expectedLlvm} {coerced}, ptr {tmpSlot}");
                if (pInfo.IsIndirect)
                {
                    formattedArgs.Add($"ptr {tmpSlot}");
                }
                else
                {
                    var packed = NextTemp();
                    _funcs.AppendLine($"  {packed} = load {pInfo.AbiType}, ptr {tmpSlot}");
                    formattedArgs.Add($"{pInfo.AbiType} {packed}");
                }
                continue;
            }
            var paramAttr = (isPInvoke && expectedLlvm == "i1") ? "i1 zeroext" : expectedLlvm;
            formattedArgs.Add($"{paramAttr} {coerced}");
        }

        var concreteRet = specCallee.Context.Substitute(resolved.ReturnType);
        var retLlvm = _types.MapType(concreteRet);
        bool retIsArc = TypeLayoutEngine.IsArcManaged(concreteRet);

        bool isInterfaceCall = !isPInvoke &&
            ((resolved.DeclaringType.IsInterface && !resolved.IsStatic) ||
             (isVirtualCall && resolved.DeclaringType.FullName == "System.Object" && resolved.IsVirtual) ||
             (isVirtualCall && resolved.IsVirtual && !resolved.IsFinal && !resolved.IsStatic &&
              resolved.HasGenericParameters && !resolved.DeclaringType.IsValueType &&
              resolved.DeclaringType.FullName != "System.Object"));
        bool useVTableDispatch = isVirtualCall && !isPInvoke && !isInterfaceCall && resolved.IsVirtual && !resolved.IsFinal
            && !resolved.DeclaringType.IsValueType && resolved.DeclaringType.FullName != "System.Object";

        string calleeExpr;
        bool isTrimmedUnconstructedCall = false;
        if (isInterfaceCall)
        {
            calleeExpr = "@" + IrModuleContext.MangleInterfaceDispatchName(specCallee);
        }
        else if (useVTableDispatch)
        {
            var declLayout = _types.GetOrCreateLayout(concreteDecl);
            var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(resolved, specCallee.Context);
            int slotIdx = declLayout.VTableSlotLookup[sigKey];
            var thisVal = popped[0].Val;
            var vtFieldPtr = NextTemp();
            var vtPtr = NextTemp();
            var fnSlotPtr = NextTemp();
            var fnPtr = NextTemp();
            _funcs.AppendLine($"  {vtFieldPtr} = getelementptr inbounds %IllvmObjectHeader, ptr {thisVal}, i32 0, i32 0");
            _funcs.AppendLine($"  {vtPtr} = load ptr, ptr {vtFieldPtr}");
            _funcs.AppendLine($"  {fnSlotPtr} = getelementptr inbounds {declLayout.VTableTypeName}, ptr {vtPtr}, i32 0, i32 {3 + slotIdx}");
            _funcs.AppendLine($"  {fnPtr} = load ptr, ptr {fnSlotPtr}");
            calleeExpr = fnPtr;
        }
        else
        {
            if (resolved.IsStatic && !resolved.IsConstructor)
            {
                var ensureCallCctor = _mod.GetCctorEnsureHelper(concreteDecl);
                if (ensureCallCctor != null)
                    _funcs.AppendLine($"  call void @{ensureCallCctor}(ptr swifterror %eh.err)");
            }
            if (!isPInvoke && _mod.ReachableMethodKeys != null && !_mod.ReachableMethodKeys.Contains(specCallee.Key))
            {
                isTrimmedUnconstructedCall = true;
                calleeExpr = "";
            }
            else
            {
                string sym = isPInvoke
                    ? ReachabilityAnalyzer.GetPInvokeEntryPoint(resolved)
                    : _mod.ResolveMethodSymbol(specCallee);
                calleeExpr = "@" + sym;
            }
        }

        if (!isPInvoke)
            formattedArgs.Add("ptr swifterror %eh.err");

        string? resVal = null;
        if (isTrimmedUnconstructedCall)
        {
            if (retLlvm != "void")
                resVal = IrModuleContext.ZeroLiteral(retLlvm);
        }
        else if (isExternalPInvoke && LlvmTypeMapper.IsAggregate(retLlvm))
        {
            var retInfo = _mod.ClassifyWin64PInvokeType(concreteRet);
            var retSlot = NextTemp();
            _funcs.AppendLine($"  {retSlot} = alloca {retLlvm}");
            if (retInfo.IsIndirect)
            {
                formattedArgs.Insert(0, $"ptr sret({retLlvm}) {retSlot}");
                _funcs.AppendLine($"  call void {calleeExpr}({string.Join(", ", formattedArgs)})");
            }
            else
            {
                var rawRet = NextTemp();
                _funcs.AppendLine($"  {rawRet} = call {retInfo.AbiType} {calleeExpr}({string.Join(", ", formattedArgs)})");
                _funcs.AppendLine($"  store {retInfo.AbiType} {rawRet}, ptr {retSlot}");
            }
            resVal = NextTemp();
            _funcs.AppendLine($"  {resVal} = load {retLlvm}, ptr {retSlot}");
        }
        else if (retLlvm == "void")
        {
            _funcs.AppendLine($"  call void {calleeExpr}({string.Join(", ", formattedArgs)})");
        }
        else
        {
            resVal = NextTemp();
            _funcs.AppendLine($"  {resVal} = call {retLlvm} {calleeExpr}({string.Join(", ", formattedArgs)})");
        }

        if (sbMarshalEntries != null)
        {
            foreach (var (sbPtr, nativeBuf, kind, sbDef) in sbMarshalEntries)
            {
                var clearDef = sbDef.Methods.First(m => m.Name == "Clear" && m.Parameters.Count == 0);
                var appendDef = sbDef.Methods.First(m => m.Name == "Append" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.String);
                var clearSym = LlvmTypeMapper.MangleMethodName(new SpecializedMethod(clearDef, [], []));
                var appendSym = LlvmTypeMapper.MangleMethodName(new SpecializedMethod(appendDef, [], []));
                var toStrHelper = kind switch
                {
                    ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf16 => "@illvm_marshal_utf16_to_str",
                    ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf8 => "@illvm_marshal_utf8_to_str",
                    _ => "@illvm_marshal_ansi_to_str"
                };

                var isNull = NextTemp();
                var lblWb = $"sb_wb_{_nextLabelId++}";
                var lblDone = $"sb_wb_done_{_nextLabelId++}";
                _funcs.AppendLine($"  {isNull} = icmp eq ptr {nativeBuf}, null");
                _funcs.AppendLine($"  br i1 {isNull}, label %{lblDone}, label %{lblWb}");
                _funcs.AppendLine($"{lblWb}:");
                var newStr = NextTemp();
                var clearRet = NextTemp();
                var appRet = NextTemp();
                _funcs.AppendLine($"  {newStr} = call ptr {toStrHelper}(ptr {nativeBuf})");
                _funcs.AppendLine($"  {clearRet} = call ptr @{clearSym}(ptr {sbPtr}, ptr swifterror %eh.err)");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {clearRet})");
                _funcs.AppendLine($"  {appRet} = call ptr @{appendSym}(ptr {sbPtr}, ptr {newStr}, ptr swifterror %eh.err)");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {appRet})");
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {newStr})");
                _funcs.AppendLine($"  br label %{lblDone}");
                _funcs.AppendLine($"{lblDone}:");
            }
        }

        if (marshaledTemps != null)
        {
            for (int i = 0; i < marshaledTemps.Count; i++)
                _funcs.AppendLine($"  call void @illvm_marshal_free(ptr {marshaledTemps[i]})");
        }

        if (isExternalPInvoke && resVal != null && concreteRet.MetadataType == MetadataType.String)
        {
            var retKind = ReachabilityAnalyzer.GetStringMarshalKind(resolved.MethodReturnType, resolved.MethodReturnType, isUnicodePInvoke);
            var retHelper = retKind switch
            {
                ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf16 => "@illvm_marshal_utf16_to_str",
                ReachabilityAnalyzer.PInvokeStringMarshalKind.Utf8 => "@illvm_marshal_utf8_to_str",
                _ => "@illvm_marshal_ansi_to_str"
            };
            var converted = NextTemp();
            _funcs.AppendLine($"  {converted} = call ptr {retHelper}(ptr {resVal})");
            resVal = converted;
        }

        for (int i = 0; i < totalArgs; i++)
        {
            if (popped[i].Slot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {popped[i].Val})");
            else if (LlvmTypeMapper.IsAggregate(popped[i].Slot.LlvmType))
            {
                var (_, _, cecilType) = _mod.GetArgInfo(specCallee, i);
                if (HasStructArcFields(cecilType))
                    EmitReleaseStructValueArcFields(cecilType, popped[i].Val);
            }
        }

        if (resVal != null)
        {
            var stackType = WidenToStackType(retLlvm);
            Push(stack, new StackSlot(stackType, retIsArc), CoerceValue(resVal, retLlvm, stackType, LlvmTypeMapper.IsUnsigned(concreteRet)));
        }
        if (isPInvoke) return false;
        if (_noThrowMethods != null)
        {
            bool isDirectCall = !isVirtualCall || resolved.IsFinal || !resolved.IsVirtual ||
                                resolved.DeclaringType.IsSealed || resolved.DeclaringType.IsValueType;
            var calleeMangled = LlvmTypeMapper.MangleMethodName(specCallee);
            if (isDirectCall)
            {
                if (_noThrowMethods.Contains(calleeMangled) &&
                    (resolved.HasThis || _mod.GetCctorEnsureHelper(concreteDecl) == null))
                    return false;
            }
            else if (_noThrowMethods.Contains("virt:" + calleeMangled))
            {
                return false;
            }
        }
        return true;
    }

    private bool IsNewobjNoThrow(MethodReference ctorRef, GenericContext ctx)
    {
        if (ctx.Substitute(ctorRef.DeclaringType) is ArrayType { Rank: >= 2 })
            return true;
        var ctorDef = ctorRef.Resolve();
        if (ctorDef == null) return false;
        if (ctorDef.DeclaringType.FullName == "System.String" || TypeLayoutEngine.IsDelegateType(ctorDef.DeclaringType))
            return true;
        var concreteDecl = ctx.Substitute(ctorRef.DeclaringType);
        if (_mod.GetCctorEnsureHelper(concreteDecl) != null)
            return false;
        var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
        var specCtor = new SpecializedMethod(ctorDef, typeArgs, []);
        return _noThrowMethods != null && _noThrowMethods.Contains(LlvmTypeMapper.MangleMethodName(specCtor));
    }

    private bool EmitCalli(CallSite callSite, GenericContext ctx, List<StackSlot> stack)
    {
        // ECMA-335: calli 栈顶是函数指针，下方依次为 arg0..argN-1
        var (fnPtrVal, fnPtrSlot) = Pop(stack);
        var fnPtr = CoerceValue(fnPtrVal, fnPtrSlot.LlvmType, "ptr", unsigned: true);

        int paramCount = callSite.Parameters.Count;
        int totalArgs = paramCount + (callSite.HasThis ? 1 : 0);
        var popped = new (string Val, StackSlot Slot)[totalArgs];
        for (int i = totalArgs - 1; i >= 0; i--)
            popped[i] = Pop(stack);

        var formattedArgs = new List<string>(totalArgs);
        var argCecilTypes = new TypeReference?[totalArgs];
        int offset = 0;
        if (callSite.HasThis)
        {
            var coercedThis = CoerceValue(popped[0].Val, popped[0].Slot.LlvmType, "ptr", unsigned: true);
            formattedArgs.Add($"ptr {coercedThis}");
            offset = 1;
        }

        bool isUnmanagedCalli = callSite.CallingConvention != MethodCallingConvention.Default;
        bool isMemberFunc = false;
        if (isUnmanagedCalli)
        {
            var rtCheck = callSite.ReturnType;
            while (rtCheck is OptionalModifierType optMod)
            {
                if (optMod.ModifierType.Name == "CallConvMemberFunction") isMemberFunc = true;
                rtCheck = optMod.ElementType;
            }
        }

        for (int i = 0; i < paramCount; i++)
        {
            var pt = ctx.Substitute(callSite.Parameters[i].ParameterType);
            argCecilTypes[offset + i] = pt;
            var expectedLlvm = _types.MapType(pt);
            var coerced = CoerceValue(popped[offset + i].Val, popped[offset + i].Slot.LlvmType, expectedLlvm, LlvmTypeMapper.IsUnsigned(pt));
            if (isUnmanagedCalli && LlvmTypeMapper.IsAggregate(expectedLlvm))
            {
                var pInfo = _mod.ClassifyWin64PInvokeType(pt);
                var tmpSlot = NextTemp();
                _funcs.AppendLine($"  {tmpSlot} = alloca {expectedLlvm}");
                _funcs.AppendLine($"  store {expectedLlvm} {coerced}, ptr {tmpSlot}");
                if (pInfo.IsIndirect)
                {
                    formattedArgs.Add($"ptr {tmpSlot}");
                }
                else
                {
                    var packed = NextTemp();
                    _funcs.AppendLine($"  {packed} = load {pInfo.AbiType}, ptr {tmpSlot}");
                    formattedArgs.Add($"{pInfo.AbiType} {packed}");
                }
                continue;
            }
            var paramAttr = (isUnmanagedCalli && expectedLlvm == "i1") ? "i1 zeroext" : expectedLlvm;
            formattedArgs.Add($"{paramAttr} {coerced}");
        }

        var concreteRet = ctx.Substitute(callSite.ReturnType);
        var retLlvm = _types.MapType(concreteRet);
        bool retIsArc = TypeLayoutEngine.IsArcManaged(concreteRet);

        if (!isUnmanagedCalli)
            formattedArgs.Add("ptr swifterror %eh.err");

        string? resVal = null;
        if (isUnmanagedCalli && LlvmTypeMapper.IsAggregate(retLlvm))
        {
            var retInfo = _mod.ClassifyWin64PInvokeType(concreteRet);
            var retSlot = NextTemp();
            _funcs.AppendLine($"  {retSlot} = alloca {retLlvm}");
            if (retInfo.IsIndirect)
            {
                int sretIdx = (isMemberFunc && formattedArgs.Count > 0) ? 1 : 0;
                formattedArgs.Insert(sretIdx, $"ptr sret({retLlvm}) {retSlot}");
                _funcs.AppendLine($"  call void {fnPtr}({string.Join(", ", formattedArgs)})");
            }
            else
            {
                var rawRet = NextTemp();
                _funcs.AppendLine($"  {rawRet} = call {retInfo.AbiType} {fnPtr}({string.Join(", ", formattedArgs)})");
                _funcs.AppendLine($"  store {retInfo.AbiType} {rawRet}, ptr {retSlot}");
            }
            resVal = NextTemp();
            _funcs.AppendLine($"  {resVal} = load {retLlvm}, ptr {retSlot}");
        }
        else if (retLlvm == "void")
        {
            _funcs.AppendLine($"  call void {fnPtr}({string.Join(", ", formattedArgs)})");
        }
        else
        {
            resVal = NextTemp();
            _funcs.AppendLine($"  {resVal} = call {retLlvm} {fnPtr}({string.Join(", ", formattedArgs)})");
        }

        for (int i = 0; i < totalArgs; i++)
        {
            if (popped[i].Slot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {popped[i].Val})");
            else if (argCecilTypes[i] != null && LlvmTypeMapper.IsAggregate(popped[i].Slot.LlvmType) && HasStructArcFields(argCecilTypes[i]!))
                EmitReleaseStructValueArcFields(argCecilTypes[i]!, popped[i].Val);
        }

        if (resVal != null)
        {
            var stackType = WidenToStackType(retLlvm);
            Push(stack, new StackSlot(stackType, retIsArc), CoerceValue(resVal, retLlvm, stackType, LlvmTypeMapper.IsUnsigned(concreteRet)));
        }
        return !isUnmanagedCalli;
    }

    private string EmitFieldHashI32(TypeReference valType, string llvmType, string val)
    {
        if (valType.MetadataType == MetadataType.String)
        {
            var r = NextTemp();
            _funcs.AppendLine($"  {r} = call i32 @illvm_string_hash(ptr {val})");
            return r;
        }
        if (llvmType == "i32") return val;
        if (llvmType is "i1" or "i8" or "i16")
        {
            var z = NextTemp();
            _funcs.AppendLine($"  {z} = zext {llvmType} {val} to i32");
            return z;
        }
        if (llvmType == "float")
        {
            var bc = NextTemp();
            _funcs.AppendLine($"  {bc} = bitcast float {val} to i32");
            return bc;
        }
        if (llvmType == "double")
        {
            var bc = NextTemp();
            var hi = NextTemp();
            var xr = NextTemp();
            var tr = NextTemp();
            _funcs.AppendLine($"  {bc} = bitcast double {val} to i64");
            _funcs.AppendLine($"  {hi} = lshr i64 {bc}, 32");
            _funcs.AppendLine($"  {xr} = xor i64 {bc}, {hi}");
            _funcs.AppendLine($"  {tr} = trunc i64 {xr} to i32");
            return tr;
        }
        if (llvmType == "i64")
        {
            var hi = NextTemp();
            var xr = NextTemp();
            var tr = NextTemp();
            _funcs.AppendLine($"  {hi} = lshr i64 {val}, 32");
            _funcs.AppendLine($"  {xr} = xor i64 {val}, {hi}");
            _funcs.AppendLine($"  {tr} = trunc i64 {xr} to i32");
            return tr;
        }
        if (llvmType == "ptr")
        {
            var asInt = NextTemp();
            var sh = NextTemp();
            var tr = NextTemp();
            _funcs.AppendLine($"  {asInt} = ptrtoint ptr {val} to i64");
            _funcs.AppendLine($"  {sh} = lshr i64 {asInt}, 4");
            _funcs.AppendLine($"  {tr} = trunc i64 {sh} to i32");
            return tr;
        }
        if (LlvmTypeMapper.IsAggregate(llvmType))
        {
            var layout = _types.GetOrCreateLayout(valType);
            if (layout == null || layout.InstanceFields.Count == 0) return "0";
            string acc = "2166136261";
            foreach (var f in layout.InstanceFields)
            {
                var fv = NextTemp();
                _funcs.AppendLine($"  {fv} = extractvalue {llvmType} {val}, {f.LlvmFieldIndex}");
                var fh = EmitFieldHashI32(f.ConcreteFieldType, f.LlvmType, fv);
                var mul = NextTemp();
                var nxt = NextTemp();
                _funcs.AppendLine($"  {mul} = mul i32 {acc}, 16777619");
                _funcs.AppendLine($"  {nxt} = xor i32 {mul}, {fh}");
                acc = nxt;
            }
            return acc;
        }
        return "0";
    }

    private bool EmitIntrinsicHashCode(TypeReference keyType, List<StackSlot> stack)
    {
        var (val, slot) = Pop(stack);
        string hashRes;
        bool mayThrow = false;
        if (keyType.MetadataType == MetadataType.String)
        {
            hashRes = NextTemp();
            _funcs.AppendLine($"  {hashRes} = call i32 @illvm_string_hash(ptr {val})");
        }
        else if (IsValueTypeReference(keyType))
        {
            var structHash = InterfaceDispatchResolver.FindDirectStructHashCode(keyType);
            if (structHash != null)
            {
                var callee = _mod.ResolveMethodSymbol(structHash);
                var tmp = NextTemp();
                var keyLlvm = _types.MapType(keyType);
                var coerced = CoerceValue(val, slot.LlvmType, keyLlvm, LlvmTypeMapper.IsUnsigned(keyType));
                _funcs.AppendLine($"  {tmp} = alloca {keyLlvm}");
                _funcs.AppendLine($"  store {keyLlvm} {coerced}, ptr {tmp}");
                hashRes = NextTemp();
                _funcs.AppendLine($"  {hashRes} = call i32 @{callee}(ptr {tmp}, ptr swifterror %eh.err)");
                mayThrow = true;
            }
            else
            {
                hashRes = EmitFieldHashI32(keyType, slot.LlvmType, val);
            }
        }
        else if (slot.LlvmType == "ptr")
        {
            var objDef = keyType.Module.TypeSystem.Object.Resolve();
            var objHash = objDef?.Methods.FirstOrDefault(m => !m.IsStatic && m.Name == "GetHashCode" && m.Parameters.Count == 0);
            if (objHash != null)
            {
                var thunk = IrModuleContext.MangleInterfaceDispatchName(new SpecializedMethod(objHash, [], []));
                int hid = _nextLabelId++;
                var isNull = NextTemp();
                var rSlot = NextTemp();
                _funcs.AppendLine($"  {rSlot} = alloca i32");
                _funcs.AppendLine($"  store i32 0, ptr {rSlot}");
                _funcs.AppendLine($"  {isNull} = icmp eq ptr {val}, null");
                _funcs.AppendLine($"  br i1 {isNull}, label %bb_gh_end_{hid}, label %bb_gh_call_{hid}");
                _funcs.AppendLine($"bb_gh_call_{hid}:");
                var hv = NextTemp();
                _funcs.AppendLine($"  {hv} = call i32 @{thunk}(ptr {val}, ptr swifterror %eh.err)");
                _funcs.AppendLine($"  store i32 {hv}, ptr {rSlot}");
                _funcs.AppendLine($"  br label %bb_gh_end_{hid}");
                _funcs.AppendLine($"bb_gh_end_{hid}:");
                hashRes = NextTemp();
                _funcs.AppendLine($"  {hashRes} = load i32, ptr {rSlot}");
                mayThrow = true;
            }
            else
            {
                hashRes = EmitFieldHashI32(keyType, slot.LlvmType, val);
            }
        }
        else
        {
            hashRes = EmitFieldHashI32(keyType, slot.LlvmType, val);
        }

        if (slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
        else if (HasStructArcFields(keyType)) EmitReleaseStructValueArcFields(keyType, val);
        Push(stack, new StackSlot("i32", false), hashRes);
        return mayThrow;
    }

    private void EmitIntrinsicDataPointer(List<StackSlot> stack, int byteOffset)
    {
        var (objVal, objSlot) = Pop(stack);
        var ptr = NextTemp();
        _funcs.AppendLine($"  {ptr} = getelementptr inbounds i8, ptr {objVal}, i64 {byteOffset}");
        if (objSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {objVal})");
        Push(stack, new StackSlot("ptr", false), ptr);
    }

    private void EmitIntrinsicSpanElementAddress(TypeReference elemType, List<StackSlot> stack)
    {
        var (idxVal, idxSlot) = Pop(stack);
        var (ptrVal, ptrSlot) = Pop(stack);
        var elemLlvm = _types.MapType(elemType);
        var basePtr = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
        var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);
        var resPtr = NextTemp();
        _funcs.AppendLine($"  {resPtr} = getelementptr {elemLlvm}, ptr {basePtr}, i64 {idx64}");
        Push(stack, new StackSlot("ptr", false), resPtr);
    }

    private void EmitIntrinsicSpanRead(TypeReference elemType, List<StackSlot> stack)
    {
        var (idxVal, idxSlot) = Pop(stack);
        var (ptrVal, ptrSlot) = Pop(stack);
        var elemLlvm = _types.MapType(elemType);
        bool isArc = TypeLayoutEngine.IsArcManaged(elemType);
        bool unsigned = LlvmTypeMapper.IsUnsigned(elemType);
        var basePtr = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
        var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);
        var elemPtr = NextTemp();
        var loaded = NextTemp();
        _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {elemLlvm}, ptr {basePtr}, i64 {idx64}");
        _funcs.AppendLine($"  {loaded} = load {elemLlvm}, ptr {elemPtr}");

        if (isArc)
            _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {loaded})");
        else if (HasStructArcFields(elemType))
            EmitRetainStructArcFields(elemType, elemPtr);

        var st = WidenToStackType(elemLlvm);
        Push(stack, new StackSlot(st, isArc), CoerceValue(loaded, elemLlvm, st, unsigned));
    }

    private void EmitIntrinsicSpanWrite(TypeReference elemType, List<StackSlot> stack)
    {
        var (val, valSlot) = Pop(stack);
        var (idxVal, idxSlot) = Pop(stack);
        var (ptrVal, ptrSlot) = Pop(stack);
        var elemLlvm = _types.MapType(elemType);
        bool isArc = TypeLayoutEngine.IsArcManaged(elemType);
        var basePtr = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
        var idx64 = CoerceValue(idxVal, idxSlot.LlvmType, "i64", unsigned: false);
        var elemPtr = NextTemp();
        _funcs.AppendLine($"  {elemPtr} = getelementptr inbounds {elemLlvm}, ptr {basePtr}, i64 {idx64}");

        if (isArc)
        {
            EnsureOwned(val, valSlot);
            var old = NextTemp();
            _funcs.AppendLine($"  {old} = load ptr, ptr {elemPtr}");
            _funcs.AppendLine($"  store ptr {val}, ptr {elemPtr}");
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
        }
        else if (HasStructArcFields(elemType))
        {
            var old = NextTemp();
            _funcs.AppendLine($"  {old} = load {elemLlvm}, ptr {elemPtr}");
            var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, LlvmTypeMapper.IsUnsigned(elemType));
            _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {elemPtr}");
            EmitReleaseStructValueArcFields(elemType, old);
        }
        else
        {
            var coerced = CoerceValue(val, valSlot.LlvmType, elemLlvm, LlvmTypeMapper.IsUnsigned(elemType));
            _funcs.AppendLine($"  store {elemLlvm} {coerced}, ptr {elemPtr}");
        }
    }

    private void EmitIntrinsicSpanTryToString(TypeReference elemType, List<StackSlot> stack)
    {
        var (lenVal, lenSlot) = Pop(stack);
        var (ptrVal, ptrSlot) = Pop(stack);
        if (elemType.MetadataType == MetadataType.Char)
        {
            var basePtr = CoerceValue(ptrVal, ptrSlot.LlvmType, "ptr", unsigned: true);
            var len32 = CoerceValue(lenVal, lenSlot.LlvmType, "i32", unsigned: false);
            var strObj = NextTemp();
            _funcs.AppendLine($"  {strObj} = call ptr @illvm_string_from_utf16(ptr {basePtr}, i32 {len32})");
            Push(stack, new StackSlot("ptr", true), strObj);
        }
        else
        {
            Push(stack, new StackSlot("ptr", true), "null");
        }
    }

    private string EmitValueEqualsI1(TypeReference valType, string llvmType, string lhs, string rhs)
    {
        if (valType.MetadataType == MetadataType.String)
        {
            var r = NextTemp();
            var b = NextTemp();
            _funcs.AppendLine($"  {r} = call i32 @illvm_string_equals(ptr {lhs}, ptr {rhs})");
            _funcs.AppendLine($"  {b} = icmp ne i32 {r}, 0");
            return b;
        }
        if (LlvmTypeMapper.IsFloatingPoint(llvmType))
        {
            var cmp0 = NextTemp();
            var nan0 = NextTemp();
            var nan1 = NextTemp();
            var bothNan = NextTemp();
            var cmp = NextTemp();
            _funcs.AppendLine($"  {cmp0} = fcmp oeq {llvmType} {lhs}, {rhs}");
            _funcs.AppendLine($"  {nan0} = fcmp uno {llvmType} {lhs}, {lhs}");
            _funcs.AppendLine($"  {nan1} = fcmp uno {llvmType} {rhs}, {rhs}");
            _funcs.AppendLine($"  {bothNan} = and i1 {nan0}, {nan1}");
            _funcs.AppendLine($"  {cmp} = or i1 {cmp0}, {bothNan}");
            return cmp;
        }
        if (LlvmTypeMapper.IsAggregate(llvmType))
        {
            var layout = _types.GetOrCreateLayout(valType);
            if (layout == null || layout.InstanceFields.Count == 0)
                return "true";
            string? acc = null;
            foreach (var f in layout.InstanceFields)
            {
                var fl = NextTemp();
                var fr = NextTemp();
                _funcs.AppendLine($"  {fl} = extractvalue {llvmType} {lhs}, {f.LlvmFieldIndex}");
                _funcs.AppendLine($"  {fr} = extractvalue {llvmType} {rhs}, {f.LlvmFieldIndex}");
                var feq = EmitValueEqualsI1(f.ConcreteFieldType, f.LlvmType, fl, fr);
                if (acc == null) acc = feq;
                else
                {
                    var next = NextTemp();
                    _funcs.AppendLine($"  {next} = and i1 {acc}, {feq}");
                    acc = next;
                }
            }
            return acc ?? "true";
        }
        {
            var cmp = NextTemp();
            _funcs.AppendLine($"  {cmp} = icmp eq {llvmType} {lhs}, {rhs}");
            return cmp;
        }
    }

    private bool EmitIntrinsicEquals(TypeReference keyType, List<StackSlot> stack)
    {
        var (rhs, rhsSlot) = Pop(stack);
        var (lhs, lhsSlot) = Pop(stack);
        string cmpI1 = EmitIntrinsicEqualsCore(keyType, lhs, lhsSlot.LlvmType, rhs, rhsSlot.LlvmType, out bool mayThrow);

        var eqRes = NextTemp();
        _funcs.AppendLine($"  {eqRes} = zext i1 {cmpI1} to i32");

        if (lhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lhs})");
        else if (HasStructArcFields(keyType)) EmitReleaseStructValueArcFields(keyType, lhs);
        if (rhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhs})");
        else if (HasStructArcFields(keyType)) EmitReleaseStructValueArcFields(keyType, rhs);
        Push(stack, new StackSlot("i32", false), eqRes);
        return mayThrow;
    }

    private string EmitIntrinsicEqualsCore(TypeReference keyType, string lhs, string lhsLlvm, string rhs, string rhsLlvm, out bool mayThrow)
    {
        mayThrow = false;
        if (keyType is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
        {
            var innerType = ngit.GenericArguments[0];
            var ngitLlvm = _types.MapType(keyType);
            var innerLlvm = _types.MapType(innerType);
            var lCoerced = CoerceValue(lhs, lhsLlvm, ngitLlvm, false);
            var rCoerced = CoerceValue(rhs, rhsLlvm, ngitLlvm, false);
            int eid = _nextLabelId++;
            var rSlot = NextTemp();
            var lHas = NextTemp();
            var rHas = NextTemp();
            var sameHas = NextTemp();
            _funcs.AppendLine($"  {rSlot} = alloca i1");
            _funcs.AppendLine($"  {lHas} = extractvalue {ngitLlvm} {lCoerced}, 0");
            _funcs.AppendLine($"  {rHas} = extractvalue {ngitLlvm} {rCoerced}, 0");
            _funcs.AppendLine($"  {sameHas} = icmp eq i1 {lHas}, {rHas}");
            _funcs.AppendLine($"  br i1 {sameHas}, label %bb_neq_chk_{eid}, label %bb_neq_f_{eid}");
            _funcs.AppendLine($"bb_neq_chk_{eid}:");
            _funcs.AppendLine($"  br i1 {lHas}, label %bb_neq_v_{eid}, label %bb_neq_t_{eid}");
            _funcs.AppendLine($"bb_neq_v_{eid}:");
            var lVal = NextTemp();
            var rVal = NextTemp();
            _funcs.AppendLine($"  {lVal} = extractvalue {ngitLlvm} {lCoerced}, 1");
            _funcs.AppendLine($"  {rVal} = extractvalue {ngitLlvm} {rCoerced}, 1");
            var innerCmp = EmitIntrinsicEqualsCore(innerType, lVal, innerLlvm, rVal, innerLlvm, out mayThrow);
            _funcs.AppendLine($"  store i1 {innerCmp}, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_neq_end_{eid}");
            _funcs.AppendLine($"bb_neq_t_{eid}:");
            _funcs.AppendLine($"  store i1 true, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_neq_end_{eid}");
            _funcs.AppendLine($"bb_neq_f_{eid}:");
            _funcs.AppendLine($"  store i1 false, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_neq_end_{eid}");
            _funcs.AppendLine($"bb_neq_end_{eid}:");
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = load i1, ptr {rSlot}");
            return res;
        }

        var directEq = InterfaceDispatchResolver.FindDirectEquatableEquals(keyType);
        if (directEq != null && IsValueTypeReference(keyType))
        {
            var callee = _mod.ResolveMethodSymbol(directEq);
            var keyLlvm = _types.MapType(keyType);
            var lCoerced = CoerceValue(lhs, lhsLlvm, keyLlvm, LlvmTypeMapper.IsUnsigned(keyType));
            var rCoerced = CoerceValue(rhs, rhsLlvm, keyLlvm, LlvmTypeMapper.IsUnsigned(keyType));
            var tmp = NextTemp();
            _funcs.AppendLine($"  {tmp} = alloca {keyLlvm}");
            _funcs.AppendLine($"  store {keyLlvm} {lCoerced}, ptr {tmp}");
            var cmpI1 = NextTemp();
            _funcs.AppendLine($"  {cmpI1} = call i1 @{callee}(ptr {tmp}, {keyLlvm} {rCoerced}, ptr swifterror %eh.err)");
            mayThrow = true;
            return cmpI1;
        }

        if (!IsValueTypeReference(keyType) && keyType.MetadataType != MetadataType.String && lhsLlvm == "ptr")
        {
            string? eqFn = null;
            if (directEq != null)
                eqFn = _mod.ResolveMethodSymbol(directEq);
            else
            {
                var objDef = keyType.Module.TypeSystem.Object.Resolve();
                var objEq = objDef?.Methods.FirstOrDefault(m => !m.IsStatic && m.Name == "Equals" && m.Parameters.Count == 1);
                if (objEq != null)
                    eqFn = IrModuleContext.MangleInterfaceDispatchName(new SpecializedMethod(objEq, [], []));
            }

            if (eqFn != null)
            {
                int eid = _nextLabelId++;
                var rSlot = NextTemp();
                _funcs.AppendLine($"  {rSlot} = alloca i1");
                if (directEq != null)
                {
                    // 标准 .NET EqualityComparer<T>.Default.Equals(T, T) 对 IEquatable<T> 只短路 null，不短路 ReferenceEquals。
                    var bothNull = NextTemp();
                    var lNull0 = NextTemp();
                    var rNull0 = NextTemp();
                    _funcs.AppendLine($"  {lNull0} = icmp eq ptr {lhs}, null");
                    _funcs.AppendLine($"  {rNull0} = icmp eq ptr {rhs}, null");
                    _funcs.AppendLine($"  {bothNull} = and i1 {lNull0}, {rNull0}");
                    _funcs.AppendLine($"  br i1 {bothNull}, label %bb_geq_t_{eid}, label %bb_geq_n_{eid}");
                }
                else
                {
                    var sameRef = NextTemp();
                    _funcs.AppendLine($"  {sameRef} = icmp eq ptr {lhs}, {rhs}");
                    _funcs.AppendLine($"  br i1 {sameRef}, label %bb_geq_t_{eid}, label %bb_geq_n_{eid}");
                }
                _funcs.AppendLine($"bb_geq_t_{eid}:");
                _funcs.AppendLine($"  store i1 true, ptr {rSlot}");
                _funcs.AppendLine($"  br label %bb_geq_end_{eid}");
                _funcs.AppendLine($"bb_geq_n_{eid}:");
                var lNull = NextTemp();
                var rNull = NextTemp();
                var anyNull = NextTemp();
                _funcs.AppendLine($"  {lNull} = icmp eq ptr {lhs}, null");
                _funcs.AppendLine($"  {rNull} = icmp eq ptr {rhs}, null");
                _funcs.AppendLine($"  {anyNull} = or i1 {lNull}, {rNull}");
                _funcs.AppendLine($"  br i1 {anyNull}, label %bb_geq_f_{eid}, label %bb_geq_c_{eid}");
                _funcs.AppendLine($"bb_geq_f_{eid}:");
                _funcs.AppendLine($"  store i1 false, ptr {rSlot}");
                _funcs.AppendLine($"  br label %bb_geq_end_{eid}");
                _funcs.AppendLine($"bb_geq_c_{eid}:");
                var cv = NextTemp();
                _funcs.AppendLine($"  {cv} = call i1 @{eqFn}(ptr {lhs}, ptr {rhs}, ptr swifterror %eh.err)");
                _funcs.AppendLine($"  store i1 {cv}, ptr {rSlot}");
                _funcs.AppendLine($"  br label %bb_geq_end_{eid}");
                _funcs.AppendLine($"bb_geq_end_{eid}:");
                var cmpI1 = NextTemp();
                _funcs.AppendLine($"  {cmpI1} = load i1, ptr {rSlot}");
                mayThrow = true;
                return cmpI1;
            }
        }

        return EmitValueEqualsI1(keyType, lhsLlvm, lhs, rhs);
    }

    private bool EmitIntrinsicCompare(TypeReference keyType, TypeDefinition intrinsicsType, List<StackSlot> stack)
    {
        var (rhs, rhsSlot) = Pop(stack);
        var (lhs, lhsSlot) = Pop(stack);
        string cmpRes = EmitIntrinsicCompareCore(keyType, lhs, lhsSlot.LlvmType, rhs, rhsSlot.LlvmType, intrinsicsType, out bool mayThrow);

        if (lhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lhs})");
        else if (HasStructArcFields(keyType)) EmitReleaseStructValueArcFields(keyType, lhs);
        if (rhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhs})");
        else if (HasStructArcFields(keyType)) EmitReleaseStructValueArcFields(keyType, rhs);
        Push(stack, new StackSlot("i32", false), cmpRes);
        return mayThrow;
    }

    private string EmitIntrinsicCompareCore(TypeReference keyType, string lhs, string lhsLlvm, string rhs, string rhsLlvm, TypeDefinition intrinsicsType, out bool mayThrow)
    {
        mayThrow = false;
        if (keyType is GenericInstanceType nullableGit &&
            nullableGit.ElementType.FullName == "System.Nullable`1" && nullableGit.GenericArguments.Count == 1)
        {
            var innerType = nullableGit.GenericArguments[0];
            var innerLlvm = _types.MapType(innerType);
            var nullLlvm = _types.MapType(keyType);
            int nid = _nextLabelId++;
            var rSlot = NextTemp();
            var lHas = NextTemp();
            var rHas = NextTemp();
            _funcs.AppendLine($"  {rSlot} = alloca i32");
            _funcs.AppendLine($"  {lHas} = extractvalue {nullLlvm} {lhs}, 0");
            _funcs.AppendLine($"  {rHas} = extractvalue {nullLlvm} {rhs}, 0");
            _funcs.AppendLine($"  br i1 {lHas}, label %bb_ncmp_lh_{nid}, label %bb_ncmp_lf_{nid}");
            _funcs.AppendLine($"bb_ncmp_lf_{nid}:");
            _funcs.AppendLine($"  br i1 {rHas}, label %bb_ncmp_ln_{nid}, label %bb_ncmp_bn_{nid}");
            _funcs.AppendLine($"bb_ncmp_ln_{nid}:");
            _funcs.AppendLine($"  store i32 -1, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_ncmp_end_{nid}");
            _funcs.AppendLine($"bb_ncmp_bn_{nid}:");
            _funcs.AppendLine($"  store i32 0, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_ncmp_end_{nid}");
            _funcs.AppendLine($"bb_ncmp_lh_{nid}:");
            _funcs.AppendLine($"  br i1 {rHas}, label %bb_ncmp_both_{nid}, label %bb_ncmp_rn_{nid}");
            _funcs.AppendLine($"bb_ncmp_rn_{nid}:");
            _funcs.AppendLine($"  store i32 1, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_ncmp_end_{nid}");
            _funcs.AppendLine($"bb_ncmp_both_{nid}:");
            var lVal = NextTemp();
            var rVal = NextTemp();
            _funcs.AppendLine($"  {lVal} = extractvalue {nullLlvm} {lhs}, 1");
            _funcs.AppendLine($"  {rVal} = extractvalue {nullLlvm} {rhs}, 1");
            var innerCmp = EmitIntrinsicCompareCore(innerType, lVal, innerLlvm, rVal, innerLlvm, intrinsicsType, out bool innerThrow);
            mayThrow = innerThrow;
            _funcs.AppendLine($"  store i32 {innerCmp}, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_ncmp_end_{nid}");
            _funcs.AppendLine($"bb_ncmp_end_{nid}:");
            var nullRes = NextTemp();
            _funcs.AppendLine($"  {nullRes} = load i32, ptr {rSlot}");
            return nullRes;
        }

        string cmpRes;
        var directCmp = InterfaceDispatchResolver.FindDirectComparableCompareTo(keyType);
        if (keyType.MetadataType == MetadataType.String)
        {
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {cmpRes} = call i32 @illvm_string_compare(ptr {lhs}, ptr {rhs})");
        }
        else if (directCmp != null && IsValueTypeReference(keyType))
        {
            var callee = _mod.ResolveMethodSymbol(directCmp);
            var keyLlvm = _types.MapType(keyType);
            var lCoerced = CoerceValue(lhs, lhsLlvm, keyLlvm, LlvmTypeMapper.IsUnsigned(keyType));
            var rCoerced = CoerceValue(rhs, rhsLlvm, keyLlvm, LlvmTypeMapper.IsUnsigned(keyType));
            var tmp = NextTemp();
            _funcs.AppendLine($"  {tmp} = alloca {keyLlvm}");
            _funcs.AppendLine($"  store {keyLlvm} {lCoerced}, ptr {tmp}");
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {cmpRes} = call i32 @{callee}(ptr {tmp}, {keyLlvm} {rCoerced}, ptr swifterror %eh.err)");
            mayThrow = true;
        }
        else if (directCmp != null && !IsValueTypeReference(keyType) && lhsLlvm == "ptr")
        {
            var callee = _mod.ResolveMethodSymbol(directCmp);
            int cid = _nextLabelId++;
            var rSlot = NextTemp();
            var sameRef = NextTemp();
            _funcs.AppendLine($"  {rSlot} = alloca i32");
            _funcs.AppendLine($"  {sameRef} = icmp eq ptr {lhs}, {rhs}");
            _funcs.AppendLine($"  br i1 {sameRef}, label %bb_gcmp_eq_{cid}, label %bb_gcmp_ln_{cid}");
            _funcs.AppendLine($"bb_gcmp_eq_{cid}:");
            _funcs.AppendLine($"  store i32 0, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_gcmp_end_{cid}");
            _funcs.AppendLine($"bb_gcmp_ln_{cid}:");
            var lNull = NextTemp();
            _funcs.AppendLine($"  {lNull} = icmp eq ptr {lhs}, null");
            _funcs.AppendLine($"  br i1 {lNull}, label %bb_gcmp_lt_{cid}, label %bb_gcmp_rn_{cid}");
            _funcs.AppendLine($"bb_gcmp_lt_{cid}:");
            _funcs.AppendLine($"  store i32 -1, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_gcmp_end_{cid}");
            _funcs.AppendLine($"bb_gcmp_rn_{cid}:");
            var rNull = NextTemp();
            _funcs.AppendLine($"  {rNull} = icmp eq ptr {rhs}, null");
            _funcs.AppendLine($"  br i1 {rNull}, label %bb_gcmp_gt_{cid}, label %bb_gcmp_c_{cid}");
            _funcs.AppendLine($"bb_gcmp_gt_{cid}:");
            _funcs.AppendLine($"  store i32 1, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_gcmp_end_{cid}");
            _funcs.AppendLine($"bb_gcmp_c_{cid}:");
            var cv = NextTemp();
            _funcs.AppendLine($"  {cv} = call i32 @{callee}(ptr {lhs}, ptr {rhs}, ptr swifterror %eh.err)");
            _funcs.AppendLine($"  store i32 {cv}, ptr {rSlot}");
            _funcs.AppendLine($"  br label %bb_gcmp_end_{cid}");
            _funcs.AppendLine($"bb_gcmp_end_{cid}:");
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {cmpRes} = load i32, ptr {rSlot}");
            mayThrow = true;
        }
        else if (!IsValueTypeReference(keyType) && keyType.MetadataType != MetadataType.String && lhsLlvm == "ptr")
        {
            var helperDef = intrinsicsType.Module.GetType("System.Collections.Generic.ComparerHelpers");
            var helperMethod = helperDef?.Methods.FirstOrDefault(m => m.IsStatic && m.Name == "CompareObjects" && m.Parameters.Count == 2);
            if (helperMethod != null)
            {
                var callee = _mod.ResolveMethodSymbol(new SpecializedMethod(helperMethod, [], []));
                cmpRes = NextTemp();
                _funcs.AppendLine($"  {cmpRes} = call i32 @{callee}(ptr {lhs}, ptr {rhs}, ptr swifterror %eh.err)");
                mayThrow = true;
            }
            else
            {
                cmpRes = "0";
            }
        }
        else if (LlvmTypeMapper.IsFloatingPoint(lhsLlvm))
        {
            var lt = NextTemp();
            var gt = NextTemp();
            var lNan = NextTemp();
            var rNan = NextTemp();
            var selGt = NextTemp();
            var selLt = NextTemp();
            var selRNan = NextTemp();
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {lt} = fcmp olt {lhsLlvm} {lhs}, {rhs}");
            _funcs.AppendLine($"  {gt} = fcmp ogt {lhsLlvm} {lhs}, {rhs}");
            _funcs.AppendLine($"  {lNan} = fcmp uno {lhsLlvm} {lhs}, {lhs}");
            _funcs.AppendLine($"  {rNan} = fcmp uno {lhsLlvm} {rhs}, {rhs}");
            _funcs.AppendLine($"  {selGt} = select i1 {gt}, i32 1, i32 0");
            _funcs.AppendLine($"  {selLt} = select i1 {lt}, i32 -1, i32 {selGt}");
            _funcs.AppendLine($"  {selRNan} = select i1 {rNan}, i32 1, i32 {selLt}");
            var bothNan = NextTemp();
            var lOnlyNan = NextTemp();
            _funcs.AppendLine($"  {bothNan} = and i1 {lNan}, {rNan}");
            _funcs.AppendLine($"  {lOnlyNan} = select i1 {lNan}, i32 -1, i32 {selRNan}");
            _funcs.AppendLine($"  {cmpRes} = select i1 {bothNan}, i32 0, i32 {lOnlyNan}");
        }
        else if (lhsLlvm == "ptr")
        {
            var lt = NextTemp();
            var gt = NextTemp();
            var selGt = NextTemp();
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {lt} = icmp ult ptr {lhs}, {rhs}");
            _funcs.AppendLine($"  {gt} = icmp ugt ptr {lhs}, {rhs}");
            _funcs.AppendLine($"  {selGt} = select i1 {gt}, i32 1, i32 0");
            _funcs.AppendLine($"  {cmpRes} = select i1 {lt}, i32 -1, i32 {selGt}");
        }
        else if (lhsLlvm.StartsWith("%struct.", StringComparison.Ordinal))
        {
            var throwMethod = intrinsicsType.Methods.FirstOrDefault(m => m.Name == "ThrowNotComparable");
            if (throwMethod != null)
            {
                var callee = _mod.ResolveMethodSymbol(new SpecializedMethod(throwMethod, [], []));
                cmpRes = NextTemp();
                _funcs.AppendLine($"  {cmpRes} = call i32 @{callee}(ptr swifterror %eh.err)");
                mayThrow = true;
            }
            else
            {
                cmpRes = "0";
            }
        }
        else
        {
            bool unsigned = LlvmTypeMapper.IsUnsigned(keyType);
            var lt = NextTemp();
            var gt = NextTemp();
            var selGt = NextTemp();
            cmpRes = NextTemp();
            _funcs.AppendLine($"  {lt} = icmp {(unsigned ? "ult" : "slt")} {lhsLlvm} {lhs}, {rhs}");
            _funcs.AppendLine($"  {gt} = icmp {(unsigned ? "ugt" : "sgt")} {lhsLlvm} {lhs}, {rhs}");
            _funcs.AppendLine($"  {selGt} = select i1 {gt}, i32 1, i32 0");
            _funcs.AppendLine($"  {cmpRes} = select i1 {lt}, i32 -1, i32 {selGt}");
        }
        return cmpRes;
    }

    private void EmitDelegateInvoke(SpecializedMethod invokeMethod, List<StackSlot> stack)
    {
        var resolved = invokeMethod.Definition;
        int paramCount = resolved.Parameters.Count;
        var poppedArgs = new (string Val, StackSlot Slot)[paramCount];
        for (int i = paramCount - 1; i >= 0; i--)
            poppedArgs[i] = Pop(stack);

        var (dlgVal, dlgSlot) = Pop(stack);

        var argLlvmTypes = new string[paramCount];
        var callArgs = new List<string>(paramCount + 2) { $"ptr {dlgVal}" };
        for (int i = 0; i < paramCount; i++)
        {
            var pt = invokeMethod.Context.Substitute(resolved.Parameters[i].ParameterType);
            var expected = _types.MapType(pt);
            argLlvmTypes[i] = expected;
            var coerced = CoerceValue(poppedArgs[i].Val, poppedArgs[i].Slot.LlvmType, expected, LlvmTypeMapper.IsUnsigned(pt));
            callArgs.Add($"{expected} {coerced}");
        }
        callArgs.Add("ptr swifterror %eh.err");

        var concreteRet = invokeMethod.Context.Substitute(resolved.ReturnType);
        var retLlvm = _types.MapType(concreteRet);
        bool retIsArc = TypeLayoutEngine.IsArcManaged(concreteRet);

        var helper = _mod.GetOrEmitDelegateInvokeHelper(retLlvm, retIsArc, argLlvmTypes);
        string? resVal = null;
        if (retLlvm == "void")
            _funcs.AppendLine($"  call void @{helper}({string.Join(", ", callArgs)})");
        else
        {
            resVal = NextTemp();
            _funcs.AppendLine($"  {resVal} = call {retLlvm} @{helper}({string.Join(", ", callArgs)})");
        }

        if (dlgSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {dlgVal})");
        for (int i = 0; i < paramCount; i++)
        {
            if (poppedArgs[i].Slot.IsArc)
                _funcs.AppendLine($"  call void @illvm_arc_release(ptr {poppedArgs[i].Val})");
            else if (LlvmTypeMapper.IsAggregate(poppedArgs[i].Slot.LlvmType))
            {
                var pt = invokeMethod.Context.Substitute(resolved.Parameters[i].ParameterType);
                if (HasStructArcFields(pt))
                    EmitReleaseStructValueArcFields(pt, poppedArgs[i].Val);
            }
        }

        if (resVal != null)
        {
            var stackType = WidenToStackType(retLlvm);
            Push(stack, new StackSlot(stackType, retIsArc), CoerceValue(resVal, retLlvm, stackType, LlvmTypeMapper.IsUnsigned(concreteRet)));
        }
    }

    private void EmitLoadArg(SpecializedMethod method, int index, List<StackSlot> stack)
    {
        var (lt, isArc, cecilType) = _mod.GetArgInfo(method, index);
        string valExpr;
        if (index < _argHasAlloca.Length && !_argHasAlloca[index])
        {
            valExpr = $"%arg.{index}";
        }
        else
        {
            var tmp = NextTemp();
            _funcs.AppendLine($"  {tmp} = load {lt}, ptr %p.{index}");
            valExpr = tmp;
        }
        bool isBorrowedArg = isArc && index < _borrowedArgs.Length && _borrowedArgs[index];
        if (isArc && !isBorrowedArg) _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {valExpr})");
        else if (!isArc && LlvmTypeMapper.IsAggregate(lt) && HasStructArcFields(cecilType)) EmitRetainStructArcFields(cecilType, $"%p.{index}");
        var st = WidenToStackType(lt);
        Push(stack, new StackSlot(st, isArc && !isBorrowedArg, isBorrowed: isBorrowedArg), CoerceValue(valExpr, lt, st, LlvmTypeMapper.IsUnsigned(cecilType)));
    }

    private void EnsureOwned(string valExpr, StackSlot slot)
    {
        if (slot.IsBorrowed)
            _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {valExpr})");
    }

    private void MaterializeBorrowedStack(List<StackSlot> stack)
    {
        for (int i = 0; i < stack.Count; i++)
        {
            if (stack[i].IsBorrowed)
            {
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = load ptr, ptr {StackSlotName(i, stack[i].LlvmType)}");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {tmp})");
                stack[i] = new StackSlot(stack[i].LlvmType, true, stack[i].KnownTypeRef, isBorrowed: false);
            }
        }
    }

    private void EmitStoreArg(SpecializedMethod method, int index, List<StackSlot> stack)
    {
        var (lt, isArc, cecilType) = _mod.GetArgInfo(method, index);
        var (val, valSlot) = Pop(stack);
        if (isArc)
        {
            EnsureOwned(val, valSlot);
            var old = NextTemp();
            _funcs.AppendLine($"  {old} = load ptr, ptr %p.{index}");
            _funcs.AppendLine($"  store ptr {val}, ptr %p.{index}");
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
        }
        else if (LlvmTypeMapper.IsAggregate(lt) && HasStructArcFields(cecilType))
        {
            var oldVal = NextTemp();
            _funcs.AppendLine($"  {oldVal} = load {lt}, ptr %p.{index}");
            _funcs.AppendLine($"  store {lt} {val}, ptr %p.{index}");
            EmitReleaseStructValueArcFields(cecilType, oldVal);
        }
        else
        {
            var coerced = CoerceValue(val, valSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(cecilType));
            _funcs.AppendLine($"  store {lt} {coerced}, ptr %p.{index}");
        }
    }

    private void MaterializeBorrowedLocal(List<StackSlot> stack, int localIndex)
    {
        for (int i = 0; i < stack.Count; i++)
        {
            if (stack[i].IsBorrowed && stack[i].BorrowedLocalIndex == localIndex)
            {
                var tmp = NextTemp();
                _funcs.AppendLine($"  {tmp} = load ptr, ptr {StackSlotName(i, stack[i].LlvmType)}");
                _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {tmp})");
                stack[i] = new StackSlot(stack[i].LlvmType, true, stack[i].KnownTypeRef, isBorrowed: false, borrowedLocalIndex: -1);
            }
        }
    }

    private void EmitLoadLocal(SpecializedMethod method, int index, List<StackSlot> stack)
    {
        var varType = method.Context.Substitute(method.Definition.Body.Variables[index].VariableType);
        var lt = _types.MapType(varType);
        bool isArc = TypeLayoutEngine.IsArcManaged(varType);
        var tmp = NextTemp();
        _funcs.AppendLine($"  {tmp} = load {lt}, ptr %l.{index}");
        bool isBorrowedLocal = isArc && index < _addressTakenLocals.Length && !_addressTakenLocals[index];
        if (isArc && !isBorrowedLocal) _funcs.AppendLine($"  call void @illvm_arc_retain(ptr {tmp})");
        else if (!isArc && HasStructArcFields(varType)) EmitRetainStructArcFields(varType, $"%l.{index}");
        var st = WidenToStackType(lt);
        Push(stack, new StackSlot(st, isArc && !isBorrowedLocal, isBorrowed: isBorrowedLocal, borrowedLocalIndex: isBorrowedLocal ? index : -1), CoerceValue(tmp, lt, st, LlvmTypeMapper.IsUnsigned(varType)));
    }

    private void EmitStoreLocal(SpecializedMethod method, int index, List<StackSlot> stack)
    {
        var varType = method.Context.Substitute(method.Definition.Body.Variables[index].VariableType);
        var lt = _types.MapType(varType);
        bool isArc = TypeLayoutEngine.IsArcManaged(varType);
        var (val, valSlot) = Pop(stack);
        if (isArc)
        {
            // 若评估栈上仍有借用自同一局部变量的槽位，覆写前先物化为 +1 所有权防止释放旧值导致悬空
            MaterializeBorrowedLocal(stack, index);
            EnsureOwned(val, valSlot);
            var old = NextTemp();
            _funcs.AppendLine($"  {old} = load ptr, ptr %l.{index}");
            _funcs.AppendLine($"  store ptr {val}, ptr %l.{index}");
            _funcs.AppendLine($"  call void @illvm_arc_release(ptr {old})");
        }
        else if (HasStructArcFields(varType))
        {
            var oldVal = NextTemp();
            _funcs.AppendLine($"  {oldVal} = load {lt}, ptr %l.{index}");
            _funcs.AppendLine($"  store {lt} {val}, ptr %l.{index}");
            EmitReleaseStructValueArcFields(varType, oldVal);
        }
        else
        {
            var coerced = CoerceValue(val, valSlot.LlvmType, lt, LlvmTypeMapper.IsUnsigned(varType));
            _funcs.AppendLine($"  store {lt} {coerced}, ptr %l.{index}");
        }
    }

    private void EmitLdind(List<StackSlot> stack, string llvmType, bool unsigned)
    {
        bool isVol = ConsumeVolatile();
        int? align = ConsumeUnaligned();
        var (addr, addrSlot) = Pop(stack);
        var tmp = NextTemp();
        var volStr = isVol ? "volatile " : "";
        var alignStr = align.HasValue ? $", align {align.Value}" : "";
        _funcs.AppendLine($"  {tmp} = load {volStr}{llvmType}, ptr {addr}{alignStr}");
        if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
        var st = WidenToStackType(llvmType);
        Push(stack, new StackSlot(st, false), CoerceValue(tmp, llvmType, st, unsigned));
    }

    private void EmitStind(List<StackSlot> stack, string llvmType)
    {
        bool isVol = ConsumeVolatile();
        int? align = ConsumeUnaligned();
        var (val, valSlot) = Pop(stack);
        var (addr, addrSlot) = Pop(stack);
        var coerced = CoerceValue(val, valSlot.LlvmType, llvmType, unsigned: false);
        var volStr = isVol ? "volatile " : "";
        var alignStr = align.HasValue ? $", align {align.Value}" : "";
        _funcs.AppendLine($"  store {volStr}{llvmType} {coerced}, ptr {addr}{alignStr}");
        if (addrSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {addr})");
    }

    private void EmitBinaryOp(List<StackSlot> stack, string intOp, string? floatOp)
    {
        var (rhs, rhsSlot) = Pop(stack);
        var (lhs, lhsSlot) = Pop(stack);
        var resType = PromoteBinaryType(lhsSlot.LlvmType, rhsSlot.LlvmType);
        if (resType == "ptr")
        {
            if (intOp == "add" && lhsSlot.LlvmType == "ptr" && rhsSlot.LlvmType != "ptr")
            {
                var off64 = CoerceValue(rhs, rhsSlot.LlvmType, "i64", unsigned: false);
                var pRes = NextTemp();
                _funcs.AppendLine($"  {pRes} = getelementptr i8, ptr {lhs}, i64 {off64}");
                Push(stack, new StackSlot("ptr", false), pRes);
                return;
            }
            if (intOp == "add" && rhsSlot.LlvmType == "ptr" && lhsSlot.LlvmType != "ptr")
            {
                var off64 = CoerceValue(lhs, lhsSlot.LlvmType, "i64", unsigned: false);
                var pRes = NextTemp();
                _funcs.AppendLine($"  {pRes} = getelementptr i8, ptr {rhs}, i64 {off64}");
                Push(stack, new StackSlot("ptr", false), pRes);
                return;
            }
            var l64 = CoerceValue(lhs, lhsSlot.LlvmType, "i64", unsigned: false);
            var r64 = CoerceValue(rhs, rhsSlot.LlvmType, "i64", unsigned: false);
            var iRes = NextTemp();
            var pRes2 = NextTemp();
            _funcs.AppendLine($"  {iRes} = {intOp} i64 {l64}, {r64}");
            _funcs.AppendLine($"  {pRes2} = inttoptr i64 {iRes} to ptr");
            Push(stack, new StackSlot("ptr", false), pRes2);
            return;
        }
        lhs = CoerceValue(lhs, lhsSlot.LlvmType, resType, unsigned: false);
        rhs = CoerceValue(rhs, rhsSlot.LlvmType, resType, unsigned: false);
        var tmp = NextTemp();
        var op = LlvmTypeMapper.IsFloatingPoint(resType)
            ? (floatOp ?? throw new NotSupportedException($"Bitwise op {intOp} not valid on {resType}"))
            : intOp;
        _funcs.AppendLine($"  {tmp} = {op} {resType} {lhs}, {rhs}");
        Push(stack, new StackSlot(resType, false), tmp);
    }

    private void EmitShiftOp(List<StackSlot> stack, string shiftOp)
    {
        var (amount, amountSlot) = Pop(stack);
        var (value, valSlot) = Pop(stack);
        if (valSlot.LlvmType == "ptr")
        {
            var v64 = CoerceValue(value, "ptr", "i64", unsigned: false);
            var amt64 = CoerceValue(amount, amountSlot.LlvmType, "i64", unsigned: true);
            var shifted = NextTemp();
            var pRes = NextTemp();
            _funcs.AppendLine($"  {shifted} = {shiftOp} i64 {v64}, {amt64}");
            _funcs.AppendLine($"  {pRes} = inttoptr i64 {shifted} to ptr");
            Push(stack, new StackSlot("ptr", false), pRes);
            return;
        }
        var coercedAmt = CoerceValue(amount, amountSlot.LlvmType, valSlot.LlvmType, unsigned: true);
        var tmp = NextTemp();
        _funcs.AppendLine($"  {tmp} = {shiftOp} {valSlot.LlvmType} {value}, {coercedAmt}");
        Push(stack, new StackSlot(valSlot.LlvmType, false), tmp);
    }

    private void EmitIntConv(List<StackSlot> stack, string targetIntType, bool signed, bool widenToI32)
    {
        var (val, srcSlot) = Pop(stack);
        var conv = CoerceValue(val, srcSlot.LlvmType, targetIntType, unsigned: !signed);
        if (srcSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
        if (widenToI32 && targetIntType != "i32")
            Push(stack, new StackSlot("i32", false), CoerceValue(conv, targetIntType, "i32", unsigned: !signed));
        else
            Push(stack, new StackSlot(targetIntType, false), conv);
    }

    private void EmitNativePtrConv(List<StackSlot> stack, bool signed)
    {
        var (val, srcSlot) = Pop(stack);
        if (srcSlot.LlvmType == "ptr")
        {
            if (srcSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
            Push(stack, new StackSlot("ptr", false), val);
            return;
        }
        var asI64 = CoerceValue(val, srcSlot.LlvmType, "i64", unsigned: !signed);
        var asPtr = NextTemp();
        _funcs.AppendLine($"  {asPtr} = inttoptr i64 {asI64} to ptr");
        Push(stack, new StackSlot("ptr", false), asPtr);
    }

    private void EmitFloatConv(List<StackSlot> stack, string targetFloatType, bool unsigned)
    {
        var (val, srcSlot) = Pop(stack);
        Push(stack, new StackSlot(targetFloatType, false), CoerceValue(val, srcSlot.LlvmType, targetFloatType, unsigned));
    }

    private void EmitCompare(List<StackSlot> stack, string intPred, string floatPred)
    {
        var (rhs, rhsSlot) = Pop(stack);
        var (lhs, lhsSlot) = Pop(stack);
        var cmpType = PromoteBinaryType(lhsSlot.LlvmType, rhsSlot.LlvmType);
        lhs = CoerceValue(lhs, lhsSlot.LlvmType, cmpType, unsigned: false);
        rhs = CoerceValue(rhs, rhsSlot.LlvmType, cmpType, unsigned: false);
        var cmp = NextTemp();
        _funcs.AppendLine(LlvmTypeMapper.IsFloatingPoint(cmpType)
            ? $"  {cmp} = fcmp {floatPred} {cmpType} {lhs}, {rhs}"
            : $"  {cmp} = icmp {intPred} {cmpType} {lhs}, {rhs}");

        if (lhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lhs})");
        if (rhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhs})");

        var res = NextTemp();
        _funcs.AppendLine($"  {res} = zext i1 {cmp} to i32");
        Push(stack, new StackSlot("i32", false), res);
    }

    private bool EmitCondBranch(Instruction instr, List<StackSlot> stack, bool branchIfTrue)
    {
        var target = (Instruction)instr.Operand;
        var nextOffset = instr.Next.Offset;
        var (val, slot) = Pop(stack);
        bool targetLive = _currentEntryStacks == null || _currentEntryStacks.ContainsKey(target.Offset);
        bool nextLive = _currentEntryStacks == null || _currentEntryStacks.ContainsKey(nextOffset);
        if (!targetLive || !nextLive)
        {
            if (slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
            MaterializeBorrowedStack(stack);
            if (targetLive)
                _funcs.AppendLine($"  br label %bb_{target.Offset:X}");
            else if (nextLive)
                _funcs.AppendLine($"  br label %bb_{nextOffset:X}");
            else
                _funcs.AppendLine("  unreachable");
            return true;
        }

        var cond = NextTemp();
        if (slot.LlvmType == "ptr")
            _funcs.AppendLine($"  {cond} = icmp {(branchIfTrue ? "ne" : "eq")} ptr {val}, null");
        else if (LlvmTypeMapper.IsFloatingPoint(slot.LlvmType))
            _funcs.AppendLine($"  {cond} = fcmp {(branchIfTrue ? "une" : "oeq")} {slot.LlvmType} {val}, 0.0");
        else
            _funcs.AppendLine($"  {cond} = icmp {(branchIfTrue ? "ne" : "eq")} {slot.LlvmType} {val}, 0");

        if (slot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {val})");
        MaterializeBorrowedStack(stack);
        _funcs.AppendLine($"  br i1 {cond}, label %bb_{target.Offset:X}, label %bb_{nextOffset:X}");
        return true;
    }

    private bool EmitBinaryBranch(Instruction instr, List<StackSlot> stack, string intPred, string floatPred)
    {
        var target = (Instruction)instr.Operand;
        var nextOffset = instr.Next.Offset;
        var (rhs, rhsSlot) = Pop(stack);
        var (lhs, lhsSlot) = Pop(stack);
        bool targetLive = _currentEntryStacks == null || _currentEntryStacks.ContainsKey(target.Offset);
        bool nextLive = _currentEntryStacks == null || _currentEntryStacks.ContainsKey(nextOffset);
        if (!targetLive || !nextLive)
        {
            if (lhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lhs})");
            if (rhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhs})");
            MaterializeBorrowedStack(stack);
            if (targetLive)
                _funcs.AppendLine($"  br label %bb_{target.Offset:X}");
            else if (nextLive)
                _funcs.AppendLine($"  br label %bb_{nextOffset:X}");
            else
                _funcs.AppendLine("  unreachable");
            return true;
        }

        var cmpType = PromoteBinaryType(lhsSlot.LlvmType, rhsSlot.LlvmType);
        lhs = CoerceValue(lhs, lhsSlot.LlvmType, cmpType, unsigned: false);
        rhs = CoerceValue(rhs, rhsSlot.LlvmType, cmpType, unsigned: false);
        var cond = NextTemp();
        _funcs.AppendLine(LlvmTypeMapper.IsFloatingPoint(cmpType)
            ? $"  {cond} = fcmp {floatPred} {cmpType} {lhs}, {rhs}"
            : $"  {cond} = icmp {intPred} {cmpType} {lhs}, {rhs}");

        if (lhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {lhs})");
        if (rhsSlot.IsArc) _funcs.AppendLine($"  call void @illvm_arc_release(ptr {rhs})");
        MaterializeBorrowedStack(stack);
        _funcs.AppendLine($"  br i1 {cond}, label %bb_{target.Offset:X}, label %bb_{nextOffset:X}");
        return true;
    }

    private void Push(List<StackSlot> stack, StackSlot slot, string value)
    {
        int depth = stack.Count;
        stack.Add(slot);
        _funcs.AppendLine($"  store {slot.LlvmType} {value}, ptr {StackSlotName(depth, slot.LlvmType)}");
    }

    private (string Value, StackSlot Slot) Pop(List<StackSlot> stack)
    {
        int depth = stack.Count - 1;
        var slot = stack[depth];
        stack.RemoveAt(depth);
        var tmp = NextTemp();
        _funcs.AppendLine($"  {tmp} = load {slot.LlvmType}, ptr {StackSlotName(depth, slot.LlvmType)}");
        return (tmp, slot);
    }

    private string CoerceValue(string val, string fromType, string toType, bool unsigned)
    {
        if (fromType == toType) return val;

        var tmp = NextTemp();
        bool fromFloat = LlvmTypeMapper.IsFloatingPoint(fromType);
        bool toFloat = LlvmTypeMapper.IsFloatingPoint(toType);

        if (toType == "i1" && !fromFloat && fromType != "ptr")
        {
            _funcs.AppendLine($"  {tmp} = icmp ne {fromType} {val}, 0");
            return tmp;
        }
        if (fromType == "ptr")
        {
            if (toType == "i1")
            {
                _funcs.AppendLine($"  {tmp} = icmp ne ptr {val}, null");
                return tmp;
            }
            _funcs.AppendLine($"  {tmp} = ptrtoint ptr {val} to i64");
            return toType == "i64" ? tmp : CoerceValue(tmp, "i64", toType, unsigned);
        }
        if (toType == "ptr")
        {
            var as64 = fromType == "i64" ? val : CoerceValue(val, fromType, "i64", unsigned);
            _funcs.AppendLine($"  {tmp} = inttoptr i64 {as64} to ptr");
            return tmp;
        }
        if (fromFloat && toFloat)
        {
            _funcs.AppendLine($"  {tmp} = {(fromType == "float" && toType == "double" ? "fpext" : "fptrunc")} {fromType} {val} to {toType}");
            return tmp;
        }
        if (!fromFloat && toFloat)
        {
            _funcs.AppendLine($"  {tmp} = {(unsigned ? "uitofp" : "sitofp")} {fromType} {val} to {toType}");
            return tmp;
        }
        if (fromFloat && !toFloat)
        {
            _funcs.AppendLine($"  {tmp} = {(unsigned ? "fptoui" : "fptosi")} {fromType} {val} to {toType}");
            return tmp;
        }

        int fromBits = IntBitWidth(fromType);
        int toBits = IntBitWidth(toType);
        if (fromBits < toBits)
        {
            _funcs.AppendLine($"  {tmp} = {(unsigned || fromType == "i1" ? "zext" : "sext")} {fromType} {val} to {toType}");
            return tmp;
        }
        if (fromBits > toBits)
        {
            _funcs.AppendLine($"  {tmp} = trunc {fromType} {val} to {toType}");
            return tmp;
        }

        throw new NotSupportedException($"Cannot coerce LLVM type '{fromType}' to '{toType}'.");
    }

    private static int ResolveArgIndex(MethodDefinition method, ParameterDefinition param) =>
        param.Index + (method.HasThis ? 1 : 0);

    private static string PromoteBinaryType(string a, string b)
    {
        if (a == b) return a;
        if (a == "ptr" || b == "ptr") return "ptr";
        if (a == "double" || b == "double") return "double";
        if (a == "float" || b == "float") return "float";
        if (a == "i64" || b == "i64") return "i64";
        return "i32";
    }

    private static string WidenToStackType(string llvmType) => llvmType switch
    {
        "i1" or "i8" or "i16" => "i32",
        _ => llvmType
    };

    // 外部程序集类型引用（如 CoreLib 自定义 struct）的 TypeReference.IsValueType 可能为 false，
    // 需解析到 TypeDefinition 判断真实值类型语义（box/unbox/newobj/constraint 等）。
    private bool IsValueTypeReference(TypeReference? type)
    {
        if (type == null || type.IsArray || type.IsByReference || type.IsPointer) return false;
        if (type.IsValueType) return true;
        try
        {
            return _types.GetOrCreateLayout(type).IsValueType;
        }
        catch
        {
            try
            {
                var def = type.Resolve();
                return def != null && def.IsValueType;
            }
            catch
            {
                return false;
            }
        }
    }

    private static int IntBitWidth(string llvmType) => llvmType switch
    {
        "i1" => 1, "i8" => 8, "i16" => 16, "i32" => 32, "i64" => 64,
        _ => throw new NotSupportedException($"Not an integer LLVM type: {llvmType}")
    };

    private static string FormatDouble(double v) => $"0x{(ulong)BitConverter.DoubleToInt64Bits(v):X16}";
    private string NextTemp() => $"%t{_nextTempId++}";
    private static string StackSlotName(int depth, string type) => $"%s_{depth}_{LlvmTypeMapper.SanitizeIdentifier(type)}";

    /// <summary>工作表算法：预计算每条可达 IL 指令入口处的评估栈类型与 ARC 标记。</summary>
    private Dictionary<int, List<StackSlot>> AnalyzeStackTypes(
        SpecializedMethod method,
        List<ExceptionHandler> handlers,
        HashSet<int>? reachableOffsets,
        out HashSet<(int Depth, StackSlot Slot)> usedSlots)
    {
        usedSlots = new HashSet<(int Depth, StackSlot Slot)>();
        var entryStacks = new Dictionary<int, List<StackSlot>>();
        var instructions = method.Definition.Body.Instructions;
        if (instructions.Count == 0) return entryStacks;

        var queue = new Queue<(Instruction Instr, List<StackSlot> Stack)>();
        entryStacks[instructions[0].Offset] = new List<StackSlot>();
        queue.Enqueue((instructions[0], new List<StackSlot>()));

        // 为每个可达的 catch / finally 块入口种入初始栈状态
        foreach (var eh in handlers)
        {
            if (eh.HandlerType == ExceptionHandlerType.Catch)
            {
                if (reachableOffsets != null && !reachableOffsets.Contains(eh.HandlerStart.Offset)) continue;
                var catchStack = new List<StackSlot> { new("ptr", true) };
                usedSlots.Add((0, new StackSlot("ptr", true)));
                EnqueueSuccessor(eh.HandlerStart, catchStack, entryStacks, queue, reachableOffsets);
            }
            else if (eh.HandlerType == ExceptionHandlerType.Filter)
            {
                if (reachableOffsets != null && !reachableOffsets.Contains(eh.HandlerStart.Offset)) continue;
                var filterStack = new List<StackSlot> { new("ptr", true) };
                usedSlots.Add((0, new StackSlot("ptr", true)));
                if (eh.FilterStart != null)
                    EnqueueSuccessor(eh.FilterStart, filterStack, entryStacks, queue, reachableOffsets);
                EnqueueSuccessor(eh.HandlerStart, new List<StackSlot> { new("ptr", true) }, entryStacks, queue, reachableOffsets);
            }
            else if (eh.HandlerType is ExceptionHandlerType.Finally or ExceptionHandlerType.Fault)
            {
                if (reachableOffsets != null && !reachableOffsets.Contains(eh.HandlerStart.Offset)) continue;
                EnqueueSuccessor(eh.HandlerStart, new List<StackSlot>(), entryStacks, queue, reachableOffsets);
            }
        }

        while (queue.Count > 0)
        {
            var (instr, inStack) = queue.Dequeue();
            var stack = new List<StackSlot>(inStack);
            SimulateStackEffect(method, instr, stack, usedSlots);

            if (instr.OpCode.Code is Code.Ret or Code.Throw or Code.Rethrow or Code.Endfinally or Code.Endfilter) continue;
            if (instr.OpCode.Code is Code.Br or Code.Br_S or Code.Leave or Code.Leave_S)
            {
                EnqueueSuccessor((Instruction)instr.Operand, stack, entryStacks, queue, reachableOffsets);
                continue;
            }
            if (instr.Operand is Instruction target)
                EnqueueSuccessor(target, stack, entryStacks, queue, reachableOffsets);
            else if (instr.Operand is Instruction[] switchTargets)
                foreach (var st in switchTargets) EnqueueSuccessor(st, stack, entryStacks, queue, reachableOffsets);

            if (instr.Next != null)
                EnqueueSuccessor(instr.Next, stack, entryStacks, queue, reachableOffsets);
        }

        return entryStacks;
    }

    private static void EnqueueSuccessor(
        Instruction target,
        List<StackSlot> stack,
        Dictionary<int, List<StackSlot>> entryStacks,
        Queue<(Instruction, List<StackSlot>)> queue,
        HashSet<int>? reachableOffsets)
    {
        if (reachableOffsets != null && !reachableOffsets.Contains(target.Offset))
            return;
        if (!entryStacks.ContainsKey(target.Offset))
        {
            var copy = new List<StackSlot>(stack);
            entryStacks[target.Offset] = copy;
            queue.Enqueue((target, copy));
        }
    }

    private void SimulateStackEffect(
        SpecializedMethod method,
        Instruction instr,
        List<StackSlot> stack,
        HashSet<(int Depth, StackSlot Slot)> usedSlots)
    {
        var def = method.Definition;
        _currentMethodIsCtor = def.IsConstructor;
        var ctx = method.Context;

        void PushSim(string t, bool isArc = false)
        {
            var slot = new StackSlot(t, isArc);
            usedSlots.Add((stack.Count, slot));
            stack.Add(slot);
        }

        StackSlot PopSim()
        {
            int idx = stack.Count - 1;
            var s = stack[idx];
            stack.RemoveAt(idx);
            return s;
        }

        switch (instr.OpCode.Code)
        {
            case Code.Nop:
            case Code.Break:
            case Code.Tail:
            case Code.Readonly:
            case Code.Volatile:
            case Code.Unaligned:
            case Code.Castclass:
            case Code.Br:
            case Code.Br_S:
            case Code.Rethrow:
            case Code.Endfinally:
                break;

            case Code.Endfilter:
                PopSim();
                break;

            case Code.Unbox:
                PopSim(); PushSim("ptr", false); break;

            case Code.Unbox_Any:
            {
                var target = ctx.Substitute((TypeReference)instr.Operand);
                if (IsValueTypeReference(target))
                {
                    PopSim();
                    PushSim(WidenToStackType(_types.MapType(target)), false);
                }
                break;
            }

            case Code.Box:
            {
                var boxTarget = ctx.Substitute((TypeReference)instr.Operand);
                if (IsValueTypeReference(boxTarget) && !ILLVM.Compiler.Validation.ILValidator.IsZeroBoxEnumHasFlag(instr))
                {
                    bool isNullableSim = boxTarget is GenericInstanceType ngSim &&
                        ngSim.ElementType.FullName == "System.Nullable`1" &&
                        ngSim.GenericArguments.Count == 1;
                    bool isZeroNull = !isNullableSim && instr.Operand is GenericParameter &&
                        instr.Next?.OpCode.Code is Code.Brtrue or Code.Brtrue_S or Code.Brfalse or Code.Brfalse_S;
                    PopSim();
                    PushSim("ptr", !isZeroNull);
                }
                break;
            }

            case Code.Isinst:
                PopSim(); PushSim("ptr", true); break;

            case Code.Throw:
                PopSim(); break;

            case Code.Leave:
            case Code.Leave_S:
                stack.Clear(); break;

            case Code.Ldc_I4_M1: case Code.Ldc_I4_0: case Code.Ldc_I4_1: case Code.Ldc_I4_2:
            case Code.Ldc_I4_3: case Code.Ldc_I4_4: case Code.Ldc_I4_5: case Code.Ldc_I4_6:
            case Code.Ldc_I4_7: case Code.Ldc_I4_8: case Code.Ldc_I4_S: case Code.Ldc_I4:
                PushSim("i32"); break;
            case Code.Ldc_I8: PushSim("i64"); break;
            case Code.Ldc_R4: PushSim("float"); break;
            case Code.Ldc_R8: PushSim("double"); break;
            case Code.Ldnull: PushSim("ptr", true); break;
            case Code.Ldstr: PushSim("ptr", true); break;
            case Code.Ldftn: PushSim("ptr", false); break;
            case Code.Ldvirtftn: PopSim(); PushSim("ptr", false); break;

            case Code.Ldarg_0: { var (t, a, _) = _mod.GetArgInfo(method, 0); PushSim(WidenToStackType(t), a); break; }
            case Code.Ldarg_1: { var (t, a, _) = _mod.GetArgInfo(method, 1); PushSim(WidenToStackType(t), a); break; }
            case Code.Ldarg_2: { var (t, a, _) = _mod.GetArgInfo(method, 2); PushSim(WidenToStackType(t), a); break; }
            case Code.Ldarg_3: { var (t, a, _) = _mod.GetArgInfo(method, 3); PushSim(WidenToStackType(t), a); break; }
            case Code.Ldarg_S:
            case Code.Ldarg:
            {
                var (t, a, _) = _mod.GetArgInfo(method, ResolveArgIndex(def, (ParameterDefinition)instr.Operand));
                PushSim(WidenToStackType(t), a);
                break;
            }
            case Code.Ldarga_S: case Code.Ldarga: case Code.Ldloca_S: case Code.Ldloca:
                PushSim("ptr", false); break;
            case Code.Starg_S: case Code.Starg: PopSim(); break;

            case Code.Ldloc_0: { var vt = ctx.Substitute(def.Body.Variables[0].VariableType); PushSim(WidenToStackType(_types.MapType(vt)), TypeLayoutEngine.IsArcManaged(vt)); break; }
            case Code.Ldloc_1: { var vt = ctx.Substitute(def.Body.Variables[1].VariableType); PushSim(WidenToStackType(_types.MapType(vt)), TypeLayoutEngine.IsArcManaged(vt)); break; }
            case Code.Ldloc_2: { var vt = ctx.Substitute(def.Body.Variables[2].VariableType); PushSim(WidenToStackType(_types.MapType(vt)), TypeLayoutEngine.IsArcManaged(vt)); break; }
            case Code.Ldloc_3: { var vt = ctx.Substitute(def.Body.Variables[3].VariableType); PushSim(WidenToStackType(_types.MapType(vt)), TypeLayoutEngine.IsArcManaged(vt)); break; }
            case Code.Ldloc_S:
            case Code.Ldloc:
            {
                var vt = ctx.Substitute(((VariableDefinition)instr.Operand).VariableType);
                PushSim(WidenToStackType(_types.MapType(vt)), TypeLayoutEngine.IsArcManaged(vt));
                break;
            }

            case Code.Stloc_0: case Code.Stloc_1: case Code.Stloc_2: case Code.Stloc_3:
            case Code.Stloc_S: case Code.Stloc: case Code.Pop: case Code.Initobj:
            case Code.Brtrue: case Code.Brtrue_S: case Code.Brfalse: case Code.Brfalse_S:
            case Code.Switch:
                PopSim(); break;

            case Code.Localloc: PopSim(); PushSim("ptr", false); break;
            case Code.Sizeof: PushSim("i32"); break;
            case Code.Ldtoken: PushSim("ptr", false); break;
            case Code.Cpblk: case Code.Initblk: PopSim(); PopSim(); PopSim(); break;
            case Code.Cpobj: PopSim(); PopSim(); break;
            case Code.Newarr: PopSim(); PushSim("ptr", true); break;
            case Code.Ldlen: PopSim(); PushSim("i32"); break;

            case Code.Ldelem_I1: case Code.Ldelem_U1: case Code.Ldelem_I2:
            case Code.Ldelem_U2: case Code.Ldelem_I4: case Code.Ldelem_U4:
                PopSim(); PopSim(); PushSim("i32"); break;
            case Code.Ldelem_I8: PopSim(); PopSim(); PushSim("i64"); break;
            case Code.Ldelem_R4: PopSim(); PopSim(); PushSim("float"); break;
            case Code.Ldelem_R8: PopSim(); PopSim(); PushSim("double"); break;
            case Code.Ldelem_I: PopSim(); PopSim(); PushSim("ptr", false); break;
            case Code.Ldelem_Ref: PopSim(); PopSim(); PushSim("ptr", true); break;
            case Code.Ldelem_Any:
            {
                PopSim(); PopSim();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                PushSim(WidenToStackType(_types.MapType(tr)), TypeLayoutEngine.IsArcManaged(tr));
                break;
            }
            case Code.Ldelema: PopSim(); PopSim(); PushSim("ptr", false); break;

            case Code.Stelem_I1: case Code.Stelem_I2: case Code.Stelem_I4: case Code.Stelem_I8:
            case Code.Stelem_R4: case Code.Stelem_R8: case Code.Stelem_I: case Code.Stelem_Ref:
            case Code.Stelem_Any:
                PopSim(); PopSim(); PopSim(); break;

            case Code.Ldind_I1: case Code.Ldind_U1: case Code.Ldind_I2:
            case Code.Ldind_U2: case Code.Ldind_I4: case Code.Ldind_U4:
                PopSim(); PushSim("i32"); break;
            case Code.Ldind_I8: PopSim(); PushSim("i64"); break;
            case Code.Ldind_R4: PopSim(); PushSim("float"); break;
            case Code.Ldind_R8: PopSim(); PushSim("double"); break;
            case Code.Ldind_I: PopSim(); PushSim("ptr", false); break;
            case Code.Ldind_Ref: PopSim(); PushSim("ptr", true); break;
            case Code.Ldobj:
            {
                PopSim();
                var tr = ctx.Substitute((TypeReference)instr.Operand);
                PushSim(WidenToStackType(_types.MapType(tr)), TypeLayoutEngine.IsArcManaged(tr));
                break;
            }

            case Code.Stind_I1: case Code.Stind_I2: case Code.Stind_I4: case Code.Stind_I8:
            case Code.Stind_R4: case Code.Stind_R8: case Code.Stind_I: case Code.Stind_Ref:
            case Code.Stobj: case Code.Stfld:
                PopSim(); PopSim(); break;

            case Code.Ldfld:
            {
                PopSim();
                var fi = _types.ResolveField((FieldReference)instr.Operand, ctx);
                PushSim(WidenToStackType(fi.LlvmType), fi.IsArcManaged);
                break;
            }
            case Code.Ldflda: PopSim(); PushSim("ptr", false); break;
            case Code.Ldsfld:
            {
                var fr = (FieldReference)instr.Operand;
                var fd = fr.Resolve()!;
                var concreteDecl = ctx.Substitute(fr.DeclaringType);
                var fCtx = new GenericContext(GenericContext.ExtractTypeArgs(concreteDecl), []);
                var ft = fCtx.Substitute(fd.FieldType);
                PushSim(WidenToStackType(_types.MapType(ft)), TypeLayoutEngine.IsArcManaged(ft));
                break;
            }
            case Code.Stsfld: PopSim(); break;
            case Code.Ldsflda: PushSim("ptr", false); break;

            case Code.Newobj:
            {
                var mr = (MethodReference)instr.Operand;
                if (ctx.Substitute(mr.DeclaringType) is ArrayType { Rank: >= 2 })
                {
                    for (int i = 0; i < mr.Parameters.Count; i++) PopSim();
                    PushSim("ptr", true);
                    break;
                }
                var ctor = mr.Resolve()!;
                for (int i = 0; i < ctor.Parameters.Count; i++) PopSim();
                if (ctor.DeclaringType.FullName is "System.IntPtr" or "System.UIntPtr")
                {
                    PushSim("ptr", false);
                    break;
                }
                var layout = _types.GetOrCreateLayout(ctx.Substitute(mr.DeclaringType));
                if (layout.IsValueType) PushSim(layout.LlvmTypeName, false);
                else PushSim("ptr", true);
                break;
            }

            case Code.Dup:
            {
                var s = PopSim();
                PushSim(s.LlvmType, s.IsArc);
                PushSim(s.LlvmType, s.IsArc);
                break;
            }

            case Code.Add: case Code.Add_Ovf: case Code.Add_Ovf_Un:
            case Code.Sub: case Code.Sub_Ovf: case Code.Sub_Ovf_Un:
            case Code.Mul: case Code.Mul_Ovf: case Code.Mul_Ovf_Un:
            case Code.Div: case Code.Div_Un:
            case Code.Rem: case Code.Rem_Un: case Code.And: case Code.Or: case Code.Xor:
            {
                var r = PopSim();
                var l = PopSim();
                PushSim(PromoteBinaryType(l.LlvmType, r.LlvmType));
                break;
            }
            case Code.Shl: case Code.Shr: case Code.Shr_Un:
                PopSim(); PushSim(PopSim().LlvmType); break;
            case Code.Neg: case Code.Not:
                PushSim(PopSim().LlvmType); break;

            case Code.Conv_I1: case Code.Conv_U1: case Code.Conv_I2:
            case Code.Conv_U2: case Code.Conv_I4: case Code.Conv_U4:
            case Code.Conv_Ovf_I1: case Code.Conv_Ovf_I1_Un: case Code.Conv_Ovf_U1: case Code.Conv_Ovf_U1_Un:
            case Code.Conv_Ovf_I2: case Code.Conv_Ovf_I2_Un: case Code.Conv_Ovf_U2: case Code.Conv_Ovf_U2_Un:
            case Code.Conv_Ovf_I4: case Code.Conv_Ovf_I4_Un: case Code.Conv_Ovf_U4: case Code.Conv_Ovf_U4_Un:
                PopSim(); PushSim("i32"); break;
            case Code.Conv_I8: case Code.Conv_U8:
            case Code.Conv_Ovf_I8: case Code.Conv_Ovf_I8_Un: case Code.Conv_Ovf_U8: case Code.Conv_Ovf_U8_Un:
                PopSim(); PushSim("i64"); break;
            case Code.Conv_I: case Code.Conv_U:
            case Code.Conv_Ovf_I: case Code.Conv_Ovf_I_Un: case Code.Conv_Ovf_U: case Code.Conv_Ovf_U_Un:
                PopSim(); PushSim("ptr"); break;
            case Code.Conv_R4: PopSim(); PushSim("float"); break;
            case Code.Conv_R8: case Code.Conv_R_Un: PopSim(); PushSim("double"); break;

            case Code.Ceq: case Code.Cgt: case Code.Cgt_Un: case Code.Clt: case Code.Clt_Un:
                PopSim(); PopSim(); PushSim("i32"); break;

            case Code.Beq: case Code.Beq_S: case Code.Bne_Un: case Code.Bne_Un_S:
            case Code.Blt: case Code.Blt_S: case Code.Blt_Un: case Code.Blt_Un_S:
            case Code.Ble: case Code.Ble_S: case Code.Ble_Un: case Code.Ble_Un_S:
            case Code.Bgt: case Code.Bgt_S: case Code.Bgt_Un: case Code.Bgt_Un_S:
            case Code.Bge: case Code.Bge_S: case Code.Bge_Un: case Code.Bge_Un_S:
                PopSim(); PopSim(); break;

            case Code.Constrained:
                break;

            case Code.Call:
            case Code.Callvirt:
            {
                var mr = (MethodReference)instr.Operand;
                if (ctx.Substitute(mr.DeclaringType) is ArrayType mdArrSim && mdArrSim.Rank >= 2)
                {
                    for (int i = 0; i < mr.Parameters.Count + 1; i++) PopSim();
                    if (mr.Name == "Get")
                    {
                        var elemT = mdArrSim.ElementType;
                        PushSim(WidenToStackType(_types.MapType(elemT)), TypeLayoutEngine.IsArcManaged(elemT));
                    }
                    else if (mr.Name == "Address")
                    {
                        PushSim("ptr", false);
                    }
                    break;
                }
                var resolved = mr.Resolve()!;
                var concreteDecl = ctx.Substitute(mr.DeclaringType);
                var tArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                TypeReference[] mArgs = mr is GenericInstanceMethod gim
                    ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
                    : [];
                var calleeCtx = new GenericContext(tArgs, mArgs);

                int total = IrModuleContext.GetTotalArgCount(resolved);
                for (int i = 0; i < total; i++) PopSim();
                var concreteRet = calleeCtx.Substitute(resolved.ReturnType);
                var rt = _types.MapType(concreteRet);
                if (rt != "void")
                    PushSim(WidenToStackType(rt), TypeLayoutEngine.IsArcManaged(concreteRet));
                break;
            }

            case Code.Calli:
            {
                var cs = (CallSite)instr.Operand;
                PopSim(); // function pointer
                int total = cs.Parameters.Count + (cs.HasThis ? 1 : 0);
                for (int i = 0; i < total; i++) PopSim();
                var concreteRet = ctx.Substitute(cs.ReturnType);
                var rt = _types.MapType(concreteRet);
                if (rt != "void")
                    PushSim(WidenToStackType(rt), TypeLayoutEngine.IsArcManaged(concreteRet));
                break;
            }

            case Code.Ret:
                if (_types.MapType(ctx.Substitute(def.ReturnType)) != "void")
                    PopSim();
                break;

            default:
                throw new NotSupportedException(
                    $"IL opcode '{instr.OpCode.Name}' at IL_{instr.Offset:X4} in '{method.Key}' is not implemented yet.");
        }
    }

    // ==================== X86 SIMD & Bit Manipulation LLVM Intrinsics ====================

    private string UnpackVector128ToLlvmVec(string structVal, string structLlvmType, string llvmVecType)
    {
        var lo = NextTemp();
        var hi = NextTemp();
        var v0 = NextTemp();
        var v1 = NextTemp();
        _funcs.AppendLine($"  {lo} = extractvalue {structLlvmType} {structVal}, 0");
        _funcs.AppendLine($"  {hi} = extractvalue {structLlvmType} {structVal}, 1");
        _funcs.AppendLine($"  {v0} = insertelement <2 x i64> undef, i64 {lo}, i32 0");
        _funcs.AppendLine($"  {v1} = insertelement <2 x i64> {v0}, i64 {hi}, i32 1");
        if (llvmVecType == "<2 x i64>") return v1;
        var cast = NextTemp();
        _funcs.AppendLine($"  {cast} = bitcast <2 x i64> {v1} to {llvmVecType}");
        return cast;
    }

    private string PackLlvmVecToVector128(string vecVal, string llvmVecType, string structLlvmType)
    {
        string v2i64 = vecVal;
        if (llvmVecType != "<2 x i64>")
        {
            v2i64 = NextTemp();
            _funcs.AppendLine($"  {v2i64} = bitcast {llvmVecType} {vecVal} to <2 x i64>");
        }
        var lo = NextTemp();
        var hi = NextTemp();
        var r0 = NextTemp();
        var r1 = NextTemp();
        _funcs.AppendLine($"  {lo} = extractelement <2 x i64> {v2i64}, i32 0");
        _funcs.AppendLine($"  {hi} = extractelement <2 x i64> {v2i64}, i32 1");
        _funcs.AppendLine($"  {r0} = insertvalue {structLlvmType} undef, i64 {lo}, 0");
        _funcs.AppendLine($"  {r1} = insertvalue {structLlvmType} {r0}, i64 {hi}, 1");
        return r1;
    }

    private string UnpackVector256ToLlvmVec(string structVal, string struct256Type, string struct128Type, string llvmVecType)
    {
        var lo128 = NextTemp();
        var hi128 = NextTemp();
        var e0 = NextTemp();
        var e1 = NextTemp();
        var e2 = NextTemp();
        var e3 = NextTemp();
        var v0 = NextTemp();
        var v1 = NextTemp();
        var v2 = NextTemp();
        var v3 = NextTemp();
        _funcs.AppendLine($"  {lo128} = extractvalue {struct256Type} {structVal}, 0");
        _funcs.AppendLine($"  {hi128} = extractvalue {struct256Type} {structVal}, 1");
        _funcs.AppendLine($"  {e0} = extractvalue {struct128Type} {lo128}, 0");
        _funcs.AppendLine($"  {e1} = extractvalue {struct128Type} {lo128}, 1");
        _funcs.AppendLine($"  {e2} = extractvalue {struct128Type} {hi128}, 0");
        _funcs.AppendLine($"  {e3} = extractvalue {struct128Type} {hi128}, 1");
        _funcs.AppendLine($"  {v0} = insertelement <4 x i64> undef, i64 {e0}, i32 0");
        _funcs.AppendLine($"  {v1} = insertelement <4 x i64> {v0}, i64 {e1}, i32 1");
        _funcs.AppendLine($"  {v2} = insertelement <4 x i64> {v1}, i64 {e2}, i32 2");
        _funcs.AppendLine($"  {v3} = insertelement <4 x i64> {v2}, i64 {e3}, i32 3");
        if (llvmVecType == "<4 x i64>") return v3;
        var cast = NextTemp();
        _funcs.AppendLine($"  {cast} = bitcast <4 x i64> {v3} to {llvmVecType}");
        return cast;
    }

    private string PackLlvmVecToVector256(string vecVal, string llvmVecType, string struct256Type, string struct128Type)
    {
        string v4i64 = vecVal;
        if (llvmVecType != "<4 x i64>")
        {
            v4i64 = NextTemp();
            _funcs.AppendLine($"  {v4i64} = bitcast {llvmVecType} {vecVal} to <4 x i64>");
        }
        var e0 = NextTemp();
        var e1 = NextTemp();
        var e2 = NextTemp();
        var e3 = NextTemp();
        var lo0 = NextTemp();
        var lo1 = NextTemp();
        var hi0 = NextTemp();
        var hi1 = NextTemp();
        var r0 = NextTemp();
        var r1 = NextTemp();
        _funcs.AppendLine($"  {e0} = extractelement <4 x i64> {v4i64}, i32 0");
        _funcs.AppendLine($"  {e1} = extractelement <4 x i64> {v4i64}, i32 1");
        _funcs.AppendLine($"  {e2} = extractelement <4 x i64> {v4i64}, i32 2");
        _funcs.AppendLine($"  {e3} = extractelement <4 x i64> {v4i64}, i32 3");
        _funcs.AppendLine($"  {lo0} = insertvalue {struct128Type} undef, i64 {e0}, 0");
        _funcs.AppendLine($"  {lo1} = insertvalue {struct128Type} {lo0}, i64 {e1}, 1");
        _funcs.AppendLine($"  {hi0} = insertvalue {struct128Type} undef, i64 {e2}, 0");
        _funcs.AppendLine($"  {hi1} = insertvalue {struct128Type} {hi0}, i64 {e3}, 1");
        _funcs.AppendLine($"  {r0} = insertvalue {struct256Type} undef, {struct128Type} {lo1}, 0");
        _funcs.AppendLine($"  {r1} = insertvalue {struct256Type} {r0}, {struct128Type} {hi1}, 1");
        return r1;
    }

    private string GetVector256Element128LlvmType(TypeReference vec256Type)
    {
        var layout = _types.GetOrCreateLayout(vec256Type);
        return layout.InstanceFields[0].LlvmType;
    }

    private bool TryEmitX86Intrinsic(MethodDefinition resolved, MethodReference methodRef, GenericContext ctx, List<StackSlot> stack)
    {
        string decl = resolved.DeclaringType.FullName;
        string name = resolved.Name;
        int paramCount = resolved.Parameters.Count;
        var retTypeRef = ctx.Substitute(methodRef.ReturnType);
        string retLlvm = _types.MapType(retTypeRef);

        // 1. 标量位操作内建：Popcnt / Lzcnt / Bmi1 / Bmi2 / Sse42.Crc32
        if ((decl == "System.Runtime.Intrinsics.X86.Popcnt" || decl == "System.Runtime.Intrinsics.X86.Popcnt/X64") &&
            name == "PopCount" && paramCount == 1)
        {
            bool is64 = retLlvm == "i64";
            string ty = is64 ? "i64" : "i32";
            string fn = is64 ? "llvm.ctpop.i64" : "llvm.ctpop.i32";
            _mod.DeclareRaw(fn, $"declare {ty} @{fn}({ty})");
            _usedTargetFeatures.Add("+popcnt");
            var (v, s) = Pop(stack);
            string arg = CoerceValue(v, s.LlvmType, ty, unsigned: true);
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = call {ty} @{fn}({ty} {arg})");
            Push(stack, new StackSlot(ty, false), res);
            return true;
        }

        if ((decl == "System.Runtime.Intrinsics.X86.Lzcnt" || decl == "System.Runtime.Intrinsics.X86.Lzcnt/X64") &&
            name == "LeadingZeroCount" && paramCount == 1)
        {
            bool is64 = retLlvm == "i64";
            string ty = is64 ? "i64" : "i32";
            string fn = is64 ? "llvm.ctlz.i64" : "llvm.ctlz.i32";
            _mod.DeclareRaw(fn, $"declare {ty} @{fn}({ty}, i1)");
            _usedTargetFeatures.Add("+lzcnt");
            var (v, s) = Pop(stack);
            string arg = CoerceValue(v, s.LlvmType, ty, unsigned: true);
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = call {ty} @{fn}({ty} {arg}, i1 false)");
            Push(stack, new StackSlot(ty, false), res);
            return true;
        }

        if ((decl == "System.Runtime.Intrinsics.X86.Bmi1" || decl == "System.Runtime.Intrinsics.X86.Bmi1/X64") &&
            name == "TrailingZeroCount" && paramCount == 1)
        {
            bool is64 = retLlvm == "i64";
            string ty = is64 ? "i64" : "i32";
            string fn = is64 ? "llvm.cttz.i64" : "llvm.cttz.i32";
            _mod.DeclareRaw(fn, $"declare {ty} @{fn}({ty}, i1)");
            _usedTargetFeatures.Add("+bmi");
            var (v, s) = Pop(stack);
            string arg = CoerceValue(v, s.LlvmType, ty, unsigned: true);
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = call {ty} @{fn}({ty} {arg}, i1 false)");
            Push(stack, new StackSlot(ty, false), res);
            return true;
        }

        if ((decl == "System.Runtime.Intrinsics.X86.Bmi2" || decl == "System.Runtime.Intrinsics.X86.Bmi2/X64") &&
            (name == "ParallelBitDeposit" || name == "ParallelBitExtract") && paramCount == 2)
        {
            bool is64 = retLlvm == "i64";
            string ty = is64 ? "i64" : "i32";
            string op = name == "ParallelBitDeposit" ? "pdep" : "pext";
            string fn = is64 ? $"llvm.x86.bmi.{op}.64" : $"llvm.x86.bmi.{op}.32";
            _mod.DeclareRaw(fn, $"declare {ty} @{fn}({ty}, {ty})");
            _usedTargetFeatures.Add("+bmi2");
            var (maskV, maskS) = Pop(stack);
            var (valV, valS) = Pop(stack);
            string a0 = CoerceValue(valV, valS.LlvmType, ty, unsigned: true);
            string a1 = CoerceValue(maskV, maskS.LlvmType, ty, unsigned: true);
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = call {ty} @{fn}({ty} {a0}, {ty} {a1})");
            Push(stack, new StackSlot(ty, false), res);
            return true;
        }

        if ((decl == "System.Runtime.Intrinsics.X86.Sse42" || decl == "System.Runtime.Intrinsics.X86.Sse42/X64") &&
            name == "Crc32" && paramCount == 2)
        {
            var p1Type = resolved.Parameters[1].ParameterType.MetadataType;
            if (p1Type == MetadataType.Byte)
            {
                const string fn = "llvm.x86.sse42.crc32.32.8";
                _mod.DeclareRaw(fn, $"declare i32 @{fn}(i32, i8)");
                _usedTargetFeatures.Add("+sse4.2");
                var (dV, dS) = Pop(stack);
                var (cV, cS) = Pop(stack);
                string cArg = CoerceValue(cV, cS.LlvmType, "i32", unsigned: true);
                string dArg = CoerceValue(dV, dS.LlvmType, "i8", unsigned: true);
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call i32 @{fn}(i32 {cArg}, i8 {dArg})");
                Push(stack, new StackSlot("i32", false), res);
                return true;
            }
            if (p1Type == MetadataType.UInt32)
            {
                const string fn = "llvm.x86.sse42.crc32.32.32";
                _mod.DeclareRaw(fn, $"declare i32 @{fn}(i32, i32)");
                _usedTargetFeatures.Add("+sse4.2");
                var (dV, dS) = Pop(stack);
                var (cV, cS) = Pop(stack);
                string cArg = CoerceValue(cV, cS.LlvmType, "i32", unsigned: true);
                string dArg = CoerceValue(dV, dS.LlvmType, "i32", unsigned: true);
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call i32 @{fn}(i32 {cArg}, i32 {dArg})");
                Push(stack, new StackSlot("i32", false), res);
                return true;
            }
            if (p1Type == MetadataType.UInt64)
            {
                const string fn = "llvm.x86.sse42.crc32.64.64";
                _mod.DeclareRaw(fn, $"declare i64 @{fn}(i64, i64)");
                _usedTargetFeatures.Add("+sse4.2");
                var (dV, dS) = Pop(stack);
                var (cV, cS) = Pop(stack);
                string cArg = CoerceValue(cV, cS.LlvmType, "i64", unsigned: true);
                string dArg = CoerceValue(dV, dS.LlvmType, "i64", unsigned: true);
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call i64 @{fn}(i64 {cArg}, i64 {dArg})");
                Push(stack, new StackSlot("i64", false), res);
                return true;
            }
        }

        // 2. SSE (<4 x float>)
        if (decl == "System.Runtime.Intrinsics.X86.Sse")
        {
            if (paramCount == 2 && name is "Add" or "Subtract" or "Multiply" or "Divide" or "Min" or "Max")
            {
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<4 x float>");
                string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<4 x float>");
                var res = NextTemp();
                if (name is "Min" or "Max")
                {
                    string fn = name == "Min" ? "llvm.minnum.v4f32" : "llvm.maxnum.v4f32";
                    _mod.DeclareRaw(fn, $"declare <4 x float> @{fn}(<4 x float>, <4 x float>)");
                    _funcs.AppendLine($"  {res} = call <4 x float> @{fn}(<4 x float> {lv}, <4 x float> {rv})");
                }
                else
                {
                    string op = name switch { "Add" => "fadd", "Subtract" => "fsub", "Multiply" => "fmul", _ => "fdiv" };
                    _funcs.AppendLine($"  {res} = {op} <4 x float> {lv}, {rv}");
                }
                string packed = PackLlvmVecToVector128(res, "<4 x float>", retLlvm);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
            if (paramCount == 1 && name == "Sqrt")
            {
                const string fn = "llvm.sqrt.v4f32";
                _mod.DeclareRaw(fn, $"declare <4 x float> @{fn}(<4 x float>)");
                var (v, s) = Pop(stack);
                string vec = UnpackVector128ToLlvmVec(v, s.LlvmType, "<4 x float>");
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call <4 x float> @{fn}(<4 x float> {vec})");
                string packed = PackLlvmVecToVector128(res, "<4 x float>", retLlvm);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
        }

        // 3. SSE2 (<2 x double>, <4 x i32>, <16 x i8>, <2 x i64>)
        if (decl == "System.Runtime.Intrinsics.X86.Sse2")
        {
            if (paramCount == 2 && name is "And" or "Or" or "Xor")
            {
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<2 x i64>");
                string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<2 x i64>");
                string op = name.ToLowerInvariant();
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = {op} <2 x i64> {lv}, {rv}");
                string packed = PackLlvmVecToVector128(res, "<2 x i64>", retLlvm);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
            if (paramCount == 2 && name is "Add" or "Subtract" or "Multiply" or "Divide" &&
                resolved.Parameters[0].ParameterType is GenericInstanceType git0 && git0.GenericArguments.Count == 1)
            {
                var elemMeta = git0.GenericArguments[0].MetadataType;
                if (elemMeta == MetadataType.Double)
                {
                    var (rV, rS) = Pop(stack);
                    var (lV, lS) = Pop(stack);
                    string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<2 x double>");
                    string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<2 x double>");
                    string op = name switch { "Add" => "fadd", "Subtract" => "fsub", "Multiply" => "fmul", _ => "fdiv" };
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = {op} <2 x double> {lv}, {rv}");
                    string packed = PackLlvmVecToVector128(res, "<2 x double>", retLlvm);
                    Push(stack, new StackSlot(retLlvm, false), packed);
                    return true;
                }
                if (elemMeta == MetadataType.Int32 && name is "Add" or "Subtract")
                {
                    var (rV, rS) = Pop(stack);
                    var (lV, lS) = Pop(stack);
                    string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<4 x i32>");
                    string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<4 x i32>");
                    string op = name == "Add" ? "add" : "sub";
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = {op} <4 x i32> {lv}, {rv}");
                    string packed = PackLlvmVecToVector128(res, "<4 x i32>", retLlvm);
                    Push(stack, new StackSlot(retLlvm, false), packed);
                    return true;
                }
            }
            if (paramCount == 1 && name == "MoveMask")
            {
                const string fn = "llvm.x86.sse2.pmovmskb.128";
                _mod.DeclareRaw(fn, $"declare i32 @{fn}(<16 x i8>)");
                var (v, s) = Pop(stack);
                string vec = UnpackVector128ToLlvmVec(v, s.LlvmType, "<16 x i8>");
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call i32 @{fn}(<16 x i8> {vec})");
                Push(stack, new StackSlot("i32", false), res);
                return true;
            }
            if (paramCount == 2 && name == "CompareEqual")
            {
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<16 x i8>");
                string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<16 x i8>");
                var cmp = NextTemp();
                var res = NextTemp();
                _funcs.AppendLine($"  {cmp} = icmp eq <16 x i8> {lv}, {rv}");
                _funcs.AppendLine($"  {res} = sext <16 x i1> {cmp} to <16 x i8>");
                string packed = PackLlvmVecToVector128(res, "<16 x i8>", retLlvm);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
        }

        // 4. SSSE3
        if (decl == "System.Runtime.Intrinsics.X86.Ssse3" && name == "Shuffle" && paramCount == 2)
        {
            const string fn = "llvm.x86.ssse3.pshuf.b.128";
            _mod.DeclareRaw(fn, $"declare <16 x i8> @{fn}(<16 x i8>, <16 x i8>)");
            _usedTargetFeatures.Add("+ssse3");
            var (mV, mS) = Pop(stack);
            var (vV, vS) = Pop(stack);
            string vv = UnpackVector128ToLlvmVec(vV, vS.LlvmType, "<16 x i8>");
            string mv = UnpackVector128ToLlvmVec(mV, mS.LlvmType, "<16 x i8>");
            var res = NextTemp();
            _funcs.AppendLine($"  {res} = call <16 x i8> @{fn}(<16 x i8> {vv}, <16 x i8> {mv})");
            string packed = PackLlvmVecToVector128(res, "<16 x i8>", retLlvm);
            Push(stack, new StackSlot(retLlvm, false), packed);
            return true;
        }

        // 5. SSE4.1
        if (decl == "System.Runtime.Intrinsics.X86.Sse41" && paramCount == 2 && name is "MultiplyLow" or "Min" or "Max")
        {
            _usedTargetFeatures.Add("+sse4.1");
            var (rV, rS) = Pop(stack);
            var (lV, lS) = Pop(stack);
            string lv = UnpackVector128ToLlvmVec(lV, lS.LlvmType, "<4 x i32>");
            string rv = UnpackVector128ToLlvmVec(rV, rS.LlvmType, "<4 x i32>");
            var res = NextTemp();
            if (name == "MultiplyLow")
            {
                _funcs.AppendLine($"  {res} = mul <4 x i32> {lv}, {rv}");
            }
            else
            {
                string fn = name == "Min" ? "llvm.smin.v4i32" : "llvm.smax.v4i32";
                _mod.DeclareRaw(fn, $"declare <4 x i32> @{fn}(<4 x i32>, <4 x i32>)");
                _funcs.AppendLine($"  {res} = call <4 x i32> @{fn}(<4 x i32> {lv}, <4 x i32> {rv})");
            }
            string packed = PackLlvmVecToVector128(res, "<4 x i32>", retLlvm);
            Push(stack, new StackSlot(retLlvm, false), packed);
            return true;
        }

        // 6. AVX (<8 x float>, <4 x double>)
        if (decl == "System.Runtime.Intrinsics.X86.Avx" && paramCount == 2 &&
            name is "Add" or "Subtract" or "Multiply" or "Divide" &&
            resolved.Parameters[0].ParameterType is GenericInstanceType avxGit && avxGit.GenericArguments.Count == 1)
        {
            var elemMeta = avxGit.GenericArguments[0].MetadataType;
            string? llvmVec = elemMeta switch
            {
                MetadataType.Single => "<8 x float>",
                MetadataType.Double => "<4 x double>",
                _ => null
            };
            if (llvmVec != null)
            {
                _usedTargetFeatures.Add("+avx");
                string t128 = GetVector256Element128LlvmType(retTypeRef);
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector256ToLlvmVec(lV, lS.LlvmType, t128, llvmVec);
                string rv = UnpackVector256ToLlvmVec(rV, rS.LlvmType, t128, llvmVec);
                string op = name switch { "Add" => "fadd", "Subtract" => "fsub", "Multiply" => "fmul", _ => "fdiv" };
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = {op} {llvmVec} {lv}, {rv}");
                string packed = PackLlvmVecToVector256(res, llvmVec, retLlvm, t128);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
        }

        // 7. AVX2 (<8 x i32>, <4 x i64>, MoveMask <32 x i8>)
        if (decl == "System.Runtime.Intrinsics.X86.Avx2")
        {
            if (paramCount == 2 && name is "Add" or "Subtract")
            {
                _usedTargetFeatures.Add("+avx2");
                string t128 = GetVector256Element128LlvmType(retTypeRef);
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector256ToLlvmVec(lV, lS.LlvmType, t128, "<8 x i32>");
                string rv = UnpackVector256ToLlvmVec(rV, rS.LlvmType, t128, "<8 x i32>");
                string op = name == "Add" ? "add" : "sub";
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = {op} <8 x i32> {lv}, {rv}");
                string packed = PackLlvmVecToVector256(res, "<8 x i32>", retLlvm, t128);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
            if (paramCount == 2 && name == "Xor")
            {
                _usedTargetFeatures.Add("+avx2");
                string t128 = GetVector256Element128LlvmType(retTypeRef);
                var (rV, rS) = Pop(stack);
                var (lV, lS) = Pop(stack);
                string lv = UnpackVector256ToLlvmVec(lV, lS.LlvmType, t128, "<4 x i64>");
                string rv = UnpackVector256ToLlvmVec(rV, rS.LlvmType, t128, "<4 x i64>");
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = xor <4 x i64> {lv}, {rv}");
                string packed = PackLlvmVecToVector256(res, "<4 x i64>", retLlvm, t128);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
            if (paramCount == 1 && name == "MoveMask")
            {
                const string fn = "llvm.x86.avx2.pmovmskb";
                _mod.DeclareRaw(fn, $"declare i32 @{fn}(<32 x i8>)");
                _usedTargetFeatures.Add("+avx2");
                var p0Type = ctx.Substitute(methodRef.Parameters[0].ParameterType);
                string t128 = GetVector256Element128LlvmType(p0Type);
                var (v, s) = Pop(stack);
                string vec = UnpackVector256ToLlvmVec(v, s.LlvmType, t128, "<32 x i8>");
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call i32 @{fn}(<32 x i8> {vec})");
                Push(stack, new StackSlot("i32", false), res);
                return true;
            }
        }

        // 8. FMA
        if (decl == "System.Runtime.Intrinsics.X86.Fma" && name == "MultiplyAdd" && paramCount == 3 &&
            resolved.Parameters[0].ParameterType is GenericInstanceType fmaGit && fmaGit.GenericArguments.Count == 1)
        {
            bool is256 = fmaGit.ElementType.Name == "Vector256`1";
            var elemMeta = fmaGit.GenericArguments[0].MetadataType;
            if (!is256 && elemMeta is MetadataType.Single or MetadataType.Double)
            {
                string llvmVec = elemMeta == MetadataType.Single ? "<4 x float>" : "<2 x double>";
                string fn = elemMeta == MetadataType.Single ? "llvm.fma.v4f32" : "llvm.fma.v2f64";
                _mod.DeclareRaw(fn, $"declare {llvmVec} @{fn}({llvmVec}, {llvmVec}, {llvmVec})");
                _usedTargetFeatures.Add("+fma");
                var (cV, cS) = Pop(stack);
                var (bV, bS) = Pop(stack);
                var (aV, aS) = Pop(stack);
                string av = UnpackVector128ToLlvmVec(aV, aS.LlvmType, llvmVec);
                string bv = UnpackVector128ToLlvmVec(bV, bS.LlvmType, llvmVec);
                string cv = UnpackVector128ToLlvmVec(cV, cS.LlvmType, llvmVec);
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call {llvmVec} @{fn}({llvmVec} {av}, {llvmVec} {bv}, {llvmVec} {cv})");
                string packed = PackLlvmVecToVector128(res, llvmVec, retLlvm);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
            if (is256 && elemMeta == MetadataType.Single)
            {
                const string fn = "llvm.fma.v8f32";
                _mod.DeclareRaw(fn, $"declare <8 x float> @{fn}(<8 x float>, <8 x float>, <8 x float>)");
                _usedTargetFeatures.Add("+avx");
                _usedTargetFeatures.Add("+fma");
                string t128 = GetVector256Element128LlvmType(retTypeRef);
                var (cV, cS) = Pop(stack);
                var (bV, bS) = Pop(stack);
                var (aV, aS) = Pop(stack);
                string av = UnpackVector256ToLlvmVec(aV, aS.LlvmType, t128, "<8 x float>");
                string bv = UnpackVector256ToLlvmVec(bV, bS.LlvmType, t128, "<8 x float>");
                string cv = UnpackVector256ToLlvmVec(cV, cS.LlvmType, t128, "<8 x float>");
                var res = NextTemp();
                _funcs.AppendLine($"  {res} = call <8 x float> @{fn}(<8 x float> {av}, <8 x float> {bv}, <8 x float> {cv})");
                string packed = PackLlvmVecToVector256(res, "<8 x float>", retLlvm, t128);
                Push(stack, new StackSlot(retLlvm, false), packed);
                return true;
            }
        }

        // 8.5 AVX-512F (<16 x float>, <8 x double>, <16 x i32>)
        if (decl == "System.Runtime.Intrinsics.X86.Avx512F" &&
            resolved.Parameters.Count >= 2 &&
            resolved.Parameters[0].ParameterType is GenericInstanceType zmmGit &&
            zmmGit.GenericArguments.Count == 1 &&
            name is "Add" or "Subtract" or "Multiply" or "Divide" or "FusedMultiplyAdd")
        {
            var elemMeta = zmmGit.GenericArguments[0].MetadataType;
            string? llvmVec = elemMeta switch
            {
                MetadataType.Single => "<16 x float>",
                MetadataType.Double => "<8 x double>",
                MetadataType.Int32 => "<16 x i32>",
                _ => null
            };
            if (llvmVec != null)
            {
                _usedTargetFeatures.Add("+avx512f");
                var layout512 = _types.GetOrCreateLayout(retTypeRef);
                string t256 = layout512.InstanceFields[0].LlvmType;
                string t128 = GetVector256Element128LlvmType(layout512.InstanceFields[0].ConcreteFieldType);

                string Unpack512(string val512, string s512)
                {
                    var lo256 = NextTemp();
                    var hi256 = NextTemp();
                    _funcs.AppendLine($"  {lo256} = extractvalue {s512} {val512}, 0");
                    _funcs.AppendLine($"  {hi256} = extractvalue {s512} {val512}, 1");
                    string vLo = UnpackVector256ToLlvmVec(lo256, t256, t128, "<4 x i64>");
                    string vHi = UnpackVector256ToLlvmVec(hi256, t256, t128, "<4 x i64>");
                    var v8 = NextTemp();
                    _funcs.AppendLine($"  {v8} = shufflevector <4 x i64> {vLo}, <4 x i64> {vHi}, <8 x i32> <i32 0, i32 1, i32 2, i32 3, i32 4, i32 5, i32 6, i32 7>");
                    var cast = NextTemp();
                    _funcs.AppendLine($"  {cast} = bitcast <8 x i64> {v8} to {llvmVec}");
                    return cast;
                }

                string Pack512(string vecVal)
                {
                    var v8 = NextTemp();
                    var vLo = NextTemp();
                    var vHi = NextTemp();
                    _funcs.AppendLine($"  {v8} = bitcast {llvmVec} {vecVal} to <8 x i64>");
                    _funcs.AppendLine($"  {vLo} = shufflevector <8 x i64> {v8}, <8 x i64> undef, <4 x i32> <i32 0, i32 1, i32 2, i32 3>");
                    _funcs.AppendLine($"  {vHi} = shufflevector <8 x i64> {v8}, <8 x i64> undef, <4 x i32> <i32 4, i32 5, i32 6, i32 7>");
                    string pLo = PackLlvmVecToVector256(vLo, "<4 x i64>", t256, t128);
                    string pHi = PackLlvmVecToVector256(vHi, "<4 x i64>", t256, t128);
                    var r0 = NextTemp();
                    var r1 = NextTemp();
                    _funcs.AppendLine($"  {r0} = insertvalue {retLlvm} undef, {t256} {pLo}, 0");
                    _funcs.AppendLine($"  {r1} = insertvalue {retLlvm} {r0}, {t256} {pHi}, 1");
                    return r1;
                }

                if (name == "FusedMultiplyAdd" && paramCount == 3 && elemMeta == MetadataType.Single)
                {
                    const string fn = "llvm.fma.v16f32";
                    _mod.DeclareRaw(fn, $"declare <16 x float> @{fn}(<16 x float>, <16 x float>, <16 x float>)");
                    var (cV, cS) = Pop(stack);
                    var (bV, bS) = Pop(stack);
                    var (aV, aS) = Pop(stack);
                    string av = Unpack512(aV, aS.LlvmType);
                    string bv = Unpack512(bV, bS.LlvmType);
                    string cv = Unpack512(cV, cS.LlvmType);
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = call <16 x float> @{fn}(<16 x float> {av}, <16 x float> {bv}, <16 x float> {cv})");
                    Push(stack, new StackSlot(retLlvm, false), Pack512(res));
                    return true;
                }
                if (paramCount == 2)
                {
                    var (rV, rS) = Pop(stack);
                    var (lV, lS) = Pop(stack);
                    string lv = Unpack512(lV, lS.LlvmType);
                    string rv = Unpack512(rV, rS.LlvmType);
                    string op = elemMeta == MetadataType.Int32
                        ? (name == "Add" ? "add" : "sub")
                        : (name switch { "Add" => "fadd", "Subtract" => "fsub", "Multiply" => "fmul", _ => "fdiv" });
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = {op} {llvmVec} {lv}, {rv}");
                    Push(stack, new StackSlot(retLlvm, false), Pack512(res));
                    return true;
                }
            }
        }

        // 9. AES-NI
        if (decl == "System.Runtime.Intrinsics.X86.Aes")
        {
            string? fn = (name, paramCount) switch
            {
                ("Encrypt", 2) => "llvm.x86.aesni.aesenc",
                ("EncryptLast", 2) => "llvm.x86.aesni.aesenclast",
                ("Decrypt", 2) => "llvm.x86.aesni.aesdec",
                ("DecryptLast", 2) => "llvm.x86.aesni.aesdeclast",
                ("InverseMixColumns", 1) => "llvm.x86.aesni.aesimc",
                _ => null
            };
            if (fn != null)
            {
                _usedTargetFeatures.Add("+aes");
                if (paramCount == 2)
                {
                    _mod.DeclareRaw(fn, $"declare <2 x i64> @{fn}(<2 x i64>, <2 x i64>)");
                    var (kV, kS) = Pop(stack);
                    var (vV, vS) = Pop(stack);
                    string vv = UnpackVector128ToLlvmVec(vV, vS.LlvmType, "<2 x i64>");
                    string kv = UnpackVector128ToLlvmVec(kV, kS.LlvmType, "<2 x i64>");
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = call <2 x i64> @{fn}(<2 x i64> {vv}, <2 x i64> {kv})");
                    string packed = PackLlvmVecToVector128(res, "<2 x i64>", retLlvm);
                    Push(stack, new StackSlot(retLlvm, false), packed);
                    return true;
                }
                else
                {
                    _mod.DeclareRaw(fn, $"declare <2 x i64> @{fn}(<2 x i64>)");
                    var (vV, vS) = Pop(stack);
                    string vv = UnpackVector128ToLlvmVec(vV, vS.LlvmType, "<2 x i64>");
                    var res = NextTemp();
                    _funcs.AppendLine($"  {res} = call <2 x i64> @{fn}(<2 x i64> {vv})");
                    string packed = PackLlvmVecToVector128(res, "<2 x i64>", retLlvm);
                    Push(stack, new StackSlot(retLlvm, false), packed);
                    return true;
                }
            }
        }

        return false;
    }
}
