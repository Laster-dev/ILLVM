using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    public enum EnvironmentVariableTarget
    {
        Process = 0,
        User = 1,
        Machine = 2
    }

    /// <summary>提供有关当前环境和平台的信息以及操作它们的方法（纯 Win32 PAL，绝对零 CRT，对齐 .NET 11）。</summary>
    public static class Environment
    {
        public enum SpecialFolder
        {
            Desktop = 0,
            Programs = 2,
            Personal = 5,
            MyDocuments = 5,
            Favorites = 6,
            Startup = 7,
            Recent = 8,
            SendTo = 9,
            StartMenu = 11,
            MyMusic = 13,
            MyVideos = 14,
            DesktopDirectory = 16,
            MyComputer = 17,
            NetworkShortcuts = 19,
            Fonts = 20,
            Templates = 21,
            CommonStartMenu = 22,
            CommonPrograms = 23,
            CommonStartup = 24,
            CommonDesktopDirectory = 25,
            ApplicationData = 26,
            PrinterShortcuts = 27,
            LocalApplicationData = 28,
            InternetCache = 32,
            Cookies = 33,
            History = 34,
            CommonApplicationData = 35,
            Windows = 36,
            System = 37,
            ProgramFiles = 38,
            MyPictures = 39,
            UserProfile = 40,
            SystemX86 = 41,
            ProgramFilesX86 = 42,
            CommonProgramFiles = 43,
            CommonProgramFilesX86 = 44,
            CommonTemplates = 45,
            CommonDocuments = 46,
            CommonAdminTools = 47,
            AdminTools = 48,
            CommonMusic = 53,
            CommonPictures = 54,
            CommonVideos = 55,
            Resources = 56,
            LocalizedResources = 57,
            CommonOemLinks = 58,
            CDBurning = 59
        }

        public enum SpecialFolderOption
        {
            None = 0,
            DoNotVerify = 16384,
            Create = 32768
        }

        public readonly struct ProcessCpuUsage
        {
            public TimeSpan UserTime { get; }
            public TimeSpan PrivilegedTime { get; }
            public TimeSpan TotalTime => UserTime + PrivilegedTime;

            internal ProcessCpuUsage(TimeSpan userTime, TimeSpan privilegedTime)
            {
                UserTime = userTime;
                PrivilegedTime = privilegedTime;
            }
        }

        private static int s_exitCode;
        private static OperatingSystem s_osVersion;
        private static Version s_version;

        [DllImport("illvm_runtime", EntryPoint = "illvm_env_set_var")]           private static extern bool NativeSetVar(string name, string value);
        [DllImport("illvm_runtime", EntryPoint = "illvm_env_expand")]            private static extern string NativeExpand(string src);
        [DllImport("illvm_runtime", EntryPoint = "illvm_env_command_line")]      private static extern string NativeCommandLine();
        [DllImport("illvm_runtime", EntryPoint = "illvm_get_command_line_args")] private static extern string[] NativeGetArgs();
        [DllImport("illvm_runtime", EntryPoint = "illvm_env_module_path")]       private static extern string NativeModulePath();
        [DllImport("illvm_runtime", EntryPoint = "illvm_env_computer_name")]     private static extern string NativeComputerName();
        [DllImport("illvm_runtime", EntryPoint = "illvm_env_system_dir")]        private static extern string NativeSystemDir();
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_get_process_id")]    private static extern int NativeProcessId();

        public static string NewLine => "\r\n";
        public static bool Is64BitProcess => true;
        public static bool Is64BitOperatingSystem => true;
        public static int ProcessorCount => RuntimeHelpers.ProcessorCount();
        public static int SystemPageSize => 4096;
        public static int ProcessId => NativeProcessId();
        public static string ProcessPath => NativeModulePath();
        public static string MachineName => NativeComputerName();
        public static string UserName => GetEnvironmentVariable("USERNAME") ?? "";
        public static string UserDomainName => GetEnvironmentVariable("USERDOMAIN") ?? MachineName;
        public static string SystemDirectory => NativeSystemDir();
        public static string CommandLine => NativeCommandLine();
        public static int TickCount => unchecked((int)RuntimeHelpers.TickCount64());
        public static long TickCount64 => RuntimeHelpers.TickCount64();
        public static int CurrentManagedThreadId => System.Threading.Thread.CurrentThreadId;
        public static bool HasShutdownStarted => false;
        public static bool IsPrivilegedProcess => false;
        public static bool UserInteractive => true;
        public static long WorkingSet => Diagnostics.Process.GetCurrentProcess().WorkingSet64;
        public static string StackTrace => new Diagnostics.StackTrace(1, true).ToString();
        public static ProcessCpuUsage CpuUsage => new ProcessCpuUsage(TimeSpan.Zero, TimeSpan.Zero);

        public static OperatingSystem OSVersion
        {
            get
            {
                if (s_osVersion == null)
                    s_osVersion = new OperatingSystem(PlatformID.Win32NT, new Version(10, 0, 19041, 0));
                return s_osVersion;
            }
        }

        public static Version Version
        {
            get
            {
                if (s_version == null)
                    s_version = new Version(11, 0, 0, 0);
                return s_version;
            }
        }

        public static int ExitCode
        {
            get => s_exitCode;
            set => s_exitCode = value;
        }

        public static string CurrentDirectory
        {
            get => RuntimeHelpers.EnvCurrentDir();
            set => Directory.SetCurrentDirectory(value);
        }

        public static string[] GetCommandLineArgs() => NativeGetArgs();

        public static string[] GetLogicalDrives()
        {
            var drives = new List<string>();
            for (char c = 'A'; c <= 'Z'; c++)
            {
                string root = c.ToString() + ":\\";
                if (Directory.Exists(root)) drives.Add(root);
            }
            return drives.ToArray();
        }

        public static string GetEnvironmentVariable(string variable)
            => RuntimeHelpers.EnvGetVar(variable);

        public static string GetEnvironmentVariable(string variable, EnvironmentVariableTarget target)
            => GetEnvironmentVariable(variable);

        public static void SetEnvironmentVariable(string variable, string value)
        {
            if (string.IsNullOrEmpty(variable)) throw new ArgumentNullException("variable");
            NativeSetVar(variable, value);
        }

        public static void SetEnvironmentVariable(string variable, string value, EnvironmentVariableTarget target)
            => SetEnvironmentVariable(variable, value);

        public static string ExpandEnvironmentVariables(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            return NativeExpand(name);
        }

        public static string GetFolderPath(SpecialFolder folder)
            => GetFolderPath(folder, SpecialFolderOption.None);

        public static string GetFolderPath(SpecialFolder folder, SpecialFolderOption option)
        {
            string path = string.Empty;
            if (folder == SpecialFolder.System) path = SystemDirectory;
            else if (folder == SpecialFolder.Windows) path = GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
            else if (folder == SpecialFolder.ProgramFiles) path = GetEnvironmentVariable("ProgramFiles") ?? @"C:\Program Files";
            else if (folder == SpecialFolder.ProgramFilesX86) path = GetEnvironmentVariable("ProgramFiles(x86)") ?? @"C:\Program Files (x86)";
            else if (folder == SpecialFolder.CommonApplicationData) path = GetEnvironmentVariable("ProgramData") ?? @"C:\ProgramData";
            else if (folder == SpecialFolder.ApplicationData) path = GetEnvironmentVariable("APPDATA") ?? "";
            else if (folder == SpecialFolder.LocalApplicationData) path = GetEnvironmentVariable("LOCALAPPDATA") ?? "";
            else
            {
                string profile = GetEnvironmentVariable("USERPROFILE") ?? "";
                if (folder == SpecialFolder.UserProfile) path = profile;
                else if (folder == SpecialFolder.Desktop || folder == SpecialFolder.DesktopDirectory) path = Path.Combine(profile, "Desktop");
                else if (folder == SpecialFolder.Personal) path = Path.Combine(profile, "Documents");
            }

            if (option == SpecialFolderOption.Create && !string.IsNullOrEmpty(path) && !Directory.Exists(path))
                Directory.CreateDirectory(path);
            return path;
        }

        public static void Exit(int exitCode) => RuntimeHelpers.ProcessExit(exitCode);

        public static void FailFast(string message)
        {
            if (!string.IsNullOrEmpty(message))
                Console.Error.WriteLine("[FAILFAST] " + message);
            RuntimeHelpers.ProcessExit(1);
        }

        public static void FailFast(string message, Exception exception)
        {
            if (!string.IsNullOrEmpty(message))
                Console.Error.WriteLine("[FAILFAST] " + message);
            if (exception != null && !string.IsNullOrEmpty(exception.Message))
                Console.Error.WriteLine("[EXCEPTION] " + exception.Message);
            RuntimeHelpers.ProcessExit(1);
        }
    }
}
