using ILLVM.Compiler.Toolchain;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 编译期特性开关与目标平台常量折叠评估器：
/// 1. 识别 <c>[FeatureSwitchDefinition("...")]</c> 静态属性 getter 与 <c>System.OperatingSystem.Is*()</c>；
/// 2. 在 <see cref="ReachabilityAnalyzer"/> 与 <see cref="CodeGen.MethodCompiler"/> 间共享同一套
///    基于 CFG 常量传播的死分支剪枝结果，确保被裁剪分支内的类型、方法与 P/Invoke 既不入队也不发射 IR。
/// </summary>
public sealed class FeatureSwitchEvaluator
{
    public IReadOnlyDictionary<string, bool> Switches { get; }
    public TargetPlatform Target { get; }

    private readonly Dictionary<string, bool?> _methodFoldCache = new(StringComparer.Ordinal);
    private readonly HashSet<string> _evaluatingMethods = new(StringComparer.Ordinal);

    public FeatureSwitchEvaluator(IReadOnlyDictionary<string, bool>? switches, TargetPlatform? target = null)
    {
        Switches = switches ?? new Dictionary<string, bool>(StringComparer.Ordinal);
        Target = target ?? TargetPlatform.Default;
    }

    /// <summary>
    /// 判断静态无参 bool 方法在当前编译配置与目标平台下是否可折叠为编译期常量。
    /// </summary>
    public bool? TryEvaluateConstantBoolCall(MethodDefinition method)
    {
        if (!method.IsStatic || method.Parameters.Count != 0 || method.HasGenericParameters ||
            method.ReturnType.MetadataType != MetadataType.Boolean)
            return null;

        var key = method.FullName;
        if (_methodFoldCache.TryGetValue(key, out var cached))
            return cached;

        bool? result = EvaluateUncached(method);
        _methodFoldCache[key] = result;
        return result;
    }

    private bool? EvaluateUncached(MethodDefinition method)
    {
        // 1. 目标平台常量折叠：System.OperatingSystem.Is*()
        if (method.DeclaringType.FullName == "System.OperatingSystem")
        {
            return method.Name switch
            {
                "IsWindows" => Target.IsWindows,
                "IsLinux" => Target.IsLinux,
                "IsMacOS" => Target.IsMacOs,
                "IsFreeBSD" or "IsAndroid" or "IsIOS" or "IsMacCatalyst"
                    or "IsTvOS" or "IsWatchOS" or "IsBrowser" or "IsWasi" => false,
                _ => null
            };
        }

        if (Switches.Count == 0)
            return null;

        // 2. [FeatureSwitchDefinitionAttribute("SwitchName")]（可标注在属性或 getter 方法上）
        string? switchName = TryGetFeatureSwitchName(method);
        if (switchName == null && (method.IsGetter || method.Name.StartsWith("get_", StringComparison.Ordinal)))
        {
            foreach (var prop in method.DeclaringType.Properties)
            {
                if (prop.GetMethod == method)
                {
                    switchName = TryGetFeatureSwitchName(prop);
                    break;
                }
            }
        }

        if (!string.IsNullOrEmpty(switchName) && Switches.TryGetValue(switchName, out bool val))
            return val;

        // 3. 传递式无副作用包装 getter 折叠（如 static bool UseHeadless => IsHeadlessEnabled && ...）
        if (method.HasBody && !method.Body.HasExceptionHandlers &&
            method.Body.Instructions.Count is > 0 and <= 32 &&
            _evaluatingMethods.Add(method.FullName))
        {
            try
            {
                return TryEvaluatePureWrapper(method);
            }
            finally
            {
                _evaluatingMethods.Remove(method.FullName);
            }
        }

        return null;
    }

    private bool? TryEvaluatePureWrapper(MethodDefinition method)
    {
        var instructions = method.Body.Instructions;
        int localCount = method.Body.Variables.Count;
        var mergeTargets = new HashSet<int>();
        for (int i = 0; i < instructions.Count; i++)
        {
            var op = instructions[i].Operand;
            if (op is Instruction t) mergeTargets.Add(t.Offset);
            else if (op is Instruction[] ts) foreach (var x in ts) mergeTargets.Add(x.Offset);
        }

        var inStacks = new Dictionary<int, List<int?>>();
        var inLocals = new Dictionary<int, int?[]>();
        var queue = new Queue<Instruction>();
        bool usedFoldedCall = false;
        int? commonRet = null;
        bool hasRet = false;

        void Enqueue(Instruction? target, List<int?> stack, int?[] locals, bool clearLocals)
        {
            if (target == null) return;
            int off = target.Offset;
            bool isMerge = clearLocals || mergeTargets.Contains(off);
            var nextLocals = isMerge ? new int?[localCount] : (int?[])locals.Clone();
            if (!inStacks.TryGetValue(off, out var existingStack))
            {
                inStacks[off] = new List<int?>(stack);
                inLocals[off] = nextLocals;
                queue.Enqueue(target);
                return;
            }
            bool changed = false;
            if (existingStack.Count != stack.Count)
            {
                for (int i = 0; i < existingStack.Count; i++)
                    if (existingStack[i].HasValue) { existingStack[i] = null; changed = true; }
            }
            else
            {
                for (int i = 0; i < existingStack.Count; i++)
                    if (existingStack[i] != stack[i] && existingStack[i].HasValue) { existingStack[i] = null; changed = true; }
            }
            var existingLocals = inLocals[off];
            for (int i = 0; i < localCount; i++)
                if (existingLocals[i].HasValue && existingLocals[i] != nextLocals[i]) { existingLocals[i] = null; changed = true; }
            if (changed) queue.Enqueue(target);
        }

        Enqueue(instructions[0], new List<int?>(), new int?[localCount], clearLocals: true);

        while (queue.Count > 0)
        {
            var instr = queue.Dequeue();
            var stack = new List<int?>(inStacks[instr.Offset]);
            var locals = (int?[])inLocals[instr.Offset].Clone();

            int? Pop()
            {
                if (stack.Count == 0) return null;
                var v = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                return v;
            }

            switch (instr.OpCode.Code)
            {
                case Code.Nop: break;
                case Code.Ldc_I4_M1: stack.Add(-1); break;
                case Code.Ldc_I4_0: stack.Add(0); break;
                case Code.Ldc_I4_1: stack.Add(1); break;
                case Code.Ldc_I4_2: stack.Add(2); break;
                case Code.Ldc_I4_3: stack.Add(3); break;
                case Code.Ldc_I4_4: stack.Add(4); break;
                case Code.Ldc_I4_5: stack.Add(5); break;
                case Code.Ldc_I4_6: stack.Add(6); break;
                case Code.Ldc_I4_7: stack.Add(7); break;
                case Code.Ldc_I4_8: stack.Add(8); break;
                case Code.Ldc_I4_S: stack.Add((sbyte)instr.Operand); break;
                case Code.Ldc_I4: stack.Add((int)instr.Operand); break;
                case Code.Dup: stack.Add(stack.Count > 0 ? stack[^1] : null); break;
                case Code.Pop: Pop(); break;
                case Code.Stloc_0: if (0 < localCount) locals[0] = Pop(); else Pop(); break;
                case Code.Stloc_1: if (1 < localCount) locals[1] = Pop(); else Pop(); break;
                case Code.Stloc_2: if (2 < localCount) locals[2] = Pop(); else Pop(); break;
                case Code.Stloc_3: if (3 < localCount) locals[3] = Pop(); else Pop(); break;
                case Code.Stloc_S:
                case Code.Stloc:
                {
                    int idx = instr.Operand is VariableDefinition vd ? vd.Index : Convert.ToInt32(instr.Operand);
                    var v = Pop();
                    if (idx >= 0 && idx < localCount) locals[idx] = v;
                    break;
                }
                case Code.Ldloc_0: stack.Add(0 < localCount ? locals[0] : null); break;
                case Code.Ldloc_1: stack.Add(1 < localCount ? locals[1] : null); break;
                case Code.Ldloc_2: stack.Add(2 < localCount ? locals[2] : null); break;
                case Code.Ldloc_3: stack.Add(3 < localCount ? locals[3] : null); break;
                case Code.Ldloc_S:
                case Code.Ldloc:
                {
                    int idx = instr.Operand is VariableDefinition vd ? vd.Index : Convert.ToInt32(instr.Operand);
                    stack.Add(idx >= 0 && idx < localCount ? locals[idx] : null);
                    break;
                }
                case Code.Ceq:
                {
                    var b = Pop(); var a = Pop();
                    stack.Add(a.HasValue && b.HasValue ? (a.Value == b.Value ? 1 : 0) : null);
                    break;
                }
                case Code.Call:
                case Code.Callvirt:
                {
                    if (instr.Operand is not MethodReference mr) return null;
                    var resolved = mr.Resolve();
                    if (resolved == null || TryEvaluateConstantBoolCall(resolved) is not bool folded)
                        return null; // 可达路径存在未折叠调用，可能含副作用或运行时状态
                    int pops = mr.Parameters.Count + (mr.HasThis ? 1 : 0);
                    for (int p = 0; p < pops; p++) Pop();
                    usedFoldedCall = true;
                    stack.Add(folded ? 1 : 0);
                    break;
                }
                case Code.Brtrue:
                case Code.Brtrue_S:
                {
                    var v = Pop();
                    var target = (Instruction)instr.Operand;
                    if (!v.HasValue) return null;
                    Enqueue(v.Value != 0 ? target : instr.Next, stack, locals, clearLocals: false);
                    continue;
                }
                case Code.Brfalse:
                case Code.Brfalse_S:
                {
                    var v = Pop();
                    var target = (Instruction)instr.Operand;
                    if (!v.HasValue) return null;
                    Enqueue(v.Value == 0 ? target : instr.Next, stack, locals, clearLocals: false);
                    continue;
                }
                case Code.Br:
                case Code.Br_S:
                    Enqueue((Instruction)instr.Operand, stack, locals, clearLocals: false);
                    continue;
                case Code.Ret:
                {
                    var v = Pop();
                    if (!v.HasValue) return null;
                    int norm = v.Value != 0 ? 1 : 0;
                    if (!hasRet) { commonRet = norm; hasRet = true; }
                    else if (commonRet != norm) return null;
                    continue;
                }
                default:
                    return null; // 任何其他指令保守放弃折叠
            }

            Enqueue(instr.Next, stack, locals, clearLocals: false);
        }

        return usedFoldedCall && hasRet && commonRet.HasValue ? commonRet.Value != 0 : null;
    }

    private static string? TryGetFeatureSwitchName(ICustomAttributeProvider provider)
    {
        if (!provider.HasCustomAttributes)
            return null;

        foreach (var attr in provider.CustomAttributes)
        {
            if (attr.AttributeType.Name == "FeatureSwitchDefinitionAttribute" &&
                attr.ConstructorArguments.Count > 0 &&
                attr.ConstructorArguments[0].Value is string name &&
                !string.IsNullOrEmpty(name))
            {
                return name;
            }
        }
        return null;
    }

    /// <summary>
    /// 计算方法体中在常量开关/平台折叠后仍然可达的 IL 指令偏移集合。
    /// 若方法体内不包含任何可折叠调用，返回 <c>null</c>（表示快速路径：所有指令均可达）。
    /// </summary>
    public HashSet<int>? ComputeReachableOffsets(MethodDefinition method)
    {
        if (!method.HasBody || method.Body.Instructions.Count == 0)
            return null;

        var instructions = method.Body.Instructions;
        bool hasFoldableCall = false;
        for (int i = 0; i < instructions.Count; i++)
        {
            var instr = instructions[i];
            if (instr.OpCode.Code is Code.Call or Code.Callvirt &&
                instr.Operand is MethodReference mr)
            {
                var resolved = mr.Resolve();
                if (resolved != null && TryEvaluateConstantBoolCall(resolved).HasValue)
                {
                    hasFoldableCall = true;
                    break;
                }
            }
        }

        if (!hasFoldableCall)
            return null;

        // 收集分支/异常处理器目标，用于在这些合流点保守清空局部常量（避免循环/汇合误折叠）
        var mergeTargets = new HashSet<int>();
        for (int i = 0; i < instructions.Count; i++)
        {
            var op = instructions[i].Operand;
            if (op is Instruction target)
                mergeTargets.Add(target.Offset);
            else if (op is Instruction[] targets)
                foreach (var t in targets) mergeTargets.Add(t.Offset);
        }

        var handlers = method.Body.HasExceptionHandlers ? method.Body.ExceptionHandlers : null;
        if (handlers != null)
        {
            foreach (var eh in handlers)
            {
                if (eh.HandlerStart != null) mergeTargets.Add(eh.HandlerStart.Offset);
                if (eh.FilterStart != null) mergeTargets.Add(eh.FilterStart.Offset);
            }
        }

        int localCount = method.Body.Variables.Count;
        var inStacks = new Dictionary<int, List<int?>>();
        var inLocals = new Dictionary<int, int?[]>();
        var reachable = new HashSet<int>();
        var activatedHandlers = new HashSet<int>();
        var queue = new Queue<Instruction>();

        void Enqueue(Instruction? target, List<int?> stack, int?[] locals, bool clearLocals)
        {
            if (target == null) return;
            int off = target.Offset;
            bool isMerge = clearLocals || mergeTargets.Contains(off);
            var nextLocals = isMerge ? new int?[localCount] : (int?[])locals.Clone();

            if (!inStacks.TryGetValue(off, out var existingStack))
            {
                reachable.Add(off);
                inStacks[off] = new List<int?>(stack);
                inLocals[off] = nextLocals;
                queue.Enqueue(target);
                return;
            }

            bool changed = false;
            int minLen = Math.Min(existingStack.Count, stack.Count);
            if (existingStack.Count != stack.Count)
            {
                // 保守退化为全未知
                for (int i = 0; i < existingStack.Count; i++)
                {
                    if (existingStack[i].HasValue)
                    {
                        existingStack[i] = null;
                        changed = true;
                    }
                }
            }
            else
            {
                for (int i = 0; i < minLen; i++)
                {
                    if (existingStack[i] != stack[i] && existingStack[i].HasValue)
                    {
                        existingStack[i] = null;
                        changed = true;
                    }
                }
            }

            var existingLocals = inLocals[off];
            for (int i = 0; i < localCount; i++)
            {
                if (existingLocals[i].HasValue && existingLocals[i] != nextLocals[i])
                {
                    existingLocals[i] = null;
                    changed = true;
                }
            }

            if (changed)
                queue.Enqueue(target);
        }

        Enqueue(instructions[0], new List<int?>(), new int?[localCount], clearLocals: true);

        bool progress;
        do
        {
            progress = false;
            while (queue.Count > 0)
            {
                var instr = queue.Dequeue();
                var stack = new List<int?>(inStacks[instr.Offset]);
                var locals = (int?[])inLocals[instr.Offset].Clone();

                int? Pop()
                {
                    if (stack.Count == 0) return null;
                    var v = stack[^1];
                    stack.RemoveAt(stack.Count - 1);
                    return v;
                }

                void Push(int? v) => stack.Add(v);

                switch (instr.OpCode.Code)
                {
                    case Code.Ldc_I4_M1: Push(-1); break;
                    case Code.Ldc_I4_0: Push(0); break;
                    case Code.Ldc_I4_1: Push(1); break;
                    case Code.Ldc_I4_2: Push(2); break;
                    case Code.Ldc_I4_3: Push(3); break;
                    case Code.Ldc_I4_4: Push(4); break;
                    case Code.Ldc_I4_5: Push(5); break;
                    case Code.Ldc_I4_6: Push(6); break;
                    case Code.Ldc_I4_7: Push(7); break;
                    case Code.Ldc_I4_8: Push(8); break;
                    case Code.Ldc_I4_S: Push((sbyte)instr.Operand); break;
                    case Code.Ldc_I4: Push((int)instr.Operand); break;

                    case Code.Dup:
                        Push(stack.Count > 0 ? stack[^1] : null);
                        break;
                    case Code.Pop:
                        Pop();
                        break;

                    case Code.Stloc_0: if (0 < localCount) locals[0] = Pop(); else Pop(); break;
                    case Code.Stloc_1: if (1 < localCount) locals[1] = Pop(); else Pop(); break;
                    case Code.Stloc_2: if (2 < localCount) locals[2] = Pop(); else Pop(); break;
                    case Code.Stloc_3: if (3 < localCount) locals[3] = Pop(); else Pop(); break;
                    case Code.Stloc_S:
                    case Code.Stloc:
                    {
                        int idx = instr.Operand is VariableDefinition vd ? vd.Index : Convert.ToInt32(instr.Operand);
                        var v = Pop();
                        if (idx >= 0 && idx < localCount) locals[idx] = v;
                        break;
                    }

                    case Code.Ldloc_0: Push(0 < localCount ? locals[0] : null); break;
                    case Code.Ldloc_1: Push(1 < localCount ? locals[1] : null); break;
                    case Code.Ldloc_2: Push(2 < localCount ? locals[2] : null); break;
                    case Code.Ldloc_3: Push(3 < localCount ? locals[3] : null); break;
                    case Code.Ldloc_S:
                    case Code.Ldloc:
                    {
                        int idx = instr.Operand is VariableDefinition vd ? vd.Index : Convert.ToInt32(instr.Operand);
                        Push(idx >= 0 && idx < localCount ? locals[idx] : null);
                        break;
                    }

                    case Code.Ldloca:
                    case Code.Ldloca_S:
                    {
                        int idx = instr.Operand is VariableDefinition vd ? vd.Index : Convert.ToInt32(instr.Operand);
                        if (idx >= 0 && idx < localCount) locals[idx] = null;
                        Push(null);
                        break;
                    }

                    case Code.Ceq:
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(a.HasValue && b.HasValue ? (a.Value == b.Value ? 1 : 0) : null);
                        break;
                    }
                    case Code.Cgt:
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(a.HasValue && b.HasValue ? (a.Value > b.Value ? 1 : 0) : null);
                        break;
                    }
                    case Code.Cgt_Un:
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(a.HasValue && b.HasValue ? ((uint)a.Value > (uint)b.Value ? 1 : 0) : null);
                        break;
                    }
                    case Code.Clt:
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(a.HasValue && b.HasValue ? (a.Value < b.Value ? 1 : 0) : null);
                        break;
                    }
                    case Code.Clt_Un:
                    {
                        var b = Pop();
                        var a = Pop();
                        Push(a.HasValue && b.HasValue ? ((uint)a.Value < (uint)b.Value ? 1 : 0) : null);
                        break;
                    }

                    case Code.Call:
                    case Code.Callvirt:
                    {
                        var mr = (MethodReference)instr.Operand;
                        int popCount = mr.Parameters.Count + (mr.HasThis ? 1 : 0);
                        for (int p = 0; p < popCount; p++) Pop();
                        var resolved = mr.Resolve();
                        if (resolved != null && TryEvaluateConstantBoolCall(resolved) is bool constBool)
                            Push(constBool ? 1 : 0);
                        else if (mr.ReturnType.MetadataType != MetadataType.Void)
                            Push(null);
                        break;
                    }

                    case Code.Brtrue:
                    case Code.Brtrue_S:
                    {
                        var v = Pop();
                        var target = (Instruction)instr.Operand;
                        if (v.HasValue)
                        {
                            if (v.Value != 0)
                                Enqueue(target, stack, locals, clearLocals: false);
                            else
                                Enqueue(instr.Next, stack, locals, clearLocals: false);
                        }
                        else
                        {
                            Enqueue(target, stack, locals, clearLocals: false);
                            Enqueue(instr.Next, stack, locals, clearLocals: false);
                        }
                        continue;
                    }

                    case Code.Brfalse:
                    case Code.Brfalse_S:
                    {
                        var v = Pop();
                        var target = (Instruction)instr.Operand;
                        if (v.HasValue)
                        {
                            if (v.Value == 0)
                                Enqueue(target, stack, locals, clearLocals: false);
                            else
                                Enqueue(instr.Next, stack, locals, clearLocals: false);
                        }
                        else
                        {
                            Enqueue(target, stack, locals, clearLocals: false);
                            Enqueue(instr.Next, stack, locals, clearLocals: false);
                        }
                        continue;
                    }

                    case Code.Beq:
                    case Code.Beq_S:
                    case Code.Bne_Un:
                    case Code.Bne_Un_S:
                    case Code.Blt:
                    case Code.Blt_S:
                    case Code.Blt_Un:
                    case Code.Blt_Un_S:
                    case Code.Ble:
                    case Code.Ble_S:
                    case Code.Ble_Un:
                    case Code.Ble_Un_S:
                    case Code.Bgt:
                    case Code.Bgt_S:
                    case Code.Bgt_Un:
                    case Code.Bgt_Un_S:
                    case Code.Bge:
                    case Code.Bge_S:
                    case Code.Bge_Un:
                    case Code.Bge_Un_S:
                    {
                        var b = Pop();
                        var a = Pop();
                        var target = (Instruction)instr.Operand;
                        if (a.HasValue && b.HasValue)
                        {
                            bool take = instr.OpCode.Code switch
                            {
                                Code.Beq or Code.Beq_S => a.Value == b.Value,
                                Code.Bne_Un or Code.Bne_Un_S => a.Value != b.Value,
                                Code.Blt or Code.Blt_S => a.Value < b.Value,
                                Code.Blt_Un or Code.Blt_Un_S => (uint)a.Value < (uint)b.Value,
                                Code.Ble or Code.Ble_S => a.Value <= b.Value,
                                Code.Ble_Un or Code.Ble_Un_S => (uint)a.Value <= (uint)b.Value,
                                Code.Bgt or Code.Bgt_S => a.Value > b.Value,
                                Code.Bgt_Un or Code.Bgt_Un_S => (uint)a.Value > (uint)b.Value,
                                Code.Bge or Code.Bge_S => a.Value >= b.Value,
                                Code.Bge_Un or Code.Bge_Un_S => (uint)a.Value >= (uint)b.Value,
                                _ => false
                            };
                            Enqueue(take ? target : instr.Next, stack, locals, clearLocals: false);
                        }
                        else
                        {
                            Enqueue(target, stack, locals, clearLocals: false);
                            Enqueue(instr.Next, stack, locals, clearLocals: false);
                        }
                        continue;
                    }

                    case Code.Br:
                    case Code.Br_S:
                    case Code.Leave:
                    case Code.Leave_S:
                    {
                        if (instr.OpCode.Code is Code.Leave or Code.Leave_S)
                            stack.Clear();
                        Enqueue((Instruction)instr.Operand, stack, locals, clearLocals: false);
                        continue;
                    }

                    case Code.Switch:
                    {
                        Pop();
                        foreach (var st in (Instruction[])instr.Operand)
                            Enqueue(st, stack, locals, clearLocals: false);
                        Enqueue(instr.Next, stack, locals, clearLocals: false);
                        continue;
                    }

                    case Code.Ret:
                    case Code.Throw:
                    case Code.Rethrow:
                    case Code.Endfinally:
                    case Code.Endfilter:
                        continue;

                    default:
                        ApplyGenericStackEffect(instr, stack);
                        break;
                }

                Enqueue(instr.Next, stack, locals, clearLocals: false);
            }

            // 仅当 try 块内存在可达指令时，才激活对应的 catch / filter / finally / fault 处理器
            if (handlers != null)
            {
                for (int h = 0; h < handlers.Count; h++)
                {
                    if (activatedHandlers.Contains(h)) continue;
                    var eh = handlers[h];
                    int tryStart = eh.TryStart.Offset;
                    int tryEnd = eh.TryEnd?.Offset ?? int.MaxValue;
                    bool tryReachable = false;
                    for (int i = 0; i < instructions.Count; i++)
                    {
                        int off = instructions[i].Offset;
                        if (off >= tryStart && off < tryEnd && reachable.Contains(off))
                        {
                            tryReachable = true;
                            break;
                        }
                    }

                    if (!tryReachable) continue;
                    activatedHandlers.Add(h);
                    progress = true;

                    if (eh.HandlerType == ExceptionHandlerType.Catch)
                    {
                        Enqueue(eh.HandlerStart, [null], new int?[localCount], clearLocals: true);
                    }
                    else if (eh.HandlerType == ExceptionHandlerType.Filter)
                    {
                        if (eh.FilterStart != null)
                            Enqueue(eh.FilterStart, [null], new int?[localCount], clearLocals: true);
                        Enqueue(eh.HandlerStart, [null], new int?[localCount], clearLocals: true);
                    }
                    else if (eh.HandlerType is ExceptionHandlerType.Finally or ExceptionHandlerType.Fault)
                    {
                        Enqueue(eh.HandlerStart, [], new int?[localCount], clearLocals: true);
                    }
                }
            }
        } while (progress);

        return reachable;
    }

    private static void ApplyGenericStackEffect(Instruction instr, List<int?> stack)
    {
        void PopN(int n)
        {
            for (int i = 0; i < n && stack.Count > 0; i++)
                stack.RemoveAt(stack.Count - 1);
        }

        switch (instr.OpCode.StackBehaviourPop)
        {
            case StackBehaviour.Pop0: break;
            case StackBehaviour.Pop1:
            case StackBehaviour.Popi:
            case StackBehaviour.Popref:
                PopN(1); break;
            case StackBehaviour.Pop1_pop1:
            case StackBehaviour.Popi_pop1:
            case StackBehaviour.Popi_popi:
            case StackBehaviour.Popi_popi8:
            case StackBehaviour.Popi_popr4:
            case StackBehaviour.Popi_popr8:
            case StackBehaviour.Popref_pop1:
            case StackBehaviour.Popref_popi:
                PopN(2); break;
            case StackBehaviour.Popi_popi_popi:
            case StackBehaviour.Popref_popi_popi:
            case StackBehaviour.Popref_popi_popi8:
            case StackBehaviour.Popref_popi_popr4:
            case StackBehaviour.Popref_popi_popr8:
            case StackBehaviour.Popref_popi_popref:
                PopN(3); break;
            case StackBehaviour.PopAll:
                stack.Clear(); break;
            case StackBehaviour.Varpop:
                if (instr.Operand is MethodReference mr)
                {
                    int pops = mr.Parameters.Count;
                    if (instr.OpCode.Code != Code.Newobj && mr.HasThis) pops++;
                    PopN(pops);
                }
                else if (instr.Operand is CallSite cs)
                {
                    PopN(cs.Parameters.Count + 1);
                }
                break;
        }

        switch (instr.OpCode.StackBehaviourPush)
        {
            case StackBehaviour.Push0: break;
            case StackBehaviour.Push1:
            case StackBehaviour.Pushi:
            case StackBehaviour.Pushi8:
            case StackBehaviour.Pushr4:
            case StackBehaviour.Pushr8:
            case StackBehaviour.Pushref:
                stack.Add(null); break;
            case StackBehaviour.Push1_push1:
                stack.Add(null); stack.Add(null); break;
            case StackBehaviour.Varpush:
                if (instr.Operand is MethodReference mr && mr.ReturnType.MetadataType != MetadataType.Void)
                    stack.Add(null);
                else if (instr.Operand is CallSite cs && cs.ReturnType.MetadataType != MetadataType.Void)
                    stack.Add(null);
                break;
        }
    }
}
