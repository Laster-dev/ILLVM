using Mono.Cecil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 闭世界接口分派与显式接口实现解析器（ReachabilityAnalyzer / EscapeAnalyzer / IrModuleContext 共享单一事实来源）。
/// </summary>
public static class InterfaceDispatchResolver
{
    /// <summary>
    /// 判断方法是否为 C# 编译器生成的 private final 显式接口实现（如 System.Collections.IEnumerator.get_Current）。
    /// 此类方法不参与类继承链的 VTable 槽位分派，仅通过接口分派桩或直接 call 调用。
    /// </summary>
    public static bool IsPrivateExplicitInterfaceImpl(MethodDefinition method)
        => method.IsPrivate && method.IsFinal && method.HasOverrides;

    /// <summary>判断特化具体类型是否实现目标接口（支持泛型接口实参精确匹配及接口继承链）。</summary>
    public static bool ImplementsInterface(SpecializedType specType, string interfaceFullName, TypeReference[] targetTypeArgs)
    {
        var curDef = specType.Definition;
        TypeReference[] curArgs = specType.TypeArgs;
        var visited = new HashSet<string>();
        while (curDef != null && curDef.FullName != "System.Object")
        {
            var ctx = new GenericContext(curArgs, []);
            foreach (var iface in curDef.Interfaces)
            {
                var concreteIface = ctx.Substitute(iface.InterfaceType);
                if (InterfaceMatchesOrInherits(concreteIface, interfaceFullName, targetTypeArgs, visited))
                    return true;
            }
            if (curDef.BaseType == null) break;
            var concreteBase = ctx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return false;
    }

    private static bool InterfaceMatchesOrInherits(
        TypeReference concreteIface,
        string targetInterfaceFullName,
        TypeReference[] targetTypeArgs,
        HashSet<string> visited)
    {
        var key = GenericContext.FormatTypeKey(concreteIface);
        if (!visited.Add(key))
            return false;

        var resolved = concreteIface.Resolve();
        if (resolved == null)
            return false;

        var ifaceArgs = GenericContext.ExtractTypeArgs(concreteIface);
        if (resolved.FullName == targetInterfaceFullName)
        {
            if (targetTypeArgs.Length == 0)
                return true;
            if (ifaceArgs.Length == targetTypeArgs.Length &&
                InterfaceTypeArgsMatch(resolved, ifaceArgs, targetTypeArgs))
            {
                return true;
            }
        }

        if (resolved.HasInterfaces)
        {
            var ifaceCtx = new GenericContext(ifaceArgs, []);
            foreach (var baseIface in resolved.Interfaces)
            {
                var concreteBaseIface = ifaceCtx.Substitute(baseIface.InterfaceType);
                if (InterfaceMatchesOrInherits(concreteBaseIface, targetInterfaceFullName, targetTypeArgs, visited))
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 按 ECMA-335 泛型接口型变规则（不变 / out 协变 / in 逆变）判断接口实参是否匹配。
    /// 型变仅适用于引用类型实参，值类型必须精确相等。
    /// </summary>
    private static bool InterfaceTypeArgsMatch(
        TypeDefinition ifaceDef,
        TypeReference[] implArgs,
        TypeReference[] targetArgs,
        int depth = 0)
    {
        if (implArgs.Length != targetArgs.Length || depth > 8)
            return false;

        for (int i = 0; i < implArgs.Length; i++)
        {
            if (GenericContext.FormatTypeKey(implArgs[i]) == GenericContext.FormatTypeKey(targetArgs[i]))
                continue;

            if (i >= ifaceDef.GenericParameters.Count)
                return false;

            var gp = ifaceDef.GenericParameters[i];
            if (gp.IsCovariant)
            {
                if (!IsReferenceAssignableTo(implArgs[i], targetArgs[i], depth + 1))
                    return false;
            }
            else if (gp.IsContravariant)
            {
                if (!IsReferenceAssignableTo(targetArgs[i], implArgs[i], depth + 1))
                    return false;
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>判断引用类型 source 是否可赋值给引用类型 target（用于泛型接口 in/out 型变）。</summary>
    private static bool IsReferenceAssignableTo(TypeReference source, TypeReference target, int depth)
    {
        if (depth > 8 || source.IsValueType || target.IsValueType)
            return false;
        if (target.FullName == "System.Object")
            return true;
        if (GenericContext.FormatTypeKey(source) == GenericContext.FormatTypeKey(target))
            return true;

        var srcDef = source.Resolve();
        var tgtDef = target.Resolve();
        if (srcDef == null || tgtDef == null || srcDef.IsValueType || tgtDef.IsValueType)
            return false;

        var srcArgs = GenericContext.ExtractTypeArgs(source);
        var tgtArgs = GenericContext.ExtractTypeArgs(target);

        if (tgtDef.IsInterface)
        {
            if (srcDef.IsInterface)
                return InterfaceMatchesOrInherits(source, tgtDef.FullName, tgtArgs, new HashSet<string>());
            return ImplementsInterface(new SpecializedType(srcDef, srcArgs), tgtDef.FullName, tgtArgs);
        }

        // 类继承链检查
        var curDef = srcDef;
        var curArgs = srcArgs;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            if (curDef.FullName == tgtDef.FullName && curArgs.Length == tgtArgs.Length)
            {
                bool match = true;
                for (int i = 0; i < curArgs.Length; i++)
                {
                    if (GenericContext.FormatTypeKey(curArgs[i]) != GenericContext.FormatTypeKey(tgtArgs[i]))
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return true;
            }
            if (curDef.BaseType == null) break;
            var curCtx = new GenericContext(curArgs, []);
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return false;
    }

    /// <summary>查找特化类型上的显式接口实现（通过 MethodDefinition.Overrides 精确匹配接口、泛型实参与参数签名）。</summary>
    public static SpecializedMethod? FindExplicitInterfaceMethodSpec(
        SpecializedType specType,
        string interfaceFullName,
        TypeReference[] targetTypeArgs,
        TypeReference[] methodArgs,
        string name,
        int paramCount,
        string? sigKey = null)
    {
        var curDef = specType.Definition;
        var curArgs = specType.TypeArgs;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            var curCtx = new GenericContext(curArgs, []);
            foreach (var m in curDef.Methods)
            {
                if (m.IsStatic || !m.HasBody || !m.HasOverrides) continue;
                foreach (var ov in m.Overrides)
                {
                    var concreteOvDecl = curCtx.Substitute(ov.DeclaringType);
                    var ovDecl = concreteOvDecl.Resolve();
                    if (ovDecl != null && ovDecl.FullName == interfaceFullName
                        && ov.Name == name && ov.Parameters.Count == paramCount)
                    {
                        var ovArgs = GenericContext.ExtractTypeArgs(concreteOvDecl);
                        if (targetTypeArgs.Length > 0)
                        {
                            if (!InterfaceTypeArgsMatch(ovDecl, ovArgs, targetTypeArgs))
                                continue;
                        }
                        if (sigKey != null)
                        {
                            var ovDef = ov.Resolve();
                            var sigTypeArgs = targetTypeArgs.Length > 0 ? targetTypeArgs : ovArgs;
                            var ovCtx = new GenericContext(sigTypeArgs, methodArgs);
                            var ovSigKey = ovDef != null
                                ? TypeLayoutEngine.GetVirtualSignatureKey(ovDef, ovCtx)
                                : FormatMethodRefSignatureKey(ov, ovCtx);
                            if (ovSigKey != sigKey) continue;
                        }
                        return new SpecializedMethod(m, curArgs, methodArgs);
                    }
                }
            }
            if (curDef.BaseType == null) break;
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return null;
    }

    private static string FormatMethodRefSignatureKey(MethodReference method, GenericContext ctx)
    {
        var sb = new System.Text.StringBuilder(method.Name);
        sb.Append('(');
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(GenericContext.FormatTypeKey(ctx.Substitute(method.Parameters[i].ParameterType)));
        }
        sb.Append(')');
        return sb.ToString();
    }

    public static MethodDefinition? FindExplicitInterfaceMethod(
        TypeDefinition typeDef, string interfaceFullName, string name, int paramCount, MethodDefinition? targetMethod = null)
    {
        string? targetSig = targetMethod != null
            ? TypeLayoutEngine.GetVirtualSignatureKey(targetMethod, GenericContext.Empty)
            : null;
        var cur = typeDef;
        while (cur != null && cur.FullName != "System.Object")
        {
            foreach (var m in cur.Methods)
            {
                if (m.IsStatic || !m.HasBody || !m.HasOverrides) continue;
                foreach (var ov in m.Overrides)
                {
                    var ovDecl = ov.DeclaringType.Resolve();
                    if (ovDecl != null && ovDecl.FullName == interfaceFullName
                        && ov.Name == name && ov.Parameters.Count == paramCount)
                    {
                        if (targetSig != null)
                        {
                            var ovDef = ov.Resolve();
                            if (ovDef != null && TypeLayoutEngine.GetVirtualSignatureKey(ovDef, GenericContext.Empty) != targetSig)
                                continue;
                        }
                        return m;
                    }
                }
            }
            cur = cur.BaseType?.Resolve();
        }
        return null;
    }

    public static MethodDefinition? FindInstanceMethod(TypeDefinition typeDef, string name, int paramCount)
    {
        var cur = typeDef;
        while (cur != null && cur.FullName != "System.Object")
        {
            var found = cur.Methods.FirstOrDefault(m =>
                !m.IsStatic && m.Name == name && m.Parameters.Count == paramCount && m.HasBody);
            if (found != null) return found;
            cur = cur.BaseType?.Resolve();
        }
        return null;
    }

    public static SpecializedMethod? FindInstanceMethodSpec(
        SpecializedType specType, string sigKey, string name, int paramCount, TypeReference[] methodArgs)
    {
        var curDef = specType.Definition;
        var curArgs = specType.TypeArgs;
        SpecializedMethod? fallback = null;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            var curCtx = new GenericContext(curArgs, methodArgs);
            foreach (var m in curDef.Methods)
            {
                if (m.IsStatic || !m.HasBody || m.Name != name || m.Parameters.Count != paramCount)
                    continue;
                if (TypeLayoutEngine.GetVirtualSignatureKey(m, curCtx) == sigKey)
                    return new SpecializedMethod(m, curArgs, methodArgs);
                fallback ??= new SpecializedMethod(m, curArgs, methodArgs);
            }
            if (curDef.BaseType == null) break;
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return fallback;
    }

    /// <summary>解析具体类对指定接口方法的最终实现（优先显式接口实现，再查 VTable/实例方法）。</summary>
    public static SpecializedMethod? FindInterfaceImpl(
        SpecializedType specType,
        string interfaceFullName,
        TypeReference[] targetTypeArgs,
        TypeReference[] methodArgs,
        string sigKey,
        string methodName,
        int paramCount,
        TypeLayoutInfo? layout = null)
    {
        var explicitImpl = FindExplicitInterfaceMethodSpec(specType, interfaceFullName, targetTypeArgs, methodArgs, methodName, paramCount, sigKey);
        if (explicitImpl != null)
            return explicitImpl;

        // Roslyn 为迭代器状态机生成的 MoveNext / Reset 显式覆写 System.Collections.IEnumerator::MoveNext/Reset，
        // 而 ILLVM.CoreLib 的 IEnumerator<T> 直接声明 MoveNext/Reset 以避免强制非泛型装箱接口。
        if (interfaceFullName == "System.Collections.Generic.IEnumerator`1" && methodName is "MoveNext" or "Reset")
        {
            var nonGenericExplicit = FindExplicitInterfaceMethodSpec(
                specType, "System.Collections.IEnumerator", [], methodArgs, methodName, paramCount);
            if (nonGenericExplicit != null)
                return nonGenericExplicit;
        }

        if (layout != null && methodArgs.Length == 0 && layout.VTableSlotLookup.TryGetValue(sigKey, out int slotIdx))
            return layout.VTableSlots[slotIdx].Implementation;

        return FindInstanceMethodSpec(specType, sigKey, methodName, paramCount, methodArgs);
    }

    /// <summary>查找具体类及其基类链（不含 System.Object）上的终结器 Finalize() 方法。</summary>
    public static SpecializedMethod? FindFinalizeMethod(SpecializedType specType)
    {
        var curDef = specType.Definition;
        var curArgs = specType.TypeArgs;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            foreach (var m in curDef.Methods)
            {
                if (!m.IsStatic && m.HasBody && m.Name == "Finalize" && m.Parameters.Count == 0)
                    return new SpecializedMethod(m, curArgs, []);
            }
            if (curDef.BaseType == null) break;
            var curCtx = new GenericContext(curArgs, []);
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return null;
    }

    /// <summary>查找实现 IDisposable 的具体类的 Dispose() 方法（同时支持显式接口实现与隐式公共实现）。</summary>
    public static SpecializedMethod? FindDisposeMethod(SpecializedType specType)
    {
        var explicitDispose = FindExplicitInterfaceMethodSpec(specType, "System.IDisposable", [], [], "Dispose", 0);
        if (explicitDispose != null)
            return explicitDispose;

        var curDef = specType.Definition;
        var curArgs = specType.TypeArgs;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            foreach (var m in curDef.Methods)
            {
                if (!m.IsStatic && m.HasBody && !m.HasGenericParameters &&
                    m.Name == "Dispose" && m.Parameters.Count == 0 &&
                    (m.IsPublic || !IsPrivateExplicitInterfaceImpl(m)))
                {
                    return new SpecializedMethod(m, curArgs, []);
                }
            }
            if (curDef.BaseType == null) break;
            var curCtx = new GenericContext(curArgs, []);
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }

        return null;
    }

    /// <summary>
    /// 解析 C# 11 静态抽象/静态虚接口成员调用（constrained. &lt;T&gt; call &lt;IInterface.StaticMethod&gt;）。
    /// 优先级：显式静态接口实现（Overrides）→ 隐式公共静态实现 → 接口 static virtual 默认实现。
    /// </summary>
    public static SpecializedMethod? FindStaticInterfaceImpl(
        TypeReference constrainedType,
        MethodReference interfaceMethodRef,
        MethodDefinition interfaceMethodDef,
        GenericContext callSiteCtx)
    {
        if (!interfaceMethodDef.IsStatic || !interfaceMethodDef.DeclaringType.IsInterface)
            return null;

        var concreteDef = constrainedType.Resolve();
        if (concreteDef == null)
            return null;

        var concreteIfaceDecl = callSiteCtx.Substitute(interfaceMethodRef.DeclaringType);
        var ifaceTypeArgs = GenericContext.ExtractTypeArgs(concreteIfaceDecl);
        TypeReference[] methodArgs = interfaceMethodRef is GenericInstanceMethod gim
            ? gim.GenericArguments.Select(callSiteCtx.Substitute).ToArray()
            : [];

        var ifaceCtx = new GenericContext(ifaceTypeArgs, methodArgs);
        string expectedIfaceFullName = interfaceMethodDef.DeclaringType.FullName;
        string expectedSigKey = FormatStaticParamSignature(interfaceMethodDef, ifaceCtx);

        // 1. 优先匹配显式静态接口实现（Overrides），沿继承链向上查找
        var curType = constrainedType;
        while (curType != null)
        {
            var curDef = curType.Resolve();
            if (curDef == null || curDef.FullName == "System.Object") break;
            var curTypeArgs = GenericContext.ExtractTypeArgs(curType);
            var curCtx = new GenericContext(curTypeArgs, methodArgs);

            foreach (var m in curDef.Methods)
            {
                if (!m.IsStatic || !m.HasBody || !m.HasOverrides) continue;
                if (m.Parameters.Count != interfaceMethodDef.Parameters.Count ||
                    m.GenericParameters.Count != interfaceMethodDef.GenericParameters.Count)
                    continue;

                foreach (var ov in m.Overrides)
                {
                    if (ov.Name != interfaceMethodDef.Name) continue;
                    var ovDecl = ov.DeclaringType.Resolve();
                    if (ovDecl == null || ovDecl.FullName != expectedIfaceFullName) continue;

                    var ovResolved = ov.Resolve();
                    if (ovResolved == null || ovResolved.Parameters.Count != interfaceMethodDef.Parameters.Count) continue;

                    var ovSubstDecl = curCtx.Substitute(ov.DeclaringType);
                    var ovCtx = new GenericContext(GenericContext.ExtractTypeArgs(ovSubstDecl), methodArgs);
                    if (FormatStaticParamSignature(ovResolved, ovCtx) == expectedSigKey)
                        return new SpecializedMethod(m, curTypeArgs, methodArgs);
                }
            }

            if (curDef.IsValueType) break;
            curType = curDef.BaseType != null ? curCtx.Substitute(curDef.BaseType) : null;
        }

        // 2. 隐式公共静态实现（按名称 + 泛型元数 + 替换后参数签名精确匹配）
        curType = constrainedType;
        while (curType != null)
        {
            var curDef = curType.Resolve();
            if (curDef == null || curDef.FullName == "System.Object") break;
            var curTypeArgs = GenericContext.ExtractTypeArgs(curType);
            var curCtx = new GenericContext(curTypeArgs, methodArgs);

            foreach (var m in curDef.Methods)
            {
                if (!m.IsStatic || !m.IsPublic || !m.HasBody) continue;
                if (m.Name != interfaceMethodDef.Name ||
                    m.Parameters.Count != interfaceMethodDef.Parameters.Count ||
                    m.GenericParameters.Count != interfaceMethodDef.GenericParameters.Count)
                    continue;

                if (FormatStaticParamSignature(m, curCtx) == expectedSigKey)
                    return new SpecializedMethod(m, curTypeArgs, methodArgs);
            }

            if (curDef.IsValueType) break;
            curType = curDef.BaseType != null ? curCtx.Substitute(curDef.BaseType) : null;
        }

        // 3. 回退到接口 static virtual 默认实现
        if (interfaceMethodDef.HasBody && !interfaceMethodDef.IsAbstract)
            return new SpecializedMethod(interfaceMethodDef, ifaceTypeArgs, methodArgs);

        return null;
    }

    private static string FormatStaticParamSignature(MethodDefinition method, GenericContext ctx)
    {
        if (method.Parameters.Count == 0) return string.Empty;
        var parts = new string[method.Parameters.Count];
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            var pt = ctx.Substitute(method.Parameters[i].ParameterType);
            parts[i] = pt.FullName;
        }
        return string.Join(",", parts);
    }

    /// <summary>解析 constrained. &lt;ValueType&gt; callvirt &lt;Interface/Object.Method&gt; 的具体值类型实现方法。</summary>
    public static MethodDefinition? FindConstrainedImpl(TypeDefinition valueTypeDef, MethodDefinition targetMethod)
    {
        if (targetMethod.DeclaringType.IsInterface)
        {
            var explicitImpl = FindExplicitInterfaceMethod(
                valueTypeDef, targetMethod.DeclaringType.FullName, targetMethod.Name, targetMethod.Parameters.Count, targetMethod);
            if (explicitImpl != null) return explicitImpl;

            // 泛型接口（如 IEquatable<T>.Equals(T) / IComparable<T>.CompareTo(T)）：
            // 优先匹配参数类型不是 System.Object 的强类型重载，避免误命中 Object.Equals(object)
            if (targetMethod.Parameters.Count == 1 && targetMethod.Parameters[0].ParameterType.FullName != "System.Object")
            {
                foreach (var m in valueTypeDef.Methods)
                {
                    if (!m.IsStatic && m.HasBody && m.Name == targetMethod.Name && m.Parameters.Count == 1
                        && m.Parameters[0].ParameterType.FullName != "System.Object")
                        return m;
                }
            }
        }
        // 非接口虚分派（如 Object.Equals(object) / ToString()）：必须匹配完整参数签名，
        // 不能只按名称+参数个数选第一个重载（例如 DateOnly.Equals(DateOnly) 与 Equals(object)）。
        var cur = valueTypeDef;
        while (cur != null && cur.FullName != "System.Object")
        {
            foreach (var m in cur.Methods)
            {
                if (m.IsStatic || !m.HasBody || m.Name != targetMethod.Name || m.Parameters.Count != targetMethod.Parameters.Count)
                    continue;
                bool match = true;
                for (int i = 0; i < m.Parameters.Count; i++)
                {
                    if (m.Parameters[i].ParameterType.FullName != targetMethod.Parameters[i].ParameterType.FullName)
                    {
                        match = false;
                        break;
                    }
                }
                if (match) return m;
            }
            cur = cur.BaseType?.Resolve();
        }
        return null;
    }

    /// <summary>查找非基元结构体自定义的 override GetHashCode() 方法（供零装箱 GenericGetHashCode 直接调用）。</summary>
    public static SpecializedMethod? FindDirectStructHashCode(TypeReference typeRef)
    {
        if (!typeRef.IsValueType || typeRef.IsPrimitive) return null;
        var def = typeRef.Resolve();
        if (def == null || def.IsEnum || def.IsPrimitive) return null;
        var m = def.Methods.FirstOrDefault(x =>
            !x.IsStatic && !x.IsAbstract && !x.HasGenericParameters && x.HasBody &&
            x.Name == "GetHashCode" && x.Parameters.Count == 0 &&
            x.ReturnType.MetadataType == MetadataType.Int32);
        return m != null ? new SpecializedMethod(m, GenericContext.ExtractTypeArgs(typeRef), []) : null;
    }

    /// <summary>查找结构体或密封类实现的强类型 Equals(T) 方法（供零装箱 GenericEquals 直接调用）。</summary>
    public static SpecializedMethod? FindDirectEquatableEquals(TypeReference typeRef)
    {
        if (typeRef.IsPrimitive || typeRef.MetadataType == MetadataType.String) return null;
        var def = typeRef.Resolve();
        if (def == null || def.IsEnum || def.IsPrimitive || def.IsInterface || def.FullName == "System.Object") return null;
        var tArgs = GenericContext.ExtractTypeArgs(typeRef);
        var tCtx = new GenericContext(tArgs, []);
        var targetKey = GenericContext.FormatTypeKey(typeRef);
        foreach (var m in def.Methods)
        {
            if (m.IsStatic || m.IsAbstract || m.HasGenericParameters || !m.HasBody) continue;
            if (!def.IsValueType && m.IsVirtual && !m.IsFinal) continue;
            if (m.Name != "Equals" || m.Parameters.Count != 1 || m.ReturnType.MetadataType != MetadataType.Boolean) continue;
            var pt = tCtx.Substitute(m.Parameters[0].ParameterType);
            if (GenericContext.FormatTypeKey(pt) == targetKey)
                return new SpecializedMethod(m, tArgs, []);
        }
        return null;
    }

    /// <summary>查找结构体或具体类实现的强类型 CompareTo(T) 方法（供零装箱 GenericCompare 直接调用）。</summary>
    public static SpecializedMethod? FindDirectComparableCompareTo(TypeReference typeRef)
    {
        if (typeRef.IsPrimitive || typeRef.MetadataType == MetadataType.String) return null;
        var def = typeRef.Resolve();
        if (def == null || def.IsEnum || def.IsPrimitive || def.IsInterface) return null;
        var tArgs = GenericContext.ExtractTypeArgs(typeRef);
        var tCtx = new GenericContext(tArgs, []);
        var targetKey = GenericContext.FormatTypeKey(typeRef);
        var curDef = def;
        var curArgs = tArgs;
        while (curDef != null && curDef.FullName != "System.Object")
        {
            var curCtx = new GenericContext(curArgs, []);
            foreach (var m in curDef.Methods)
            {
                if (m.IsStatic || m.IsAbstract || m.HasGenericParameters || !m.HasBody) continue;
                if (m.Name != "CompareTo" || m.Parameters.Count != 1 || m.ReturnType.MetadataType != MetadataType.Int32) continue;
                var pt = curCtx.Substitute(m.Parameters[0].ParameterType);
                if (GenericContext.FormatTypeKey(pt) == targetKey)
                    return new SpecializedMethod(m, curArgs, []);
            }
            if (curDef.BaseType == null) break;
            var concreteBase = curCtx.Substitute(curDef.BaseType);
            curArgs = GenericContext.ExtractTypeArgs(concreteBase);
            curDef = concreteBase.Resolve();
        }
        return null;
    }
}
