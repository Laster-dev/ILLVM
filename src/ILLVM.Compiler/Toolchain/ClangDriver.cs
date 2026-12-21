using System.Diagnostics;

namespace ILLVM.Compiler.Toolchain;

/// <summary>
/// Clang / LLD / llvm-lib 后端工具链驱动：
/// 1. 自动查找本机 clang.exe 与同目录的 llvm-lib.exe；
/// 2. 按增量时间戳将模块化 runtime/src/**/*.c 预编译并打包为静态库 (illvm_runtime*.lib)；
/// 3. 将生成的 LLVM IR (.ll) 与运行时静态库链接为零 CRT 原生可执行文件（Debug 模式输出 CodeView .pdb）。
/// </summary>
public static class ClangDriver
{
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

    /// <summary>
    /// 确保运行时静态库已构建且为最新（按源文件/头文件时间戳增量编译，避免每次用户构建重复编译运行时）。
    /// </summary>
    public static string EnsureRuntimeStaticLib(string clangPath, string runtimeDir, bool debugArc, bool debugInfo)
    {
        var srcDir = Path.Combine(runtimeDir, "src");
        var incDir = Path.Combine(runtimeDir, "include");
        if (!Directory.Exists(srcDir))
            throw new DirectoryNotFoundException($"Runtime source directory not found: {srcDir}");

        string variant = (debugInfo, debugArc) switch
        {
            (true, true)   => "debug_arc",
            (true, false)  => "debug",
            (false, true)  => "release_arc",
            (false, false) => "release"
        };

        var buildDir = Path.Combine(runtimeDir, "build", variant);
        var libPath = Path.Combine(runtimeDir, "build", $"illvm_runtime_{variant}.lib");

        var cFiles = Directory.GetFiles(srcDir, "*.c", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var hFiles = Directory.Exists(incDir)
            ? Directory.GetFiles(incDir, "*.h", SearchOption.AllDirectories)
            : [];

        // 检查静态库是否已是最新的
        if (File.Exists(libPath))
        {
            var libTime = File.GetLastWriteTimeUtc(libPath);
            bool upToDate = cFiles.All(f => File.GetLastWriteTimeUtc(f) <= libTime)
                         && hFiles.All(f => File.GetLastWriteTimeUtc(f) <= libTime);
            if (upToDate)
                return libPath;
        }

        Directory.CreateDirectory(buildDir);
        var objFiles = new List<string>(cFiles.Length);

        foreach (var cFile in cFiles)
        {
            var rel = Path.GetRelativePath(srcDir, cFile).Replace('\\', '_').Replace('/', '_');
            var objPath = Path.Combine(buildDir, Path.ChangeExtension(rel, ".obj"));
            objFiles.Add(objPath);

            var cArgs = new List<string>
            {
                debugInfo ? "-O0" : "-Os",
                "-ffunction-sections",
                "-fdata-sections",
                "-ffreestanding",
                "-fno-builtin",
                "-mno-stack-arg-probe",
                $"-I\"{incDir}\"",
                "-c",
                $"\"{cFile}\"",
                "-o",
                $"\"{objPath}\""
            };
            if (debugArc) cArgs.Insert(0, "-DILLVM_DEBUG_ARC");
            if (debugInfo)
            {
                cArgs.Insert(0, "-gcodeview");
                cArgs.Insert(0, "-g");
            }

            RunTool(clangPath, string.Join(" ", cArgs), "clang (runtime)");
        }

        var llvmLib = Path.Combine(Path.GetDirectoryName(clangPath)!, "llvm-lib.exe");
        if (!File.Exists(llvmLib))
            throw new FileNotFoundException($"llvm-lib.exe not found next to clang at: {llvmLib}");

        var libArgs = $"/OUT:\"{libPath}\" " + string.Join(" ", objFiles.Select(o => $"\"{o}\""));
        RunTool(llvmLib, libArgs, "llvm-lib");
        return libPath;
    }

    public static void CompileAndLink(
        string clangPath,
        string irFilePath,
        string runtimeDir,
        string outputExePath,
        bool debugArc = false,
        IEnumerable<string>? nativeLibraries = null,
        bool debugInfo = false)
    {
        var runtimeLib = EnsureRuntimeStaticLib(clangPath, runtimeDir, debugArc, debugInfo);

        var outDir = Path.GetDirectoryName(Path.GetFullPath(outputExePath));
        if (!string.IsNullOrEmpty(outDir))
            Directory.CreateDirectory(outDir);

        var linkerFlags = "/NODEFAULTLIB,/ENTRY:illvm_entry,/SUBSYSTEM:CONSOLE";
        if (debugInfo)
        {
            var pdbPath = Path.ChangeExtension(Path.GetFullPath(outputExePath), ".pdb");
            linkerFlags += $",/DEBUG,/PDB:{pdbPath}";
        }
        else
        {
            linkerFlags += ",/OPT:REF,/OPT:ICF";
        }

        var args = new List<string>
        {
            debugInfo ? "-O0" : "-Os",
            "-ffunction-sections",
            "-fdata-sections",
            "-ffreestanding",
            "-fno-builtin",
            "-mno-stack-arg-probe",
            "-Wno-override-module",
            "-fuse-ld=lld"
        };

        if (debugInfo)
        {
            args.Add("-g");
            args.Add("-gcodeview");
        }

        args.Add($"\"{irFilePath}\"");
        args.Add($"\"{runtimeLib}\"");
        args.Add($"\"-Wl,{linkerFlags}\"");
        args.Add("-lkernel32");

        if (nativeLibraries != null)
        {
            foreach (var lib in nativeLibraries)
            {
                var libName = Path.GetFileNameWithoutExtension(lib);
                if (!string.IsNullOrWhiteSpace(libName) &&
                    !libName.Equals("kernel32", StringComparison.OrdinalIgnoreCase))
                {
                    args.Add($"-l{libName}");
                }
            }
        }

        args.Add("-o");
        args.Add($"\"{outputExePath}\"");

        RunTool(clangPath, string.Join(" ", args), "clang");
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
}
