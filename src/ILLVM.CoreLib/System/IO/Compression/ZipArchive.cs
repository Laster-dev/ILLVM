using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace System.IO.Compression
{
    public enum ZipArchiveMode
    {
        Read = 0,
        Create = 1,
        Update = 2
    }

    internal sealed class ZipEntryWriteStream : Stream
    {
        private readonly ZipArchiveEntry _entry;
        private readonly MemoryStream _ms = new MemoryStream();
        private bool _disposed;

        public ZipEntryWriteStream(ZipArchiveEntry entry) { _entry = entry; }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !_disposed;
        public override long Length => _ms.Length;
        public override long Position { get => _ms.Position; set => throw new NotSupportedException(); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => _ms.Flush();

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("ZipEntryWriteStream");
            _ms.Write(buffer, offset, count);
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _entry.SetRawData(_ms.ToArray());
                _ms.Dispose();
            }
            base.Dispose();
        }
    }

    internal sealed class ZipEntryUpdateStream : Stream
    {
        private readonly ZipArchiveEntry _entry;
        private readonly MemoryStream _ms;
        private bool _dirty;
        private bool _disposed;

        public ZipEntryUpdateStream(ZipArchiveEntry entry, byte[] initialData)
        {
            _entry = entry;
            _ms = new MemoryStream();
            if (initialData != null && initialData.Length > 0)
            {
                _ms.Write(initialData, 0, initialData.Length);
                _ms.Position = 0;
            }
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => !_disposed;
        public override long Length => _ms.Length;
        public override long Position { get => _ms.Position; set => _ms.Position = value; }

        public override long Seek(long offset, SeekOrigin origin)
        {
            if (_disposed) throw new ObjectDisposedException("ZipEntryUpdateStream");
            return _ms.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            if (_disposed) throw new ObjectDisposedException("ZipEntryUpdateStream");
            _dirty = true;
            _ms.SetLength(value);
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("ZipEntryUpdateStream");
            return _ms.Read(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException("ZipEntryUpdateStream");
            _dirty = true;
            _ms.Write(buffer, offset, count);
        }

        public override void Flush()
        {
            if (!_disposed)
            {
                _ms.Flush();
                if (_dirty)
                {
                    _entry.SetRawData(_ms.ToArray());
                    _dirty = false;
                }
            }
        }

        public override void Dispose()
        {
            if (!_disposed)
            {
                if (_dirty)
                {
                    _entry.SetRawData(_ms.ToArray());
                    _dirty = false;
                }
                _disposed = true;
                _ms.Dispose();
            }
            base.Dispose();
        }
    }

    public class ZipArchiveEntry
    {
        private readonly ZipArchiveMode _mode;
        private readonly CompressionLevel _level;
        private byte[] _uncompressedData;
        private byte[] _compressedData;
        private ushort _method;
        private uint _crc32;
        private long _uncompressedLen;
        private long _compressedLen;
        private string _comment = string.Empty;
        internal bool Deleted;

        public string FullName { get; }
        public string Name
        {
            get
            {
                int idx = FullName.LastIndexOf('/');
                int idx2 = FullName.LastIndexOf('\\');
                if (idx2 > idx) idx = idx2;
                return idx >= 0 ? FullName.Substring(idx + 1) : FullName;
            }
        }

        public long Length => _uncompressedLen;
        public long CompressedLength => _compressedLen;
        public uint Crc32 => _crc32;
        public int ExternalAttributes { get; set; }
        public DateTimeOffset LastWriteTime { get; set; } = new DateTimeOffset(DateTime.UtcNow, TimeSpan.Zero);
        public string Comment
        {
            get => _comment;
            set => _comment = value ?? string.Empty;
        }

        internal ZipArchiveEntry(string fullName, ZipArchiveMode mode, CompressionLevel level)
        {
            FullName = fullName ?? string.Empty;
            _mode = mode;
            _level = level;
            _uncompressedData = Array.Empty<byte>();
        }

        internal ZipArchiveEntry(string fullName, ushort method, uint crc32, long compLen, long uncompLen, byte[] compData, ZipArchiveMode mode, string comment = "")
        {
            FullName = fullName;
            _method = method;
            _crc32 = crc32;
            _compressedLen = compLen;
            _uncompressedLen = uncompLen;
            _compressedData = compData;
            _mode = mode;
            _level = CompressionLevel.Optimal;
            _comment = comment ?? string.Empty;
        }

        internal void SetRawData(byte[] raw)
        {
            _uncompressedData = raw ?? Array.Empty<byte>();
            _uncompressedLen = _uncompressedData.Length;
            _crc32 = DeflateCodec.ComputeCrc32(_uncompressedData, 0, _uncompressedData.Length);
            if (_level == CompressionLevel.NoCompression || _uncompressedData.Length == 0)
            {
                _method = 0;
                _compressedData = _uncompressedData;
            }
            else
            {
                _method = 8;
                _compressedData = DeflateCodec.Compress(_uncompressedData, _level);
            }
            _compressedLen = _compressedData.Length;
        }

        internal byte[] GetCompressedBytes(out ushort method)
        {
            if (_compressedData == null) SetRawData(_uncompressedData ?? Array.Empty<byte>());
            method = _method;
            return _compressedData;
        }

        public Stream Open()
        {
            if (Deleted)
                throw new InvalidOperationException("Cannot open a deleted ZIP entry.");

            if (_mode == ZipArchiveMode.Create)
                return new ZipEntryWriteStream(this);

            if (_uncompressedData == null)
            {
                if (_method == 0) _uncompressedData = _compressedData ?? Array.Empty<byte>();
                else if (_method == 8) _uncompressedData = DeflateCodec.Decompress(_compressedData, 0, _compressedData.Length);
                else throw new InvalidDataException("Unsupported ZIP compression method: " + _method.ToString());
            }

            if (_mode == ZipArchiveMode.Update)
                return new ZipEntryUpdateStream(this, _uncompressedData);

            return new MemoryStream(_uncompressedData, writable: false);
        }

        public void Delete()
        {
            if (_mode != ZipArchiveMode.Update)
                throw new NotSupportedException("Delete is only supported in Update mode.");
            Deleted = true;
        }

        public void ExtractToFile(string destinationFileName, bool overwrite = false)
        {
            if (!overwrite && File.Exists(destinationFileName))
                throw new IOException("Destination file already exists: " + destinationFileName);
            string dir = Path.GetDirectoryName(destinationFileName);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            using Stream src = Open();
            using var dst = new FileStream(destinationFileName, FileMode.Create, FileAccess.Write);
            src.CopyTo(dst);
        }

        public override string ToString() => FullName;
    }

    /// <summary>
    /// 标准 PKWARE ZIP 归档读写类（支持 Store 与 Deflate 压缩，纯 C# 零 CRT、零 GC、零 ARC 循环引用）。
    /// </summary>
    public class ZipArchive : IDisposable
    {
        private readonly Stream _stream;
        private readonly ZipArchiveMode _mode;
        private readonly bool _leaveOpen;
        private readonly List<ZipArchiveEntry> _entries = new List<ZipArchiveEntry>();
        private string _comment = string.Empty;
        private bool _disposed;

        public ZipArchive(Stream stream) : this(stream, ZipArchiveMode.Read, false, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode) : this(stream, mode, false, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode, bool leaveOpen) : this(stream, mode, leaveOpen, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode, bool leaveOpen, Encoding entryNameEncoding)
        {
            _ = entryNameEncoding;
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = mode;
            _leaveOpen = leaveOpen;
            if (mode == ZipArchiveMode.Read || mode == ZipArchiveMode.Update)
                ReadArchive();
        }

        public static Threading.Tasks.Task<ZipArchive> CreateAsync(Stream stream, ZipArchiveMode mode, bool leaveOpen, Encoding entryNameEncoding, Threading.CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Threading.Tasks.Task.FromCanceled<ZipArchive>(cancellationToken);
            return Threading.Tasks.Task.FromResult(new ZipArchive(stream, mode, leaveOpen, entryNameEncoding));
        }

        public Threading.Tasks.ValueTask DisposeAsync()
        {
            Dispose();
            return Threading.Tasks.ValueTask.CompletedTask;
        }

        public ZipArchiveMode Mode => _mode;
        public string Comment
        {
            get => _comment;
            set => _comment = value ?? string.Empty;
        }
        public ReadOnlyCollection<ZipArchiveEntry> Entries
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _entries.Count; i++)
                    if (!_entries[i].Deleted) count++;
                var active = new ZipArchiveEntry[count];
                int idx = 0;
                for (int i = 0; i < _entries.Count; i++)
                    if (!_entries[i].Deleted) active[idx++] = _entries[i];
                return new ReadOnlyCollection<ZipArchiveEntry>(active);
            }
        }

        public ZipArchiveEntry CreateEntry(string entryName) => CreateEntry(entryName, CompressionLevel.Optimal);

        public ZipArchiveEntry CreateEntry(string entryName, CompressionLevel compressionLevel)
        {
            if (string.IsNullOrEmpty(entryName)) throw new ArgumentException("Entry name cannot be empty.", "entryName");
            if (_mode == ZipArchiveMode.Read) throw new NotSupportedException("Cannot create entries in Read mode.");
            var entry = new ZipArchiveEntry(entryName, _mode, compressionLevel);
            _entries.Add(entry);
            return entry;
        }

        public ZipArchiveEntry GetEntry(string entryName)
        {
            if (entryName == null) throw new ArgumentNullException("entryName");
            for (int i = 0; i < _entries.Count; i++)
                if (!_entries[i].Deleted && _entries[i].FullName == entryName) return _entries[i];
            return null;
        }

        private void ReadArchive()
        {
            if (_stream.CanSeek) _stream.Position = 0;
            using var ms = new MemoryStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = _stream.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            byte[] data = ms.ToArray();
            if (data.Length < 22)
            {
                if (_mode == ZipArchiveMode.Update && data.Length == 0) return;
                throw new InvalidDataException("Invalid ZIP archive.");
            }

            // Locate EOCD (0x06054b50)
            int eocd = -1;
            int minOff = data.Length - 65557;
            if (minOff < 0) minOff = 0;
            for (int i = data.Length - 22; i >= minOff; i--)
            {
                if (data[i] == 0x50 && data[i + 1] == 0x4B && data[i + 2] == 0x05 && data[i + 3] == 0x06)
                {
                    ushort cLen = ReadU16(data, i + 20);
                    if (i + 22 + cLen == data.Length)
                    {
                        eocd = i;
                        break;
                    }
                }
            }
            if (eocd < 0) throw new InvalidDataException("ZIP End of Central Directory not found.");

            ushort archiveCommentLen = ReadU16(data, eocd + 20);
            _comment = archiveCommentLen > 0
                ? Encoding.UTF8.GetString(data, eocd + 22, archiveCommentLen)
                : string.Empty;

            long entryCount = ReadU16(data, eocd + 10);
            long cdOffset = ReadU32(data, eocd + 16);

            // Check ZIP64 EOCD Locator immediately before EOCD (signature 0x07064b50)
            if (eocd >= 20 && ReadU32(data, eocd - 20) == 0x07064B50u)
            {
                long z64EocdOffset = (long)ReadU64(data, eocd - 12);
                if (z64EocdOffset >= 0 && z64EocdOffset + 56 <= data.Length && ReadU32(data, (int)z64EocdOffset) == 0x06064B50u)
                {
                    entryCount = (long)ReadU64(data, (int)z64EocdOffset + 32);
                    cdOffset = (long)ReadU64(data, (int)z64EocdOffset + 48);
                }
            }

            int pos = (int)cdOffset;

            for (long i = 0; i < entryCount; i++)
            {
                if (pos + 46 > data.Length || ReadU32(data, pos) != 0x02014B50u)
                    throw new InvalidDataException("Invalid ZIP Central Directory header.");

                ushort method = ReadU16(data, pos + 10);
                uint crc32 = ReadU32(data, pos + 16);
                long compSize = ReadU32(data, pos + 20);
                long uncompSize = ReadU32(data, pos + 24);
                ushort nameLen = ReadU16(data, pos + 28);
                ushort extraLen = ReadU16(data, pos + 30);
                ushort commentLen = ReadU16(data, pos + 32);
                int extAttrs = unchecked((int)ReadU32(data, pos + 38));
                long localOff = ReadU32(data, pos + 42);

                int extraStart = pos + 46 + nameLen;
                if (extraLen > 0)
                {
                    ParseZip64Extra(data, extraStart, extraLen, ref uncompSize, ref compSize, ref localOff);
                }

                string name = Encoding.UTF8.GetString(data, pos + 46, nameLen);
                string entryComment = commentLen > 0
                    ? Encoding.UTF8.GetString(data, pos + 46 + nameLen + extraLen, commentLen)
                    : string.Empty;
                pos += 46 + nameLen + extraLen + commentLen;

                // Read local header to locate payload start
                int localOffInt = (int)localOff;
                if (localOffInt + 30 > data.Length || ReadU32(data, localOffInt) != 0x04034B50u)
                    throw new InvalidDataException("Invalid ZIP local file header.");
                ushort lNameLen = ReadU16(data, localOffInt + 26);
                ushort lExtraLen = ReadU16(data, localOffInt + 28);
                int dataOff = localOffInt + 30 + lNameLen + lExtraLen;
                byte[] compBytes = new byte[compSize];
                for (int k = 0; k < (int)compSize; k++) compBytes[k] = data[dataOff + k];

                var entry = new ZipArchiveEntry(name, method, crc32, compSize, uncompSize, compBytes, _mode, entryComment);
                entry.ExternalAttributes = extAttrs;
                _entries.Add(entry);
            }
        }

        private void WriteArchive()
        {
            if (_stream.CanSeek) { _stream.SetLength(0); _stream.Position = 0; }
            using var bw = new BinaryWriter(_stream, Encoding.UTF8, leaveOpen: true);
            var offsets = new List<uint>(_entries.Count);
            var written = new List<ZipArchiveEntry>(_entries.Count);
            long curOffset = 0;

            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                if (e.Deleted) continue;
                byte[] nameBytes = Encoding.UTF8.GetBytes(e.FullName);
                byte[] compBytes = e.GetCompressedBytes(out ushort method);

                offsets.Add((uint)curOffset);
                written.Add(e);

                // Local File Header
                bw.Write(0x04034B50u);
                bw.Write((ushort)20); // version needed
                bw.Write((ushort)0x0800); // UTF-8 flag
                bw.Write(method);
                bw.Write((ushort)0); // mod time
                bw.Write((ushort)0); // mod date
                bw.Write(e.Crc32);
                bw.Write((uint)compBytes.Length);
                bw.Write((uint)e.Length);
                bw.Write((ushort)nameBytes.Length);
                bw.Write((ushort)0); // extra len
                bw.Write(nameBytes);
                bw.Write(compBytes);
                curOffset += 30 + nameBytes.Length + compBytes.Length;
            }

            uint cdStart = (uint)curOffset;
            long cdSize = 0;
            for (int i = 0; i < written.Count; i++)
            {
                var e = written[i];
                byte[] nameBytes = Encoding.UTF8.GetBytes(e.FullName);
                byte[] commentBytes = string.IsNullOrEmpty(e.Comment)
                    ? Array.Empty<byte>()
                    : Encoding.UTF8.GetBytes(e.Comment);
                if (commentBytes.Length > 0xFFFF)
                {
                    byte[] truncated = new byte[0xFFFF];
                    Array.Copy(commentBytes, 0, truncated, 0, 0xFFFF);
                    commentBytes = truncated;
                }
                byte[] compBytes = e.GetCompressedBytes(out ushort method);

                bw.Write(0x02014B50u);
                bw.Write((ushort)20); // version made by
                bw.Write((ushort)20); // version needed
                bw.Write((ushort)0x0800); // UTF-8 flag
                bw.Write(method);
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write(e.Crc32);
                bw.Write((uint)compBytes.Length);
                bw.Write((uint)e.Length);
                bw.Write((ushort)nameBytes.Length);
                bw.Write((ushort)0);
                bw.Write((ushort)commentBytes.Length);
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write(unchecked((uint)e.ExternalAttributes));
                bw.Write(offsets[i]);
                bw.Write(nameBytes);
                if (commentBytes.Length > 0) bw.Write(commentBytes);
                cdSize += 46 + nameBytes.Length + commentBytes.Length;
            }

            // End of Central Directory
            byte[] archiveCommentBytes = string.IsNullOrEmpty(_comment)
                ? Array.Empty<byte>()
                : Encoding.UTF8.GetBytes(_comment);
            if (archiveCommentBytes.Length > 0xFFFF)
            {
                byte[] truncated = new byte[0xFFFF];
                Array.Copy(archiveCommentBytes, 0, truncated, 0, 0xFFFF);
                archiveCommentBytes = truncated;
            }
            bw.Write(0x06054B50u);
            bw.Write((ushort)0);
            bw.Write((ushort)0);
            bw.Write((ushort)written.Count);
            bw.Write((ushort)written.Count);
            bw.Write((uint)cdSize);
            bw.Write(cdStart);
            bw.Write((ushort)archiveCommentBytes.Length);
            if (archiveCommentBytes.Length > 0) bw.Write(archiveCommentBytes);
            bw.Flush();
        }

        private static void ParseZip64Extra(byte[] data, int offset, int length, ref long uncompSize, ref long compSize, ref long localOffset)
        {
            int end = offset + length;
            int p = offset;
            while (p + 4 <= end)
            {
                ushort tag = ReadU16(data, p);
                ushort size = ReadU16(data, p + 2);
                p += 4;
                if (p + size > end) break;
                if (tag == 0x0001)
                {
                    int q = p;
                    if (uncompSize == 0xFFFFFFFFL && q + 8 <= p + size) { uncompSize = (long)ReadU64(data, q); q += 8; }
                    if (compSize == 0xFFFFFFFFL && q + 8 <= p + size) { compSize = (long)ReadU64(data, q); q += 8; }
                    if (localOffset == 0xFFFFFFFFL && q + 8 <= p + size) { localOffset = (long)ReadU64(data, q); }
                    break;
                }
                p += size;
            }
        }

        private static ushort ReadU16(byte[] b, int o) => (ushort)(b[o] | (b[o + 1] << 8));
        private static uint ReadU32(byte[] b, int o) => b[o] | ((uint)b[o + 1] << 8) | ((uint)b[o + 2] << 16) | ((uint)b[o + 3] << 24);
        private static ulong ReadU64(byte[] b, int o) => (ulong)ReadU32(b, o) | ((ulong)ReadU32(b, o + 4) << 32);

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_mode == ZipArchiveMode.Create || _mode == ZipArchiveMode.Update)
                    WriteArchive();
                if (!_leaveOpen) _stream.Dispose();
            }
        }
    }

    public static class ZipFile
    {
        public static ZipArchive OpenRead(string archiveFileName)
            => new ZipArchive(new FileStream(archiveFileName, FileMode.Open, FileAccess.Read), ZipArchiveMode.Read);

        public static ZipArchive Open(string archiveFileName, ZipArchiveMode mode)
        {
            FileMode fm = mode == ZipArchiveMode.Create ? FileMode.CreateNew : (mode == ZipArchiveMode.Read ? FileMode.Open : FileMode.OpenOrCreate);
            FileAccess fa = mode == ZipArchiveMode.Read ? FileAccess.Read : FileAccess.ReadWrite;
            return new ZipArchive(new FileStream(archiveFileName, fm, fa), mode);
        }

        public static void CreateFromDirectory(string sourceDirectoryName, string destinationArchiveFileName, CompressionLevel compressionLevel = CompressionLevel.Optimal, bool includeBaseDirectory = false)
        {
            string fullSrc = Path.GetFullPath(sourceDirectoryName);
            string baseDir = includeBaseDirectory ? Path.GetDirectoryName(fullSrc) : fullSrc;
            string[] files = Directory.GetFiles(fullSrc, "*", SearchOption.AllDirectories);
            using var fs = new FileStream(destinationArchiveFileName, FileMode.Create, FileAccess.Write);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Create);
            for (int i = 0; i < files.Length; i++)
            {
                string rel = Path.GetRelativePath(baseDir, files[i]).Replace('\\', '/');
                var entry = archive.CreateEntry(rel, compressionLevel);
                byte[] content = File.ReadAllBytes(files[i]);
                using Stream es = entry.Open();
                es.Write(content, 0, content.Length);
            }
        }

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName, bool overwriteFiles = false)
        {
            Directory.CreateDirectory(destinationDirectoryName);
            using var archive = OpenRead(sourceArchiveFileName);
            for (int i = 0; i < archive.Entries.Count; i++)
            {
                var entry = archive.Entries[i];
                if (entry.FullName.EndsWith("/"))
                {
                    Directory.CreateDirectory(Path.Combine(destinationDirectoryName, entry.FullName));
                    continue;
                }
                string destPath = Path.Combine(destinationDirectoryName, entry.FullName);
                entry.ExtractToFile(destPath, overwriteFiles);
            }
        }
    }
}
