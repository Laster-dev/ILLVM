using System.Buffers;
using System.Security.Cryptography;
using System.Text;

namespace ILLVM.Compiler.Toolchain;

/// <summary>
/// 内容寻址增量编译缓存（Content-Addressed Incremental Compilation Cache）：
/// - runtime/：按源码 + 头文件 + clang 版本 + 编译选项的 SHA-256 缓存单个运行时 .obj 及打包后的 .lib
/// - obj/：按 LLVM IR (.ll) + clang 版本 + 编译选项的 SHA-256 缓存用户模块 .obj
/// - thinlto/：供 lld-link 使用的 ThinLTO 增量代码生成缓存目录 (/lldltocache)
///
/// 并发安全：所有写操作均先输出至同目录唯一临时文件，完成后通过原子重命名发布；
/// 多进程并行构建命中同一内容哈希时安全去重，不会损坏已有缓存文件。
/// </summary>
public sealed class BuildCache
{
    private const string SchemaVersion = "illvm-cache-v1";
    private const int DefaultMaxEntriesPerBucket = 512;

    public bool Enabled { get; }
    public string RootDir { get; }
    public string RuntimeDir => Path.Combine(RootDir, "runtime");
    public string ObjectDir => Path.Combine(RootDir, "obj");
    public string ThinLtoDir => Path.Combine(RootDir, "thinlto");

    public BuildCache(string rootDir, bool enabled = true)
    {
        Enabled = enabled;
        RootDir = Path.GetFullPath(rootDir);
    }

    public string GetRuntimeObjectPath(string safeUnitName, string hash, string objExtension = ".obj")
        => Path.Combine(RuntimeDir, $"{safeUnitName}-{hash}{objExtension}");

    public string GetRuntimeLibPath(string libHash, string libExtension = ".lib")
        => Path.Combine(RuntimeDir, $"illvm_runtime-{libHash}{libExtension}");

    public string GetUserObjectPath(string irHash, string objExtension = ".obj")
        => Path.Combine(ObjectDir, $"{irHash}{objExtension}");

    /// <summary>
    /// 计算 runtime/include（以及可选平台 PAL 私有头文件目录）下所有头文件的确定性 SHA-256 指纹。
    /// </summary>
    public static string ComputeRuntimeHeadersHash(string includeDir, string? extraHeaderDir = null)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hasher, SchemaVersion);

        if (Directory.Exists(includeDir))
        {
            var headerFiles = Directory.GetFiles(includeDir, "*.h", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);

            foreach (var hFile in headerFiles)
            {
                var relPath = Path.GetRelativePath(includeDir, hFile).Replace('\\', '/');
                AppendString(hasher, relPath);
                AppendFile(hasher, hFile);
            }
        }

        if (!string.IsNullOrWhiteSpace(extraHeaderDir) && Directory.Exists(extraHeaderDir))
        {
            AppendString(hasher, "pal-headers");
            var palHeaders = Directory.GetFiles(extraHeaderDir, "*.h", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);

            foreach (var hFile in palHeaders)
            {
                var relPath = Path.GetRelativePath(extraHeaderDir, hFile).Replace('\\', '/');
                AppendString(hasher, relPath);
                AppendFile(hasher, hFile);
            }
        }

        return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
    }

    /// <summary>
    /// 计算单个运行时 C 编译单元的 128-bit 截断 SHA-256 缓存键。
    /// </summary>
    public static string ComputeRuntimeUnitKey(
        string clangVersion,
        string compileFlagsKey,
        string headersHash,
        string relativeCPath,
        string cFilePath)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hasher, SchemaVersion);
        AppendString(hasher, "rt-unit");
        AppendString(hasher, clangVersion);
        AppendString(hasher, compileFlagsKey);
        AppendString(hasher, headersHash);
        AppendString(hasher, relativeCPath.Replace('\\', '/'));
        AppendFile(hasher, cFilePath);
        return ShortHex(hasher.GetHashAndReset());
    }

    /// <summary>
    /// 计算运行时静态库 (.lib / .a) 的确定性缓存键，由目标 RID 与所有成员编译单元键按固定顺序聚合而成。
    /// </summary>
    public static string ComputeRuntimeLibKey(
        string clangVersion,
        IReadOnlyList<string> orderedUnitKeys,
        string targetRid = "win-x64")
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hasher, SchemaVersion);
        AppendString(hasher, "rt-lib");
        AppendString(hasher, targetRid);
        AppendString(hasher, clangVersion);
        foreach (var key in orderedUnitKeys)
            AppendString(hasher, key);
        return ShortHex(hasher.GetHashAndReset());
    }

    /// <summary>
    /// 计算用户模块 LLVM IR (.ll) 目标文件的确定性缓存键。
    /// </summary>
    public static string ComputeIrObjectKey(string clangVersion, string compileFlagsKey, string irFilePath)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hasher, SchemaVersion);
        AppendString(hasher, "ir-obj");
        AppendString(hasher, clangVersion);
        AppendString(hasher, compileFlagsKey);
        AppendFile(hasher, irFilePath);
        return ShortHex(hasher.GetHashAndReset());
    }

    /// <summary>
    /// 直接基于内存中的 LLVM IR 文本（UTF-8 无 BOM）计算与 <see cref="ComputeIrObjectKey"/> 一致的确定性缓存键，
    /// 避免在缓存命中路径上重复写盘与回读。
    /// </summary>
    public static string ComputeIrObjectKeyFromText(string clangVersion, string compileFlagsKey, string irContent)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendString(hasher, SchemaVersion);
        AppendString(hasher, "ir-obj");
        AppendString(hasher, clangVersion);
        AppendString(hasher, compileFlagsKey);

        long utf8Len = Encoding.UTF8.GetByteCount(irContent);
        Span<byte> lenPrefix = stackalloc byte[8];
        BitConverter.TryWriteBytes(lenPrefix, utf8Len);
        hasher.AppendData(lenPrefix);

        var encoder = Encoding.UTF8.GetEncoder();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            var chars = irContent.AsSpan();
            while (!chars.IsEmpty)
            {
                encoder.Convert(chars, buffer, flush: false, out int charsUsed, out int bytesUsed, out _);
                if (bytesUsed > 0)
                    hasher.AppendData(buffer, 0, bytesUsed);
                chars = chars[charsUsed..];
            }
            encoder.Convert(ReadOnlySpan<char>.Empty, buffer, flush: true, out _, out int tailBytes, out _);
            if (tailBytes > 0)
                hasher.AppendData(buffer, 0, tailBytes);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return ShortHex(hasher.GetHashAndReset());
    }

    /// <summary>
    /// 在目标目录中创建进程及线程唯一的临时文件路径，确保与最终路径位于同一文件系统卷以支持原子重命名。
    /// </summary>
    public static string CreateTempPath(string targetDir, string extension)
    {
        Directory.CreateDirectory(targetDir);
        return Path.Combine(targetDir, $".tmp-{Environment.ProcessId}-{Guid.NewGuid():N}{extension}");
    }

    /// <summary>
    /// 将临时构建产物原子发布至最终内容寻址路径；若并发进程已先一步发布相同内容则安全复用。
    /// </summary>
    public static void PublishAtomically(string tempPath, string finalPath)
    {
        var dir = Path.GetDirectoryName(finalPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        for (int attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                File.Move(tempPath, finalPath, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (IsUsableCacheFile(finalPath))
                {
                    TryDeleteQuietly(tempPath);
                    return;
                }

                if (attempt == 3)
                    throw;

                Thread.Sleep(15 * (attempt + 1));
            }
        }
    }

    /// <summary>
    /// 检查缓存文件是否存在且非空。
    /// </summary>
    public static bool IsUsableCacheFile(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists && info.Length > 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 当单个缓存桶文件数超出阈值时，按最后写入时间淘汰最旧条目，忽略被其他并发进程占用的文件。
    /// </summary>
    public static void PruneDirectoryIfNeeded(string directory, int maxEntries = DefaultMaxEntriesPerBucket)
    {
        if (!Directory.Exists(directory))
            return;

        try
        {
            var files = new DirectoryInfo(directory)
                .GetFiles()
                .Where(f => !f.Name.StartsWith(".tmp-", StringComparison.Ordinal))
                .ToArray();

            if (files.Length <= maxEntries)
                return;

            int targetCount = maxEntries * 3 / 4;
            int toDelete = files.Length - targetCount;

            Array.Sort(files, static (a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            for (int i = 0; i < toDelete; i++)
            {
                TryDeleteQuietly(files[i].FullName);
            }
        }
        catch
        {
            // 缓存清理为尽力而为操作，不影响主编译流程
        }
    }

    public static void TryDeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // 忽略并发锁或已被删除的情况
        }
    }

    private static void AppendString(IncrementalHash hasher, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> lenPrefix = stackalloc byte[4];
        BitConverter.TryWriteBytes(lenPrefix, bytes.Length);
        hasher.AppendData(lenPrefix);
        hasher.AppendData(bytes);
    }

    private static void AppendFile(IncrementalHash hasher, string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> lenPrefix = stackalloc byte[8];
        BitConverter.TryWriteBytes(lenPrefix, fs.Length);
        hasher.AppendData(lenPrefix);

        byte[] buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            int read;
            while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                hasher.AppendData(buffer, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static string ShortHex(byte[] hashBytes)
        => Convert.ToHexString(hashBytes, 0, 16).ToLowerInvariant();
}
