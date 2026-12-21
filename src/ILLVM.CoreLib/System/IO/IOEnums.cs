namespace System.IO
{
    /// <summary>指定流中用于查找的参考点。</summary>
    public enum SeekOrigin
    {
        Begin = 0,
        Current = 1,
        End = 2
    }

    /// <summary>指定操作系统打开文件的方式。</summary>
    public enum FileMode
    {
        CreateNew = 1,
        Create = 2,
        Open = 3,
        OpenOrCreate = 4,
        Truncate = 5,
        Append = 6
    }

    /// <summary>定义用于控制对文件的读访问、写访问或读/写访问的常数。</summary>
    [Flags]
    public enum FileAccess
    {
        Read = 1,
        Write = 2,
        ReadWrite = 3
    }

    /// <summary>包含用于控制其他 FileStream 对象对同一文件可以具有的访问类型的常数。</summary>
    [Flags]
    public enum FileShare
    {
        None = 0,
        Read = 1,
        Write = 2,
        ReadWrite = 3,
        Delete = 4,
        Inheritable = 16
    }

    /// <summary>提供文件和目录的属性（与原版 .NET 11 全部 17 项完全一致）。</summary>
    [Flags]
    public enum FileAttributes
    {
        None = 0,
        ReadOnly = 1,
        Hidden = 2,
        System = 4,
        Directory = 16,
        Archive = 32,
        Device = 64,
        Normal = 128,
        Temporary = 256,
        SparseFile = 512,
        ReparsePoint = 1024,
        Compressed = 2048,
        Offline = 4096,
        NotContentIndexed = 8192,
        Encrypted = 16384,
        IntegrityStream = 32768,
        NoScrubData = 131072
    }

    /// <summary>指定是搜索当前目录，还是搜索当前目录及其所有子目录。</summary>
    public enum SearchOption
    {
        TopDirectoryOnly = 0,
        AllDirectories = 1
    }

    [Flags]
    public enum FileOptions
    {
        None = 0,
        WriteThrough = -2147483648,
        Asynchronous = 1073741824,
        RandomAccess = 268435456,
        DeleteOnClose = 67108864,
        SequentialScan = 134217728,
        Encrypted = 16384
    }

    [Flags]
    public enum UnixFileMode
    {
        None = 0,
        OtherExecute = 1,
        OtherWrite = 2,
        OtherRead = 4,
        GroupExecute = 8,
        GroupWrite = 16,
        GroupRead = 32,
        UserExecute = 64,
        UserWrite = 128,
        UserRead = 256,
        StickyBit = 512,
        SetGroup = 1024,
        SetUser = 2048
    }

    public enum MatchType
    {
        Simple = 0,
        Win32 = 1
    }

    public enum MatchCasing
    {
        PlatformDefault = 0,
        CaseSensitive = 1,
        CaseInsensitive = 2
    }

    public class EnumerationOptions
    {
        public bool RecurseSubdirectories { get; set; }
        public bool IgnoreInaccessible { get; set; } = true;
        public int BufferSize { get; set; }
        public FileAttributes AttributesToSkip { get; set; } = FileAttributes.Hidden | FileAttributes.System;
        public MatchType MatchType { get; set; } = MatchType.Simple;
        public MatchCasing MatchCasing { get; set; } = MatchCasing.PlatformDefault;
        public int MaxRecursionDepth { get; set; } = int.MaxValue;
        public bool ReturnSpecialDirectories { get; set; }
    }

    public sealed class FileStreamOptions
    {
        public FileMode Mode { get; set; } = FileMode.Open;
        public FileAccess Access { get; set; } = FileAccess.Read;
        public FileShare Share { get; set; } = FileShare.Read;
        public FileOptions Options { get; set; } = FileOptions.None;
        public long PreallocationSize { get; set; }
        public int BufferSize { get; set; } = 4096;
        public UnixFileMode? UnixCreateMode { get; set; }
    }
}
