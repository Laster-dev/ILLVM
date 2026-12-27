using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using ILLVM.Compiler.CodeGen;

namespace ILLVM.Compiler.Toolchain;

/// <summary>
/// 链接时优化 (LTO) 模式。
/// </summary>
public enum LtoMode
{
    /// <summary>自动模式：Release 且检测到 lld-link 时启用 ThinLTO；Debug 模式禁用以保持快速构建与 PDB 断点体验。</summary>
    Auto,
    /// <summary>禁用 LTO，使用标准 COFF 目标文件链接。</summary>
    None,
    /// <summary>启用 ThinLTO（若未找到 lld-link 则自动回退并输出诊断提示）。</summary>
    Thin,
    /// <summary>启用 Full LTO（全程序跨模块优化，体积最小）。</summary>
    Full
}

/// <summary>
/// Clang / LLD 后端编译与链接选项。
/// </summary>
public sealed class ClangCompileOptions
{
    public TargetPlatform Target { get; init; } = TargetPlatform.Default;
    public bool DebugArc { get; init; }
    public bool DebugInfo { get; init; }
    public string? OptimizationLevel { get; init; }
    public LtoMode Lto { get; init; } = LtoMode.Auto;
    public string? CacheDir { get; init; }
    public bool NoCache { get; init; }
    public bool EmitObjectOnly { get; init; }
    public IEnumerable<string>? NativeLibraries { get; init; }
}

/// <summary>
/// Clang / LLD / llvm-lib 后端工具链驱动：
/// 1. 自动查找本机 clang.exe、lld-link.exe 与 llvm-lib.exe；
/// 2. 通过内容寻址缓存 (BuildCache) 与并行编译加速 runtime/src/**/*.c 预编译与静态库打包；
/// 3. 支持按内容哈希缓存用户 LLVM IR (.ll -> .obj) 以及基于 lld-link 的 ThinLTO (/lldltocache)；
/// 4. 输出零 CRT 原生可执行文件（Debug 模式输出 CodeView .pdb）。
/// </summary>
public static class ClangDriver
{
    private static readonly ConcurrentDictionary<string, string> ClangVersionCache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>按优先级查找 clang.exe：命令行参数 > ILLVM_CLANG 环境变量 > PATH > Visual Studio / LLVM 默认目录。</summary>
    public static string FindClang(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            if (File.Exists(explicitPath)) return explicitPath;
            throw new FileNotFoundException($"Specified clang executable not found: {explicitPath}");
        }

        var envPath = Environment.GetEnvironmentVariable("ILLVM_CLANG");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            return envPath;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "clang.exe");
            if (File.Exists(candidate)) return candidate;
        }

        string[] knownLocations =
        [
            @"C:\Program Files\Microsoft Visual Studio\18\Community\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\Microsoft Visual Studio\18\Professional\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Tools\Llvm\x64\bin\clang.exe",
            @"C:\Program Files\LLVM\bin\clang.exe"
        ];

        foreach (var loc in knownLocations)
        {
            if (File.Exists(loc)) return loc;
        }

        throw new FileNotFoundException(
            "Could not find clang.exe. Please install LLVM/Clang or set ILLVM_CLANG environment variable.");
    }

    /// <summary>查找 lld-link.exe（优先与 clang.exe 同目录，其次 PATH）。</summary>
    public static string? FindLldLink(string clangPath)
    {
        var sibling = Path.Combine(Path.GetDirectoryName(clangPath)!, "lld-link.exe");
        if (File.Exists(sibling))
            return sibling;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "lld-link.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    /// <summary>查找 llvm-lib.exe（优先与 clang.exe 同目录，其次 PATH）。</summary>
    public static string FindLlvmLib(string clangPath)
    {
        return FindSiblingOrPathTool(clangPath, "llvm-lib.exe", "llvm-lib")
            ?? throw new FileNotFoundException($"llvm-lib not found next to clang at: {Path.GetDirectoryName(clangPath)}");
    }

    /// <summary>查找 llvm-ar（用于 Linux / macOS .a 静态库归档）。</summary>
    public static string FindLlvmAr(string clangPath)
    {
        return FindSiblingOrPathTool(clangPath, "llvm-ar.exe", "llvm-ar")
            ?? throw new FileNotFoundException($"llvm-ar not found next to clang at: {Path.GetDirectoryName(clangPath)}");
    }

    /// <summary>查找 ld.lld（用于 Linux ELF 静态链接）。</summary>
    public static string? FindLdLld(string clangPath)
        => FindSiblingOrPathTool(clangPath, "ld.lld.exe", "ld.lld");

    /// <summary>查找 ld64.lld（用于 macOS Mach-O 交叉链接）。</summary>
    public static string? FindLd64Lld(string clangPath)
        => FindSiblingOrPathTool(clangPath, "ld64.lld.exe", "ld64.lld");

    private static string? FindSiblingOrPathTool(string clangPath, params string[] toolNames)
    {
        var clangDir = Path.GetDirectoryName(clangPath);
        if (!string.IsNullOrWhiteSpace(clangDir))
        {
            foreach (var name in toolNames)
            {
                var sibling = Path.Combine(clangDir, name);
                if (File.Exists(sibling))
                    return sibling;
            }
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = dir.Trim();
            foreach (var name in toolNames)
            {
                var candidate = Path.Combine(trimmed, name);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    /// <summary>获取并缓存 clang --version 输出作为工具链内容哈希指纹。</summary>
    public static string GetClangVersion(string clangPath)
    {
        return ClangVersionCache.GetOrAdd(clangPath, static path =>
        {
            var output = RunToolCaptureStdout(path, "--version", "clang --version");
            return output.Trim();
        });
    }

    /// <summary>
    /// 兼容旧签名的编译链接入口。
    /// </summary>
    public static void CompileAndLink(
        string clangPath,
        string irFilePath,
        string runtimeDir,
        string outputExePath,
        bool debugArc = false,
        IEnumerable<string>? nativeLibraries = null,
        bool debugInfo = false)
    {
        CompileAndLink(clangPath, irFilePath, runtimeDir, outputExePath, new ClangCompileOptions
        {
            DebugArc = debugArc,
            DebugInfo = debugInfo,
            NativeLibraries = nativeLibraries
        });
    }

    /// <summary>
    /// 使用内容寻址缓存与可选 ThinLTO 将单个 LLVM IR 文件 (.ll) 与运行时编译链接为零 CRT 原生可执行文件。
    /// </summary>
    public static void CompileAndLink(
        string clangPath,
        string irFilePath,
        string runtimeDir,
        string outputExePath,
        ClangCompileOptions options)
    {
        CompileAndLinkCore(clangPath, irFilePath, shards: null, runtimeDir, outputExePath, options);
    }

    /// <summary>
    /// 将已确定性拆分的多个 LLVM IR 翻译单元分片并行编译为目标文件（按内容哈希缓存），
    /// 并通过 ThinLTO 或 COFF 链接为零 CRT 原生可执行文件。
    /// </summary>
    public static void CompileAndLinkShards(
        string clangPath,
        IReadOnlyList<LlvmIrShard> shards,
        string runtimeDir,
        string outputExePath,
        ClangCompileOptions options)
    {
        if (shards.Count == 0)
            throw new ArgumentException("At least one LLVM IR shard is required.", nameof(shards));

        CompileAndLinkCore(clangPath, irFilePath: null, shards, runtimeDir, outputExePath, options);
    }

    private static void CompileAndLinkCore(
        string clangPath,
        string? irFilePath,
        IReadOnlyList<LlvmIrShard>? shards,
        string runtimeDir,
        string outputExePath,
        ClangCompileOptions options)
    {
        var target = options.Target ?? TargetPlatform.Default;
        var fullOutputExe = Path.GetFullPath(outputExePath);
        var outDir = Path.GetDirectoryName(fullOutputExe) ?? Environment.CurrentDirectory;
        Directory.CreateDirectory(outDir);

        var cacheRoot = string.IsNullOrWhiteSpace(options.CacheDir)
            ? Path.Combine(outDir, ".illvm-cache")
            : Path.GetFullPath(options.CacheDir);
        var cache = new BuildCache(cacheRoot, enabled: !options.NoCache);

        string optFlag = string.IsNullOrWhiteSpace(options.OptimizationLevel)
            ? (options.DebugInfo ? "-O0" : "-Os")
            : options.OptimizationLevel;

        string? ltoFlag = ResolveLtoFlag(target, options.Lto, options.DebugInfo, clangPath, out string? lldToolPath);
        string clangVersion = GetClangVersion(clangPath);

        string? noCacheWorkDir = null;
        if (!cache.Enabled)
        {
            noCacheWorkDir = Path.Combine(Path.GetTempPath(), $"illvm-nocache-{Environment.ProcessId}-{Guid.NewGuid():N}");
            Directory.CreateDirectory(noCacheWorkDir);
        }

        try
        {
            // 1. 构建或命中内容寻址运行时静态库（仅编译目标平台 PAL 子目录，冷缓存时多核并行编译）
            string runtimeLib = EnsureRuntimeStaticLib(
                clangPath, target, runtimeDir, cache, optFlag,
                options.DebugArc, options.DebugInfo, ltoFlag, clangVersion, noCacheWorkDir);

            // 2. 将用户 LLVM IR 编译为目标文件 (.obj / .o / LTO bitcode)，多 TU 时多核并行且按内容哈希缓存
            string[] userObjs = shards != null
                ? CompileIrShardsToObjects(
                    clangPath, target, shards, cache, optFlag,
                    options.DebugInfo, ltoFlag, clangVersion, noCacheWorkDir)
                : [CompileIrToObject(
                    clangPath, target, irFilePath!, cache, optFlag,
                    options.DebugInfo, ltoFlag, clangVersion, noCacheWorkDir)];

            if (options.EmitObjectOnly)
            {
                if (userObjs.Length == 1)
                {
                    File.Copy(userObjs[0], fullOutputExe, overwrite: true);
                }
                else
                {
                    var archiveDir = Path.GetDirectoryName(fullOutputExe) ?? Environment.CurrentDirectory;
                    Directory.CreateDirectory(archiveDir);
                    ArchiveObjects(clangPath, target, userObjs, fullOutputExe);
                }
                return;
            }

            // 3. 链接最终零 CRT 原生可执行文件（所有分片按确定性顺序传入）
            LinkExecutable(
                clangPath, target, lldToolPath, userObjs, runtimeLib, fullOutputExe,
                cache, options.DebugInfo, ltoFlag, options.OptimizationLevel ?? (options.DebugInfo ? "-O0" : "-O2"), options.NativeLibraries);
        }
        finally
        {
            if (noCacheWorkDir != null)
            {
                try { Directory.Delete(noCacheWorkDir, recursive: true); }
                catch { /* best-effort cleanup */ }
            }
        }
    }

    private static string? ResolveLtoFlag(TargetPlatform target, LtoMode requested, bool debugInfo, string clangPath, out string? lldToolPath)
    {
        lldToolPath = target.Os switch
        {
            TargetOs.Windows => FindLldLink(clangPath),
            TargetOs.Linux => FindLdLld(clangPath),
            TargetOs.MacOs => FindLd64Lld(clangPath),
            _ => null
        };

        if (requested == LtoMode.None)
            return null;

        if (requested == LtoMode.Auto && debugInfo)
            return null;

        // macOS 交叉链接由 ld64.lld 直接执行，Auto 模式下默认使用标准 Mach-O 目标文件以保证跨宿主稳定性
        if (target.IsMacOs && requested == LtoMode.Auto)
            return null;

        if (lldToolPath != null)
            return requested == LtoMode.Full ? "-flto" : "-flto=thin";

        Console.Error.WriteLine(
            $"[ILLVM] Note: LLD linker for {target.Rid} not found; falling back to standard object linking (LTO disabled).");
        return null;
    }

    private static string EnsureRuntimeStaticLib(
        string clangPath,
        TargetPlatform target,
        string runtimeDir,
        BuildCache cache,
        string optFlag,
        bool debugArc,
        bool debugInfo,
        string? ltoFlag,
        string clangVersion,
        string? noCacheWorkDir)
    {
        var srcDir = Path.Combine(runtimeDir, "src");
        var incDir = Path.Combine(runtimeDir, "include");
        if (!Directory.Exists(srcDir))
            throw new DirectoryNotFoundException($"Runtime source directory not found: {srcDir}");

        var palPrefix = "pal" + Path.DirectorySeparatorChar;
        var targetPalDir = Path.Combine(srcDir, "pal", target.PalSubdirectory);
        var targetPalPrefix = Path.Combine("pal", target.PalSubdirectory) + Path.DirectorySeparatorChar;

        var cFiles = Directory.GetFiles(srcDir, "*.c", SearchOption.AllDirectories)
            .Where(p =>
            {
                var rel = Path.GetRelativePath(srcDir, p);
                if (rel.StartsWith(palPrefix, StringComparison.OrdinalIgnoreCase))
                    return rel.StartsWith(targetPalPrefix, StringComparison.OrdinalIgnoreCase);
                return true;
            })
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        string headersHash = BuildCache.ComputeRuntimeHeadersHash(incDir, targetPalDir);

        var commonFlags = new List<string>();
        if (!target.IsWindows)
            commonFlags.Add($"--target={target.LlvmTriple}");
        commonFlags.Add(optFlag);
        commonFlags.Add("-ffunction-sections");
        commonFlags.Add("-fdata-sections");
        commonFlags.Add("-ffreestanding");
        commonFlags.Add("-fno-builtin");
        if (!target.IsWindows)
            commonFlags.Add("-fno-stack-protector");
        if (debugArc) commonFlags.Add("-DILLVM_DEBUG_ARC");
        if (debugInfo)
        {
            commonFlags.Add("-g");
            if (target.IsWindows)
                commonFlags.Add("-gcodeview");
        }

        // LTO 模式下，startup/intrinsics.c（及非 Windows 下的 startup/entry.c）保持为标准目标文件，
        // 确保后端隐式生成的 memcpy/memset/memcmp/bcmp/__chkstk/_fltused 以及 _start 入口符号始终可见。
        string ltoFlagsKey = $"target={target.Rid} " + string.Join(" ", ltoFlag != null ? [.. commonFlags, ltoFlag] : commonFlags);
        string plainFlagsKey = $"target={target.Rid} " + string.Join(" ", commonFlags);

        var units = new RuntimeUnit[cFiles.Length];
        var unitKeys = new string[cFiles.Length];

        for (int i = 0; i < cFiles.Length; i++)
        {
            string cFile = cFiles[i];
            string relPath = Path.GetRelativePath(srcDir, cFile);
            string safeName = $"{target.Rid}_{Path.ChangeExtension(relPath.Replace('\\', '_').Replace('/', '_'), null)}";
            bool isIntrinsics = relPath.EndsWith("intrinsics.c", StringComparison.OrdinalIgnoreCase);
            bool isPosixEntry = !target.IsWindows && relPath.EndsWith("entry.c", StringComparison.OrdinalIgnoreCase);
            string? unitLtoFlag = (!isIntrinsics && !isPosixEntry) ? ltoFlag : null;
            string flagsKey = unitLtoFlag != null ? ltoFlagsKey : plainFlagsKey;

            string key = BuildCache.ComputeRuntimeUnitKey(clangVersion, flagsKey, headersHash, relPath, cFile);
            unitKeys[i] = key;

            string objPath = cache.Enabled
                ? cache.GetRuntimeObjectPath(safeName, key, target.ObjectExtension)
                : Path.Combine(noCacheWorkDir!, "runtime", $"{safeName}{target.ObjectExtension}");

            units[i] = new RuntimeUnit(cFile, objPath, unitLtoFlag);
        }

        string libKey = BuildCache.ComputeRuntimeLibKey(clangVersion, unitKeys, target.Rid);
        string libPath = cache.Enabled
            ? cache.GetRuntimeLibPath(libKey, target.StaticLibExtension)
            : Path.Combine(noCacheWorkDir!, $"illvm_runtime{target.StaticLibExtension}");

        if (cache.Enabled && BuildCache.IsUsableCacheFile(libPath))
            return libPath;

        var misses = units.Where(u => !cache.Enabled || !BuildCache.IsUsableCacheFile(u.ObjPath)).ToArray();

        if (misses.Length > 0)
        {
            string targetObjDir = cache.Enabled ? cache.RuntimeDir : Path.Combine(noCacheWorkDir!, "runtime");
            Directory.CreateDirectory(targetObjDir);

            Parallel.ForEach(
                misses,
                new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
                unit =>
                {
                    string compileOutput = cache.Enabled
                        ? BuildCache.CreateTempPath(cache.RuntimeDir, target.ObjectExtension)
                        : unit.ObjPath;

                    var cArgs = new List<string>(commonFlags.Count + 8);
                    cArgs.AddRange(commonFlags);
                    if (unit.LtoFlag != null)
                        cArgs.Add(unit.LtoFlag);
                    cArgs.Add($"-I\"{incDir}\"");
                    cArgs.Add("-c");
                    cArgs.Add($"\"{unit.SourcePath}\"");
                    cArgs.Add("-o");
                    cArgs.Add($"\"{compileOutput}\"");

                    try
                    {
                        RunTool(clangPath, string.Join(" ", cArgs), $"clang (runtime:{target.Rid})");
                        if (cache.Enabled)
                            BuildCache.PublishAtomically(compileOutput, unit.ObjPath);
                    }
                    catch
                    {
                        if (cache.Enabled)
                            BuildCache.TryDeleteQuietly(compileOutput);
                        throw;
                    }
                });
        }

        string libTarget = cache.Enabled
            ? BuildCache.CreateTempPath(cache.RuntimeDir, target.StaticLibExtension)
            : libPath;

        try
        {
            ArchiveObjects(clangPath, target, units.Select(u => u.ObjPath).ToArray(), libTarget);
            if (cache.Enabled)
            {
                BuildCache.PublishAtomically(libTarget, libPath);
                BuildCache.PruneDirectoryIfNeeded(cache.RuntimeDir);
            }
        }
        catch
        {
            if (cache.Enabled)
                BuildCache.TryDeleteQuietly(libTarget);
            throw;
        }

        return libPath;
    }

    private static void ArchiveObjects(string clangPath, TargetPlatform target, IReadOnlyList<string> objPaths, string archivePath)
    {
        if (target.IsWindows)
        {
            string llvmLib = FindLlvmLib(clangPath);
            var libArgs = $"/OUT:\"{archivePath}\" " + string.Join(" ", objPaths.Select(p => $"\"{p}\""));
            RunTool(llvmLib, libArgs, "llvm-lib");
        }
        else
        {
            string llvmAr = FindLlvmAr(clangPath);
            BuildCache.TryDeleteQuietly(archivePath);
            var arArgs = $"rcs \"{archivePath}\" " + string.Join(" ", objPaths.Select(p => $"\"{p}\""));
            RunTool(llvmAr, arArgs, "llvm-ar");
        }
    }

    private static List<string> BuildIrCompileFlags(TargetPlatform target, string optFlag, bool debugInfo, string? ltoFlag)
    {
        var irFlags = new List<string>();
        if (!target.IsWindows)
            irFlags.Add($"--target={target.LlvmTriple}");
        irFlags.Add(optFlag);
        irFlags.Add("-ffunction-sections");
        irFlags.Add("-fdata-sections");
        irFlags.Add("-ffreestanding");
        irFlags.Add("-fno-builtin");
        if (!target.IsWindows)
            irFlags.Add("-fno-stack-protector");
        irFlags.Add("-Wno-override-module");

        if (debugInfo)
        {
            irFlags.Add("-g");
            if (target.IsWindows)
                irFlags.Add("-gcodeview");
        }
        if (optFlag == "-O0")
        {
            // LLVM -O0 FastISel 对 swifterror 参数会误生成解引用访存导致 0xC0000005；
            // 关闭 FastISel 回退至 SelectionDAG ISel 可在完整保留 -O0/-g 调试体验的同时正确降级 swifterror。
            irFlags.Add("-mllvm");
            irFlags.Add("-fast-isel=false");
        }
        if (optFlag == "-Oz" && !target.IsWindows)
        {
            irFlags.Add("-mllvm");
            irFlags.Add("-enable-machine-outliner=always");
        }
        if (ltoFlag != null)
        {
            irFlags.Add(ltoFlag);
        }
        return irFlags;
    }

    private static string[] CompileIrShardsToObjects(
        string clangPath,
        TargetPlatform target,
        IReadOnlyList<LlvmIrShard> shards,
        BuildCache cache,
        string optFlag,
        bool debugInfo,
        string? ltoFlag,
        string clangVersion,
        string? noCacheWorkDir)
    {
        var irFlags = BuildIrCompileFlags(target, optFlag, debugInfo, ltoFlag);
        string flagsKey = $"target={target.Rid} " + string.Join(" ", irFlags);
        string irFlagsPrefix = string.Join(" ", irFlags);
        var objPaths = new string[shards.Count];
        var misses = new ConcurrentBag<int>();

        // 并发在内存中计算每个分片的 SHA-256 键；命中缓存时完全零写盘
        Parallel.For(0, shards.Count, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            string irHash = BuildCache.ComputeIrObjectKeyFromText(clangVersion, flagsKey, shards[i].Content);
            string objPath = cache.Enabled
                ? cache.GetUserObjectPath(irHash, target.ObjectExtension)
                : Path.Combine(noCacheWorkDir!, $"shard-{shards[i].Name}-{irHash}{target.ObjectExtension}");
            objPaths[i] = objPath;

            if (!cache.Enabled || !BuildCache.IsUsableCacheFile(objPath))
                misses.Add(i);
        });

        var missIndices = misses.ToArray();
        if (missIndices.Length > 0)
        {
            string tempDir = cache.Enabled ? cache.ObjectDir : noCacheWorkDir!;
            Directory.CreateDirectory(tempDir);
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            Parallel.ForEach(
                missIndices,
                new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount },
                idx =>
                {
                    string objPath = objPaths[idx];
                    string tempIr = BuildCache.CreateTempPath(tempDir, ".ll");
                    string compileOutput = cache.Enabled
                        ? BuildCache.CreateTempPath(cache.ObjectDir, target.ObjectExtension)
                        : objPath;

                    try
                    {
                        File.WriteAllText(tempIr, shards[idx].Content, utf8NoBom);
                        string args = $"{irFlagsPrefix} -c \"{tempIr}\" -o \"{compileOutput}\"";
                        RunTool(clangPath, args, $"clang (ir:{target.Rid}:{shards[idx].Name})");
                        if (cache.Enabled)
                            BuildCache.PublishAtomically(compileOutput, objPath);
                    }
                    catch
                    {
                        if (cache.Enabled)
                            BuildCache.TryDeleteQuietly(compileOutput);
                        throw;
                    }
                    finally
                    {
                        BuildCache.TryDeleteQuietly(tempIr);
                    }
                });

            if (cache.Enabled)
                BuildCache.PruneDirectoryIfNeeded(cache.ObjectDir);
        }

        return objPaths;
    }

    private static string CompileIrToObject(
        string clangPath,
        TargetPlatform target,
        string irFilePath,
        BuildCache cache,
        string optFlag,
        bool debugInfo,
        string? ltoFlag,
        string clangVersion,
        string? noCacheWorkDir)
    {
        var irFlags = BuildIrCompileFlags(target, optFlag, debugInfo, ltoFlag);

        string flagsKey = $"target={target.Rid} " + string.Join(" ", irFlags);
        string irHash = BuildCache.ComputeIrObjectKey(clangVersion, flagsKey, irFilePath);

        string objPath = cache.Enabled
            ? cache.GetUserObjectPath(irHash, target.ObjectExtension)
            : Path.Combine(noCacheWorkDir!, $"module-{irHash}{target.ObjectExtension}");

        if (cache.Enabled && BuildCache.IsUsableCacheFile(objPath))
            return objPath;

        string compileOutput = cache.Enabled
            ? BuildCache.CreateTempPath(cache.ObjectDir, target.ObjectExtension)
            : objPath;

        var args = new List<string>(irFlags.Count + 6);
        args.AddRange(irFlags);
        args.Add("-c");
        args.Add($"\"{irFilePath}\"");
        args.Add("-o");
        args.Add($"\"{compileOutput}\"");

        try
        {
            RunTool(clangPath, string.Join(" ", args), $"clang (ir:{target.Rid})");
            if (cache.Enabled)
            {
                BuildCache.PublishAtomically(compileOutput, objPath);
                BuildCache.PruneDirectoryIfNeeded(cache.ObjectDir);
            }
        }
        catch
        {
            if (cache.Enabled)
                BuildCache.TryDeleteQuietly(compileOutput);
            throw;
        }

        return objPath;
    }

    internal static bool IsForeignWindowsLibrary(string lib)
    {
        if (string.IsNullOrWhiteSpace(lib)) return false;
        if (lib.StartsWith("/usr/", StringComparison.OrdinalIgnoreCase) ||
            lib.StartsWith("/System/", StringComparison.OrdinalIgnoreCase) ||
            lib.StartsWith("@rpath", StringComparison.OrdinalIgnoreCase) ||
            lib.EndsWith(".dylib", StringComparison.OrdinalIgnoreCase) ||
            lib.EndsWith(".so", StringComparison.OrdinalIgnoreCase) ||
            lib.Contains(".so.", StringComparison.OrdinalIgnoreCase))
            return true;
        var baseName = Path.GetFileNameWithoutExtension(lib);
        return baseName.Equals("libc", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libm", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libdl", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libpthread", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libSystem", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libSystem.B", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libobjc", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("liblog", StringComparison.OrdinalIgnoreCase)
            || baseName.Equals("libandroid", StringComparison.OrdinalIgnoreCase);
    }

    private static void LinkExecutable(
        string clangPath,
        TargetPlatform target,
        string? lldToolPath,
        IReadOnlyList<string> userObjPaths,
        string runtimeLibPath,
        string outputExePath,
        BuildCache cache,
        bool debugInfo,
        string? ltoFlag,
        string optLevel,
        IEnumerable<string>? nativeLibraries)
    {
        if (target.IsLinux)
        {
            LinkLinuxExecutable(clangPath, target, userObjPaths, runtimeLibPath, outputExePath, cache, debugInfo, ltoFlag, optLevel);
            return;
        }

        if (target.IsMacOs)
        {
            LinkMacOsExecutable(clangPath, target, lldToolPath, userObjPaths, runtimeLibPath, outputExePath, cache, ltoFlag);
            return;
        }

        var args = new List<string>();
        if (lldToolPath != null)
            args.Add("-fuse-ld=lld");
        if (ltoFlag != null)
        {
            args.Add(ltoFlag);
            args.Add(optLevel);
        }
        if (debugInfo)
        {
            args.Add("-g");
            args.Add("-gcodeview");
        }

        foreach (var objPath in userObjPaths)
            args.Add($"\"{objPath}\"");
        args.Add($"\"{runtimeLibPath}\"");

        args.Add("\"-Wl,/NODEFAULTLIB\"");
        args.Add("\"-Wl,/ENTRY:illvm_entry\"");
        args.Add("\"-Wl,/INCLUDE:_tls_used\"");
        args.Add("\"-Wl,/INCLUDE:_tls_index\"");
        args.Add("\"-Wl,/SUBSYSTEM:CONSOLE\"");

        if (debugInfo)
        {
            var pdbPath = Path.ChangeExtension(outputExePath, ".pdb");
            args.Add("\"-Wl,/DEBUG\"");
            args.Add($"\"-Wl,/PDB:{pdbPath}\"");
        }
        else
        {
            args.Add("\"-Wl,/OPT:REF\"");
            args.Add(optLevel == "-Oz" ? "\"-Wl,/OPT:ICF\"" : "\"-Wl,/OPT:SAFEICF\"");
            args.Add("\"-Wl,/MERGE:.pdata=.rdata\"");
        }

        if (ltoFlag == "-flto=thin" && cache.Enabled)
        {
            Directory.CreateDirectory(cache.ThinLtoDir);
            args.Add($"\"-Wl,/lldltocache:{cache.ThinLtoDir}\"");
        }

        args.Add("-lkernel32");

        var outDirForLib = Path.GetDirectoryName(outputExePath);
        if (!string.IsNullOrWhiteSpace(outDirForLib))
            args.Add($"\"-L{outDirForLib}\"");

        if (nativeLibraries != null)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kernel32" };
            foreach (var lib in nativeLibraries)
            {
                if (IsForeignWindowsLibrary(lib)) continue;
                var libName = Path.GetFileNameWithoutExtension(lib);
                if (string.IsNullOrWhiteSpace(libName)) continue;

                // Windows SDK 中无独立 combase.lib / kernelbase.lib，其导入表由标准伞库提供
                if (libName.Equals("combase", StringComparison.OrdinalIgnoreCase))
                {
                    if (seen.Add("ole32")) args.Add("-lole32");
                    if (seen.Add("runtimeobject")) args.Add("-lruntimeobject");
                    continue;
                }
                if (libName.Equals("kernelbase", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (libName.Equals("d3dcompiler_47", StringComparison.OrdinalIgnoreCase))
                {
                    if (seen.Add("d3dcompiler")) args.Add("-ld3dcompiler");
                    continue;
                }

                if (seen.Add(libName))
                {
                    args.Add($"-l{libName}");
                }
            }
        }

        args.Add("-o");
        args.Add($"\"{outputExePath}\"");

        RunTool(clangPath, string.Join(" ", args), ltoFlag == "-flto" ? "clang (Full LTO link)" : ltoFlag != null ? "clang (ThinLTO link)" : "clang (link)");
    }

    private static void LinkLinuxExecutable(
        string clangPath,
        TargetPlatform target,
        IReadOnlyList<string> userObjPaths,
        string runtimeLibPath,
        string outputExePath,
        BuildCache cache,
        bool debugInfo,
        string? ltoFlag,
        string optLevel)
    {
        var args = new List<string>
        {
            $"--target={target.LlvmTriple}",
            "-fuse-ld=lld",
            "-nostdlib",
            "-static",
            "-Wl,-e,_start",
            "-Wl,--gc-sections"
        };

        if (ltoFlag != null)
        {
            args.Add(ltoFlag);
            args.Add(optLevel);
            if (ltoFlag == "-flto=thin" && cache.Enabled)
            {
                Directory.CreateDirectory(cache.ThinLtoDir);
                args.Add($"\"-Wl,--thinlto-cache-dir={cache.ThinLtoDir}\"");
            }
        }

        if (debugInfo)
            args.Add("-g");

        foreach (var objPath in userObjPaths)
            args.Add($"\"{objPath}\"");
        args.Add($"\"{runtimeLibPath}\"");
        args.Add("-o");
        args.Add($"\"{outputExePath}\"");

        RunTool(clangPath, string.Join(" ", args), ltoFlag != null ? $"clang ({target.Rid} LTO link)" : $"clang ({target.Rid} link)");
    }

    private static void LinkMacOsExecutable(
        string clangPath,
        TargetPlatform target,
        string? ld64LldPath,
        IReadOnlyList<string> userObjPaths,
        string runtimeLibPath,
        string outputExePath,
        BuildCache cache,
        string? ltoFlag)
    {
        // 优先直接调用 ld64.lld，避免在无 Apple SDK 的 Windows/Linux 宿主上被 clang driver 自动注入 -lSystem
        if (ld64LldPath != null)
        {
            var ldArgs = new List<string>
            {
                "-arch", "arm64",
                "-platform_version", "macos", "13.0", "13.0",
                "-e", "__start",
                "-dead_strip"
            };
            if (ltoFlag == "-flto=thin" && cache.Enabled)
            {
                Directory.CreateDirectory(cache.ThinLtoDir);
                ldArgs.Add("-cache_path_lto");
                ldArgs.Add($"\"{cache.ThinLtoDir}\"");
            }
            foreach (var objPath in userObjPaths)
                ldArgs.Add($"\"{objPath}\"");
            ldArgs.Add($"\"{runtimeLibPath}\"");
            ldArgs.Add("-o");
            ldArgs.Add($"\"{outputExePath}\"");

            RunTool(ld64LldPath, string.Join(" ", ldArgs), $"ld64.lld ({target.Rid} link)");
            return;
        }

        var args = new List<string>
        {
            $"--target={target.LlvmTriple}",
            "-fuse-ld=lld",
            "-nostdlib",
            "-Wl,-e,__start",
            "-Wl,-dead_strip",
            "-Wl,-platform_version,macos,13.0,13.0"
        };
        if (ltoFlag != null)
            args.Add(ltoFlag);
        foreach (var objPath in userObjPaths)
            args.Add($"\"{objPath}\"");
        args.Add($"\"{runtimeLibPath}\"");
        args.Add("-o");
        args.Add($"\"{outputExePath}\"");

        RunTool(clangPath, string.Join(" ", args), $"clang ({target.Rid} link)");
    }

    private static void RunTool(string exePath, string arguments, string displayName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to launch {displayName} at {exePath}");

        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{displayName} exited with code {proc.ExitCode}.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
        }
    }

    private static string RunToolCaptureStdout(string exePath, string arguments, string displayName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to launch {displayName} at {exePath}");

        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"{displayName} exited with code {proc.ExitCode}.\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
        }

        return stdout;
    }

    private readonly record struct RuntimeUnit(string SourcePath, string ObjPath, string? LtoFlag);
}
