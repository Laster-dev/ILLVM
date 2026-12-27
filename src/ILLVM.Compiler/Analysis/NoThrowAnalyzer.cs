using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 闭世界过程间 NoThrow 静态分析：
/// 通过不动点迭代识别绝对不会触发托管异常（@illvm_eh_throw）的方法集合。
/// 调用方在直接调用 NoThrow 方法（或构造器）时，可完全省去 @illvm_eh_peek() TLS 检查与异常分派基本块，
/// 显著缩减 .text 体积并解除对 LLVM 内联与循环优化的阻碍。
/// </summary>
public static class NoThrowAnalyzer
{
    public static HashSet<string> Analyze(ReachabilityResult reachability)
    {
        // 记录所有托管方法及其直接调用关系
        var methodByName = new Dictionary<string, SpecializedMethod>(StringComparer.Ordinal);
        foreach (var m in reachability.ManagedMethods)
            methodByName[CodeGen.LlvmTypeMapper.MangleMethodName(m)] = m;

        var cctorByTypeKey = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var cctor in reachability.StaticConstructors)
        {
            var declType = cctor.Context.Substitute(cctor.Definition.DeclaringType);
            var tKey = GenericContext.FormatTypeKey(declType);
            cctorByTypeKey[tKey] = CodeGen.LlvmTypeMapper.MangleMethodName(cctor);
        }

        var mayThrow = new HashSet<string>(StringComparer.Ordinal);
        var directDeps = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var virtCallKeys = new HashSet<string>(StringComparer.Ordinal);

        // 预索引所有可达托管方法，用于闭世界虚方法 / 接口方法目标收集
        var methodsByNameArity = new Dictionary<(string Name, int ParamCount, int GenCount), List<(string Sym, SpecializedMethod Spec)>>();
        var explicitOverridesByIface = new Dictionary<(string IfaceFullName, string Name, int ParamCount), List<string>>();
        foreach (var (mName, spec) in methodByName)
        {
            var d = spec.Definition;
            if (!d.HasThis) continue;
            var k = (d.Name, d.Parameters.Count, d.GenericParameters.Count);
            if (!methodsByNameArity.TryGetValue(k, out var list))
            {
                list = new List<(string, SpecializedMethod)>();
                methodsByNameArity[k] = list;
            }
            list.Add((mName, spec));

            if (d.HasOverrides)
            {
                foreach (var ov in d.Overrides)
                {
                    var ovDef = ov.Resolve();
                    var ovKey = (ovDef?.DeclaringType.FullName ?? ov.DeclaringType.FullName, ov.Name, ov.Parameters.Count);
                    if (!explicitOverridesByIface.TryGetValue(ovKey, out var ovList))
                    {
                        ovList = new List<string>();
                        explicitOverridesByIface[ovKey] = ovList;
                    }
                    ovList.Add(mName);
                }
            }
        }

        string RegisterVirtualOrInterfaceCall(MethodDefinition resolved, SpecializedMethod calleeSpec, string calleeSym)
        {
            var virtKey = "virt:" + calleeSym;
            if (!virtCallKeys.Add(virtKey))
                return virtKey;

            // System.Object 虚方法（ToString/Equals/GetHashCode）涉及任意装箱值类型，保守视为可能抛出
            if (resolved.DeclaringType.FullName == "System.Object")
            {
                mayThrow.Add(virtKey);
                return virtKey;
            }

            // 数组实现泛型集合接口时索引/变更方法可能越界或 NotSupported，保守视为可能抛出
            if (resolved.DeclaringType.IsInterface &&
                resolved.DeclaringType.FullName.StartsWith("System.Collections.", StringComparison.Ordinal) &&
                resolved.Name is "get_Item" or "set_Item" or "Add" or "Remove" or "Insert" or "RemoveAt" or "CopyTo" or "Clear")
            {
                mayThrow.Add(virtKey);
                return virtKey;
            }

            var implDeps = new List<string>();
            if (resolved.HasBody && !resolved.IsAbstract && methodByName.ContainsKey(calleeSym))
                implDeps.Add(calleeSym);
            var arrHelper = ReachabilityAnalyzer.ResolveArrayInterfaceHelper(calleeSpec);
            if (arrHelper != null)
                implDeps.Add(ILLVM.Compiler.CodeGen.LlvmTypeMapper.MangleMethodName(arrHelper));

            var targetDeclFull = resolved.DeclaringType.FullName;
            if (methodsByNameArity.TryGetValue((resolved.Name, resolved.Parameters.Count, resolved.GenericParameters.Count), out var candidates))
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    var (cSym, cSpec) = candidates[i];
                    if (cSpec.Definition.IsAbstract) continue;
                    if (reachability.ConstructedTypeKeys.Count > 0 && !cSpec.Definition.DeclaringType.IsValueType)
                    {
                        var cDeclKey = new SpecializedType(cSpec.Definition.DeclaringType, cSpec.TypeArgs).Key;
                        if (!reachability.ConstructedTypeKeys.Contains(cDeclKey)) continue;
                    }
                    if (IsSubclassOrImplements(cSpec.Definition.DeclaringType, targetDeclFull))
                        implDeps.Add(cSym);
                }
            }
            if (resolved.DeclaringType.IsInterface &&
                explicitOverridesByIface.TryGetValue((targetDeclFull, resolved.Name, resolved.Parameters.Count), out var ovSyms))
            {
                for (int i = 0; i < ovSyms.Count; i++)
                    implDeps.Add(ovSyms[i]);
            }

            if (implDeps.Count > 0)
                directDeps[virtKey] = implDeps;
            return virtKey;
        }

        foreach (var (mName, spec) in methodByName)
        {
            var def = spec.Definition;
            if (!def.HasBody)
            {
                // P/Invoke 不会抛出托管异常；其他无方法体方法保守视为可能抛出
                if (!(def.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(def)))
                    mayThrow.Add(mName);
                continue;
            }

            var deps = new List<string>();
            bool localMayThrow = false;
            var ctx = spec.Context;
            TypeReference? constrained = null;
            var reachableOffsets = reachability.FeatureSwitches?.ComputeReachableOffsets(def);

            // 收集 catch (Exception) / catch (object) 全捕获 try 区间：区间内抛出的异常不会逸出当前方法
            List<(int Start, int End)>? catchAllTryRanges = null;
            if (def.Body.HasExceptionHandlers)
            {
                foreach (var eh in def.Body.ExceptionHandlers)
                {
                    if (eh.HandlerType == ExceptionHandlerType.Catch &&
                        eh.CatchType != null &&
                        eh.CatchType.FullName is "System.Exception" or "System.Object")
                    {
                        catchAllTryRanges ??= new List<(int, int)>();
                        catchAllTryRanges.Add((eh.TryStart.Offset, eh.TryEnd?.Offset ?? int.MaxValue));
                    }
                }
            }

            bool IsCoveredByCatchAll(int offset)
            {
                if (catchAllTryRanges == null) return false;
                for (int r = 0; r < catchAllTryRanges.Count; r++)
                    if (offset >= catchAllTryRanges[r].Start && offset < catchAllTryRanges[r].End)
                        return true;
                return false;
            }

            foreach (var instr in def.Body.Instructions)
            {
                if (reachableOffsets != null && !reachableOffsets.Contains(instr.Offset))
                {
                    constrained = null;
                    continue;
                }

                var code = instr.OpCode.Code;
                if (code == Code.Constrained)
                {
                    constrained = ctx.Substitute((TypeReference)instr.Operand);
                    continue;
                }

                bool caughtByAll = IsCoveredByCatchAll(instr.Offset);

                if (code is Code.Throw or Code.Rethrow or Code.Calli)
                {
                    if (!caughtByAll)
                    {
                        localMayThrow = true;
                        break;
                    }
                    continue;
                }

                if (code is Code.Call or Code.Callvirt or Code.Newobj)
                {
                    var mr = (MethodReference)instr.Operand;
                    var resolved = mr.Resolve();
                    var activeConstrained = constrained;
                    constrained = null;

                    if (resolved == null)
                    {
                        if (!caughtByAll) { localMayThrow = true; break; }
                        continue;
                    }

                    // 编译期折叠的 [FeatureSwitchDefinition] / OperatingSystem.Is*() 调用无函数调用与异常
                    if (code is Code.Call or Code.Callvirt &&
                        reachability.FeatureSwitches?.TryEvaluateConstantBoolCall(resolved).HasValue == true)
                        continue;

                    // Delegate.Invoke / BeginInvoke / EndInvoke 是间接调用，保守视为可能抛出
                    if (TypeLayoutEngine.IsDelegateType(resolved.DeclaringType) &&
                        resolved.Name is "Invoke" or "BeginInvoke" or "EndInvoke")
                    {
                        if (!caughtByAll) { localMayThrow = true; break; }
                        continue;
                    }

                    // P/Invoke 外部 C/Win32 函数不会调用 @illvm_eh_throw
                    if (resolved.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(resolved))
                        continue;

                    if (caughtByAll)
                        continue;

                    var concreteDecl = ctx.Substitute(mr.DeclaringType);
                    if ((!resolved.HasThis || code == Code.Newobj) &&
                        cctorByTypeKey.TryGetValue(GenericContext.FormatTypeKey(concreteDecl), out var cctorSym))
                        deps.Add(cctorSym);

                    if (code == Code.Callvirt && activeConstrained != null && activeConstrained.IsValueType)
                    {
                        var vtDef = activeConstrained.Resolve();
                        var impl = vtDef != null ? CodeGen.IrModuleContext.FindConstrainedImpl(vtDef, resolved) : null;
                        if (impl != null)
                        {
                            var tArgs = GenericContext.ExtractTypeArgs(activeConstrained);
                            var mArgs = mr is GenericInstanceMethod gim ? gim.GenericArguments.Select(ctx.Substitute).ToArray() : [];
                            deps.Add(CodeGen.LlvmTypeMapper.MangleMethodName(new SpecializedMethod(impl, tArgs, mArgs)));
                            continue;
                        }
                        // 未重写虚方法（如 ValueType.Equals）安全不抛或走 Object 虚调用
                        if (resolved.Name == "Equals" && resolved.Parameters.Count == 1 && resolved.Parameters[0].ParameterType.FullName == "System.Object")
                            continue;
                        localMayThrow = true;
                        break;
                    }

                    var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                    var methodArgs = mr is GenericInstanceMethod g ? g.GenericArguments.Select(ctx.Substitute).ToArray() : [];
                    var calleeSpec = new SpecializedMethod(resolved, typeArgs, methodArgs);
                    var calleeSym = CodeGen.LlvmTypeMapper.MangleMethodName(calleeSpec);

                    bool isDirect = code != Code.Callvirt ||
                                    resolved.IsFinal ||
                                    !resolved.IsVirtual ||
                                    resolved.DeclaringType.IsSealed ||
                                    resolved.DeclaringType.IsValueType;
                    if (!isDirect)
                    {
                        // 闭世界虚分派 / 接口分派：将所有可达具体实现纳入不动点依赖图
                        var virtKey = RegisterVirtualOrInterfaceCall(resolved, calleeSpec, calleeSym);
                        deps.Add(virtKey);
                        continue;
                    }

                    if (methodByName.ContainsKey(calleeSym))
                        deps.Add(calleeSym);
                    continue;
                }

                constrained = null;

                if (code is Code.Ldsfld or Code.Stsfld or Code.Ldsflda)
                {
                    var fr = (FieldReference)instr.Operand;
                    var decl = ctx.Substitute(fr.DeclaringType);
                    if (cctorByTypeKey.TryGetValue(GenericContext.FormatTypeKey(decl), out var cctorSym))
                        deps.Add(cctorSym);
                }
            }

            if (localMayThrow)
                mayThrow.Add(mName);
            else if (deps.Count > 0)
                directDeps[mName] = deps;
        }

        // 不动点传播：若某方法（或虚分派键）调用了 mayThrow 方法，则其自身也标记为 mayThrow
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (mName, deps) in directDeps)
            {
                if (mayThrow.Contains(mName)) continue;
                for (int i = 0; i < deps.Count; i++)
                {
                    if (mayThrow.Contains(deps[i]))
                    {
                        mayThrow.Add(mName);
                        changed = true;
                        break;
                    }
                }
            }
        }

        var noThrow = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mName in methodByName.Keys)
        {
            if (!mayThrow.Contains(mName))
                noThrow.Add(mName);
        }
        foreach (var vk in virtCallKeys)
        {
            if (!mayThrow.Contains(vk))
                noThrow.Add(vk);
        }
        return noThrow;
    }

    private static bool IsSubclassOrImplements(TypeDefinition? type, string targetFullName)
    {
        var cur = type;
        while (cur != null)
        {
            if (cur.FullName == targetFullName) return true;
            if (cur.HasInterfaces)
            {
                foreach (var iface in cur.Interfaces)
                {
                    var iDef = iface.InterfaceType.Resolve();
                    if ((iDef?.FullName ?? iface.InterfaceType.FullName) == targetFullName)
                        return true;
                }
            }
            cur = cur.BaseType?.Resolve();
        }
        return false;
    }
}
