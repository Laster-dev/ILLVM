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
        public DateTimeOffset LastWriteTime { get; set; } = new DateTimeOffset(DateTime.UtcNow, TimeSpan.Zero);

        internal ZipArchiveEntry(string fullName, ZipArchiveMode mode, CompressionLevel level)
        {
            FullName = fullName ?? string.Empty;
            _mode = mode;
            _level = level;
            _uncompressedData = Array.Empty<byte>();
        }

        internal ZipArchiveEntry(string fullName, ushort method, uint crc32, long compLen, long uncompLen, byte[] compData, ZipArchiveMode mode)
        {
            FullName = fullName;
            _method = method;
            _crc32 = crc32;
            _compressedLen = compLen;
            _uncompressedLen = uncompLen;
            _compressedData = compData;
            _mode = mode;
            _level = CompressionLevel.Optimal;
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
            if (_mode == ZipArchiveMode.Create)
                return new ZipEntryWriteStream(this);

            if (_uncompressedData == null)
            {
                if (_method == 0) _uncompressedData = _compressedData ?? Array.Empty<byte>();
                else if (_method == 8) _uncompressedData = DeflateCodec.Decompress(_compressedData, 0, _compressedData.Length);
                else throw new InvalidDataException("Unsupported ZIP compression method: " + _method.ToString());
            }
            return new MemoryStream(_uncompressedData, writable: false);
        }

        public void Delete() => Deleted = true;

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

        public string ToString() => FullName;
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
        private bool _disposed;

        public ZipArchive(Stream stream) : this(stream, ZipArchiveMode.Read, false) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode) : this(stream, mode, false) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode, bool leaveOpen)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = mode;
            _leaveOpen = leaveOpen;
            if (mode == ZipArchiveMode.Read || mode == ZipArchiveMode.Update)
                ReadArchive();
        }

        public ZipArchiveMode Mode => _mode;
        public ReadOnlyCollection<ZipArchiveEntry> Entries => new ReadOnlyCollection<ZipArchiveEntry>(_entries.ToArray());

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
                    eocd = i;
                    break;
                }
            }
            if (eocd < 0) throw new InvalidDataException("ZIP End of Central Directory not found.");

            ushort entryCount = ReadU16(data, eocd + 10);
            int cdOffset = (int)ReadU32(data, eocd + 16);
            int pos = cdOffset;

            for (int i = 0; i < entryCount; i++)
            {
                if (pos + 46 > data.Length || ReadU32(data, pos) != 0x02014B50u)
                    throw new InvalidDataException("Invalid ZIP Central Directory header.");

                ushort method = ReadU16(data, pos + 10);
                uint crc32 = ReadU32(data, pos + 16);
                uint compSize = ReadU32(data, pos + 20);
                uint uncompSize = ReadU32(data, pos + 24);
                ushort nameLen = ReadU16(data, pos + 28);
                ushort extraLen = ReadU16(data, pos + 30);
                ushort commentLen = ReadU16(data, pos + 32);
                int localOff = (int)ReadU32(data, pos + 42);

                string name = Encoding.UTF8.GetString(data, pos + 46, nameLen);
                pos += 46 + nameLen + extraLen + commentLen;

                // Read local header to locate payload start
                if (localOff + 30 > data.Length || ReadU32(data, localOff) != 0x04034B50u)
                    throw new InvalidDataException("Invalid ZIP local file header.");
                ushort lNameLen = ReadU16(data, localOff + 26);
                ushort lExtraLen = ReadU16(data, localOff + 28);
                int dataOff = localOff + 30 + lNameLen + lExtraLen;
                byte[] compBytes = new byte[compSize];
                for (int k = 0; k < (int)compSize; k++) compBytes[k] = data[dataOff + k];

                _entries.Add(new ZipArchiveEntry(name, method, crc32, compSize, uncompSize, compBytes, _mode));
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
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write(0u);
                bw.Write(offsets[i]);
                bw.Write(nameBytes);
                cdSize += 46 + nameBytes.Length;
            }

            // End of Central Directory
            bw.Write(0x06054B50u);
            bw.Write((ushort)0);
            bw.Write((ushort)0);
            bw.Write((ushort)written.Count);
            bw.Write((ushort)written.Count);
            bw.Write((uint)cdSize);
            bw.Write(cdStart);
            bw.Write((ushort)0);
            bw.Flush();
        }

        private static ushort ReadU16(byte[] b, int o) => (ushort)(b[o] | (b[o + 1] << 8));
        private static uint ReadU32(byte[] b, int o) => b[o] | ((uint)b[o + 1] << 8) | ((uint)b[o + 2] << 16) | ((uint)b[o + 3] << 24);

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
