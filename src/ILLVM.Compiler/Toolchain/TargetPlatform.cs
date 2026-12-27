namespace ILLVM.Compiler.Toolchain;

/// <summary>
/// 目标操作系统类型。
/// </summary>
public enum TargetOs
{
    Windows,
    Linux,
    MacOs
}

/// <summary>
/// 目标处理器架构。
/// </summary>
public enum TargetArch
{
    X64,
    Arm64
}

/// <summary>
/// 原生 AOT 交叉编译目标平台描述（支持 win-x64 / linux-x64 / linux-arm64 / osx-arm64）。
/// </summary>
public sealed class TargetPlatform
{
    public static readonly TargetPlatform WinX64 = new(
        rid: "win-x64",
        llvmTriple: "x86_64-pc-windows-msvc",
        palSubdirectory: "win32",
        os: TargetOs.Windows,
        arch: TargetArch.X64,
        objectExtension: ".obj",
        staticLibExtension: ".lib",
        executableExtension: ".exe");

    public static readonly TargetPlatform LinuxX64 = new(
        rid: "linux-x64",
        llvmTriple: "x86_64-unknown-linux-gnu",
        palSubdirectory: "linux",
        os: TargetOs.Linux,
        arch: TargetArch.X64,
        objectExtension: ".o",
        staticLibExtension: ".a",
        executableExtension: "");

    public static readonly TargetPlatform LinuxArm64 = new(
        rid: "linux-arm64",
        llvmTriple: "aarch64-unknown-linux-gnu",
        palSubdirectory: "linux",
        os: TargetOs.Linux,
        arch: TargetArch.Arm64,
        objectExtension: ".o",
        staticLibExtension: ".a",
        executableExtension: "");

    public static readonly TargetPlatform OsxArm64 = new(
        rid: "osx-arm64",
        llvmTriple: "arm64-apple-darwin",
        palSubdirectory: "macos",
        os: TargetOs.MacOs,
        arch: TargetArch.Arm64,
        objectExtension: ".o",
        staticLibExtension: ".a",
        executableExtension: "");

    public static TargetPlatform Default => WinX64;

    public string Rid { get; }
    public string LlvmTriple { get; }
    public string PalSubdirectory { get; }
    public TargetOs Os { get; }
    public TargetArch Arch { get; }
    public string ObjectExtension { get; }
    public string StaticLibExtension { get; }
    public string ExecutableExtension { get; }

    public bool IsWindows => Os == TargetOs.Windows;
    public bool IsLinux => Os == TargetOs.Linux;
    public bool IsMacOs => Os == TargetOs.MacOs;

    private TargetPlatform(
        string rid,
        string llvmTriple,
        string palSubdirectory,
        TargetOs os,
        TargetArch arch,
        string objectExtension,
        string staticLibExtension,
        string executableExtension)
    {
        Rid = rid;
        LlvmTriple = llvmTriple;
        PalSubdirectory = palSubdirectory;
        Os = os;
        Arch = arch;
        ObjectExtension = objectExtension;
        StaticLibExtension = staticLibExtension;
        ExecutableExtension = executableExtension;
    }

    public static TargetPlatform Parse(string? rid)
    {
        if (string.IsNullOrWhiteSpace(rid))
            return Default;

        return rid.Trim().ToLowerInvariant() switch
        {
            "win-x64" or "win64" or "windows-x64" => WinX64,
            "linux-x64" or "linux64" => LinuxX64,
            "linux-arm64" or "linux-aarch64" => LinuxArm64,
            "osx-arm64" or "macos-arm64" or "darwin-arm64" => OsxArm64,
            _ => throw new ArgumentException(
                $"Unsupported target platform '{rid}'. Supported targets: win-x64, linux-x64, linux-arm64, osx-arm64.")
        };
    }

    public override string ToString() => $"{Rid} ({LlvmTriple})";
}
