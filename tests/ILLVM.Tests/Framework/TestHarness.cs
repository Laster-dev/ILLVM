using System.Diagnostics;

namespace ILLVM.Tests.Framework;

/// <summary>
/// ILLVM 端到端测试基础设施：统一管理路径、C#->IL 编译、原生编译、进程执行与断言统计。
/// </summary>
public static class TestHarness
{
    public static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    public static readonly string CompilerExe = Path.Combine(Root, "src", "ILLVM.Compiler", "bin", "Release", "net11.0", "illvm.exe");
    public static readonly string CoreLibCsproj = Path.Combine(Root, "src", "ILLVM.CoreLib", "ILLVM.CoreLib.csproj");
    public static readonly string RuntimeDir = Path.Combine(Root, "runtime");

    private static int _passed;
    private static int _failed;

    public static int Passed => _passed;
    public static int Failed => _failed;

    public static void ResetCounters()
    {
        _passed = 0;
        _failed = 0;
    }

    public static string BuildCSharpToIL(string dir, string name, string sourceCode, bool allowUnsafe = false)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Program.cs"), sourceCode);
        var unsafeTag = allowUnsafe ? "\n                <AllowUnsafeBlocks>true</AllowUnsafeBlocks>" : "";
        var csproj = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <UseAppHost>false</UseAppHost>
                <NoStdLib>true</NoStdLib>
                <NoConfig>true</NoConfig>
                <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
                <ImplicitUsings>disable</ImplicitUsings>
                <Nullable>disable</Nullable>
                <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
                <GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>
                <GenerateRuntimeConfigurationFiles>false</GenerateRuntimeConfigurationFiles>
                <DebugType>portable</DebugType>{unsafeTag}
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{CoreLibCsproj}" />
              </ItemGroup>
            </Project>
            """;
        var csprojPath = Path.Combine(dir, $"{name}.csproj");
        File.WriteAllText(csprojPath, csproj);
        RunChecked("dotnet", $"build \"{csprojPath}\" -c Release");
        return Path.Combine(dir, "bin", "Release", "net11.0", $"{name}.dll");
    }

    /// <summary>
    /// 标准 --debug-arc 端到端测试便捷封装（编译 -> 运行 -> 断言零 ARC/CWSO 泄漏 -> 断言输出标记）。
    /// </summary>
    public static void CompileAndRunArcTest(
        string testLabel,
        string projectName,
        string sourceCode,
        string expectedOutputSubstring,
        bool allowUnsafe = false,
        string extraCompilerArgs = "")
    {
        var dir = Path.Combine(Path.GetTempPath(), $"ILLVM_{projectName}_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, projectName, sourceCode, allowUnsafe);
            var exe = Path.Combine(dir, $"{projectName}.exe");
            var extra = string.IsNullOrWhiteSpace(extraCompilerArgs) ? "" : " " + extraCompilerArgs.Trim();
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc{extra}");
            Assert($"{testLabel} compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert($"{testLabel} native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert($"{testLabel} zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert($"{testLabel} all checks pass", rOut.Contains(expectedOutputSubstring), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    public static void RunChecked(string file, string args)
    {
        var (code, stdout, stderr) = RunProcess(file, args);
        if (code != 0)
            throw new InvalidOperationException($"Command failed: {file} {args}\nOUT:\n{stdout}\nERR:\n{stderr}");
    }

    public static (int Code, string Stdout, string Stderr) RunProcess(string file, string args, string? workingDir = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            Arguments = args,
            WorkingDirectory = workingDir ?? Root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        return (proc.ExitCode, stdout, stderr);
    }

    public static (int Code, byte[] Stdout, string Stderr) RunProcessRaw(string file, string args, byte[]? stdinBytes, string? workingDir = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            Arguments = args,
            WorkingDirectory = workingDir ?? Root,
            UseShellExecute = false,
            RedirectStandardInput = stdinBytes != null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        if (stdinBytes != null)
        {
            proc.StandardInput.BaseStream.Write(stdinBytes, 0, stdinBytes.Length);
            proc.StandardInput.BaseStream.Flush();
            proc.StandardInput.BaseStream.Close();
        }
        using var ms = new MemoryStream();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        proc.StandardOutput.BaseStream.CopyTo(ms);
        string stderr = stderrTask.GetAwaiter().GetResult();
        proc.WaitForExit();
        return (proc.ExitCode, ms.ToArray(), stderr);
    }

    public static void Assert(string name, bool condition, string detail)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine($"  [PASS] {name}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  [FAIL] {name}\n         {detail}");
        }
    }
}
