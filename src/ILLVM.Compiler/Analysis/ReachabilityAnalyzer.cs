using ILLVM.Compiler.Toolchain;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>可达性分析（Tree-Shaking）结果，包含最终需要编译的全部特化方法、类型、静态字段及外部原生库。</summary>
public sealed class ReachabilityResult
{
    public required SpecializedMethod EntryPoint { get; init; }
    public List<SpecializedMethod> ManagedMethods { get; } = new();
    public List<SpecializedMethod> StaticConstructors { get; } = new();
    public List<SpecializedMethod> ModuleInitializers { get; } = new();
    public List<SpecializedMethod> InterfaceCalls { get; } = new();
    public List<MethodDefinition> PInvokeMethods { get; } = new();
    public List<SpecializedType> ReachableTypes { get; } = new();
    public List<TypeReference> BoxedValueTypes { get; } = new();
    public List<(FieldDefinition Field, TypeReference ConcreteDeclType, TypeReference ConcreteFieldType)> StaticFields { get; } = new();
    public HashSet<string> NativeLibraries { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<(string Name, byte[] Data)> EmbeddedResources { get; } = new();
    public bool NeedsTypeNames { get; set; }
    public HashSet<string> ReachableMethodKeys { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ConstructedTypeKeys { get; } = new(StringComparer.Ordinal);
    public HashSet<string> CalledVirtualSignatureKeys { get; } = new(StringComparer.Ordinal);
    public ReflectionReachability Reflection { get; } = new();
    public FeatureSwitchEvaluator? FeatureSwitches { get; init; }
}

/// <summary>受限静态反射（闭世界按调用点字面量与特性精准裁剪）可达性元数据。</summary>
public sealed class ReflectionReachability
{
    public bool NeedsProperties { get; set; }
    public bool NeedsFields { get; set; }
    public bool NeedsConstructors { get; set; }
    public bool NeedsMethods { get; set; }
    public bool NeedsActivator { get; set; }
    public bool HasDynamicProperties { get; set; }
    public bool HasDynamicFields { get; set; }
    public bool HasDynamicConstructors { get; set; }
    public bool HasDynamicMethods { get; set; }
    public bool HasDynamicActivator { get; set; }
    public HashSet<string> LiteralTypeKeys { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> PropertyNamesByType { get; } = new(StringComparer.Ordinal);
    public HashSet<string> AllPropertiesTypes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> FieldNamesByType { get; } = new(StringComparer.Ordinal);
    public HashSet<string> AllFieldsTypes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<string>> MethodNamesByType { get; } = new(StringComparer.Ordinal);
    public HashSet<string> AllMethodsTypes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ConstructorTypes { get; } = new(StringComparer.Ordinal);
    public HashSet<string> DynamicPropertyNames { get; } = new(StringComparer.Ordinal);
    public HashSet<string> DynamicFieldNames { get; } = new(StringComparer.Ordinal);
    public HashSet<string> DynamicMethodNames { get; } = new(StringComparer.Ordinal);
    public List<(SpecializedType Owner, PropertyDefinition Prop, TypeReference PropType)> RetainedProperties { get; } = new();
    public List<(SpecializedType Owner, FieldDefinition Field, TypeReference FieldType)> RetainedFields { get; } = new();
    public List<(SpecializedType Owner, MethodDefinition Ctor)> RetainedConstructors { get; } = new();
    public List<(SpecializedType Owner, MethodDefinition Method)> RetainedMethods { get; } = new();
}

/// <summary>
/// 静态可达性分析器（Tree-Shaking + 泛型实例化发现）：
/// 从入口点 Main 出发，广度优先遍历所有实际调用到的方法、类型、静态构造函数、虚方法覆写及 P/Invoke 声明，
/// 未使用的标准库代码不会被编译进最终原生二进制。
/// </summary>
public static class ReachabilityAnalyzer
{
    public static ReachabilityResult Analyze(
        AssemblyDefinition mainAssembly,
        IReadOnlyDictionary<string, bool>? featureSwitches = null,
        TargetPlatform? target = null)
    {
        var entryDef = mainAssembly.EntryPoint
            ?? FindMainMethod(mainAssembly)
            ?? throw new InvalidOperationException("No entry point (Main method) found in assembly.");

        var featureEval = new FeatureSwitchEvaluator(featureSwitches, target);
        var entry = new SpecializedMethod(entryDef, [], []);
        var result = new ReachabilityResult { EntryPoint = entry, FeatureSwitches = featureEval };
        var visitedAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenResourceNames = new HashSet<string>(StringComparer.Ordinal);
        var pendingModuleInits = new List<SpecializedMethod>();
        void CollectAssemblyAssets(AssemblyDefinition asm)
        {
            if (!visitedAssemblies.Add(asm.Name.Name)) return;
            foreach (var aref in asm.MainModule.AssemblyReferences)
            {
                if (aref.Name.Equals("ILLVM.CoreLib", StringComparison.OrdinalIgnoreCase) ||
                    aref.Name.Equals("mscorlib", StringComparison.OrdinalIgnoreCase) ||
                    aref.Name.Equals("System.Runtime", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    var dep = asm.MainModule.AssemblyResolver.Resolve(aref);
                    if (dep != null) CollectAssemblyAssets(dep);
                }
                catch { }
            }
            foreach (var res in asm.MainModule.Resources)
            {
                if (res is EmbeddedResource er && seenResourceNames.Add(er.Name))
                    result.EmbeddedResources.Add((er.Name, er.GetResourceData()));
            }
            var modType = asm.MainModule.GetType("<Module>");
            if (modType != null)
            {
                foreach (var m in modType.Methods)
                {
                    if (m.IsConstructor && m.IsStatic && m.HasBody)
                        pendingModuleInits.Add(new SpecializedMethod(m, [], []));
                }
            }
        }
        CollectAssemblyAssets(mainAssembly);

        var visitedMethods = new HashSet<string>();
        var visitedPInvokes = new HashSet<string>();
        var visitedTypes = new HashSet<string>();
        var constructedTypes = new HashSet<string>();
        var visitedStaticFields = new HashSet<string>();
        var visitedCctors = new HashSet<string>();
        var visitedIfaceCalls = new HashSet<string>();
        var visitedVirtualCalls = new HashSet<string>();
        var calledVirtuals = new List<(string BaseDeclFullName, string SigKey)>();
        var visitedDeferredInstanceCalls = new HashSet<string>();
        var pendingInstanceCalls = new List<(string BaseDeclFullName, SpecializedMethod Call)>();
        var visitedBoxedTypes = new HashSet<string>();
        var concreteClasses = new List<SpecializedType>();
        var boxedValueSpecs = new List<SpecializedType>();
        var retainedReflMemberKeys = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<SpecializedMethod>();

        void EnqueueMethod(SpecializedMethod m)
        {
            if (visitedMethods.Add(m.Key))
            {
                result.ReachableMethodKeys.Add(m.Key);
                queue.Enqueue(m);
            }
        }

        static bool DerivesFrom(TypeDefinition? sub, string baseFullName)
        {
            var c = sub;
            while (c != null)
            {
                if (c.FullName == baseFullName) return true;
                c = c.BaseType?.Resolve();
            }
            return false;
        }

        void EnqueueVirtualOverride(SpecializedType concreteType, string baseDeclFullName, string sigKey)
        {
            if (!DerivesFrom(concreteType.Definition, baseDeclFullName))
                return;
            var cur = concreteType;
            while (cur != null)
            {
                foreach (var m in cur.Definition.Methods)
                {
                    if (m.IsVirtual && !m.IsStatic && !m.IsAbstract && !m.HasGenericParameters && m.HasBody
                        && !InterfaceDispatchResolver.IsPrivateExplicitInterfaceImpl(m)
                        && TypeLayoutEngine.GetVirtualSignatureKey(m, cur.Context) == sigKey)
                    {
                        EnqueueMethod(new SpecializedMethod(m, cur.TypeArgs, []));
                        return;
                    }
                }
                if (cur.Definition.BaseType == null || cur.Definition.BaseType.FullName == "System.Object")
                    break;
                var nextRef = cur.Context.Substitute(cur.Definition.BaseType);
                var nextDef = nextRef.Resolve();
                cur = nextDef != null ? new SpecializedType(nextDef, GenericContext.ExtractTypeArgs(nextRef)) : null;
            }
        }

        void EnqueueObjectVirtualOverride(SpecializedType concreteType, SpecializedMethod objCall)
        {
            var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(objCall.Definition, objCall.Context);
            EnqueueVirtualOverride(concreteType, "System.Object", sigKey);
        }

        void EnqueueGenericVirtualOverride(SpecializedType concreteType, SpecializedMethod gvmCall)
        {
            var gvmDef = gvmCall.Definition;
            if (!DerivesFrom(concreteType.Definition, gvmDef.DeclaringType.FullName))
                return;
            var expectedSig = TypeLayoutEngine.GetVirtualSignatureKey(gvmDef, gvmCall.Context);
            var cur = concreteType;
            while (cur != null)
            {
                foreach (var m in cur.Definition.Methods)
                {
                    if (m.IsVirtual && !m.IsStatic && !m.IsAbstract && m.HasBody &&
                        m.HasGenericParameters &&
                        m.GenericParameters.Count == gvmCall.MethodArgs.Length &&
                        m.Name == gvmDef.Name &&
                        m.Parameters.Count == gvmDef.Parameters.Count &&
                        !InterfaceDispatchResolver.IsPrivateExplicitInterfaceImpl(m))
                    {
                        var candCtx = new GenericContext(cur.TypeArgs, gvmCall.MethodArgs);
                        if (TypeLayoutEngine.GetVirtualSignatureKey(m, candCtx) == expectedSig)
                        {
                            EnqueueMethod(new SpecializedMethod(m, cur.TypeArgs, gvmCall.MethodArgs));
                            return;
                        }
                    }
                }
                if (cur.Definition.BaseType == null || cur.Definition.BaseType.FullName == "System.Object")
                    break;
                var nextRef = cur.Context.Substitute(cur.Definition.BaseType);
                var nextDef = nextRef.Resolve();
                cur = nextDef != null ? new SpecializedType(nextDef, GenericContext.ExtractTypeArgs(nextRef)) : null;
            }
        }

        void EnqueueInterfaceImpl(SpecializedType concreteType, SpecializedMethod ifaceCall)
        {
            var ifaceDef = ifaceCall.Definition;
            var ifaceFullName = ifaceDef.DeclaringType.FullName;
            if (!InterfaceDispatchResolver.ImplementsInterface(concreteType, ifaceFullName, ifaceCall.TypeArgs))
                return;
            var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(ifaceDef, ifaceCall.Context);
            var impl = InterfaceDispatchResolver.FindInterfaceImpl(
                concreteType, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs,
                sigKey, ifaceDef.Name, ifaceDef.Parameters.Count);
            if (impl != null && impl.Definition.HasBody)
                EnqueueMethod(impl);
        }

        void EnsureStaticCtor(TypeDefinition def, TypeReference[] typeArgs)
        {
            var cctor = def.Methods.FirstOrDefault(m => m.IsStatic && m.IsConstructor && m.HasBody);
            if (cctor != null)
            {
                var specCctor = new SpecializedMethod(cctor, typeArgs, []);
                if (visitedCctors.Add(specCctor.Key))
                {
                    result.StaticConstructors.Add(specCctor);
                    EnqueueMethod(specCctor);
                }
            }
        }

        void RegisterType(TypeReference? typeRef, bool allowSystemObject = false)
        {
            if (typeRef == null) return;
            if (typeRef is PinnedType pinned) { RegisterType(pinned.ElementType); return; }
            if (typeRef is RequiredModifierType reqMod) { RegisterType(reqMod.ElementType); return; }
            if (typeRef is OptionalModifierType optMod) { RegisterType(optMod.ElementType); return; }
            if (typeRef is ByReferenceType byRef) { RegisterType(byRef.ElementType); return; }
            if (typeRef is PointerType ptr) { RegisterType(ptr.ElementType); return; }
            if (typeRef is ArrayType arr) { RegisterType(arr.ElementType); return; }
            if (typeRef is FunctionPointerType fnPtr)
            {
                RegisterType(fnPtr.ReturnType);
                foreach (var p in fnPtr.Parameters)
                    RegisterType(p.ParameterType);
                return;
            }

            if (typeRef.IsPrimitive ||
                typeRef.FullName is "System.Void" or "System.String" or "System.ValueType" or "System.Array" ||
                (!allowSystemObject && typeRef.FullName == "System.Object"))
                return;

            if (typeRef is GenericParameter) return;
            var def = typeRef.Resolve();
            if (def == null || def.IsEnum) return;

            var typeArgs = GenericContext.ExtractTypeArgs(typeRef);
            if (def.HasGenericParameters && typeArgs.Length != def.GenericParameters.Count)
                return;
            foreach (var ta in typeArgs)
            {
                if (TypeLayoutEngine.IsOpenGeneric(ta))
                    return;
            }
            var spec = new SpecializedType(def, typeArgs);
            if (!visitedTypes.Add(spec.Key)) return;

            result.ReachableTypes.Add(spec);

            foreach (var ta in typeArgs)
                RegisterType(ta);

            if (def.BaseType != null && def.BaseType.FullName != "System.Object" && def.BaseType.FullName != "System.ValueType")
                RegisterType(spec.Context.Substitute(def.BaseType));

            foreach (var f in def.Fields)
            {
                if (!f.IsStatic)
                    RegisterType(spec.Context.Substitute(f.FieldType));
            }

            // 值类型的静态构造函数可能在 default(T) 访问成员时触发；引用类型的 .cctor 仅在构造、访问静态字段或调用静态方法时按需入队。
            if (def.IsValueType)
                EnsureStaticCtor(def, typeArgs);

            // 运行时直接分配的内部类型（System.Type / System.Reflection.Runtime*）自动标记为已构造类型
            if (def.FullName == "System.Type" || def.FullName.StartsWith("System.Reflection.Runtime", StringComparison.Ordinal))
                MarkTypeConstructed(spec);
        }

        void MarkTypeConstructed(SpecializedType spec)
        {
            var def = spec.Definition;
            if ((def.IsValueType || def.IsInterface || def.IsAbstract) && def.FullName != "System.Type")
                return;
            if (!constructedTypes.Add(spec.Key))
                return;

            result.ConstructedTypeKeys.Add(spec.Key);
            EnsureStaticCtor(def, spec.TypeArgs);
            concreteClasses.Add(spec);

            for (int vIdx = 0; vIdx < calledVirtuals.Count; vIdx++)
                EnqueueVirtualOverride(spec, calledVirtuals[vIdx].BaseDeclFullName, calledVirtuals[vIdx].SigKey);

            for (int dIdx = 0; dIdx < pendingInstanceCalls.Count; dIdx++)
            {
                if (DerivesFrom(def, pendingInstanceCalls[dIdx].BaseDeclFullName))
                    EnqueueMethod(pendingInstanceCalls[dIdx].Call);
            }

            if (DerivesFrom(def, "System.Exception"))
            {
                result.CalledVirtualSignatureKeys.Add("get_Message()");
                result.CalledVirtualSignatureKeys.Add("ToString()");
                EnqueueVirtualOverride(spec, "System.Exception", "get_Message()");
                EnqueueVirtualOverride(spec, "System.Object", "ToString()");
            }

            var finalizeSpec = InterfaceDispatchResolver.FindFinalizeMethod(spec);
            if (finalizeSpec != null)
                EnqueueMethod(finalizeSpec);

            // 栈分配对象的确定性清理与迭代器状态机在 ARC 归零时需调用 Dispose，确保其可达。
            var disposeSpec = InterfaceDispatchResolver.FindDisposeMethod(spec);
            if (disposeSpec != null)
                EnqueueMethod(disposeSpec);

            for (int i = 0; i < result.InterfaceCalls.Count; i++)
            {
                var ic = result.InterfaceCalls[i];
                if (ic.Definition.DeclaringType.IsInterface)
                    EnqueueInterfaceImpl(spec, ic);
                else if (ic.Definition.DeclaringType.FullName == "System.Object")
                    EnqueueObjectVirtualOverride(spec, ic);
                else if (ic.Definition.HasGenericParameters)
                    EnqueueGenericVirtualOverride(spec, ic);
            }
        }

        void MarkTypeRefConstructed(TypeReference? typeRef)
        {
            if (typeRef == null) return;
            RegisterType(typeRef, allowSystemObject: true);
            var def = typeRef.Resolve();
            if (def == null || def.IsEnum) return;
            var tArgs = GenericContext.ExtractTypeArgs(typeRef);
            if (def.HasGenericParameters && tArgs.Length != def.GenericParameters.Count) return;
            foreach (var ta in tArgs)
                if (TypeLayoutEngine.IsOpenGeneric(ta)) return;
            MarkTypeConstructed(new SpecializedType(def, tArgs));
        }

        void RegisterBoxedValueType(TypeReference vt)
        {
            if (vt is GenericInstanceType git && git.ElementType.FullName == "System.Nullable`1" && git.GenericArguments.Count == 1)
                vt = git.GenericArguments[0];
            if (!vt.IsValueType) return;
            var key = GenericContext.FormatTypeKey(vt);
            if (!visitedBoxedTypes.Add(key)) return;
            result.BoxedValueTypes.Add(vt);
            RegisterType(vt);
            var vtDef = vt.Resolve();
            if (vtDef == null) return;
            var spec = new SpecializedType(vtDef, GenericContext.ExtractTypeArgs(vt));
            boxedValueSpecs.Add(spec);
            foreach (var m in vtDef.Methods)
            {
                if (!m.IsStatic && !m.IsAbstract && !m.HasGenericParameters && m.HasBody)
                {
                    if ((m.Name == "ToString" && m.Parameters.Count == 0) ||
                        (m.Name == "GetHashCode" && m.Parameters.Count == 0) ||
                        (m.Name == "Equals" && m.Parameters.Count == 1))
                        EnqueueMethod(new SpecializedMethod(m, spec.TypeArgs, []));
                }
            }
            for (int i = 0; i < result.InterfaceCalls.Count; i++)
                if (result.InterfaceCalls[i].Definition.DeclaringType.IsInterface)
                    EnqueueInterfaceImpl(spec, result.InterfaceCalls[i]);
        }

        foreach (var modInit in pendingModuleInits)
        {
            result.ModuleInitializers.Add(modInit);
            EnqueueMethod(modInit);
        }
        EnqueueMethod(entry);

        do
        {
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var def = current.Definition;
            var ctx = current.Context;

            if (def.IsPInvokeImpl || HasDllImportAttribute(def))
            {
                if (visitedPInvokes.Add(def.FullName))
                {
                    result.PInvokeMethods.Add(def);
                    var dll = GetPInvokeDllName(def);
                    if (!string.IsNullOrEmpty(dll) && !dll.Equals("illvm_runtime", StringComparison.OrdinalIgnoreCase))
                    {
                        result.NativeLibraries.Add(dll);
                        foreach (var p in def.Parameters)
                        {
                            if (p.ParameterType.FullName == "System.Text.StringBuilder")
                            {
                                var sbDef = p.ParameterType.Resolve();
                                if (sbDef != null)
                                {
                                    RegisterType(sbDef);
                                    foreach (var m in sbDef.Methods)
                                    {
                                        if ((m.Name == "get_Capacity" && m.Parameters.Count == 0) ||
                                            (m.Name == "ToString" && m.Parameters.Count == 0) ||
                                            (m.Name == "Clear" && m.Parameters.Count == 0) ||
                                            (m.Name == "Append" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.String))
                                        {
                                            EnqueueMethod(new SpecializedMethod(m, [], []));
                                        }
                                    }
                                }
                            }
                        }
                    }
                    var ep = GetPInvokeEntryPoint(def);
                    if (ep.StartsWith("illvm_tcp_", StringComparison.Ordinal) ||
                        ep.StartsWith("illvm_pal_tcp_", StringComparison.Ordinal) ||
                        ep.StartsWith("illvm_sock_", StringComparison.Ordinal) ||
                        ep.StartsWith("illvm_pal_sock_", StringComparison.Ordinal) ||
                        ep.StartsWith("illvm_dns_", StringComparison.Ordinal) ||
                        ep.StartsWith("illvm_pal_dns_", StringComparison.Ordinal))
                        result.NativeLibraries.Add("ws2_32");
                }
                continue;
            }

            if (!def.HasBody)
                continue;

            result.ManagedMethods.Add(current);

            // 若方法本身是被常量折叠的 [FeatureSwitchDefinition] / OperatingSystem.Is*() getter，
            // 方法体将被直接折叠为 ret i1 0/1，无需扫描其内部实现或拉入其依赖项。
            if (featureEval.TryEvaluateConstantBoolCall(def).HasValue)
                continue;

            var reachableOffsets = featureEval.ComputeReachableOffsets(def);

            if (def.HasThis)
                RegisterType(MakeConcreteDeclaringType(def.DeclaringType, current.TypeArgs));
            RegisterType(ctx.Substitute(def.ReturnType));
            foreach (var p in def.Parameters)
                RegisterType(ctx.Substitute(p.ParameterType));
            foreach (var v in def.Body.Variables)
                RegisterType(ctx.Substitute(v.VariableType));

            if (def.Body.HasExceptionHandlers)
            {
                foreach (var eh in def.Body.ExceptionHandlers)
                {
                    if (eh.CatchType != null && (reachableOffsets == null || (eh.HandlerStart != null && reachableOffsets.Contains(eh.HandlerStart.Offset))))
                        RegisterType(ctx.Substitute(eh.CatchType));
                }
            }

            TypeReference? constrainedType = null;
            foreach (var instr in def.Body.Instructions)
            {
                if (reachableOffsets != null && !reachableOffsets.Contains(instr.Offset))
                {
                    constrainedType = null;
                    continue;
                }
                if (instr.OpCode.Code == Code.Constrained && instr.Operand is TypeReference cTypeRef)
                {
                    constrainedType = ctx.Substitute(cTypeRef);
                    RegisterType(constrainedType);
                    continue;
                }

                if (instr.OpCode.Code is Code.Stelem_Ref or Code.Stelem_Any)
                {
                    var intrinsicsType = def.Module.TypeSystem.Object.Resolve()?.Module.GetType("System.Runtime.CompilerServices.CompilerIntrinsics");
                    var throwMismatch = intrinsicsType?.Methods.FirstOrDefault(m => m.IsStatic && m.Name == "ThrowArrayTypeMismatch");
                    if (throwMismatch != null)
                        EnqueueMethod(new SpecializedMethod(throwMismatch, [], []));
                }

                if (instr.Operand is MethodReference methodRef)
                {
                    var activeConstrained = constrainedType;
                    constrainedType = null;
                    if (ctx.Substitute(methodRef.DeclaringType) is ArrayType mdArr && mdArr.Rank >= 2)
                    {
                        RegisterType(mdArr.ElementType);
                        continue;
                    }
                    var resolved = methodRef.Resolve();
                    if (resolved != null)
                    {
                        // 编译期折叠的 [FeatureSwitchDefinition] / OperatingSystem.Is*() 调用将直接替换成常量 i32 0/1，
                        // 不入队目标 getter，也不触发其声明类型的 .cctor。
                        if (instr.OpCode.Code is Code.Call or Code.Callvirt &&
                            featureEval.TryEvaluateConstantBoolCall(resolved).HasValue)
                            continue;
                        var concreteDecl = ctx.Substitute(methodRef.DeclaringType);
                        var typeArgs = GenericContext.ExtractTypeArgs(concreteDecl);
                        TypeReference[] methodArgs = methodRef is GenericInstanceMethod gim
                            ? gim.GenericArguments.Select(ctx.Substitute).ToArray()
                            : [];

                        if (activeConstrained != null && resolved.IsStatic && resolved.DeclaringType.IsInterface)
                        {
                            var staticImpl = InterfaceDispatchResolver.FindStaticInterfaceImpl(activeConstrained, methodRef, resolved, ctx);
                            if (staticImpl != null)
                            {
                                EnqueueMethod(staticImpl);
                                continue;
                            }
                        }

                        if (activeConstrained != null && activeConstrained.IsValueType)
                        {
                            var vtDef = activeConstrained.Resolve();
                            if (vtDef != null)
                            {
                                var impl = InterfaceDispatchResolver.FindConstrainedImpl(vtDef, resolved);
                                if (impl != null)
                                {
                                    EnqueueMethod(new SpecializedMethod(impl, GenericContext.ExtractTypeArgs(activeConstrained), methodArgs));
                                    continue;
                                }
                            }
                        }

                        if (resolved.DeclaringType.FullName == "System.Activator" &&
                            resolved.Name == "CreateInstance" &&
                            methodArgs.Length == 1)
                        {
                            var targetT = methodArgs[0];
                            MarkTypeRefConstructed(targetT);
                            var tDef = targetT.Resolve();
                            if (tDef != null && !tDef.IsValueType && !tDef.IsAbstract && !tDef.IsInterface)
                            {
                                var ctor = tDef.Methods.FirstOrDefault(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 0);
                                if (ctor != null)
                                    EnqueueMethod(new SpecializedMethod(ctor, GenericContext.ExtractTypeArgs(targetT), []));
                            }
                            continue;
                        }

                        if (resolved.DeclaringType.FullName == "System.Runtime.CompilerServices.CompilerIntrinsics" &&
                            methodArgs.Length == 1)
                        {
                            var keyT = methodArgs[0];
                            if (resolved.Name == "GenericGetHashCode")
                            {
                                var structHash = InterfaceDispatchResolver.FindDirectStructHashCode(keyT);
                                if (structHash != null)
                                    EnqueueMethod(structHash);
                                else if (!keyT.IsValueType && keyT.MetadataType != MetadataType.String)
                                {
                                    var objDef = resolved.Module.TypeSystem.Object.Resolve();
                                    var objHash = objDef?.Methods.FirstOrDefault(m => !m.IsStatic && m.Name == "GetHashCode" && m.Parameters.Count == 0);
                                    if (objHash != null)
                                    {
                                        var ifaceCall = new SpecializedMethod(objHash, [], []);
                                        if (visitedIfaceCalls.Add(ifaceCall.Key))
                                        {
                                            result.InterfaceCalls.Add(ifaceCall);
                                            var objSigKey = TypeLayoutEngine.GetVirtualSignatureKey(objHash, GenericContext.Empty);
                                            result.CalledVirtualSignatureKeys.Add(objSigKey);
                                            for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                                EnqueueObjectVirtualOverride(concreteClasses[cIdx], ifaceCall);
                                        }
                                        EnqueueMethod(ifaceCall);
                                    }
                                }
                            }
                            else if (resolved.Name == "GenericEquals")
                            {
                                if (keyT is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
                                    keyT = ngit.GenericArguments[0];
                                var directEq = InterfaceDispatchResolver.FindDirectEquatableEquals(keyT);
                                if (directEq != null)
                                    EnqueueMethod(directEq);
                                else if (!keyT.IsValueType && keyT.MetadataType != MetadataType.String)
                                {
                                    var objDef = resolved.Module.TypeSystem.Object.Resolve();
                                    var objEq = objDef?.Methods.FirstOrDefault(m => !m.IsStatic && m.Name == "Equals" && m.Parameters.Count == 1);
                                    if (objEq != null)
                                    {
                                        var ifaceCall = new SpecializedMethod(objEq, [], []);
                                        if (visitedIfaceCalls.Add(ifaceCall.Key))
                                        {
                                            result.InterfaceCalls.Add(ifaceCall);
                                            var objSigKey = TypeLayoutEngine.GetVirtualSignatureKey(objEq, GenericContext.Empty);
                                            result.CalledVirtualSignatureKeys.Add(objSigKey);
                                            for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                                EnqueueObjectVirtualOverride(concreteClasses[cIdx], ifaceCall);
                                        }
                                        EnqueueMethod(ifaceCall);
                                    }
                                }
                            }
                            else if (resolved.Name == "GenericCompare")
                            {
                                if (keyT is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
                                    keyT = ngit.GenericArguments[0];
                                var directCmp = InterfaceDispatchResolver.FindDirectComparableCompareTo(keyT);
                                if (directCmp != null)
                                {
                                    EnqueueMethod(directCmp);
                                }
                                else if (!keyT.IsValueType && keyT.MetadataType != MetadataType.String)
                                {
                                    var helperDef = resolved.Module.GetType("System.Collections.Generic.ComparerHelpers");
                                    var helperMethod = helperDef?.Methods.FirstOrDefault(m => m.IsStatic && m.Name == "CompareObjects" && m.Parameters.Count == 2);
                                    if (helperMethod != null)
                                        EnqueueMethod(new SpecializedMethod(helperMethod, [], []));
                                }
                                else
                                {
                                    var throwMethod = resolved.DeclaringType.Methods.FirstOrDefault(m => m.Name == "ThrowNotComparable");
                                    if (throwMethod != null)
                                        EnqueueMethod(new SpecializedMethod(throwMethod, [], []));
                                }
                            }
                        }

                        if (instr.OpCode.Code == Code.Newobj &&
                            resolved.DeclaringType.FullName == "System.String" &&
                            resolved.Parameters.Count == 4)
                        {
                            var helper = resolved.DeclaringType.Methods.FirstOrDefault(m => m.Name == "CreateFromSByte");
                            if (helper != null)
                                EnqueueMethod(new SpecializedMethod(helper, [], []));
                        }

                        if (resolved.DeclaringType.FullName == "System.Type" &&
                            resolved.Name is "get_Name" or "get_FullName" or "get_Namespace" or "ToString")
                        {
                            result.NeedsTypeNames = true;
                        }

                        if (resolved.Name == "get_Method" &&
                            (resolved.DeclaringType.FullName is "System.Delegate" or "System.MulticastDelegate"))
                        {
                            var rmi = resolved.DeclaringType.Module.GetType("System.Reflection.RuntimeMethodInfo");
                            if (rmi != null) RegisterType(rmi);
                        }

                        bool isTypeInfoGetDeclared = resolved.DeclaringType.FullName == "System.Reflection.TypeInfo" && resolved.Name == "GetDeclaredMethod";
                        if (def.DeclaringType.FullName != "System.Type" &&
                            ((resolved.DeclaringType.FullName == "System.Type" &&
                              resolved.Name is "GetProperty" or "GetProperties" or "GetField" or "GetFields"
                                  or "GetMethod" or "GetMethods" or "GetConstructor" or "GetConstructors")
                             || isTypeInfoGetDeclared))
                        {
                            result.NeedsTypeNames = true;
                            var (litTypeKey, litName) = TryPeekReflectionArgs(instr, ctx);
                            string runtimeClass = resolved.Name switch
                            {
                                "GetProperty" or "GetProperties" => "System.Reflection.RuntimePropertyInfo",
                                "GetField" or "GetFields" => "System.Reflection.RuntimeFieldInfo",
                                "GetConstructor" or "GetConstructors" => "System.Reflection.RuntimeConstructorInfo",
                                _ => "System.Reflection.RuntimeMethodInfo"
                            };
                            var rtInfo = resolved.DeclaringType.Module.GetType(runtimeClass);
                            if (rtInfo != null) RegisterType(rtInfo);

                            switch (resolved.Name)
                            {
                                case "GetProperty":
                                    result.Reflection.NeedsProperties = true;
                                    if (litTypeKey != null && litName != null)
                                    {
                                        if (!result.Reflection.PropertyNamesByType.TryGetValue(litTypeKey, out var set))
                                            result.Reflection.PropertyNamesByType[litTypeKey] = set = new(StringComparer.Ordinal);
                                        set.Add(litName);
                                    }
                                    else if (litTypeKey != null) result.Reflection.AllPropertiesTypes.Add(litTypeKey);
                                    else if (litName != null) result.Reflection.DynamicPropertyNames.Add(litName);
                                    else result.Reflection.HasDynamicProperties = true;
                                    break;
                                case "GetProperties":
                                    result.Reflection.NeedsProperties = true;
                                    if (litTypeKey != null) result.Reflection.AllPropertiesTypes.Add(litTypeKey);
                                    else result.Reflection.HasDynamicProperties = true;
                                    break;
                                case "GetField":
                                    result.Reflection.NeedsFields = true;
                                    if (litTypeKey != null && litName != null)
                                    {
                                        if (!result.Reflection.FieldNamesByType.TryGetValue(litTypeKey, out var set))
                                            result.Reflection.FieldNamesByType[litTypeKey] = set = new(StringComparer.Ordinal);
                                        set.Add(litName);
                                    }
                                    else if (litTypeKey != null) result.Reflection.AllFieldsTypes.Add(litTypeKey);
                                    else if (litName != null) result.Reflection.DynamicFieldNames.Add(litName);
                                    else result.Reflection.HasDynamicFields = true;
                                    break;
                                case "GetFields":
                                    result.Reflection.NeedsFields = true;
                                    if (litTypeKey != null) result.Reflection.AllFieldsTypes.Add(litTypeKey);
                                    else result.Reflection.HasDynamicFields = true;
                                    break;
                                case "GetConstructor" or "GetConstructors":
                                    result.Reflection.NeedsConstructors = true;
                                    if (litTypeKey != null) result.Reflection.ConstructorTypes.Add(litTypeKey);
                                    else result.Reflection.HasDynamicConstructors = true;
                                    break;
                                case "GetMethod" or "GetDeclaredMethod":
                                    result.Reflection.NeedsMethods = true;
                                    if (litTypeKey != null && litName != null)
                                    {
                                        if (!result.Reflection.MethodNamesByType.TryGetValue(litTypeKey, out var set))
                                            result.Reflection.MethodNamesByType[litTypeKey] = set = new(StringComparer.Ordinal);
                                        set.Add(litName);
                                    }
                                    else if (litTypeKey != null) result.Reflection.AllMethodsTypes.Add(litTypeKey);
                                    else if (litName != null) result.Reflection.DynamicMethodNames.Add(litName);
                                    else result.Reflection.HasDynamicMethods = true;
                                    break;
                                case "GetMethods":
                                    result.Reflection.NeedsMethods = true;
                                    if (litTypeKey != null) result.Reflection.AllMethodsTypes.Add(litTypeKey);
                                    else result.Reflection.HasDynamicMethods = true;
                                    break;
                            }
                        }

                        if (resolved.DeclaringType.FullName == "System.Activator" &&
                            resolved.Name == "CreateInstance" &&
                            resolved.Parameters.Count == 1 &&
                            resolved.Parameters[0].ParameterType.FullName == "System.Type")
                        {
                            result.Reflection.NeedsActivator = true;
                            result.Reflection.NeedsConstructors = true;
                            var (litTypeKey, _) = TryPeekReflectionArgs(instr, ctx);
                            if (litTypeKey != null) result.Reflection.ConstructorTypes.Add(litTypeKey);
                            else result.Reflection.HasDynamicActivator = true;
                        }

                        if (instr.OpCode.Code == Code.Newobj)
                            MarkTypeRefConstructed(concreteDecl);
                        else if (resolved.HasThis)
                            RegisterType(concreteDecl);
                        else if (resolved.IsStatic)
                        {
                            RegisterType(concreteDecl);
                            var declDef = concreteDecl.Resolve();
                            if (declDef != null)
                                EnsureStaticCtor(declDef, typeArgs);
                        }

                        if ((resolved.DeclaringType.IsInterface && !resolved.IsStatic) ||
                            (resolved.DeclaringType.FullName == "System.Object" && resolved.IsVirtual &&
                             (instr.OpCode.Code == Code.Callvirt || instr.OpCode.Code == Code.Ldvirtftn)))
                        {
                            var ifaceCall = new SpecializedMethod(resolved, typeArgs, methodArgs);
                            if (visitedIfaceCalls.Add(ifaceCall.Key))
                            {
                                result.InterfaceCalls.Add(ifaceCall);
                                if (resolved.DeclaringType.IsInterface)
                                {
                                    for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                        EnqueueInterfaceImpl(concreteClasses[cIdx], ifaceCall);
                                    for (int bIdx = 0; bIdx < boxedValueSpecs.Count; bIdx++)
                                        EnqueueInterfaceImpl(boxedValueSpecs[bIdx], ifaceCall);
                                    var arrHelper = ResolveArrayInterfaceHelper(ifaceCall);
                                    if (arrHelper != null)
                                        EnqueueMethod(arrHelper);
                                    var stringDef = entry.Definition.Module.TypeSystem.String.Resolve();
                                    if (stringDef != null)
                                        EnqueueInterfaceImpl(new SpecializedType(stringDef, Array.Empty<TypeReference>()), ifaceCall);
                                }
                                else if (resolved.DeclaringType.FullName == "System.Object")
                                {
                                    var objSigKey = TypeLayoutEngine.GetVirtualSignatureKey(ifaceCall.Definition, ifaceCall.Context);
                                    result.CalledVirtualSignatureKeys.Add(objSigKey);
                                    for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                        EnqueueObjectVirtualOverride(concreteClasses[cIdx], ifaceCall);
                                }
                            }
                            if ((resolved.DeclaringType.FullName == "System.Object" || resolved.DeclaringType.IsInterface) && resolved.HasBody && !resolved.IsAbstract)
                                EnqueueMethod(ifaceCall);
                        }
                        else
                        {
                            var specCall = new SpecializedMethod(resolved, typeArgs, methodArgs);
                            if ((instr.OpCode.Code == Code.Callvirt || instr.OpCode.Code == Code.Ldvirtftn) &&
                                resolved.IsVirtual && !resolved.IsFinal && !resolved.IsStatic &&
                                resolved.HasGenericParameters &&
                                !resolved.DeclaringType.IsValueType &&
                                !resolved.DeclaringType.IsInterface && resolved.DeclaringType.FullName != "System.Object")
                            {
                                if (visitedIfaceCalls.Add(specCall.Key))
                                {
                                    result.InterfaceCalls.Add(specCall);
                                    for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                        EnqueueGenericVirtualOverride(concreteClasses[cIdx], specCall);
                                }
                            }
                            else if ((instr.OpCode.Code == Code.Callvirt || instr.OpCode.Code == Code.Ldvirtftn) &&
                                resolved.IsVirtual && !resolved.IsFinal && !resolved.IsStatic &&
                                !resolved.HasGenericParameters &&
                                !resolved.DeclaringType.IsSealed && !resolved.DeclaringType.IsValueType &&
                                !resolved.DeclaringType.IsInterface && resolved.DeclaringType.FullName != "System.Object")
                            {
                                var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(resolved, specCall.Context);
                                result.CalledVirtualSignatureKeys.Add(sigKey);
                                var vKey = $"{resolved.DeclaringType.FullName}::{sigKey}";
                                if (visitedVirtualCalls.Add(vKey))
                                {
                                    calledVirtuals.Add((resolved.DeclaringType.FullName, sigKey));
                                    for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                        EnqueueVirtualOverride(concreteClasses[cIdx], resolved.DeclaringType.FullName, sigKey);
                                }
                            }
                            if (!resolved.IsAbstract)
                            {
                                bool canDeferInstanceCall =
                                    instr.OpCode.Code is Code.Call or Code.Callvirt &&
                                    resolved.HasThis &&
                                    !resolved.IsConstructor &&
                                    !resolved.DeclaringType.IsValueType &&
                                    !resolved.DeclaringType.IsInterface &&
                                    resolved.DeclaringType.FullName is not ("System.Object" or "System.String" or "System.Array") &&
                                    !TypeLayoutEngine.IsDelegateType(resolved.DeclaringType);

                                if (canDeferInstanceCall)
                                {
                                    bool anyConstructed = false;
                                    string declFull = resolved.DeclaringType.FullName;
                                    for (int cIdx = 0; cIdx < concreteClasses.Count; cIdx++)
                                    {
                                        if (DerivesFrom(concreteClasses[cIdx].Definition, declFull))
                                        {
                                            anyConstructed = true;
                                            break;
                                        }
                                    }
                                    if (anyConstructed)
                                    {
                                        EnqueueMethod(specCall);
                                    }
                                    else if (visitedDeferredInstanceCalls.Add(specCall.Key))
                                    {
                                        pendingInstanceCalls.Add((declFull, specCall));
                                    }
                                }
                                else
                                {
                                    EnqueueMethod(specCall);
                                }
                            }
                        }
                    }
                }
                else if (instr.Operand is FieldReference fieldRef)
                {
                    var resolved = fieldRef.Resolve();
                    if (resolved != null)
                    {
                        var concreteDecl = ctx.Substitute(fieldRef.DeclaringType);
                        var fieldCtx = new GenericContext(GenericContext.ExtractTypeArgs(concreteDecl), []);
                        var concreteFieldType = fieldCtx.Substitute(resolved.FieldType);

                        RegisterType(concreteDecl);
                        RegisterType(concreteFieldType);

                        if (resolved.IsStatic)
                        {
                            var sfKey = $"{GenericContext.FormatTypeKey(concreteDecl)}::{resolved.Name}";
                            if (visitedStaticFields.Add(sfKey))
                                result.StaticFields.Add((resolved, concreteDecl, concreteFieldType));

                            // 基元类型（如 Boolean.TrueString）与 String.Empty 会被 RegisterType 跳过，
                            // 此处显式确保其静态构造函数 (.cctor) 入队初始化。
                            var declDef = concreteDecl.Resolve();
                            if (declDef != null)
                                EnsureStaticCtor(declDef, GenericContext.ExtractTypeArgs(concreteDecl));
                        }
                    }
                }
                else if (instr.Operand is TypeReference typeRef)
                {
                    var concreteTr = ctx.Substitute(typeRef);
                    if (instr.OpCode.Code == Code.Ldtoken)
                        result.Reflection.LiteralTypeKeys.Add(GenericContext.FormatTypeKey(concreteTr));
                    RegisterType(concreteTr);
                    if (instr.OpCode.Code is Code.Box or Code.Unbox or Code.Unbox_Any)
                    {
                        bool isZeroBoxNullCheck = instr.OpCode.Code == Code.Box &&
                            instr.Operand is GenericParameter &&
                            instr.Next?.OpCode.Code is Code.Brtrue or Code.Brtrue_S or Code.Brfalse or Code.Brfalse_S;
                        if (!isZeroBoxNullCheck && !ILLVM.Compiler.Validation.ILValidator.IsZeroBoxEnumHasFlag(instr) && concreteTr.IsValueType)
                            RegisterBoxedValueType(concreteTr);
                    }
                }
                else if (instr.Operand is CallSite callSite)
                {
                    RegisterType(ctx.Substitute(callSite.ReturnType));
                    foreach (var p in callSite.Parameters)
                        RegisterType(ctx.Substitute(p.ParameterType));
                }
            }
        }

        if (result.Reflection.NeedsProperties || result.Reflection.NeedsFields
            || result.Reflection.NeedsConstructors || result.Reflection.NeedsMethods || result.Reflection.NeedsActivator)
        {
            CollectReflectionMembers(result, concreteClasses, retainedReflMemberKeys, EnqueueMethod, t => RegisterType(t), MarkTypeConstructed);
        }
        } while (queue.Count > 0);

        return result;
    }

    private static (string? TypeKey, string? LiteralName) TryPeekReflectionArgs(Instruction callInstr, GenericContext ctx)
    {
        string? typeKey = null;
        string? litName = null;
        var cur = callInstr.Previous;
        for (int step = 0; step < 6 && cur != null; step++, cur = cur.Previous)
        {
            if (litName == null && cur.OpCode.Code == Code.Ldstr && cur.Operand is string s)
                litName = s;
            if (typeKey == null && cur.OpCode.Code == Code.Call && cur.Operand is MethodReference mr
                && mr.DeclaringType.FullName == "System.Type" && mr.Name == "GetTypeFromHandle"
                && cur.Previous?.OpCode.Code == Code.Ldtoken && cur.Previous.Operand is TypeReference tr)
            {
                typeKey = GenericContext.FormatTypeKey(ctx.Substitute(tr));
            }
        }
        return (typeKey, litName);
    }

    private static int GetDynamicallyAccessedMemberMask(TypeDefinition def)
    {
        int mask = 0;
        foreach (var ca in def.CustomAttributes)
        {
            if (ca.AttributeType.FullName == "System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembersAttribute"
                && ca.ConstructorArguments.Count > 0 && ca.ConstructorArguments[0].Value is int v)
                mask |= v;
        }
        return mask;
    }

    private static void CollectReflectionMembers(
        ReachabilityResult result,
        List<SpecializedType> concreteClasses,
        HashSet<string> retainedReflMemberKeys,
        Action<SpecializedMethod> enqueueMethod,
        Action<TypeReference> registerType,
        Action<SpecializedType> markConstructed)
    {
        var refl = result.Reflection;
        var reflTargets = result.ReachableTypes;
        for (int i = 0; i < reflTargets.Count; i++)
        {
            var spec = reflTargets[i];
            var def = spec.Definition;
            bool isAnonymousType = def.Name.StartsWith("<>f__AnonymousType", StringComparison.Ordinal);
            if (def.IsInterface || (def.Name.StartsWith("<", StringComparison.Ordinal) && !isAnonymousType))
                continue;

            string typeKey = GenericContext.FormatTypeKey(MakeConcreteDeclaringType(def, spec.TypeArgs));
            int damMask = GetDynamicallyAccessedMemberMask(def);
            bool isExplicitType = refl.LiteralTypeKeys.Contains(typeKey) || damMask != 0;
            var rootDecl = def;
            while (rootDecl.DeclaringType != null) rootDecl = rootDecl.DeclaringType;
            bool isSystemType = rootDecl.Namespace.StartsWith("System", StringComparison.Ordinal)
                             || rootDecl.Namespace.StartsWith("Microsoft", StringComparison.Ordinal);
            if (isSystemType && !isExplicitType)
                continue;

            if (refl.NeedsProperties)
            {
                bool allProps = refl.AllPropertiesTypes.Contains(typeKey)
                             || (damMask & (0x0200 | 0x0400)) != 0
                             || (refl.HasDynamicProperties && (isExplicitType || !isSystemType));
                refl.PropertyNamesByType.TryGetValue(typeKey, out var literalNames);
                var curDef = def;
                var curCtx = spec.Context;
                var curTypeArgs = spec.TypeArgs;
                while (curDef != null && curDef.FullName != "System.Object")
                {
                    foreach (var prop in curDef.Properties)
                    {
                        if (prop.HasParameters) continue;
                        if (curDef != def && (prop.GetMethod?.IsStatic == true || prop.SetMethod?.IsStatic == true)) continue;
                        bool keep = allProps
                            || (literalNames != null && literalNames.Contains(prop.Name))
                            || refl.DynamicPropertyNames.Contains(prop.Name);
                        if (!keep) continue;
                        string key = $"P:{typeKey}::{prop.Name}";
                        if (!retainedReflMemberKeys.Add(key)) continue;
                        var propType = curCtx.Substitute(prop.PropertyType);
                        registerType(propType);
                        if (prop.GetMethod != null && !prop.GetMethod.IsAbstract)
                            enqueueMethod(new SpecializedMethod(prop.GetMethod, curTypeArgs, []));
                        if (prop.SetMethod != null && !prop.SetMethod.IsAbstract)
                            enqueueMethod(new SpecializedMethod(prop.SetMethod, curTypeArgs, []));
                        refl.RetainedProperties.Add((spec, prop, propType));
                    }
                    if (curDef.BaseType == null || curDef.BaseType.FullName == "System.Object")
                        break;
                    var baseRef = curCtx.Substitute(curDef.BaseType);
                    curDef = baseRef.Resolve();
                    curTypeArgs = GenericContext.ExtractTypeArgs(baseRef);
                    curCtx = new GenericContext(curTypeArgs, []);
                }
            }

            if (refl.NeedsFields)
            {
                bool allFields = refl.AllFieldsTypes.Contains(typeKey)
                              || (damMask & (0x0020 | 0x0040)) != 0
                              || (refl.HasDynamicFields && (isExplicitType || !isSystemType));
                refl.FieldNamesByType.TryGetValue(typeKey, out var literalNames);
                foreach (var field in def.Fields)
                {
                    if (field.HasConstant || field.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                    bool keep = allFields
                        || (literalNames != null && literalNames.Contains(field.Name))
                        || refl.DynamicFieldNames.Contains(field.Name);
                    if (!keep) continue;
                    string key = $"F:{typeKey}::{field.Name}";
                    if (!retainedReflMemberKeys.Add(key)) continue;
                    var fieldType = spec.Context.Substitute(field.FieldType);
                    registerType(fieldType);
                    refl.RetainedFields.Add((spec, field, fieldType));
                }
            }

            if (refl.NeedsConstructors || refl.NeedsActivator)
            {
                bool keepCtors = refl.ConstructorTypes.Contains(typeKey)
                              || (damMask & (0x0001 | 0x0002 | 0x0004)) != 0
                              || ((refl.HasDynamicConstructors || refl.HasDynamicActivator) && (isExplicitType || !isSystemType));
                if (keepCtors && !def.IsAbstract)
                {
                    markConstructed(spec);
                    foreach (var m in def.Methods)
                    {
                        if (!m.IsConstructor || m.IsStatic || !m.HasBody) continue;
                        string key = $"C:{typeKey}::{m.FullName}";
                        if (!retainedReflMemberKeys.Add(key)) continue;
                        enqueueMethod(new SpecializedMethod(m, spec.TypeArgs, []));
                        refl.RetainedConstructors.Add((spec, m));
                    }
                }
            }

            if (refl.NeedsMethods)
            {
                bool allMethods = refl.AllMethodsTypes.Contains(typeKey)
                               || (damMask & (0x0008 | 0x0010)) != 0
                               || (refl.HasDynamicMethods && (isExplicitType || !isSystemType));
                refl.MethodNamesByType.TryGetValue(typeKey, out var literalNames);
                foreach (var m in def.Methods)
                {
                    if (m.IsConstructor || m.HasGenericParameters || !m.HasBody || m.IsAbstract) continue;
                    if (m.IsSpecialName) continue;
                    bool keep = allMethods
                        || (literalNames != null && literalNames.Contains(m.Name))
                        || refl.DynamicMethodNames.Contains(m.Name);
                    if (!keep) continue;
                    string key = $"M:{typeKey}::{m.FullName}";
                    if (!retainedReflMemberKeys.Add(key)) continue;
                    enqueueMethod(new SpecializedMethod(m, spec.TypeArgs, []));
                    refl.RetainedMethods.Add((spec, m));
                }
            }
        }
    }

    private static TypeReference MakeConcreteDeclaringType(TypeDefinition decl, TypeReference[] typeArgs)
    {
        if (typeArgs.Length == 0) return decl;
        var git = new GenericInstanceType(decl);
        foreach (var ta in typeArgs)
            git.GenericArguments.Add(ta);
        return git;
    }

    public static bool HasDllImportAttribute(MethodDefinition method)
    {
        return method.CustomAttributes.Any(a =>
            a.AttributeType.FullName == "System.Runtime.InteropServices.DllImportAttribute");
    }

    public static string? GetPInvokeDllName(MethodDefinition method)
    {
        if (method.HasPInvokeInfo && method.PInvokeInfo.Module != null)
            return method.PInvokeInfo.Module.Name;

        var attr = method.CustomAttributes.FirstOrDefault(a =>
            a.AttributeType.FullName == "System.Runtime.InteropServices.DllImportAttribute");
        if (attr != null && attr.ConstructorArguments.Count > 0 && attr.ConstructorArguments[0].Value is string s)
            return s;

        return null;
    }

    public static string GetPInvokeEntryPoint(MethodDefinition method)
    {
        if (method.HasPInvokeInfo && !string.IsNullOrEmpty(method.PInvokeInfo.EntryPoint))
            return method.PInvokeInfo.EntryPoint;

        var attr = method.CustomAttributes.FirstOrDefault(a =>
            a.AttributeType.FullName == "System.Runtime.InteropServices.DllImportAttribute");
        if (attr != null)
        {
            foreach (var f in attr.Fields)
                if (f.Name == "EntryPoint" && f.Argument.Value is string ep && !string.IsNullOrEmpty(ep))
                    return ep;
            foreach (var p in attr.Properties)
                if (p.Name == "EntryPoint" && p.Argument.Value is string ep && !string.IsNullOrEmpty(ep))
                    return ep;
        }
        return method.Name;
    }

    public static bool IsExternalPInvoke(MethodDefinition method)
    {
        var dll = GetPInvokeDllName(method);
        return !string.IsNullOrEmpty(dll) && !dll.Equals("illvm_runtime", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsPInvokeUnicode(MethodDefinition method)
    {
        if (method.HasPInvokeInfo)
        {
            if (method.PInvokeInfo.IsCharSetUnicode || method.PInvokeInfo.IsCharSetAuto)
                return true;
            if (method.PInvokeInfo.IsCharSetAnsi)
                return false;
        }
        var attr = method.CustomAttributes.FirstOrDefault(a =>
            a.AttributeType.FullName == "System.Runtime.InteropServices.DllImportAttribute");
        if (attr != null)
        {
            foreach (var f in attr.Fields)
            {
                if (f.Name == "CharSet" && f.Argument.Value is int cs)
                    return cs == 3 || cs == 4; // Unicode=3, Auto=4
            }
            foreach (var p in attr.Properties)
            {
                if (p.Name == "CharSet" && p.Argument.Value is int cs)
                    return cs == 3 || cs == 4;
            }
        }
        var ep = GetPInvokeEntryPoint(method);
        return ep.Length > 1 && ep.EndsWith("W", StringComparison.Ordinal);
    }

    public enum PInvokeStringMarshalKind
    {
        Ansi,
        Utf16,
        Utf8
    }

    public static PInvokeStringMarshalKind GetStringMarshalKind(
        IMarshalInfoProvider? marshalProvider,
        ICustomAttributeProvider? attrProvider,
        bool defaultUnicode)
    {
        if (marshalProvider != null && marshalProvider.HasMarshalInfo && marshalProvider.MarshalInfo != null)
        {
            switch (marshalProvider.MarshalInfo.NativeType)
            {
                case NativeType.LPStr: return PInvokeStringMarshalKind.Ansi;
                case NativeType.LPWStr:
                case NativeType.LPTStr: return PInvokeStringMarshalKind.Utf16;
                case (NativeType)48: return PInvokeStringMarshalKind.Utf8;
            }
        }
        if (attrProvider != null && attrProvider.HasCustomAttributes)
        {
            var ma = attrProvider.CustomAttributes.FirstOrDefault(a =>
                a.AttributeType.FullName == "System.Runtime.InteropServices.MarshalAsAttribute");
            if (ma != null && ma.ConstructorArguments.Count > 0)
            {
                int val = ma.ConstructorArguments[0].Value switch
                {
                    int i => i,
                    short s => s,
                    _ => -1
                };
                if (val == 20) return PInvokeStringMarshalKind.Ansi;
                if (val == 21 || val == 22) return PInvokeStringMarshalKind.Utf16;
                if (val == 48) return PInvokeStringMarshalKind.Utf8;
            }
        }
        return defaultUnicode ? PInvokeStringMarshalKind.Utf16 : PInvokeStringMarshalKind.Ansi;
    }

    /// <summary>
    /// 为一维数组 T[]（runtime type_id -11/-12）解析 ECMA-335 隐式泛型集合接口的辅助方法。
    /// </summary>
    public static SpecializedMethod? ResolveArrayInterfaceHelper(SpecializedMethod ifaceCall)
    {
        var def = ifaceCall.Definition;
        if (!def.DeclaringType.IsInterface || ifaceCall.MethodArgs.Length != 0)
            return null;

        if (ifaceCall.TypeArgs.Length == 0 && def.DeclaringType.FullName == "System.Collections.IEnumerable" && def.Name == "GetEnumerator" && def.Parameters.Count == 0)
        {
            var ht = def.DeclaringType.Module.GetType("System.ArrayInterfaceHelpers");
            var hd = ht?.Methods.FirstOrDefault(m => m.Name == "GetNonGenericEnumerator" && m.IsStatic && m.HasBody);
            return hd != null ? new SpecializedMethod(hd, [], []) : null;
        }

        if (ifaceCall.TypeArgs.Length != 1)
            return null;

        string? helperName = (def.DeclaringType.FullName, def.Name, def.Parameters.Count) switch
        {
            ("System.Collections.Generic.IEnumerable`1", "GetEnumerator", 0) => "GetEnumerator",
            ("System.Collections.Generic.IReadOnlyCollection`1", "get_Count", 0) => "GetCount",
            ("System.Collections.Generic.ICollection`1", "get_Count", 0) => "GetCount",
            ("System.Collections.Generic.ICollection`1", "get_IsReadOnly", 0) => "GetIsReadOnly",
            ("System.Collections.Generic.ICollection`1", "Contains", 1) => "Contains",
            ("System.Collections.Generic.ICollection`1", "CopyTo", 2) => "CopyTo",
            ("System.Collections.Generic.ICollection`1", "Add", 1) => "ThrowReadOnly1",
            ("System.Collections.Generic.ICollection`1", "Clear", 0) => "ThrowReadOnly0",
            ("System.Collections.Generic.ICollection`1", "Remove", 1) => "ThrowReadOnlyBool1",
            ("System.Collections.Generic.IReadOnlyList`1", "get_Item", 1) => "GetItem",
            ("System.Collections.Generic.IList`1", "get_Item", 1) => "GetItem",
            ("System.Collections.Generic.IList`1", "set_Item", 2) => "SetItem",
            ("System.Collections.Generic.IList`1", "IndexOf", 1) => "IndexOf",
            ("System.Collections.Generic.IList`1", "Insert", 2) => "ThrowReadOnlyInsert",
            ("System.Collections.Generic.IList`1", "RemoveAt", 1) => "ThrowReadOnlyInt1",
            _ => null
        };
        if (helperName == null)
            return null;

        var helperType = def.DeclaringType.Module.GetType("System.ArrayInterfaceHelpers");
        var helperDef = helperType?.Methods.FirstOrDefault(m => m.Name == helperName && m.IsStatic && m.HasBody);
        if (helperDef == null)
            return null;

        return new SpecializedMethod(helperDef, [], ifaceCall.TypeArgs);
    }

    private static MethodDefinition? FindMainMethod(AssemblyDefinition assembly)
    {
        foreach (var type in assembly.MainModule.Types)
        {
            foreach (var method in type.Methods)
            {
                if (method.IsStatic && method.Name == "Main")
                    return method;
            }
        }
        return null;
    }
}
