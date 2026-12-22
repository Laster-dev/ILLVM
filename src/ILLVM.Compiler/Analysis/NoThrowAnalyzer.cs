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

            foreach (var instr in def.Body.Instructions)
            {
                var code = instr.OpCode.Code;
                if (code == Code.Constrained)
                {
                    constrained = ctx.Substitute((TypeReference)instr.Operand);
                    continue;
                }

                if (code is Code.Throw or Code.Rethrow or Code.Calli)
                {
                    localMayThrow = true;
                    break;
                }

                if (code is Code.Call or Code.Callvirt or Code.Newobj)
                {
                    var mr = (MethodReference)instr.Operand;
                    var resolved = mr.Resolve();
                    var activeConstrained = constrained;
                    constrained = null;

                    if (resolved == null)
                    {
                        localMayThrow = true;
                        break;
                    }

                    // Delegate.Invoke / BeginInvoke / EndInvoke 是间接调用，保守视为可能抛出
                    if (TypeLayoutEngine.IsDelegateType(resolved.DeclaringType) &&
                        resolved.Name is "Invoke" or "BeginInvoke" or "EndInvoke")
                    {
                        localMayThrow = true;
                        break;
                    }

                    // P/Invoke 外部 C/Win32 函数不会调用 @illvm_eh_throw
                    if (resolved.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(resolved))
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

                    // 动态虚分派 / 接口分派保守视为可能抛出
                    bool isDirect = code != Code.Callvirt ||
                                    resolved.IsFinal ||
                                    !resolved.IsVirtual ||
                                    resolved.DeclaringType.IsSealed ||
                                    resolved.DeclaringType.IsValueType;
                    if (!isDirect)
                    {
                        localMayThrow = true;
                        break;
                    }

                    var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                    var methodArgs = mr is GenericInstanceMethod g ? g.GenericArguments.Select(ctx.Substitute).ToArray() : [];
                    var calleeSym = CodeGen.LlvmTypeMapper.MangleMethodName(new SpecializedMethod(resolved, typeArgs, methodArgs));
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

        // 不动点传播：若某方法调用了 mayThrow 方法，则其自身也标记为 mayThrow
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
        return noThrow;
    }
}
