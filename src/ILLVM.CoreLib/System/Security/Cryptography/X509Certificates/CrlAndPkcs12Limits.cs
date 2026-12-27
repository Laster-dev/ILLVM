#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace System.Security.Cryptography.X509Certificates
{
    public sealed partial class CertificateRevocationListBuilder
    {
        private readonly Dictionary<string, CrlEntry> _entries;

        private sealed class CrlEntry
        {
            public byte[] SerialNumber { get; }
            public DateTimeOffset RevocationTime { get; }
            public X509RevocationReason? Reason { get; }

            public CrlEntry(byte[] serialNumber, DateTimeOffset revocationTime, X509RevocationReason? reason)
            {
                SerialNumber = serialNumber;
                RevocationTime = revocationTime;
                Reason = reason;
            }
        }

        public CertificateRevocationListBuilder()
        {
            _entries = new Dictionary<string, CrlEntry>();
        }

        public void AddEntry(
            X509Certificate2 certificate,
            DateTimeOffset? revocationTime = null,
            X509RevocationReason? reason = null)
        {
            if (certificate is null)
                throw new ArgumentNullException(nameof(certificate));

            byte[] serial = certificate.GetSerialNumber();
            AddEntry(serial, revocationTime, reason);
        }

        public void AddEntry(
            byte[] serialNumber,
            DateTimeOffset? revocationTime = null,
            X509RevocationReason? reason = null)
        {
            if (serialNumber is null)
                throw new ArgumentNullException(nameof(serialNumber));
            if (serialNumber.Length == 0)
                throw new ArgumentException("Serial number cannot be empty.", nameof(serialNumber));

            DateTimeOffset time = revocationTime ?? DateTimeOffset.UtcNow;
            byte[] copy = new byte[serialNumber.Length];
            Buffer.BlockCopy(serialNumber, 0, copy, 0, serialNumber.Length);

            string key = ComputeSerialKey(copy);
            _entries[key] = new CrlEntry(copy, time, reason);
        }

        public bool RemoveEntry(byte[] serialNumber)
        {
            if (serialNumber is null)
                throw new ArgumentNullException(nameof(serialNumber));
            if (serialNumber.Length == 0)
                return false;

            string key = ComputeSerialKey(serialNumber);
            return _entries.Remove(key);
        }

        public byte[] Build(
            X509Certificate2 issuerCertificate,
            BigInteger crlNumber,
            DateTimeOffset nextUpdate,
            HashAlgorithmName hashAlgorithm,
            X509SignatureGenerator? signatureGenerator = null,
            DateTimeOffset? thisUpdate = null)
        {
            if (issuerCertificate is null)
                throw new ArgumentNullException(nameof(issuerCertificate));

            X500DistinguishedName issuerName = issuerCertificate.SubjectName;
            DateTimeOffset effectiveThisUpdate = thisUpdate ?? DateTimeOffset.UtcNow;

            X509SignatureGenerator? generator = signatureGenerator;
            if (generator is null)
                throw new ArgumentNullException(nameof(signatureGenerator));

            return Build(
                issuerName,
                generator,
                crlNumber,
                effectiveThisUpdate,
                nextUpdate,
                hashAlgorithm,
                null);
        }

        public byte[] Build(
            X500DistinguishedName issuerName,
            X509SignatureGenerator generator,
            BigInteger crlNumber,
            DateTimeOffset thisUpdate,
            DateTimeOffset nextUpdate,
            HashAlgorithmName hashAlgorithm,
            byte[]? authorityKeyIdentifier = null)
        {
            if (issuerName is null)
                throw new ArgumentNullException(nameof(issuerName));
            if (generator is null)
                throw new ArgumentNullException(nameof(generator));
            if (crlNumber < BigInteger.Zero)
                throw new ArgumentOutOfRangeException(nameof(crlNumber));
            if (nextUpdate <= thisUpdate)
                throw new ArgumentException("NextUpdate must be greater than ThisUpdate.", nameof(nextUpdate));
            if (string.IsNullOrEmpty(hashAlgorithm.Name))
                throw new ArgumentException("Hash algorithm name cannot be null or empty.", nameof(hashAlgorithm));

            byte[] issuerDer = issuerName.RawData;
            byte[] algId = EncodeAlgorithmIdentifier(hashAlgorithm);

            byte[] revokedListDer = EncodeRevokedCertificates();
            byte[] crlNumberExt = EncodeCrlNumberExtension(crlNumber);
            byte[] akiExt = authorityKeyIdentifier is not null && authorityKeyIdentifier.Length > 0
                ? EncodeAuthorityKeyIdentifierExtension(authorityKeyIdentifier)
                : Array.Empty<byte>();

            byte[] extensionsDer = EncodeExtensions(crlNumberExt, akiExt);

            List<byte[]> tbsParts = new List<byte[]>();
            tbsParts.Add(EncodeInteger(1)); // v2 CRL
            tbsParts.Add(algId);
            tbsParts.Add(issuerDer);
            tbsParts.Add(EncodeTime(thisUpdate));
            tbsParts.Add(EncodeTime(nextUpdate));
            if (revokedListDer.Length > 0)
                tbsParts.Add(revokedListDer);
            if (extensionsDer.Length > 0)
                tbsParts.Add(EncodeContextExplicit(0, extensionsDer));

            byte[] tbsCertificateList = EncodeSequence(ConcatAll(tbsParts));
            byte[] signatureValue = generator.SignData(tbsCertificateList, hashAlgorithm);
            byte[] signatureBitString = EncodeBitString(signatureValue, 0);

            return EncodeSequence(ConcatAll(new[] { tbsCertificateList, algId, signatureBitString }));
        }

        public static CertificateRevocationListBuilder Load(byte[] crlBytes, out int bytesConsumed)
        {
            if (crlBytes is null)
                throw new ArgumentNullException(nameof(crlBytes));

            return Load(new ReadOnlySpan<byte>(crlBytes), out bytesConsumed);
        }

        public static CertificateRevocationListBuilder Load(ReadOnlySpan<byte> crlBytes, out int bytesConsumed)
        {
            bytesConsumed = 0;
            if (crlBytes.Length < 2)
                throw new CryptographicException("Invalid CRL DER encoding.");

            if (crlBytes[0] != 0x30)
                throw new CryptographicException("Expected SEQUENCE tag for CRL.");

            int seqContentOffset;
            int seqContentLength;
            if (!TryReadLength(crlBytes, 1, out seqContentLength, out seqContentOffset))
                throw new CryptographicException("Invalid CRL length encoding.");

            int totalLength = seqContentOffset + seqContentLength;
            if (totalLength > crlBytes.Length)
                throw new CryptographicException("Truncated CRL data.");

            bytesConsumed = totalLength;
            CertificateRevocationListBuilder builder = new CertificateRevocationListBuilder();

            ReadOnlySpan<byte> seqContent = crlBytes.Slice(seqContentOffset, seqContentLength);
            if (seqContent.Length == 0 || seqContent[0] != 0x30)
                return builder;

            int tbsLen;
            int tbsOffset;
            if (!TryReadLength(seqContent, 1, out tbsLen, out tbsOffset))
                throw new CryptographicException("Invalid TBS CRL length.");

            ReadOnlySpan<byte> tbsContent = seqContent.Slice(tbsOffset, tbsLen);
            int pos = 0;

            // Optional version INTEGER
            if (pos < tbsContent.Length && tbsContent[pos] == 0x02)
            {
                if (!TrySkipTlv(tbsContent, ref pos))
                    throw new CryptographicException("Invalid CRL version element.");
            }

            // signature AlgorithmIdentifier SEQUENCE
            if (pos < tbsContent.Length && tbsContent[pos] == 0x30)
            {
                if (!TrySkipTlv(tbsContent, ref pos))
                    throw new CryptographicException("Invalid CRL signature algorithm.");
            }

            // issuer Name SEQUENCE
            if (pos < tbsContent.Length && tbsContent[pos] == 0x30)
            {
                if (!TrySkipTlv(tbsContent, ref pos))
                    throw new CryptographicException("Invalid CRL issuer.");
            }

            // thisUpdate
            if (pos < tbsContent.Length && (tbsContent[pos] == 0x17 || tbsContent[pos] == 0x18))
            {
                if (!TrySkipTlv(tbsContent, ref pos))
                    throw new CryptographicException("Invalid CRL thisUpdate.");
            }

            // optional nextUpdate
            if (pos < tbsContent.Length && (tbsContent[pos] == 0x17 || tbsContent[pos] == 0x18))
            {
                if (!TrySkipTlv(tbsContent, ref pos))
                    throw new CryptographicException("Invalid CRL nextUpdate.");
            }

            // optional revokedCertificates SEQUENCE
            if (pos < tbsContent.Length && tbsContent[pos] == 0x30)
            {
                int revLen;
                int revOffset;
                if (!TryReadLength(tbsContent, pos + 1, out revLen, out revOffset))
                    throw new CryptographicException("Invalid revokedCertificates length.");

                ReadOnlySpan<byte> revContent = tbsContent.Slice(revOffset, revLen);
                int rPos = 0;
                while (rPos < revContent.Length)
                {
                    if (revContent[rPos] != 0x30)
                        break;

                    int entryLen;
                    int entryOffset;
                    if (!TryReadLength(revContent, rPos + 1, out entryLen, out entryOffset))
                        break;

                    ReadOnlySpan<byte> entry = revContent.Slice(entryOffset, entryLen);
                    int ePos = 0;
                    byte[]? serial = null;
                    DateTimeOffset revTime = DateTimeOffset.UtcNow;
                    X509RevocationReason? reason = null;

                    if (ePos < entry.Length && entry[ePos] == 0x02)
                    {
                        int sLen;
                        int sOffset;
                        if (TryReadLength(entry, ePos + 1, out sLen, out sOffset))
                        {
                            serial = entry.Slice(sOffset, sLen).ToArray();
                            ePos = sOffset + sLen;
                        }
                    }

                    if (ePos < entry.Length && (entry[ePos] == 0x17 || entry[ePos] == 0x18))
                    {
                        int tLen;
                        int tOffset;
                        if (TryReadLength(entry, ePos + 1, out tLen, out tOffset))
                        {
                            revTime = ParseTime(entry.Slice(tOffset, tLen), entry[ePos] == 0x18);
                            ePos = tOffset + tLen;
                        }
                    }

                    if (ePos < entry.Length && entry[ePos] == 0x30)
                    {
                        int exLen;
                        int exOffset;
                        if (TryReadLength(entry, ePos + 1, out exLen, out exOffset))
                        {
                            reason = TryParseReasonCode(entry.Slice(exOffset, exLen));
                        }
                    }

                    if (serial is not null && serial.Length > 0)
                    {
                        builder.AddEntry(serial, revTime, reason);
                    }

                    rPos = entryOffset + entryLen;
                }
            }

            return builder;
        }

        public static CertificateRevocationListBuilder LoadPem(string pemString, out PemFields fields)
        {
            if (pemString is null)
                throw new ArgumentNullException(nameof(pemString));

            return LoadPem(pemString.AsSpan(), out fields);
        }

        public static CertificateRevocationListBuilder LoadPem(ReadOnlySpan<char> pemContents, out PemFields fields)
        {
            const string beginMarker = "-----BEGIN X509 CRL-----";
            const string endMarker = "-----END X509 CRL-----";

            int startIdx = IndexOf(pemContents, beginMarker.AsSpan());
            if (startIdx < 0)
                throw new CryptographicException("PEM CRL begin marker not found.");

            int base64Start = startIdx + beginMarker.Length;
            int endIdx = IndexOf(pemContents.Slice(base64Start), endMarker.AsSpan());
            if (endIdx < 0)
                throw new CryptographicException("PEM CRL end marker not found.");

            int base64Length = endIdx;
            int totalEnd = base64Start + endIdx + endMarker.Length;

            ReadOnlySpan<char> base64Span = pemContents.Slice(base64Start, base64Length);
            char[] cleaned = new char[base64Span.Length];
            int cleanLen = 0;
            for (int i = 0; i < base64Span.Length; i++)
            {
                char c = base64Span[i];
                if (!char.IsWhiteSpace(c))
                    cleaned[cleanLen++] = c;
            }

            byte[] der = Convert.FromBase64CharArray(cleaned, 0, cleanLen);
            fields = PemEncoding.Find(pemContents);

            int consumed;
            return Load(der, out consumed);
        }

        public static X509Extension BuildCrlDistributionPointExtension(
            IEnumerable<string> distributionPoints,
            bool critical = false)
        {
            if (distributionPoints is null)
                throw new ArgumentNullException(nameof(distributionPoints));

            List<byte[]> dpElements = new List<byte[]>();
            foreach (string uri in distributionPoints)
            {
                if (string.IsNullOrEmpty(uri))
                    continue;

                byte[] uriBytes = System.Text.Encoding.ASCII.GetBytes(uri);
                byte[] uniformResourceIdentifier = EncodeTagged(0x86, uriBytes);
                byte[] fullName = EncodeTagged(0xA0, uniformResourceIdentifier);
                byte[] distributionPointName = EncodeTagged(0xA0, fullName);
                dpElements.Add(EncodeSequence(distributionPointName));
            }

            if (dpElements.Count == 0)
                throw new ArgumentException("At least one valid distribution point URI is required.", nameof(distributionPoints));

            byte[] crlDistPointsSeq = EncodeSequence(ConcatAll(dpElements));
            return new X509Extension("2.5.29.31", crlDistPointsSeq, critical);
        }

        private byte[] EncodeRevokedCertificates()
        {
            if (_entries.Count == 0)
                return Array.Empty<byte>();

            List<byte[]> entriesDer = new List<byte[]>();
            foreach (KeyValuePair<string, CrlEntry> kvp in _entries)
            {
                CrlEntry entry = kvp.Value;
                byte[] serialDer = EncodeIntegerFromUnsigned(entry.SerialNumber);
                byte[] timeDer = EncodeTime(entry.RevocationTime);

                List<byte[]> parts = new List<byte[]>();
                parts.Add(serialDer);
                parts.Add(timeDer);

                if (entry.Reason.HasValue)
                {
                    byte[] reasonOid = EncodeOid("2.5.29.21");
                    byte[] reasonEnum = EncodeEnumerated((byte)entry.Reason.Value);
                    byte[] reasonExt = EncodeSequence(ConcatAll(new[] { reasonOid, reasonEnum }));
                    parts.Add(EncodeSequence(reasonExt));
                }

                entriesDer.Add(EncodeSequence(ConcatAll(parts)));
            }

            return EncodeSequence(ConcatAll(entriesDer));
        }

        private static byte[] EncodeCrlNumberExtension(BigInteger crlNumber)
        {
            byte[] oid = EncodeOid("2.5.29.20");
            byte[] value = EncodeInteger(crlNumber);
            return EncodeSequence(ConcatAll(new[] { oid, value }));
        }

        private static byte[] EncodeAuthorityKeyIdentifierExtension(byte[] keyIdentifier)
        {
            byte[] oid = EncodeOid("2.5.29.35");
            byte[] keyIdTag = EncodeTagged(0x80, keyIdentifier);
            byte[] value = EncodeSequence(keyIdTag);
            return EncodeSequence(ConcatAll(new[] { oid, value }));
        }

        private static byte[] EncodeExtensions(byte[] crlNumberExt, byte[] akiExt)
        {
            List<byte[]> list = new List<byte[]>();
            if (crlNumberExt.Length > 0)
                list.Add(crlNumberExt);
            if (akiExt.Length > 0)
                list.Add(akiExt);
            if (list.Count == 0)
                return Array.Empty<byte>();
            return EncodeSequence(ConcatAll(list));
        }

        private static byte[] EncodeAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            string oid = hashAlgorithm.Name switch
            {
                "SHA256" => "1.2.840.113549.1.1.11",
                "SHA384" => "1.2.840.113549.1.1.12",
                "SHA512" => "1.2.840.113549.1.1.13",
                _ => "1.2.840.113549.1.1.11"
            };
            byte[] oidDer = EncodeOid(oid);
            byte[] nullDer = new byte[] { 0x05, 0x00 };
            return EncodeSequence(ConcatAll(new[] { oidDer, nullDer }));
        }

        private static byte[] EncodeTime(DateTimeOffset value)
        {
            DateTimeOffset utc = value.ToUniversalTime();
            int yy = utc.Year % 100;
            string formatted = $"{yy:D2}{utc.Month:D2}{utc.Day:D2}{utc.Hour:D2}{utc.Minute:D2}{utc.Second:D2}Z";
            byte[] bytes = System.Text.Encoding.ASCII.GetBytes(formatted);
            return EncodeTagged(0x17, bytes);
        }

        private static DateTimeOffset ParseTime(ReadOnlySpan<byte> data, bool isGeneralized)
        {
            string s = System.Text.Encoding.ASCII.GetString(data.ToArray()).TrimEnd('Z');
            if (isGeneralized && s.Length >= 14)
            {
                int year = int.Parse(s.Substring(0, 4));
                int month = int.Parse(s.Substring(4, 2));
                int day = int.Parse(s.Substring(6, 2));
                int hour = int.Parse(s.Substring(8, 2));
                int minute = int.Parse(s.Substring(10, 2));
                int second = int.Parse(s.Substring(12, 2));
                return new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
            }
            if (s.Length >= 12)
            {
                int yy = int.Parse(s.Substring(0, 2));
                int year = yy >= 50 ? 1900 + yy : 2000 + yy;
                int month = int.Parse(s.Substring(2, 2));
                int day = int.Parse(s.Substring(4, 2));
                int hour = int.Parse(s.Substring(6, 2));
                int minute = int.Parse(s.Substring(8, 2));
                int second = int.Parse(s.Substring(10, 2));
                return new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
            }
            return DateTimeOffset.UtcNow;
        }

        private static X509RevocationReason? TryParseReasonCode(ReadOnlySpan<byte> extsContent)
        {
            int pos = 0;
            while (pos < extsContent.Length)
            {
                if (extsContent[pos] != 0x30)
                    break;

                int extLen;
                int extOffset;
                if (!TryReadLength(extsContent, pos + 1, out extLen, out extOffset))
                    break;

                ReadOnlySpan<byte> ext = extsContent.Slice(extOffset, extLen);
                if (ext.Length >= 3 && ext[0] == 0x06)
                {
                    int oidLen;
                    int oidOffset;
                    if (TryReadLength(ext, 1, out oidLen, out oidOffset))
                    {
                        ReadOnlySpan<byte> oidBytes = ext.Slice(oidOffset, oidLen);
                        // 2.5.29.21 => 55 1D 15
                        if (oidBytes.Length == 3 && oidBytes[0] == 0x55 && oidBytes[1] == 0x1D && oidBytes[2] == 0x15)
                        {
                            int vPos = oidOffset + oidLen;
                            if (vPos < ext.Length && ext[vPos] == 0x04)
                            {
                                int octLen;
                                int octOffset;
                                if (TryReadLength(ext, vPos + 1, out octLen, out octOffset))
                                {
                                    ReadOnlySpan<byte> oct = ext.Slice(octOffset, octLen);
                                    if (oct.Length >= 3 && oct[0] == 0x0A && oct[1] == 0x01)
                                        return (X509RevocationReason)oct[2];
                                }
                            }
                        }
                    }
                }
                pos = extOffset + extLen;
            }
            return null;
        }

        private static byte[] EncodeInteger(BigInteger value)
        {
            byte[] raw = value.ToByteArray();
            return EncodeTagged(0x02, raw);
        }

        private static byte[] EncodeIntegerFromUnsigned(byte[] unsignedBytes)
        {
            if (unsignedBytes.Length == 0)
                return EncodeTagged(0x02, new byte[] { 0 });

            if ((unsignedBytes[0] & 0x80) != 0)
            {
                byte[] padded = new byte[unsignedBytes.Length + 1];
                Buffer.BlockCopy(unsignedBytes, 0, padded, 1, unsignedBytes.Length);
                return EncodeTagged(0x02, padded);
            }
            return EncodeTagged(0x02, unsignedBytes);
        }

        private static byte[] EncodeEnumerated(byte value)
        {
            return EncodeTagged(0x0A, new byte[] { value });
        }

        private static byte[] EncodeBitString(byte[] data, byte unusedBits)
        {
            byte[] payload = new byte[data.Length + 1];
            payload[0] = unusedBits;
            Buffer.BlockCopy(data, 0, payload, 1, data.Length);
            return EncodeTagged(0x03, payload);
        }

        private static byte[] EncodeSequence(byte[] content)
        {
            return EncodeTagged(0x30, content);
        }

        private static byte[] EncodeContextExplicit(int tagNumber, byte[] content)
        {
            return EncodeTagged((byte)(0xA0 | (tagNumber & 0x1F)), content);
        }

        private static byte[] EncodeOid(string dottedOid)
        {
            string[] parts = dottedOid.Split('.');
            if (parts.Length < 2)
                throw new ArgumentException("Invalid OID.", nameof(dottedOid));

            int first = int.Parse(parts[0]) * 40 + int.Parse(parts[1]);
            List<byte> encoded = new List<byte>();
            encoded.Add(EncodeBase128((uint)first));

            for (int i = 2; i < parts.Length; i++)
            {
                uint arc = uint.Parse(parts[i]);
                byte[] arcBytes = EncodeBase128Multi(arc);
                for (int j = 0; j < arcBytes.Length; j++)
                    encoded.Add(arcBytes[j]);
            }

            return EncodeTagged(0x06, encoded.ToArray());
        }

        private static byte EncodeBase128(uint v) => (byte)(v & 0x7F);

        private static byte[] EncodeBase128Multi(uint v)
        {
            if (v < 0x80)
                return new byte[] { (byte)v };

            List<byte> tmp = new List<byte>();
            tmp.Add((byte)(v & 0x7F));
            v >>= 7;
            while (v > 0)
            {
                tmp.Add((byte)(0x80 | (v & 0x7F)));
                v >>= 7;
            }
            tmp.Reverse();
            return tmp.ToArray();
        }

        private static byte[] EncodeTagged(byte tag, byte[] content)
        {
            byte[] lenBytes = EncodeLength(content.Length);
            byte[] result = new byte[1 + lenBytes.Length + content.Length];
            result[0] = tag;
            Buffer.BlockCopy(lenBytes, 0, result, 1, lenBytes.Length);
            Buffer.BlockCopy(content, 0, result, 1 + lenBytes.Length, content.Length);
            return result;
        }

        private static byte[] EncodeLength(int length)
        {
            if (length < 0x80)
                return new byte[] { (byte)length };

            List<byte> bytes = new List<byte>();
            int temp = length;
            while (temp > 0)
            {
                bytes.Add((byte)(temp & 0xFF));
                temp >>= 8;
            }
            bytes.Reverse();

            byte[] result = new byte[1 + bytes.Count];
            result[0] = (byte)(0x80 | bytes.Count);
            for (int i = 0; i < bytes.Count; i++)
                result[1 + i] = bytes[i];
            return result;
        }

        private static bool TryReadLength(ReadOnlySpan<byte> data, int offset, out int length, out int contentOffset)
        {
            length = 0;
            contentOffset = offset;
            if (offset >= data.Length)
                return false;

            byte first = data[offset];
            if ((first & 0x80) == 0)
            {
                length = first;
                contentOffset = offset + 1;
                return contentOffset + length <= data.Length;
            }

            int numOctets = first & 0x7F;
            if (numOctets == 0 || numOctets > 4 || offset + 1 + numOctets > data.Length)
                return false;

            int val = 0;
            for (int i = 0; i < numOctets; i++)
            {
                val = (val << 8) | data[offset + 1 + i];
            }
            length = val;
            contentOffset = offset + 1 + numOctets;
            return contentOffset + length <= data.Length;
        }

        private static bool TrySkipTlv(ReadOnlySpan<byte> data, ref int pos)
        {
            if (pos >= data.Length)
                return false;
            int len;
            int contentOffset;
            if (!TryReadLength(data, pos + 1, out len, out contentOffset))
                return false;
            pos = contentOffset + len;
            return true;
        }

        private static byte[] ConcatAll(IList<byte[]> parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Count; i++)
                total += parts[i].Length;

            byte[] result = new byte[total];
            int offset = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                byte[] p = parts[i];
                Buffer.BlockCopy(p, 0, result, offset, p.Length);
                offset += p.Length;
            }
            return result;
        }

        private static string ComputeSerialKey(byte[] serial)
        {
            char[] hex = new char[serial.Length * 2];
            const string digits = "0123456789ABCDEF";
            for (int i = 0; i < serial.Length; i++)
            {
                byte b = serial[i];
                hex[i * 2] = digits[b >> 4];
                hex[i * 2 + 1] = digits[b & 0x0F];
            }
            return new string(hex);
        }

        private static int IndexOf(ReadOnlySpan<char> haystack, ReadOnlySpan<char> needle)
        {
            if (needle.Length == 0)
                return 0;
            if (needle.Length > haystack.Length)
                return -1;

            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                    return i;
            }
            return -1;
        }
    }

    public sealed partial class Pkcs12LoaderLimits
    {
        private static readonly Pkcs12LoaderLimits s_defaults = CreateDefaults();
        private static readonly Pkcs12LoaderLimits s_dangerousNoLimits = CreateDangerousNoLimits();

        private bool _ignorePrivateKeys;
        private bool _ignoreEncryptedAuthSafes;
        private int? _macIterationLimit;
        private int? _individualKdfIterationLimit;
        private int? _totalKdfIterationLimit;
        private int? _maxCertificates;
        private int? _maxKeys;
        private bool _allowDuplicateAttributes;
        private bool _allowDuplicateProperties;
        private bool _preserveUnknownAttributes;
        private bool _preserveCertificateAlias;
        private bool _preserveKeyName;
        private bool _preserveStorageProvider;
        private bool _preserveUnknownCertificateAttributes;
        private bool _isReadOnly;

        public Pkcs12LoaderLimits()
        {
            _macIterationLimit = 1_000_000;
            _individualKdfIterationLimit = 1_000_000;
            _totalKdfIterationLimit = 2_000_000;
            _maxCertificates = 10_000;
            _maxKeys = 10_000;
            _preserveCertificateAlias = true;
            _preserveKeyName = true;
        }

        public static Pkcs12LoaderLimits Defaults => s_defaults;

        public static Pkcs12LoaderLimits DangerousNoLimits => s_dangerousNoLimits;

        public bool IgnorePrivateKeys
        {
            get => _ignorePrivateKeys;
            set
            {
                ThrowIfReadOnly();
                _ignorePrivateKeys = value;
            }
        }

        public bool IgnoreEncryptedAuthSafes
        {
            get => _ignoreEncryptedAuthSafes;
            set
            {
                ThrowIfReadOnly();
                _ignoreEncryptedAuthSafes = value;
            }
        }

        public int? MacIterationLimit
        {
            get => _macIterationLimit;
            set
            {
                ThrowIfReadOnly();
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _macIterationLimit = value;
            }
        }

        public int? IndividualKdfIterationLimit
        {
            get => _individualKdfIterationLimit;
            set
            {
                ThrowIfReadOnly();
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _individualKdfIterationLimit = value;
            }
        }

        public int? TotalKdfIterationLimit
        {
            get => _totalKdfIterationLimit;
            set
            {
                ThrowIfReadOnly();
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _totalKdfIterationLimit = value;
            }
        }

        public int? MaxCertificates
        {
            get => _maxCertificates;
            set
            {
                ThrowIfReadOnly();
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _maxCertificates = value;
            }
        }

        public int? MaxKeys
        {
            get => _maxKeys;
            set
            {
                ThrowIfReadOnly();
                if (value < 0)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _maxKeys = value;
            }
        }

        public bool AllowDuplicateAttributes
        {
            get => _allowDuplicateAttributes;
            set
            {
                ThrowIfReadOnly();
                _allowDuplicateAttributes = value;
            }
        }

        public bool AllowDuplicateProperties
        {
            get => _allowDuplicateProperties;
            set
            {
                ThrowIfReadOnly();
                _allowDuplicateProperties = value;
            }
        }

        public bool PreserveUnknownAttributes
        {
            get => _preserveUnknownAttributes;
            set
            {
                ThrowIfReadOnly();
                _preserveUnknownAttributes = value;
            }
        }

        public bool PreserveCertificateAlias
        {
            get => _preserveCertificateAlias;
            set
            {
                ThrowIfReadOnly();
                _preserveCertificateAlias = value;
            }
        }

        public bool PreserveKeyName
        {
            get => _preserveKeyName;
            set
            {
                ThrowIfReadOnly();
                _preserveKeyName = value;
            }
        }

        public bool PreserveStorageProvider
        {
            get => _preserveStorageProvider;
            set
            {
                ThrowIfReadOnly();
                _preserveStorageProvider = value;
            }
        }

        public bool PreserveUnknownCertificateAttributes
        {
            get => _preserveUnknownCertificateAttributes;
            set
            {
                ThrowIfReadOnly();
                _preserveUnknownCertificateAttributes = value;
            }
        }

        public bool IsReadOnly => _isReadOnly;

        public void MakeReadOnly()
        {
            _isReadOnly = true;
        }

        private void ThrowIfReadOnly()
        {
            if (_isReadOnly)
                throw new InvalidOperationException("The Pkcs12LoaderLimits instance is read-only.");
        }

        private static Pkcs12LoaderLimits CreateDefaults()
        {
            Pkcs12LoaderLimits limits = new Pkcs12LoaderLimits();
            limits.MakeReadOnly();
            return limits;
        }

        private static Pkcs12LoaderLimits CreateDangerousNoLimits()
        {
            Pkcs12LoaderLimits limits = new Pkcs12LoaderLimits
            {
                _ignorePrivateKeys = false,
                _ignoreEncryptedAuthSafes = false,
                _macIterationLimit = null,
                _individualKdfIterationLimit = null,
                _totalKdfIterationLimit = null,
                _maxCertificates = null,
                _maxKeys = null,
                _allowDuplicateAttributes = true,
                _allowDuplicateProperties = true,
                _preserveUnknownAttributes = true,
                _preserveCertificateAlias = true,
                _preserveKeyName = true,
                _preserveStorageProvider = true,
                _preserveUnknownCertificateAttributes = true
            };
            limits.MakeReadOnly();
            return limits;
        }
    }
}