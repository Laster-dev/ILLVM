using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// 受限静态反射元数据发射器：
/// 在 FinalizeTypeHelpers 阶段按需将 ReachabilityAnalyzer 裁剪保留的 PropertyInfo / FieldInfo / ConstructorInfo / MethodInfo
/// 发射为 .rdata 永生常量（refcount = -1，0 堆分配）与强类型静态 Thunk。
/// </summary>
internal static class ReflectionMetadataEmitter
{
    public static void EmitAll(IrModuleContext mod, ReachabilityResult reachability,
        bool emitProps, bool emitFields, bool emitCtors, bool emitMethods, bool emitActivator)
    {
        if (!emitProps && !emitFields && !emitCtors && !emitMethods && !emitActivator)
            return;

        var refl = reachability.Reflection;

        if (emitProps)
            EmitProperties(mod, refl);
        if (emitFields)
            EmitFields(mod, refl);
        if (emitCtors)
            EmitConstructors(mod, refl);
        if (emitMethods)
            EmitMethods(mod, refl);
        if (emitActivator)
            EmitActivator(mod, refl);
    }

    private static TypeReference MakeConcreteType(SpecializedType spec)
    {
        if (spec.TypeArgs.Length == 0) return spec.Definition;
        var git = new GenericInstanceType(spec.Definition);
        foreach (var ta in spec.TypeArgs) git.GenericArguments.Add(ta);
        return git;
    }

    private static string EmitBoxValue(IrModuleContext mod, StringBuilder sb, TypeReference valType, string valReg, string llvmType, ref int tmpId, bool retainStructFields)
    {
        if (!valType.IsValueType)
        {
            if (llvmType != "ptr")
            {
                var p = $"%rb_{tmpId++}";
                sb.AppendLine($"  {p} = inttoptr {llvmType} {valReg} to ptr");
                return p;
            }
            return valReg;
        }

        if (valType is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
        {
            var innerType = ngit.GenericArguments[0];
            var innerLlvm = mod.Types.MapType(innerType);
            var id = tmpId++;
            var hasVal = $"%rnhas_{id}";
            var resSlot = $"%rnres_{id}";
            var innerVal = $"%rniv_{id}";
            sb.AppendLine($"  {resSlot} = alloca ptr");
            sb.AppendLine($"  store ptr null, ptr {resSlot}");
            sb.AppendLine($"  {hasVal} = extractvalue {llvmType} {valReg}, 0");
            sb.AppendLine($"  br i1 {hasVal}, label %bb_rnbox_y_{id}, label %bb_rnbox_end_{id}");
            sb.AppendLine($"bb_rnbox_y_{id}:");
            sb.AppendLine($"  {innerVal} = extractvalue {llvmType} {valReg}, 1");
            var innerBoxed = EmitBoxValue(mod, sb, innerType, innerVal, innerLlvm, ref tmpId, retainStructFields);
            sb.AppendLine($"  store ptr {innerBoxed}, ptr {resSlot}");
            sb.AppendLine($"  br label %bb_rnbox_end_{id}");
            sb.AppendLine($"bb_rnbox_end_{id}:");
            var loadedRes = $"%rnbox_{id}";
            sb.AppendLine($"  {loadedRes} = load ptr, ptr {resSlot}");
            return loadedRes;
        }

        var box = mod.GetOrCreateBoxType(valType);
        var szPtr = $"%rsz_{tmpId++}";
        var szI64 = $"%rszi_{tmpId++}";
        var boxPtr = $"%rbox_{tmpId++}";
        var payPtr = $"%rpay_{tmpId++}";
        sb.AppendLine($"  {szPtr} = getelementptr {box.BoxLlvmType}, ptr null, i32 1");
        sb.AppendLine($"  {szI64} = ptrtoint ptr {szPtr} to i64");
        sb.AppendLine($"  {boxPtr} = call ptr @illvm_arc_alloc(i64 {szI64}, ptr {box.VTableGlobalName})");
        sb.AppendLine($"  {payPtr} = getelementptr inbounds {box.BoxLlvmType}, ptr {boxPtr}, i32 0, i32 1");
        sb.AppendLine($"  store {box.PayloadLlvmType} {valReg}, ptr {payPtr}");
        if (retainStructFields && mod.StructHasArcFields(valType))
        {
            EmitRetainStructOrNullableFields(mod, sb, valType, payPtr, ref tmpId);
        }
        return boxPtr;
    }

    private static bool IsNullableType(TypeReference t, out TypeReference innerType)
    {
        if (t is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
        {
            innerType = ngit.GenericArguments[0];
            return true;
        }
        innerType = null!;
        return false;
    }

    private static void EmitRetainStructOrNullableFields(IrModuleContext mod, StringBuilder sb, TypeReference structType, string structPtrExpr, ref int tmpId)
        => EmitStructOrNullableArcOp(mod, sb, structType, structPtrExpr, retain: true, ref tmpId);

    private static void EmitReleaseStructOrNullableFields(IrModuleContext mod, StringBuilder sb, TypeReference structType, string structPtrExpr, ref int tmpId)
        => EmitStructOrNullableArcOp(mod, sb, structType, structPtrExpr, retain: false, ref tmpId);

    private static void EmitStructOrNullableArcOp(IrModuleContext mod, StringBuilder sb, TypeReference structType, string structPtrExpr, bool retain, ref int tmpId)
    {
        var resolved = structType.Resolve();
        if (resolved == null || resolved.IsEnum) return;

        var layout = mod.Types.GetOrCreateLayout(structType);
        if (IsNullableType(structType, out var innerType))
        {
            if (!mod.StructHasArcFields(innerType)) return;
            var hasField = layout.InstanceFields.FirstOrDefault(f => f.Field.Name == "_hasValue");
            var valField = layout.InstanceFields.FirstOrDefault(f => f.Field.Name == "_value");
            if (hasField == null || valField == null) return;

            int id = tmpId++;
            string tag = retain ? "ret" : "rel";
            sb.AppendLine($"  %rn_hp_{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {hasField.LlvmFieldIndex}");
            sb.AppendLine($"  %rn_hv_{id} = load {hasField.LlvmType}, ptr %rn_hp_{id}");
            string cond = $"%rn_hv_{id}";
            if (hasField.LlvmType != "i1")
            {
                cond = $"%rn_hc_{id}";
                sb.AppendLine($"  {cond} = icmp ne {hasField.LlvmType} %rn_hv_{id}, 0");
            }
            sb.AppendLine($"  br i1 {cond}, label %bb_rn_{tag}_y_{id}, label %bb_rn_{tag}_end_{id}");
            sb.AppendLine($"bb_rn_{tag}_y_{id}:");
            sb.AppendLine($"  %rn_vp_{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {valField.LlvmFieldIndex}");
            EmitStructOrNullableArcOp(mod, sb, innerType, $"%rn_vp_{id}", retain, ref tmpId);
            sb.AppendLine($"  br label %bb_rn_{tag}_end_{id}");
            sb.AppendLine($"bb_rn_{tag}_end_{id}:");
            return;
        }

        string arcFn = retain ? "@illvm_arc_retain" : "@illvm_arc_release";
        foreach (var f in layout.InstanceFields)
        {
            if (f.IsArcManaged)
            {
                int id = tmpId++;
                sb.AppendLine($"  %rsa_p_{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                sb.AppendLine($"  %rsa_v_{id} = load ptr, ptr %rsa_p_{id}");
                sb.AppendLine($"  call void {arcFn}(ptr %rsa_v_{id})");
            }
            else if (f.ConcreteFieldType.IsValueType && LlvmTypeMapper.IsAggregate(f.LlvmType))
            {
                int id = tmpId++;
                sb.AppendLine($"  %rsa_p_{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                EmitStructOrNullableArcOp(mod, sb, f.ConcreteFieldType, $"%rsa_p_{id}", retain, ref tmpId);
            }
        }

        if (layout.IsValueType && layout.InlineArrayLength > 1 && layout.InstanceFields.Count == 1)
        {
            var elem = layout.InstanceFields[0];
            bool isManaged = elem.IsArcManaged;
            bool isNestedStruct = !isManaged && elem.ConcreteFieldType.IsValueType && LlvmTypeMapper.IsAggregate(elem.LlvmType);
            if (isManaged || isNestedStruct)
            {
                for (int k = 0; k < layout.InlineArrayLength - 1; k++)
                {
                    int id = tmpId++;
                    sb.AppendLine($"  %rsa_ep_{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 1, i32 {k}");
                    if (isManaged)
                    {
                        sb.AppendLine($"  %rsa_ev_{id} = load ptr, ptr %rsa_ep_{id}");
                        sb.AppendLine($"  call void {arcFn}(ptr %rsa_ev_{id})");
                    }
                    else
                    {
                        EmitStructOrNullableArcOp(mod, sb, elem.ConcreteFieldType, $"%rsa_ep_{id}", retain, ref tmpId);
                    }
                }
            }
        }
    }

    private static string EmitUnboxOrPass(IrModuleContext mod, StringBuilder sb, TypeReference targetType, string ptrReg, out string llvmType, ref int tmpId)
    {
        llvmType = mod.Types.MapType(targetType);
        if (!targetType.IsValueType)
            return ptrReg;
        if (targetType is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
        {
            var innerType = ngit.GenericArguments[0];
            var id = tmpId++;
            var resSlot = $"%rnures_{id}";
            var isNull = $"%rnunull_{id}";
            sb.AppendLine($"  {resSlot} = alloca {llvmType}");
            sb.AppendLine($"  store {llvmType} zeroinitializer, ptr {resSlot}");
            sb.AppendLine($"  {isNull} = icmp eq ptr {ptrReg}, null");
            sb.AppendLine($"  br i1 {isNull}, label %bb_rnunbox_end_{id}, label %bb_rnunbox_y_{id}");
            sb.AppendLine($"bb_rnunbox_y_{id}:");
            var innerVal = EmitUnboxOrPass(mod, sb, innerType, ptrReg, out var innerLlvm, ref tmpId);
            var n1 = $"%rnu1_{id}";
            var n2 = $"%rnu2_{id}";
            sb.AppendLine($"  {n1} = insertvalue {llvmType} zeroinitializer, i1 true, 0");
            sb.AppendLine($"  {n2} = insertvalue {llvmType} {n1}, {innerLlvm} {innerVal}, 1");
            sb.AppendLine($"  store {llvmType} {n2}, ptr {resSlot}");
            sb.AppendLine($"  br label %bb_rnunbox_end_{id}");
            sb.AppendLine($"bb_rnunbox_end_{id}:");
            var loadedRes = $"%rnuout_{id}";
            sb.AppendLine($"  {loadedRes} = load {llvmType}, ptr {resSlot}");
            return loadedRes;
        }

        var box = mod.GetOrCreateBoxType(targetType);
        var payPtr = $"%rup_{tmpId++}";
        var val = $"%ruv_{tmpId++}";
        sb.AppendLine($"  {payPtr} = getelementptr inbounds {box.BoxLlvmType}, ptr {ptrReg}, i32 0, i32 1");
        sb.AppendLine($"  {val} = load {box.PayloadLlvmType}, ptr {payPtr}");
        return val;
    }

    private static string EmitReceiverArg(IrModuleContext mod, StringBuilder sb, SpecializedType owner, string objReg, ref int tmpId)
    {
        if (!owner.Definition.IsValueType)
            return objReg;
        var box = mod.GetOrCreateBoxType(MakeConcreteType(owner));
        var payPtr = $"%rthis_{tmpId++}";
        sb.AppendLine($"  {payPtr} = getelementptr inbounds {box.BoxLlvmType}, ptr {objReg}, i32 0, i32 1");
        return payPtr;
    }

    private static void EmitLookupDispatcher(IrModuleContext mod, string fnName, Dictionary<int, List<string>> itemsByTid)
    {
        var sb = mod.HelperFuncs;
        sb.AppendLine($"define internal ptr @{fnName}(i32 %tid) unnamed_addr {{");
        sb.AppendLine("entry:");
        if (itemsByTid.Count == 0)
        {
            sb.AppendLine("  %empty = call ptr @illvm_array_alloc(i32 0, i32 8, i32 1)");
            sb.AppendLine("  ret ptr %empty");
            sb.AppendLine("}");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("  switch i32 %tid, label %bb_empty [");
        foreach (var tid in itemsByTid.Keys)
            sb.AppendLine($"    i32 {tid}, label %bb_t_{tid}");
        sb.AppendLine("  ]");
        sb.AppendLine("bb_empty:");
        sb.AppendLine("  %empty = call ptr @illvm_array_alloc(i32 0, i32 8, i32 1)");
        sb.AppendLine("  ret ptr %empty");

        foreach (var (tid, syms) in itemsByTid)
        {
            sb.AppendLine($"bb_t_{tid}:");
            sb.AppendLine($"  %arr_{tid} = call ptr @illvm_array_alloc(i32 {syms.Count}, i32 8, i32 1)");
            for (int i = 0; i < syms.Count; i++)
            {
                long offset = 40 + (long)i * 8;
                sb.AppendLine($"  %p_{tid}_{i} = getelementptr inbounds i8, ptr %arr_{tid}, i64 {offset}");
                sb.AppendLine($"  store ptr {syms[i]}, ptr %p_{tid}_{i}");
            }
            sb.AppendLine($"  ret ptr %arr_{tid}");
        }
        sb.AppendLine("}");
        sb.AppendLine();
    }

    private static void EmitProperties(IrModuleContext mod, ReflectionReachability refl)
    {
        var rpiLayout = mod.Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimePropertyInfo");
        if (rpiLayout == null)
        {
            EmitLookupDispatcher(mod, "illvm_refl_get_properties", new());
            return;
        }

        // RuntimePropertyInfo: _declaringType(ptr), _name(ptr), _propertyType(ptr), _flags(i32), _getter(ptr), _setter(ptr)
        mod.TypeDefs.AppendLine("%IllvmPropertyInfoObject = type { %IllvmObjectHeader, ptr, ptr, ptr, i32, ptr, ptr }");
        var byTid = new Dictionary<int, List<string>>();
        int idx = 0;
        foreach (var (owner, prop, propType) in refl.RetainedProperties)
        {
            var ownerType = MakeConcreteType(owner);
            var (declGlobal, tid) = mod.GetOrCreateTypeGlobal(ownerType);
            var (propTypeGlobal, _) = mod.GetOrCreateTypeGlobal(propType);
            var nameSym = mod.InternString(prop.Name);

            var getM = prop.GetMethod;
            var setM = prop.SetMethod;
            bool canRead = getM != null && !getM.IsAbstract;
            bool canWrite = setM != null && !setM.IsAbstract;
            bool isPublic = (getM?.IsPublic == true) || (setM?.IsPublic == true);
            bool isStatic = (getM?.IsStatic == true) || (setM?.IsStatic == true);
            int flags = (canRead ? 1 : 0) | (canWrite ? 2 : 0) | (isPublic ? 4 : 0) | (isStatic ? 8 : 0);

            string getterSym = "null";
            if (canRead)
            {
                getterSym = $"@__refl_pget_{idx}";
                EmitPropertyGetterThunk(mod, getterSym.Substring(1), owner, getM!, propType);
            }

            string setterSym = "null";
            if (canWrite)
            {
                setterSym = $"@__refl_pset_{idx}";
                EmitPropertySetterThunk(mod, setterSym.Substring(1), owner, setM!, propType);
            }

            var objSym = $"@__illvm_rpi_{idx++}";
            mod.Globals.AppendLine($"{objSym} = internal constant %IllvmPropertyInfoObject {{ %IllvmObjectHeader {{ ptr {rpiLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr {declGlobal}, ptr {nameSym}, ptr {propTypeGlobal}, i32 {flags}, ptr {getterSym}, ptr {setterSym} }}");

            if (!byTid.TryGetValue(tid, out var list))
                byTid[tid] = list = new();
            list.Add(objSym);
        }

        EmitLookupDispatcher(mod, "illvm_refl_get_properties", byTid);
    }

    private static TypeReference[] ResolveDeclaringTypeArgs(SpecializedType owner, TypeDefinition declaringType)
    {
        if (owner.Definition.FullName == declaringType.FullName)
            return owner.TypeArgs;
        var curDef = owner.Definition;
        var curCtx = owner.Context;
        while (curDef != null && curDef.BaseType != null && curDef.BaseType.FullName != "System.Object")
        {
            var baseRef = curCtx.Substitute(curDef.BaseType);
            var baseDef = baseRef.Resolve();
            var baseArgs = GenericContext.ExtractTypeArgs(baseRef);
            if (baseDef != null && baseDef.FullName == declaringType.FullName)
                return baseArgs;
            curDef = baseDef;
            curCtx = new GenericContext(baseArgs, []);
        }
        return owner.TypeArgs;
    }

    private static void EmitPropertyGetterThunk(IrModuleContext mod, string fnName, SpecializedType owner, MethodDefinition getter, TypeReference propType)
    {
        var sb = new StringBuilder();
        var specGetter = new SpecializedMethod(getter, ResolveDeclaringTypeArgs(owner, getter.DeclaringType), []);
        var callee = mod.ResolveMethodSymbol(specGetter);
        var retLlvm = mod.Types.MapType(propType);

        sb.AppendLine($"define internal ptr @{fnName}(ptr %obj, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        int tmpId = 0;
        var args = new List<string>();
        if (!getter.IsStatic)
            args.Add($"ptr {EmitReceiverArg(mod, sb, owner, "%obj", ref tmpId)}");
        args.Add("ptr swifterror %eh.err");
        sb.AppendLine($"  %raw = call {retLlvm} @{callee}({string.Join(", ", args)})");
        sb.AppendLine("  %err.v = load ptr, ptr %eh.err");
        sb.AppendLine("  %err.b = icmp ne ptr %err.v, null");
        sb.AppendLine("  br i1 %err.b, label %bb_rpget_err, label %bb_rpget_ok");
        sb.AppendLine("bb_rpget_err:");
        sb.AppendLine("  ret ptr null");
        sb.AppendLine("bb_rpget_ok:");
        var boxed = EmitBoxValue(mod, sb, propType, "%raw", retLlvm, ref tmpId, retainStructFields: false);
        sb.AppendLine($"  ret ptr {boxed}");
        sb.AppendLine("}");
        sb.AppendLine();
        mod.HelperFuncs.Append(sb);
    }

    private static void EmitPropertySetterThunk(IrModuleContext mod, string fnName, SpecializedType owner, MethodDefinition setter, TypeReference propType)
    {
        var sb = new StringBuilder();
        var specSetter = new SpecializedMethod(setter, ResolveDeclaringTypeArgs(owner, setter.DeclaringType), []);
        var callee = mod.ResolveMethodSymbol(specSetter);

        sb.AppendLine($"define internal void @{fnName}(ptr %obj, ptr %val, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        int tmpId = 0;
        var valArg = EmitUnboxOrPass(mod, sb, propType, "%val", out var valLlvm, ref tmpId);
        var args = new List<string>();
        if (!setter.IsStatic)
            args.Add($"ptr {EmitReceiverArg(mod, sb, owner, "%obj", ref tmpId)}");
        args.Add($"{valLlvm} {valArg}");
        args.Add("ptr swifterror %eh.err");
        sb.AppendLine($"  call void @{callee}({string.Join(", ", args)})");
        sb.AppendLine("  ret void");
        sb.AppendLine("}");
        sb.AppendLine();
        mod.HelperFuncs.Append(sb);
    }

    private static void EmitFields(IrModuleContext mod, ReflectionReachability refl)
    {
        var rfiLayout = mod.Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimeFieldInfo");
        if (rfiLayout == null)
        {
            EmitLookupDispatcher(mod, "illvm_refl_get_fields", new());
            return;
        }

        mod.TypeDefs.AppendLine("%IllvmFieldInfoObject = type { %IllvmObjectHeader, ptr, ptr, ptr, i32, ptr, ptr }");
        var byTid = new Dictionary<int, List<string>>();
        int idx = 0;
        foreach (var (owner, field, fieldType) in refl.RetainedFields)
        {
            var ownerType = MakeConcreteType(owner);
            var (declGlobal, tid) = mod.GetOrCreateTypeGlobal(ownerType);
            var (fieldTypeGlobal, _) = mod.GetOrCreateTypeGlobal(fieldType);
            var nameSym = mod.InternString(field.Name);
            int flags = (field.IsPublic ? 1 : 0) | (field.IsStatic ? 2 : 0) | (field.IsInitOnly ? 4 : 0) | (field.IsPrivate ? 8 : 0);

            string getterSym = $"@__refl_fget_{idx}";
            string setterSym = $"@__refl_fset_{idx}";
            EmitFieldThunks(mod, idx, owner, ownerType, field, fieldType);

            var objSym = $"@__illvm_rfi_{idx++}";
            mod.Globals.AppendLine($"{objSym} = internal constant %IllvmFieldInfoObject {{ %IllvmObjectHeader {{ ptr {rfiLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr {declGlobal}, ptr {nameSym}, ptr {fieldTypeGlobal}, i32 {flags}, ptr {getterSym}, ptr {setterSym} }}");

            if (!byTid.TryGetValue(tid, out var list))
                byTid[tid] = list = new();
            list.Add(objSym);
        }

        EmitLookupDispatcher(mod, "illvm_refl_get_fields", byTid);
    }

    private static void EmitFieldThunks(IrModuleContext mod, int idx, SpecializedType owner, TypeReference ownerType, FieldDefinition field, TypeReference fieldType)
    {
        var fieldLlvm = mod.Types.MapType(fieldType);
        bool isArcRef = !fieldType.IsValueType && fieldLlvm == "ptr";
        bool hasStructArc = fieldType.IsValueType && mod.StructHasArcFields(fieldType);
        TypeLayoutInfo? ownerLayout = field.IsStatic ? null : mod.Types.GetOrCreateLayout(owner);
        FieldLayoutInfo? fieldLayout = null;
        if (ownerLayout != null)
            ownerLayout.FieldLookup.TryGetValue(field.Name, out fieldLayout);

        // Getter
        var sb = new StringBuilder();
        sb.AppendLine($"define internal ptr @__refl_fget_{idx}(ptr %obj, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        int tmpId = 0;
        if (field.IsStatic)
        {
            var sfSym = LlvmTypeMapper.MangleStaticFieldName(ownerType, field);
            sb.AppendLine($"  %v = load {fieldLlvm}, ptr {sfSym}");
            if (isArcRef) sb.AppendLine("  call void @illvm_arc_retain(ptr %v)");
            var boxed = EmitBoxValue(mod, sb, fieldType, "%v", fieldLlvm, ref tmpId, retainStructFields: true);
            sb.AppendLine($"  ret ptr {boxed}");
        }
        else if (fieldLayout != null && ownerLayout != null)
        {
            string basePtr = EmitReceiverArg(mod, sb, owner, "%obj", ref tmpId);
            sb.AppendLine($"  %fp = getelementptr inbounds {ownerLayout.LlvmTypeName}, ptr {basePtr}, i32 0, i32 {fieldLayout.LlvmFieldIndex}");
            sb.AppendLine($"  %v = load {fieldLlvm}, ptr %fp");
            if (isArcRef) sb.AppendLine("  call void @illvm_arc_retain(ptr %v)");
            var boxed = EmitBoxValue(mod, sb, fieldType, "%v", fieldLlvm, ref tmpId, retainStructFields: true);
            sb.AppendLine($"  ret ptr {boxed}");
        }
        else
        {
            sb.AppendLine("  ret ptr null");
        }
        sb.AppendLine("}");
        sb.AppendLine();

        // Setter
        sb.AppendLine($"define internal void @__refl_fset_{idx}(ptr %obj, ptr %val, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        tmpId = 0;
        if (field.IsStatic)
        {
            var sfSym = LlvmTypeMapper.MangleStaticFieldName(ownerType, field);
            var newVal = EmitUnboxOrPass(mod, sb, fieldType, "%val", out _, ref tmpId);
            if (isArcRef)
            {
                sb.AppendLine($"  %old = load ptr, ptr {sfSym}");
                sb.AppendLine($"  call void @illvm_arc_retain(ptr {newVal})");
                sb.AppendLine($"  store ptr {newVal}, ptr {sfSym}");
                sb.AppendLine("  call void @illvm_arc_release(ptr %old)");
            }
            else if (hasStructArc)
            {
                EmitStructArcFieldAssign(mod, sb, fieldType, fieldLlvm, sfSym, newVal, ref tmpId);
            }
            else
            {
                sb.AppendLine($"  store {fieldLlvm} {newVal}, ptr {sfSym}");
            }
        }
        else if (fieldLayout != null && ownerLayout != null)
        {
            string basePtr = EmitReceiverArg(mod, sb, owner, "%obj", ref tmpId);
            sb.AppendLine($"  %fp = getelementptr inbounds {ownerLayout.LlvmTypeName}, ptr {basePtr}, i32 0, i32 {fieldLayout.LlvmFieldIndex}");
            var newVal = EmitUnboxOrPass(mod, sb, fieldType, "%val", out _, ref tmpId);
            if (isArcRef)
            {
                sb.AppendLine("  %old = load ptr, ptr %fp");
                sb.AppendLine($"  call void @illvm_arc_retain(ptr {newVal})");
                sb.AppendLine($"  store ptr {newVal}, ptr %fp");
                sb.AppendLine("  call void @illvm_arc_release(ptr %old)");
            }
            else if (hasStructArc)
            {
                EmitStructArcFieldAssign(mod, sb, fieldType, fieldLlvm, "%fp", newVal, ref tmpId);
            }
            else
            {
                sb.AppendLine($"  store {fieldLlvm} {newVal}, ptr %fp");
            }
        }
        sb.AppendLine("  ret void");
        sb.AppendLine("}");
        sb.AppendLine();
        mod.HelperFuncs.Append(sb);
    }

    private static void EmitStructArcFieldAssign(IrModuleContext mod, StringBuilder sb, TypeReference fieldType, string fieldLlvm, string dstPtr, string newVal, ref int tmpId)
    {
        // Retain new struct ARC fields before releasing old struct ARC fields (safe for self-assignment & Nullable<StructWithArc>).
        int id = tmpId++;
        var oldVal = $"%rfs_old_{id}";
        var oldTmp = $"%rfs_otmp_{id}";
        var newTmp = $"%rfs_ntmp_{id}";
        sb.AppendLine($"  {oldVal} = load {fieldLlvm}, ptr {dstPtr}");
        sb.AppendLine($"  {oldTmp} = alloca {fieldLlvm}");
        sb.AppendLine($"  store {fieldLlvm} {oldVal}, ptr {oldTmp}");
        sb.AppendLine($"  {newTmp} = alloca {fieldLlvm}");
        sb.AppendLine($"  store {fieldLlvm} {newVal}, ptr {newTmp}");
        EmitRetainStructOrNullableFields(mod, sb, fieldType, newTmp, ref tmpId);
        sb.AppendLine($"  store {fieldLlvm} {newVal}, ptr {dstPtr}");
        EmitReleaseStructOrNullableFields(mod, sb, fieldType, oldTmp, ref tmpId);
    }

    private static void EmitConstructors(IrModuleContext mod, ReflectionReachability refl)
    {
        var rciLayout = mod.Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimeConstructorInfo");
        if (rciLayout == null)
        {
            EmitLookupDispatcher(mod, "illvm_refl_get_constructors", new());
            return;
        }

        // RuntimeConstructorInfo: _declaringType(ptr), _flags(i32), _paramCount(i32), _invoker(ptr), _parameters(ptr)
        mod.TypeDefs.AppendLine("%IllvmConstructorInfoObject = type { %IllvmObjectHeader, ptr, i32, i32, ptr, ptr }");
        // RuntimeParameterInfo: _parameterType(ptr), _name(ptr), _position(i32)
        var rpiParamLayout = mod.Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimeParameterInfo");
        string paramVTable = rpiParamLayout != null ? rpiParamLayout.VTableGlobalName : "null";
        mod.TypeDefs.AppendLine("%IllvmParameterInfoObject = type { %IllvmObjectHeader, ptr, ptr, i32 }");
        // 不可变 .rdata ParameterInfo 数组：与 IllvmArray 内存布局一致（header + length + elem_size + retain + release + data）
        mod.TypeDefs.AppendLine("%IllvmImmutableParamArray = type { %IllvmObjectHeader, i32, i32, ptr, ptr, [0 x ptr] }");
        mod.Globals.AppendLine("@__illvm_vtable_immutable_param_array = internal constant { ptr, i32, i32 } { ptr null, i32 -12, i32 0 }");
        var byTid = new Dictionary<int, List<string>>();
        int idx = 0;
        foreach (var (owner, ctor) in refl.RetainedConstructors)
        {
            var ownerType = MakeConcreteType(owner);
            var (declGlobal, tid) = mod.GetOrCreateTypeGlobal(ownerType);
            int flags = (ctor.IsPublic ? 1 : 0) | (ctor.IsPrivate ? 2 : 0);
            int paramCount = ctor.Parameters.Count;
            string invokerSym = $"@__refl_ctor_{idx}";
            EmitConstructorThunk(mod, invokerSym.Substring(1), owner, ctor);

            var paramSyms = new List<string>();
            for (int pi = 0; pi < ctor.Parameters.Count; pi++)
            {
                var pd = ctor.Parameters[pi];
                var pType = owner.Context.Substitute(pd.ParameterType);
                var (pTypeGlobal, _) = mod.GetOrCreateTypeGlobal(pType);
                var pNameSym = mod.InternString(pd.Name ?? string.Empty);
                string pSym = $"@__illvm_rpi_{idx}_{pi}";
                mod.Globals.AppendLine($"{pSym} = internal constant %IllvmParameterInfoObject {{ %IllvmObjectHeader {{ ptr {paramVTable}, i32 -1, i32 0 }}, ptr {pTypeGlobal}, ptr {pNameSym}, i32 {pi} }}");
                paramSyms.Add(pSym);
            }

            string paramsSym = "null";
            if (paramSyms.Count > 0)
            {
                paramsSym = $"@__illvm_ctor_params_{idx}";
                string elems = string.Join(", ", paramSyms.Select(p => $"ptr {p}"));
                mod.Globals.AppendLine($"{paramsSym} = internal constant {{ %IllvmObjectHeader, i32, i32, ptr, ptr, [{paramSyms.Count} x ptr] }} {{ %IllvmObjectHeader {{ ptr @__illvm_vtable_immutable_param_array, i32 -1, i32 0 }}, i32 {paramSyms.Count}, i32 8, ptr null, ptr null, [{paramSyms.Count} x ptr] [{elems}] }}");
            }

            var objSym = $"@__illvm_rci_{idx++}";
            mod.Globals.AppendLine($"{objSym} = internal constant %IllvmConstructorInfoObject {{ %IllvmObjectHeader {{ ptr {rciLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr {declGlobal}, i32 {flags}, i32 {paramCount}, ptr {invokerSym}, ptr {paramsSym} }}");

            if (!byTid.TryGetValue(tid, out var list))
                byTid[tid] = list = new();
            list.Add(objSym);
        }

        EmitLookupDispatcher(mod, "illvm_refl_get_constructors", byTid);
    }

    private static void EmitConstructorThunk(IrModuleContext mod, string fnName, SpecializedType owner, MethodDefinition ctor)
    {
        var sb = new StringBuilder();
        var specCtor = new SpecializedMethod(ctor, owner.TypeArgs, []);
        var callee = mod.ResolveMethodSymbol(specCtor);
        var layout = mod.Types.GetOrCreateLayout(owner);

        sb.AppendLine($"define internal ptr @{fnName}(ptr %args, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        int tmpId = 0;
        string instPtr;
        if (owner.Definition.IsValueType)
        {
            var box = mod.GetOrCreateBoxType(MakeConcreteType(owner));
            sb.AppendLine($"  %szp = getelementptr {box.BoxLlvmType}, ptr null, i32 1");
            sb.AppendLine("  %szi = ptrtoint ptr %szp to i64");
            sb.AppendLine($"  %inst = call ptr @illvm_arc_alloc(i64 %szi, ptr {box.VTableGlobalName})");
            sb.AppendLine($"  %pay = getelementptr inbounds {box.BoxLlvmType}, ptr %inst, i32 0, i32 1");
            instPtr = "%pay";
        }
        else
        {
            sb.AppendLine($"  %szp = getelementptr {layout.LlvmTypeName}, ptr null, i32 1");
            sb.AppendLine("  %szi = ptrtoint ptr %szp to i64");
            sb.AppendLine($"  %inst = call ptr @illvm_arc_alloc(i64 %szi, ptr {layout.VTableGlobalName})");
            instPtr = "%inst";
        }

        var callArgs = new List<string> { $"ptr {instPtr}" };
        for (int i = 0; i < ctor.Parameters.Count; i++)
        {
            var pType = owner.Context.Substitute(ctor.Parameters[i].ParameterType);
            long offset = 40 + (long)i * 8;
            sb.AppendLine($"  %ap_{i} = getelementptr inbounds i8, ptr %args, i64 {offset}");
            sb.AppendLine($"  %av_{i} = load ptr, ptr %ap_{i}");
            var argVal = EmitUnboxOrPass(mod, sb, pType, $"%av_{i}", out var argLlvm, ref tmpId);
            callArgs.Add($"{argLlvm} {argVal}");
        }
        callArgs.Add("ptr swifterror %eh.err");
        sb.AppendLine($"  call void @{callee}({string.Join(", ", callArgs)})");
        sb.AppendLine("  %err.v = load ptr, ptr %eh.err");
        sb.AppendLine("  %err.b = icmp ne ptr %err.v, null");
        sb.AppendLine("  br i1 %err.b, label %bb_rctor_err, label %bb_rctor_ok");
        sb.AppendLine("bb_rctor_err:");
        sb.AppendLine("  call void @illvm_arc_release(ptr %inst)");
        sb.AppendLine("  ret ptr null");
        sb.AppendLine("bb_rctor_ok:");
        sb.AppendLine("  ret ptr %inst");
        sb.AppendLine("}");
        sb.AppendLine();
        mod.HelperFuncs.Append(sb);
    }

    private static void EmitMethods(IrModuleContext mod, ReflectionReachability refl)
    {
        var rmiLayout = mod.Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimeMethodInfo");
        if (rmiLayout == null)
        {
            EmitLookupDispatcher(mod, "illvm_refl_get_methods", new());
            return;
        }

        var byTid = new Dictionary<int, List<string>>();
        int idx = 0;
        foreach (var (owner, method) in refl.RetainedMethods)
        {
            var ownerType = MakeConcreteType(owner);
            var (declGlobal, tid) = mod.GetOrCreateTypeGlobal(ownerType);
            var retType = owner.Context.Substitute(method.ReturnType);
            var (retGlobal, _) = mod.GetOrCreateTypeGlobal(retType);
            var nameSym = mod.InternString(method.Name);
            int flags = (method.IsPublic ? 1 : 0) | (method.IsStatic ? 2 : 0) | (method.IsPrivate ? 4 : 0);
            int paramCount = method.Parameters.Count;
            string invokerSym = $"@__refl_minv_{idx}";
            EmitMethodThunk(mod, invokerSym.Substring(1), owner, method, retType);

            var objSym = $"@__illvm_rmet_{idx++}";
            mod.Globals.AppendLine($"{objSym} = internal constant %IllvmMethodInfoObject {{ %IllvmObjectHeader {{ ptr {rmiLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr {declGlobal}, ptr {nameSym}, ptr {retGlobal}, i32 {flags}, i32 {paramCount}, ptr {invokerSym} }}");

            if (!byTid.TryGetValue(tid, out var list))
                byTid[tid] = list = new();
            list.Add(objSym);
        }

        EmitLookupDispatcher(mod, "illvm_refl_get_methods", byTid);
    }

    private static void EmitMethodThunk(IrModuleContext mod, string fnName, SpecializedType owner, MethodDefinition method, TypeReference retType)
    {
        var sb = new StringBuilder();
        var specMethod = new SpecializedMethod(method, owner.TypeArgs, []);
        var callee = mod.ResolveMethodSymbol(specMethod);
        bool isVoid = retType.MetadataType == MetadataType.Void;
        var retLlvm = isVoid ? "void" : mod.Types.MapType(retType);

        sb.AppendLine($"define internal ptr @{fnName}(ptr %obj, ptr %args, ptr swifterror %eh.err) unnamed_addr {{");
        sb.AppendLine("entry:");
        int tmpId = 0;
        var callArgs = new List<string>();
        if (!method.IsStatic)
            callArgs.Add($"ptr {EmitReceiverArg(mod, sb, owner, "%obj", ref tmpId)}");
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            var pType = owner.Context.Substitute(method.Parameters[i].ParameterType);
            long offset = 40 + (long)i * 8;
            sb.AppendLine($"  %ap_{i} = getelementptr inbounds i8, ptr %args, i64 {offset}");
            sb.AppendLine($"  %av_{i} = load ptr, ptr %ap_{i}");
            var argVal = EmitUnboxOrPass(mod, sb, pType, $"%av_{i}", out var argLlvm, ref tmpId);
            callArgs.Add($"{argLlvm} {argVal}");
        }
        callArgs.Add("ptr swifterror %eh.err");
        if (isVoid)
        {
            sb.AppendLine($"  call void @{callee}({string.Join(", ", callArgs)})");
            sb.AppendLine("  ret ptr null");
        }
        else
        {
            sb.AppendLine($"  %raw = call {retLlvm} @{callee}({string.Join(", ", callArgs)})");
            sb.AppendLine("  %err.v = load ptr, ptr %eh.err");
            sb.AppendLine("  %err.b = icmp ne ptr %err.v, null");
            sb.AppendLine("  br i1 %err.b, label %bb_rminv_err, label %bb_rminv_ok");
            sb.AppendLine("bb_rminv_err:");
            sb.AppendLine("  ret ptr null");
            sb.AppendLine("bb_rminv_ok:");
            var boxed = EmitBoxValue(mod, sb, retType, "%raw", retLlvm, ref tmpId, retainStructFields: false);
            sb.AppendLine($"  ret ptr {boxed}");
        }
        sb.AppendLine("}");
        sb.AppendLine();
        mod.HelperFuncs.Append(sb);
    }

    private static void EmitActivator(IrModuleContext mod, ReflectionReachability refl)
    {
        var sb = mod.HelperFuncs;
        var parameterless = new List<(int Tid, SpecializedType Owner, MethodDefinition Ctor)>();
        for (int i = 0; i < refl.RetainedConstructors.Count; i++)
        {
            var (owner, ctor) = refl.RetainedConstructors[i];
            if (ctor.Parameters.Count != 0) continue;
            var (_, tid) = mod.GetOrCreateTypeGlobal(MakeConcreteType(owner));
            if (!parameterless.Any(x => x.Tid == tid))
                parameterless.Add((tid, owner, ctor));
        }

        foreach (var (tid, owner, ctor) in parameterless)
            EmitConstructorThunk(mod, $"__refl_act_{tid}", owner, ctor);

        sb.AppendLine("define internal ptr @illvm_activator_create_instance(i32 %tid) unnamed_addr {");
        sb.AppendLine("entry:");
        if (parameterless.Count == 0)
        {
            sb.AppendLine("  ret ptr null");
            sb.AppendLine("}");
            sb.AppendLine();
            return;
        }
        sb.AppendLine("  switch i32 %tid, label %bb_null [");
        foreach (var (tid, _, _) in parameterless)
            sb.AppendLine($"    i32 {tid}, label %bb_c_{tid}");
        sb.AppendLine("  ]");
        sb.AppendLine("bb_null:");
        sb.AppendLine("  ret ptr null");
        foreach (var (tid, _, _) in parameterless)
        {
            sb.AppendLine($"bb_c_{tid}:");
            sb.AppendLine($"  %eh_{tid} = alloca swifterror ptr");
            sb.AppendLine($"  store ptr null, ptr %eh_{tid}");
            sb.AppendLine($"  %res_{tid} = call ptr @__refl_act_{tid}(ptr null, ptr swifterror %eh_{tid})");
            sb.AppendLine($"  ret ptr %res_{tid}");
        }
        sb.AppendLine("}");
        sb.AppendLine();
    }
}
