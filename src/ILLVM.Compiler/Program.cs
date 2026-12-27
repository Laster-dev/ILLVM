using ILLVM.Compiler.Analysis;
using ILLVM.Compiler.CodeGen;
using ILLVM.Compiler.Toolchain;
using ILLVM.Compiler.Validation;
using Mono.Cecil;

namespace ILLVM.Compiler;

/// <summary>
/// ILLVM 命令行编译器入口：将 .NET IL 程序集 (.dll) 静态编译为无 GC / 无 CRT 的原生可执行文件。
/// 编译流水线：加载 IL -> 可达性分析与泛型单态化 -> 禁用特性校验 -> 生成 LLVM IR (.ll) -> 调用 Clang/lld 链接。
/// </summary>
internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
        {
            PrintUsage();
            return args.Length == 0 ? 1 : 0;
        }

        string? inputDll = null;
        string? outputExe = null;
        string? emitIrPath = null;
        string? runtimeDir = null;
        string? clangPath = null;
        string? cacheDir = null;
        string? optLevel = null;
        string? targetRid = null;
        bool debugArc = false;
        bool debugInfo = false;
        bool noCache = false;
        bool noBoxing = false;
        bool emitObjOnly = false;
        LtoMode ltoMode = LtoMode.Auto;
        var featureSwitches = new Dictionary<string, bool>(StringComparer.Ordinal);

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-o":
                case "--output":
                    outputExe = NextArg(args, ref i, "--output");
                    break;
                case "--emit-ir":
                    emitIrPath = NextArg(args, ref i, "--emit-ir");
                    break;
                case "--runtime":
                    runtimeDir = NextArg(args, ref i, "--runtime");
                    break;
                case "--clang":
                    clangPath = NextArg(args, ref i, "--clang");
                    break;
                case "--target":
                    targetRid = NextArg(args, ref i, "--target");
                    break;
                case "--emit-obj":
                    emitObjOnly = true;
                    break;
                case "--cache-dir":
                    cacheDir = NextArg(args, ref i, "--cache-dir");
                    break;
                case "--no-cache":
                    noCache = true;
                    break;
                case "--no-boxing":
                    noBoxing = true;
                    break;
                case "--lto":
                    ltoMode = ParseLtoMode(NextArg(args, ref i, "--lto"));
                    break;
                case "--thinlto":
                    ltoMode = LtoMode.Thin;
                    break;
                case "-O0":
                case "-O1":
                case "-O2":
                case "-O3":
                case "-Os":
                case "-Oz":
                    optLevel = arg;
                    break;
                case "--debug-arc":
                    debugArc = true;
                    break;
                case "--debug":
                case "-g":
                    debugInfo = true;
                    break;
                case "--feature-switch":
                    ParseFeatureSwitch(NextArg(args, ref i, "--feature-switch"), featureSwitches);
                    break;
                default:
                    if (arg.StartsWith("--feature-switch=", StringComparison.Ordinal))
                    {
                        ParseFeatureSwitch(arg["--feature-switch=".Length..], featureSwitches);
                    }
                    else if (arg.StartsWith("--lto=", StringComparison.Ordinal))
                    {
                        ltoMode = ParseLtoMode(arg["--lto=".Length..]);
                    }
                    else if (arg.StartsWith("--cache-dir=", StringComparison.Ordinal))
                    {
                        cacheDir = arg["--cache-dir=".Length..];
                    }
                    else if (arg.StartsWith("--target=", StringComparison.Ordinal))
                    {
                        targetRid = arg["--target=".Length..];
                    }
                    else if (inputDll == null && !arg.StartsWith('-'))
                    {
                        inputDll = arg;
                    }
                    else
                    {
                        throw new ArgumentException($"Unknown argument: {arg}");
                    }
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(inputDll) || !File.Exists(inputDll))
        {
            Console.Error.WriteLine($"error ILLVM000: Input assembly not found: {inputDll}");
            return 1;
        }

        TargetPlatform target;
        try
        {
            target = TargetPlatform.Parse(targetRid);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine($"error ILLVM001: {ex.Message}");
            return 1;
        }

        bool explicitEmitIr = emitIrPath != null;
        inputDll = Path.GetFullPath(inputDll);
        outputExe ??= emitObjOnly
            ? Path.ChangeExtension(inputDll, target.ObjectExtension)
            : (target.IsWindows
                ? Path.ChangeExtension(inputDll, ".native.exe")
                : Path.ChangeExtension(inputDll, ".native"));
        emitIrPath ??= Path.ChangeExtension(outputExe, ".ll");
        runtimeDir ??= LocateRuntimeDir();

        try
        {
            var resolver = new IllvmAssemblyResolver(debugInfo);
            resolver.AddSearchDirectory(Path.GetDirectoryName(inputDll)!);

            var readerParams = new ReaderParameters
            {
                AssemblyResolver = resolver,
                ReadSymbols = debugInfo && File.Exists(Path.ChangeExtension(inputDll, ".pdb")),
                ThrowIfSymbolsAreNotMatching = false
            };

            LlvmIrModuleOutput irOutput;
            HashSet<string> nativeLibs;
            using (var assembly = AssemblyDefinition.ReadAssembly(inputDll, readerParams))
            {
                // 1. Reachability analysis (with compile-time feature switch & target OS constant folding)
                var reachability = ReachabilityAnalyzer.Analyze(assembly, featureSwitches, target);

                // 2. Validate forbidden IL features
                var diagnostics = ILValidator.Validate(reachability.ManagedMethods, forbidBoxing: noBoxing);
                if (diagnostics.Count > 0)
                {
                    foreach (var diag in diagnostics)
                        Console.Error.WriteLine(diag.ToString());
                    return 1;
                }

                // 3. Emit LLVM IR (with optional CodeView debug metadata and multi-TU sharding for large modules)
                var emitter = new LlvmIrEmitter(emitDebugInfo: debugInfo, optLevel: optLevel ?? (debugInfo ? "-O0" : "-O2"), debugArc: debugArc, target: target);
                irOutput = emitter.EmitModule(reachability, includeFullIr: explicitEmitIr);
                nativeLibs = reachability.NativeLibraries;
            } // Close assembly & portable PDB handle before lld writes native CodeView PDB

            var clang = ClangDriver.FindClang(clangPath);
            var compileOptions = new ClangCompileOptions
            {
                Target = target,
                DebugArc = debugArc,
                DebugInfo = debugInfo,
                OptimizationLevel = optLevel,
                Lto = ltoMode,
                CacheDir = cacheDir,
                NoCache = noCache,
                EmitObjectOnly = emitObjOnly,
                NativeLibraries = nativeLibs
            };

            if (irOutput.IsSharded)
            {
                if (explicitEmitIr)
                {
                    var irDir = Path.GetDirectoryName(Path.GetFullPath(emitIrPath));
                    if (!string.IsNullOrEmpty(irDir))
                        Directory.CreateDirectory(irDir);
                    File.WriteAllText(emitIrPath, irOutput.GetOrBuildFullIr());
                }

                // 4. Parallel multi-TU compile & link with content-addressed cache + optional ThinLTO
                ClangDriver.CompileAndLinkShards(clang, irOutput.Shards, runtimeDir, outputExe, compileOptions);
            }
            else
            {
                var irDir = Path.GetDirectoryName(Path.GetFullPath(emitIrPath));
                if (!string.IsNullOrEmpty(irDir))
                    Directory.CreateDirectory(irDir);
                File.WriteAllText(emitIrPath, irOutput.GetOrBuildFullIr());

                // 4. Single-TU compile & link with content-addressed cache + optional ThinLTO
                ClangDriver.CompileAndLink(clang, emitIrPath, runtimeDir, outputExe, compileOptions);
            }

            Console.WriteLine($"[ILLVM] Built native binary: {outputExe}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"error ILLVM999: {ex.Message}");
            if (Environment.GetEnvironmentVariable("ILLVM_STACKTRACE") == "1")
                Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static void ParseFeatureSwitch(string spec, Dictionary<string, bool> switches)
    {
        int eq = spec.IndexOf('=');
        if (eq <= 0 || eq == spec.Length - 1)
            throw new ArgumentException($"Invalid --feature-switch value '{spec}'. Expected: <SwitchName>=<true|false>");
        string name = spec[..eq].Trim();
        string valStr = spec[(eq + 1)..].Trim();
        if (!bool.TryParse(valStr, out bool val))
            throw new ArgumentException($"Invalid --feature-switch boolean '{valStr}' for '{name}'. Expected: true | false");
        switches[name] = val;
    }

    private static LtoMode ParseLtoMode(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "none" or "off" or "false" => LtoMode.None,
            "thin" => LtoMode.Thin,
            "full" => LtoMode.Full,
            "auto" => LtoMode.Auto,
            _ => throw new ArgumentException($"Invalid --lto value '{value}'. Expected: none | thin | full | auto")
        };
    }

    private static string NextArg(string[] args, ref int index, string flag)
    {
        if (index + 1 >= args.Length)
            throw new ArgumentException($"Missing value for {flag}");
        return args[++index];
    }

    private static string LocateRuntimeDir()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var candidate = Path.Combine(dir, "runtime");
            if (Directory.Exists(Path.Combine(candidate, "src")))
                return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }

        var cwdCandidate = Path.Combine(Environment.CurrentDirectory, "runtime");
        if (Directory.Exists(Path.Combine(cwdCandidate, "src")))
            return cwdCandidate;

        throw new DirectoryNotFoundException("Could not locate runtime/ directory. Pass --runtime <dir>.");
    }

    private static void PrintUsage()
    {
        Console.WriteLine("ILLVM - IL to LLVM IR Static AOT Compiler (No-GC / ARC / Zero-CRT)");
        Console.WriteLine("Usage: illvm <input.dll> [-o <output>] [--target <win-x64|linux-x64|linux-arm64|osx-arm64>] [--emit-ir <file.ll>] [--emit-obj]");
        Console.WriteLine("             [--runtime <runtime_dir>] [--clang <clang.exe>] [-O0|-O1|-O2|-O3|-Os|-Oz] [--lto=none|thin|full] [--thinlto]");
        Console.WriteLine("             [--cache-dir <dir>] [--no-cache] [--debug|-g] [--debug-arc] [--feature-switch <Name>=<true|false>]");
    }

    /// <summary>
    /// 自定义程序集解析器：将 Mono.Cecil 对 mscorlib / System.Private.CoreLib / System.Runtime 等
    /// 隐式基元类型核心库引用统一重定向到 ILLVM.CoreLib，防止宿主 .NET 运行时程序集泄漏进编译管线。
    /// </summary>
    private sealed class IllvmAssemblyResolver : DefaultAssemblyResolver
    {
        private readonly bool _readSymbols;
        private readonly Dictionary<string, AssemblyDefinition> _cache = new(StringComparer.OrdinalIgnoreCase);

        public IllvmAssemblyResolver(bool readSymbols = false)
        {
            _readSymbols = readSymbols;
        }

        public override AssemblyDefinition Resolve(AssemblyNameReference name)
            => Resolve(name, new ReaderParameters { AssemblyResolver = this, ReadSymbols = _readSymbols, ThrowIfSymbolsAreNotMatching = false });

        public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
        {
            var key = name.Name is "ILLVM.CoreLib" or "mscorlib" or "System.Runtime" or "System.Private.CoreLib" or "netstandard"
                ? "ILLVM.CoreLib"
                : name.Name;
            if (_cache.TryGetValue(key, out var cached))
                return cached;

            AssemblyDefinition asm;
            if (key == "ILLVM.CoreLib")
            {
                var coreRef = new AssemblyNameReference("ILLVM.CoreLib", new Version(0, 0, 0, 0));
                asm = base.Resolve(coreRef, new ReaderParameters { AssemblyResolver = this, ReadSymbols = false });
            }
            else
            {
                if (_readSymbols && !parameters.ReadSymbols)
                {
                    parameters.ReadSymbols = true;
                    parameters.ThrowIfSymbolsAreNotMatching = false;
                }
                try { asm = base.Resolve(name, parameters); }
                catch
                {
                    parameters.ReadSymbols = false;
                    asm = base.Resolve(name, parameters);
                }
            }
            _cache[key] = asm;
            return asm;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var asm in _cache.Values)
                    asm.Dispose();
                _cache.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
