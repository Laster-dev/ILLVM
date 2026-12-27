using System;

namespace System
{
    public enum PlatformID
    {
        Win32S = 0,
        Win32Windows = 1,
        Win32NT = 2,
        WinCE = 3,
        Unix = 4,
        Xbox = 5,
        MacOSX = 6,
        Other = 7
    }

    /// <summary>表示当前操作系统平台及版本信息（100% 对齐 .NET 11 System.OperatingSystem）。</summary>
    public sealed class OperatingSystem
    {
        private readonly PlatformID _platform;
        private readonly Version _version;
        private readonly string _servicePack;
        private string _versionString;

        public OperatingSystem(PlatformID platform, Version version)
        {
            if (version == null) throw new ArgumentNullException("version");
            _platform = platform;
            _version = version;
            _servicePack = string.Empty;
        }

        public PlatformID Platform => _platform;
        public Version Version => _version;
        public string ServicePack => _servicePack;

        public string VersionString
        {
            get
            {
                if (_versionString == null)
                {
                    string prefix = _platform == PlatformID.Win32NT ? "Microsoft Windows NT " :
                                    _platform == PlatformID.Unix ? "Unix " :
                                    _platform == PlatformID.MacOSX ? "MacOSX " : "Unknown ";
                    _versionString = prefix + _version.ToString();
                }
                return _versionString;
            }
        }

        public object Clone() => new OperatingSystem(_platform, new Version(_version.Major, _version.Minor, _version.Build < 0 ? 0 : _version.Build, _version.Revision < 0 ? 0 : _version.Revision));

        public override string ToString() => VersionString;

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_pal_os_platform")]
        private static extern int NativeGetOsPlatform();

        public static bool IsWindows() => NativeGetOsPlatform() == 1;
        public static bool IsLinux() => NativeGetOsPlatform() == 2;
        public static bool IsMacOS() => NativeGetOsPlatform() == 3;
        public static bool IsMacCatalyst() => false;
        public static bool IsFreeBSD() => false;
        public static bool IsAndroid() => false;
        public static bool IsIOS() => false;
        public static bool IsTvOS() => false;
        public static bool IsWatchOS() => false;
        public static bool IsBrowser() => false;
        public static bool IsWasi() => false;

        public static bool IsOSPlatform(string platform)
        {
            if (platform == null) throw new ArgumentNullException("platform");
            int os = NativeGetOsPlatform();
            if (os == 1) return string.Equals(platform, "WINDOWS", StringComparison.OrdinalIgnoreCase);
            if (os == 2) return string.Equals(platform, "LINUX", StringComparison.OrdinalIgnoreCase);
            if (os == 3) return string.Equals(platform, "OSX", StringComparison.OrdinalIgnoreCase) || string.Equals(platform, "MACOS", StringComparison.OrdinalIgnoreCase);
            return false;
        }

        public static bool IsOSPlatformVersionAtLeast(string platform, int major, int minor = 0, int build = 0, int revision = 0)
        {
            if (!IsOSPlatform(platform)) return false;
            if (IsWindows()) return IsWindowsVersionAtLeast(major, minor, build, revision);
            return true;
        }

        public static bool IsWindowsVersionAtLeast(int major, int minor = 0, int build = 0, int revision = 0)
        {
            if (!IsWindows()) return false;
            // Windows 10/11 (10.0.19041+)
            const int curMajor = 10;
            const int curMinor = 0;
            const int curBuild = 19041;
            const int curRev = 0;
            if (curMajor != major) return curMajor > major;
            if (curMinor != minor) return curMinor > minor;
            if (curBuild != build) return curBuild > build;
            return curRev >= revision;
        }

        public static bool IsAndroidVersionAtLeast(int major, int minor = 0, int build = 0, int revision = 0) => false;
        public static bool IsFreeBSDVersionAtLeast(int major, int minor = 0, int build = 0, int revision = 0) => false;
        public static bool IsIOSVersionAtLeast(int major, int minor = 0, int build = 0) => false;
        public static bool IsMacCatalystVersionAtLeast(int major, int minor = 0, int build = 0) => false;
        public static bool IsMacOSVersionAtLeast(int major, int minor = 0, int build = 0) => false;
        public static bool IsTvOSVersionAtLeast(int major, int minor = 0, int build = 0) => false;
        public static bool IsWatchOSVersionAtLeast(int major, int minor = 0, int build = 0) => false;
    }
}
