using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;

namespace ILLVM.Compiler.CodeGen;

public sealed record BoxedTypeInfo(
    TypeReference ValueType,
    string TypeKey,
    int TypeId,
    string BoxLlvmType,
    string PayloadLlvmType,
    string VTableGlobalName,
    string DestroyFunctionName);

/// <summary>
/// 模块级 LLVM IR 上下文：
/// 负责管理类型定义、静态 VTable 全局表、静态字段、常驻字符串字面量池、
/// 外部声明、ARC 析构函数、闭世界接口分发桩与原生入口包装函数。
/// </summary>
public sealed class IrModuleContext
{
    public TypeLayoutEngine Types { get; } = new();
    public DebugInfoEmitter DebugInfo { get; }
    public StringBuilder TypeDefs { get; } = new();
    public StringBuilder Globals { get; } = new();
    public StringBuilder Decls { get; } = new();
    public StringBuilder Funcs { get; } = new();

    /// <summary>闭世界引用类型泛型 __Canon 方法重定向表：原特化符号 -> 规范代表符号。</summary>
    public Dictionary<string, string>? CanonMethodRedirects { get; set; }
    public HashSet<string>? CanonTargetSymbols { get; set; }
    public bool IsCanonTarget(string sym) => CanonTargetSymbols != null && CanonTargetSymbols.Contains(sym);
    public HashSet<string>? ReachableMethodKeys { get; set; }
    public HashSet<string>? ConstructedTypeKeys { get; set; }
    public HashSet<string>? DelegateTargetSymbols { get; set; }
    public FeatureSwitchEvaluator? FeatureSwitches { get; set; }
    public bool MemberwiseCloneRequested { get; private set; }
    public void RequestMemberwiseCloneSupport() { MemberwiseCloneRequested = true; }
    public string HelperFnAttrs { get; set; } = "nounwind";

    public string ResolveMethodSymbol(SpecializedMethod method)
    {
        var sym = LlvmTypeMapper.MangleMethodName(method);
        return CanonMethodRedirects != null && CanonMethodRedirects.TryGetValue(sym, out var canon) ? canon : sym;
    }

    private readonly Dictionary<string, string> _stringLiterals = new();
    private readonly Dictionary<string, string> _utf8TypeNames = new();
    private readonly HashSet<string> _declaredSymbols = new();
    private readonly Dictionary<string, string> _isInstanceHelpers = new();
    private readonly List<(string FnName, TypeReference TargetType)> _pendingIsInstanceHelpers = new();
    private readonly Dictionary<string, string> _arrayElemCheckHelpers = new();
    private readonly List<(string CheckFn, string IsInstFn)> _pendingArrayElemCheckHelpers = new();
    private readonly HashSet<int> _mdArrayRanks = new();
    private readonly HashSet<(int Rank, string Kind)> _mdArrayVTables = new();
    private bool _emittedMdArrayQueryHelpers;
    private readonly Dictionary<string, string> _enumToStringHelpers = new();
    private readonly Dictionary<string, (string TableSym, int Count)> _enumParseTables = new();
    private readonly Dictionary<string, string> _enumIsDefinedHelpers = new();
    private readonly Dictionary<string, string> _delegateInvokeHelpers = new();
    private readonly Dictionary<string, string> _cctorEnsureHelpers = new();
    private readonly Dictionary<string, (string GlobalName, int TypeId, TypeReference TypeRef)> _typeGlobals = new();
    private readonly Dictionary<string, BoxedTypeInfo> _boxedTypes = new();
    private readonly List<BoxedTypeInfo> _orderedBoxedTypes = new();
    private readonly Dictionary<string, string> _delegateCallbackRegistrars = new();
    private readonly Dictionary<string, TypeReference> _delegateTargetDeclTypes = new();
    private readonly Dictionary<string, string> _rvaBlobGlobals = new();
    private bool _emittedDelegateGetMethod;
    private bool _emittedReflProperties;
    private bool _emittedReflFields;
    private bool _emittedReflConstructors;
    private bool _emittedReflMethods;
    private bool _emittedActivatorCreateInstance;
    private int _nextSyntheticTypeId = -1000;
    private bool _emittedTypeVTable;
    private bool _emittedGetTypeById;
    private bool _emittedTypeImplementsInterface;
    private readonly StringBuilder _helperFuncs = new();
    private readonly Dictionary<string, int> _targetFeatureAttrGroups = new(StringComparer.Ordinal);
    private readonly List<string> _orderedTargetFeatureAttrGroups = new();

    public bool EmitTypeNames { get; set; }
    public bool IsX86_64 { get; set; } = true;
    public OwnershipAnalysisResult? Ownership { get; set; }
    public List<(string Name, byte[] Data)> EmbeddedResources { get; set; } = new();
    private bool _emittedEmbeddedResources;
    public StringBuilder HelperFuncs => _helperFuncs;

    public int GetOrCreateTargetFeatureAttrGroup(IEnumerable<string> features)
    {
        var expanded = new HashSet<string>(StringComparer.Ordinal);
        void AddWithDeps(string f)
        {
            if (!expanded.Add(f)) return;
            switch (f)
            {
                case "+avx512bw":
                case "+avx512cd":
                case "+avx512dq":
                case "+avx512vl":
                case "+avx512vbmi":
                    AddWithDeps("+avx512f");
                    break;
                case "+avx512f":
                    AddWithDeps("+avx2");
                    AddWithDeps("+fma");
                    break;
                case "+avx2":
                    AddWithDeps("+avx");
                    break;
                case "+fma":
                    AddWithDeps("+avx");
                    break;
                case "+avx":
                    AddWithDeps("+sse4.2");
                    break;
                case "+sse4.2":
                    AddWithDeps("+crc32");
                    AddWithDeps("+sse4.1");
                    break;
                case "+sse4.1":
                    AddWithDeps("+ssse3");
                    break;
                case "+ssse3":
                    AddWithDeps("+sse3");
                    break;
                case "+sse3":
                    AddWithDeps("+sse2");
                    break;
                case "+aes":
                    AddWithDeps("+sse2");
                    break;
                case "+sse2":
                    AddWithDeps("+sse");
                    break;
            }
        }
        foreach (var f in features)
            AddWithDeps(f);
        var sorted = expanded.OrderBy(f => f, StringComparer.Ordinal).ToArray();
        string key = string.Join(",", sorted);
        if (_targetFeatureAttrGroups.TryGetValue(key, out int id))
            return id;
        id = _orderedTargetFeatureAttrGroups.Count;
        _targetFeatureAttrGroups[key] = id;
        _orderedTargetFeatureAttrGroups.Add(key);
        return id;
    }

    public void EmitAttributeGroups(StringBuilder sb)
    {
        if (_orderedTargetFeatureAttrGroups.Count == 0)
            return;
        sb.AppendLine();
        sb.AppendLine("; === Per-Function Target Feature Attribute Groups ===");
        for (int i = 0; i < _orderedTargetFeatureAttrGroups.Count; i++)
        {
            sb.Append("attributes #");
            sb.Append(i);
            sb.Append(" = { \"target-features\"=\"");
            sb.Append(_orderedTargetFeatureAttrGroups[i]);
            sb.AppendLine("\" }");
        }
    }

    public IrModuleContext(bool emitDebugInfo)
    {
        DebugInfo = new DebugInfoEmitter(emitDebugInfo);
    }

    public void DeclareRaw(string symbol, string decl)
    {
        if (_declaredSymbols.Add(symbol))
            Decls.AppendLine(decl);
    }

    public void EmitRuntimeDeclarations()
    {
        DeclareRaw("illvm_arc_alloc", "declare ptr @illvm_arc_alloc(i64, ptr)");
        DeclareRaw("illvm_cwso_alloc", "declare ptr @illvm_cwso_alloc(i64, ptr)");
        DeclareRaw("illvm_cwso_store_edge", "declare void @illvm_cwso_store_edge(ptr, ptr, ptr)");
        DeclareRaw("illvm_arc_retain", "declare preserve_mostcc void @illvm_arc_retain(ptr)");
        DeclareRaw("illvm_marshal_string_to_utf16", "declare ptr @illvm_marshal_string_to_utf16(ptr)");
        DeclareRaw("illvm_marshal_string_to_ansi", "declare ptr @illvm_marshal_string_to_ansi(ptr)");
        DeclareRaw("illvm_marshal_string_to_utf8", "declare ptr @illvm_marshal_string_to_utf8(ptr)");
        DeclareRaw("illvm_marshal_utf16_to_str", "declare ptr @illvm_marshal_utf16_to_str(ptr)");
        DeclareRaw("illvm_marshal_ansi_to_str", "declare ptr @illvm_marshal_ansi_to_str(ptr)");
        DeclareRaw("illvm_marshal_ansi_to_str_len", "declare ptr @illvm_marshal_ansi_to_str_len(ptr, i32)");
        DeclareRaw("illvm_marshal_utf8_to_str", "declare ptr @illvm_marshal_utf8_to_str(ptr)");
        DeclareRaw("illvm_marshal_sb_alloc_utf16", "declare ptr @illvm_marshal_sb_alloc_utf16(ptr, i32)");
        DeclareRaw("illvm_marshal_sb_alloc_ansi", "declare ptr @illvm_marshal_sb_alloc_ansi(ptr, i32)");
        DeclareRaw("illvm_marshal_sb_alloc_utf8", "declare ptr @illvm_marshal_sb_alloc_utf8(ptr, i32)");
        DeclareRaw("illvm_marshal_free", "declare void @illvm_marshal_free(ptr)");
        DeclareRaw("illvm_arc_release", "declare preserve_mostcc void @illvm_arc_release(ptr)");
        DeclareRaw("illvm_arc_release_2", "declare preserve_mostcc void @illvm_arc_release_2(ptr, ptr)");
        DeclareRaw("illvm_arc_release_3", "declare preserve_mostcc void @illvm_arc_release_3(ptr, ptr, ptr)");
        DeclareRaw("illvm_arc_release_4", "declare preserve_mostcc void @illvm_arc_release_4(ptr, ptr, ptr, ptr)");
        DeclareRaw("illvm_arc_live_count", "declare i64 @illvm_arc_live_count()");
        DeclareRaw("illvm_array_alloc", "declare ptr @illvm_array_alloc(i32, i32, i32)");
        DeclareRaw("illvm_array_alloc_ex", "declare ptr @illvm_array_alloc_ex(i32, i32, ptr, ptr)");
        DeclareRaw("illvm_array_alloc_ref", "declare ptr @illvm_array_alloc_ref(i32, i32, ptr)");
        DeclareRaw("illvm_array_check_elem", "declare i32 @illvm_array_check_elem(ptr, ptr)");
        DeclareRaw("illvm_array_length", "declare i32 @illvm_array_length(ptr)");
        DeclareRaw("illvm_get_args", "declare ptr @illvm_get_args()");
        DeclareRaw("illvm_string_from_char_count", "declare ptr @illvm_string_from_char_count(i32, i32)");
        DeclareRaw("illvm_string_from_chars", "declare ptr @illvm_string_from_chars(ptr, i32, i32)");
        DeclareRaw("illvm_string_from_utf16", "declare ptr @illvm_string_from_utf16(ptr, i32)");
        DeclareRaw("illvm_string_from_utf8", "declare ptr @illvm_string_from_utf8(ptr, i32)");
        DeclareRaw("illvm_string_hash", "declare i32 @illvm_string_hash(ptr)");
        DeclareRaw("illvm_string_equals", "declare i32 @illvm_string_equals(ptr, ptr)");
        DeclareRaw("illvm_string_compare", "declare i32 @illvm_string_compare(ptr, ptr)");
        DeclareRaw("illvm_eh_throw", "declare void @illvm_eh_throw(ptr)");
        DeclareRaw("illvm_eh_peek", "declare preserve_mostcc ptr @illvm_eh_peek()");
        DeclareRaw("illvm_eh_has", "declare preserve_mostcc i1 @illvm_eh_has()");
        DeclareRaw("illvm_eh_take", "declare ptr @illvm_eh_take()");
        DeclareRaw("illvm_eh_report_unhandled", "declare void @illvm_eh_report_unhandled(ptr)");
        DeclareRaw("illvm_eh_active", "@illvm_eh_active = external global i32");
        DeclareRaw("illvm_iface_lookup", "declare ptr @illvm_iface_lookup(ptr, ptr, i32, i32) nounwind readonly");
        DeclareRaw("illvm_type_get_name", "declare ptr @illvm_type_get_name(ptr) nounwind");
        DeclareRaw("illvm_type_get_fullname", "declare ptr @illvm_type_get_fullname(ptr) nounwind");
        DeclareRaw("llvm.expect.i1", "declare i1 @llvm.expect.i1(i1, i1)");
        if (DebugInfo.Enabled)
        {
            DeclareRaw("llvm.dbg.declare", "declare void @llvm.dbg.declare(metadata, metadata, metadata)");
        }
        TypeDefs.AppendLine("%IllvmDelegate = type { %IllvmObjectHeader, ptr, ptr, ptr }");
        DeclareRaw("illvm_delegate_alloc", "declare ptr @illvm_delegate_alloc(ptr, ptr)");
        DeclareRaw("illvm_delegate_get_invocation_list", "declare ptr @illvm_delegate_get_invocation_list(ptr)");
        DeclareRaw("illvm_delegate_get_target", "declare ptr @illvm_delegate_get_target(ptr)");
    }

    /// <summary>按 Microsoft Windows x64 C ABI 规则对外部 P/Invoke 值类型结构体参数/返回值进行分类。</summary>
    public (bool IsAggregate, int ByteSize, string LlvmType, string AbiType, bool IsIndirect) ClassifyWin64PInvokeType(TypeReference typeRef)
    {
        var llvmType = Types.MapType(typeRef);
        if (!LlvmTypeMapper.IsAggregate(llvmType))
            return (false, 0, llvmType, llvmType, false);
        var layout = Types.GetOrCreateLayout(typeRef);
        int sz = layout.ByteSize;
        return sz switch
        {
            1 => (true, 1, llvmType, "i8", false),
            2 => (true, 2, llvmType, "i16", false),
            4 => (true, 4, llvmType, "i32", false),
            8 => (true, 8, llvmType, "i64", false),
            _ => (true, sz, llvmType, "ptr", true)
        };
    }

    public void EmitPInvokeDeclaration(MethodDefinition method)
    {
        var symbol = ReachabilityAnalyzer.GetPInvokeEntryPoint(method);
        bool isExternal = ReachabilityAnalyzer.IsExternalPInvoke(method);

        var paramTypes = new List<string>();
        string retType;
        if (isExternal)
        {
            var retInfo = ClassifyWin64PInvokeType(method.ReturnType);
            if (retInfo.IsAggregate && retInfo.IsIndirect)
            {
                retType = "void";
                paramTypes.Add($"ptr sret({retInfo.LlvmType})");
            }
            else
            {
                retType = retInfo.AbiType;
            }
        }
        else
        {
            retType = Types.MapType(method.ReturnType);
        }

        foreach (var p in method.Parameters)
        {
            if (isExternal)
            {
                var pInfo = ClassifyWin64PInvokeType(p.ParameterType);
                if (pInfo.IsAggregate)
                    paramTypes.Add(pInfo.AbiType);
                else
                    paramTypes.Add(pInfo.LlvmType == "i1" ? "i1 zeroext" : pInfo.LlvmType);
            }
            else
            {
                var t = Types.MapType(p.ParameterType);
                paramTypes.Add(t == "i1" ? "i1 zeroext" : t);
            }
        }

        if (isExternal && Toolchain.ClangDriver.IsForeignWindowsLibrary(method.PInvokeInfo?.Module?.Name ?? ""))
        {
            if (_declaredSymbols.Add(symbol))
            {
                string retStmt = retType == "void" ? "ret void" : $"ret {retType} zeroinitializer";
                Funcs.AppendLine($"define {retType} @{symbol}({string.Join(", ", paramTypes)}) nounwind {{");
                Funcs.AppendLine("entry:");
                Funcs.AppendLine($"  {retStmt}");
                Funcs.AppendLine("}");
                Funcs.AppendLine();
            }
            return;
        }

        DeclareRaw(symbol, $"declare {retType} @{symbol}({string.Join(", ", paramTypes)})");
    }

    public void EmitTypeDefinitions()
    {
        TypeDefs.AppendLine("%IllvmVTable = type { ptr, i32, i32 }");
        TypeDefs.AppendLine("%IllvmObjectHeader = type { ptr, i32, i32 }");

        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.Type.IsInterface || TypeLayoutEngine.IsDelegateType(layout.Type)) continue;
            if (!layout.IsValueType)
            {
                var vtFields = new List<string> { "ptr", "i32", "i32" };
                for (int i = 0; i < layout.VTableSlots.Count; i++)
                    vtFields.Add("ptr");
                TypeDefs.AppendLine($"{layout.VTableTypeName} = type {{ {string.Join(", ", vtFields)} }}");
            }

            var members = new List<string>();
            if (!layout.IsValueType)
                members.Add("%IllvmObjectHeader");

            foreach (var f in layout.InstanceFields)
                members.Add(f.LlvmType);

            if (layout.IsValueType && layout.InlineArrayLength > 1 && layout.InstanceFields.Count == 1)
                members.Add($"[{layout.InlineArrayLength - 1} x {layout.InstanceFields[0].LlvmType}]");
            else if (layout.IsValueType && layout.TrailingPaddingBytes >= 16)
            {
                int q = layout.TrailingPaddingBytes / 8;
                int r = layout.TrailingPaddingBytes % 8;
                members.Add(r > 0 ? $"<{{ [{q} x i64], [{r} x i8] }}>" : $"<{{ [{q} x i64] }}>");
            }
            else if (layout.IsValueType && layout.TrailingPaddingBytes > 0)
                members.Add($"[{layout.TrailingPaddingBytes} x i8]");

            if (members.Count == 0)
                members.Add("i8");

            bool isPacked = layout.IsValueType && layout.Type.PackingSize == 1;
            TypeDefs.AppendLine(isPacked
                ? $"{layout.LlvmTypeName} = type <{{ {string.Join(", ", members)} }}>"
                : $"{layout.LlvmTypeName} = type {{ {string.Join(", ", members)} }}");
        }
    }

    public void EmitVTableGlobals()
    {
        Globals.AppendLine("@illvm_vtable_string = external constant %IllvmVTable");

        foreach (var layout in Types.OrderedLayouts)
        {
            bool isSystemType = layout.Type.FullName == "System.Type";
            if (!isSystemType && (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type))) continue;

            bool hasDtor = !isSystemType && NeedsClassDestroy(layout);
            var entries = new List<string>
            {
                hasDtor ? $"ptr @{layout.DestroyFunctionName}" : "ptr null",
                $"i32 {layout.TypeId}",
                "i32 0"
            };
            foreach (var slot in layout.VTableSlots)
            {
                if (slot.Implementation.Definition.IsAbstract || !slot.Implementation.Definition.HasBody ||
                    (ReachableMethodKeys != null && !ReachableMethodKeys.Contains(slot.Implementation.Key)))
                    entries.Add("ptr null");
                else
                    entries.Add($"ptr @{ResolveMethodSymbol(slot.Implementation)}");
            }
            Globals.AppendLine($"{layout.VTableGlobalName} = internal unnamed_addr constant {layout.VTableTypeName} {{ {string.Join(", ", entries)} }}");
        }
    }

    public void EmitStaticFields(List<(FieldDefinition Field, TypeReference ConcreteDeclType, TypeReference ConcreteFieldType)> staticFields)
    {
        foreach (var (sf, declType, fieldType) in staticFields)
        {
            var sym = LlvmTypeMapper.MangleStaticFieldName(declType, sf);
            if (sf.HasFieldRVA && sf.InitialValue is { Length: > 0 } initBytes)
            {
                var sb = new StringBuilder(initBytes.Length * 3 + 64);
                sb.Append($"{sym} = internal unnamed_addr constant [{initBytes.Length} x i8] c\"");
                for (int i = 0; i < initBytes.Length; i++)
                    sb.Append('\\').Append(initBytes[i].ToString("X2"));
                sb.Append("\", align 8");
                Globals.AppendLine(sb.ToString());
                continue;
            }
            var lt = Types.MapType(fieldType);
            bool isThreadStatic = sf.HasCustomAttributes &&
                sf.CustomAttributes.Any(a => a.AttributeType.FullName == "System.ThreadStaticAttribute");
            Globals.AppendLine(isThreadStatic
                ? $"{sym} = internal thread_local global {lt} zeroinitializer"
                : $"{sym} = internal global {lt} zeroinitializer");
        }
    }

    public void RegisterBoxedValueTypes(List<TypeReference> boxedValueTypes)
    {
        foreach (var vt in boxedValueTypes)
            GetOrCreateBoxType(vt);
    }

    public BoxedTypeInfo GetOrCreateBoxType(TypeReference valueType)
    {
        if (valueType is GenericInstanceType git && git.ElementType.FullName == "System.Nullable`1" && git.GenericArguments.Count == 1)
            valueType = git.GenericArguments[0];

        var key = GenericContext.FormatTypeKey(valueType);
        if (_boxedTypes.TryGetValue(key, out var existing))
            return existing;

        int tid = Types.AllocateNextTypeId();
        var san = LlvmTypeMapper.SanitizeIdentifier(key);
        var boxLlvmType = $"%IllvmBox_{san}";
        var payloadLlvmType = Types.MapType(valueType);
        var vtableName = $"@illvm_vtable_box_{san}";
        var destroyFn = $"illvm_destroy_box_{san}";

        bool boxHasDtor = LlvmTypeMapper.IsAggregate(payloadLlvmType) && StructHasArcFields(valueType);
        TypeDefs.AppendLine($"{boxLlvmType} = type {{ %IllvmObjectHeader, {payloadLlvmType} }}");
        Globals.AppendLine($"{vtableName} = internal constant %IllvmVTable {{ ptr {(boxHasDtor ? "@" + destroyFn : "null")}, i32 {tid}, i32 0 }}");

        if (boxHasDtor)
        {
            HelperFuncs.AppendLine($"define internal void @{destroyFn}(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
            HelperFuncs.AppendLine("entry:");
            HelperFuncs.AppendLine($"  %payload = getelementptr inbounds {boxLlvmType}, ptr %obj, i32 0, i32 1");
            int idx = 0;
            EmitReleaseStructFields(valueType, "%payload", ref idx, clearFields: false, target: HelperFuncs);
            HelperFuncs.AppendLine("  ret void");
            HelperFuncs.AppendLine("}");
            HelperFuncs.AppendLine();
        }

        var info = new BoxedTypeInfo(valueType, key, tid, boxLlvmType, payloadLlvmType, vtableName, destroyFn);
        _boxedTypes[key] = info;
        _orderedBoxedTypes.Add(info);
        return info;
    }

    /// <summary>判断类型是否为 C# 编译器生成的迭代器状态机（名称以 '<' 开头并实现 IEnumerator/IEnumerator<T>）。</summary>
    public static bool IsIteratorStateMachine(TypeLayoutInfo layout)
    {
        var def = layout.SpecType.Definition;
        if (!def.Name.StartsWith("<", StringComparison.Ordinal)) return false;
        return InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, "System.Collections.IEnumerator", [])
            || InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, "System.Collections.Generic.IEnumerator`1", []);
    }

    public void EmitMemberwiseCloneSupport()
    {
        if (!MemberwiseCloneRequested) return;
        var cases = new List<(TypeLayoutInfo Layout, string CloneFn, string Label)>();
        foreach (var layout in Types.OrderedLayouts)
        {
            bool isSystemType = layout.Type.FullName == "System.Type";
            if (!isSystemType && (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type)))
                continue;
            if (layout.Type.FullName == "System.String" || layout.Type.FullName == "System.Array")
                continue;
            var cloneFn = $"__clone_{TypeLayoutInfo.Sanitize(layout.SpecType.Key)}";
            var label = $"bb_clone_{layout.TypeId}";
            cases.Add((layout, cloneFn, label));
            HelperFuncs.AppendLine($"define internal ptr @{cloneFn}(ptr %src) unnamed_addr {HelperFnAttrs} {{");
            HelperFuncs.AppendLine("entry:");
            HelperFuncs.AppendLine($"  %szp = getelementptr {layout.LlvmTypeName}, ptr null, i32 1");
            HelperFuncs.AppendLine("  %szi = ptrtoint ptr %szp to i64");
            HelperFuncs.AppendLine($"  %dst = call ptr @illvm_arc_alloc(i64 %szi, ptr {layout.VTableGlobalName})");
            int idx = 0;
            foreach (var field in layout.InstanceFields)
            {
                if (field.IsArcManaged)
                {
                    int id = idx++;
                    var sp = $"%srcp.{id}";
                    var dp = $"%dstp.{id}";
                    var fv = $"%srcv.{id}";
                    HelperFuncs.AppendLine($"  {sp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %src, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {dp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %dst, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {fv} = load ptr, ptr {sp}");
                    HelperFuncs.AppendLine($"  store ptr {fv}, ptr {dp}");
                    if (Ownership == null || !Ownership.IsNonOwningField(layout.SpecType, field.Field))
                        HelperFuncs.AppendLine($"  call void @illvm_arc_retain(ptr {fv})");
                }
                else if (LlvmTypeMapper.IsAggregate(field.LlvmType))
                {
                    int id = idx++;
                    var sp = $"%srcp.{id}";
                    var dp = $"%dstp.{id}";
                    var fv = $"%srcv.{id}";
                    HelperFuncs.AppendLine($"  {sp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %src, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {dp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %dst, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {fv} = load {field.LlvmType}, ptr {sp}");
                    HelperFuncs.AppendLine($"  store {field.LlvmType} {fv}, ptr {dp}");
                    if (StructHasArcFields(field.ConcreteFieldType))
                        EmitRetainStructFields(field.ConcreteFieldType, dp, HelperFuncs, ref idx);
                }
                else
                {
                    int id = idx++;
                    var sp = $"%srcp.{id}";
                    var dp = $"%dstp.{id}";
                    var fv = $"%srcv.{id}";
                    HelperFuncs.AppendLine($"  {sp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %src, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {dp} = getelementptr inbounds {layout.LlvmTypeName}, ptr %dst, i32 0, i32 {field.LlvmFieldIndex}");
                    HelperFuncs.AppendLine($"  {fv} = load {field.LlvmType}, ptr {sp}");
                    HelperFuncs.AppendLine($"  store {field.LlvmType} {fv}, ptr {dp}");
                }
            }
            HelperFuncs.AppendLine("  ret ptr %dst");
            HelperFuncs.AppendLine("}");
            HelperFuncs.AppendLine();
        }

        HelperFuncs.AppendLine($"define internal ptr @illvm_memberwise_clone(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
        HelperFuncs.AppendLine("entry:");
        HelperFuncs.AppendLine("  %vt = load ptr, ptr %obj");
        HelperFuncs.AppendLine("  %tidp = getelementptr i8, ptr %vt, i32 8");
        HelperFuncs.AppendLine("  %tid = load i32, ptr %tidp");
        var switchCases = string.Join(" ", cases
            .OrderBy(c => c.Layout.TypeId)
            .Select(c => $"i32 {c.Layout.TypeId}, label %{c.Label}"));
        HelperFuncs.AppendLine($"  switch i32 %tid, label %bb_clone_unsupported [ {switchCases} ]");
        foreach (var c in cases.OrderBy(c => c.Layout.TypeId))
        {
            HelperFuncs.AppendLine($"{c.Label}:");
            HelperFuncs.AppendLine($"  %cloned_{c.Layout.TypeId} = call ptr @{c.CloneFn}(ptr %obj)");
            HelperFuncs.AppendLine($"  ret ptr %cloned_{c.Layout.TypeId}");
        }
        HelperFuncs.AppendLine("bb_clone_unsupported:");
        HelperFuncs.AppendLine("  ret ptr null");
        HelperFuncs.AppendLine("}");
        HelperFuncs.AppendLine();
    }

    private bool NeedsClassDestroy(TypeLayoutInfo layout)
        => (ConstructedTypeKeys == null || ConstructedTypeKeys.Contains(layout.SpecType.Key))
           && (HasDestructorWork(layout) || IsIteratorStateMachine(layout));

    public bool HasDestructorWork(TypeLayoutInfo layout)
    {
        if (InterfaceDispatchResolver.FindFinalizeMethod(layout.SpecType) != null)
            return true;

        foreach (var field in layout.InstanceFields)
        {
            if (field.IsArcManaged)
                return true;
            if (LlvmTypeMapper.IsAggregate(field.LlvmType) &&
                StructHasArcFields(field.ConcreteFieldType))
                return true;
        }
        return false;
    }

    internal bool StructHasArcFields(TypeReference structType)
    {
        var layout = Types.GetOrCreateLayout(structType);
        foreach (var f in layout.InstanceFields)
        {
            if (f.IsArcManaged) return true;
            if (LlvmTypeMapper.IsAggregate(f.LlvmType) &&
                StructHasArcFields(f.ConcreteFieldType))
                return true;
        }
        return false;
    }

    private readonly Dictionary<string, (string Retain, string Release)> _arrayStructHelpers = new(StringComparer.Ordinal);

    internal void EmitRetainStructFields(TypeReference structType, string structPtrExpr, StringBuilder sb, ref int idx)
    {
        var resolved = structType.Resolve();
        if (resolved == null || resolved.IsEnum) return;
        var layout = Types.GetOrCreateLayout(structType);
        foreach (var f in layout.InstanceFields)
        {
            if (f.IsArcManaged)
            {
                int id = idx++;
                sb.AppendLine($"  %srr.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                sb.AppendLine($"  %srv.{id} = load ptr, ptr %srr.{id}");
                sb.AppendLine($"  call void @illvm_arc_retain(ptr %srv.{id})");
            }
            else if (LlvmTypeMapper.IsAggregate(f.LlvmType))
            {
                int id = idx++;
                sb.AppendLine($"  %srr.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                EmitRetainStructFields(f.ConcreteFieldType, $"%srr.{id}", sb, ref idx);
            }
        }
        if (layout.IsValueType && layout.InlineArrayLength > 1 && layout.InstanceFields.Count == 1)
        {
            var elem = layout.InstanceFields[0];
            if (elem.IsArcManaged || LlvmTypeMapper.IsAggregate(elem.LlvmType))
            {
                for (int k = 0; k < layout.InlineArrayLength - 1; k++)
                {
                    int id = idx++;
                    var elemPtr = $"%srr.{id}";
                    sb.AppendLine($"  {elemPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 1, i32 {k}");
                    if (elem.IsArcManaged)
                    {
                        sb.AppendLine($"  %srv.{id} = load ptr, ptr {elemPtr}");
                        sb.AppendLine($"  call void @illvm_arc_retain(ptr %srv.{id})");
                    }
                    else
                    {
                        EmitRetainStructFields(elem.ConcreteFieldType, elemPtr, sb, ref idx);
                    }
                }
            }
        }
    }

    /// <summary>为含 ARC 引用字段的值类型数组元素生成 retain/release 回调，供运行时数组拷贝与析构使用。</summary>
    public (string Retain, string Release) GetOrEmitArrayStructHelpers(TypeReference structType)
    {
        var layout = Types.GetOrCreateLayout(structType);
        string key = layout.SpecType.Key;
        if (_arrayStructHelpers.TryGetValue(key, out var existing)) return existing;
        string retainSym = $"__illvm_arr_retain_{layout.TypeId}";
        string releaseSym = $"__illvm_arr_release_{layout.TypeId}";
        _arrayStructHelpers[key] = (retainSym, releaseSym);

        Funcs.AppendLine($"define internal void @{retainSym}(ptr %elem) unnamed_addr {HelperFnAttrs} {{");
        Funcs.AppendLine("entry:");
        int ridx = 0;
        EmitRetainStructFields(structType, "%elem", Funcs, ref ridx);
        Funcs.AppendLine("  ret void");
        Funcs.AppendLine("}");

        Funcs.AppendLine($"define internal void @{releaseSym}(ptr %elem) unnamed_addr {HelperFnAttrs} {{");
        Funcs.AppendLine("entry:");
        int didx = 0;
        EmitReleaseStructFields(structType, "%elem", ref didx, clearFields: false, target: Funcs);
        Funcs.AppendLine("  ret void");
        Funcs.AppendLine("}");
        return (retainSym, releaseSym);
    }

    public void EmitClassDestructor(TypeLayoutInfo layout)
    {
        if (!NeedsClassDestroy(layout))
            return;
        Funcs.AppendLine($"define internal void @{layout.DestroyFunctionName}(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
        Funcs.AppendLine("entry:");

        // 遵循标准 C#/.NET 语义：仅在类显式定义了终结器（~T() / Finalize）时在 ARC 归零销毁前确定性调用；
        // IDisposable.Dispose() 仅由 using / 显式调用触发，避免误销毁 CommandRegistration 等可丢弃令牌对象。
        var specFinalize = InterfaceDispatchResolver.FindFinalizeMethod(layout.SpecType);
        if (specFinalize != null)
        {
            Funcs.AppendLine("  %dtor.err = alloca swifterror ptr");
            Funcs.AppendLine("  store ptr null, ptr %dtor.err");
            Funcs.AppendLine($"  call void @{ResolveMethodSymbol(specFinalize)}(ptr %obj, ptr swifterror %dtor.err)");
            Funcs.AppendLine("  %dtor.ex = load ptr, ptr %dtor.err");
            Funcs.AppendLine("  call void @illvm_arc_release(ptr %dtor.ex)");
        }
        else if (IsIteratorStateMachine(layout))
        {
            // 迭代器状态机被 ARC 归零释放时确定性执行 Dispose，确保其 finally 清理逻辑（RAII）运行。
            var iteratorDispose = InterfaceDispatchResolver.FindDisposeMethod(layout.SpecType);
            if (iteratorDispose != null)
            {
                Funcs.AppendLine("  %dtor.err = alloca swifterror ptr");
                Funcs.AppendLine("  store ptr null, ptr %dtor.err");
                Funcs.AppendLine($"  call void @{ResolveMethodSymbol(iteratorDispose)}(ptr %obj, ptr swifterror %dtor.err)");
                Funcs.AppendLine("  %dtor.ex = load ptr, ptr %dtor.err");
                Funcs.AppendLine("  call void @illvm_arc_release(ptr %dtor.ex)");
            }
        }

        int idx = 0;
        var pendingPtrs = new List<string>(4);
        void FlushPendingReleases()
        {
            while (pendingPtrs.Count >= 4)
            {
                Funcs.AppendLine($"  call void @illvm_arc_release_4(ptr {pendingPtrs[0]}, ptr {pendingPtrs[1]}, ptr {pendingPtrs[2]}, ptr {pendingPtrs[3]})");
                pendingPtrs.RemoveRange(0, 4);
            }
            if (pendingPtrs.Count == 3)
                Funcs.AppendLine($"  call void @illvm_arc_release_3(ptr {pendingPtrs[0]}, ptr {pendingPtrs[1]}, ptr {pendingPtrs[2]})");
            else if (pendingPtrs.Count == 2)
                Funcs.AppendLine($"  call void @illvm_arc_release_2(ptr {pendingPtrs[0]}, ptr {pendingPtrs[1]})");
            else if (pendingPtrs.Count == 1)
                Funcs.AppendLine($"  call void @illvm_arc_release(ptr {pendingPtrs[0]})");
            pendingPtrs.Clear();
        }
        foreach (var field in layout.InstanceFields)
        {
            if (field.IsArcManaged)
            {
                if (Ownership != null && Ownership.IsNonOwningField(layout.SpecType, field.Field))
                    continue;
                int id = idx++;
                Funcs.AppendLine($"  %fp.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr %obj, i32 0, i32 {field.LlvmFieldIndex}");
                Funcs.AppendLine($"  %fv.{id} = load ptr, ptr %fp.{id}");
                pendingPtrs.Add($"%fv.{id}");
                if (pendingPtrs.Count == 4) FlushPendingReleases();
            }
            else if (LlvmTypeMapper.IsAggregate(field.LlvmType))
            {
                FlushPendingReleases();
                int id = idx++;
                var subPtr = $"%fp.{id}";
                Funcs.AppendLine($"  {subPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr %obj, i32 0, i32 {field.LlvmFieldIndex}");
                EmitReleaseStructFields(field.ConcreteFieldType, subPtr, ref idx, clearFields: false);
            }
        }
        FlushPendingReleases();
        Funcs.AppendLine("  ret void");
        Funcs.AppendLine("}");
        Funcs.AppendLine();
    }

    public void EmitInterfaceDispatchThunk(SpecializedMethod ifaceCall)
    {
        var def = ifaceCall.Definition;
        var ctx = ifaceCall.Context;
        var thunkName = MangleInterfaceDispatchName(ifaceCall);
        var concreteRet = ctx.Substitute(def.ReturnType);
        var retLlvm = Types.MapType(concreteRet);

        int totalArgs = GetTotalArgCount(def);
        var paramDefs = new List<string>(totalArgs + 1);
        var passArgs = new List<string>(totalArgs + 1);
        for (int i = 0; i < totalArgs; i++)
        {
            var (pt, _, _) = GetArgInfo(ifaceCall, i);
            paramDefs.Add($"{pt} %arg.{i}");
            passArgs.Add($"{pt} %arg.{i}");
        }
        paramDefs.Add("ptr swifterror %eh.err");
        passArgs.Add("ptr swifterror %eh.err");

        var ifaceFullName = def.DeclaringType.FullName;
        var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(def, ctx);
        var cases = new List<(int TypeId, SpecializedMethod Impl)>();
        var boxCases = new List<(BoxedTypeInfo Box, SpecializedMethod? Impl, string Kind)>();
        var arrayHelper = ReachabilityAnalyzer.ResolveArrayInterfaceHelper(ifaceCall);

        bool isObjectVirtual = ifaceFullName == "System.Object";
        bool isGenericVirtual = !def.DeclaringType.IsInterface && !isObjectVirtual && def.HasGenericParameters;
        if (!isObjectVirtual && !isGenericVirtual)
        {
            var stringDef = def.Module.TypeSystem.String.Resolve();
            if (stringDef != null)
            {
                var stringSpec = new SpecializedType(stringDef, Array.Empty<TypeReference>());
                if (InterfaceDispatchResolver.ImplementsInterface(stringSpec, ifaceFullName, ifaceCall.TypeArgs))
                {
                    var strImpl = InterfaceDispatchResolver.FindInterfaceImpl(
                        stringSpec, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs,
                        sigKey, def.Name, def.Parameters.Count);
                    if (strImpl != null && strImpl.Definition.HasBody)
                        cases.Add((-10, strImpl));
                }
            }
        }
        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract)
                continue;
            if (ConstructedTypeKeys != null && !ConstructedTypeKeys.Contains(layout.SpecType.Key))
                continue;
            if (isGenericVirtual)
            {
                bool derives = false;
                var d = layout.Type;
                while (d != null)
                {
                    if (d.FullName == ifaceFullName) { derives = true; break; }
                    d = d.BaseType?.Resolve();
                }
                if (!derives) continue;

                var cur = layout.SpecType;
                SpecializedMethod? gvmImpl = null;
                while (cur != null && gvmImpl == null)
                {
                    foreach (var m in cur.Definition.Methods)
                    {
                        if (m.IsVirtual && !m.IsStatic && !m.IsAbstract && m.HasBody &&
                            m.HasGenericParameters &&
                            m.GenericParameters.Count == ifaceCall.MethodArgs.Length &&
                            m.Name == def.Name &&
                            m.Parameters.Count == def.Parameters.Count &&
                            !InterfaceDispatchResolver.IsPrivateExplicitInterfaceImpl(m))
                        {
                            var candCtx = new GenericContext(cur.TypeArgs, ifaceCall.MethodArgs);
                            if (TypeLayoutEngine.GetVirtualSignatureKey(m, candCtx) == sigKey)
                            {
                                gvmImpl = new SpecializedMethod(m, cur.TypeArgs, ifaceCall.MethodArgs);
                                break;
                            }
                        }
                    }
                    if (cur.Definition.BaseType == null || cur.Definition.BaseType.FullName == "System.Object")
                        break;
                    var nextRef = cur.Context.Substitute(cur.Definition.BaseType);
                    var nextDef = nextRef.Resolve();
                    cur = nextDef != null ? new SpecializedType(nextDef, GenericContext.ExtractTypeArgs(nextRef)) : null;
                }
                if (gvmImpl != null)
                    cases.Add((layout.Type.FullName == "System.String" ? -10 : layout.TypeId, gvmImpl));
                continue;
            }
            if (isObjectVirtual)
            {
                if (layout.VTableSlotLookup.TryGetValue(sigKey, out int slotIdx))
                {
                    var impl = layout.VTableSlots[slotIdx].Implementation;
                    if (impl.Definition.HasBody)
                        cases.Add((layout.Type.FullName == "System.String" ? -10 : layout.TypeId, impl));
                }
                continue;
            }
            if (!InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, ifaceFullName, ifaceCall.TypeArgs))
                continue;

            var ifaceImpl = InterfaceDispatchResolver.FindInterfaceImpl(
                layout.SpecType, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs,
                sigKey, def.Name, def.Parameters.Count, layout);
            if (ifaceImpl != null && ifaceImpl.Definition.HasBody)
                cases.Add((layout.Type.FullName == "System.String" ? -10 : layout.TypeId, ifaceImpl));
        }

        foreach (var box in _orderedBoxedTypes)
        {
            var vtDef = box.ValueType.Resolve();
            if (vtDef == null) continue;
            var vtArgs = GenericContext.ExtractTypeArgs(box.ValueType);
            var vtSpec = new SpecializedType(vtDef, vtArgs);

            if (isObjectVirtual)
            {
                MethodDefinition? objOverride = null;
                foreach (var m in vtDef.Methods)
                {
                    if (!m.IsStatic && !m.IsAbstract && !m.HasGenericParameters && m.HasBody &&
                        m.Name == def.Name && m.Parameters.Count == def.Parameters.Count)
                    {
                        if (def.Parameters.Count == 0 ||
                            (def.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Object"))
                        {
                            objOverride = m;
                            break;
                        }
                    }
                }
                if (objOverride != null)
                {
                    boxCases.Add((box, new SpecializedMethod(objOverride, vtArgs, []), "override"));
                }
                else if (def.Name == "ToString" && totalArgs == 1 && vtDef.IsEnum)
                {
                    boxCases.Add((box, null, "enum_tostring"));
                }
                else if (def.Name == "Equals" && totalArgs == 2)
                {
                    if (!LlvmTypeMapper.IsAggregate(box.PayloadLlvmType))
                    {
                        boxCases.Add((box, null, "scalar_equals"));
                    }
                    else
                    {
                        var eqT = vtDef.Methods.FirstOrDefault(m =>
                            !m.IsStatic && !m.IsAbstract && !m.HasGenericParameters && m.HasBody &&
                            m.Name == "Equals" && m.Parameters.Count == 1 &&
                            m.Parameters[0].ParameterType.Resolve()?.FullName == vtDef.FullName);
                        if (eqT != null)
                            boxCases.Add((box, new SpecializedMethod(eqT, vtArgs, []), "equatable_equals"));
                        else
                        {
                            var vtLayout = Types.GetOrCreateLayout(box.ValueType);
                            if (vtLayout != null && vtLayout.InstanceFields.All(f => !LlvmTypeMapper.IsAggregate(f.LlvmType)))
                                boxCases.Add((box, null, "struct_equals"));
                        }
                    }
                }
                else if (def.Name == "GetHashCode" && totalArgs == 1 &&
                         box.PayloadLlvmType is "i1" or "i8" or "i16" or "i32" or "i64" or "float" or "double")
                {
                    boxCases.Add((box, null, "scalar_hash"));
                }
                continue;
            }

            if (!InterfaceDispatchResolver.ImplementsInterface(vtSpec, ifaceFullName, ifaceCall.TypeArgs))
                continue;
            var bImpl = InterfaceDispatchResolver.FindInterfaceImpl(
                vtSpec, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs,
                sigKey, def.Name, def.Parameters.Count);
            if (bImpl != null && bImpl.Definition.HasBody)
                boxCases.Add((box, bImpl, "override"));
        }

        bool useTableDispatch = cases.Count >= 4;
        if (useTableDispatch)
        {
            cases.Sort((a, b) => a.TypeId.CompareTo(b.TypeId));
            var tidElems = string.Join(", ", cases.Select(c => $"i32 {c.TypeId}"));
            var fnElems = string.Join(", ", cases.Select(c => $"ptr @{ResolveMethodSymbol(c.Impl)}"));
            Globals.AppendLine($"@__iface_tids_{thunkName} = private unnamed_addr constant [{cases.Count} x i32] [{tidElems}]");
            Globals.AppendLine($"@__iface_fns_{thunkName} = private unnamed_addr constant [{cases.Count} x ptr] [{fnElems}]");
        }

        Funcs.AppendLine($"define internal {retLlvm} @{thunkName}({string.Join(", ", paramDefs)}) unnamed_addr {HelperFnAttrs} {{");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %vt.ptr.addr = getelementptr inbounds %IllvmObjectHeader, ptr %arg.0, i32 0, i32 0");
        Funcs.AppendLine("  %vt.ptr = load ptr, ptr %vt.ptr.addr");
        Funcs.AppendLine("  %tid.addr = getelementptr inbounds %IllvmVTable, ptr %vt.ptr, i32 0, i32 1");
        Funcs.AppendLine("  %tid = load i32, ptr %tid.addr");

        bool needSwitch = isObjectVirtual || arrayHelper != null || boxCases.Count > 0 || !useTableDispatch;
        string defaultLabel = useTableDispatch ? "bb_table" : "bb_default";
        if (needSwitch)
        {
            Funcs.AppendLine($"  switch i32 %tid, label %{defaultLabel} [");
            if (isObjectVirtual)
            {
                Funcs.AppendLine("    i32 -10, label %bb_string");
                if (def.Name == "Equals" && totalArgs == 2)
                {
                    DeclareRaw("illvm_delegate_equals", "declare i32 @illvm_delegate_equals(ptr, ptr)");
                    Funcs.AppendLine("    i32 -20, label %bb_delegate");
                }
                else if (def.Name == "GetHashCode" && totalArgs == 1)
                {
                    DeclareRaw("illvm_delegate_hash", "declare i32 @illvm_delegate_hash(ptr)");
                    Funcs.AppendLine("    i32 -20, label %bb_delegate_hash");
                }
            }
            if (arrayHelper != null)
            {
                Funcs.AppendLine("    i32 -11, label %bb_array");
                Funcs.AppendLine("    i32 -12, label %bb_array");
            }
            if (!useTableDispatch)
            {
                for (int i = 0; i < cases.Count; i++)
                    Funcs.AppendLine($"    i32 {cases[i].TypeId}, label %bb_case_{i}");
            }
            for (int i = 0; i < boxCases.Count; i++)
                Funcs.AppendLine($"    i32 {boxCases[i].Box.TypeId}, label %bb_box_{i}");
            Funcs.AppendLine("  ]");
        }
        else
        {
            Funcs.AppendLine("  br label %bb_table");
        }

        if (useTableDispatch)
        {
            Funcs.AppendLine("bb_table:");
            Funcs.AppendLine($"  %tbl.fn = call ptr @illvm_iface_lookup(ptr @__iface_tids_{thunkName}, ptr @__iface_fns_{thunkName}, i32 {cases.Count}, i32 %tid)");
            Funcs.AppendLine("  %tbl.ok = icmp ne ptr %tbl.fn, null");
            Funcs.AppendLine("  br i1 %tbl.ok, label %bb_tbl_call, label %bb_default");
            Funcs.AppendLine("bb_tbl_call:");
            if (retLlvm == "void")
            {
                Funcs.AppendLine($"  tail call void %tbl.fn({string.Join(", ", passArgs)})");
                Funcs.AppendLine("  ret void");
            }
            else
            {
                Funcs.AppendLine($"  %r.tbl = tail call {retLlvm} %tbl.fn({string.Join(", ", passArgs)})");
                Funcs.AppendLine($"  ret {retLlvm} %r.tbl");
            }
        }

        if (arrayHelper != null)
        {
            Funcs.AppendLine("bb_array:");
            var arrCallee = ResolveMethodSymbol(arrayHelper);
            if (retLlvm == "void")
            {
                Funcs.AppendLine($"  call void @{arrCallee}({string.Join(", ", passArgs)})");
                Funcs.AppendLine("  ret void");
            }
            else
            {
                Funcs.AppendLine($"  %r.arr = call {retLlvm} @{arrCallee}({string.Join(", ", passArgs)})");
                Funcs.AppendLine($"  ret {retLlvm} %r.arr");
            }
        }

        if (isObjectVirtual)
        {
            Funcs.AppendLine("bb_string:");
            if (def.Name == "ToString" && totalArgs == 1)
            {
                Funcs.AppendLine("  call void @illvm_arc_retain(ptr %arg.0)");
                Funcs.AppendLine("  ret ptr %arg.0");
            }
            else if (def.Name == "Equals" && totalArgs == 2)
            {
                Funcs.AppendLine("  %sn = icmp eq ptr %arg.1, null");
                Funcs.AppendLine("  br i1 %sn, label %bb_str_eq_f, label %bb_str_eq_t");
                Funcs.AppendLine("bb_str_eq_t:");
                Funcs.AppendLine("  %svt1a = getelementptr inbounds %IllvmObjectHeader, ptr %arg.1, i32 0, i32 0");
                Funcs.AppendLine("  %svt1 = load ptr, ptr %svt1a");
                Funcs.AppendLine("  %stid1a = getelementptr inbounds %IllvmVTable, ptr %svt1, i32 0, i32 1");
                Funcs.AppendLine("  %stid1 = load i32, ptr %stid1a");
                Funcs.AppendLine("  %stok = icmp eq i32 %stid1, -10");
                Funcs.AppendLine("  br i1 %stok, label %bb_str_eq_c, label %bb_str_eq_f");
                Funcs.AppendLine("bb_str_eq_c:");
                Funcs.AppendLine("  %seq = call i32 @illvm_string_equals(ptr %arg.0, ptr %arg.1)");
                Funcs.AppendLine("  %seq1 = icmp ne i32 %seq, 0");
                Funcs.AppendLine("  ret i1 %seq1");
                Funcs.AppendLine("bb_str_eq_f:");
                Funcs.AppendLine("  ret i1 false");
                Funcs.AppendLine("bb_delegate:");
                Funcs.AppendLine("  %deq = call i32 @illvm_delegate_equals(ptr %arg.0, ptr %arg.1)");
                Funcs.AppendLine("  %deq1 = icmp ne i32 %deq, 0");
                Funcs.AppendLine("  ret i1 %deq1");
            }
            else if (def.Name == "GetHashCode" && totalArgs == 1)
            {
                Funcs.AppendLine("  %sh = call i32 @illvm_string_hash(ptr %arg.0)");
                Funcs.AppendLine("  ret i32 %sh");
                Funcs.AppendLine("bb_delegate_hash:");
                Funcs.AppendLine("  %dh = call i32 @illvm_delegate_hash(ptr %arg.0)");
                Funcs.AppendLine("  ret i32 %dh");
            }
            else
            {
                Funcs.AppendLine(retLlvm == "void" ? "  ret void" : $"  ret {retLlvm} {ZeroLiteral(retLlvm)}");
            }
        }

        if (!useTableDispatch)
        {
            for (int i = 0; i < cases.Count; i++)
            {
                Funcs.AppendLine($"bb_case_{i}:");
                var callee = ResolveMethodSymbol(cases[i].Impl);
                if (retLlvm == "void")
                {
                    Funcs.AppendLine($"  call void @{callee}({string.Join(", ", passArgs)})");
                    Funcs.AppendLine("  ret void");
                }
                else
                {
                    Funcs.AppendLine($"  %r.{i} = call {retLlvm} @{callee}({string.Join(", ", passArgs)})");
                    Funcs.AppendLine($"  ret {retLlvm} %r.{i}");
                }
            }
        }

        for (int i = 0; i < boxCases.Count; i++)
        {
            var (box, bImpl, kind) = boxCases[i];
            Funcs.AppendLine($"bb_box_{i}:");
            if (kind == "override")
            {
                var callee = ResolveMethodSymbol(bImpl!);
                Funcs.AppendLine($"  %ub.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                var bArgs = new List<string>(passArgs) { [0] = $"ptr %ub.{i}" };
                if (retLlvm == "void")
                {
                    Funcs.AppendLine($"  call void @{callee}({string.Join(", ", bArgs)})");
                    Funcs.AppendLine("  ret void");
                }
                else
                {
                    Funcs.AppendLine($"  %br.{i} = call {retLlvm} @{callee}({string.Join(", ", bArgs)})");
                    Funcs.AppendLine($"  ret {retLlvm} %br.{i}");
                }
            }
            else if (kind == "enum_tostring")
            {
                var vtDef = box.ValueType.Resolve()!;
                var helper = GetOrEmitEnumToStringHelper(vtDef);
                Funcs.AppendLine($"  %ep.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                Funcs.AppendLine($"  %ev.{i} = load {box.PayloadLlvmType}, ptr %ep.{i}");
                string i64Expr = $"%ev.{i}";
                if (box.PayloadLlvmType != "i64")
                {
                    bool isUnsigned = vtDef.Fields.FirstOrDefault(f => !f.IsStatic)?.FieldType.MetadataType is
                        MetadataType.Byte or MetadataType.UInt16 or MetadataType.UInt32 or MetadataType.UInt64;
                    Funcs.AppendLine($"  %ev64.{i} = {(isUnsigned ? "zext" : "sext")} {box.PayloadLlvmType} %ev.{i} to i64");
                    i64Expr = $"%ev64.{i}";
                }
                Funcs.AppendLine($"  %es.{i} = call ptr @{helper}(i64 {i64Expr})");
                Funcs.AppendLine($"  ret ptr %es.{i}");
            }
            else if (kind == "scalar_equals")
            {
                Funcs.AppendLine($"  %bn.{i} = icmp eq ptr %arg.1, null");
                Funcs.AppendLine($"  br i1 %bn.{i}, label %bb_box_eq_f_{i}, label %bb_box_eq_t_{i}");
                Funcs.AppendLine($"bb_box_eq_t_{i}:");
                Funcs.AppendLine($"  %bvt1a.{i} = getelementptr inbounds %IllvmObjectHeader, ptr %arg.1, i32 0, i32 0");
                Funcs.AppendLine($"  %bvt1.{i} = load ptr, ptr %bvt1a.{i}");
                Funcs.AppendLine($"  %btid1a.{i} = getelementptr inbounds %IllvmVTable, ptr %bvt1.{i}, i32 0, i32 1");
                Funcs.AppendLine($"  %btid1.{i} = load i32, ptr %btid1a.{i}");
                Funcs.AppendLine($"  %btok.{i} = icmp eq i32 %btid1.{i}, {box.TypeId}");
                Funcs.AppendLine($"  br i1 %btok.{i}, label %bb_box_eq_c_{i}, label %bb_box_eq_f_{i}");
                Funcs.AppendLine($"bb_box_eq_c_{i}:");
                Funcs.AppendLine($"  %bp0.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                Funcs.AppendLine($"  %bp1.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.1, i32 0, i32 1");
                Funcs.AppendLine($"  %bv0.{i} = load {box.PayloadLlvmType}, ptr %bp0.{i}");
                Funcs.AppendLine($"  %bv1.{i} = load {box.PayloadLlvmType}, ptr %bp1.{i}");
                if (box.PayloadLlvmType is "float" or "double")
                {
                    Funcs.AppendLine($"  %beq0.{i} = fcmp oeq {box.PayloadLlvmType} %bv0.{i}, %bv1.{i}");
                    Funcs.AppendLine($"  %bnan0.{i} = fcmp uno {box.PayloadLlvmType} %bv0.{i}, %bv0.{i}");
                    Funcs.AppendLine($"  %bnan1.{i} = fcmp uno {box.PayloadLlvmType} %bv1.{i}, %bv1.{i}");
                    Funcs.AppendLine($"  %bbnan.{i} = and i1 %bnan0.{i}, %bnan1.{i}");
                    Funcs.AppendLine($"  %beq.{i} = or i1 %beq0.{i}, %bbnan.{i}");
                    Funcs.AppendLine($"  ret i1 %beq.{i}");
                }
                else
                {
                    Funcs.AppendLine($"  %beq.{i} = icmp eq {box.PayloadLlvmType} %bv0.{i}, %bv1.{i}");
                    Funcs.AppendLine($"  ret i1 %beq.{i}");
                }
                Funcs.AppendLine($"bb_box_eq_f_{i}:");
                Funcs.AppendLine("  ret i1 false");
            }
            else if (kind == "struct_equals")
            {
                var vtLayout = Types.GetOrCreateLayout(box.ValueType)!;
                Funcs.AppendLine($"  %bn.{i} = icmp eq ptr %arg.1, null");
                Funcs.AppendLine($"  br i1 %bn.{i}, label %bb_box_eq_f_{i}, label %bb_box_eq_t_{i}");
                Funcs.AppendLine($"bb_box_eq_t_{i}:");
                Funcs.AppendLine($"  %bvt1a.{i} = getelementptr inbounds %IllvmObjectHeader, ptr %arg.1, i32 0, i32 0");
                Funcs.AppendLine($"  %bvt1.{i} = load ptr, ptr %bvt1a.{i}");
                Funcs.AppendLine($"  %btid1a.{i} = getelementptr inbounds %IllvmVTable, ptr %bvt1.{i}, i32 0, i32 1");
                Funcs.AppendLine($"  %btid1.{i} = load i32, ptr %btid1a.{i}");
                Funcs.AppendLine($"  %btok.{i} = icmp eq i32 %btid1.{i}, {box.TypeId}");
                Funcs.AppendLine($"  br i1 %btok.{i}, label %bb_box_eq_c_{i}, label %bb_box_eq_f_{i}");
                Funcs.AppendLine($"bb_box_eq_c_{i}:");
                if (vtLayout.InstanceFields.Count == 0)
                {
                    Funcs.AppendLine("  ret i1 true");
                }
                else
                {
                    Funcs.AppendLine($"  %bp0.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                    Funcs.AppendLine($"  %bp1.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.1, i32 0, i32 1");
                    string? acc = null;
                    for (int fi = 0; fi < vtLayout.InstanceFields.Count; fi++)
                    {
                        var f = vtLayout.InstanceFields[fi];
                        Funcs.AppendLine($"  %fp0.{i}_{fi} = getelementptr inbounds {box.PayloadLlvmType}, ptr %bp0.{i}, i32 0, i32 {f.LlvmFieldIndex}");
                        Funcs.AppendLine($"  %fp1.{i}_{fi} = getelementptr inbounds {box.PayloadLlvmType}, ptr %bp1.{i}, i32 0, i32 {f.LlvmFieldIndex}");
                        Funcs.AppendLine($"  %fv0.{i}_{fi} = load {f.LlvmType}, ptr %fp0.{i}_{fi}");
                        Funcs.AppendLine($"  %fv1.{i}_{fi} = load {f.LlvmType}, ptr %fp1.{i}_{fi}");
                        string feq = $"%feq.{i}_{fi}";
                        if (f.LlvmType is "float" or "double")
                        {
                            Funcs.AppendLine($"  %feq0.{i}_{fi} = fcmp oeq {f.LlvmType} %fv0.{i}_{fi}, %fv1.{i}_{fi}");
                            Funcs.AppendLine($"  %fnan0.{i}_{fi} = fcmp uno {f.LlvmType} %fv0.{i}_{fi}, %fv0.{i}_{fi}");
                            Funcs.AppendLine($"  %fnan1.{i}_{fi} = fcmp uno {f.LlvmType} %fv1.{i}_{fi}, %fv1.{i}_{fi}");
                            Funcs.AppendLine($"  %fbnan.{i}_{fi} = and i1 %fnan0.{i}_{fi}, %fnan1.{i}_{fi}");
                            Funcs.AppendLine($"  {feq} = or i1 %feq0.{i}_{fi}, %fbnan.{i}_{fi}");
                        }
                        else if (f.LlvmType == "ptr" && f.ConcreteFieldType.MetadataType == MetadataType.String)
                        {
                            DeclareRaw("illvm_string_equals", "declare i32 @illvm_string_equals(ptr, ptr)");
                            Funcs.AppendLine($"  %fseq.{i}_{fi} = call i32 @illvm_string_equals(ptr %fv0.{i}_{fi}, ptr %fv1.{i}_{fi})");
                            Funcs.AppendLine($"  {feq} = icmp ne i32 %fseq.{i}_{fi}, 0");
                        }
                        else
                        {
                            Funcs.AppendLine($"  {feq} = icmp eq {f.LlvmType} %fv0.{i}_{fi}, %fv1.{i}_{fi}");
                        }
                        if (acc == null) acc = feq;
                        else
                        {
                            string nextAcc = $"%facc.{i}_{fi}";
                            Funcs.AppendLine($"  {nextAcc} = and i1 {acc}, {feq}");
                            acc = nextAcc;
                        }
                    }
                    Funcs.AppendLine($"  ret i1 {acc}");
                }
                Funcs.AppendLine($"bb_box_eq_f_{i}:");
                Funcs.AppendLine("  ret i1 false");
            }
            else if (kind == "equatable_equals")
            {
                var callee = ResolveMethodSymbol(bImpl!);
                Funcs.AppendLine($"  %bn.{i} = icmp eq ptr %arg.1, null");
                Funcs.AppendLine($"  br i1 %bn.{i}, label %bb_box_eq_f_{i}, label %bb_box_eq_t_{i}");
                Funcs.AppendLine($"bb_box_eq_t_{i}:");
                Funcs.AppendLine($"  %bvt1a.{i} = getelementptr inbounds %IllvmObjectHeader, ptr %arg.1, i32 0, i32 0");
                Funcs.AppendLine($"  %bvt1.{i} = load ptr, ptr %bvt1a.{i}");
                Funcs.AppendLine($"  %btid1a.{i} = getelementptr inbounds %IllvmVTable, ptr %bvt1.{i}, i32 0, i32 1");
                Funcs.AppendLine($"  %btid1.{i} = load i32, ptr %btid1a.{i}");
                Funcs.AppendLine($"  %btok.{i} = icmp eq i32 %btid1.{i}, {box.TypeId}");
                Funcs.AppendLine($"  br i1 %btok.{i}, label %bb_box_eq_c_{i}, label %bb_box_eq_f_{i}");
                Funcs.AppendLine($"bb_box_eq_c_{i}:");
                Funcs.AppendLine($"  %bp0.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                Funcs.AppendLine($"  %bp1.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.1, i32 0, i32 1");
                Funcs.AppendLine($"  %bv1.{i} = load {box.PayloadLlvmType}, ptr %bp1.{i}");
                Funcs.AppendLine($"  %beq.{i} = call i1 @{callee}(ptr %bp0.{i}, {box.PayloadLlvmType} %bv1.{i}, ptr swifterror %eh.err)");
                Funcs.AppendLine($"  ret i1 %beq.{i}");
                Funcs.AppendLine($"bb_box_eq_f_{i}:");
                Funcs.AppendLine("  ret i1 false");
            }
            else if (kind == "struct_equals")
            {
                var vtLayout = Types.GetOrCreateLayout(box.ValueType)!;
                Funcs.AppendLine($"  %bn.{i} = icmp eq ptr %arg.1, null");
                Funcs.AppendLine($"  br i1 %bn.{i}, label %bb_box_eq_f_{i}, label %bb_box_eq_t_{i}");
                Funcs.AppendLine($"bb_box_eq_t_{i}:");
                Funcs.AppendLine($"  %bvt1a.{i} = getelementptr inbounds %IllvmObjectHeader, ptr %arg.1, i32 0, i32 0");
                Funcs.AppendLine($"  %bvt1.{i} = load ptr, ptr %bvt1a.{i}");
                Funcs.AppendLine($"  %btid1a.{i} = getelementptr inbounds %IllvmVTable, ptr %bvt1.{i}, i32 0, i32 1");
                Funcs.AppendLine($"  %btid1.{i} = load i32, ptr %btid1a.{i}");
                Funcs.AppendLine($"  %btok.{i} = icmp eq i32 %btid1.{i}, {box.TypeId}");
                Funcs.AppendLine($"  br i1 %btok.{i}, label %bb_box_eq_c_{i}, label %bb_box_eq_f_{i}");
                Funcs.AppendLine($"bb_box_eq_c_{i}:");
                if (vtLayout.InstanceFields.Count == 0)
                {
                    Funcs.AppendLine("  ret i1 true");
                }
                else
                {
                    Funcs.AppendLine($"  %bp0.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                    Funcs.AppendLine($"  %bp1.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.1, i32 0, i32 1");
                    string? acc = null;
                    for (int fi = 0; fi < vtLayout.InstanceFields.Count; fi++)
                    {
                        var f = vtLayout.InstanceFields[fi];
                        Funcs.AppendLine($"  %fp0.{i}_{fi} = getelementptr inbounds {box.PayloadLlvmType}, ptr %bp0.{i}, i32 0, i32 {f.LlvmFieldIndex}");
                        Funcs.AppendLine($"  %fp1.{i}_{fi} = getelementptr inbounds {box.PayloadLlvmType}, ptr %bp1.{i}, i32 0, i32 {f.LlvmFieldIndex}");
                        Funcs.AppendLine($"  %fv0.{i}_{fi} = load {f.LlvmType}, ptr %fp0.{i}_{fi}");
                        Funcs.AppendLine($"  %fv1.{i}_{fi} = load {f.LlvmType}, ptr %fp1.{i}_{fi}");
                        string feq = $"%feq.{i}_{fi}";
                        if (f.LlvmType is "float" or "double")
                        {
                            Funcs.AppendLine($"  %feq0.{i}_{fi} = fcmp oeq {f.LlvmType} %fv0.{i}_{fi}, %fv1.{i}_{fi}");
                            Funcs.AppendLine($"  %fnan0.{i}_{fi} = fcmp uno {f.LlvmType} %fv0.{i}_{fi}, %fv0.{i}_{fi}");
                            Funcs.AppendLine($"  %fnan1.{i}_{fi} = fcmp uno {f.LlvmType} %fv1.{i}_{fi}, %fv1.{i}_{fi}");
                            Funcs.AppendLine($"  %fbnan.{i}_{fi} = and i1 %fnan0.{i}_{fi}, %fnan1.{i}_{fi}");
                            Funcs.AppendLine($"  {feq} = or i1 %feq0.{i}_{fi}, %fbnan.{i}_{fi}");
                        }
                        else if (f.LlvmType == "ptr" && f.ConcreteFieldType.MetadataType == MetadataType.String)
                        {
                            DeclareRaw("illvm_string_equals", "declare i32 @illvm_string_equals(ptr, ptr)");
                            Funcs.AppendLine($"  %fseq.{i}_{fi} = call i32 @illvm_string_equals(ptr %fv0.{i}_{fi}, ptr %fv1.{i}_{fi})");
                            Funcs.AppendLine($"  {feq} = icmp ne i32 %fseq.{i}_{fi}, 0");
                        }
                        else
                        {
                            Funcs.AppendLine($"  {feq} = icmp eq {f.LlvmType} %fv0.{i}_{fi}, %fv1.{i}_{fi}");
                        }
                        if (acc == null) acc = feq;
                        else
                        {
                            string nextAcc = $"%facc.{i}_{fi}";
                            Funcs.AppendLine($"  {nextAcc} = and i1 {acc}, {feq}");
                            acc = nextAcc;
                        }
                    }
                    Funcs.AppendLine($"  ret i1 {acc}");
                }
                Funcs.AppendLine($"bb_box_eq_f_{i}:");
                Funcs.AppendLine("  ret i1 false");
            }
            else if (kind == "scalar_hash")
            {
                Funcs.AppendLine($"  %bp0.{i} = getelementptr inbounds {box.BoxLlvmType}, ptr %arg.0, i32 0, i32 1");
                Funcs.AppendLine($"  %bv0.{i} = load {box.PayloadLlvmType}, ptr %bp0.{i}");
                if (box.PayloadLlvmType == "i32")
                    Funcs.AppendLine($"  ret i32 %bv0.{i}");
                else if (box.PayloadLlvmType == "float")
                {
                    Funcs.AppendLine($"  %bh.{i} = bitcast float %bv0.{i} to i32");
                    Funcs.AppendLine($"  ret i32 %bh.{i}");
                }
                else if (box.PayloadLlvmType == "double")
                {
                    Funcs.AppendLine($"  %bd.{i} = bitcast double %bv0.{i} to i64");
                    Funcs.AppendLine($"  %bhi.{i} = lshr i64 %bd.{i}, 32");
                    Funcs.AppendLine($"  %bx.{i} = xor i64 %bd.{i}, %bhi.{i}");
                    Funcs.AppendLine($"  %bh.{i} = trunc i64 %bx.{i} to i32");
                    Funcs.AppendLine($"  ret i32 %bh.{i}");
                }
                else if (box.PayloadLlvmType == "i64")
                {
                    Funcs.AppendLine($"  %bhi.{i} = lshr i64 %bv0.{i}, 32");
                    Funcs.AppendLine($"  %bx.{i} = xor i64 %bv0.{i}, %bhi.{i}");
                    Funcs.AppendLine($"  %bh.{i} = trunc i64 %bx.{i} to i32");
                    Funcs.AppendLine($"  ret i32 %bh.{i}");
                }
                else
                {
                    Funcs.AppendLine($"  %bh.{i} = zext {box.PayloadLlvmType} %bv0.{i} to i32");
                    Funcs.AppendLine($"  ret i32 %bh.{i}");
                }
            }
        }

        Funcs.AppendLine("bb_default:");
        if ((isObjectVirtual || def.DeclaringType.IsInterface) && def.HasBody && !def.IsAbstract)
        {
            var baseSym = ResolveMethodSymbol(ifaceCall);
            if (retLlvm == "void")
            {
                Funcs.AppendLine($"  call void @{baseSym}({string.Join(", ", passArgs)})");
                Funcs.AppendLine("  ret void");
            }
            else
            {
                Funcs.AppendLine($"  %r.def = call {retLlvm} @{baseSym}({string.Join(", ", passArgs)})");
                Funcs.AppendLine($"  ret {retLlvm} %r.def");
            }
        }
        else
        {
            Funcs.AppendLine(retLlvm == "void" ? "  ret void" : $"  ret {retLlvm} {ZeroLiteral(retLlvm)}");
        }
        Funcs.AppendLine("}");
        Funcs.AppendLine();
    }

    public void RegisterStaticConstructors(List<SpecializedMethod> staticConstructors)
    {
        foreach (var cctor in staticConstructors)
        {
            var typeKey = new SpecializedType(cctor.Definition.DeclaringType, cctor.TypeArgs).Key;
            if (_cctorEnsureHelpers.ContainsKey(typeKey)) continue;
            var cctorSym = LlvmTypeMapper.MangleMethodName(cctor);
            var doneGlobal = $"@__cctor_done_{cctorSym}";
            var ensureFn = $"__ensure_cctor_{cctorSym}";
            _cctorEnsureHelpers[typeKey] = ensureFn;

            Globals.AppendLine($"{doneGlobal} = internal global i1 false");
            _helperFuncs.AppendLine($"define internal void @{ensureFn}(ptr swifterror %eh.err) unnamed_addr {HelperFnAttrs} {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine($"  %done = load i1, ptr {doneGlobal}");
            _helperFuncs.AppendLine("  br i1 %done, label %ret, label %init");
            _helperFuncs.AppendLine("init:");
            _helperFuncs.AppendLine($"  store i1 true, ptr {doneGlobal}");
            _helperFuncs.AppendLine($"  call void @{cctorSym}(ptr swifterror %eh.err)");
            _helperFuncs.AppendLine("  ret void");
            _helperFuncs.AppendLine("ret:");
            _helperFuncs.AppendLine("  ret void");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
        }
    }

    public string? GetCctorEnsureHelper(TypeReference concreteDecl)
    {
        var def = concreteDecl.Resolve();
        if (def == null) return null;
        var key = new SpecializedType(def, GenericContext.ExtractTypeArgs(concreteDecl)).Key;
        return _cctorEnsureHelpers.TryGetValue(key, out var fn) ? fn : null;
    }

    public void EmitNativeMain(
        SpecializedMethod entryPoint,
        List<SpecializedMethod> staticConstructors,
        List<(FieldDefinition Field, TypeReference ConcreteDeclType, TypeReference ConcreteFieldType)> staticFields,
        bool releaseStaticsOnExit = true,
        List<SpecializedMethod>? moduleInitializers = null)
    {
        var entryName = LlvmTypeMapper.MangleMethodName(entryPoint);
        var retType = Types.MapType(entryPoint.Definition.ReturnType);

        Funcs.AppendLine("define i32 @illvm_user_main() {");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %main.err = alloca swifterror ptr");
        Funcs.AppendLine("  store ptr null, ptr %main.err");
        int mainParamCount = entryPoint.Definition.Parameters.Count;
        if (mainParamCount > 1)
            throw new NotSupportedException("Main supports 0 parameters or 1 parameter (string[] args).");

        // 执行所有程序集的 [ModuleInitializer] (<Module>::.cctor)，按依赖顺序先于 Main() 运行
        if (moduleInitializers != null)
        {
            for (int mi = 0; mi < moduleInitializers.Count; mi++)
            {
                var miSym = ResolveMethodSymbol(moduleInitializers[mi]);
                Funcs.AppendLine($"  call void @{miSym}(ptr swifterror %main.err)");
                Funcs.AppendLine($"  %mi.ex.{mi} = load ptr, ptr %main.err");
                Funcs.AppendLine($"  %mi.has.{mi} = icmp ne ptr %mi.ex.{mi}, null");
                Funcs.AppendLine($"  br i1 %mi.has.{mi}, label %main_unhandled, label %main_mi_ok_{mi}");
                Funcs.AppendLine($"main_mi_ok_{mi}:");
            }
        }

        // 按 ECMA-335 规范：静态构造函数 (.cctor) 按需懒初始化，仅在入口类自身有 .cctor 时在 Main 前触发
        var entryEnsure = GetCctorEnsureHelper(entryPoint.Definition.DeclaringType);
        if (entryEnsure != null)
        {
            Funcs.AppendLine($"  call void @{entryEnsure}(ptr swifterror %main.err)");
            Funcs.AppendLine("  %cctor.ex = load ptr, ptr %main.err");
            Funcs.AppendLine("  %cctor.has = icmp ne ptr %cctor.ex, null");
            Funcs.AppendLine("  br i1 %cctor.has, label %main_unhandled, label %main_run");
            Funcs.AppendLine("main_run:");
        }

        string callArgs = "ptr swifterror %main.err";
        if (mainParamCount == 1)
        {
            Funcs.AppendLine("  %cli_args = call ptr @illvm_get_args()");
            callArgs = "ptr %cli_args, ptr swifterror %main.err";
        }

        string rcVal;
        if (retType == "i32")
        {
            Funcs.AppendLine($"  %rc = call i32 @{entryName}({callArgs})");
            rcVal = "%rc";
        }
        else if (retType == "void")
        {
            Funcs.AppendLine($"  call void @{entryName}({callArgs})");
            rcVal = "0";
        }
        else
        {
            throw new NotSupportedException($"Unsupported Main return type: {entryPoint.Definition.ReturnType.FullName}");
        }

        if (mainParamCount == 1)
        {
            Funcs.AppendLine("  call void @illvm_arc_release(ptr %cli_args)");
        }

        Funcs.AppendLine("  %main.ex = load ptr, ptr %main.err");
        Funcs.AppendLine("  %main.has = icmp ne ptr %main.ex, null");
        Funcs.AppendLine("  br i1 %main.has, label %main_unhandled, label %main_done");
        Funcs.AppendLine("main_unhandled:");
        Funcs.AppendLine("  %unh.ex = load ptr, ptr %main.err");
        Funcs.AppendLine("  call void @illvm_eh_report_unhandled(ptr %unh.ex)");
        Funcs.AppendLine("  ret i32 1");
        Funcs.AppendLine("main_done:");

        if (releaseStaticsOnExit)
        {
            int sfIdx = 0;
            foreach (var (sf, declType, fieldType) in staticFields)
            {
                var sym = LlvmTypeMapper.MangleStaticFieldName(declType, sf);
                if (TypeLayoutEngine.IsArcManaged(fieldType))
                {
                    Funcs.AppendLine($"  %sf.{sfIdx} = load ptr, ptr {sym}");
                    Funcs.AppendLine($"  call void @illvm_arc_release(ptr %sf.{sfIdx})");
                    Funcs.AppendLine($"  store ptr null, ptr {sym}");
                    sfIdx++;
                }
                else if (LlvmTypeMapper.IsAggregate(Types.MapType(fieldType)))
                {
                    EmitReleaseStructFields(fieldType, sym, ref sfIdx, clearFields: true);
                }
            }
        }

        Funcs.AppendLine($"  ret i32 {rcVal}");
        Funcs.AppendLine("}");
        Funcs.AppendLine();

        EmitRuntimeDelegateBridge("illvm_rt_invoke_action", []);
        EmitRuntimeDelegateBridge("illvm_rt_invoke_action_i32_i32", ["i32", "i32"]);
        EmitRuntimeDelegateBridge("illvm_rt_invoke_action_i64_i32", ["i64", "i32"]);
        EmitRuntimeDelegateBridge("illvm_rt_invoke_action_i32_u32_i32_i32", ["i32", "i32", "i32", "i32"]);
    }

    /// <summary>
    /// 为 C 运行时（async.c / threading.c）发射标准 ABI 的托管委托调用桥接：
    /// 正确初始化并传递 LLVM swifterror 槽位，防止 C 侧 callee-saved 寄存器残留（如 x86_64 r12 / aarch64 x21）
    /// 被托管函数误判为异常对象而直接提前 unwind；返回未捕获的托管异常指针（无异常时为 null）。
    /// </summary>
    private void EmitRuntimeDelegateBridge(string name, string[] argTypes)
    {
        var paramDefs = new List<string> { "ptr %dlg" };
        var staticArgs = new List<string>();
        var instArgs = new List<string> { "ptr %tgt" };
        for (int i = 0; i < argTypes.Length; i++)
        {
            paramDefs.Add($"{argTypes[i]} %a{i}");
            staticArgs.Add($"{argTypes[i]} %a{i}");
            instArgs.Add($"{argTypes[i]} %a{i}");
        }
        staticArgs.Add("ptr swifterror %rt.err");
        instArgs.Add("ptr swifterror %rt.err");

        Funcs.AppendLine($"define ptr @{name}({string.Join(", ", paramDefs)}) {{");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %is_null = icmp eq ptr %dlg, null");
        Funcs.AppendLine("  br i1 %is_null, label %ret_null, label %load_fn");
        Funcs.AppendLine("load_fn:");
        Funcs.AppendLine("  %fp = getelementptr inbounds %IllvmDelegate, ptr %dlg, i32 0, i32 2");
        Funcs.AppendLine("  %fn = load ptr, ptr %fp");
        Funcs.AppendLine("  %fn_null = icmp eq ptr %fn, null");
        Funcs.AppendLine("  br i1 %fn_null, label %ret_null, label %dispatch");
        Funcs.AppendLine("dispatch:");
        Funcs.AppendLine("  %rt.err = alloca swifterror ptr");
        Funcs.AppendLine("  store ptr null, ptr %rt.err");
        Funcs.AppendLine("  %tp = getelementptr inbounds %IllvmDelegate, ptr %dlg, i32 0, i32 1");
        Funcs.AppendLine("  %tgt = load ptr, ptr %tp");
        Funcs.AppendLine("  %is_st = icmp eq ptr %tgt, null");
        Funcs.AppendLine("  br i1 %is_st, label %call_st, label %call_inst");
        Funcs.AppendLine("call_st:");
        Funcs.AppendLine($"  call void %fn({string.Join(", ", staticArgs)})");
        Funcs.AppendLine("  br label %done");
        Funcs.AppendLine("call_inst:");
        Funcs.AppendLine($"  call void %fn({string.Join(", ", instArgs)})");
        Funcs.AppendLine("  br label %done");
        Funcs.AppendLine("done:");
        Funcs.AppendLine("  %ex = load ptr, ptr %rt.err");
        Funcs.AppendLine("  ret ptr %ex");
        Funcs.AppendLine("ret_null:");
        Funcs.AppendLine("  ret ptr null");
        Funcs.AppendLine("}");
        Funcs.AppendLine();
    }

    private void EmitReleaseStructFields(TypeReference structType, string structPtrExpr, ref int idx, bool clearFields, StringBuilder? target = null)
    {
        var sb = target ?? Funcs;
        var resolved = structType.Resolve();
        if (resolved == null || resolved.IsEnum) return;
        var layout = Types.GetOrCreateLayout(structType);
        foreach (var f in layout.InstanceFields)
        {
            if (f.IsArcManaged)
            {
                int id = idx++;
                sb.AppendLine($"  %sfp.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                sb.AppendLine($"  %sfv.{id} = load ptr, ptr %sfp.{id}");
                sb.AppendLine($"  call void @illvm_arc_release(ptr %sfv.{id})");
                if (clearFields)
                    sb.AppendLine($"  store ptr null, ptr %sfp.{id}");
            }
            else if (LlvmTypeMapper.IsAggregate(f.LlvmType))
            {
                int id = idx++;
                var subPtr = $"%sfp.{id}";
                sb.AppendLine($"  {subPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                EmitReleaseStructFields(f.ConcreteFieldType, subPtr, ref idx, clearFields, sb);
            }
        }
        if (layout.IsValueType && layout.InlineArrayLength > 1 && layout.InstanceFields.Count == 1)
        {
            var elem = layout.InstanceFields[0];
            if (elem.IsArcManaged || LlvmTypeMapper.IsAggregate(elem.LlvmType))
            {
                for (int k = 0; k < layout.InlineArrayLength - 1; k++)
                {
                    int id = idx++;
                    var elemPtr = $"%sfp.{id}";
                    sb.AppendLine($"  {elemPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 1, i32 {k}");
                    if (elem.IsArcManaged)
                    {
                        sb.AppendLine($"  %sfv.{id} = load ptr, ptr {elemPtr}");
                        sb.AppendLine($"  call void @illvm_arc_release(ptr %sfv.{id})");
                        if (clearFields)
                            sb.AppendLine($"  store ptr null, ptr {elemPtr}");
                    }
                    else
                    {
                        EmitReleaseStructFields(elem.ConcreteFieldType, elemPtr, ref idx, clearFields, sb);
                    }
                }
            }
        }
    }

    /// <summary>将字符串字面量驻留为 ref_count = -1 的不可变常驻 IllvmString 全局常量。</summary>
    public string InternString(string value)
    {
        if (_stringLiterals.TryGetValue(value, out var existing))
            return existing;

        var name = $"@.str.{_stringLiterals.Count}";
        _stringLiterals[value] = name;

        int len = value.Length;
        var elems = new StringBuilder((len + 1) * 8);
        elems.Append('[');
        for (int i = 0; i < len; i++)
        {
            elems.Append("i16 ").Append((ushort)value[i]).Append(", ");
        }
        elems.Append("i16 0]");

        Globals.AppendLine(
            $"{name} = private unnamed_addr constant {{ %IllvmObjectHeader, i32, [{len + 1} x i16] }} " +
            $"{{ %IllvmObjectHeader {{ ptr @illvm_vtable_string, i32 -1, i32 0 }}, i32 {len}, [{len + 1} x i16] {elems} }}");
        return name;
    }

    public (string LlvmType, bool IsArc, TypeReference CecilType) GetArgInfo(SpecializedMethod method, int ilArgIndex)
    {
        var def = method.Definition;
        if (def.HasThis)
        {
            if (ilArgIndex == 0)
            {
                TypeReference decl = def.DeclaringType;
                if (method.TypeArgs.Length > 0)
                {
                    var git = new GenericInstanceType(def.DeclaringType);
                    foreach (var ta in method.TypeArgs) git.GenericArguments.Add(ta);
                    decl = git;
                }
                bool isArc = !def.DeclaringType.IsValueType && TypeLayoutEngine.IsArcManaged(decl);
                return ("ptr", isArc, decl);
            }
            var pt = method.Context.Substitute(def.Parameters[ilArgIndex - 1].ParameterType);
            return (Types.MapType(pt), TypeLayoutEngine.IsArcManaged(pt), pt);
        }
        else
        {
            var pt = method.Context.Substitute(def.Parameters[ilArgIndex].ParameterType);
            return (Types.MapType(pt), TypeLayoutEngine.IsArcManaged(pt), pt);
        }
    }

    public static int GetTotalArgCount(MethodDefinition method) =>
        method.Parameters.Count + (method.HasThis ? 1 : 0);

    public static string MangleInterfaceDispatchName(SpecializedMethod ifaceCall) =>
        "illvm_iface_" + LlvmTypeMapper.SanitizeIdentifier(ifaceCall.Key);

    public static string ZeroLiteral(string llvmType)
    {
        if (LlvmTypeMapper.IsAggregate(llvmType)) return "zeroinitializer";
        return llvmType switch
        {
            "ptr" => "null",
            "float" or "double" => "0.0",
            _ => "0"
        };
    }

    /// <summary>
    /// 按需生成编译期零反射枚举名称格式化函数 @illvm_enum_to_string_&lt;Enum&gt;(i64 %val) -> ptr，
    /// 仅对代码中实际调用了 ToString() 的枚举生成常量 switch，未命中时回退至十进制整数字符串。
    /// </summary>
    public string GetOrEmitEnumToStringHelper(TypeDefinition enumDef)
    {
        var key = enumDef.FullName;
        if (_enumToStringHelpers.TryGetValue(key, out var existing))
            return existing;

        var fnName = "illvm_enum_to_string_" + LlvmTypeMapper.SanitizeIdentifier(key);
        _enumToStringHelpers[key] = fnName;
        DeclareRaw("illvm_i64_to_string", "declare ptr @illvm_i64_to_string(i64)");

        var cases = new List<(long Val, string StrSym)>();
        var seenVals = new HashSet<long>();
        foreach (var f in enumDef.Fields)
        {
            if (!f.IsStatic || !f.HasConstant || f.Constant == null) continue;
            long v = f.Constant switch
            {
                sbyte sb => sb,
                byte b => b,
                short s => s,
                ushort us => us,
                int i => i,
                uint ui => ui,
                long l => l,
                ulong ul => unchecked((long)ul),
                _ => Convert.ToInt64(f.Constant)
            };
            if (!seenVals.Add(v)) continue;
            cases.Add((v, InternString(f.Name)));
        }

        _helperFuncs.AppendLine($"define internal ptr @{fnName}(i64 %val) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        if (cases.Count > 0)
        {
            _helperFuncs.AppendLine("  switch i64 %val, label %bb_default [");
            for (int i = 0; i < cases.Count; i++)
                _helperFuncs.AppendLine($"    i64 {cases[i].Val}, label %bb_c_{i}");
            _helperFuncs.AppendLine("  ]");
            for (int i = 0; i < cases.Count; i++)
            {
                _helperFuncs.AppendLine($"bb_c_{i}:");
                _helperFuncs.AppendLine($"  ret ptr {cases[i].StrSym}");
            }
        }
        else
        {
            _helperFuncs.AppendLine("  br label %bb_default");
        }
        _helperFuncs.AppendLine("bb_default:");
        _helperFuncs.AppendLine("  %fb = call ptr @illvm_i64_to_string(i64 %val)");
        _helperFuncs.AppendLine("  ret ptr %fb");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
        return fnName;
    }

    /// <summary>
    /// 按需生成编译期枚举名称-值常量表（供 Enum.TryParse&lt;TEnum&gt; 零反射调用）。
    /// </summary>
    public (string TableSym, int Count) GetOrEmitEnumParseTable(TypeDefinition enumDef)
    {
        var key = enumDef.FullName;
        if (_enumParseTables.TryGetValue(key, out var existing))
            return existing;

        DeclareRaw("illvm_enum_try_parse_utf16", "declare i32 @illvm_enum_try_parse_utf16(ptr, i32, i32, ptr, i32, ptr)");

        var entries = new List<string>();
        foreach (var f in enumDef.Fields)
        {
            if (!f.IsStatic || !f.HasConstant || f.Constant == null) continue;
            long v = f.Constant is ulong ul ? unchecked((long)ul) : Convert.ToInt64(f.Constant);
            entries.Add($"{{ ptr, i64 }} {{ ptr {InternString(f.Name)}, i64 {v} }}");
        }

        var sym = "@__illvm_enum_tbl_" + LlvmTypeMapper.SanitizeIdentifier(key);
        if (entries.Count > 0)
            Globals.AppendLine($"{sym} = internal constant [{entries.Count} x {{ ptr, i64 }}] [{string.Join(", ", entries)}]");
        else
            sym = "null";

        var res = (sym, entries.Count);
        _enumParseTables[key] = res;
        return res;
    }

    /// <summary>
    /// 按需生成编译期零反射 Enum.IsDefined&lt;TEnum&gt;(i64 %val) -> i32。
    /// </summary>
    public string GetOrEmitEnumIsDefinedHelper(TypeDefinition enumDef)
    {
        var key = enumDef.FullName;
        if (_enumIsDefinedHelpers.TryGetValue(key, out var existing))
            return existing;

        var fnName = "illvm_enum_is_defined_" + LlvmTypeMapper.SanitizeIdentifier(key);
        _enumIsDefinedHelpers[key] = fnName;

        var vals = new HashSet<long>();
        foreach (var f in enumDef.Fields)
        {
            if (!f.IsStatic || !f.HasConstant || f.Constant == null) continue;
            vals.Add(f.Constant is ulong ul ? unchecked((long)ul) : Convert.ToInt64(f.Constant));
        }

        _helperFuncs.AppendLine($"define internal i32 @{fnName}(i64 %val) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        if (vals.Count > 0)
        {
            _helperFuncs.AppendLine("  switch i64 %val, label %bb_no [");
            foreach (var v in vals)
                _helperFuncs.AppendLine($"    i64 {v}, label %bb_yes");
            _helperFuncs.AppendLine("  ]");
            _helperFuncs.AppendLine("bb_yes:");
            _helperFuncs.AppendLine("  ret i32 1");
        }
        else
        {
            _helperFuncs.AppendLine("  br label %bb_no");
        }
        _helperFuncs.AppendLine("bb_no:");
        _helperFuncs.AppendLine("  ret i32 0");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
        return fnName;
    }

    /// <summary>
    /// 按需生成按签名复用的多播委托调用辅助函数 @illvm_dlg_invoke_&lt;sig&gt;(ptr %dlg, args..., ptr swifterror %eh.err)。
    /// 使用无循环递归链式调用，既避免 LLVM swifterror 在循环回边上的寄存器传播缺陷，又大幅压缩调用点代码体积。
    /// </summary>
    public string GetOrEmitDelegateInvokeHelper(string retLlvm, bool retIsArc, string[] argLlvmTypes)
    {
        var sigKey = $"{retLlvm}_{(retIsArc ? "a" : "v")}_{string.Join("_", argLlvmTypes)}";
        if (_delegateInvokeHelpers.TryGetValue(sigKey, out var existing))
            return existing;

        var fnName = "illvm_dlg_invoke_" + LlvmTypeMapper.SanitizeIdentifier(sigKey);
        _delegateInvokeHelpers[sigKey] = fnName;

        var paramDefs = new List<string>(argLlvmTypes.Length + 2) { "ptr %dlg" };
        var staticArgs = new List<string>(argLlvmTypes.Length + 1);
        var instArgs = new List<string>(argLlvmTypes.Length + 2) { "ptr %tgt" };
        var recArgs = new List<string>(argLlvmTypes.Length + 2) { "ptr %nxt" };
        for (int i = 0; i < argLlvmTypes.Length; i++)
        {
            var a = $"{argLlvmTypes[i]} %a{i}";
            paramDefs.Add(a);
            staticArgs.Add(a);
            instArgs.Add(a);
            recArgs.Add(a);
        }
        paramDefs.Add("ptr swifterror %eh.err");
        staticArgs.Add("ptr swifterror %eh.err");
        instArgs.Add("ptr swifterror %eh.err");
        recArgs.Add("ptr swifterror %eh.err");

        _helperFuncs.AppendLine($"define internal {retLlvm} @{fnName}({string.Join(", ", paramDefs)}) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %tp = getelementptr inbounds %IllvmDelegate, ptr %dlg, i32 0, i32 1");
        _helperFuncs.AppendLine("  %tgt = load ptr, ptr %tp");
        _helperFuncs.AppendLine("  %fp = getelementptr inbounds %IllvmDelegate, ptr %dlg, i32 0, i32 2");
        _helperFuncs.AppendLine("  %fn = load ptr, ptr %fp");
        _helperFuncs.AppendLine("  %is_st = icmp eq ptr %tgt, null");
        _helperFuncs.AppendLine("  br i1 %is_st, label %st, label %inst");
        _helperFuncs.AppendLine("st:");
        if (retLlvm == "void")
            _helperFuncs.AppendLine($"  call void %fn({string.Join(", ", staticArgs)})");
        else
            _helperFuncs.AppendLine($"  %r0 = call {retLlvm} %fn({string.Join(", ", staticArgs)})");
        _helperFuncs.AppendLine("  br label %after");
        _helperFuncs.AppendLine("inst:");
        if (retLlvm == "void")
            _helperFuncs.AppendLine($"  call void %fn({string.Join(", ", instArgs)})");
        else
            _helperFuncs.AppendLine($"  %r1 = call {retLlvm} %fn({string.Join(", ", instArgs)})");
        _helperFuncs.AppendLine("  br label %after");
        _helperFuncs.AppendLine("after:");
        if (retLlvm != "void")
            _helperFuncs.AppendLine($"  %r = phi {retLlvm} [ %r0, %st ], [ %r1, %inst ]");
        _helperFuncs.AppendLine("  %np = getelementptr inbounds %IllvmDelegate, ptr %dlg, i32 0, i32 3");
        _helperFuncs.AppendLine("  %nxt = load ptr, ptr %np");
        _helperFuncs.AppendLine("  %has_nxt = icmp ne ptr %nxt, null");
        _helperFuncs.AppendLine("  br i1 %has_nxt, label %check_eh, label %done");
        _helperFuncs.AppendLine("check_eh:");
        _helperFuncs.AppendLine("  %eh = load ptr, ptr %eh.err");
        _helperFuncs.AppendLine("  %eh_hit = icmp ne ptr %eh, null");
        _helperFuncs.AppendLine("  br i1 %eh_hit, label %done, label %call_nxt");
        _helperFuncs.AppendLine("call_nxt:");
        if (retIsArc)
            _helperFuncs.AppendLine("  call preserve_mostcc void @illvm_arc_release(ptr %r)");
        if (retLlvm == "void")
        {
            _helperFuncs.AppendLine($"  call void @{fnName}({string.Join(", ", recArgs)})");
            _helperFuncs.AppendLine("  ret void");
        }
        else
        {
            _helperFuncs.AppendLine($"  %rn = call {retLlvm} @{fnName}({string.Join(", ", recArgs)})");
            _helperFuncs.AppendLine($"  ret {retLlvm} %rn");
        }
        _helperFuncs.AppendLine("done:");
        _helperFuncs.AppendLine(retLlvm == "void" ? "  ret void" : $"  ret {retLlvm} %r");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
        return fnName;
    }

    /// <summary>
    /// 按需生成 O(1) 闭世界子类型检查函数 @illvm_isinst_&lt;Type&gt;(ptr %obj) -> i1，
    /// 同时服务于 catch (SpecificException) 异常匹配与 is / as (isinst) 类型检查，零反射开销。
    /// </summary>
    internal static string FormatTypeKeyWithRank(TypeReference type)
    {
        if (type is ArrayType arr)
            return arr.Rank >= 2
                ? $"{FormatTypeKeyWithRank(arr.ElementType)}_md{arr.Rank}"
                : $"{FormatTypeKeyWithRank(arr.ElementType)}_arr1";
        if (type is GenericInstanceType git)
        {
            var args = string.Join("_C_", git.GenericArguments.Select(FormatTypeKeyWithRank));
            return $"{git.ElementType.FullName}_LT_{args}_GT_";
        }
        return GenericContext.FormatTypeKey(type);
    }

    public string GetOrEmitIsInstanceHelper(TypeReference targetType)
    {
        var key = FormatTypeKeyWithRank(targetType);
        if (_isInstanceHelpers.TryGetValue(key, out var existing))
            return existing;

        var fnName = "illvm_isinst_" + LlvmTypeMapper.SanitizeIdentifier(key);
        _isInstanceHelpers[key] = fnName;
        _pendingIsInstanceHelpers.Add((fnName, targetType));
        return fnName;
    }

    public static int GetMdArrayDataOffset(int rank) => (40 + 4 * rank + 7) & ~7;

    /// <summary>按需发射多维数组布局 %IllvmMdArray_&lt;rank&gt;、ARC 虚表与析构函数（无需修改 runtime/*）。</summary>
    public (string LlvmType, string VTableGlobal, int DataOffset) GetOrEmitMdArrayInfo(int rank, bool isArcElem, bool isStructWithArc)
    {
        if (rank is < 2 or > 32)
            throw new NotSupportedException($"Multi-dimensional array rank {rank} is not supported (supported range: 2..32).");

        string mdType = $"%IllvmMdArray_{rank}";
        int dataOffset = GetMdArrayDataOffset(rank);
        if (_mdArrayRanks.Add(rank))
        {
            TypeDefs.AppendLine($"{mdType} = type {{ %IllvmObjectHeader, i32, i32, ptr, ptr, [{rank} x i32] }}");
        }

        string kind = isArcElem ? "arc" : (isStructWithArc ? "struct" : "val");
        string vtGlobal = $"@illvm_vtable_mdarray_{kind}_{rank}";
        if (_mdArrayVTables.Add((rank, kind)))
        {
            int typeId = isArcElem ? (-200 - rank) : (-100 - rank);
            if (kind == "val")
            {
                Globals.AppendLine($"{vtGlobal} = internal constant %IllvmVTable {{ ptr null, i32 {typeId}, i32 {rank} }}");
            }
            else if (kind == "arc")
            {
                string dtorName = $"__illvm_mdarray_dtor_arc_{rank}";
                Globals.AppendLine($"{vtGlobal} = internal constant %IllvmVTable {{ ptr @{dtorName}, i32 {typeId}, i32 {rank} }}");
                _helperFuncs.AppendLine($"define internal void @{dtorName}(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
                _helperFuncs.AppendLine("entry:");
                _helperFuncs.AppendLine($"  %lenp = getelementptr inbounds {mdType}, ptr %obj, i32 0, i32 1");
                _helperFuncs.AppendLine("  %len = load i32, ptr %lenp");
                _helperFuncs.AppendLine($"  %base = getelementptr inbounds i8, ptr %obj, i64 {dataOffset}");
                _helperFuncs.AppendLine("  %idx = alloca i32");
                _helperFuncs.AppendLine("  store i32 0, ptr %idx");
                _helperFuncs.AppendLine("  br label %loop");
                _helperFuncs.AppendLine("loop:");
                _helperFuncs.AppendLine("  %i = load i32, ptr %idx");
                _helperFuncs.AppendLine("  %cond = icmp slt i32 %i, %len");
                _helperFuncs.AppendLine("  br i1 %cond, label %body, label %done");
                _helperFuncs.AppendLine("body:");
                _helperFuncs.AppendLine("  %i64 = sext i32 %i to i64");
                _helperFuncs.AppendLine("  %ep = getelementptr inbounds ptr, ptr %base, i64 %i64");
                _helperFuncs.AppendLine("  %ev = load ptr, ptr %ep");
                _helperFuncs.AppendLine("  call void @illvm_arc_release(ptr %ev)");
                _helperFuncs.AppendLine("  %next = add i32 %i, 1");
                _helperFuncs.AppendLine("  store i32 %next, ptr %idx");
                _helperFuncs.AppendLine("  br label %loop");
                _helperFuncs.AppendLine("done:");
                _helperFuncs.AppendLine("  ret void");
                _helperFuncs.AppendLine("}");
                _helperFuncs.AppendLine();
            }
            else
            {
                string dtorName = $"__illvm_mdarray_dtor_struct_{rank}";
                Globals.AppendLine($"{vtGlobal} = internal constant %IllvmVTable {{ ptr @{dtorName}, i32 {typeId}, i32 {rank} }}");
                _helperFuncs.AppendLine($"define internal void @{dtorName}(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
                _helperFuncs.AppendLine("entry:");
                _helperFuncs.AppendLine($"  %relp = getelementptr inbounds {mdType}, ptr %obj, i32 0, i32 4");
                _helperFuncs.AppendLine("  %rel = load ptr, ptr %relp");
                _helperFuncs.AppendLine("  %hasrel = icmp ne ptr %rel, null");
                _helperFuncs.AppendLine("  br i1 %hasrel, label %init, label %done");
                _helperFuncs.AppendLine("init:");
                _helperFuncs.AppendLine($"  %lenp = getelementptr inbounds {mdType}, ptr %obj, i32 0, i32 1");
                _helperFuncs.AppendLine("  %len = load i32, ptr %lenp");
                _helperFuncs.AppendLine($"  %eszp = getelementptr inbounds {mdType}, ptr %obj, i32 0, i32 2");
                _helperFuncs.AppendLine("  %esz = load i32, ptr %eszp");
                _helperFuncs.AppendLine("  %esz64 = sext i32 %esz to i64");
                _helperFuncs.AppendLine($"  %base = getelementptr inbounds i8, ptr %obj, i64 {dataOffset}");
                _helperFuncs.AppendLine("  %idx = alloca i32");
                _helperFuncs.AppendLine("  store i32 0, ptr %idx");
                _helperFuncs.AppendLine("  br label %loop");
                _helperFuncs.AppendLine("loop:");
                _helperFuncs.AppendLine("  %i = load i32, ptr %idx");
                _helperFuncs.AppendLine("  %cond = icmp slt i32 %i, %len");
                _helperFuncs.AppendLine("  br i1 %cond, label %body, label %done");
                _helperFuncs.AppendLine("body:");
                _helperFuncs.AppendLine("  %i64 = sext i32 %i to i64");
                _helperFuncs.AppendLine("  %off = mul i64 %i64, %esz64");
                _helperFuncs.AppendLine("  %ep = getelementptr inbounds i8, ptr %base, i64 %off");
                _helperFuncs.AppendLine("  call void %rel(ptr %ep)");
                _helperFuncs.AppendLine("  %next = add i32 %i, 1");
                _helperFuncs.AppendLine("  store i32 %next, ptr %idx");
                _helperFuncs.AppendLine("  br label %loop");
                _helperFuncs.AppendLine("done:");
                _helperFuncs.AppendLine("  ret void");
                _helperFuncs.AppendLine("}");
                _helperFuncs.AppendLine();
            }
        }

        return (mdType, vtGlobal, dataOffset);
    }

    public void RequestMdArrayQueryHelpers()
    {
        if (_emittedMdArrayQueryHelpers) return;
        _emittedMdArrayQueryHelpers = true;

        _helperFuncs.AppendLine($"define internal i32 @__illvm_array_rank(ptr %arr) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %isnull = icmp eq ptr %arr, null");
        _helperFuncs.AppendLine("  br i1 %isnull, label %ret1, label %check");
        _helperFuncs.AppendLine("check:");
        _helperFuncs.AppendLine("  %vtp = getelementptr inbounds %IllvmObjectHeader, ptr %arr, i32 0, i32 0");
        _helperFuncs.AppendLine("  %vt = load ptr, ptr %vtp");
        _helperFuncs.AppendLine("  %tidp = getelementptr inbounds %IllvmVTable, ptr %vt, i32 0, i32 1");
        _helperFuncs.AppendLine("  %tid = load i32, ptr %tidp");
        _helperFuncs.AppendLine("  %arc_le = icmp sle i32 %tid, -202");
        _helperFuncs.AppendLine("  %arc_ge = icmp sge i32 %tid, -232");
        _helperFuncs.AppendLine("  %is_arc_md = and i1 %arc_le, %arc_ge");
        _helperFuncs.AppendLine("  br i1 %is_arc_md, label %ret_arc, label %check_val");
        _helperFuncs.AppendLine("ret_arc:");
        _helperFuncs.AppendLine("  %ra = sub i32 -200, %tid");
        _helperFuncs.AppendLine("  ret i32 %ra");
        _helperFuncs.AppendLine("check_val:");
        _helperFuncs.AppendLine("  %val_le = icmp sle i32 %tid, -102");
        _helperFuncs.AppendLine("  %val_ge = icmp sge i32 %tid, -132");
        _helperFuncs.AppendLine("  %is_val_md = and i1 %val_le, %val_ge");
        _helperFuncs.AppendLine("  br i1 %is_val_md, label %ret_val, label %ret1");
        _helperFuncs.AppendLine("ret_val:");
        _helperFuncs.AppendLine("  %rv = sub i32 -100, %tid");
        _helperFuncs.AppendLine("  ret i32 %rv");
        _helperFuncs.AppendLine("ret1:");
        _helperFuncs.AppendLine("  ret i32 1");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();

        _helperFuncs.AppendLine($"define internal i32 @__illvm_array_get_length(ptr %arr, i32 %dim) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %isnull = icmp eq ptr %arr, null");
        _helperFuncs.AppendLine("  %neg = icmp slt i32 %dim, 0");
        _helperFuncs.AppendLine("  %bad0 = or i1 %isnull, %neg");
        _helperFuncs.AppendLine("  br i1 %bad0, label %oob, label %check");
        _helperFuncs.AppendLine("check:");
        _helperFuncs.AppendLine("  %vtp = getelementptr inbounds %IllvmObjectHeader, ptr %arr, i32 0, i32 0");
        _helperFuncs.AppendLine("  %vt = load ptr, ptr %vtp");
        _helperFuncs.AppendLine("  %tidp = getelementptr inbounds %IllvmVTable, ptr %vt, i32 0, i32 1");
        _helperFuncs.AppendLine("  %tid = load i32, ptr %tidp");
        _helperFuncs.AppendLine("  %is1d_v = icmp eq i32 %tid, -11");
        _helperFuncs.AppendLine("  %is1d_a = icmp eq i32 %tid, -12");
        _helperFuncs.AppendLine("  %is1d = or i1 %is1d_v, %is1d_a");
        _helperFuncs.AppendLine("  br i1 %is1d, label %handle1d, label %check_arc_md");
        _helperFuncs.AppendLine("handle1d:");
        _helperFuncs.AppendLine("  %d0 = icmp eq i32 %dim, 0");
        _helperFuncs.AppendLine("  br i1 %d0, label %ret1d, label %oob");
        _helperFuncs.AppendLine("ret1d:");
        _helperFuncs.AppendLine("  %lp1 = getelementptr inbounds i8, ptr %arr, i64 16");
        _helperFuncs.AppendLine("  %l1 = load i32, ptr %lp1");
        _helperFuncs.AppendLine("  ret i32 %l1");
        _helperFuncs.AppendLine("check_arc_md:");
        _helperFuncs.AppendLine("  %arc_le = icmp sle i32 %tid, -202");
        _helperFuncs.AppendLine("  %arc_ge = icmp sge i32 %tid, -232");
        _helperFuncs.AppendLine("  %is_arc_md = and i1 %arc_le, %arc_ge");
        _helperFuncs.AppendLine("  br i1 %is_arc_md, label %md_arc, label %check_val_md");
        _helperFuncs.AppendLine("md_arc:");
        _helperFuncs.AppendLine("  %ra = sub i32 -200, %tid");
        _helperFuncs.AppendLine("  %oka = icmp slt i32 %dim, %ra");
        _helperFuncs.AppendLine("  br i1 %oka, label %load_dim, label %oob");
        _helperFuncs.AppendLine("check_val_md:");
        _helperFuncs.AppendLine("  %val_le = icmp sle i32 %tid, -102");
        _helperFuncs.AppendLine("  %val_ge = icmp sge i32 %tid, -132");
        _helperFuncs.AppendLine("  %is_val_md = and i1 %val_le, %val_ge");
        _helperFuncs.AppendLine("  br i1 %is_val_md, label %md_val, label %oob");
        _helperFuncs.AppendLine("md_val:");
        _helperFuncs.AppendLine("  %rv = sub i32 -100, %tid");
        _helperFuncs.AppendLine("  %okv = icmp slt i32 %dim, %rv");
        _helperFuncs.AppendLine("  br i1 %okv, label %load_dim, label %oob");
        _helperFuncs.AppendLine("load_dim:");
        _helperFuncs.AppendLine("  %d64 = sext i32 %dim to i64");
        _helperFuncs.AppendLine("  %doff = mul i64 %d64, 4");
        _helperFuncs.AppendLine("  %boff = add i64 40, %doff");
        _helperFuncs.AppendLine("  %dp = getelementptr inbounds i8, ptr %arr, i64 %boff");
        _helperFuncs.AppendLine("  %dv = load i32, ptr %dp");
        _helperFuncs.AppendLine("  ret i32 %dv");
        _helperFuncs.AppendLine("oob:");
        _helperFuncs.AppendLine("  ret i32 -1");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
    }

    public string GetOrEmitArrayElemCheckHelper(TypeReference elemType)
    {
        var key = FormatTypeKeyWithRank(elemType);
        if (_arrayElemCheckHelpers.TryGetValue(key, out var existing))
            return existing;

        var isInstFn = GetOrEmitIsInstanceHelper(elemType);
        var checkFn = "illvm_arr_check_" + LlvmTypeMapper.SanitizeIdentifier(key);
        _arrayElemCheckHelpers[key] = checkFn;
        _pendingArrayElemCheckHelpers.Add((checkFn, isInstFn));
        return checkFn;
    }

    public static long GetValueArrayElemTypeTag(TypeReference elemType)
    {
        return elemType.MetadataType switch
        {
            MetadataType.Boolean => 1L,
            MetadataType.Byte => 2L,
            MetadataType.SByte => 3L,
            MetadataType.Char => 4L,
            MetadataType.Int16 => 5L,
            MetadataType.UInt16 => 6L,
            MetadataType.Int32 => 7L,
            MetadataType.UInt32 => 8L,
            MetadataType.Int64 => 9L,
            MetadataType.UInt64 => 10L,
            MetadataType.Single => 11L,
            MetadataType.Double => 12L,
            MetadataType.IntPtr => 13L,
            MetadataType.UIntPtr => 14L,
            _ => 0L
        };
    }

    private void EmitIsInstanceHelper(string fnName, TypeReference targetType)
    {
        _helperFuncs.AppendLine($"define internal i1 @{fnName}(ptr %obj) unnamed_addr {HelperFnAttrs} {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %isnull = icmp eq ptr %obj, null");
        if (targetType.FullName == "System.Object")
        {
            _helperFuncs.AppendLine("  %not_null = xor i1 %isnull, true");
            _helperFuncs.AppendLine("  ret i1 %not_null");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
            return;
        }

        var matchingTypeIds = new List<int>();
        var effectiveTarget = targetType;
        if (effectiveTarget is GenericInstanceType ngit && ngit.ElementType.FullName == "System.Nullable`1" && ngit.GenericArguments.Count == 1)
            effectiveTarget = ngit.GenericArguments[0];
        var effectiveKey = GenericContext.FormatTypeKey(effectiveTarget);
        var targetDef = effectiveTarget.Resolve();
        bool targetIsInterface = targetDef != null && targetDef.IsInterface;

        if (effectiveTarget.MetadataType == MetadataType.String)
            matchingTypeIds.Add(-10);
        else if (effectiveTarget is ArrayType arrT)
        {
            bool isArcElem = TypeLayoutEngine.IsArcManaged(arrT.ElementType);
            int expectedTid = arrT.Rank >= 2
                ? (isArcElem ? (-200 - arrT.Rank) : (-100 - arrT.Rank))
                : (isArcElem ? -12 : -11);
            if (!isArcElem && !arrT.ElementType.IsGenericParameter && arrT.ElementType.FullName != "System.Object")
            {
                var elemLlvm = Types.MapType(arrT.ElementType);
                bool hasArcFields = TypeLayoutEngine.IsUserStruct(arrT.ElementType) && StructHasArcFields(arrT.ElementType);
                long expectedTag = hasArcFields ? 0L : GetValueArrayElemTypeTag(arrT.ElementType);
                _helperFuncs.AppendLine("  br i1 %isnull, label %ret_false, label %check");
                _helperFuncs.AppendLine("check:");
                _helperFuncs.AppendLine("  %vt.addr = getelementptr inbounds %IllvmObjectHeader, ptr %obj, i32 0, i32 0");
                _helperFuncs.AppendLine("  %vt = load ptr, ptr %vt.addr");
                _helperFuncs.AppendLine("  %tid.addr = getelementptr inbounds %IllvmVTable, ptr %vt, i32 0, i32 1");
                _helperFuncs.AppendLine("  %tid = load i32, ptr %tid.addr");
                _helperFuncs.AppendLine($"  %tid.ok = icmp eq i32 %tid, {expectedTid}");
                _helperFuncs.AppendLine("  br i1 %tid.ok, label %check_meta, label %ret_false");
                _helperFuncs.AppendLine("check_meta:");
                _helperFuncs.AppendLine($"  %esz.p = getelementptr {elemLlvm}, ptr null, i32 1");
                _helperFuncs.AppendLine("  %esz.i = ptrtoint ptr %esz.p to i64");
                _helperFuncs.AppendLine("  %esz.e = trunc i64 %esz.i to i32");
                _helperFuncs.AppendLine("  %esz.addr = getelementptr inbounds i8, ptr %obj, i64 20");
                _helperFuncs.AppendLine("  %esz.a = load i32, ptr %esz.addr");
                _helperFuncs.AppendLine("  %esz.ok = icmp eq i32 %esz.a, %esz.e");
                _helperFuncs.AppendLine("  %rel.addr = getelementptr inbounds i8, ptr %obj, i64 32");
                _helperFuncs.AppendLine("  %rel.p = load ptr, ptr %rel.addr");
                _helperFuncs.AppendLine($"  %rel.ok = icmp {(hasArcFields ? "ne" : "eq")} ptr %rel.p, null");
                _helperFuncs.AppendLine("  %meta.base = and i1 %esz.ok, %rel.ok");
                if (expectedTag != 0L)
                {
                    _helperFuncs.AppendLine("  %tag.addr = getelementptr inbounds i8, ptr %obj, i64 24");
                    _helperFuncs.AppendLine("  %tag.p = load ptr, ptr %tag.addr");
                    _helperFuncs.AppendLine("  %tag.i = ptrtoint ptr %tag.p to i64");
                    _helperFuncs.AppendLine($"  %tag.eq = icmp eq i64 %tag.i, {expectedTag}");
                    if (arrT.ElementType.MetadataType == MetadataType.Byte)
                    {
                        _helperFuncs.AppendLine("  %tag.zero = icmp eq i64 %tag.i, 0");
                        _helperFuncs.AppendLine("  %tag.ok = or i1 %tag.eq, %tag.zero");
                    }
                    else
                    {
                        _helperFuncs.AppendLine("  %tag.ok = or i1 %tag.eq, false");
                    }
                    _helperFuncs.AppendLine("  %meta.ok = and i1 %meta.base, %tag.ok");
                }
                else
                {
                    _helperFuncs.AppendLine("  %meta.ok = or i1 %meta.base, false");
                }
                _helperFuncs.AppendLine("  ret i1 %meta.ok");
                _helperFuncs.AppendLine("ret_false:");
                _helperFuncs.AppendLine("  ret i1 false");
                _helperFuncs.AppendLine("}");
                _helperFuncs.AppendLine();
                return;
            }
            matchingTypeIds.Add(expectedTid);
        }
        else if (effectiveTarget.FullName == "System.Array")
        {
            matchingTypeIds.Add(-11);
            matchingTypeIds.Add(-12);
            foreach (int r in _mdArrayRanks)
            {
                matchingTypeIds.Add(-100 - r);
                matchingTypeIds.Add(-200 - r);
            }
        }
        else if (effectiveTarget.FullName is "System.Delegate" or "System.MulticastDelegate")
        {
            matchingTypeIds.Add(-20);
        }
        else if (targetIsInterface)
        {
            string ifaceFullName = targetDef!.FullName;
            // 1D 数组（-11 非 ARC 元素 / -12 ARC 元素）实现的非泛型与泛型集合接口
            if (ifaceFullName is "System.Collections.IEnumerable"
                or "System.Collections.ICollection"
                or "System.Collections.IList"
                or "System.Collections.IStructuralComparable"
                or "System.Collections.IStructuralEquatable"
                or "System.ICloneable")
            {
                matchingTypeIds.Add(-11);
                matchingTypeIds.Add(-12);
            }
            else if (effectiveTarget is GenericInstanceType arrIfaceGit && arrIfaceGit.GenericArguments.Count == 1
                && ifaceFullName is "System.Collections.Generic.IEnumerable`1"
                    or "System.Collections.Generic.ICollection`1"
                    or "System.Collections.Generic.IList`1"
                    or "System.Collections.Generic.IReadOnlyCollection`1"
                    or "System.Collections.Generic.IReadOnlyList`1")
            {
                var elemType = arrIfaceGit.GenericArguments[0];
                matchingTypeIds.Add(TypeLayoutEngine.IsArcManaged(elemType) ? -12 : -11);
            }

            // System.String (-10) 实现的基础接口
            if (ifaceFullName is "System.Collections.IEnumerable"
                or "System.IComparable"
                or "System.ICloneable"
                || (effectiveTarget is GenericInstanceType strIfaceGit && strIfaceGit.GenericArguments.Count == 1
                    && ((ifaceFullName == "System.Collections.Generic.IEnumerable`1" && strIfaceGit.GenericArguments[0].MetadataType == MetadataType.Char)
                        || (ifaceFullName is "System.IEquatable`1" or "System.IComparable`1" && strIfaceGit.GenericArguments[0].MetadataType == MetadataType.String))))
            {
                matchingTypeIds.Add(-10);
            }
        }

        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type)) continue;
            bool match = targetIsInterface
                ? InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, targetDef!.FullName, GenericContext.ExtractTypeArgs(effectiveTarget))
                : IsSameOrSubclassOf(layout.SpecType, effectiveKey, effectiveTarget.FullName);
            if (match)
                matchingTypeIds.Add(layout.TypeId);
        }

        foreach (var box in _orderedBoxedTypes)
        {
            bool match = false;
            if (targetIsInterface)
            {
                var vtDef = box.ValueType.Resolve();
                if (vtDef != null)
                {
                    var vtSpec = new SpecializedType(vtDef, GenericContext.ExtractTypeArgs(box.ValueType));
                    match = InterfaceDispatchResolver.ImplementsInterface(vtSpec, targetDef!.FullName, GenericContext.ExtractTypeArgs(effectiveTarget));
                }
            }
            else if (effectiveTarget.FullName == "System.ValueType")
            {
                match = true;
            }
            else if (effectiveTarget.FullName == "System.Enum")
            {
                match = box.ValueType.Resolve()?.IsEnum == true;
            }
            else if (box.TypeKey == effectiveKey)
            {
                match = true;
            }
            if (match)
                matchingTypeIds.Add(box.TypeId);
        }

        _helperFuncs.AppendLine("  br i1 %isnull, label %ret_false, label %check");
        _helperFuncs.AppendLine("check:");
        _helperFuncs.AppendLine("  %vt.addr = getelementptr inbounds %IllvmObjectHeader, ptr %obj, i32 0, i32 0");
        _helperFuncs.AppendLine("  %vt = load ptr, ptr %vt.addr");
        _helperFuncs.AppendLine("  %tid.addr = getelementptr inbounds %IllvmVTable, ptr %vt, i32 0, i32 1");
        _helperFuncs.AppendLine("  %tid = load i32, ptr %tid.addr");
        _helperFuncs.AppendLine("  switch i32 %tid, label %ret_false [");
        foreach (var tid in matchingTypeIds)
            _helperFuncs.AppendLine($"    i32 {tid}, label %ret_true");
        _helperFuncs.AppendLine("  ]");
        _helperFuncs.AppendLine("ret_true:");
        _helperFuncs.AppendLine("  ret i1 true");
        _helperFuncs.AppendLine("ret_false:");
        _helperFuncs.AppendLine("  ret i1 false");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
    }

    /// <summary>
    /// 按需生成永生静态 Type 常量（.rdata，refcount = -1，0 堆分配；未调用时 0 字节开销）。
    /// 若程序未访问 Type.Name/FullName，则字符串字段为 null，不生成任何类型名字符串。
    /// </summary>
    public string GetOrCreateRvaBlobGlobal(FieldDefinition fd)
    {
        var key = fd.FullName;
        if (_rvaBlobGlobals.TryGetValue(key, out var existing))
            return existing;

        var data = fd.InitialValue ?? Array.Empty<byte>();
        var sym = $"@__illvm_rva_{_rvaBlobGlobals.Count}";
        _rvaBlobGlobals[key] = sym;

        if (data.Length == 0)
        {
            Globals.AppendLine($"{sym} = private unnamed_addr constant {{ i64 }} {{ i64 0 }}");
            return sym;
        }

        var sbLit = new StringBuilder(data.Length * 3 + 4);
        sbLit.Append("c\"");
        foreach (byte b in data)
            sbLit.Append('\\').Append(b.ToString("X2"));
        sbLit.Append('"');
        Globals.AppendLine($"{sym} = private unnamed_addr constant {{ i64, [{data.Length} x i8] }} {{ i64 {data.Length}, [{data.Length} x i8] {sbLit} }}");
        return sym;
    }

    public (string GlobalName, int TypeId) GetOrCreateTypeGlobal(TypeReference typeRef)
    {
        var key = FormatTypeKeyWithRank(typeRef);
        if (_typeGlobals.TryGetValue(key, out var existing))
            return (existing.GlobalName, existing.TypeId);

        EnsureTypeVTableEmitted();

        var def = typeRef.Resolve();
        int typeId;
        if (typeRef.MetadataType == MetadataType.String)
            typeId = -10;
        else if (typeRef is ArrayType arr)
            typeId = arr.Rank >= 2
                ? (TypeLayoutEngine.IsArcManaged(arr.ElementType) ? (-200 - arr.Rank) : (-100 - arr.Rank))
                : (TypeLayoutEngine.IsArcManaged(arr.ElementType) ? -12 : -11);
        else if (_boxedTypes.TryGetValue(key, out var boxInfo))
            typeId = boxInfo.TypeId;
        else if (def != null && !def.IsValueType && !def.IsInterface && !def.IsAbstract && !TypeLayoutEngine.IsDelegateType(def) && !TypeLayoutEngine.IsOpenGeneric(typeRef))
            typeId = Types.GetOrCreateLayout(typeRef).TypeId;
        else
            typeId = _nextSyntheticTypeId--;

        var globalName = "@__illvm_type_" + LlvmTypeMapper.SanitizeIdentifier(key);
        // 先注册占位，防止基类链递归（如 System.Object）
        _typeGlobals[key] = (globalName, typeId, typeRef);

        string baseGlobal = "null";
        if (def != null && def.BaseType != null && typeRef.FullName != "System.Object" && !TypeLayoutEngine.IsOpenGeneric(typeRef))
        {
            var typeCtx = new GenericContext(GenericContext.ExtractTypeArgs(typeRef), []);
            var baseRef = typeCtx.Substitute(def.BaseType);
            if (!TypeLayoutEngine.IsOpenGeneric(baseRef))
                baseGlobal = GetOrCreateTypeGlobal(baseRef).GlobalName;
        }

        string namesUtf8Lit = "null";
        if (EmitTypeNames &&
            !typeRef.Name.StartsWith("<>c", StringComparison.Ordinal) &&
            !typeRef.Name.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal))
        {
            namesUtf8Lit = InternUtf8TypeNames(typeRef.Name, typeRef.FullName);
        }

        int flags = 0;
        if (typeRef.IsValueType) flags |= 1;
        if (def != null && def.IsInterface) flags |= 2;
        if (def != null && def.IsEnum) flags |= 4;
        if (def != null && def.IsAbstract) flags |= 8;
        if (def != null && def.IsSealed) flags |= 16;
        if (typeRef is ArrayType) flags |= 32;
        if (typeRef.IsPrimitive) flags |= 64;
        if (def != null && def.HasCustomAttributes)
        {
            foreach (var ca in def.CustomAttributes)
            {
                var at = ca.AttributeType.FullName;
                if (at == "System.Runtime.CompilerServices.CompilerGeneratedAttribute") flags |= 128;
                else if (at == "System.FlagsAttribute") flags |= 256;
            }
        }

        string underlyingGlobal = "null";
        if (typeRef is GenericInstanceType ngit &&
            ngit.ElementType.FullName == "System.Nullable`1" &&
            ngit.GenericArguments.Count == 1)
        {
            underlyingGlobal = GetOrCreateTypeGlobal(ngit.GenericArguments[0]).GlobalName;
        }

        var sysTypeLayout = Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Type");
        var typeVTableSym = sysTypeLayout != null ? sysTypeLayout.VTableGlobalName : "@illvm_vtable_system_type";
        Globals.AppendLine($"{globalName} = internal constant %IllvmTypeObject {{ %IllvmObjectHeader {{ ptr {typeVTableSym}, i32 -1, i32 0 }}, i32 {typeId}, ptr {baseGlobal}, ptr {namesUtf8Lit}, ptr {underlyingGlobal}, i32 {flags} }}");
        return (globalName, typeId);
    }

    private string InternUtf8TypeNames(string name, string fullName)
    {
        string key = name + "\0" + fullName;
        if (_utf8TypeNames.TryGetValue(key, out var existing))
            return existing;

        string sym = $"@.tn.{_utf8TypeNames.Count}";
        _utf8TypeNames[key] = sym;

        byte[] nb = Encoding.UTF8.GetBytes(name);
        byte[] fb = Encoding.UTF8.GetBytes(fullName);
        int totalLen = nb.Length + 1 + fb.Length + 1;
        var sb = new StringBuilder(totalLen * 2 + 64);
        sb.Append($"{sym} = private unnamed_addr constant [{totalLen} x i8] c\"");
        AppendLlvmEscapedBytes(sb, nb);
        sb.Append("\\00");
        AppendLlvmEscapedBytes(sb, fb);
        sb.Append("\\00\"");
        Globals.AppendLine(sb.ToString());
        return sym;
    }

    private static void AppendLlvmEscapedBytes(StringBuilder sb, byte[] bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            if (b >= 32 && b < 127 && b != (byte)'"' && b != (byte)'\\')
                sb.Append((char)b);
            else
                sb.Append('\\').Append(b.ToString("X2"));
        }
    }

    private void EnsureTypeVTableEmitted()
    {
        if (_emittedTypeVTable) return;
        _emittedTypeVTable = true;
        TypeDefs.AppendLine("%IllvmTypeObject = type { %IllvmObjectHeader, i32, ptr, ptr, ptr, i32 }");
        if (Types.OrderedLayouts.All(l => l.Type.FullName != "System.Type"))
            Globals.AppendLine("@illvm_vtable_system_type = internal constant %IllvmVTable { ptr null, i32 -30, i32 0 }");
    }

    /// <summary>按需生成 @__illvm_get_type_by_id(i32 %tid) -> ptr（仅当程序调用 Object.GetType() 时生成）。</summary>
    public string EnsureGetTypeByIdHelper()
    {
        const string fn = "illvm_get_type_by_id";
        if (_emittedGetTypeById) return fn;
        _emittedGetTypeById = true;

        var cases = new List<(int TypeId, string GlobalName)>();
        foreach (var layout in Types.OrderedLayouts.ToArray())
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type))
                continue;
            TypeReference specRef = layout.Type;
            if (layout.SpecType.TypeArgs.Length > 0)
            {
                var git = new GenericInstanceType(layout.Type);
                foreach (var ta in layout.SpecType.TypeArgs) git.GenericArguments.Add(ta);
                specRef = git;
            }
            var (gName, _) = GetOrCreateTypeGlobal(specRef);
            cases.Add((layout.TypeId, gName));
        }
        foreach (var box in _orderedBoxedTypes)
        {
            var (gName, _) = GetOrCreateTypeGlobal(box.ValueType);
            cases.Add((box.TypeId, gName));
        }

        int maxTid = 0;
        for (int i = 0; i < cases.Count; i++)
            if (cases[i].TypeId > maxTid) maxTid = cases[i].TypeId;

        if (cases.Count == 0)
        {
            _helperFuncs.AppendLine($"define internal ptr @{fn}(i32 %tid) {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine("  ret ptr null");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
            return fn;
        }

        int tableLen = maxTid + 1;
        var tableElems = new string[tableLen];
        Array.Fill(tableElems, "ptr null");
        for (int i = 0; i < cases.Count; i++)
            tableElems[cases[i].TypeId] = $"ptr {cases[i].GlobalName}";

        Globals.AppendLine($"@__illvm_type_id_table = internal constant [{tableLen} x ptr] [{string.Join(", ", tableElems)}]");

        _helperFuncs.AppendLine($"define internal ptr @{fn}(i32 %tid) {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine($"  %ok = icmp ult i32 %tid, {tableLen}");
        _helperFuncs.AppendLine("  br i1 %ok, label %bb_hit, label %bb_null");
        _helperFuncs.AppendLine("bb_hit:");
        _helperFuncs.AppendLine("  %idx = zext i32 %tid to i64");
        _helperFuncs.AppendLine($"  %slot = getelementptr inbounds [{tableLen} x ptr], ptr @__illvm_type_id_table, i64 0, i64 %idx");
        _helperFuncs.AppendLine("  %res = load ptr, ptr %slot");
        _helperFuncs.AppendLine("  ret ptr %res");
        _helperFuncs.AppendLine("bb_null:");
        _helperFuncs.AppendLine("  ret ptr null");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
        return fn;
    }

    /// <summary>按需请求生成 @__illvm_type_implements_interface（在全部方法编译结束后由 FinalizeTypeHelpers 统一发射）。</summary>
    public string RequestTypeImplementsInterfaceHelper()
    {
        _emittedTypeImplementsInterface = true;
        return "illvm_type_implements_interface";
    }

    /// <summary>
    /// 为 Marshal.GetFunctionPointerForDelegate&lt;TDelegate&gt; 按需生成纯 AOT 静态回调跳板池（0 RWX、0 反射、支持任意签名实例委托）。
    /// 静态委托直接返回原始函数指针；实例委托分配到固定 8 槽静态跳板，精确转发 (target, args...)。
    /// </summary>
    public string GetOrEmitDelegateCallbackRegistrar(TypeReference delegateType)
    {
        var key = GenericContext.FormatTypeKey(delegateType);
        if (_delegateCallbackRegistrars.TryGetValue(key, out var existing))
            return existing;

        var san = LlvmTypeMapper.SanitizeIdentifier(key);
        var regFn = $"__illvm_dlg_cb_reg_{san}";
        _delegateCallbackRegistrars[key] = regFn;

        var delDef = delegateType.Resolve();
        var invokeDef = delDef?.Methods.FirstOrDefault(m => m.Name == "Invoke");
        if (invokeDef == null)
        {
            _helperFuncs.AppendLine($"define internal ptr @{regFn}(ptr %del) {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine("  %isnull = icmp eq ptr %del, null");
            _helperFuncs.AppendLine("  br i1 %isnull, label %ret_null, label %ok");
            _helperFuncs.AppendLine("ok:");
            _helperFuncs.AppendLine("  %fnp = getelementptr inbounds %IllvmDelegate, ptr %del, i32 0, i32 2");
            _helperFuncs.AppendLine("  %fn = load ptr, ptr %fnp");
            _helperFuncs.AppendLine("  ret ptr %fn");
            _helperFuncs.AppendLine("ret_null:");
            _helperFuncs.AppendLine("  ret ptr null");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
            return regFn;
        }

        var delCtx = new GenericContext(GenericContext.ExtractTypeArgs(delegateType), []);
        var retLlvm = Types.MapType(delCtx.Substitute(invokeDef.ReturnType));
        var paramTypes = invokeDef.Parameters.Select(p => Types.MapType(delCtx.Substitute(p.ParameterType))).ToArray();
        var paramDefs = string.Join(", ", paramTypes.Select((t, i) => $"{t} %a{i}"));
        var staticArgs = paramTypes.Length == 0
            ? "ptr swifterror %cb.err"
            : string.Join(", ", paramTypes.Select((t, i) => $"{t} %a{i}")) + ", ptr swifterror %cb.err";
        var instArgs = paramTypes.Length == 0
            ? "ptr %tgt, ptr swifterror %cb.err"
            : "ptr %tgt, " + string.Join(", ", paramTypes.Select((t, i) => $"{t} %a{i}")) + ", ptr swifterror %cb.err";

        const int PoolSize = 8;
        var slotsSym = $"@__illvm_dlg_cb_slots_{san}";
        var nextSym = $"@__illvm_dlg_cb_next_{san}";
        var thunksSym = $"@__illvm_dlg_cb_thunks_{san}";

        Globals.AppendLine($"{slotsSym} = internal global [{PoolSize} x ptr] zeroinitializer");
        Globals.AppendLine($"{nextSym} = internal global i32 0");

        var thunkNames = new List<string>(PoolSize);
        for (int k = 0; k < PoolSize; k++)
        {
            var tName = $"__illvm_dlg_cb_thunk_{san}_{k}";
            thunkNames.Add($"ptr @{tName}");
            _helperFuncs.AppendLine($"define internal {retLlvm} @{tName}({paramDefs}) {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine("  %cb.err = alloca swifterror ptr");
            _helperFuncs.AppendLine("  store ptr null, ptr %cb.err");
            _helperFuncs.AppendLine($"  %sp = getelementptr inbounds [{PoolSize} x ptr], ptr {slotsSym}, i32 0, i32 {k}");
            _helperFuncs.AppendLine("  %del = load ptr, ptr %sp");
            _helperFuncs.AppendLine("  %tp = getelementptr inbounds %IllvmDelegate, ptr %del, i32 0, i32 1");
            _helperFuncs.AppendLine("  %tgt = load ptr, ptr %tp");
            _helperFuncs.AppendLine("  %fp = getelementptr inbounds %IllvmDelegate, ptr %del, i32 0, i32 2");
            _helperFuncs.AppendLine("  %fn = load ptr, ptr %fp");
            _helperFuncs.AppendLine("  %is_st = icmp eq ptr %tgt, null");
            _helperFuncs.AppendLine("  br i1 %is_st, label %st, label %inst");
            _helperFuncs.AppendLine("st:");
            if (retLlvm == "void")
            {
                _helperFuncs.AppendLine($"  call void %fn({staticArgs})");
                _helperFuncs.AppendLine("  ret void");
            }
            else
            {
                _helperFuncs.AppendLine($"  %rs = call {retLlvm} %fn({staticArgs})");
                _helperFuncs.AppendLine($"  ret {retLlvm} %rs");
            }
            _helperFuncs.AppendLine("inst:");
            if (retLlvm == "void")
            {
                _helperFuncs.AppendLine($"  call void %fn({instArgs})");
                _helperFuncs.AppendLine("  ret void");
            }
            else
            {
                _helperFuncs.AppendLine($"  %r = call {retLlvm} %fn({instArgs})");
                _helperFuncs.AppendLine($"  ret {retLlvm} %r");
            }
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
        }

        Globals.AppendLine($"{thunksSym} = internal constant [{PoolSize} x ptr] [ {string.Join(", ", thunkNames)} ]");

        _helperFuncs.AppendLine($"define internal ptr @{regFn}(ptr %del) {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %isnull = icmp eq ptr %del, null");
        _helperFuncs.AppendLine("  br i1 %isnull, label %ret_null, label %alloc_slot");
        _helperFuncs.AppendLine("alloc_slot:");
        _helperFuncs.AppendLine($"  %raw_idx = atomicrmw add ptr {nextSym}, i32 1 monotonic");
        _helperFuncs.AppendLine($"  %slot = and i32 %raw_idx, {PoolSize - 1}");
        _helperFuncs.AppendLine("  %slot64 = zext i32 %slot to i64");
        _helperFuncs.AppendLine($"  %dst = getelementptr inbounds [{PoolSize} x ptr], ptr {slotsSym}, i64 0, i64 %slot64");
        _helperFuncs.AppendLine("  store ptr %del, ptr %dst");
        _helperFuncs.AppendLine($"  %thp = getelementptr inbounds [{PoolSize} x ptr], ptr {thunksSym}, i64 0, i64 %slot64");
        _helperFuncs.AppendLine("  %th = load ptr, ptr %thp");
        _helperFuncs.AppendLine("  ret ptr %th");
        _helperFuncs.AppendLine("ret_null:");
        _helperFuncs.AppendLine("  ret ptr null");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();

        return regFn;
    }

    public void RecordDelegateTarget(string fnSym, TypeReference declaringType)
    {
        _delegateTargetDeclTypes.TryAdd(fnSym, declaringType);
    }

    public string RequestDelegateGetMethodHelper()
    {
        _emittedDelegateGetMethod = true;
        return "illvm_delegate_get_method";
    }

    public string RequestEmbeddedResourceHelper()
    {
        _emittedEmbeddedResources = true;
        return "illvm_get_embedded_resource";
    }

    public string RequestReflectionProperties() { _emittedReflProperties = true; return "illvm_refl_get_properties"; }
    public string RequestReflectionFields() { _emittedReflFields = true; return "illvm_refl_get_fields"; }
    public string RequestReflectionConstructors() { _emittedReflConstructors = true; return "illvm_refl_get_constructors"; }
    public string RequestReflectionMethods() { _emittedReflMethods = true; return "illvm_refl_get_methods"; }
    public string RequestActivatorCreateInstance() { _emittedActivatorCreateInstance = true; return "illvm_activator_create_instance"; }

    public void FinalizeTypeHelpers(ReachabilityResult reachability)
    {
        foreach (var (fnName, targetType) in _pendingIsInstanceHelpers)
            EmitIsInstanceHelper(fnName, targetType);

        foreach (var (checkFn, isInstFn) in _pendingArrayElemCheckHelpers)
        {
            _helperFuncs.AppendLine($"define internal i32 @{checkFn}(ptr %val) unnamed_addr {HelperFnAttrs} {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine($"  %ok = call i1 @{isInstFn}(ptr %val)");
            _helperFuncs.AppendLine("  %res = zext i1 %ok to i32");
            _helperFuncs.AppendLine("  ret i32 %res");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
        }

        if (_emittedEmbeddedResources)
        {
            DeclareRaw("memcpy", "declare ptr @memcpy(ptr, ptr, i64)");
            _helperFuncs.AppendLine("define internal ptr @illvm_get_embedded_resource(ptr %name) {");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine("  %isnull = icmp eq ptr %name, null");
            _helperFuncs.AppendLine("  br i1 %isnull, label %ret_null, label %check");
            _helperFuncs.AppendLine("check:");
            for (int i = 0; i < EmbeddedResources.Count; i++)
            {
                var (rName, rData) = EmbeddedResources[i];
                var rSym = $"@__illvm_res_{i}";
                var sbLit = new StringBuilder(rData.Length * 3 + 4);
                sbLit.Append("c\"");
                foreach (byte b in rData)
                    sbLit.Append('\\').Append(b.ToString("X2"));
                sbLit.Append('"');
                Globals.AppendLine($"{rSym} = private unnamed_addr constant [{rData.Length} x i8] {sbLit}");
                var nameSym = InternString(rName);
                var nextLbl = (i + 1 < EmbeddedResources.Count) ? $"res_next_{i}" : "ret_null";
                _helperFuncs.AppendLine($"  %eq_{i} = call i32 @illvm_string_equals(ptr %name, ptr {nameSym})");
                _helperFuncs.AppendLine($"  %ok_{i} = icmp ne i32 %eq_{i}, 0");
                _helperFuncs.AppendLine($"  br i1 %ok_{i}, label %res_hit_{i}, label %{nextLbl}");
                _helperFuncs.AppendLine($"res_hit_{i}:");
                _helperFuncs.AppendLine($"  %arr_{i} = call ptr @illvm_array_alloc(i32 {rData.Length}, i32 1, i32 0)");
                if (rData.Length > 0)
                {
                    _helperFuncs.AppendLine($"  %dst_{i} = getelementptr inbounds i8, ptr %arr_{i}, i64 40");
                    _helperFuncs.AppendLine($"  call ptr @memcpy(ptr %dst_{i}, ptr {rSym}, i64 {rData.Length})");
                }
                _helperFuncs.AppendLine($"  ret ptr %arr_{i}");
                if (i + 1 < EmbeddedResources.Count)
                    _helperFuncs.AppendLine($"{nextLbl}:");
            }
            if (EmbeddedResources.Count == 0)
                _helperFuncs.AppendLine("  br label %ret_null");
            _helperFuncs.AppendLine("ret_null:");
            _helperFuncs.AppendLine("  ret ptr null");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
        }

        if (_emittedDelegateGetMethod || _emittedReflMethods)
        {
            TypeDefs.AppendLine("%IllvmMethodInfoObject = type { %IllvmObjectHeader, ptr, ptr, ptr, i32, i32, ptr }");
        }

        if (_emittedDelegateGetMethod)
        {
            var rmiLayout = Types.OrderedLayouts.FirstOrDefault(l => l.Type.FullName == "System.Reflection.RuntimeMethodInfo");
            if (rmiLayout != null)
            {
                var fallbackSym = "@__illvm_mi_fallback";
                Globals.AppendLine($"{fallbackSym} = internal constant %IllvmMethodInfoObject {{ %IllvmObjectHeader {{ ptr {rmiLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr null, ptr null, ptr null, i32 0, i32 0, ptr null }}");

                var entries = new List<(string FnSym, string MiSym)>();
                var miByTypeGlobal = new Dictionary<string, string>(StringComparer.Ordinal);
                int miIdx = 0;
                foreach (var (fnSym, declType) in _delegateTargetDeclTypes)
                {
                    var (typeGlobal, _) = GetOrCreateTypeGlobal(declType);
                    if (!miByTypeGlobal.TryGetValue(typeGlobal, out var miSym))
                    {
                        miSym = $"@__illvm_mi_{miIdx++}";
                        Globals.AppendLine($"{miSym} = internal constant %IllvmMethodInfoObject {{ %IllvmObjectHeader {{ ptr {rmiLayout.VTableGlobalName}, i32 -1, i32 0 }}, ptr {typeGlobal}, ptr null, ptr null, i32 0, i32 0, ptr null }}");
                        miByTypeGlobal[typeGlobal] = miSym;
                    }
                    entries.Add((fnSym, miSym));
                }

                if (entries.Count == 0)
                {
                    _helperFuncs.AppendLine("define internal ptr @illvm_delegate_get_method(ptr %del) {");
                    _helperFuncs.AppendLine("entry:");
                    _helperFuncs.AppendLine($"  ret ptr {fallbackSym}");
                    _helperFuncs.AppendLine("}");
                    _helperFuncs.AppendLine();
                }
                else
                {
                    var tableElems = new string[entries.Count];
                    for (int i = 0; i < entries.Count; i++)
                        tableElems[i] = $"{{ ptr, ptr }} {{ ptr {entries[i].FnSym}, ptr {entries[i].MiSym} }}";
                    Globals.AppendLine($"@__illvm_del_mi_table = internal constant [{entries.Count} x {{ ptr, ptr }}] [{string.Join(", ", tableElems)}]");

                    _helperFuncs.AppendLine("define internal ptr @illvm_delegate_get_method(ptr %del) {");
                    _helperFuncs.AppendLine("entry:");
                    _helperFuncs.AppendLine("  %isnull = icmp eq ptr %del, null");
                    _helperFuncs.AppendLine("  br i1 %isnull, label %ret_fb, label %check");
                    _helperFuncs.AppendLine("check:");
                    _helperFuncs.AppendLine("  %fnp = getelementptr inbounds %IllvmDelegate, ptr %del, i32 0, i32 2");
                    _helperFuncs.AppendLine("  %fn = load ptr, ptr %fnp");
                    _helperFuncs.AppendLine("  br label %loop");
                    _helperFuncs.AppendLine("loop:");
                    _helperFuncs.AppendLine("  %i = phi i64 [ 0, %check ], [ %i.next, %cont ]");
                    _helperFuncs.AppendLine($"  %done = icmp uge i64 %i, {entries.Count}");
                    _helperFuncs.AppendLine("  br i1 %done, label %ret_fb, label %body");
                    _helperFuncs.AppendLine("body:");
                    _helperFuncs.AppendLine($"  %ep = getelementptr inbounds [{entries.Count} x {{ ptr, ptr }}], ptr @__illvm_del_mi_table, i64 0, i64 %i, i32 0");
                    _helperFuncs.AppendLine("  %efn = load ptr, ptr %ep");
                    _helperFuncs.AppendLine("  %eq = icmp eq ptr %fn, %efn");
                    _helperFuncs.AppendLine("  br i1 %eq, label %hit, label %cont");
                    _helperFuncs.AppendLine("hit:");
                    _helperFuncs.AppendLine($"  %mp = getelementptr inbounds [{entries.Count} x {{ ptr, ptr }}], ptr @__illvm_del_mi_table, i64 0, i64 %i, i32 1");
                    _helperFuncs.AppendLine("  %mi = load ptr, ptr %mp");
                    _helperFuncs.AppendLine("  ret ptr %mi");
                    _helperFuncs.AppendLine("cont:");
                    _helperFuncs.AppendLine("  %i.next = add nuw nsw i64 %i, 1");
                    _helperFuncs.AppendLine("  br label %loop");
                    _helperFuncs.AppendLine("ret_fb:");
                    _helperFuncs.AppendLine($"  ret ptr {fallbackSym}");
                    _helperFuncs.AppendLine("}");
                    _helperFuncs.AppendLine();
                }
            }
        }

        ReflectionMetadataEmitter.EmitAll(
            this, reachability,
            _emittedReflProperties, _emittedReflFields, _emittedReflConstructors, _emittedReflMethods, _emittedActivatorCreateInstance);

        if (!_emittedTypeImplementsInterface) return;
        const string fn = "illvm_type_implements_interface";

        var pairs = new List<(int SrcTid, int IfaceTid)>();
        foreach (var kv in _typeGlobals.Values.ToArray())
        {
            var ifaceDef = kv.TypeRef.Resolve();
            if (ifaceDef == null || !ifaceDef.IsInterface) continue;
            var ifaceArgs = GenericContext.ExtractTypeArgs(kv.TypeRef);
            foreach (var layout in Types.OrderedLayouts.ToArray())
            {
                if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract) continue;
                if (InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, ifaceDef.FullName, ifaceArgs))
                    pairs.Add((layout.TypeId, kv.TypeId));
            }
            foreach (var box in _orderedBoxedTypes)
            {
                var vtDef = box.ValueType.Resolve();
                if (vtDef == null) continue;
                var vtSpec = new SpecializedType(vtDef, GenericContext.ExtractTypeArgs(box.ValueType));
                if (InterfaceDispatchResolver.ImplementsInterface(vtSpec, ifaceDef.FullName, ifaceArgs))
                    pairs.Add((box.TypeId, kv.TypeId));
            }
        }

        _helperFuncs.AppendLine($"define internal i32 @{fn}(i32 %src, i32 %iface) {{");
        _helperFuncs.AppendLine("entry:");
        int idx = 0;
        foreach (var (s, iTid) in pairs)
        {
            var c1 = $"%c1_{idx}";
            var c2 = $"%c2_{idx}";
            var ca = $"%ca_{idx}";
            var nextLbl = $"next_{idx}";
            _helperFuncs.AppendLine($"  {c1} = icmp eq i32 %src, {s}");
            _helperFuncs.AppendLine($"  {c2} = icmp eq i32 %iface, {iTid}");
            _helperFuncs.AppendLine($"  {ca} = and i1 {c1}, {c2}");
            _helperFuncs.AppendLine($"  br i1 {ca}, label %ret_true, label %{nextLbl}");
            _helperFuncs.AppendLine($"{nextLbl}:");
            idx++;
        }
        _helperFuncs.AppendLine("  ret i32 0");
        _helperFuncs.AppendLine("ret_true:");
        _helperFuncs.AppendLine("  ret i32 1");
        _helperFuncs.AppendLine("}");
        _helperFuncs.AppendLine();
    }

    private static bool IsSameOrSubclassOf(SpecializedType candidate, string targetKey, string targetFullName)
    {
        if (candidate.Key == targetKey || candidate.Definition.FullName == targetFullName)
            return true;
        var curDef = candidate.Definition;
        var curArgs = candidate.TypeArgs;
        while (curDef.BaseType != null && curDef.BaseType.FullName != "System.Object")
        {
            var baseRef = curArgs.Length > 0
                ? new GenericContext(curArgs, Array.Empty<TypeReference>()).Substitute(curDef.BaseType)
                : curDef.BaseType;
            if (GenericContext.FormatTypeKey(baseRef) == targetKey || baseRef.FullName == targetFullName)
                return true;
            var nextDef = baseRef.Resolve();
            if (nextDef == null) break;
            curArgs = GenericContext.ExtractTypeArgs(baseRef);
            curDef = nextDef;
        }
        return false;
    }

    /// <summary>
    /// 解析 constrained. &lt;ValueType&gt; callvirt &lt;Interface/Object.Method&gt; 的具体值类型实现方法（零装箱直接静态分派）。
    /// </summary>
    public static MethodDefinition? FindConstrainedImpl(TypeDefinition valueTypeDef, MethodDefinition targetMethod)
        => InterfaceDispatchResolver.FindConstrainedImpl(valueTypeDef, targetMethod);
}
