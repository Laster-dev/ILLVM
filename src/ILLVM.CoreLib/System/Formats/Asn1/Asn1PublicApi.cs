#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace System.Formats.Asn1
{
    public enum TagClass : byte
    {
        Universal = 0,
        Application = 0b0100_0000,
        ContextSpecific = 0b1000_0000,
        Private = 0b1100_0000
    }

    public enum AsnEncodingRules
    {
        BER = 0,
        CER = 1,
        DER = 2
    }

    public class AsnContentException : Exception
    {
        public AsnContentException() : base("The encoded value is not valid under the selected encoding, but it may be valid under the BER or DER encoding.") { }
        public AsnContentException(string? message) : base(message) { }
        public AsnContentException(string? message, Exception? inner) : base(message, inner) { }
    }

    public readonly struct Asn1Tag : IEquatable<Asn1Tag>
    {
        public static readonly Asn1Tag EndOfContents = new Asn1Tag(UniversalTagNumber.EndOfContents);
        public static readonly Asn1Tag Boolean = new Asn1Tag(UniversalTagNumber.Boolean);
        public static readonly Asn1Tag Integer = new Asn1Tag(UniversalTagNumber.Integer);
        public static readonly Asn1Tag PrimitiveBitString = new Asn1Tag(UniversalTagNumber.BitString, false);
        public static readonly Asn1Tag ConstructedBitString = new Asn1Tag(UniversalTagNumber.BitString, true);
        public static readonly Asn1Tag PrimitiveOctetString = new Asn1Tag(UniversalTagNumber.OctetString, false);
        public static readonly Asn1Tag ConstructedOctetString = new Asn1Tag(UniversalTagNumber.OctetString, true);
        public static readonly Asn1Tag Null = new Asn1Tag(UniversalTagNumber.Null);
        public static readonly Asn1Tag ObjectIdentifier = new Asn1Tag(UniversalTagNumber.ObjectIdentifier);
        public static readonly Asn1Tag Enumerated = new Asn1Tag(UniversalTagNumber.Enumerated);
        public static readonly Asn1Tag Sequence = new Asn1Tag(UniversalTagNumber.Sequence, true);
        public static readonly Asn1Tag SetOf = new Asn1Tag(UniversalTagNumber.SetOf, true);
        public static readonly Asn1Tag UtcTime = new Asn1Tag(UniversalTagNumber.UtcTime);
        public static readonly Asn1Tag GeneralizedTime = new Asn1Tag(UniversalTagNumber.GeneralizedTime);

        public TagClass TagClass { get; }
        public bool IsConstructed { get; }
        public int TagValue { get; }

        public Asn1Tag(UniversalTagNumber universalTagNumber, bool isConstructed = false)
            : this(TagClass.Universal, (int)universalTagNumber, isConstructed)
        {
        }

        public Asn1Tag(TagClass tagClass, int tagValue, bool isConstructed = false)
        {
            if (tagValue < 0) throw new ArgumentOutOfRangeException(nameof(tagValue));
            TagClass = tagClass;
            TagValue = tagValue;
            IsConstructed = isConstructed;
        }

        public Asn1Tag AsConstructed() => new Asn1Tag(TagClass, TagValue, true);
        public Asn1Tag AsPrimitive() => new Asn1Tag(TagClass, TagValue, false);

        public bool HasSameClassAndValue(Asn1Tag other) => TagClass == other.TagClass && TagValue == other.TagValue;

        public int CalculateEncodedSize()
        {
            if (TagValue < 31) return 1;
            int size = 1;
            int rem = TagValue;
            do { size++; rem >>= 7; } while (rem > 0);
            return size;
        }

        public int Encode(Span<byte> destination)
        {
            if (!TryEncode(destination, out int written))
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));
            return written;
        }

        public bool TryEncode(Span<byte> destination, out int bytesWritten)
        {
            int needed = CalculateEncodedSize();
            if (destination.Length < needed) { bytesWritten = 0; return false; }
            byte first = (byte)((byte)TagClass | (IsConstructed ? 0x20 : 0x00));
            if (TagValue < 31)
            {
                destination[0] = (byte)(first | TagValue);
                bytesWritten = 1;
                return true;
            }
            destination[0] = (byte)(first | 0x1F);
            int rem = TagValue;
            for (int i = needed - 1; i >= 1; i--)
            {
                byte b = (byte)(rem & 0x7F);
                if (i < needed - 1) b |= 0x80;
                destination[i] = b;
                rem >>= 7;
            }
            bytesWritten = needed;
            return true;
        }

        public static Asn1Tag Decode(ReadOnlySpan<byte> source, out int bytesConsumed)
        {
            if (!TryDecode(source, out Asn1Tag tag, out bytesConsumed))
                throw new AsnContentException("The provided data is tagged with an invalid ASN.1 tag.");
            return tag;
        }

        public static bool TryDecode(ReadOnlySpan<byte> source, out Asn1Tag tag, out int bytesConsumed)
        {
            tag = default;
            bytesConsumed = 0;
            if (source.Length == 0) return false;
            byte first = source[0];
            TagClass cls = (TagClass)(first & 0xC0);
            bool constructed = (first & 0x20) != 0;
            int low = first & 0x1F;
            if (low < 31)
            {
                tag = new Asn1Tag(cls, low, constructed);
                bytesConsumed = 1;
                return true;
            }
            int val = 0;
            int idx = 1;
            while (idx < source.Length)
            {
                byte b = source[idx++];
                val = (val << 7) | (b & 0x7F);
                if ((b & 0x80) == 0)
                {
                    tag = new Asn1Tag(cls, val, constructed);
                    bytesConsumed = idx;
                    return true;
                }
            }
            return false;
        }

        public bool Equals(Asn1Tag other) => TagClass == other.TagClass && IsConstructed == other.IsConstructed && TagValue == other.TagValue;
        public override bool Equals(object? obj) => obj is Asn1Tag other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)TagClass, IsConstructed, TagValue);
        public static bool operator ==(Asn1Tag left, Asn1Tag right) => left.Equals(right);
        public static bool operator !=(Asn1Tag left, Asn1Tag right) => !left.Equals(right);
        public override string ToString() => $"{TagClass}({TagValue},{(IsConstructed ? "C" : "P")})";
    }

    public struct AsnReaderOptions
    {
        public int UtcTimeTwoDigitYearMax { get; set; }
        public bool SkipSetSortOrderVerification { get; set; }
    }

    public sealed class AsnReader
    {
        private ReadOnlyMemory<byte> _data;
        private readonly AsnReaderOptions _options;

        public AsnEncodingRules RuleSet { get; }
        public bool HasData => !_data.IsEmpty;

        public AsnReader(ReadOnlyMemory<byte> data, AsnEncodingRules ruleSet, AsnReaderOptions options = default)
        {
            _data = data;
            RuleSet = ruleSet;
            _options = options;
        }

        public void ThrowIfNotEmpty()
        {
            if (HasData) throw new AsnContentException("The last expected value has been read, but the reader still has pending data.");
        }

        public Asn1Tag PeekTag()
        {
            if (!HasData) throw new AsnContentException("No data remaining in ASN.1 reader.");
            return Asn1Tag.Decode(_data.Span, out _);
        }

        public ReadOnlyMemory<byte> PeekEncodedValue()
        {
            ReadHeader(out _, out int headerLen, out int contentLen);
            return _data.Slice(0, headerLen + contentLen);
        }

        public ReadOnlyMemory<byte> PeekContentBytes()
        {
            ReadHeader(out _, out int headerLen, out int contentLen);
            return _data.Slice(headerLen, contentLen);
        }

        public ReadOnlyMemory<byte> ReadEncodedValue()
        {
            ReadHeader(out _, out int headerLen, out int contentLen);
            int total = headerLen + contentLen;
            var res = _data.Slice(0, total);
            _data = _data.Slice(total);
            return res;
        }

        public bool ReadBoolean(Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.Boolean);
            if (content.Length != 1) throw new AsnContentException("Invalid ASN.1 BOOLEAN length.");
            byte b = content.Span[0];
            if (RuleSet == AsnEncodingRules.DER && b != 0x00 && b != 0xFF)
                throw new AsnContentException("DER BOOLEAN must be 0x00 or 0xFF.");
            return b != 0;
        }

        public void ReadNull(Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.Null);
            if (content.Length != 0) throw new AsnContentException("ASN.1 NULL must have zero length.");
        }

        public bool TryReadInt32(out int value, Asn1Tag? expectedTag = null)
        {
            if (!TryReadInt64(out long v64, expectedTag) || v64 < int.MinValue || v64 > int.MaxValue)
            {
                value = 0;
                return false;
            }
            value = (int)v64;
            return true;
        }

        public bool TryReadInt64(out long value, Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.Integer);
            var span = content.Span;
            if (span.Length == 0 || span.Length > 8) { value = 0; return false; }
            long acc = (span[0] & 0x80) != 0 ? -1L : 0L;
            for (int i = 0; i < span.Length; i++) acc = (acc << 8) | span[i];
            value = acc;
            return true;
        }

        public BigInteger ReadInteger(Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.Integer);
            var span = content.Span;
            if (span.Length == 0) throw new AsnContentException("Invalid empty ASN.1 INTEGER.");
            byte[] le = new byte[span.Length];
            for (int i = 0; i < span.Length; i++) le[i] = span[span.Length - 1 - i];
            return new BigInteger(le);
        }

        public ReadOnlyMemory<byte> ReadIntegerBytes(Asn1Tag? expectedTag = null)
            => ReadExpectedPrimitive(expectedTag ?? Asn1Tag.Integer);

        public byte[] ReadOctetString(Asn1Tag? expectedTag = null)
            => ReadExpectedPrimitive(expectedTag ?? Asn1Tag.PrimitiveOctetString).ToArray();

        public byte[] ReadBitString(out int unusedBitCount, Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.PrimitiveBitString);
            if (content.Length < 1) throw new AsnContentException("Invalid ASN.1 BIT STRING.");
            unusedBitCount = content.Span[0];
            if (unusedBitCount > 7) throw new AsnContentException("Invalid BIT STRING unused bit count.");
            return content.Slice(1).ToArray();
        }

        public string ReadObjectIdentifier(Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? Asn1Tag.ObjectIdentifier);
            var span = content.Span;
            if (span.Length == 0) throw new AsnContentException("Invalid empty ASN.1 OID.");
            var sb = new StringBuilder();
            byte first = span[0];
            int a = first / 40;
            if (a > 2) a = 2;
            int b = first - a * 40;
            sb.Append(a).Append('.').Append(b);
            int idx = 1;
            while (idx < span.Length)
            {
                ulong sub = 0;
                while (idx < span.Length)
                {
                    byte cur = span[idx++];
                    sub = (sub << 7) | (ulong)(uint)(cur & 0x7F);
                    if ((cur & 0x80) == 0) break;
                }
                sb.Append('.').Append(sub);
            }
            return sb.ToString();
        }

        public string ReadCharacterString(UniversalTagNumber encodingType, Asn1Tag? expectedTag = null)
        {
            var content = ReadExpectedPrimitive(expectedTag ?? new Asn1Tag(encodingType));
            return encodingType == UniversalTagNumber.BMPString
                ? Encoding.BigEndianUnicode.GetString(content.ToArray())
                : Encoding.UTF8.GetString(content.ToArray());
        }

        public AsnReader ReadSequence(Asn1Tag? expectedTag = null)
            => ReadConstructed(expectedTag ?? Asn1Tag.Sequence);

        public AsnReader ReadSetOf(Asn1Tag? expectedTag = null)
            => ReadConstructed(expectedTag ?? Asn1Tag.SetOf);

        private AsnReader ReadConstructed(Asn1Tag expected)
        {
            ReadHeader(out Asn1Tag tag, out int headerLen, out int contentLen);
            if (!tag.HasSameClassAndValue(expected) || !tag.IsConstructed)
                throw new AsnContentException($"Expected constructed tag {expected}, got {tag}.");
            var inner = _data.Slice(headerLen, contentLen);
            _data = _data.Slice(headerLen + contentLen);
            return new AsnReader(inner, RuleSet, _options);
        }

        private ReadOnlyMemory<byte> ReadExpectedPrimitive(Asn1Tag expected)
        {
            ReadHeader(out Asn1Tag tag, out int headerLen, out int contentLen);
            if (!tag.HasSameClassAndValue(expected))
                throw new AsnContentException($"Expected tag {expected}, got {tag}.");
            var inner = _data.Slice(headerLen, contentLen);
            _data = _data.Slice(headerLen + contentLen);
            return inner;
        }

        private void ReadHeader(out Asn1Tag tag, out int headerLen, out int contentLen)
        {
            var span = _data.Span;
            tag = Asn1Tag.Decode(span, out int tagLen);
            if (tagLen >= span.Length) throw new AsnContentException("Truncated ASN.1 length.");
            byte lenByte = span[tagLen];
            if ((lenByte & 0x80) == 0)
            {
                headerLen = tagLen + 1;
                contentLen = lenByte;
            }
            else
            {
                int numOctets = lenByte & 0x7F;
                if (numOctets == 0 || numOctets > 4 || tagLen + 1 + numOctets > span.Length)
                    throw new AsnContentException("Unsupported or truncated ASN.1 length.");
                int len = 0;
                for (int i = 0; i < numOctets; i++) len = (len << 8) | (int)(uint)span[tagLen + 1 + i];
                headerLen = tagLen + 1 + numOctets;
                contentLen = len;
            }
            if (headerLen + contentLen > span.Length)
                throw new AsnContentException("ASN.1 content length exceeds available data.");
        }
    }

    public sealed class AsnWriter
    {
        private readonly Stack<(Asn1Tag Tag, MemoryStream Buffer)> _frames = new Stack<(Asn1Tag, MemoryStream)>();
        private MemoryStream _root = new MemoryStream(128);

        public AsnEncodingRules RuleSet { get; }

        public AsnWriter(AsnEncodingRules ruleSet)
        {
            RuleSet = ruleSet;
        }

        private MemoryStream CurrentStream => _frames.Count > 0 ? _frames.Peek().Buffer : _root;

        public void Reset()
        {
            while (_frames.Count > 0) _frames.Pop().Buffer.Dispose();
            _root.SetLength(0);
        }

        public int GetEncodedLength()
        {
            if (_frames.Count > 0) throw new InvalidOperationException("Cannot encode while constructed scopes are still open.");
            return (int)_root.Length;
        }

        public byte[] Encode()
        {
            if (_frames.Count > 0) throw new InvalidOperationException("Cannot encode while constructed scopes are still open.");
            return _root.ToArray();
        }

        public int Encode(Span<byte> destination)
        {
            byte[] data = Encode();
            if (destination.Length < data.Length) throw new ArgumentException("Destination is too small.", nameof(destination));
            data.AsSpan().CopyTo(destination);
            return data.Length;
        }

        public bool TryEncode(Span<byte> destination, out int bytesWritten)
        {
            byte[] data = Encode();
            if (destination.Length < data.Length) { bytesWritten = 0; return false; }
            data.AsSpan().CopyTo(destination);
            bytesWritten = data.Length;
            return true;
        }

        public void WriteEncodedValue(ReadOnlySpan<byte> value)
        {
            CurrentStream.Write(value.ToArray(), 0, value.Length);
        }

        public void WriteBoolean(bool value, Asn1Tag? tag = null)
        {
            WriteTlv(tag ?? Asn1Tag.Boolean, new byte[] { value ? (byte)0xFF : (byte)0x00 });
        }

        public void WriteNull(Asn1Tag? tag = null)
        {
            WriteTlv(tag ?? Asn1Tag.Null, Array.Empty<byte>());
        }

        public void WriteInteger(long value, Asn1Tag? tag = null)
        {
            byte[] tmp = new byte[8];
            ulong u = unchecked((ulong)value);
            for (int i = 7; i >= 0; i--) { tmp[i] = (byte)(u & 0xFF); u >>= 8; }
            int start = 0;
            while (start < 7)
            {
                if (tmp[start] == 0x00 && (tmp[start + 1] & 0x80) == 0) start++;
                else if (tmp[start] == 0xFF && (tmp[start + 1] & 0x80) != 0) start++;
                else break;
            }
            byte[] minimal = new byte[8 - start];
            Array.Copy(tmp, start, minimal, 0, minimal.Length);
            WriteTlv(tag ?? Asn1Tag.Integer, minimal);
        }

        public void WriteInteger(BigInteger value, Asn1Tag? tag = null)
        {
            byte[] le = value.ToByteArray();
            Array.Reverse(le);
            WriteTlv(tag ?? Asn1Tag.Integer, le);
        }

        public void WriteOctetString(ReadOnlySpan<byte> value, Asn1Tag? tag = null)
        {
            WriteTlv(tag ?? Asn1Tag.PrimitiveOctetString, value.ToArray());
        }

        public void WriteBitString(ReadOnlySpan<byte> value, int unusedBitCount = 0, Asn1Tag? tag = null)
        {
            if (unusedBitCount < 0 || unusedBitCount > 7) throw new ArgumentOutOfRangeException(nameof(unusedBitCount));
            byte[] payload = new byte[value.Length + 1];
            payload[0] = (byte)unusedBitCount;
            for (int i = 0; i < value.Length; i++) payload[i + 1] = value[i];
            WriteTlv(tag ?? Asn1Tag.PrimitiveBitString, payload);
        }

        public void WriteObjectIdentifier(string oidValue, Asn1Tag? tag = null)
        {
            if (string.IsNullOrEmpty(oidValue)) throw new ArgumentNullException(nameof(oidValue));
            string[] parts = oidValue.Split('.');
            if (parts.Length < 2) throw new ArgumentException("Invalid OID.", nameof(oidValue));
            int a = int.Parse(parts[0]);
            int b = int.Parse(parts[1]);
            using var ms = new MemoryStream(16);
            ms.WriteByte((byte)(a * 40 + b));
            for (int i = 2; i < parts.Length; i++)
            {
                ulong v = ulong.Parse(parts[i]);
                var enc = new List<byte>();
                enc.Add((byte)(v & 0x7F));
                v >>= 7;
                while (v > 0) { enc.Add((byte)((v & 0x7F) | 0x80)); v >>= 7; }
                for (int j = enc.Count - 1; j >= 0; j--) ms.WriteByte(enc[j]);
            }
            WriteTlv(tag ?? Asn1Tag.ObjectIdentifier, ms.ToArray());
        }

        public void WriteCharacterString(UniversalTagNumber encodingType, string value, Asn1Tag? tag = null)
        {
            byte[] bytes = encodingType == UniversalTagNumber.BMPString
                ? Encoding.BigEndianUnicode.GetBytes(value)
                : Encoding.UTF8.GetBytes(value);
            WriteTlv(tag ?? new Asn1Tag(encodingType), bytes);
        }

        public Scope PushSequence(Asn1Tag? tag = null) => PushConstructed(tag ?? Asn1Tag.Sequence);
        public Scope PushSetOf(Asn1Tag? tag = null) => PushConstructed(tag ?? Asn1Tag.SetOf);

        public void PopSequence(Asn1Tag? tag = null) => PopConstructed(tag ?? Asn1Tag.Sequence);
        public void PopSetOf(Asn1Tag? tag = null) => PopConstructed(tag ?? Asn1Tag.SetOf);

        private Scope PushConstructed(Asn1Tag tag)
        {
            Asn1Tag cTag = tag.AsConstructed();
            _frames.Push((cTag, new MemoryStream(64)));
            return new Scope(this, cTag);
        }

        private void PopConstructed(Asn1Tag expectedTag)
        {
            if (_frames.Count == 0) throw new InvalidOperationException("No open ASN.1 constructed scope to pop.");
            var (tag, buf) = _frames.Pop();
            byte[] content = buf.ToArray();
            buf.Dispose();
            WriteTlv(tag, content);
        }

        private void WriteTlv(Asn1Tag tag, byte[] content)
        {
            var s = CurrentStream;
            Span<byte> tagBuf = stackalloc byte[8];
            int tLen = tag.Encode(tagBuf);
            for (int i = 0; i < tLen; i++) s.WriteByte(tagBuf[i]);

            int len = content.Length;
            if (len < 0x80)
            {
                s.WriteByte((byte)len);
            }
            else if (len <= 0xFF)
            {
                s.WriteByte(0x81);
                s.WriteByte((byte)len);
            }
            else if (len <= 0xFFFF)
            {
                s.WriteByte(0x82);
                s.WriteByte((byte)(len >> 8));
                s.WriteByte((byte)len);
            }
            else
            {
                s.WriteByte(0x84);
                s.WriteByte((byte)(len >> 24));
                s.WriteByte((byte)(len >> 16));
                s.WriteByte((byte)(len >> 8));
                s.WriteByte((byte)len);
            }
            if (len > 0) s.Write(content, 0, len);
        }

        public readonly struct Scope : IDisposable
        {
            private readonly AsnWriter? _writer;
            private readonly Asn1Tag _tag;

            internal Scope(AsnWriter writer, Asn1Tag tag)
            {
                _writer = writer;
                _tag = tag;
            }

            public void Dispose()
            {
                _writer?.PopConstructed(_tag);
            }
        }
    }
}
