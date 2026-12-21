using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 逃逸分析结果：
/// 1. 每个可达方法各参数（含 this）是否可能逃逸（用于过程间调用摘要）；
/// 2. 每个可达方法中可安全降级为栈分配（alloca）的 class newobj 指令偏移集合。
/// </summary>
public sealed class EscapeAnalysisResult
{
    public Dictionary<string, bool[]> MethodArgEscapes { get; } = new();
    public Dictionary<string, HashSet<int>> StackAllocatableNewobjs { get; } = new();

    public bool IsStackAllocatable(SpecializedMethod method, int ilOffset)
        => StackAllocatableNewobjs.TryGetValue(method.Key, out var set) && set.Contains(ilOffset);

    public int TotalStackAllocatableSites => StackAllocatableNewobjs.Values.Sum(s => s.Count);
}

/// <summary>
/// 闭世界过程间逃逸分析引擎（Fixpoint 迭代）：
/// - 计算每个可达托管方法的参数逃逸摘要（ArgEscapes[]），识别不让 this/参数 逃逸的构造函数与实例方法；
/// - 追踪每个局部 class newobj 的数据流（跨基本块、分支、异常处理器与局部变量）；
/// - 对循环内的 newobj 额外执行循环重用安全校验（确保同一分配点不存在多实例同时存活别名）；
/// - 仅当 100% 证明对象不会逃逸出当前栈帧时，才允许将其降级为栈上 alloca（零堆分配、零原子 ARC 开销）。
/// </summary>
public static class EscapeAnalyzer
{
    public static EscapeAnalysisResult Analyze(ReachabilityResult reachability, TypeLayoutEngine types)
    {
        var result = new EscapeAnalysisResult();
        var managedByKey = new Dictionary<string, SpecializedMethod>(reachability.ManagedMethods.Count);

        foreach (var m in reachability.ManagedMethods)
        {
            managedByKey[m.Key] = m;
            int totalArgs = (m.Definition.HasThis ? 1 : 0) + m.Definition.Parameters.Count;
            result.MethodArgEscapes[m.Key] = new bool[totalArgs];
        }

        // 预建可达具体 class 列表与按需虚分发缓存（支持接口、虚方法及 abstract 虚方法）
        var concreteClasses = types.OrderedLayouts
            .Where(l => !l.IsValueType && !l.Type.IsInterface && !l.Type.IsAbstract)
            .ToList();
        var virtualTargetCache = new Dictionary<string, List<SpecializedMethod>>();

        // 过程间不动点迭代：当某个方法的 ArgEscapes 从 false 变为 true 时重新分析
        bool changed = true;
        int maxIterations = Math.Max(8, reachability.ManagedMethods.Count * 2);
        for (int iter = 0; changed && iter < maxIterations; iter++)
        {
            changed = false;
            foreach (var m in reachability.ManagedMethods)
            {
                if (!m.Definition.HasBody) continue;
                var analysis = AnalyzeMethod(m, result.MethodArgEscapes, concreteClasses, virtualTargetCache, types, computeStackSites: false);
                var existing = result.MethodArgEscapes[m.Key];
                for (int i = 0; i < existing.Length; i++)
                {
                    if (analysis.ParamEscapes[i] && !existing[i])
                    {
                        existing[i] = true;
                        changed = true;
                    }
                }
            }
        }

        // 不动点收敛后，为每个可达方法计算最终可栈分配的 newobj 偏移集合
        foreach (var m in reachability.ManagedMethods)
        {
            if (!m.Definition.HasBody) continue;
            var analysis = AnalyzeMethod(m, result.MethodArgEscapes, concreteClasses, virtualTargetCache, types, computeStackSites: true);
            if (analysis.StackAllocatableOffsets.Count > 0)
                result.StackAllocatableNewobjs[m.Key] = analysis.StackAllocatableOffsets;
        }

        return result;
    }

    private sealed record MethodEscapeInfo(bool[] ParamEscapes, HashSet<int> StackAllocatableOffsets);

    private static MethodEscapeInfo AnalyzeMethod(
        SpecializedMethod method,
        Dictionary<string, bool[]> argEscapesMap,
        List<TypeLayoutInfo> concreteClasses,
        Dictionary<string, List<SpecializedMethod>> virtualTargetCache,
        TypeLayoutEngine types,
        bool computeStackSites)
    {
        var def = method.Definition;
        var ctx = method.Context;
        var body = def.Body;
        var instrs = body.Instructions;
        int totalArgs = (def.HasThis ? 1 : 0) + def.Parameters.Count;
        int localCount = body.Variables.Count;

        // 收集所有符合候选条件的 class newobj 分配点（排除 struct、委托与特殊运行时类型）
        var newobjOffsetToOrigin = new Dictionary<int, int>();
        var originToNewobjOffset = new Dictionary<int, int>();
        int nextOrigin = totalArgs;

        foreach (var instr in instrs)
        {
            if (instr.OpCode.Code == Code.Newobj && instr.Operand is MethodReference ctorRef)
            {
                var ctorDef = ctorRef.Resolve();
                if (ctorDef == null) continue;
                var concreteDecl = ctx.Substitute(ctorRef.DeclaringType);
                if (IsCandidateStackClass(concreteDecl, ctorDef.DeclaringType))
                {
                    newobjOffsetToOrigin[instr.Offset] = nextOrigin;
                    originToNewobjOffset[nextOrigin] = instr.Offset;
                    nextOrigin++;
                }
            }
        }

        int totalOrigins = nextOrigin;
        var escaped = new bool[totalOrigins];
        var locals = new HashSet<int>[localCount];
        for (int i = 0; i < localCount; i++)
            locals[i] = new HashSet<int>();
        var addressTakenLocals = new bool[localCount];
        var newobjLocalTargets = new Dictionary<int, HashSet<int>>();
        var newobjUsedAsOwnCtorArg = new HashSet<int>();

        // 预先标记非 ARC 参数（不会持有引用对象），ARC 局部变量取地址标记在扫描时处理
        var paramIsTracked = new bool[totalArgs];
        for (int i = 0; i < totalArgs; i++)
        {
            if (def.HasThis && i == 0)
            {
                paramIsTracked[i] = !def.DeclaringType.IsValueType;
            }
            else
            {
                var pType = ctx.Substitute(def.Parameters[def.HasThis ? i - 1 : i].ParameterType);
                paramIsTracked[i] = TypeLayoutEngine.IsArcManaged(pType);
            }
        }

        var localIsArc = new bool[localCount];
        for (int i = 0; i < localCount; i++)
        {
            var vt = ctx.Substitute(body.Variables[i].VariableType);
            localIsArc[i] = TypeLayoutEngine.IsArcManaged(vt);
        }

        void MarkEscaped(HashSet<int> origins)
        {
            foreach (var o in origins)
                escaped[o] = true;
        }

        // 建立指令偏移 -> 索引映射
        var offsetToIndex = new Dictionary<int, int>(instrs.Count);
        for (int i = 0; i < instrs.Count; i++)
            offsetToIndex[instrs[i].Offset] = i;

        var handlers = body.HasExceptionHandlers ? body.ExceptionHandlers : null;

        // 前向工作表抽象解释（单调合并评估栈与流不敏感局部变量）
        var entryStacks = new Dictionary<int, List<HashSet<int>>>();
        var worklist = new Queue<int>();

        void EnqueueState(int offset, List<HashSet<int>> state)
        {
            if (!entryStacks.TryGetValue(offset, out var existing))
            {
                entryStacks[offset] = CloneStack(state);
                worklist.Enqueue(offset);
                return;
            }

            bool grew = false;
            int minLen = Math.Min(existing.Count, state.Count);
            for (int i = 0; i < minLen; i++)
            {
                foreach (var o in state[i])
                {
                    if (existing[i].Add(o))
                        grew = true;
                }
            }
            if (grew)
                worklist.Enqueue(offset);
        }

        if (instrs.Count > 0)
            EnqueueState(instrs[0].Offset, new List<HashSet<int>>());

        if (handlers != null)
        {
            foreach (var h in handlers)
            {
                if (h.HandlerStart == null) continue;
                if (h.HandlerType == ExceptionHandlerType.Catch)
                {
                    // catch 入口压入被捕获的异常对象（外部来源，空追踪集）
                    EnqueueState(h.HandlerStart.Offset, new List<HashSet<int>> { new HashSet<int>() });
                }
                else
                {
                    EnqueueState(h.HandlerStart.Offset, new List<HashSet<int>>());
                }
            }
        }

        // 流不敏感局部变量变化时可能需要重新传播到后续 ldloc
        bool localsGrew = true;
        int localPasses = 0;
        while (localsGrew && localPasses++ < 16)
        {
            localsGrew = false;
            if (localPasses > 1 && instrs.Count > 0)
            {
                // 局部变量集合增长后重新入队所有已访问基本块入口
                foreach (var off in entryStacks.Keys)
                    worklist.Enqueue(off);
            }

            while (worklist.Count > 0)
            {
                int off = worklist.Dequeue();
                if (!offsetToIndex.TryGetValue(off, out int idx)) continue;
                var instr = instrs[idx];
                var stack = CloneStack(entryStacks[off]);

                HashSet<int> Pop()
                {
                    if (stack.Count == 0) return new HashSet<int>();
                    var top = stack[^1];
                    stack.RemoveAt(stack.Count - 1);
                    return top;
                }

                void Push(HashSet<int> s) => stack.Add(s);
                void PushEmpty() => stack.Add(new HashSet<int>());

                var code = instr.OpCode.Code;
                switch (code)
                {
                    case Code.Nop:
                    case Code.Break:
                        break;

                    case Code.Ldnull:
                    case Code.Ldc_I4_M1:
                    case Code.Ldc_I4_0:
                    case Code.Ldc_I4_1:
                    case Code.Ldc_I4_2:
                    case Code.Ldc_I4_3:
                    case Code.Ldc_I4_4:
                    case Code.Ldc_I4_5:
                    case Code.Ldc_I4_6:
                    case Code.Ldc_I4_7:
                    case Code.Ldc_I4_8:
                    case Code.Ldc_I4_S:
                    case Code.Ldc_I4:
                    case Code.Ldc_I8:
                    case Code.Ldc_R4:
                    case Code.Ldc_R8:
                    case Code.Ldstr:
                    case Code.Ldftn:
                    case Code.Ldsfld:
                    case Code.Ldsflda:
                    case Code.Ldtoken:
                    case Code.Sizeof:
                        PushEmpty();
                        break;

                    case Code.Ldvirtftn:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Ldarg_0:
                    case Code.Ldarg_1:
                    case Code.Ldarg_2:
                    case Code.Ldarg_3:
                    case Code.Ldarg_S:
                    case Code.Ldarg:
                    {
                        int argIdx = GetArgIndex(instr, def);
                        if (argIdx >= 0 && argIdx < totalArgs && paramIsTracked[argIdx])
                            Push(new HashSet<int> { argIdx });
                        else
                            PushEmpty();
                        break;
                    }

                    case Code.Starg_S:
                    case Code.Starg:
                    {
                        var val = Pop();
                        MarkEscaped(val);
                        break;
                    }

                    case Code.Ldarga_S:
                    case Code.Ldarga:
                    {
                        int argIdx = GetArgIndex(instr, def);
                        if (argIdx >= 0 && argIdx < totalArgs && paramIsTracked[argIdx])
                            escaped[argIdx] = true;
                        PushEmpty();
                        break;
                    }

                    case Code.Ldloc_0:
                    case Code.Ldloc_1:
                    case Code.Ldloc_2:
                    case Code.Ldloc_3:
                    case Code.Ldloc_S:
                    case Code.Ldloc:
                    {
                        int locIdx = GetLocalIndex(instr);
                        if (locIdx >= 0 && locIdx < localCount)
                            Push(new HashSet<int>(locals[locIdx]));
                        else
                            PushEmpty();
                        break;
                    }

                    case Code.Stloc_0:
                    case Code.Stloc_1:
                    case Code.Stloc_2:
                    case Code.Stloc_3:
                    case Code.Stloc_S:
                    case Code.Stloc:
                    {
                        int locIdx = GetLocalIndex(instr);
                        var val = Pop();
                        if (locIdx >= 0 && locIdx < localCount)
                        {
                            if (addressTakenLocals[locIdx])
                                MarkEscaped(val);

                            foreach (var o in val)
                            {
                                if (locals[locIdx].Add(o))
                                    localsGrew = true;
                                if (o >= totalArgs)
                                {
                                    if (!newobjLocalTargets.TryGetValue(o, out var targets))
                                    {
                                        targets = new HashSet<int>();
                                        newobjLocalTargets[o] = targets;
                                    }
                                    targets.Add(locIdx);
                                }
                            }
                        }
                        break;
                    }

                    case Code.Ldloca_S:
                    case Code.Ldloca:
                    {
                        int locIdx = GetLocalIndex(instr);
                        if (locIdx >= 0 && locIdx < localCount && localIsArc[locIdx])
                        {
                            addressTakenLocals[locIdx] = true;
                            MarkEscaped(locals[locIdx]);
                        }
                        PushEmpty();
                        break;
                    }

                    case Code.Dup:
                    {
                        var top = stack.Count > 0 ? new HashSet<int>(stack[^1]) : new HashSet<int>();
                        Push(top);
                        break;
                    }

                    case Code.Pop:
                        Pop();
                        break;

                    case Code.Ldfld:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Ldflda:
                    {
                        var target = Pop();
                        MarkEscaped(target); // 取类字段地址（ref/fixed 指针）保守视为逃逸，避免悬空栈指针
                        PushEmpty();
                        break;
                    }

                    case Code.Stfld:
                    {
                        var val = Pop();
                        Pop(); // target 对象本身不因写入字段而逃逸
                        MarkEscaped(val);
                        break;
                    }

                    case Code.Stsfld:
                    {
                        var val = Pop();
                        MarkEscaped(val);
                        break;
                    }

                    case Code.Newarr:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Ldlen:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Ldelem_I1:
                    case Code.Ldelem_U1:
                    case Code.Ldelem_I2:
                    case Code.Ldelem_U2:
                    case Code.Ldelem_I4:
                    case Code.Ldelem_U4:
                    case Code.Ldelem_I8:
                    case Code.Ldelem_I:
                    case Code.Ldelem_R4:
                    case Code.Ldelem_R8:
                    case Code.Ldelem_Ref:
                    case Code.Ldelem_Any:
                    case Code.Ldelema:
                        Pop();
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Stelem_I1:
                    case Code.Stelem_I2:
                    case Code.Stelem_I4:
                    case Code.Stelem_I8:
                    case Code.Stelem_I:
                    case Code.Stelem_R4:
                    case Code.Stelem_R8:
                    case Code.Stelem_Ref:
                    case Code.Stelem_Any:
                    {
                        var val = Pop();
                        Pop();
                        Pop();
                        MarkEscaped(val);
                        break;
                    }

                    case Code.Ldind_I1:
                    case Code.Ldind_U1:
                    case Code.Ldind_I2:
                    case Code.Ldind_U2:
                    case Code.Ldind_I4:
                    case Code.Ldind_U4:
                    case Code.Ldind_I8:
                    case Code.Ldind_I:
                    case Code.Ldind_R4:
                    case Code.Ldind_R8:
                    case Code.Ldind_Ref:
                    case Code.Ldobj:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Stind_I1:
                    case Code.Stind_I2:
                    case Code.Stind_I4:
                    case Code.Stind_I8:
                    case Code.Stind_I:
                    case Code.Stind_R4:
                    case Code.Stind_R8:
                    case Code.Stind_Ref:
                    case Code.Stobj:
                    {
                        var val = Pop();
                        Pop();
                        MarkEscaped(val);
                        break;
                    }

                    case Code.Initobj:
                        Pop();
                        break;

                    case Code.Cpobj:
                        Pop();
                        Pop();
                        break;

                    case Code.Cpblk:
                    case Code.Initblk:
                        Pop();
                        Pop();
                        Pop();
                        break;

                    case Code.Localloc:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Calli:
                    {
                        var cs = (CallSite)instr.Operand;
                        Pop(); // function pointer
                        int csArgs = cs.Parameters.Count + (cs.HasThis ? 1 : 0);
                        for (int p = 0; p < csArgs; p++)
                            MarkEscaped(Pop());
                        if (!IsVoidType(cs.ReturnType))
                            PushEmpty();
                        break;
                    }

                    case Code.Castclass:
                    case Code.Isinst:
                    {
                        var val = Pop();
                        Push(val);
                        break;
                    }

                    case Code.Conv_I:
                    case Code.Conv_U:
                    case Code.Conv_I8:
                    case Code.Conv_U8:
                    case Code.Conv_I4:
                    case Code.Conv_U4:
                    case Code.Conv_I2:
                    case Code.Conv_U2:
                    case Code.Conv_I1:
                    case Code.Conv_U1:
                    case Code.Conv_R4:
                    case Code.Conv_R8:
                    case Code.Conv_R_Un:
                    case Code.Conv_Ovf_I4:
                    case Code.Conv_Ovf_U4:
                    case Code.Conv_Ovf_I8:
                    case Code.Conv_Ovf_U8:
                    {
                        var val = Pop();
                        MarkEscaped(val); // 若把对象指针强转为整数/IntPtr，保守视为逃逸
                        PushEmpty();
                        break;
                    }

                    case Code.Neg:
                    case Code.Not:
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Add:
                    case Code.Add_Ovf:
                    case Code.Add_Ovf_Un:
                    case Code.Sub:
                    case Code.Sub_Ovf:
                    case Code.Sub_Ovf_Un:
                    case Code.Mul:
                    case Code.Mul_Ovf:
                    case Code.Mul_Ovf_Un:
                    case Code.Div:
                    case Code.Div_Un:
                    case Code.Rem:
                    case Code.Rem_Un:
                    case Code.And:
                    case Code.Or:
                    case Code.Xor:
                    case Code.Shl:
                    case Code.Shr:
                    case Code.Shr_Un:
                    case Code.Ceq:
                    case Code.Cgt:
                    case Code.Cgt_Un:
                    case Code.Clt:
                    case Code.Clt_Un:
                        Pop();
                        Pop();
                        PushEmpty();
                        break;

                    case Code.Newobj:
                    {
                        var ctorRef = (MethodReference)instr.Operand;
                        var ctorDef = ctorRef.Resolve();
                        int pCount = ctorRef.Parameters.Count;
                        var argSets = new HashSet<int>[pCount];
                        for (int p = pCount - 1; p >= 0; p--)
                            argSets[p] = Pop();

                        if (ctorDef == null)
                        {
                            foreach (var a in argSets) MarkEscaped(a);
                            PushEmpty();
                            break;
                        }

                        var concreteDecl = ctx.Substitute(ctorRef.DeclaringType);
                        if (TypeLayoutEngine.IsDelegateType(ctorDef.DeclaringType))
                        {
                            foreach (var a in argSets) MarkEscaped(a);
                            PushEmpty();
                            break;
                        }

                        var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                        var specCtor = new SpecializedMethod(ctorDef, typeArgs, []);

                        if (newobjOffsetToOrigin.TryGetValue(instr.Offset, out int originId))
                        {
                            // 检查循环中是否把同一分配点的前一次实例传给了自身构造函数
                            for (int p = 0; p < pCount; p++)
                            {
                                if (argSets[p].Contains(originId))
                                    newobjUsedAsOwnCtorArg.Add(originId);
                            }

                            var allCallArgs = new HashSet<int>[pCount + 1];
                            allCallArgs[0] = new HashSet<int> { originId };
                            for (int p = 0; p < pCount; p++)
                                allCallArgs[p + 1] = argSets[p];

                            ApplyCalleeEscape(specCtor, isVirtual: false, allCallArgs, argEscapesMap, concreteClasses, virtualTargetCache, MarkEscaped);

                            // 若类型实现了 IDisposable，退出栈帧析构时会调用 Dispose(this)，需确认 Dispose 不让 this 逃逸
                            var specCtorType = new SpecializedType(ctorDef.DeclaringType, typeArgs);
                            if (InterfaceDispatchResolver.ImplementsInterface(specCtorType, "System.IDisposable", []))
                            {
                                var specDispose = InterfaceDispatchResolver.FindDisposeMethod(specCtorType);
                                if (specDispose != null)
                                {
                                    if (!argEscapesMap.TryGetValue(specDispose.Key, out var dispEsc) || dispEsc.Length == 0 || dispEsc[0])
                                        escaped[originId] = true;
                                }
                            }

                            Push(new HashSet<int> { originId });
                        }
                        else
                        {
                            // struct 构造函数或其他非候选类
                            var allCallArgs = new HashSet<int>[pCount + 1];
                            allCallArgs[0] = new HashSet<int>();
                            for (int p = 0; p < pCount; p++)
                                allCallArgs[p + 1] = argSets[p];

                            ApplyCalleeEscape(specCtor, isVirtual: false, allCallArgs, argEscapesMap, concreteClasses, virtualTargetCache, MarkEscaped);
                            PushEmpty();
                        }
                        break;
                    }

                    case Code.Call:
                    case Code.Callvirt:
                    {
                        var calleeRef = (MethodReference)instr.Operand;
                        var calleeDef = calleeRef.Resolve();
                        int calleeTotalArgs = (calleeRef.HasThis ? 1 : 0) + calleeRef.Parameters.Count;
                        var argSets = new HashSet<int>[calleeTotalArgs];
                        for (int p = calleeTotalArgs - 1; p >= 0; p--)
                            argSets[p] = Pop();

                        if (calleeDef == null)
                        {
                            foreach (var a in argSets) MarkEscaped(a);
                        }
                        else
                        {
                            var concreteDecl = ctx.Substitute(calleeRef.DeclaringType);
                            var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                            var methodArgs = calleeRef is GenericInstanceMethod gim
                                ? gim.GenericArguments.Select(a => ctx.Substitute(a)).ToArray()
                                : Array.Empty<TypeReference>();
                            var specCallee = new SpecializedMethod(calleeDef, typeArgs, methodArgs);

                            bool isVirtual = code == Code.Callvirt && calleeDef.IsVirtual && !calleeDef.IsFinal;
                            ApplyCalleeEscape(specCallee, isVirtual, argSets, argEscapesMap, concreteClasses, virtualTargetCache, MarkEscaped);
                        }

                        if (!IsVoidType(calleeRef.ReturnType))
                            PushEmpty();
                        break;
                    }

                    case Code.Ret:
                    {
                        if (!IsVoidType(def.ReturnType))
                        {
                            var retVal = Pop();
                            MarkEscaped(retVal);
                        }
                        continue; // 终结指令，不流向下一条
                    }

                    case Code.Throw:
                    {
                        var exVal = Pop();
                        MarkEscaped(exVal);
                        continue;
                    }

                    case Code.Rethrow:
                    case Code.Endfinally:
                        continue;

                    case Code.Br:
                    case Code.Br_S:
                        EnqueueState(((Instruction)instr.Operand).Offset, stack);
                        continue;

                    case Code.Leave:
                    case Code.Leave_S:
                        EnqueueState(((Instruction)instr.Operand).Offset, new List<HashSet<int>>());
                        continue;

                    case Code.Brtrue:
                    case Code.Brtrue_S:
                    case Code.Brfalse:
                    case Code.Brfalse_S:
                        Pop();
                        EnqueueState(((Instruction)instr.Operand).Offset, stack);
                        break;

                    case Code.Beq:
                    case Code.Beq_S:
                    case Code.Bne_Un:
                    case Code.Bne_Un_S:
                    case Code.Bge:
                    case Code.Bge_S:
                    case Code.Bge_Un:
                    case Code.Bge_Un_S:
                    case Code.Bgt:
                    case Code.Bgt_S:
                    case Code.Bgt_Un:
                    case Code.Bgt_Un_S:
                    case Code.Ble:
                    case Code.Ble_S:
                    case Code.Ble_Un:
                    case Code.Ble_Un_S:
                    case Code.Blt:
                    case Code.Blt_S:
                    case Code.Blt_Un:
                    case Code.Blt_Un_S:
                        Pop();
                        Pop();
                        EnqueueState(((Instruction)instr.Operand).Offset, stack);
                        break;

                    case Code.Switch:
                        Pop();
                        foreach (var target in (Instruction[])instr.Operand)
                            EnqueueState(target.Offset, stack);
                        break;

                    case Code.Constrained:
                    case Code.Readonly:
                    case Code.Volatile:
                    case Code.Unaligned:
                        break;

                    default:
                        // 未知指令保守标记当前评估栈所有追踪对象为逃逸
                        foreach (var slot in stack)
                            MarkEscaped(slot);
                        break;
                }

                // 顺序流向下一条指令
                if (idx + 1 < instrs.Count)
                    EnqueueState(instrs[idx + 1].Offset, stack);
            }
        }

        var paramEscapes = new bool[totalArgs];
        for (int i = 0; i < totalArgs; i++)
            paramEscapes[i] = escaped[i];

        var stackSites = new HashSet<int>();
        if (computeStackSites && newobjOffsetToOrigin.Count > 0)
        {
            var cfg = BuildCfg(instrs, handlers);
            foreach (var (ilOffset, originId) in newobjOffsetToOrigin)
            {
                if (escaped[originId])
                    continue;

                // 若该 newobj 位于循环中，验证循环重用安全性（避免多迭代同时存活别名）
                if (IsInCycle(ilOffset, cfg))
                {
                    if (newobjUsedAsOwnCtorArg.Contains(originId))
                        continue;

                    if (newobjLocalTargets.TryGetValue(originId, out var targetLocals) && targetLocals.Count > 1)
                        continue;

                    if (entryStacks.TryGetValue(ilOffset, out var stackAtNewobj))
                    {
                        bool liveOnEvalStack = stackAtNewobj.Any(slot => slot.Contains(originId));
                        if (liveOnEvalStack)
                            continue;
                    }
                }

                stackSites.Add(ilOffset);
            }
        }

        return new MethodEscapeInfo(paramEscapes, stackSites);
    }

    private static bool IsVoidType(TypeReference tr)
    {
        while (tr is RequiredModifierType or OptionalModifierType)
            tr = ((TypeSpecification)tr).ElementType;
        return tr.MetadataType == MetadataType.Void;
    }

    private static bool IsCandidateStackClass(TypeReference concreteType, TypeDefinition declDef)
    {
        if (concreteType.IsValueType || concreteType.IsArray || concreteType.IsByReference || concreteType.IsPointer)
            return false;
        if (TypeLayoutEngine.IsDelegateType(declDef))
            return false;
        // 排除 String / WeakReference<T>（WeakReference 内部涉及弱引用指针，String 由运行时分配）
        if (declDef.FullName is "System.String" or "System.WeakReference`1" or "System.WeakReference")
            return false;
        return true;
    }

    private static void ApplyCalleeEscape(
        SpecializedMethod specCallee,
        bool isVirtual,
        HashSet<int>[] argSets,
        Dictionary<string, bool[]> argEscapesMap,
        List<TypeLayoutInfo> concreteClasses,
        Dictionary<string, List<SpecializedMethod>> virtualTargetCache,
        Action<HashSet<int>> markEscaped)
    {
        if (!isVirtual)
        {
            if (argEscapesMap.TryGetValue(specCallee.Key, out var calleeEscapes))
            {
                int len = Math.Min(argSets.Length, calleeEscapes.Length);
                for (int i = 0; i < len; i++)
                {
                    if (calleeEscapes[i])
                        markEscaped(argSets[i]);
                }
            }
            else
            {
                // 外部 P/Invoke、运行时内建或未纳入托管分析的方法：保守标记所有参数逃逸
                foreach (var a in argSets)
                    markEscaped(a);
            }
            return;
        }

        // 虚调用 / 接口调用 / abstract 虚方法：按需查询并缓存闭世界所有可能实现
        if (!virtualTargetCache.TryGetValue(specCallee.Key, out var targets))
        {
            targets = ResolveVirtualTargets(specCallee, concreteClasses);
            virtualTargetCache[specCallee.Key] = targets;
        }

        if (targets.Count == 0)
        {
            foreach (var a in argSets)
                markEscaped(a);
            return;
        }

        foreach (var target in targets)
        {
            if (!argEscapesMap.TryGetValue(target.Key, out var targetEscapes))
            {
                foreach (var a in argSets)
                    markEscaped(a);
                return;
            }
            int len = Math.Min(argSets.Length, targetEscapes.Length);
            for (int i = 0; i < len; i++)
            {
                if (targetEscapes[i])
                    markEscaped(argSets[i]);
            }
        }
    }

    private static List<SpecializedMethod> ResolveVirtualTargets(
        SpecializedMethod specCallee,
        List<TypeLayoutInfo> concreteClasses)
    {
        var targets = new List<SpecializedMethod>();
        var def = specCallee.Definition;
        var declDef = def.DeclaringType;
        var declFullName = declDef.FullName;
        var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(def, specCallee.Context);
        bool isIface = declDef.IsInterface;

        foreach (var layout in concreteClasses)
        {
            if (isIface)
            {
                if (!InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, declFullName, specCallee.TypeArgs))
                    continue;
                var impl = InterfaceDispatchResolver.FindInterfaceImpl(
                    layout.SpecType, declFullName, specCallee.TypeArgs, specCallee.MethodArgs,
                    sigKey, def.Name, def.Parameters.Count, layout);
                if (impl != null && impl.Definition.HasBody)
                    targets.Add(impl);
            }
            else
            {
                if (!IsDerivedFromOrSame(layout.Type, declFullName))
                    continue;
                if (layout.VTableSlotLookup.TryGetValue(sigKey, out int slotIdx))
                    targets.Add(layout.VTableSlots[slotIdx].Implementation);
            }
        }

        return targets;
    }

    private static bool IsDerivedFromOrSame(TypeDefinition type, string baseFullName)
    {
        var cur = type;
        while (cur != null)
        {
            if (cur.FullName == baseFullName)
                return true;
            cur = cur.BaseType?.Resolve();
        }
        return false;
    }

    private static Dictionary<int, List<int>> BuildCfg(
        Mono.Collections.Generic.Collection<Instruction> instrs,
        Mono.Collections.Generic.Collection<ExceptionHandler>? handlers)
    {
        var cfg = new Dictionary<int, List<int>>(instrs.Count);
        for (int i = 0; i < instrs.Count; i++)
        {
            var instr = instrs[i];
            var nexts = new List<int>(2);
            var code = instr.OpCode.Code;

            switch (code)
            {
                case Code.Ret:
                case Code.Throw:
                case Code.Rethrow:
                case Code.Endfinally:
                    break;

                case Code.Br:
                case Code.Br_S:
                case Code.Leave:
                case Code.Leave_S:
                    nexts.Add(((Instruction)instr.Operand).Offset);
                    break;

                case Code.Switch:
                    foreach (var t in (Instruction[])instr.Operand)
                        nexts.Add(t.Offset);
                    if (i + 1 < instrs.Count)
                        nexts.Add(instrs[i + 1].Offset);
                    break;

                default:
                    if (instr.Operand is Instruction target)
                        nexts.Add(target.Offset);
                    if (i + 1 < instrs.Count)
                        nexts.Add(instrs[i + 1].Offset);
                    break;
            }

            cfg[instr.Offset] = nexts;
        }

        if (handlers != null)
        {
            foreach (var h in handlers)
            {
                if (h.TryStart == null || h.TryEnd == null || h.HandlerStart == null) continue;
                foreach (var instr in instrs)
                {
                    if (instr.Offset >= h.TryStart.Offset && instr.Offset < h.TryEnd.Offset)
                        cfg[instr.Offset].Add(h.HandlerStart.Offset);
                }
            }
        }

        return cfg;
    }

    private static bool IsInCycle(int startOffset, Dictionary<int, List<int>> cfg)
    {
        if (!cfg.TryGetValue(startOffset, out var initialNexts))
            return false;

        var visited = new HashSet<int>();
        var q = new Queue<int>();
        foreach (var n in initialNexts)
        {
            if (n == startOffset) return true;
            if (visited.Add(n)) q.Enqueue(n);
        }

        while (q.Count > 0)
        {
            int cur = q.Dequeue();
            if (!cfg.TryGetValue(cur, out var nexts)) continue;
            foreach (var n in nexts)
            {
                if (n == startOffset) return true;
                if (visited.Add(n)) q.Enqueue(n);
            }
        }
        return false;
    }

    private static List<HashSet<int>> CloneStack(List<HashSet<int>> stack)
    {
        var copy = new List<HashSet<int>>(stack.Count);
        foreach (var s in stack)
            copy.Add(new HashSet<int>(s));
        return copy;
    }

    private static int GetArgIndex(Instruction instr, MethodDefinition def)
    {
        int raw = instr.OpCode.Code switch
        {
            Code.Ldarg_0 => 0,
            Code.Ldarg_1 => 1,
            Code.Ldarg_2 => 2,
            Code.Ldarg_3 => 3,
            _ => instr.Operand is ParameterDefinition pd
                ? (def.HasThis ? pd.Index + 1 : pd.Index)
                : -1
        };
        return raw;
    }

    private static int GetLocalIndex(Instruction instr) => instr.OpCode.Code switch
    {
        Code.Ldloc_0 or Code.Stloc_0 => 0,
        Code.Ldloc_1 or Code.Stloc_1 => 1,
        Code.Ldloc_2 or Code.Stloc_2 => 2,
        Code.Ldloc_3 or Code.Stloc_3 => 3,
        _ => instr.Operand is VariableDefinition vd ? vd.Index : -1
    };
}
