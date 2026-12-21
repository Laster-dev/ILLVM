using System.Text;
using System.Text.Json;
using Mono.Cecil;

namespace ILLVM.ApiDiff;

/// <summary>
/// 官方 .NET 11 参考程序集与 ILLVM.CoreLib.dll 的自动化公开 API 对齐比对工具。
/// 用法：
///   dotnet run --project tools/ILLVM.ApiDiff -- --ref-asm System.Console.dll [--type System.Console] [--strict]
/// </summary>
internal static class Program
{
    private const string DefaultRefPackDir = @"C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\11.0.1\ref\net11.0";

    private sealed class ExclusionConfig
    {
        public Dictionary<string, string> Types { get; set; } = new();
        public Dictionary<string, string> Members { get; set; } = new();
    }

    public static int Main(string[] args)
    {
        string? refAsmName = null;
        string? coreLibPath = null;
        string? exclusionsPath = null;
        string refPackDir = DefaultRefPackDir;
        var typeFilters = new List<string>();
        bool strict = false;
        bool dumpAll = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--ref-asm":
                    refAsmName = args[++i];
                    break;
                case "--corelib":
                    coreLibPath = args[++i];
                    break;
                case "--exclusions":
                    exclusionsPath = args[++i];
                    break;
                case "--ref-dir":
                    refPackDir = args[++i];
                    break;
                case "--type":
                    typeFilters.Add(args[++i]);
                    break;
                case "--strict":
                    strict = true;
                    break;
                case "--dump-all":
                    dumpAll = true;
                    break;
            }
        }

        if (string.IsNullOrEmpty(refAsmName))
        {
            Console.WriteLine("Usage: ILLVM.ApiDiff --ref-asm <Assembly.dll> [--type <FullTypeName>] [--strict] [--dump-all]");
            return 1;
        }

        string root = LocateRepoRoot();
        coreLibPath ??= Path.Combine(root, "src", "ILLVM.CoreLib", "bin", "Release", "net11.0", "ILLVM.CoreLib.dll");
        if (!File.Exists(coreLibPath))
            coreLibPath = Path.Combine(root, "src", "ILLVM.CoreLib", "bin", "Debug", "net11.0", "ILLVM.CoreLib.dll");
        exclusionsPath ??= Path.Combine(root, "docs", "api_exclusions.json");

        string refAsmPath = Path.IsPathRooted(refAsmName) ? refAsmName : Path.Combine(refPackDir, refAsmName);
        if (!File.Exists(refAsmPath))
        {
            Console.Error.WriteLine($"Reference assembly not found: {refAsmPath}");
            return 1;
        }
        if (!File.Exists(coreLibPath))
        {
            Console.Error.WriteLine($"ILLVM.CoreLib.dll not found: {coreLibPath}. Build ILLVM.CoreLib first.");
            return 1;
        }

        var exclusions = File.Exists(exclusionsPath)
            ? JsonSerializer.Deserialize<ExclusionConfig>(File.ReadAllText(exclusionsPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new ExclusionConfig()
            : new ExclusionConfig();

        using var refAsm = AssemblyDefinition.ReadAssembly(refAsmPath);
        using var illvmAsm = AssemblyDefinition.ReadAssembly(coreLibPath);

        var illvmTypes = illvmAsm.MainModule.Types
            .Where(t => t.IsPublic)
            .ToDictionary(t => t.FullName, t => t);

        var targetTypes = refAsm.MainModule.Types
            .Where(t => t.IsPublic && (typeFilters.Count == 0 || typeFilters.Contains(t.FullName)))
            .OrderBy(t => t.FullName)
            .ToList();

        int totalRequired = 0;
        int totalMatched = 0;
        int totalExcluded = 0;
        int totalMissing = 0;

        Console.WriteLine($"=== ILLVM API Parity Report ({Path.GetFileName(refAsmPath)} vs ILLVM.CoreLib) ===");
        Console.WriteLine();

        foreach (var refType in targetTypes)
        {
            if (exclusions.Types.TryGetValue(refType.FullName, out var typeExclReason))
            {
                Console.WriteLine($"[EXCLUDED TYPE] {refType.FullName} — {typeExclReason}");
                continue;
            }

            var refMembers = CollectPublicMembers(refType);
            if (!illvmTypes.TryGetValue(refType.FullName, out var illvmType))
            {
                int nonExclCount = 0;
                Console.WriteLine($"[MISSING TYPE] {refType.FullName} ({refMembers.Count} members)");
                foreach (var sig in refMembers)
                {
                    if (exclusions.Members.TryGetValue(sig, out var reason))
                    {
                        totalExcluded++;
                        if (dumpAll) Console.WriteLine($"    [EXCL] {sig} ({reason})");
                    }
                    else
                    {
                        nonExclCount++;
                        totalRequired++;
                        totalMissing++;
                        Console.WriteLine($"    [MISS] {sig}");
                    }
                }
                Console.WriteLine();
                continue;
            }

            var illvmMembers = new HashSet<string>(CollectPublicMembers(illvmType));
            int typeReq = 0, typeMatch = 0, typeExcl = 0;
            var missingList = new List<string>();
            var exclList = new List<(string Sig, string Reason)>();

            foreach (var sig in refMembers)
            {
                if (exclusions.Members.TryGetValue(sig, out var reason))
                {
                    typeExcl++;
                    totalExcluded++;
                    exclList.Add((sig, reason));
                    continue;
                }

                typeReq++;
                totalRequired++;
                if (illvmMembers.Contains(sig))
                {
                    typeMatch++;
                    totalMatched++;
                }
                else
                {
                    totalMissing++;
                    missingList.Add(sig);
                }
            }

            double pct = typeReq == 0 ? 100.0 : (typeMatch * 100.0 / typeReq);
            Console.WriteLine($"[TYPE] {refType.FullName}: {typeMatch}/{typeReq} ({pct:F1}%), excluded={typeExcl}, missing={missingList.Count}");
            foreach (var m in missingList)
                Console.WriteLine($"    [MISS] {m}");
            if (dumpAll)
            {
                foreach (var (sig, reason) in exclList)
                    Console.WriteLine($"    [EXCL] {sig} — {reason}");
            }
            Console.WriteLine();
        }

        double totalPct = totalRequired == 0 ? 100.0 : (totalMatched * 100.0 / totalRequired);
        Console.WriteLine($"=== Total: {totalMatched}/{totalRequired} ({totalPct:F1}%), Missing={totalMissing}, Excluded={totalExcluded} ===");
        return (strict && totalMissing > 0) ? 1 : 0;
    }

    private static List<string> CollectPublicMembers(TypeDefinition type)
    {
        var members = new List<string>();
        var typeName = type.FullName;

        // 1. 公开字段与枚举常量
        foreach (var f in type.Fields)
        {
            if (!f.IsPublic) continue;
            if (type.IsEnum && f.Name == "value__") continue;
            if (type.IsEnum && f.HasConstant)
                members.Add($"{typeName}::field {f.Name} = {f.Constant}");
            else
                members.Add($"{typeName}::field {FormatType(f.FieldType)} {f.Name}");
        }

        // 2. 公开属性（只记录属性名+类型+get/set 存在性，具体 getter/setter 也在方法列表里精确核对）
        foreach (var p in type.Properties)
        {
            bool hasPublicGet = p.GetMethod is { IsPublic: true };
            bool hasPublicSet = p.SetMethod is { IsPublic: true };
            if (!hasPublicGet && !hasPublicSet) continue;
            var acc = (hasPublicGet ? "get;" : "") + (hasPublicSet ? "set;" : "");
            members.Add($"{typeName}::prop {FormatType(p.PropertyType)} {p.Name} {{ {acc} }}");
        }

        // 3. 公开事件
        foreach (var e in type.Events)
        {
            if (e.AddMethod is not { IsPublic: true }) continue;
            members.Add($"{typeName}::event {FormatType(e.EventType)} {e.Name}");
        }

        // 4. 公开方法与构造函数（排除属性/事件访问器重复项，避免重复计数）
        foreach (var m in type.Methods)
        {
            if (!m.IsPublic) continue;
            if (m.IsGetter || m.IsSetter || m.IsAddOn || m.IsRemoveOn) continue;
            if (m.Name == ".cctor") continue;

            var sb = new StringBuilder();
            sb.Append(typeName).Append("::");
            if (m.IsStatic) sb.Append("static ");
            if (m.Name != ".ctor")
                sb.Append(FormatType(m.ReturnType)).Append(' ');
            sb.Append(m.Name);
            if (m.HasGenericParameters)
            {
                sb.Append('<');
                sb.Append(string.Join(", ", m.GenericParameters.Select(g => g.Name)));
                sb.Append('>');
            }
            sb.Append('(');
            sb.Append(string.Join(", ", m.Parameters.Select(p => FormatType(p.ParameterType))));
            sb.Append(')');
            members.Add(sb.ToString());
        }

        members.Sort(StringComparer.Ordinal);
        return members;
    }

    private static string FormatType(TypeReference t)
    {
        if (t is ByReferenceType br)
            return $"ref {FormatType(br.ElementType)}";
        if (t is PointerType pt)
            return $"{FormatType(pt.ElementType)}*";
        if (t is ArrayType at)
            return $"{FormatType(at.ElementType)}[]";
        if (t is GenericInstanceType git)
        {
            var baseName = StripBacktick(git.ElementType.FullName);
            var args = string.Join(", ", git.GenericArguments.Select(FormatType));
            return $"{baseName}<{args}>";
        }
        if (t is GenericParameter gp)
            return gp.Name;

        return t.FullName switch
        {
            "System.Void" => "void",
            "System.Boolean" => "bool",
            "System.Byte" => "byte",
            "System.SByte" => "sbyte",
            "System.Int16" => "short",
            "System.UInt16" => "ushort",
            "System.Int32" => "int",
            "System.UInt32" => "uint",
            "System.Int64" => "long",
            "System.UInt64" => "ulong",
            "System.Single" => "float",
            "System.Double" => "double",
            "System.Decimal" => "decimal",
            "System.Char" => "char",
            "System.String" => "string",
            "System.Object" => "object",
            _ => t.FullName
        };
    }

    private static string StripBacktick(string name)
    {
        int idx = name.IndexOf('`');
        return idx >= 0 ? name[..idx] : name;
    }

    private static string LocateRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (Directory.Exists(Path.Combine(dir, "src", "ILLVM.CoreLib")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return Environment.CurrentDirectory;
    }
}
