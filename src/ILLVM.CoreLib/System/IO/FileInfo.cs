using System.Collections.Generic;

namespace System.IO
{
    /// <summary>为 FileInfo 和 DirectoryInfo 对象提供基类。</summary>
    public abstract partial class FileSystemInfo
    {
        protected string FullPath;

        public virtual string FullName => FullPath;
        public virtual string Name => Path.GetFileName(FullPath);
        public string Extension => Path.GetExtension(FullPath);
        public abstract bool Exists { get; }
        public DateTime LastWriteTime
        {
            get => File.GetLastWriteTimeUtc(FullPath).ToLocalTime();
            set => File.SetLastWriteTime(FullPath, value);
        }
        public DateTime LastWriteTimeUtc
        {
            get => File.GetLastWriteTimeUtc(FullPath);
            set => File.SetLastWriteTimeUtc(FullPath, value);
        }
        public FileAttributes Attributes
        {
            get => File.GetAttributes(FullPath);
            set => File.SetAttributes(FullPath, value);
        }
        public abstract void Delete();
        public override string ToString() => FullPath;
    }

    /// <summary>提供用于创建、复制、删除、移动和打开文件的属性和实例方法（100% 对齐 System.IO.FileInfo）。</summary>
    public sealed class FileInfo : FileSystemInfo
    {
        public FileInfo(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) throw new ArgumentNullException("fileName");
            FullPath = fileName;
        }

        public override string Name => Path.GetFileName(FullPath);
        public override bool Exists => File.Exists(FullPath);
        public string DirectoryName => Path.GetDirectoryName(FullPath);
        public DirectoryInfo Directory => new DirectoryInfo(DirectoryName);

        public bool IsReadOnly
        {
            get => (Attributes & FileAttributes.ReadOnly) != 0;
            set
            {
                if (value) Attributes |= FileAttributes.ReadOnly;
                else Attributes &= ~FileAttributes.ReadOnly;
            }
        }

        public long Length
        {
            get
            {
                using var fs = File.OpenRead(FullPath);
                return fs.Length;
            }
        }

        public FileStream Open(FileMode mode) => File.Open(FullPath, mode);
        public FileStream Open(FileMode mode, FileAccess access) => File.Open(FullPath, mode, access);
        public FileStream Open(FileMode mode, FileAccess access, FileShare share) => File.Open(FullPath, mode, access, share);
        public FileStream Open(FileStreamOptions options) => File.Open(FullPath, options);
        public FileStream OpenRead() => File.OpenRead(FullPath);
        public FileStream OpenWrite() => File.OpenWrite(FullPath);
        public FileStream Create() => File.Create(FullPath);
        public StreamReader OpenText() => File.OpenText(FullPath);
        public StreamWriter CreateText() => File.CreateText(FullPath);
        public StreamWriter AppendText() => File.AppendText(FullPath);

        public FileInfo CopyTo(string destFileName) => CopyTo(destFileName, overwrite: false);
        public FileInfo CopyTo(string destFileName, bool overwrite) { File.Copy(FullPath, destFileName, overwrite); return new FileInfo(destFileName); }
        public void MoveTo(string destFileName) => MoveTo(destFileName, overwrite: false);
        public void MoveTo(string destFileName, bool overwrite) { File.Move(FullPath, destFileName, overwrite); FullPath = destFileName; }

        public FileInfo Replace(string destinationFileName, string destinationBackupFileName)
            => Replace(destinationFileName, destinationBackupFileName, ignoreMetadataErrors: false);

        public FileInfo Replace(string destinationFileName, string destinationBackupFileName, bool ignoreMetadataErrors)
        {
            File.Replace(FullPath, destinationFileName, destinationBackupFileName, ignoreMetadataErrors);
            return new FileInfo(destinationFileName);
        }

        public void CreateAsHardLink(string pathToTarget) => File.CreateHardLink(FullPath, pathToTarget);
        public void Encrypt() => File.Encrypt(FullPath);
        public void Decrypt() => File.Decrypt(FullPath);
        public override void Delete() => File.Delete(FullPath);
    }

    /// <summary>公开用于通过目录和子目录进行创建、移动和枚举的实例方法（100% 对齐 System.IO.DirectoryInfo）。</summary>
    public sealed class DirectoryInfo : FileSystemInfo
    {
        public DirectoryInfo(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            FullPath = path;
        }

        public override string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(FullPath));
        public override bool Exists => Directory.Exists(FullPath);
        public DirectoryInfo Parent => Directory.GetParent(FullPath);
        public DirectoryInfo Root => new DirectoryInfo(Directory.GetDirectoryRoot(FullPath));

        public void Create() => Directory.CreateDirectory(FullPath);
        public DirectoryInfo CreateSubdirectory(string path) => Directory.CreateDirectory(Path.Combine(FullPath, path));
        public void MoveTo(string destDirName) { Directory.Move(FullPath, destDirName); FullPath = destDirName; }
        public override void Delete() => Directory.Delete(FullPath, recursive: false);
        public void Delete(bool recursive) => Directory.Delete(FullPath, recursive);

        public FileInfo[] GetFiles() => GetFiles("*", SearchOption.TopDirectoryOnly);
        public FileInfo[] GetFiles(string searchPattern) => GetFiles(searchPattern, SearchOption.TopDirectoryOnly);
        public FileInfo[] GetFiles(string searchPattern, EnumerationOptions enumerationOptions)
            => GetFiles(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public FileInfo[] GetFiles(string searchPattern, SearchOption searchOption)
        {
            string[] paths = Directory.GetFiles(FullPath, searchPattern, searchOption);
            FileInfo[] res = new FileInfo[paths.Length];
            for (int i = 0; i < paths.Length; i++) res[i] = new FileInfo(paths[i]);
            return res;
        }

        public IEnumerable<FileInfo> EnumerateFiles() => EnumerateFiles("*", SearchOption.TopDirectoryOnly);
        public IEnumerable<FileInfo> EnumerateFiles(string searchPattern) => EnumerateFiles(searchPattern, SearchOption.TopDirectoryOnly);
        public IEnumerable<FileInfo> EnumerateFiles(string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateFiles(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public IEnumerable<FileInfo> EnumerateFiles(string searchPattern, SearchOption searchOption)
        {
            var list = new List<FileInfo>();
            string[] paths = Directory.GetFiles(FullPath, searchPattern, searchOption);
            for (int i = 0; i < paths.Length; i++) list.Add(new FileInfo(paths[i]));
            return list;
        }

        public DirectoryInfo[] GetDirectories() => GetDirectories("*", SearchOption.TopDirectoryOnly);
        public DirectoryInfo[] GetDirectories(string searchPattern) => GetDirectories(searchPattern, SearchOption.TopDirectoryOnly);
        public DirectoryInfo[] GetDirectories(string searchPattern, EnumerationOptions enumerationOptions)
            => GetDirectories(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public DirectoryInfo[] GetDirectories(string searchPattern, SearchOption searchOption)
        {
            string[] paths = Directory.GetDirectories(FullPath, searchPattern, searchOption);
            DirectoryInfo[] res = new DirectoryInfo[paths.Length];
            for (int i = 0; i < paths.Length; i++) res[i] = new DirectoryInfo(paths[i]);
            return res;
        }

        public IEnumerable<DirectoryInfo> EnumerateDirectories() => EnumerateDirectories("*", SearchOption.TopDirectoryOnly);
        public IEnumerable<DirectoryInfo> EnumerateDirectories(string searchPattern) => EnumerateDirectories(searchPattern, SearchOption.TopDirectoryOnly);
        public IEnumerable<DirectoryInfo> EnumerateDirectories(string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateDirectories(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public IEnumerable<DirectoryInfo> EnumerateDirectories(string searchPattern, SearchOption searchOption)
        {
            var list = new List<DirectoryInfo>();
            string[] paths = Directory.GetDirectories(FullPath, searchPattern, searchOption);
            for (int i = 0; i < paths.Length; i++) list.Add(new DirectoryInfo(paths[i]));
            return list;
        }

        public FileSystemInfo[] GetFileSystemInfos() => GetFileSystemInfos("*", SearchOption.TopDirectoryOnly);
        public FileSystemInfo[] GetFileSystemInfos(string searchPattern) => GetFileSystemInfos(searchPattern, SearchOption.TopDirectoryOnly);
        public FileSystemInfo[] GetFileSystemInfos(string searchPattern, EnumerationOptions enumerationOptions)
            => GetFileSystemInfos(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public FileSystemInfo[] GetFileSystemInfos(string searchPattern, SearchOption searchOption)
        {
            string[] dirs = Directory.GetDirectories(FullPath, searchPattern, searchOption);
            string[] files = Directory.GetFiles(FullPath, searchPattern, searchOption);
            FileSystemInfo[] res = new FileSystemInfo[dirs.Length + files.Length];
            for (int i = 0; i < dirs.Length; i++) res[i] = new DirectoryInfo(dirs[i]);
            for (int i = 0; i < files.Length; i++) res[dirs.Length + i] = new FileInfo(files[i]);
            return res;
        }

        public IEnumerable<FileSystemInfo> EnumerateFileSystemInfos() => EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly);
        public IEnumerable<FileSystemInfo> EnumerateFileSystemInfos(string searchPattern) => EnumerateFileSystemInfos(searchPattern, SearchOption.TopDirectoryOnly);
        public IEnumerable<FileSystemInfo> EnumerateFileSystemInfos(string searchPattern, EnumerationOptions enumerationOptions)
            => EnumerateFileSystemInfos(searchPattern, (enumerationOptions != null && enumerationOptions.RecurseSubdirectories) ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
        public IEnumerable<FileSystemInfo> EnumerateFileSystemInfos(string searchPattern, SearchOption searchOption)
        {
            var list = new List<FileSystemInfo>();
            FileSystemInfo[] arr = GetFileSystemInfos(searchPattern, searchOption);
            for (int i = 0; i < arr.Length; i++) list.Add(arr[i]);
            return list;
        }
    }
}
