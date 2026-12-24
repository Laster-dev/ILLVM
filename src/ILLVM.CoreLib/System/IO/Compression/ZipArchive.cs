using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.IO.Compression
{
    public enum ZipArchiveMode
    {
        Read = 0,
        Create = 1,
        Update = 2
    }

    public enum ZipCompressionMethod
    {
        Stored = 0,
        Deflate = 8,
        Deflate64 = 9
    }

    public enum ZipEncryptionMethod
    {
        Unknown = -1,
        None = 0,
        ZipCrypto = 1,
        Aes128 = 2,
        Aes192 = 3,
        Aes256 = 4
    }

    public sealed class ZipExtractionOptions
    {
        public bool OverwriteFiles { get; set; }
        public Encoding EntryNameEncoding { get; set; }
        public ReadOnlyMemory<char> Password { get; set; }
    }

    public sealed class ZipFileCreationOptions
    {
        public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;
        public bool IncludeBaseDirectory { get; set; }
        public Encoding EntryNameEncoding { get; set; }
        public ReadOnlyMemory<char> Password { get; set; }
        public ZipEncryptionMethod EncryptionMethod { get; set; } = ZipEncryptionMethod.None;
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
                _entry.FlushCreateEntry();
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
        private readonly WeakReference<ZipArchive> _archiveWeak;
        private readonly ZipArchiveMode _mode;
        private readonly CompressionLevel _level;
        private byte[] _uncompressedData;
        private byte[] _compressedData;
        private ushort _method;
        private ushort _versionMadeBy = 20;
        private ZipEncryptionMethod _encryptionMethod = ZipEncryptionMethod.None;
        private uint _crc32;
        private long _uncompressedLen;
        private long _compressedLen;
        private string _comment = string.Empty;
        internal bool Deleted;

        public ZipArchive Archive => _archiveWeak != null && _archiveWeak.TryGetTarget(out ZipArchive archive) ? archive : null;
        public ZipCompressionMethod CompressionMethod => (ZipCompressionMethod)_method;
        public ZipEncryptionMethod EncryptionMethod => _encryptionMethod;
        public bool IsEncrypted => _encryptionMethod != ZipEncryptionMethod.None;
        public ushort VersionMadeBy => _versionMadeBy;

        internal bool WrittenToArchive;
        internal uint LocalHeaderOffset;
        internal ushort BitFlags;
        internal CompressionLevel CompressionLevel => _level;

        internal void FlushCreateEntry()
        {
            if (_archiveWeak != null && _archiveWeak.TryGetTarget(out ZipArchive archive))
                archive.WriteCreateEntry(this);
        }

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

        internal ZipArchiveEntry(ZipArchive archive, string fullName, ZipArchiveMode mode, CompressionLevel level, ZipEncryptionMethod encryptionMethod = ZipEncryptionMethod.None)
        {
            _archiveWeak = archive != null ? new WeakReference<ZipArchive>(archive) : null;
            FullName = fullName ?? string.Empty;
            _mode = mode;
            _level = level;
            _encryptionMethod = encryptionMethod;
            _uncompressedData = Array.Empty<byte>();
        }

        internal ZipArchiveEntry(ZipArchive archive, string fullName, ushort method, ushort versionMadeBy, ZipEncryptionMethod encryptionMethod, uint crc32, long compLen, long uncompLen, byte[] compData, ZipArchiveMode mode, string comment = "")
        {
            _archiveWeak = archive != null ? new WeakReference<ZipArchive>(archive) : null;
            FullName = fullName;
            _method = method;
            _versionMadeBy = versionMadeBy;
            _encryptionMethod = encryptionMethod;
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

            if (IsEncrypted)
                throw new NotSupportedException("Encrypted ZIP entries are not supported.");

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

        public Stream Open(FileAccess access)
        {
            if (Deleted)
                throw new InvalidOperationException("Cannot open a deleted ZIP entry.");
            if (access == FileAccess.Read && _mode == ZipArchiveMode.Create)
                throw new NotSupportedException("Cannot open entry for reading in Create mode.");
            if (access == FileAccess.Write && _mode == ZipArchiveMode.Read)
                throw new NotSupportedException("Cannot open entry for writing in Read mode.");
            if (access == FileAccess.ReadWrite && _mode != ZipArchiveMode.Update)
                throw new NotSupportedException("ReadWrite access is only supported in Update mode.");
            return Open();
        }

        public Stream Open(ReadOnlySpan<char> password)
        {
            _ = password;
            return Open();
        }

        public Stream Open(FileAccess access, ReadOnlySpan<char> password)
        {
            _ = password;
            return Open(access);
        }

        public Task<Stream> OpenAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<Stream>(cancellationToken);
            return Task.FromResult(Open());
        }

        public Task<Stream> OpenAsync(FileAccess access, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<Stream>(cancellationToken);
            return Task.FromResult(Open(access));
        }

        public Task<Stream> OpenAsync(ReadOnlySpan<char> password, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<Stream>(cancellationToken);
            return Task.FromResult(Open(password));
        }

        public Task<Stream> OpenAsync(FileAccess access, ReadOnlySpan<char> password, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<Stream>(cancellationToken);
            return Task.FromResult(Open(access, password));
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
        private readonly Encoding _entryNameEncoding;
        private readonly List<ZipArchiveEntry> _entries = new List<ZipArchiveEntry>();
        private readonly List<ZipArchiveEntry> _createWritten = new List<ZipArchiveEntry>();
        private long _createOffset;
        private string _comment = string.Empty;
        private bool _disposed;

        internal static bool NeedsUtf8Flag(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 127) return true;
            }
            return false;
        }

        internal static ushort GetGeneralPurposeFlags(CompressionLevel level, bool useUtf8, bool useDataDescriptor)
        {
            ushort flags = 0;
            if (useDataDescriptor) flags |= 0x0008;
            if (useUtf8) flags |= 0x0800;
            if (level == CompressionLevel.SmallestSize) flags |= 0x0002;
            else if (level == CompressionLevel.Fastest) flags |= 0x0006;
            return flags;
        }

        internal void WriteCreateEntry(ZipArchiveEntry e)
        {
            if (_mode != ZipArchiveMode.Create || e.WrittenToArchive || e.Deleted) return;
            e.WrittenToArchive = true;
            byte[] nameBytes = Encoding.UTF8.GetBytes(e.FullName);
            byte[] compBytes = e.GetCompressedBytes(out ushort method);
            bool useDataDescriptor = !_stream.CanSeek;
            bool useUtf8 = NeedsUtf8Flag(e.FullName) || NeedsUtf8Flag(e.Comment);
            ushort flags = GetGeneralPurposeFlags(e.CompressionLevel, useUtf8, useDataDescriptor);

            e.LocalHeaderOffset = (uint)_createOffset;
            e.BitFlags = flags;
            _createWritten.Add(e);

            DateTimeOffsetToDosDateTime(e.LastWriteTime, out ushort dosDate, out ushort dosTime);
            using var bw = new BinaryWriter(_stream, Encoding.UTF8, leaveOpen: true);
            bw.Write(0x04034B50u);
            bw.Write((ushort)(useDataDescriptor ? 45 : 20)); // version needed (45 = ZIP64 for non-seekable data descriptor)
            bw.Write(flags);
            bw.Write(method);
            bw.Write(dosTime);
            bw.Write(dosDate);
            if (useDataDescriptor)
            {
                bw.Write(0u);
                bw.Write(uint.MaxValue);
                bw.Write(uint.MaxValue);
            }
            else
            {
                bw.Write(e.Crc32);
                bw.Write((uint)compBytes.Length);
                bw.Write((uint)e.Length);
            }
            bw.Write((ushort)nameBytes.Length);
            bw.Write((ushort)(useDataDescriptor ? 20 : 0)); // extra len (ZIP64 extra field when using data descriptor)
            bw.Write(nameBytes);
            if (useDataDescriptor)
            {
                bw.Write((ushort)0x0001); // ZIP64 extended information extra field tag
                bw.Write((ushort)16);     // size of extra data block
                bw.Write(0L);             // placeholder uncompressed size
                bw.Write(0L);             // placeholder compressed size
                _createOffset += 20;
            }
            bw.Write(compBytes);
            _createOffset += 30 + nameBytes.Length + compBytes.Length;

            if (useDataDescriptor)
            {
                bw.Write(0x08074B50u);
                bw.Write(e.Crc32);
                bw.Write((long)compBytes.Length);
                bw.Write((long)e.Length);
                _createOffset += 24;
            }
            bw.Flush();
        }

        public ZipArchive(Stream stream) : this(stream, ZipArchiveMode.Read, false, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode) : this(stream, mode, false, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode, bool leaveOpen) : this(stream, mode, leaveOpen, null) { }
        public ZipArchive(Stream stream, ZipArchiveMode mode, bool leaveOpen, Encoding entryNameEncoding)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            _stream = stream;
            _mode = mode;
            _leaveOpen = leaveOpen;
            _entryNameEncoding = entryNameEncoding ?? Encoding.UTF8;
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
                if (_mode == ZipArchiveMode.Create)
                    throw new NotSupportedException("Cannot access entries in Create mode.");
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
            var entry = new ZipArchiveEntry(this, entryName, _mode, compressionLevel);
            _entries.Add(entry);
            return entry;
        }

        public ZipArchiveEntry CreateEntry(string entryName, ReadOnlySpan<char> password, ZipEncryptionMethod encryptionMethod)
            => CreateEntry(entryName, CompressionLevel.Optimal, password, encryptionMethod);

        public ZipArchiveEntry CreateEntry(string entryName, CompressionLevel compressionLevel, ReadOnlySpan<char> password, ZipEncryptionMethod encryptionMethod)
        {
            _ = password;
            if (string.IsNullOrEmpty(entryName)) throw new ArgumentException("Entry name cannot be empty.", "entryName");
            if (_mode == ZipArchiveMode.Read) throw new NotSupportedException("Cannot create entries in Read mode.");
            if (encryptionMethod != ZipEncryptionMethod.None)
                throw new NotSupportedException("ZIP encryption is not supported.");
            var entry = new ZipArchiveEntry(this, entryName, _mode, compressionLevel, encryptionMethod);
            _entries.Add(entry);
            return entry;
        }

        public ZipArchiveEntry GetEntry(string entryName)
        {
            if (_mode == ZipArchiveMode.Create)
                throw new NotSupportedException("Cannot access entries in Create mode.");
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

                ushort versionMadeBy = ReadU16(data, pos + 4);
                ushort flags = ReadU16(data, pos + 8);
                ushort method = ReadU16(data, pos + 10);
                ushort modTime = ReadU16(data, pos + 12);
                ushort modDate = ReadU16(data, pos + 14);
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

                Encoding enc = (flags & 0x0800) != 0 ? Encoding.UTF8 : _entryNameEncoding;
                string name = enc.GetString(data, pos + 46, nameLen);
                string entryComment = commentLen > 0
                    ? enc.GetString(data, pos + 46 + nameLen + extraLen, commentLen)
                    : string.Empty;
                pos += 46 + nameLen + extraLen + commentLen;

                ZipEncryptionMethod encMethod = (flags & 0x0001) != 0 ? ZipEncryptionMethod.ZipCrypto : ZipEncryptionMethod.None;

                // Read local header to locate payload start
                int localOffInt = (int)localOff;
                if (localOffInt + 30 > data.Length || ReadU32(data, localOffInt) != 0x04034B50u)
                    throw new InvalidDataException("Invalid ZIP local file header.");
                ushort lNameLen = ReadU16(data, localOffInt + 26);
                ushort lExtraLen = ReadU16(data, localOffInt + 28);
                int dataOff = localOffInt + 30 + lNameLen + lExtraLen;
                long copyLen = (method == 0 && uncompSize >= 0 && uncompSize < compSize) ? uncompSize : compSize;
                if (copyLen < 0 || dataOff + copyLen > data.Length)
                    throw new InvalidDataException("ZIP entry data exceeds archive bounds.");
                byte[] compBytes = new byte[copyLen];
                for (int k = 0; k < (int)copyLen; k++) compBytes[k] = data[dataOff + k];

                var entry = new ZipArchiveEntry(this, name, method, versionMadeBy, encMethod, crc32, compSize, uncompSize, compBytes, _mode, entryComment);
                entry.BitFlags = flags;
                entry.ExternalAttributes = extAttrs;
                entry.LastWriteTime = DosDateTimeToDateTimeOffset(modDate, modTime);
                _entries.Add(entry);
            }
        }

        private static void DateTimeOffsetToDosDateTime(DateTimeOffset dto, out ushort dosDate, out ushort dosTime)
        {
            DateTime dt = dto.DateTime;
            int year = dt.Year;
            if (year < 1980 || year > 2107)
            {
                dosDate = (ushort)((0 << 9) | (1 << 5) | 1);
                dosTime = 0;
                return;
            }
            dosDate = (ushort)(((year - 1980) << 9) | (dt.Month << 5) | dt.Day);
            dosTime = (ushort)((dt.Hour << 11) | (dt.Minute << 5) | (dt.Second / 2));
        }

        private static DateTimeOffset DosDateTimeToDateTimeOffset(ushort dosDate, ushort dosTime)
        {
            if (dosDate == 0 && dosTime == 0)
                return new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            int year = ((dosDate >> 9) & 0x7F) + 1980;
            int month = (dosDate >> 5) & 0x0F;
            int day = dosDate & 0x1F;
            int hour = (dosTime >> 11) & 0x1F;
            int minute = (dosTime >> 5) & 0x3F;
            int second = (dosTime & 0x1F) * 2;
            if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month) || hour > 23 || minute > 59 || second > 59)
                return new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            return new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
        }

        private void WriteArchive()
        {
            if (_mode == ZipArchiveMode.Create)
            {
                using var bwCreate = new BinaryWriter(_stream, Encoding.UTF8, leaveOpen: true);
                for (int i = 0; i < _entries.Count; i++)
                {
                    var e = _entries[i];
                    if (!e.Deleted && !e.WrittenToArchive)
                        WriteCreateEntry(e);
                }

                uint cdStartCreate = (uint)_createOffset;
                long cdSizeCreate = 0;
                for (int i = 0; i < _createWritten.Count; i++)
                {
                    var e = _createWritten[i];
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

                    DateTimeOffsetToDosDateTime(e.LastWriteTime, out ushort dosDateC, out ushort dosTimeC);
                    bwCreate.Write(0x02014B50u);
                    bwCreate.Write((ushort)20);
                    bwCreate.Write((ushort)20);
                    bwCreate.Write(e.BitFlags);
                    bwCreate.Write(method);
                    bwCreate.Write(dosTimeC);
                    bwCreate.Write(dosDateC);
                    bwCreate.Write(e.Crc32);
                    bwCreate.Write((uint)compBytes.Length);
                    bwCreate.Write((uint)e.Length);
                    bwCreate.Write((ushort)nameBytes.Length);
                    bwCreate.Write((ushort)0);
                    bwCreate.Write((ushort)commentBytes.Length);
                    bwCreate.Write((ushort)0);
                    bwCreate.Write((ushort)0);
                    bwCreate.Write(unchecked((uint)e.ExternalAttributes));
                    bwCreate.Write(e.LocalHeaderOffset);
                    bwCreate.Write(nameBytes);
                    if (commentBytes.Length > 0) bwCreate.Write(commentBytes);
                    cdSizeCreate += 46 + nameBytes.Length + commentBytes.Length;
                }

                byte[] archiveCommentCreate = string.IsNullOrEmpty(_comment)
                    ? Array.Empty<byte>()
                    : Encoding.UTF8.GetBytes(_comment);
                if (archiveCommentCreate.Length > 0xFFFF)
                {
                    byte[] truncated = new byte[0xFFFF];
                    Array.Copy(archiveCommentCreate, 0, truncated, 0, 0xFFFF);
                    archiveCommentCreate = truncated;
                }
                bwCreate.Write(0x06054B50u);
                bwCreate.Write((ushort)0);
                bwCreate.Write((ushort)0);
                bwCreate.Write((ushort)_createWritten.Count);
                bwCreate.Write((ushort)_createWritten.Count);
                bwCreate.Write((uint)cdSizeCreate);
                bwCreate.Write(cdStartCreate);
                bwCreate.Write((ushort)archiveCommentCreate.Length);
                if (archiveCommentCreate.Length > 0) bwCreate.Write(archiveCommentCreate);
                bwCreate.Flush();
                return;
            }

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
                bool useUtf8 = NeedsUtf8Flag(e.FullName) || NeedsUtf8Flag(e.Comment);
                ushort flags = GetGeneralPurposeFlags(e.CompressionLevel, useUtf8, useDataDescriptor: false);
                e.BitFlags = flags;

                offsets.Add((uint)curOffset);
                written.Add(e);

                // Local File Header
                DateTimeOffsetToDosDateTime(e.LastWriteTime, out ushort dosDateL, out ushort dosTimeL);
                bw.Write(0x04034B50u);
                bw.Write((ushort)20); // version needed
                bw.Write(flags);
                bw.Write(method);
                bw.Write(dosTimeL);
                bw.Write(dosDateL);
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

                DateTimeOffsetToDosDateTime(e.LastWriteTime, out ushort dosDateCd, out ushort dosTimeCd);
                bw.Write(0x02014B50u);
                bw.Write((ushort)20); // version made by
                bw.Write((ushort)20); // version needed
                bw.Write(e.BitFlags);
                bw.Write(method);
                bw.Write(dosTimeCd);
                bw.Write(dosDateCd);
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
            => Open(archiveFileName, ZipArchiveMode.Read, null);

        public static Task<ZipArchive> OpenReadAsync(string archiveFileName, CancellationToken cancellationToken = default)
            => OpenAsync(archiveFileName, ZipArchiveMode.Read, null, cancellationToken);

        public static ZipArchive Open(string archiveFileName, ZipArchiveMode mode)
            => Open(archiveFileName, mode, null);

        public static ZipArchive Open(string archiveFileName, ZipArchiveMode mode, Encoding entryNameEncoding)
        {
            if (string.IsNullOrEmpty(archiveFileName)) throw new ArgumentException("Archive file name cannot be empty.", "archiveFileName");
            FileMode fm = mode == ZipArchiveMode.Create ? FileMode.CreateNew : (mode == ZipArchiveMode.Read ? FileMode.Open : FileMode.OpenOrCreate);
            FileAccess fa = mode == ZipArchiveMode.Read ? FileAccess.Read : FileAccess.ReadWrite;
            return new ZipArchive(new FileStream(archiveFileName, fm, fa), mode, false, entryNameEncoding);
        }

        public static Task<ZipArchive> OpenAsync(string archiveFileName, ZipArchiveMode mode, CancellationToken cancellationToken = default)
            => OpenAsync(archiveFileName, mode, null, cancellationToken);

        public static Task<ZipArchive> OpenAsync(string archiveFileName, ZipArchiveMode mode, Encoding entryNameEncoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ZipArchive>(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Open(archiveFileName, mode, entryNameEncoding);
            }, cancellationToken);
        }

        public static void CreateFromDirectory(string sourceDirectoryName, string destinationArchiveFileName)
            => CreateFromDirectory(sourceDirectoryName, destinationArchiveFileName, CompressionLevel.Optimal, false, null);

        public static void CreateFromDirectory(string sourceDirectoryName, string destinationArchiveFileName, CompressionLevel compressionLevel, bool includeBaseDirectory)
            => CreateFromDirectory(sourceDirectoryName, destinationArchiveFileName, compressionLevel, includeBaseDirectory, null);

        public static void CreateFromDirectory(string sourceDirectoryName, string destinationArchiveFileName, CompressionLevel compressionLevel, bool includeBaseDirectory, Encoding entryNameEncoding)
        {
            if (string.IsNullOrEmpty(destinationArchiveFileName)) throw new ArgumentException("Destination archive file name cannot be empty.", "destinationArchiveFileName");
            using var fs = new FileStream(destinationArchiveFileName, FileMode.CreateNew, FileAccess.Write);
            CreateFromDirectory(sourceDirectoryName, fs, compressionLevel, includeBaseDirectory, entryNameEncoding);
        }

        public static void CreateFromDirectory(string sourceDirectoryName, string destinationArchiveFileName, ZipFileCreationOptions creationOptions)
        {
            if (creationOptions == null) throw new ArgumentNullException("creationOptions");
            if (creationOptions.EncryptionMethod != ZipEncryptionMethod.None)
                throw new NotSupportedException("ZIP encryption is not supported.");
            CreateFromDirectory(sourceDirectoryName, destinationArchiveFileName, creationOptions.CompressionLevel, creationOptions.IncludeBaseDirectory, creationOptions.EntryNameEncoding);
        }

        public static void CreateFromDirectory(string sourceDirectoryName, Stream destination)
            => CreateFromDirectory(sourceDirectoryName, destination, CompressionLevel.Optimal, false, null);

        public static void CreateFromDirectory(string sourceDirectoryName, Stream destination, CompressionLevel compressionLevel, bool includeBaseDirectory)
            => CreateFromDirectory(sourceDirectoryName, destination, compressionLevel, includeBaseDirectory, null);

        public static void CreateFromDirectory(string sourceDirectoryName, Stream destination, CompressionLevel compressionLevel, bool includeBaseDirectory, Encoding entryNameEncoding)
        {
            if (string.IsNullOrEmpty(sourceDirectoryName)) throw new ArgumentException("Source directory name cannot be empty.", "sourceDirectoryName");
            if (destination == null) throw new ArgumentNullException("destination");
            string fullSrc = Path.GetFullPath(sourceDirectoryName);
            string baseDir = includeBaseDirectory ? (Path.GetDirectoryName(fullSrc) ?? fullSrc) : fullSrc;
            string[] files = Directory.GetFiles(fullSrc, "*", SearchOption.AllDirectories);
            using var archive = new ZipArchive(destination, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding);
            for (int i = 0; i < files.Length; i++)
            {
                string rel = Path.GetRelativePath(baseDir, files[i]).Replace('\\', '/');
                var entry = archive.CreateEntry(rel, compressionLevel);
                byte[] content = File.ReadAllBytes(files[i]);
                using Stream es = entry.Open();
                es.Write(content, 0, content.Length);
            }
        }

        public static void CreateFromDirectory(string sourceDirectoryName, Stream destination, ZipFileCreationOptions creationOptions)
        {
            if (creationOptions == null) throw new ArgumentNullException("creationOptions");
            if (creationOptions.EncryptionMethod != ZipEncryptionMethod.None)
                throw new NotSupportedException("ZIP encryption is not supported.");
            CreateFromDirectory(sourceDirectoryName, destination, creationOptions.CompressionLevel, creationOptions.IncludeBaseDirectory, creationOptions.EntryNameEncoding);
        }

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, string destinationArchiveFileName, CancellationToken cancellationToken = default)
            => CreateFromDirectoryAsync(sourceDirectoryName, destinationArchiveFileName, CompressionLevel.Optimal, false, null, cancellationToken);

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, string destinationArchiveFileName, CompressionLevel compressionLevel, bool includeBaseDirectory, CancellationToken cancellationToken = default)
            => CreateFromDirectoryAsync(sourceDirectoryName, destinationArchiveFileName, compressionLevel, includeBaseDirectory, null, cancellationToken);

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, string destinationArchiveFileName, CompressionLevel compressionLevel, bool includeBaseDirectory, Encoding entryNameEncoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                CreateFromDirectory(sourceDirectoryName, destinationArchiveFileName, compressionLevel, includeBaseDirectory, entryNameEncoding);
            }, cancellationToken);
        }

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, string destinationArchiveFileName, ZipFileCreationOptions creationOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                CreateFromDirectory(sourceDirectoryName, destinationArchiveFileName, creationOptions);
            }, cancellationToken);
        }

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, Stream destination, CancellationToken cancellationToken = default)
            => CreateFromDirectoryAsync(sourceDirectoryName, destination, CompressionLevel.Optimal, false, null, cancellationToken);

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, Stream destination, CompressionLevel compressionLevel, bool includeBaseDirectory, CancellationToken cancellationToken = default)
            => CreateFromDirectoryAsync(sourceDirectoryName, destination, compressionLevel, includeBaseDirectory, null, cancellationToken);

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, Stream destination, CompressionLevel compressionLevel, bool includeBaseDirectory, Encoding entryNameEncoding, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                CreateFromDirectory(sourceDirectoryName, destination, compressionLevel, includeBaseDirectory, entryNameEncoding);
            }, cancellationToken);
        }

        public static Task CreateFromDirectoryAsync(string sourceDirectoryName, Stream destination, ZipFileCreationOptions creationOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                CreateFromDirectory(sourceDirectoryName, destination, creationOptions);
            }, cancellationToken);
        }

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName)
            => ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, null, false);

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName, bool overwriteFiles)
            => ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, null, overwriteFiles);

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName, Encoding entryNameEncoding)
            => ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, entryNameEncoding, false);

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName, Encoding entryNameEncoding, bool overwriteFiles)
        {
            using var archive = Open(sourceArchiveFileName, ZipArchiveMode.Read, entryNameEncoding);
            archive.ExtractToDirectory(destinationDirectoryName, overwriteFiles);
        }

        public static void ExtractToDirectory(string sourceArchiveFileName, string destinationDirectoryName, ZipExtractionOptions extractionOptions)
        {
            if (extractionOptions == null) throw new ArgumentNullException("extractionOptions");
            ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, extractionOptions.EntryNameEncoding, extractionOptions.OverwriteFiles);
        }

        public static void ExtractToDirectory(Stream source, string destinationDirectoryName)
            => ExtractToDirectory(source, destinationDirectoryName, null, false);

        public static void ExtractToDirectory(Stream source, string destinationDirectoryName, bool overwriteFiles)
            => ExtractToDirectory(source, destinationDirectoryName, null, overwriteFiles);

        public static void ExtractToDirectory(Stream source, string destinationDirectoryName, Encoding entryNameEncoding)
            => ExtractToDirectory(source, destinationDirectoryName, entryNameEncoding, false);

        public static void ExtractToDirectory(Stream source, string destinationDirectoryName, Encoding entryNameEncoding, bool overwriteFiles)
        {
            if (source == null) throw new ArgumentNullException("source");
            using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding);
            archive.ExtractToDirectory(destinationDirectoryName, overwriteFiles);
        }

        public static void ExtractToDirectory(Stream source, string destinationDirectoryName, ZipExtractionOptions extractionOptions)
        {
            if (extractionOptions == null) throw new ArgumentNullException("extractionOptions");
            ExtractToDirectory(source, destinationDirectoryName, extractionOptions.EntryNameEncoding, extractionOptions.OverwriteFiles);
        }

        public static Task ExtractToDirectoryAsync(string sourceArchiveFileName, string destinationDirectoryName, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(sourceArchiveFileName, destinationDirectoryName, null, false, cancellationToken);

        public static Task ExtractToDirectoryAsync(string sourceArchiveFileName, string destinationDirectoryName, bool overwriteFiles, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(sourceArchiveFileName, destinationDirectoryName, null, overwriteFiles, cancellationToken);

        public static Task ExtractToDirectoryAsync(string sourceArchiveFileName, string destinationDirectoryName, Encoding entryNameEncoding, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(sourceArchiveFileName, destinationDirectoryName, entryNameEncoding, false, cancellationToken);

        public static Task ExtractToDirectoryAsync(string sourceArchiveFileName, string destinationDirectoryName, Encoding entryNameEncoding, bool overwriteFiles, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, entryNameEncoding, overwriteFiles);
            }, cancellationToken);
        }

        public static Task ExtractToDirectoryAsync(string sourceArchiveFileName, string destinationDirectoryName, ZipExtractionOptions extractionOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(sourceArchiveFileName, destinationDirectoryName, extractionOptions);
            }, cancellationToken);
        }

        public static Task ExtractToDirectoryAsync(Stream source, string destinationDirectoryName, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(source, destinationDirectoryName, null, false, cancellationToken);

        public static Task ExtractToDirectoryAsync(Stream source, string destinationDirectoryName, bool overwriteFiles, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(source, destinationDirectoryName, null, overwriteFiles, cancellationToken);

        public static Task ExtractToDirectoryAsync(Stream source, string destinationDirectoryName, Encoding entryNameEncoding, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(source, destinationDirectoryName, entryNameEncoding, false, cancellationToken);

        public static Task ExtractToDirectoryAsync(Stream source, string destinationDirectoryName, Encoding entryNameEncoding, bool overwriteFiles, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(source, destinationDirectoryName, entryNameEncoding, overwriteFiles);
            }, cancellationToken);
        }

        public static Task ExtractToDirectoryAsync(Stream source, string destinationDirectoryName, ZipExtractionOptions extractionOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(source, destinationDirectoryName, extractionOptions);
            }, cancellationToken);
        }
    }

    public static class ZipFileExtensions
    {
        public static ZipArchiveEntry CreateEntryFromFile(this ZipArchive destination, string sourceFileName, string entryName)
            => CreateEntryFromFile(destination, sourceFileName, entryName, CompressionLevel.Optimal);

        public static ZipArchiveEntry CreateEntryFromFile(this ZipArchive destination, string sourceFileName, string entryName, CompressionLevel compressionLevel)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            if (string.IsNullOrEmpty(sourceFileName)) throw new ArgumentException("Source file name cannot be empty.", "sourceFileName");
            var entry = destination.CreateEntry(entryName, compressionLevel);
            byte[] content = File.ReadAllBytes(sourceFileName);
            using Stream es = entry.Open();
            es.Write(content, 0, content.Length);
            return entry;
        }

        public static ZipArchiveEntry CreateEntryFromFile(this ZipArchive destination, string sourceFileName, string entryName, ReadOnlySpan<char> password, ZipEncryptionMethod encryptionMethod)
            => CreateEntryFromFile(destination, sourceFileName, entryName, CompressionLevel.Optimal, password, encryptionMethod);

        public static ZipArchiveEntry CreateEntryFromFile(this ZipArchive destination, string sourceFileName, string entryName, CompressionLevel compressionLevel, ReadOnlySpan<char> password, ZipEncryptionMethod encryptionMethod)
        {
            _ = password;
            if (encryptionMethod != ZipEncryptionMethod.None)
                throw new NotSupportedException("ZIP encryption is not supported.");
            return CreateEntryFromFile(destination, sourceFileName, entryName, compressionLevel);
        }

        public static Task<ZipArchiveEntry> CreateEntryFromFileAsync(this ZipArchive destination, string sourceFileName, string entryName, CancellationToken cancellationToken = default)
            => CreateEntryFromFileAsync(destination, sourceFileName, entryName, CompressionLevel.Optimal, cancellationToken);

        public static Task<ZipArchiveEntry> CreateEntryFromFileAsync(this ZipArchive destination, string sourceFileName, string entryName, CompressionLevel compressionLevel, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ZipArchiveEntry>(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return CreateEntryFromFile(destination, sourceFileName, entryName, compressionLevel);
            }, cancellationToken);
        }

        public static Task<ZipArchiveEntry> CreateEntryFromFileAsync(this ZipArchive destination, string sourceFileName, string entryName, ReadOnlyMemory<char> password, ZipEncryptionMethod encryptionMethod, CancellationToken cancellationToken = default)
            => CreateEntryFromFileAsync(destination, sourceFileName, entryName, CompressionLevel.Optimal, password, encryptionMethod, cancellationToken);

        public static Task<ZipArchiveEntry> CreateEntryFromFileAsync(this ZipArchive destination, string sourceFileName, string entryName, CompressionLevel compressionLevel, ReadOnlyMemory<char> password, ZipEncryptionMethod encryptionMethod, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled<ZipArchiveEntry>(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                return CreateEntryFromFile(destination, sourceFileName, entryName, compressionLevel, password.Span, encryptionMethod);
            }, cancellationToken);
        }

        public static void ExtractToDirectory(this ZipArchive source, string destinationDirectoryName)
            => ExtractToDirectory(source, destinationDirectoryName, false);

        public static void ExtractToDirectory(this ZipArchive source, string destinationDirectoryName, bool overwriteFiles)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (string.IsNullOrEmpty(destinationDirectoryName)) throw new ArgumentException("Destination directory name cannot be empty.", "destinationDirectoryName");
            Directory.CreateDirectory(destinationDirectoryName);
            var entries = source.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                string destPath = Path.Combine(destinationDirectoryName, entry.FullName);
                if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                {
                    Directory.CreateDirectory(destPath);
                    continue;
                }
                entry.ExtractToFile(destPath, overwriteFiles);
            }
        }

        public static void ExtractToDirectory(this ZipArchive source, string destinationDirectoryName, ZipExtractionOptions extractionOptions)
        {
            if (extractionOptions == null) throw new ArgumentNullException("extractionOptions");
            ExtractToDirectory(source, destinationDirectoryName, extractionOptions.OverwriteFiles);
        }

        public static Task ExtractToDirectoryAsync(this ZipArchive source, string destinationDirectoryName, CancellationToken cancellationToken = default)
            => ExtractToDirectoryAsync(source, destinationDirectoryName, false, cancellationToken);

        public static Task ExtractToDirectoryAsync(this ZipArchive source, string destinationDirectoryName, bool overwriteFiles, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(source, destinationDirectoryName, overwriteFiles);
            }, cancellationToken);
        }

        public static Task ExtractToDirectoryAsync(this ZipArchive source, string destinationDirectoryName, ZipExtractionOptions extractionOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToDirectory(source, destinationDirectoryName, extractionOptions);
            }, cancellationToken);
        }

        public static void ExtractToFile(this ZipArchiveEntry source, string destinationFileName)
            => ExtractToFile(source, destinationFileName, false);

        public static void ExtractToFile(this ZipArchiveEntry source, string destinationFileName, bool overwrite)
        {
            if (source == null) throw new ArgumentNullException("source");
            source.ExtractToFile(destinationFileName, overwrite);
        }

        public static void ExtractToFile(this ZipArchiveEntry source, string destinationFileName, ZipExtractionOptions extractionOptions)
        {
            if (extractionOptions == null) throw new ArgumentNullException("extractionOptions");
            ExtractToFile(source, destinationFileName, extractionOptions.OverwriteFiles);
        }

        public static Task ExtractToFileAsync(this ZipArchiveEntry source, string destinationFileName, CancellationToken cancellationToken = default)
            => ExtractToFileAsync(source, destinationFileName, false, cancellationToken);

        public static Task ExtractToFileAsync(this ZipArchiveEntry source, string destinationFileName, bool overwrite, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToFile(source, destinationFileName, overwrite);
            }, cancellationToken);
        }

        public static Task ExtractToFileAsync(this ZipArchiveEntry source, string destinationFileName, ZipExtractionOptions extractionOptions, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
                return Task.FromCanceled(cancellationToken);
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                ExtractToFile(source, destinationFileName, extractionOptions);
            }, cancellationToken);
        }
    }
}
