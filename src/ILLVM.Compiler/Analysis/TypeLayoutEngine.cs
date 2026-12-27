using System.Text;
using Mono.Cecil;

namespace ILLVM.Compiler.Analysis;

public sealed class FieldLayoutInfo
{
    public required FieldDefinition Field { get; init; }
    public required TypeReference ConcreteFieldType { get; init; }
    public required int LlvmFieldIndex { get; init; }
    public required string LlvmType { get; init; }
    public required bool IsArcManaged { get; init; }
}

public sealed class VTableSlotInfo
{
    public required int SlotIndex { get; init; } // 0-based virtual method index (LLVM field index = 3 + SlotIndex)
    public required string SignatureKey { get; init; }
    public required SpecializedMethod Implementation { get; set; }
}

public sealed class TypeLayoutInfo
{
    public required SpecializedType SpecType { get; init; }
    public TypeDefinition Type => SpecType.Definition;
    public required string LlvmTypeName { get; init; }
    public required bool IsValueType { get; init; }
    public required int TypeId { get; init; }
    public int ByteSize { get; set; }
    public int ByteAlign { get; set; } = 1;
    public int TrailingPaddingBytes { get; set; }
    public int InlineArrayLength { get; set; }
    public List<FieldLayoutInfo> InstanceFields { get; } = new();
    public Dictionary<string, FieldLayoutInfo> FieldLookup { get; } = new();
    public List<VTableSlotInfo> VTableSlots { get; } = new();
    public Dictionary<string, int> VTableSlotLookup { get; } = new();

    public string DestroyFunctionName => $"__destroy_{Sanitize(SpecType.Key)}";
    public string VTableTypeName => $"%vtable.{Sanitize(SpecType.Key)}";
    public string VTableGlobalName => $"@vtable_{Sanitize(SpecType.Key)}";

    public static string Sanitize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString();
    }
}

/// <summary>
/// 类型布局与 VTable 计算引擎：
/// - 将 struct 映射为 LLVM 具名值结构体 (%struct.*)
/// - 将 class 映射为带 %IllvmObjectHeader 的对象结构体 (%class.*) 并构建静态虚表槽位
/// - 判定每个类型/字段是否受 ARC 引用计数管理
/// </summary>
public sealed class TypeLayoutEngine
{
    private readonly Dictionary<string, TypeLayoutInfo> _layouts = new();
    private readonly List<TypeLayoutInfo> _orderedLayouts = new();
    private int _nextTypeId = 1;

    /// <summary>按需 VTable 裁剪集合：非空时仅保留实际通过 callvirt/ldvirtftn 虚分派的签名槽位。</summary>
    public HashSet<string>? CalledVirtualSignatureKeys { get; set; }

    public int AllocateNextTypeId() => _nextTypeId++;

    public IReadOnlyList<TypeLayoutInfo> OrderedLayouts => _orderedLayouts;

    public TypeLayoutInfo? TryGetLayoutByLlvmName(string llvmTypeName)
    {
        for (int i = 0; i < _orderedLayouts.Count; i++)
            if (_orderedLayouts[i].LlvmTypeName == llvmTypeName)
                return _orderedLayouts[i];
        return null;
    }

    /// <summary>剥离 PinnedType / modreq / modopt 修饰包装，返回底层核心类型。</summary>
    public static TypeReference UnwrapModifiers(TypeReference type)
    {
        while (type is PinnedType or RequiredModifierType or OptionalModifierType)
            type = ((TypeSpecification)type).ElementType;
        return type;
    }

    /// <summary>判断类型是否由 ARC 自动引用计数管理（所有引用类型：class / GenericInstance class / string / array）。</summary>
    public static bool IsArcManaged(TypeReference type)
    {
        type = UnwrapModifiers(type);
        if (type is FunctionPointerType)
            return false;
        if (type.IsValueType || type.IsByReference || type.IsPointer)
            return false;
        if (type is GenericInstanceType git)
        {
            if (git.ElementType.IsValueType)
                return false;
            try
            {
                var resolved = git.ElementType.Resolve();
                if (resolved != null)
                    return !resolved.IsValueType;
            }
            catch
            {
                return true;
            }
            return true;
        }
        if (type.MetadataType is MetadataType.Class or MetadataType.Object)
        {
            try
            {
                var def = type.Resolve();
                if (def != null && def.IsValueType)
                    return false;
            }
            catch
            {
            }
        }
        return type.MetadataType is MetadataType.Class or MetadataType.Object or MetadataType.String or MetadataType.Array;
    }

    /// <summary>判断类型本身为引用类型，或作为值类型递归包含任何 ARC 引用字段（对应 RuntimeHelpers.IsReferenceOrContainsReferences&lt;T&gt;）。</summary>
    public bool IsReferenceOrContainsReferences(TypeReference type)
    {
        type = UnwrapModifiers(type);
        if (IsArcManaged(type))
            return true;
        if (type.IsPointer || type.IsByReference || type is FunctionPointerType)
            return false;
        if (type.FullName is "System.IntPtr" or "System.UIntPtr" or "System.RuntimeTypeHandle" or "System.RuntimeFieldHandle" or "System.RuntimeMethodHandle")
            return false;
        if (type.IsPrimitive)
            return false;

        TypeDefinition? def;
        TypeReference[]? typeArgs = null;
        if (type is GenericInstanceType git)
        {
            def = git.ElementType.Resolve();
            typeArgs = git.GenericArguments.ToArray();
        }
        else
        {
            try { def = type.Resolve(); } catch { def = null; }
        }

        if (def == null)
            return false;
        if (!def.IsValueType)
            return true;
        if (def.IsEnum)
            return false;

        var layout = GetOrCreateLayout(new SpecializedType(def, typeArgs ?? Array.Empty<TypeReference>()));
        for (int i = 0; i < layout.InstanceFields.Count; i++)
        {
            var field = layout.InstanceFields[i];
            if (field.IsArcManaged || IsReferenceOrContainsReferences(field.ConcreteFieldType))
                return true;
        }
        return false;
    }

    public static bool IsDelegateType(TypeDefinition typeDef)
    {
        var cur = typeDef.BaseType;
        while (cur != null)
        {
            if (cur.FullName is "System.Delegate" or "System.MulticastDelegate")
                return true;
            cur = cur.Resolve()?.BaseType;
        }
        return false;
    }

    public static bool IsUserStruct(TypeReference type)
    {
        type = UnwrapModifiers(type);
        if (type.IsByReference || type.IsPointer || type.IsArray || type is FunctionPointerType || type.IsPrimitive || type.IsGenericParameter)
            return false;
        if (type.MetadataType is MetadataType.Void or MetadataType.String or MetadataType.Object)
            return false;
        if (type.FullName is "System.IntPtr" or "System.UIntPtr" or "System.RuntimeTypeHandle" or "System.RuntimeFieldHandle" or "System.RuntimeMethodHandle")
            return false;
        if (type.IsValueType)
            return type.MetadataType is MetadataType.ValueType or MetadataType.GenericInstance;
        if (type is GenericInstanceType git)
        {
            try
            {
                var resolved = git.ElementType.Resolve();
                return resolved != null && resolved.IsValueType && !resolved.IsEnum;
            }
            catch
            {
                return false;
            }
        }
        if (type.MetadataType is MetadataType.Class or MetadataType.ValueType)
        {
            try
            {
                var resolved = type.Resolve();
                return resolved != null && resolved.IsValueType && !resolved.IsEnum;
            }
            catch
            {
                return false;
            }
        }
        return false;
    }

    public static string GetVirtualSignatureKey(MethodDefinition method, GenericContext ctx)
    {
        var sb = new StringBuilder(method.Name);
        sb.Append('(');
        for (int i = 0; i < method.Parameters.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(GenericContext.FormatTypeKey(ctx.Substitute(method.Parameters[i].ParameterType)));
        }
        sb.Append(')');
        return sb.ToString();
    }

    public string MapType(TypeReference type)
    {
        type = UnwrapModifiers(type);
        if (type.IsByReference || type.IsPointer || type.IsArray || type is FunctionPointerType)
            return "ptr";

        if (type is GenericInstanceType git)
        {
            var resolved = git.ElementType.Resolve()
                ?? throw new InvalidOperationException($"Cannot resolve generic type '{git.FullName}'.");
            if (!resolved.IsValueType)
                return "ptr";
            if (resolved.IsEnum)
            {
                var valField = resolved.Fields.FirstOrDefault(f => !f.IsStatic);
                return valField != null ? MapType(valField.FieldType) : "i32";
            }
            var spec = new SpecializedType(resolved, git.GenericArguments.ToArray());
            return GetOrCreateLayout(spec).LlvmTypeName;
        }

        if (type.FullName is "System.IntPtr" or "System.UIntPtr" or "System.RuntimeTypeHandle")
            return "ptr";

        // 外部程序集的值类型 TypeReference 的 MetadataType 默认为 Class（未解析签名语义），
        // 必须先解析 TypeDefinition 判断真实值类型，避免自定义 struct 被误映射为 ptr。
        if (type.MetadataType is MetadataType.Class or MetadataType.Object or MetadataType.ValueType)
        {
            try
            {
                var def = type.Resolve();
                if (def != null && def.IsValueType)
                    return GetOrCreateStructTypeName(type);
            }
            catch
            {
                // 无法解析时按引用类型处理，保持旧行为
            }
        }

        return type.MetadataType switch
        {
            MetadataType.Void => "void",
            MetadataType.Boolean => "i1",
            MetadataType.SByte or MetadataType.Byte => "i8",
            MetadataType.Int16 or MetadataType.UInt16 or MetadataType.Char => "i16",
            MetadataType.Int32 or MetadataType.UInt32 => "i32",
            MetadataType.Int64 or MetadataType.UInt64 => "i64",
            MetadataType.Single => "float",
            MetadataType.Double => "double",
            MetadataType.IntPtr or MetadataType.UIntPtr => "ptr",
            MetadataType.String or MetadataType.Class or MetadataType.Object or MetadataType.Array => "ptr",
            MetadataType.ValueType => GetOrCreateStructTypeName(type),
            _ => throw new NotSupportedException($"Type '{type.FullName}' ({type.MetadataType}) is not supported yet.")
        };
    }

    public TypeLayoutInfo GetOrCreateLayout(TypeReference typeRef)
    {
        typeRef = UnwrapModifiers(typeRef);
        if (typeRef is GenericInstanceType git)
        {
            var def = git.ElementType.Resolve()
                ?? throw new InvalidOperationException($"Cannot resolve generic type '{git.FullName}'.");
            return GetOrCreateLayout(new SpecializedType(def, git.GenericArguments.ToArray()));
        }

        var td = typeRef.Resolve()
            ?? throw new InvalidOperationException($"Cannot resolve type '{typeRef.FullName}'.");
        return GetOrCreateLayout(new SpecializedType(td, []));
    }

    public TypeLayoutInfo GetOrCreateLayout(SpecializedType specType)
    {
        if (_layouts.TryGetValue(specType.Key, out var existing))
            return existing;

        var typeDef = specType.Definition;
        bool isStruct = typeDef.IsValueType;
        string prefix = isStruct ? "%struct." : "%class.";
        var layout = new TypeLayoutInfo
        {
            SpecType = specType,
            LlvmTypeName = $"{prefix}{TypeLayoutInfo.Sanitize(specType.Key)}",
            IsValueType = isStruct,
            TypeId = _nextTypeId++
        };
        _layouts[specType.Key] = layout;

        // Collect all instance fields (including base class fields) with generic substitution
        var allFields = new List<(FieldDefinition Field, TypeReference ConcreteType)>();
        CollectInstanceFields(specType, allFields);

        int llvmIdx = isStruct ? 0 : 1; // field 0 is %IllvmObjectHeader for classes
        foreach (var (field, concreteType) in allFields)
        {
            if (IsUserStruct(concreteType))
            {
                var resolvedField = concreteType.Resolve();
                if (resolvedField != null && !resolvedField.IsEnum)
                    GetOrCreateLayout(concreteType);
            }

            var fl = new FieldLayoutInfo
            {
                Field = field,
                ConcreteFieldType = concreteType,
                LlvmFieldIndex = llvmIdx++,
                LlvmType = MapType(concreteType),
                IsArcManaged = IsArcManaged(concreteType)
            };
            layout.InstanceFields.Add(fl);
            layout.FieldLookup[field.FullName] = fl;
            layout.FieldLookup.TryAdd(field.Name, fl);
        }

        // 计算值类型的字节大小、对齐及显式 StructLayout(Size = N) / fixed buffer 尾部填充
        if (isStruct)
        {
            int pack = typeDef.PackingSize > 0 ? typeDef.PackingSize : 0;
            int offset = 0;
            int maxAlign = 1;
            foreach (var fl in layout.InstanceFields)
            {
                var (fSize, fAlign) = GetLlvmTypeSizeAndAlign(fl.LlvmType);
                int effAlign = pack > 0 ? Math.Min(fAlign, pack) : fAlign;
                offset = AlignUp(offset, effAlign);
                offset += fSize;
                if (effAlign > maxAlign) maxAlign = effAlign;
            }
            int inlineLen = 0;
            if (layout.InstanceFields.Count == 1 && typeDef.HasCustomAttributes)
            {
                foreach (var ca in typeDef.CustomAttributes)
                {
                    if (ca.AttributeType.FullName == "System.Runtime.CompilerServices.InlineArrayAttribute" &&
                        ca.ConstructorArguments.Count == 1 &&
                        ca.ConstructorArguments[0].Value is int len && len > 1)
                    {
                        inlineLen = len;
                        break;
                    }
                }
            }
            if (inlineLen > 1)
            {
                layout.InlineArrayLength = inlineLen;
                int elemStride = AlignUp(offset == 0 ? 1 : offset, maxAlign);
                layout.ByteSize = elemStride * inlineLen;
                layout.ByteAlign = maxAlign;
            }
            else
            {
                int classSize = typeDef.ClassSize > 0 ? typeDef.ClassSize : 0;
                int trailingPadding = classSize > offset ? classSize - offset : 0;
                int finalEnd = offset + trailingPadding;
                layout.TrailingPaddingBytes = trailingPadding;
                layout.ByteSize = finalEnd == 0 ? 1 : AlignUp(finalEnd, maxAlign);
                layout.ByteAlign = maxAlign;
            }
        }
        else
        {
            BuildVTable(layout);
        }

        _orderedLayouts.Add(layout);
        return layout;
    }

    private (int Size, int Align) GetLlvmTypeSizeAndAlign(string llvmType)
    {
        return llvmType switch
        {
            "i1" or "i8" => (1, 1),
            "i16" => (2, 2),
            "i32" or "float" => (4, 4),
            "i64" or "double" or "ptr" => (8, 8),
            _ when llvmType.StartsWith("%struct.", StringComparison.Ordinal) =>
                TryGetLayoutByLlvmName(llvmType) is { } sub
                    ? (Math.Max(1, sub.ByteSize), Math.Max(1, sub.ByteAlign))
                    : (8, 8),
            _ => (8, 8)
        };
    }

    private static int AlignUp(int value, int align)
    {
        if (align <= 1) return value;
        int rem = value % align;
        return rem == 0 ? value : value + (align - rem);
    }

    /// <summary>构建单继承虚方法表：先继承基类 VTable 槽位顺序，再按签名覆写 override 或追加新的 virtual 方法。</summary>
    private void BuildVTable(TypeLayoutInfo layout)
    {
        var typeDef = layout.Type;
        if (typeDef.BaseType != null && typeDef.BaseType.FullName != "System.Object")
        {
            var concreteBase = layout.SpecType.Context.Substitute(typeDef.BaseType);
            var baseLayout = GetOrCreateLayout(concreteBase);
            foreach (var slot in baseLayout.VTableSlots)
            {
                var copy = new VTableSlotInfo
                {
                    SlotIndex = slot.SlotIndex,
                    SignatureKey = slot.SignatureKey,
                    Implementation = slot.Implementation
                };
                layout.VTableSlots.Add(copy);
                layout.VTableSlotLookup[copy.SignatureKey] = copy.SlotIndex;
            }
        }

        foreach (var method in typeDef.Methods)
        {
            if (!method.IsVirtual || method.IsStatic || method.HasGenericParameters)
                continue;
            if (method.IsFinal && method.IsNewSlot)
                continue;
            if (InterfaceDispatchResolver.IsPrivateExplicitInterfaceImpl(method))
                continue;

            var sigKey = GetVirtualSignatureKey(method, layout.SpecType.Context);
            if (CalledVirtualSignatureKeys != null && !CalledVirtualSignatureKeys.Contains(sigKey))
                continue;
            var specMethod = new SpecializedMethod(method, layout.SpecType.TypeArgs, []);

            if (method.IsReuseSlot && layout.VTableSlotLookup.TryGetValue(sigKey, out int existingSlot))
            {
                layout.VTableSlots[existingSlot].Implementation = specMethod;
            }
            else if (!layout.VTableSlotLookup.ContainsKey(sigKey))
            {
                int newSlot = layout.VTableSlots.Count;
                layout.VTableSlots.Add(new VTableSlotInfo
                {
                    SlotIndex = newSlot,
                    SignatureKey = sigKey,
                    Implementation = specMethod
                });
                layout.VTableSlotLookup[sigKey] = newSlot;
            }
            else
            {
                int existing = layout.VTableSlotLookup[sigKey];
                layout.VTableSlots[existing].Implementation = specMethod;
            }
        }
    }

    public static bool ContainsGenericParameter(TypeReference? typeRef)
    {
        if (typeRef == null) return false;
        if (typeRef is GenericParameter) return true;
        if (typeRef is GenericInstanceType git)
        {
            foreach (var arg in git.GenericArguments)
                if (ContainsGenericParameter(arg)) return true;
            return false;
        }
        if (typeRef is TypeSpecification spec)
            return ContainsGenericParameter(spec.ElementType);
        if (typeRef is FunctionPointerType fnPtr)
        {
            if (ContainsGenericParameter(fnPtr.ReturnType)) return true;
            foreach (var p in fnPtr.Parameters)
                if (ContainsGenericParameter(p.ParameterType)) return true;
        }
        return false;
    }

    public static bool IsOpenGeneric(TypeReference? typeRef)
    {
        if (typeRef == null) return false;
        if (ContainsGenericParameter(typeRef)) return true;
        if (typeRef is GenericInstanceType git)
        {
            var def = git.ElementType?.Resolve();
            return def != null && def.HasGenericParameters && git.GenericArguments.Count != def.GenericParameters.Count;
        }
        if (typeRef is TypeSpecification spec)
            return IsOpenGeneric(spec.ElementType);
        var resolved = typeRef.Resolve();
        return resolved != null && resolved.HasGenericParameters;
    }

    public FieldLayoutInfo ResolveField(FieldReference fieldRef, GenericContext ctx)
    {
        var fieldDef = fieldRef.Resolve()
            ?? throw new InvalidOperationException($"Cannot resolve field '{fieldRef.FullName}'.");
        var concreteDeclType = ctx.Substitute(fieldRef.DeclaringType);
        var layout = GetOrCreateLayout(concreteDeclType);
        if (layout.FieldLookup.TryGetValue(fieldDef.FullName, out var info))
            return info;
        if (layout.FieldLookup.TryGetValue(fieldDef.Name, out info))
            return info;
        throw new InvalidOperationException($"Field '{fieldDef.FullName}' not found in layout of '{concreteDeclType.FullName}'.");
    }

    private string GetOrCreateStructTypeName(TypeReference typeRef)
    {
        var def = typeRef.Resolve()
            ?? throw new InvalidOperationException($"Cannot resolve value type '{typeRef.FullName}'.");
        if (def.IsEnum)
        {
            var underlying = def.Fields.FirstOrDefault(f => f.Name == "value__")?.FieldType;
            return underlying != null ? MapType(underlying) : "i32";
        }
        return GetOrCreateLayout(new SpecializedType(def, [])).LlvmTypeName;
    }

    private static void CollectInstanceFields(
        SpecializedType specType,
        List<(FieldDefinition Field, TypeReference ConcreteType)> result)
    {
        var typeDef = specType.Definition;
        if (!typeDef.IsValueType && typeDef.BaseType != null &&
            typeDef.BaseType.FullName != "System.Object")
        {
            var concreteBase = specType.Context.Substitute(typeDef.BaseType);
            var baseDef = concreteBase.Resolve();
            if (baseDef != null)
            {
                var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(concreteBase));
                CollectInstanceFields(baseSpec, result);
            }
        }

        foreach (var field in typeDef.Fields)
        {
            if (!field.IsStatic)
                result.Add((field, specType.Context.Substitute(field.FieldType)));
        }
    }
}
