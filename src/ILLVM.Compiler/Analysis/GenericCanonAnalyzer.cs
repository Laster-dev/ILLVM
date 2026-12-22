using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 闭世界引用类型泛型 __Canon 代码共享分析器：
/// 将所有结构与运行时语义完全等价的引用类型泛型特化（例如 List&lt;Button&gt;.Add 与 List&lt;TextBlock&gt;.Add、
/// ControlExtensions.Margin&lt;Button&gt; 与 ControlExtensions.Margin&lt;Grid&gt; 等）合并到同一个规范代表函数，
/// 直接消除数千份重复的 LLVM IR 与原生机器码副本，且 0 运行时开销。
/// </summary>
public static class GenericCanonAnalyzer
{
    /// <summary>收集所有作为 ldftn/ldvirtftn 委托目标的托管方法符号名（这些函数的地址身份需保留，不标记 unnamed_addr）。</summary>
    public static HashSet<string> CollectDelegateTargets(ReachabilityResult reachability)
    {
        var delegateTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var m in reachability.ManagedMethods)
        {
            if (!m.Definition.HasBody) continue;
            var ctx = m.Context;
            foreach (var instr in m.Definition.Body.Instructions)
            {
                if (instr.OpCode.Code is Code.Ldftn or Code.Ldvirtftn && instr.Operand is MethodReference mr)
                {
                    var res = mr.Resolve();
                    if (res == null) continue;
                    var decl = ctx.Substitute(mr.DeclaringType);
                    var tArgs = GenericContext.ExtractTypeArgs(decl);
                    var mArgs = mr is GenericInstanceMethod gim ? gim.GenericArguments.Select(ctx.Substitute).ToArray() : [];
                    delegateTargets.Add(CodeGen.LlvmTypeMapper.MangleMethodName(new SpecializedMethod(res, tArgs, mArgs)));
                }
            }
        }
        return delegateTargets;
    }

    /// <summary>
    /// 分析所有可达托管方法，返回映射表：原特化方法符号名 -> 规范代表方法符号名（仅包含被重定向的重复方法）。
    /// </summary>
    public static Dictionary<string, string> Analyze(ReachabilityResult reachability, HashSet<string>? delegateTargets = null, OwnershipAnalysisResult? ownership = null)
    {
        var methodBySym = new Dictionary<string, SpecializedMethod>(StringComparer.Ordinal);
        foreach (var m in reachability.ManagedMethods)
            methodBySym[CodeGen.LlvmTypeMapper.MangleMethodName(m)] = m;

        // 收集所有作为 ldftn/ldvirtftn 委托目标的方法（保持 Delegate.Method.DeclaringType 精确性）
        delegateTargets ??= CollectDelegateTargets(reachability);

        // 第一阶段：筛选满足本地安全条件的候选方法，并记录其跨泛型调用依赖
        var eligible = new HashSet<string>(StringComparer.Ordinal);
        var genericCalleeDeps = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (sym, spec) in methodBySym)
        {
            if (!HasCanonicalizableGenericArg(spec)) continue;
            if (delegateTargets.Contains(sym)) continue;
            if (ownership != null && ownership.GroupRcTypes.Count > 0)
            {
                var declSpec = new SpecializedType(spec.Definition.DeclaringType, spec.TypeArgs);
                if (ownership.IsGroupRcType(declSpec)) continue;
            }

            var def = spec.Definition;
            if (!def.HasBody || def.IsPInvokeImpl || ReachabilityAnalyzer.HasDllImportAttribute(def)) continue;
            if (def.Name == ".cctor") continue;
            if (def.CustomAttributes.Any(a => a.AttributeType.Name == "UnmanagedCallersOnlyAttribute")) continue;

            // 返回类型与参数类型中不得出现依赖被规范化泛型形参的泛型值类型（防止跨调用边界 LLVM 命名 struct 类型失配）；
            // 函数体内部局部变量/字段/数组元素（如 Dictionary<K,V>.Entry、HashSet<T>.Slot）均不暴露于调用签名，同规范组布局完全一致，可安全共享。
            if (ContainsGenericValueType(def.ReturnType, spec.Context)) continue;
            bool badSig = false;
            foreach (var p in def.Parameters)
            {
                if (ContainsGenericValueType(p.ParameterType, spec.Context)) { badSig = true; break; }
            }
            if (badSig) continue;

            // 异常捕获块中不得有依赖被规范化泛型形参的 CatchType
            if (def.Body.HasExceptionHandlers)
            {
                bool badEh = false;
                foreach (var eh in def.Body.ExceptionHandlers)
                {
                    if (eh.CatchType != null && MentionsCanonicalizedParam(eh.CatchType, spec.Context)) { badEh = true; break; }
                }
                if (badEh) continue;
            }

            // 扫描方法体指令
            bool safe = true;
            var deps = new List<string>();
            var ctx = spec.Context;
            TypeReference? constrained = null;

            foreach (var instr in def.Body.Instructions)
            {
                var code = instr.OpCode.Code;
                if (code == Code.Constrained)
                {
                    constrained = (TypeReference)instr.Operand;
                    continue;
                }

                // 任何依赖被规范化泛型形参运行期类型标识（含值类型装箱 VTable）的操作均不可共享；
                // 但对于引用类型实参，box / unbox.any / castclass 均为零指令无操作（不依赖运行期类型标识），可安全共享。
                if (code is Code.Box or Code.Unbox_Any or Code.Castclass)
                {
                    if (instr.Operand is TypeReference tr && MentionsCanonicalizedParam(tr, ctx) && ctx.Substitute(tr).IsValueType)
                    {
                        safe = false; break;
                    }
                    constrained = null;
                    continue;
                }
                if (code is Code.Ldtoken or Code.Isinst or Code.Unbox or Code.Sizeof)
                {
                    if (instr.Operand is TypeReference tr && MentionsCanonicalizedParam(tr, ctx))
                    {
                        safe = false; break;
                    }
                    if (instr.Operand is MemberReference mem && MentionsCanonicalizedParam(mem.DeclaringType, ctx))
                    {
                        safe = false; break;
                    }
                    constrained = null;
                    continue;
                }

                // 静态字段：被规范化泛型形参对应的静态字段每个实参独立存储
                if (code is Code.Ldsfld or Code.Stsfld or Code.Ldsflda)
                {
                    if (instr.Operand is FieldReference fr && MentionsCanonicalizedParam(fr.DeclaringType, ctx))
                    {
                        safe = false; break;
                    }
                    constrained = null;
                    continue;
                }

                // 实例字段与数组元素操作：同规范组内的嵌套泛型值类型（如 Dictionary.Entry / HashSet.Slot）布局与 ARC 语义完全一致，可安全共享
                if (code is Code.Ldfld or Code.Stfld or Code.Ldflda or Code.Ldelem_Any or Code.Stelem_Any or Code.Ldelema or Code.Newarr)
                {
                    constrained = null;
                    continue;
                }

                // 委托构造/取函数指针依赖被规范化泛型目标时保守不共享
                if (code is Code.Ldftn or Code.Ldvirtftn)
                {
                    if (instr.Operand is MethodReference mr &&
                        (MentionsCanonicalizedParam(mr.DeclaringType, ctx) || (mr is GenericInstanceMethod gim && gim.GenericArguments.Any(a => MentionsCanonicalizedParam(a, ctx)))))
                    {
                        safe = false; break;
                    }
                    constrained = null;
                    continue;
                }

                if (code == Code.Newobj)
                {
                    var mr = (MethodReference)instr.Operand;
                    // newobj 涉及被规范化泛型形参会分配特定 VTable，不可共享
                    if (MentionsCanonicalizedParam(mr.DeclaringType, ctx))
                    {
                        safe = false; break;
                    }
                    constrained = null;
                    continue;
                }

                if (code is Code.Call or Code.Callvirt)
                {
                    var mr = (MethodReference)instr.Operand;
                    var activeConstrained = constrained;
                    constrained = null;

                    if (activeConstrained != null && MentionsCanonicalizedParam(activeConstrained, ctx))
                    {
                        // 若 constrained. T 中的被规范化 T 被实例化为值类型（如枚举），或目标在被规范化泛型接口上，保守排除
                        var subConstrained = ctx.Substitute(activeConstrained);
                        if (subConstrained.IsValueType || MentionsCanonicalizedParam(mr.DeclaringType, ctx))
                        {
                            safe = false; break;
                        }
                        continue;
                    }

                    bool mrMentionsCanon = MentionsCanonicalizedParam(mr.DeclaringType, ctx) ||
                        (mr is GenericInstanceMethod g0 && g0.GenericArguments.Any(a => MentionsCanonicalizedParam(a, ctx)));
                    if (!mrMentionsCanon) continue;

                    // 调用依赖被规范化泛型形参的方法：若目标本身也是可共享的直接调用，则记录依赖；接口/虚调用及类型敏感编译器内建保守排除
                    var resolved = mr.Resolve();
                    if (resolved == null) { safe = false; break; }
                    if (resolved.DeclaringType.FullName is
                        "System.Runtime.CompilerServices.CompilerIntrinsics" or
                        "System.Activator" or
                        "System.Enum" or
                        "System.Runtime.InteropServices.Marshal")
                    {
                        safe = false; break;
                    }
                    if (code == Code.Callvirt && resolved.IsVirtual && !resolved.IsFinal && !resolved.DeclaringType.IsSealed)
                    {
                        safe = false; break;
                    }

                    var concreteDecl = ctx.Substitute(mr.DeclaringType);
                    var tArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                    var mArgs = mr is GenericInstanceMethod g1 ? g1.GenericArguments.Select(ctx.Substitute).ToArray() : [];
                    var calleeSpec = new SpecializedMethod(resolved, tArgs, mArgs);
                    var calleeSym = CodeGen.LlvmTypeMapper.MangleMethodName(calleeSpec);
                    if (HasCanonicalizableGenericArg(calleeSpec))
                        deps.Add(calleeSym);
                    continue;
                }

                constrained = null;
            }

            if (safe)
            {
                eligible.Add(sym);
                if (deps.Count > 0)
                    genericCalleeDeps[sym] = deps;
            }
        }

        // 第二阶段：不动点收缩——若候选方法调用了不可共享的泛型方法，则移除之
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var (sym, deps) in genericCalleeDeps)
            {
                if (!eligible.Contains(sym)) continue;
                for (int i = 0; i < deps.Count; i++)
                {
                    if (!eligible.Contains(deps[i]))
                    {
                        eligible.Remove(sym);
                        changed = true;
                        break;
                    }
                }
            }
        }

        // 第三阶段：按规范键 (MethodDef, CanonTypeArgs, CanonMethodArgs) 分组，将同组所有重复特化重定向到首个代表方法
        var repByCanonKey = new Dictionary<string, string>(StringComparer.Ordinal);
        var redirectMap = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var m in reachability.ManagedMethods)
        {
            var sym = CodeGen.LlvmTypeMapper.MangleMethodName(m);
            if (!eligible.Contains(sym)) continue;

            var canonKey = BuildCanonKey(m);
            if (repByCanonKey.TryGetValue(canonKey, out var repSym))
            {
                if (repSym != sym)
                    redirectMap[sym] = repSym;
            }
            else
            {
                repByCanonKey[canonKey] = sym;
            }
        }

        return redirectMap;
    }

    private static bool HasCanonicalizableGenericArg(SpecializedMethod spec)
    {
        foreach (var t in spec.TypeArgs)
            if (!t.IsValueType || TryGetEnumUnderlyingType(t) != null) return true;
        foreach (var t in spec.MethodArgs)
            if (!t.IsValueType || TryGetEnumUnderlyingType(t) != null) return true;
        return false;
    }

    private static string? TryGetEnumUnderlyingType(TypeReference tr)
    {
        if (!tr.IsValueType) return null;
        var def = tr.Resolve();
        if (def == null || !def.IsEnum) return null;
        foreach (var f in def.Fields)
        {
            if (!f.IsStatic && f.Name == "value__")
                return f.FieldType.FullName;
        }
        return "System.Int32";
    }

    private static string FormatCanonArg(TypeReference t)
    {
        if (!t.IsValueType) return "__Canon";
        var enumUnderlying = TryGetEnumUnderlyingType(t);
        if (enumUnderlying != null) return "__Enum_" + enumUnderlying;
        return GenericContext.FormatTypeKey(t);
    }

    private static string BuildCanonKey(SpecializedMethod spec)
    {
        var def = spec.Definition;
        var sb = new System.Text.StringBuilder();
        sb.Append(def.DeclaringType.FullName).Append("::").Append(def.Name).Append('(');
        for (int i = 0; i < def.Parameters.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(def.Parameters[i].ParameterType.FullName);
        }
        sb.Append(")[T:");
        for (int i = 0; i < spec.TypeArgs.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(FormatCanonArg(spec.TypeArgs[i]));
        }
        sb.Append("|M:");
        for (int i = 0; i < spec.MethodArgs.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(FormatCanonArg(spec.MethodArgs[i]));
        }
        sb.Append(']');
        return sb.ToString();
    }

    private static bool IsCanonicalizedType(TypeReference t)
        => !t.IsValueType || TryGetEnumUnderlyingType(t) != null;

    /// <summary>
    /// 判断类型引用中是否包含在当前上下文中被规范化（__Canon / __Enum_*）的泛型形参。
    /// 若形参被实例化为具体结构体或基元类型（如 Dictionary&lt;int, __Canon&gt; 中的 TKey=int），
    /// 则同一规范组内所有特化该形参完全一致，无需视为冲突。
    /// </summary>
    private static bool MentionsCanonicalizedParam(TypeReference? tr, GenericContext ctx)
    {
        if (tr == null) return false;
        if (tr is GenericParameter gp)
            return IsCanonicalizedType(ctx.Substitute(gp));
        if (tr is GenericInstanceType git)
        {
            foreach (var a in git.GenericArguments)
                if (MentionsCanonicalizedParam(a, ctx)) return true;
            return false;
        }
        if (tr is TypeSpecification ts)
            return MentionsCanonicalizedParam(ts.ElementType, ctx);
        return false;
    }

    private static bool ContainsGenericValueType(TypeReference? rawType, GenericContext ctx)
    {
        if (rawType == null) return false;
        if (rawType is GenericInstanceType git)
        {
            var sub = ctx.Substitute(git);
            if (sub.IsValueType && MentionsCanonicalizedParam(git, ctx))
                return true;
            foreach (var a in git.GenericArguments)
                if (ContainsGenericValueType(a, ctx)) return true;
            return false;
        }
        if (rawType is TypeSpecification ts)
            return ContainsGenericValueType(ts.ElementType, ctx);
        return false;
    }
}
