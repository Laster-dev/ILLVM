using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;

namespace ILLVM.Compiler.CodeGen;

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

    private readonly Dictionary<string, string> _stringLiterals = new();
    private readonly HashSet<string> _declaredSymbols = new();
    private readonly Dictionary<string, string> _isInstanceHelpers = new();
    private readonly Dictionary<string, string> _cctorEnsureHelpers = new();
    private readonly StringBuilder _helperFuncs = new();

    public StringBuilder HelperFuncs => _helperFuncs;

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
        DeclareRaw("illvm_arc_retain", "declare void @illvm_arc_retain(ptr)");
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
        DeclareRaw("illvm_arc_release", "declare void @illvm_arc_release(ptr)");
        DeclareRaw("illvm_arc_live_count", "declare i64 @illvm_arc_live_count()");
        DeclareRaw("illvm_array_alloc", "declare ptr @illvm_array_alloc(i32, i32, i32)");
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
        DeclareRaw("illvm_eh_peek", "declare ptr @illvm_eh_peek()");
        DeclareRaw("illvm_eh_take", "declare ptr @illvm_eh_take()");
        if (DebugInfo.Enabled)
        {
            DeclareRaw("llvm.dbg.declare", "declare void @llvm.dbg.declare(metadata, metadata, metadata)");
        }
        TypeDefs.AppendLine("%IllvmDelegate = type { %IllvmObjectHeader, ptr, ptr }");
        Globals.AppendLine("@illvm_vtable_delegate = internal constant %IllvmVTable { ptr @__destroy_illvm_delegate, i32 -20, i32 0 }");
        Funcs.AppendLine("define internal void @__destroy_illvm_delegate(ptr %obj) {");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %tp = getelementptr inbounds %IllvmDelegate, ptr %obj, i32 0, i32 1");
        Funcs.AppendLine("  %tv = load ptr, ptr %tp");
        Funcs.AppendLine("  call void @illvm_arc_release(ptr %tv)");
        Funcs.AppendLine("  ret void");
        Funcs.AppendLine("}");
        Funcs.AppendLine();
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

            if (layout.IsValueType && layout.TrailingPaddingBytes > 0)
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
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type)) continue;

            var entries = new List<string>
            {
                $"ptr @{layout.DestroyFunctionName}",
                $"i32 {layout.TypeId}",
                "i32 0"
            };
            foreach (var slot in layout.VTableSlots)
            {
                if (slot.Implementation.Definition.IsAbstract || !slot.Implementation.Definition.HasBody)
                    entries.Add("ptr null");
                else
                    entries.Add($"ptr @{LlvmTypeMapper.MangleMethodName(slot.Implementation)}");
            }
            Globals.AppendLine($"{layout.VTableGlobalName} = internal constant {layout.VTableTypeName} {{ {string.Join(", ", entries)} }}");
        }
    }

    public void EmitStaticFields(List<(FieldDefinition Field, TypeReference ConcreteDeclType, TypeReference ConcreteFieldType)> staticFields)
    {
        foreach (var (sf, declType, fieldType) in staticFields)
        {
            var sym = LlvmTypeMapper.MangleStaticFieldName(declType, sf);
            var lt = Types.MapType(fieldType);
            Globals.AppendLine($"{sym} = internal global {lt} zeroinitializer");
        }
    }

    public void EmitClassDestructor(TypeLayoutInfo layout)
    {
        Funcs.AppendLine($"define internal void @{layout.DestroyFunctionName}(ptr %obj) {{");
        Funcs.AppendLine("entry:");

        // 实现 IDisposable 的类在释放 ARC 字段前自动调用 Dispose() 实现确定性 RAII（同时支持显式接口实现）
        if (InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, "System.IDisposable", []))
        {
            var specDispose = InterfaceDispatchResolver.FindDisposeMethod(layout.SpecType);
            if (specDispose != null)
            {
                Funcs.AppendLine($"  call void @{LlvmTypeMapper.MangleMethodName(specDispose)}(ptr %obj)");
            }
        }

        int idx = 0;
        foreach (var field in layout.InstanceFields)
        {
            if (field.IsArcManaged)
            {
                int id = idx++;
                Funcs.AppendLine($"  %fp.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr %obj, i32 0, i32 {field.LlvmFieldIndex}");
                Funcs.AppendLine($"  %fv.{id} = load ptr, ptr %fp.{id}");
                Funcs.AppendLine($"  call void @illvm_arc_release(ptr %fv.{id})");
            }
            else if (field.ConcreteFieldType.IsValueType && LlvmTypeMapper.IsAggregate(field.LlvmType))
            {
                int id = idx++;
                var subPtr = $"%fp.{id}";
                Funcs.AppendLine($"  {subPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr %obj, i32 0, i32 {field.LlvmFieldIndex}");
                EmitReleaseStructFields(field.ConcreteFieldType, subPtr, ref idx, clearFields: false);
            }
        }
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
        var paramDefs = new List<string>(totalArgs);
        var passArgs = new List<string>(totalArgs);
        for (int i = 0; i < totalArgs; i++)
        {
            var (pt, _, _) = GetArgInfo(ifaceCall, i);
            paramDefs.Add($"{pt} %arg.{i}");
            passArgs.Add($"{pt} %arg.{i}");
        }

        var ifaceFullName = def.DeclaringType.FullName;
        var sigKey = TypeLayoutEngine.GetVirtualSignatureKey(def, ctx);
        var cases = new List<(int TypeId, SpecializedMethod Impl)>();
        var arrayHelper = ReachabilityAnalyzer.ResolveArrayInterfaceHelper(ifaceCall);

        bool isObjectVirtual = ifaceFullName == "System.Object";
        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract)
                continue;
            if (isObjectVirtual)
            {
                if (layout.VTableSlotLookup.TryGetValue(sigKey, out int slotIdx))
                {
                    var impl = layout.VTableSlots[slotIdx].Implementation;
                    if (impl.Definition.HasBody)
                        cases.Add((layout.TypeId, impl));
                }
                continue;
            }
            if (!InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, ifaceFullName, ifaceCall.TypeArgs))
                continue;

            var ifaceImpl = InterfaceDispatchResolver.FindInterfaceImpl(
                layout.SpecType, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs,
                sigKey, def.Name, def.Parameters.Count, layout);
            if (ifaceImpl != null && ifaceImpl.Definition.HasBody)
                cases.Add((layout.TypeId, ifaceImpl));
        }

        Funcs.AppendLine($"define internal {retLlvm} @{thunkName}({string.Join(", ", paramDefs)}) {{");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %vt.ptr.addr = getelementptr inbounds %IllvmObjectHeader, ptr %arg.0, i32 0, i32 0");
        Funcs.AppendLine("  %vt.ptr = load ptr, ptr %vt.ptr.addr");
        Funcs.AppendLine("  %tid.addr = getelementptr inbounds %IllvmVTable, ptr %vt.ptr, i32 0, i32 1");
        Funcs.AppendLine("  %tid = load i32, ptr %tid.addr");
        Funcs.AppendLine("  switch i32 %tid, label %bb_default [");
        if (isObjectVirtual)
            Funcs.AppendLine("    i32 -10, label %bb_string");
        if (arrayHelper != null)
        {
            Funcs.AppendLine("    i32 -11, label %bb_array");
            Funcs.AppendLine("    i32 -12, label %bb_array");
        }
        for (int i = 0; i < cases.Count; i++)
            Funcs.AppendLine($"    i32 {cases[i].TypeId}, label %bb_case_{i}");
        Funcs.AppendLine("  ]");

        if (arrayHelper != null)
        {
            Funcs.AppendLine("bb_array:");
            var arrCallee = LlvmTypeMapper.MangleMethodName(arrayHelper);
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
                Funcs.AppendLine("  %seq = call i32 @illvm_string_equals(ptr %arg.0, ptr %arg.1)");
                Funcs.AppendLine("  %seq1 = icmp ne i32 %seq, 0");
                Funcs.AppendLine("  ret i1 %seq1");
            }
            else if (def.Name == "GetHashCode" && totalArgs == 1)
            {
                Funcs.AppendLine("  %sh = call i32 @illvm_string_hash(ptr %arg.0)");
                Funcs.AppendLine("  ret i32 %sh");
            }
            else
            {
                Funcs.AppendLine(retLlvm == "void" ? "  ret void" : $"  ret {retLlvm} {ZeroLiteral(retLlvm)}");
            }
        }

        for (int i = 0; i < cases.Count; i++)
        {
            Funcs.AppendLine($"bb_case_{i}:");
            var callee = LlvmTypeMapper.MangleMethodName(cases[i].Impl);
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

        Funcs.AppendLine("bb_default:");
        if (isObjectVirtual && def.HasBody)
        {
            var baseSym = LlvmTypeMapper.MangleMethodName(ifaceCall);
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
            _helperFuncs.AppendLine($"define internal void @{ensureFn}() {{");
            _helperFuncs.AppendLine("entry:");
            _helperFuncs.AppendLine($"  %done = load i1, ptr {doneGlobal}");
            _helperFuncs.AppendLine("  br i1 %done, label %ret, label %init");
            _helperFuncs.AppendLine("init:");
            _helperFuncs.AppendLine($"  store i1 true, ptr {doneGlobal}");
            _helperFuncs.AppendLine($"  call void @{cctorSym}()");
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
        List<(FieldDefinition Field, TypeReference ConcreteDeclType, TypeReference ConcreteFieldType)> staticFields)
    {
        var entryName = LlvmTypeMapper.MangleMethodName(entryPoint);
        var retType = Types.MapType(entryPoint.Definition.ReturnType);

        Funcs.AppendLine("define i32 @illvm_user_main() {");
        Funcs.AppendLine("entry:");
        int mainParamCount = entryPoint.Definition.Parameters.Count;
        if (mainParamCount > 1)
            throw new NotSupportedException("Main supports 0 parameters or 1 parameter (string[] args).");

        foreach (var cctor in staticConstructors)
        {
            var typeKey = new SpecializedType(cctor.Definition.DeclaringType, cctor.TypeArgs).Key;
            var target = _cctorEnsureHelpers.TryGetValue(typeKey, out var ensureFn)
                ? ensureFn
                : LlvmTypeMapper.MangleMethodName(cctor);
            Funcs.AppendLine($"  call void @{target}()");
        }

        string callArgs = "";
        if (mainParamCount == 1)
        {
            Funcs.AppendLine("  %cli_args = call ptr @illvm_get_args()");
            callArgs = "ptr %cli_args";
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
            else if (fieldType.IsValueType && LlvmTypeMapper.IsAggregate(Types.MapType(fieldType)))
            {
                EmitReleaseStructFields(fieldType, sym, ref sfIdx, clearFields: true);
            }
        }

        Funcs.AppendLine($"  ret i32 {rcVal}");
        Funcs.AppendLine("}");
        Funcs.AppendLine();
    }

    private void EmitReleaseStructFields(TypeReference structType, string structPtrExpr, ref int idx, bool clearFields)
    {
        var resolved = structType.Resolve();
        if (resolved == null || resolved.IsEnum) return;
        var layout = Types.GetOrCreateLayout(structType);
        foreach (var f in layout.InstanceFields)
        {
            if (f.IsArcManaged)
            {
                int id = idx++;
                Funcs.AppendLine($"  %sfp.{id} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                Funcs.AppendLine($"  %sfv.{id} = load ptr, ptr %sfp.{id}");
                Funcs.AppendLine($"  call void @illvm_arc_release(ptr %sfv.{id})");
                if (clearFields)
                    Funcs.AppendLine($"  store ptr null, ptr %sfp.{id}");
            }
            else if (f.ConcreteFieldType.IsValueType && LlvmTypeMapper.IsAggregate(f.LlvmType))
            {
                int id = idx++;
                var subPtr = $"%sfp.{id}";
                Funcs.AppendLine($"  {subPtr} = getelementptr inbounds {layout.LlvmTypeName}, ptr {structPtrExpr}, i32 0, i32 {f.LlvmFieldIndex}");
                EmitReleaseStructFields(f.ConcreteFieldType, subPtr, ref idx, clearFields);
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
    /// 按需生成 O(1) 闭世界子类型检查函数 @illvm_isinst_&lt;Type&gt;(ptr %obj) -> i1，
    /// 同时服务于 catch (SpecificException) 异常匹配与 is / as (isinst) 类型检查，零反射开销。
    /// </summary>
    public string GetOrEmitIsInstanceHelper(TypeReference targetType)
    {
        var key = GenericContext.FormatTypeKey(targetType);
        if (_isInstanceHelpers.TryGetValue(key, out var existing))
            return existing;

        var fnName = "illvm_isinst_" + LlvmTypeMapper.SanitizeIdentifier(key);
        _isInstanceHelpers[key] = fnName;

        _helperFuncs.AppendLine($"define internal i1 @{fnName}(ptr %obj) {{");
        _helperFuncs.AppendLine("entry:");
        _helperFuncs.AppendLine("  %isnull = icmp eq ptr %obj, null");
        if (targetType.FullName == "System.Object")
        {
            _helperFuncs.AppendLine("  %not_null = xor i1 %isnull, true");
            _helperFuncs.AppendLine("  ret i1 %not_null");
            _helperFuncs.AppendLine("}");
            _helperFuncs.AppendLine();
            return fnName;
        }

        var matchingTypeIds = new List<int>();
        var targetDef = targetType.Resolve();
        bool targetIsInterface = targetDef != null && targetDef.IsInterface;

        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract || TypeLayoutEngine.IsDelegateType(layout.Type)) continue;
            bool match = targetIsInterface
                ? InterfaceDispatchResolver.ImplementsInterface(layout.SpecType, targetDef!.FullName, GenericContext.ExtractTypeArgs(targetType))
                : IsSameOrSubclassOf(layout.SpecType, key, targetType.FullName);
            if (match)
                matchingTypeIds.Add(layout.TypeId);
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
        return fnName;
    }

    private static bool IsSameOrSubclassOf(SpecializedType candidate, string targetKey, string targetFullName)
    {
        if (candidate.Key == targetKey || candidate.Definition.FullName == targetFullName)
            return true;
        var cur = candidate.Definition.BaseType?.Resolve();
        while (cur != null && cur.FullName != "System.Object")
        {
            if (cur.FullName == targetFullName)
                return true;
            cur = cur.BaseType?.Resolve();
        }
        return false;
    }

    /// <summary>
    /// 解析 constrained. &lt;ValueType&gt; callvirt &lt;Interface/Object.Method&gt; 的具体值类型实现方法（零装箱直接静态分派）。
    /// </summary>
    public static MethodDefinition? FindConstrainedImpl(TypeDefinition valueTypeDef, MethodDefinition targetMethod)
        => InterfaceDispatchResolver.FindConstrainedImpl(valueTypeDef, targetMethod);
}
