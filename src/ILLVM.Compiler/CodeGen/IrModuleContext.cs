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
        DeclareRaw("illvm_marshal_free", "declare void @illvm_marshal_free(ptr)");
        DeclareRaw("illvm_arc_release", "declare void @illvm_arc_release(ptr)");
        DeclareRaw("illvm_arc_live_count", "declare i64 @illvm_arc_live_count()");
        DeclareRaw("illvm_array_alloc", "declare ptr @illvm_array_alloc(i32, i32, i32)");
        DeclareRaw("illvm_array_length", "declare i32 @illvm_array_length(ptr)");
        DeclareRaw("illvm_get_args", "declare ptr @illvm_get_args()");
        DeclareRaw("illvm_string_from_char_count", "declare ptr @illvm_string_from_char_count(i32, i32)");
        DeclareRaw("illvm_string_from_chars", "declare ptr @illvm_string_from_chars(ptr, i32, i32)");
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

    public void EmitPInvokeDeclaration(MethodDefinition method)
    {
        var symbol = ReachabilityAnalyzer.GetPInvokeEntryPoint(method);
        var retType = Types.MapType(method.ReturnType);
        var paramTypes = method.Parameters.Select(p =>
        {
            var t = Types.MapType(p.ParameterType);
            return t == "i1" ? "i1 zeroext" : t;
        });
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

            if (members.Count == 0)
                members.Add("i8");

            TypeDefs.AppendLine($"{layout.LlvmTypeName} = type {{ {string.Join(", ", members)} }}");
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

        // 实现 IDisposable 的类在释放 ARC 字段前自动调用 Dispose() 实现确定性 RAII
        if (ImplementsInterface(layout.SpecType, "System.IDisposable", []))
        {
            var disposeMethod = FindInstanceMethod(layout.Type, "Dispose", 0);
            if (disposeMethod != null && disposeMethod.HasBody)
            {
                var specDispose = new SpecializedMethod(disposeMethod, layout.SpecType.TypeArgs, []);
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

        foreach (var layout in Types.OrderedLayouts)
        {
            if (layout.IsValueType || layout.Type.IsInterface || layout.Type.IsAbstract)
                continue;
            if (!ImplementsInterface(layout.SpecType, ifaceFullName, ifaceCall.TypeArgs))
                continue;

            var impl = FindVirtualOrInterfaceImpl(layout, ifaceFullName, ifaceCall.TypeArgs, ifaceCall.MethodArgs, sigKey, def.Name, def.Parameters.Count);
            if (impl != null && impl.Definition.HasBody)
                cases.Add((layout.TypeId, impl));
        }

        Funcs.AppendLine($"define internal {retLlvm} @{thunkName}({string.Join(", ", paramDefs)}) {{");
        Funcs.AppendLine("entry:");
        Funcs.AppendLine("  %vt.ptr.addr = getelementptr inbounds %IllvmObjectHeader, ptr %arg.0, i32 0, i32 0");
        Funcs.AppendLine("  %vt.ptr = load ptr, ptr %vt.ptr.addr");
        Funcs.AppendLine("  %tid.addr = getelementptr inbounds %IllvmVTable, ptr %vt.ptr, i32 0, i32 1");
        Funcs.AppendLine("  %tid = load i32, ptr %tid.addr");
        Funcs.AppendLine("  switch i32 %tid, label %bb_default [");
        for (int i = 0; i < cases.Count; i++)
            Funcs.AppendLine($"    i32 {cases[i].TypeId}, label %bb_case_{i}");
        Funcs.AppendLine("  ]");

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
        Funcs.AppendLine(retLlvm == "void" ? "  ret void" : $"  ret {retLlvm} {ZeroLiteral(retLlvm)}");
        Funcs.AppendLine("}");
        Funcs.AppendLine();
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
            Funcs.AppendLine($"  call void @{LlvmTypeMapper.MangleMethodName(cctor)}()");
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

        var bytes = Encoding.UTF8.GetBytes(value);
        var escaped = new StringBuilder();
        foreach (var b in bytes)
        {
            if (b >= 32 && b < 127 && b != '\\' && b != '"')
                escaped.Append((char)b);
            else
                escaped.Append($"\\{b:X2}");
        }
        escaped.Append("\\00");

        Globals.AppendLine(
            $"{name} = private unnamed_addr constant {{ %IllvmObjectHeader, i32, [{bytes.Length + 1} x i8] }} " +
            $"{{ %IllvmObjectHeader {{ ptr @illvm_vtable_string, i32 -1, i32 0 }}, i32 {bytes.Length}, [{bytes.Length + 1} x i8] c\"{escaped}\" }}");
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
                ? ImplementsInterface(layout.SpecType, targetDef!.FullName, GenericContext.ExtractTypeArgs(targetType))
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

    private static bool ImplementsInterface(SpecializedType specType, string interfaceFullName, TypeReference[] targetTypeArgs)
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
            if (ifaceArgs.Length == targetTypeArgs.Length)
            {
                bool allMatch = true;
                for (int i = 0; i < ifaceArgs.Length; i++)
                {
                    if (GenericContext.FormatTypeKey(ifaceArgs[i]) != GenericContext.FormatTypeKey(targetTypeArgs[i]))
                    {
                        allMatch = false;
                        break;
                    }
                }
                if (allMatch) return true;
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

    private static SpecializedMethod? FindExplicitInterfaceMethodSpec(
        SpecializedType specType, string interfaceFullName, TypeReference[] targetTypeArgs, TypeReference[] methodArgs, string name, int paramCount)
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
                        if (targetTypeArgs.Length > 0)
                        {
                            var ovArgs = GenericContext.ExtractTypeArgs(concreteOvDecl);
                            if (ovArgs.Length != targetTypeArgs.Length) continue;
                            bool allMatch = true;
                            for (int i = 0; i < ovArgs.Length; i++)
                            {
                                if (GenericContext.FormatTypeKey(ovArgs[i]) != GenericContext.FormatTypeKey(targetTypeArgs[i]))
                                {
                                    allMatch = false;
                                    break;
                                }
                            }
                            if (!allMatch) continue;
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

    private static MethodDefinition? FindExplicitInterfaceMethod(TypeDefinition typeDef, string interfaceFullName, string name, int paramCount)
    {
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
                        return m;
                    }
                }
            }
            cur = cur.BaseType?.Resolve();
        }
        return null;
    }

    private static MethodDefinition? FindInstanceMethod(TypeDefinition typeDef, string name, int paramCount)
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

    private static SpecializedMethod? FindInstanceMethodSpec(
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

    private static SpecializedMethod? FindVirtualOrInterfaceImpl(
        TypeLayoutInfo layout,
        string interfaceFullName,
        TypeReference[] targetTypeArgs,
        TypeReference[] methodArgs,
        string sigKey,
        string methodName,
        int paramCount)
    {
        var explicitImpl = FindExplicitInterfaceMethodSpec(layout.SpecType, interfaceFullName, targetTypeArgs, methodArgs, methodName, paramCount);
        if (explicitImpl != null)
            return explicitImpl;

        if (methodArgs.Length == 0 && layout.VTableSlotLookup.TryGetValue(sigKey, out int slotIdx))
            return layout.VTableSlots[slotIdx].Implementation;

        return FindInstanceMethodSpec(layout.SpecType, sigKey, methodName, paramCount, methodArgs);
    }

    /// <summary>
    /// 解析 constrained. &lt;ValueType&gt; callvirt &lt;Interface/Object.Method&gt; 的具体值类型实现方法（零装箱直接静态分派）。
    /// </summary>
    public static MethodDefinition? FindConstrainedImpl(TypeDefinition valueTypeDef, MethodDefinition targetMethod)
    {
        if (targetMethod.DeclaringType.IsInterface)
        {
            var explicitImpl = FindExplicitInterfaceMethod(
                valueTypeDef, targetMethod.DeclaringType.FullName, targetMethod.Name, targetMethod.Parameters.Count);
            if (explicitImpl != null) return explicitImpl;
        }
        return FindInstanceMethod(valueTypeDef, targetMethod.Name, targetMethod.Parameters.Count);
    }
}
