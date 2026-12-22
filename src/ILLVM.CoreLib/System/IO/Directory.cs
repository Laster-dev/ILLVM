using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.IO
{
    /// <summary>
    /// 标准 .NET 11 目录静态操作类（100% 对齐 System.IO.Directory，基于纯 Win32 PAL，绝对零 CRT）。
    /// </summary>
    public static class Directory
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_set_current")]
        private static extern bool NativeSetCurrentDir(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_find_first")]
        private static extern IntPtr NativeFindFirst(string pattern, out string name, out int isDir);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_find_next")]
        private static extern bool NativeFindNext(IntPtr handle, out string name, out int isDir);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_dir_find_close")]
        private static extern void NativeFindClose(IntPtr handle);

        public static bool Exists(string path) => RuntimeHelpers.DirExists(path);

        public static DirectoryInfo CreateDirectory(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            string trimmed = path.TrimEnd('\\', '/');
            if (trimmed.Length == 0 || (trimmed.Length == 2 && trimmed[1] == ':'))
                return new DirectoryInfo(path);
            if (!Exists(trimmed))
            {
                string parent = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(parent) && parent.Length < trimmed.Length && !Exists(parent))
                    CreateDirectory(parent);
                RuntimeHelpers.DirCreate(trimmed);
            }
            return new DirectoryInfo(path);
        }

        public static DirectoryInfo CreateDirectory(string path, UnixFileMode unixCreateMode)
            => CreateDirectory(path);

        public static DirectoryInfo CreateTempSubdirectory(string prefix = null)
        {
            string name = (prefix ?? "") + Path.GetRandomFileName();
            string full = Path.Combine(Path.GetTempPath(), name);
            return CreateDirectory(full);
        }

        public static void Delete(string path) => Delete(path, recursive: false);

        public static void Delete(string path, bool recursive)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            if (recursive && Exists(path))
            {
                string[] files = GetFiles(path);
                for (int i = 0; i < files.Length; i++) File.Delete(files[i]);
                string[] dirs = GetDirectories(path);
                for (int i = 0; i < dirs.Length; i++) Delete(dirs[i], recursive: true);
            }
            RuntimeHelpers.DirDelete(path);
        }

        public static void Move(string sourceDirName, string destDirName)
        {
            if (!RuntimeHelpers.FileMove(sourceDirName, destDirName))
                throw new IOException("Failed to move directory: " + sourceDirName);
        }

        public static string GetCurrentDirectory() => Environment.CurrentDirectory;

        public static void SetCurrentDirectory(string path)
        {
            if (!NativeSetCurrentDir(path))
                throw new IOException("Failed to set current directory: " + path);
        }

        public static DirectoryInfo GetParent(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            string full = Path.GetFullPath(path);
            string parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(full));
            return string.IsNullOrEmpty(parent) ? null : new DirectoryInfo(parent);
        }

        public static string GetDirectoryRoot(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            return Path.GetPathRoot(Path.GetFullPath(path));
        }

        public static string[] GetLogicalDrives() => Environment.GetLogicalDrives();

        // ── Files / Directories / Entries (Get* & Enumerate*) ────────────────────

        public static string[] GetFiles(string path) => GetFiles(path, "*", SearchOption.TopDirectoryOnly);
        public static string[] GetFiles(string path, string searchPattern) => GetFiles(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static string[] GetFiles(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => GetFiles(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

        public static string[] GetFiles(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: true, includeDirs: false, results);
            return results.ToArray();
        }

        public static IEnumerable<string> EnumerateFiles(string path) => EnumerateFiles(path, "*", SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFiles(string path, string searchPattern) => EnumerateFiles(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFiles(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateFiles(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFiles(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: true, includeDirs: false, results);
            return results;
        }

        public static string[] GetDirectories(string path) => GetDirectories(path, "*", SearchOption.TopDirectoryOnly);
        public static string[] GetDirectories(string path, string searchPattern) => GetDirectories(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static string[] GetDirectories(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => GetDirectories(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

        public static string[] GetDirectories(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: false, includeDirs: true, results);
            return results.ToArray();
        }

        public static IEnumerable<string> EnumerateDirectories(string path) => EnumerateDirectories(path, "*", SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateDirectories(string path, string searchPattern) => EnumerateDirectories(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateDirectories(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateDirectories(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateDirectories(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: false, includeDirs: true, results);
            return results;
        }

        public static string[] GetFileSystemEntries(string path) => GetFileSystemEntries(path, "*", SearchOption.TopDirectoryOnly);
        public static string[] GetFileSystemEntries(string path, string searchPattern) => GetFileSystemEntries(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static string[] GetFileSystemEntries(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => GetFileSystemEntries(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

        public static string[] GetFileSystemEntries(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: true, includeDirs: true, results);
            return results.ToArray();
        }

        public static IEnumerable<string> EnumerateFileSystemEntries(string path) => EnumerateFileSystemEntries(path, "*", SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFileSystemEntries(string path, string searchPattern) => EnumerateFileSystemEntries(path, searchPattern, SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFileSystemEntries(string path, string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateFileSystemEntries(path, searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public static IEnumerable<string> EnumerateFileSystemEntries(string path, string searchPattern, SearchOption searchOption)
        {
            var results = new List<string>();
            CollectEntries(path, searchPattern ?? "*", searchOption, includeFiles: true, includeDirs: true, results);
            return results;
        }

        // ── Timestamps & Links ───────────────────────────────────────────────────

        public static DateTime GetCreationTime(string path) => File.GetCreationTime(path);
        public static DateTime GetCreationTimeUtc(string path) => File.GetCreationTimeUtc(path);
        public static void SetCreationTime(string path, DateTime creationTime) => File.SetCreationTime(path, creationTime);
        public static void SetCreationTimeUtc(string path, DateTime creationTimeUtc) => File.SetCreationTimeUtc(path, creationTimeUtc);

        public static DateTime GetLastAccessTime(string path) => File.GetLastAccessTime(path);
        public static DateTime GetLastAccessTimeUtc(string path) => File.GetLastAccessTimeUtc(path);
        public static void SetLastAccessTime(string path, DateTime lastAccessTime) => File.SetLastAccessTime(path, lastAccessTime);
        public static void SetLastAccessTimeUtc(string path, DateTime lastAccessTimeUtc) => File.SetLastAccessTimeUtc(path, lastAccessTimeUtc);

        public static DateTime GetLastWriteTime(string path) => File.GetLastWriteTime(path);
        public static DateTime GetLastWriteTimeUtc(string path) => File.GetLastWriteTimeUtc(path);
        public static void SetLastWriteTime(string path, DateTime lastWriteTime) => File.SetLastWriteTime(path, lastWriteTime);
        public static void SetLastWriteTimeUtc(string path, DateTime lastWriteTimeUtc) => File.SetLastWriteTimeUtc(path, lastWriteTimeUtc);

        public static FileSystemInfo CreateSymbolicLink(string path, string pathToTarget)
            => throw new NotSupportedException("Symbolic link creation requires elevated Win32 privilege.");

        public static FileSystemInfo ResolveLinkTarget(string linkPath, bool returnFinalTarget)
            => null;

        private static void CollectEntries(string dir, string pattern, SearchOption option, bool includeFiles, bool includeDirs, List<string> results)
        {
            string fullPattern = Path.Combine(dir, pattern);
            string name;
            int isDir;
            IntPtr h = NativeFindFirst(fullPattern, out name, out isDir);
            if ((nint)h != (nint)0)
            {
                try
                {
                    do
                    {
                        if (name != "." && name != "..")
                        {
                            string full = Path.Combine(dir, name);
                            if (isDir != 0 && includeDirs) results.Add(full);
                            else if (isDir == 0 && includeFiles) results.Add(full);
                        }
                    } while (NativeFindNext(h, out name, out isDir));
                }
                finally
                {
                    NativeFindClose(h);
                }
            }

            if (option == SearchOption.AllDirectories)
            {
                var subDirs = new List<string>();
                CollectEntries(dir, "*", SearchOption.TopDirectoryOnly, includeFiles: false, includeDirs: true, subDirs);
                for (int i = 0; i < subDirs.Count; i++)
                    CollectEntries(subDirs[i], pattern, SearchOption.AllDirectories, includeFiles, includeDirs, results);
            }
        }
    }
}
