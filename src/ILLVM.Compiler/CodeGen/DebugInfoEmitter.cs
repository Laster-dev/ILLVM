using System.Text;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// LLVM CodeView 调试元数据生成器：
/// 负责维护 !DICompileUnit、!DIFile、!DISubprogram、!DILocation，
/// 并将序列点行号精确附加到对应的 LLVM IR 指令上（供 lld 生成 Microsoft CodeView .pdb）。
/// </summary>
public sealed class DebugInfoEmitter
{
    public bool Enabled { get; }

    private readonly StringBuilder _metadata = new();
    private readonly Dictionary<string, int> _diFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(int ScopeId, int Line, int Col), int> _diLocations = new();
    private readonly Dictionary<string, int> _diTypes = new(StringComparer.Ordinal);
    private int _nextMetaId = 6; // 0=CU, 1=CodeView, 2=DebugInfoVer, 3=DefaultFile, 4=SubroutineType, 5=EmptyTypes
    private string? _primarySourceFile;

    public DebugInfoEmitter(bool enabled)
    {
        Enabled = enabled;
    }

    public bool HasMetadata => Enabled && _metadata.Length > 0;

    public int GetOrCreateDIFile(string fullPath)
    {
        _primarySourceFile ??= fullPath;
        if (_diFiles.TryGetValue(fullPath, out int existing))
            return existing;

        int id = _nextMetaId++;
        _diFiles[fullPath] = id;
        var fileName = EscapeMetadata(Path.GetFileName(fullPath));
        var dirName = EscapeMetadata(Path.GetDirectoryName(fullPath) ?? ".");
        _metadata.AppendLine($"!{id} = !DIFile(filename: \"{fileName}\", directory: \"{dirName}\")");
        return id;
    }

    public int CreateDISubprogram(string name, string linkageName, int fileId, int line)
    {
        int id = _nextMetaId++;
        _metadata.AppendLine(
            $"!{id} = distinct !DISubprogram(name: \"{EscapeMetadata(name)}\", linkageName: \"{EscapeMetadata(linkageName)}\", " +
            $"scope: !{fileId}, file: !{fileId}, line: {line}, type: !4, scopeLine: {line}, spFlags: DISPFlagDefinition, unit: !0)");
        return id;
    }

    public int GetOrCreateDILocation(int scopeId, int line, int col)
    {
        var key = (scopeId, line, col);
        if (_diLocations.TryGetValue(key, out int existing))
            return existing;

        int id = _nextMetaId++;
        _diLocations[key] = id;
        _metadata.AppendLine($"!{id} = !DILocation(line: {line}, column: {col}, scope: !{scopeId})");
        return id;
    }

    /// <summary>按 LLVM 类型名获取或创建对应的 CodeView 调试类型节点（支持基元类型与指针）。</summary>
    public int GetOrCreateDIType(string llvmType, bool isUnsigned = false, bool isString = false)
    {
        if (isString)
        {
            if (_diTypes.TryGetValue("IllvmString*", out int strPtrId))
                return strPtrId;

            int charTy = GetOrCreateBasicType("char16_t", 16, "DW_ATE_UTF");
            int i32Ty = GetOrCreateBasicType("int", 32, "DW_ATE_signed");
            int voidPtrTy = GetOrCreateVoidPointer();

            // 为 IllvmString 生成 UTF-16 结构体调试信息，方便在 VS 监视窗口直接展开 length 与 data
            int arrSubrange = _nextMetaId++;
            _metadata.AppendLine($"!{arrSubrange} = !DISubrange(count: 64)");
            int arrElems = _nextMetaId++;
            _metadata.AppendLine($"!{arrElems} = !{{!{arrSubrange}}}");
            int charArrTy = _nextMetaId++;
            _metadata.AppendLine($"!{charArrTy} = !DICompositeType(tag: DW_TAG_array_type, baseType: !{charTy}, size: 1024, elements: !{arrElems})");

            int mVtable = _nextMetaId++;
            _metadata.AppendLine($"!{mVtable} = !DIDerivedType(tag: DW_TAG_member, name: \"vtable\", baseType: !{voidPtrTy}, size: 64)");
            int mRef = _nextMetaId++;
            _metadata.AppendLine($"!{mRef} = !DIDerivedType(tag: DW_TAG_member, name: \"ref_count\", baseType: !{i32Ty}, size: 32, offset: 64)");
            int mWeak = _nextMetaId++;
            _metadata.AppendLine($"!{mWeak} = !DIDerivedType(tag: DW_TAG_member, name: \"weak_count\", baseType: !{i32Ty}, size: 32, offset: 96)");
            int mLen = _nextMetaId++;
            _metadata.AppendLine($"!{mLen} = !DIDerivedType(tag: DW_TAG_member, name: \"length\", baseType: !{i32Ty}, size: 32, offset: 128)");
            int mData = _nextMetaId++;
            _metadata.AppendLine($"!{mData} = !DIDerivedType(tag: DW_TAG_member, name: \"data\", baseType: !{charArrTy}, size: 1024, offset: 160)");

            int elemsId = _nextMetaId++;
            _metadata.AppendLine($"!{elemsId} = !{{!{mVtable}, !{mRef}, !{mWeak}, !{mLen}, !{mData}}}");
            int structId = _nextMetaId++;
            _metadata.AppendLine($"!{structId} = distinct !DICompositeType(tag: DW_TAG_structure_type, name: \"IllvmString\", size: 1184, elements: !{elemsId})");
            int ptrId = _nextMetaId++;
            _metadata.AppendLine($"!{ptrId} = !DIDerivedType(tag: DW_TAG_pointer_type, baseType: !{structId}, size: 64)");
            _diTypes["IllvmString*"] = ptrId;
            return ptrId;
        }

        return llvmType switch
        {
            "i1"     => GetOrCreateBasicType("bool", 8, "DW_ATE_boolean"),
            "i8"     => GetOrCreateBasicType(isUnsigned ? "byte" : "sbyte", 8, isUnsigned ? "DW_ATE_unsigned_char" : "DW_ATE_signed_char"),
            "i16"    => GetOrCreateBasicType(isUnsigned ? "ushort" : "short", 16, isUnsigned ? "DW_ATE_unsigned" : "DW_ATE_signed"),
            "i32"    => GetOrCreateBasicType(isUnsigned ? "uint" : "int", 32, isUnsigned ? "DW_ATE_unsigned" : "DW_ATE_signed"),
            "i64"    => GetOrCreateBasicType(isUnsigned ? "ulong" : "long", 64, isUnsigned ? "DW_ATE_unsigned" : "DW_ATE_signed"),
            "float"  => GetOrCreateBasicType("float", 32, "DW_ATE_float"),
            "double" => GetOrCreateBasicType("double", 64, "DW_ATE_float"),
            _        => GetOrCreateVoidPointer()
        };
    }

    private int GetOrCreateBasicType(string name, int bits, string encoding)
    {
        if (_diTypes.TryGetValue(name, out int existing))
            return existing;
        int id = _nextMetaId++;
        _diTypes[name] = id;
        _metadata.AppendLine($"!{id} = !DIBasicType(name: \"{name}\", size: {bits}, encoding: {encoding})");
        return id;
    }

    private int GetOrCreateVoidPointer()
    {
        if (_diTypes.TryGetValue("void*", out int existing))
            return existing;
        int id = _nextMetaId++;
        _diTypes["void*"] = id;
        _metadata.AppendLine($"!{id} = !DIDerivedType(tag: DW_TAG_pointer_type, baseType: null, size: 64)");
        return id;
    }

    /// <summary>创建参数或局部变量的 !DILocalVariable 调试节点。</summary>
    public int CreateDILocalVariable(string name, int scopeId, int fileId, int line, int typeId, int argIndex = 0)
    {
        int id = _nextMetaId++;
        string argPart = argIndex > 0 ? $", arg: {argIndex}" : "";
        _metadata.AppendLine(
            $"!{id} = !DILocalVariable(name: \"{EscapeMetadata(name)}\"{argPart}, scope: !{scopeId}, file: !{fileId}, line: {line}, type: !{typeId})");
        return id;
    }

    /// <summary>将 !dbg !{dbgLocId} 附加到缓冲区 [startIndex, end) 范围内的所有 LLVM 指令行。</summary>
    public static void AttachDbgToRange(StringBuilder buffer, int startIndex, int dbgLocId)
    {
        if (startIndex >= buffer.Length) return;
        var segment = buffer.ToString(startIndex, buffer.Length - startIndex);
        var lines = segment.Split('\n');
        var rewritten = new StringBuilder(segment.Length + 64);

        for (int i = 0; i < lines.Length; i++)
        {
            var rawLine = lines[i];
            bool hasCr = rawLine.EndsWith('\r');
            var line = hasCr ? rawLine[..^1] : rawLine;

            if (line.StartsWith("  ", StringComparison.Ordinal) &&
                !line.StartsWith("    ", StringComparison.Ordinal) &&
                !line.StartsWith("  ]", StringComparison.Ordinal) &&
                !line.EndsWith("[", StringComparison.Ordinal))
            {
                rewritten.Append(line);
                rewritten.Append($", !dbg !{dbgLocId}");
            }
            else if (line.StartsWith("  ]", StringComparison.Ordinal))
            {
                rewritten.Append(line);
                rewritten.Append($", !dbg !{dbgLocId}");
            }
            else
            {
                rewritten.Append(line);
            }

            if (i < lines.Length - 1)
            {
                if (hasCr) rewritten.Append('\r');
                rewritten.Append('\n');
            }
        }

        buffer.Length = startIndex;
        buffer.Append(rewritten);
    }

    public void EmitModuleFooter(StringBuilder sb)
    {
        if (!HasMetadata) return;

        var primary = _primarySourceFile ?? "Program.cs";
        var primaryFile = EscapeMetadata(Path.GetFileName(primary));
        var primaryDir = EscapeMetadata(Path.GetDirectoryName(primary) ?? ".");

        sb.AppendLine();
        sb.AppendLine("; === CodeView Debug Metadata ===");
        sb.AppendLine("!llvm.dbg.cu = !{!0}");
        sb.AppendLine("!llvm.module.flags = !{!1, !2}");
        sb.AppendLine("!0 = distinct !DICompileUnit(language: DW_LANG_C_plus_plus, file: !3, producer: \"ILLVM\", isOptimized: false, runtimeVersion: 0, emissionKind: FullDebug)");
        sb.AppendLine("!1 = !{i32 2, !\"CodeView\", i32 1}");
        sb.AppendLine("!2 = !{i32 2, !\"Debug Info Version\", i32 3}");
        sb.AppendLine($"!3 = !DIFile(filename: \"{primaryFile}\", directory: \"{primaryDir}\")");
        sb.AppendLine("!4 = !DISubroutineType(types: !5)");
        sb.AppendLine("!5 = !{null}");
        sb.Append(_metadata);
    }

    private static string EscapeMetadata(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
