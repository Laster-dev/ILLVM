using System.Collections.Generic;
using System.Text;

namespace System.Security.Cryptography
{
    internal static class Asn1Helper
    {
        public const byte TagBoolean = 0x01;
        public const byte TagInteger = 0x02;
        public const byte TagBitString = 0x03;
        public const byte TagOctetString = 0x04;
        public const byte TagNull = 0x05;
        public const byte TagOid = 0x06;
        public const byte TagUtf8String = 0x0C;
        public const byte TagPrintableString = 0x13;
        public const byte TagIa5String = 0x16;
        public const byte TagUtcTime = 0x17;
        public const byte TagGeneralizedTime = 0x18;
        public const byte TagSequence = 0x30;
        public const byte TagSet = 0x31;

        public const string OidRsaEncryption = "1.2.840.113549.1.1.1";
        public const string OidEcPublicKey = "1.2.840.10045.2.1";
        public const string OidNistP256 = "1.2.840.10045.3.1.7";
        public const string OidNistP384 = "1.3.132.0.34";
        public const string OidNistP521 = "1.3.132.0.35";

        public static void WriteLength(List<byte> buf, int len)
        {
            if (len < 0x80)
            {
                buf.Add((byte)len);
            }
            else if (len <= 0xFF)
            {
                buf.Add(0x81);
                buf.Add((byte)len);
            }
            else if (len <= 0xFFFF)
            {
                buf.Add(0x82);
                buf.Add((byte)(len >> 8));
                buf.Add((byte)len);
            }
            else
            {
                buf.Add(0x83);
                buf.Add((byte)(len >> 16));
                buf.Add((byte)(len >> 8));
                buf.Add((byte)len);
            }
        }

        public static byte[] EncodeTlv(byte tag, ReadOnlySpan<byte> content)
        {
            var buf = new List<byte>(content.Length + 6);
            buf.Add(tag);
            WriteLength(buf, content.Length);
            for (int i = 0; i < content.Length; i++) buf.Add(content[i]);
            return buf.ToArray();
        }

        public static byte[] EncodeSequence(params byte[][] items)
        {
            int total = 0;
            for (int i = 0; i < items.Length; i++) total += items[i].Length;
            var buf = new List<byte>(total + 6);
            buf.Add(TagSequence);
            WriteLength(buf, total);
            for (int i = 0; i < items.Length; i++)
            {
                byte[] item = items[i];
                for (int j = 0; j < item.Length; j++) buf.Add(item[j]);
            }
            return buf.ToArray();
        }

        public static byte[] EncodeSequence(List<byte[]> items)
        {
            int total = 0;
            for (int i = 0; i < items.Count; i++) total += items[i].Length;
            var buf = new List<byte>(total + 6);
            buf.Add(TagSequence);
            WriteLength(buf, total);
            for (int i = 0; i < items.Count; i++)
            {
                byte[] item = items[i];
                for (int j = 0; j < item.Length; j++) buf.Add(item[j]);
            }
            return buf.ToArray();
        }

        public static byte[] EncodeSet(params byte[][] items)
        {
            int total = 0;
            for (int i = 0; i < items.Length; i++) total += items[i].Length;
            var buf = new List<byte>(total + 6);
            buf.Add(TagSet);
            WriteLength(buf, total);
            for (int i = 0; i < items.Length; i++)
            {
                byte[] item = items[i];
                for (int j = 0; j < item.Length; j++) buf.Add(item[j]);
            }
            return buf.ToArray();
        }

        public static byte[] EncodeInteger(int value)
        {
            if (value == 0) return new byte[] { TagInteger, 0x01, 0x00 };
            uint u = (uint)value;
            var bytes = new List<byte>(4);
            while (u > 0)
            {
                bytes.Insert(0, (byte)(u & 0xFF));
                u >>= 8;
            }
            if ((bytes[0] & 0x80) != 0) bytes.Insert(0, 0x00);
            return EncodeTlv(TagInteger, bytes.ToArray());
        }

        public static byte[] EncodeUnsignedInteger(byte[] bigEndian)
        {
            if (bigEndian == null || bigEndian.Length == 0)
                return new byte[] { TagInteger, 0x01, 0x00 };
            int start = 0;
            while (start < bigEndian.Length - 1 && bigEndian[start] == 0) start++;
            int len = bigEndian.Length - start;
            bool needZero = (bigEndian[start] & 0x80) != 0;
            byte[] content = new byte[len + (needZero ? 1 : 0)];
            int dst = needZero ? 1 : 0;
            for (int i = 0; i < len; i++) content[dst + i] = bigEndian[start + i];
            return EncodeTlv(TagInteger, content);
        }

        public static byte[] EncodeBitString(byte[] bytes, int unusedBits = 0)
        {
            byte[] content = new byte[bytes.Length + 1];
            content[0] = (byte)unusedBits;
            for (int i = 0; i < bytes.Length; i++) content[1 + i] = bytes[i];
            return EncodeTlv(TagBitString, content);
        }

        public static byte[] EncodeOctetString(byte[] bytes)
            => EncodeTlv(TagOctetString, bytes ?? Array.Empty<byte>());

        public static byte[] EncodeNull() => new byte[] { TagNull, 0x00 };

        public static byte[] EncodeBoolean(bool value)
            => new byte[] { TagBoolean, 0x01, value ? (byte)0xFF : (byte)0x00 };

        public static byte[] EncodeContextSpecific(int tagNumber, bool constructed, byte[] content)
        {
            byte tag = (byte)(0x80 | (constructed ? 0x20 : 0x00) | (tagNumber & 0x1F));
            return EncodeTlv(tag, content ?? Array.Empty<byte>());
        }

        public static byte[] EncodeOid(string oid)
        {
            if (string.IsNullOrEmpty(oid)) throw new ArgumentException("OID cannot be null or empty.", "oid");
            string[] parts = oid.Split('.');
            if (parts.Length < 2) throw new CryptographicException("Invalid OID.");
            int first = int.Parse(parts[0]);
            int second = int.Parse(parts[1]);
            var bytes = new List<byte>();
            WriteBase128(bytes, (ulong)(first * 40 + second));
            for (int i = 2; i < parts.Length; i++)
                WriteBase128(bytes, ulong.Parse(parts[i]));
            return EncodeTlv(TagOid, bytes.ToArray());
        }

        private static void WriteBase128(List<byte> buf, ulong val)
        {
            if (val == 0) { buf.Add(0); return; }
            var tmp = new List<byte>(10);
            while (val > 0)
            {
                tmp.Add((byte)(val & 0x7F));
                val >>= 7;
            }
            for (int i = tmp.Count - 1; i >= 0; i--)
            {
                byte b = tmp[i];
                if (i > 0) b |= 0x80;
                buf.Add(b);
            }
        }

        public static bool TryReadTlv(ReadOnlySpan<byte> data, ref int offset, out byte tag, out ReadOnlySpan<byte> value)
        {
            tag = 0;
            value = default;
            if (offset >= data.Length) return false;
            int pos = offset;
            tag = data[pos++];
            if (pos >= data.Length) return false;
            byte lenByte = data[pos++];
            int len;
            if ((lenByte & 0x80) == 0)
            {
                len = lenByte;
            }
            else
            {
                int count = lenByte & 0x7F;
                if (count == 0 || count > 4 || pos + count > data.Length) return false;
                len = 0;
                for (int i = 0; i < count; i++)
                    len = (len << 8) | data[pos++];
            }
            if (len < 0 || pos + len > data.Length) return false;
            value = data.Slice(pos, len);
            offset = pos + len;
            return true;
        }

        public static ReadOnlySpan<byte> ReadTlvExpect(ReadOnlySpan<byte> data, ref int offset, byte expectedTag)
        {
            if (!TryReadTlv(data, ref offset, out byte tag, out ReadOnlySpan<byte> val) || tag != expectedTag)
                throw new CryptographicException("ASN1 corrupted data.");
            return val;
        }

        public static byte[] ReadUnsignedInteger(ReadOnlySpan<byte> data, ref int offset)
        {
            ReadOnlySpan<byte> val = ReadTlvExpect(data, ref offset, TagInteger);
            if (val.Length == 0) throw new CryptographicException("ASN1 corrupted integer.");
            int start = 0;
            while (start < val.Length - 1 && val[start] == 0) start++;
            byte[] res = new byte[val.Length - start];
            for (int i = 0; i < res.Length; i++) res[i] = val[start + i];
            return res;
        }

        public static byte[] ReadUnsignedIntegerPadded(ReadOnlySpan<byte> data, ref int offset, int exactLength)
        {
            byte[] raw = ReadUnsignedInteger(data, ref offset);
            if (raw.Length == exactLength) return raw;
            if (raw.Length > exactLength)
            {
                // Check if leading bytes are zero
                int diff = raw.Length - exactLength;
                for (int i = 0; i < diff; i++)
                    if (raw[i] != 0) throw new CryptographicException("ASN1 integer too large.");
                byte[] sliced = new byte[exactLength];
                for (int i = 0; i < exactLength; i++) sliced[i] = raw[diff + i];
                return sliced;
            }
            byte[] padded = new byte[exactLength];
            int pad = exactLength - raw.Length;
            for (int i = 0; i < raw.Length; i++) padded[pad + i] = raw[i];
            return padded;
        }

        public static string ReadOid(ReadOnlySpan<byte> data, ref int offset)
        {
            ReadOnlySpan<byte> val = ReadTlvExpect(data, ref offset, TagOid);
            return DecodeOidValue(val);
        }

        public static string DecodeOidValue(ReadOnlySpan<byte> val)
        {
            if (val.Length == 0) throw new CryptographicException("Invalid OID.");
            int pos = 0;
            ulong firstTwo = ReadBase128(val, ref pos);
            ulong first = firstTwo / 40;
            if (first > 2) first = 2;
            ulong second = firstTwo - first * 40;
            var sb = new StringBuilder();
            sb.Append(first).Append('.').Append(second);
            while (pos < val.Length)
            {
                ulong sub = ReadBase128(val, ref pos);
                sb.Append('.').Append(sub);
            }
            return sb.ToString();
        }

        private static ulong ReadBase128(ReadOnlySpan<byte> val, ref int pos)
        {
            ulong acc = 0;
            while (pos < val.Length)
            {
                byte b = val[pos++];
                acc = (acc << 7) | (uint)(b & 0x7F);
                if ((b & 0x80) == 0) return acc;
            }
            throw new CryptographicException("Truncated OID.");
        }

        public static byte[] ReadBitStringBytes(ReadOnlySpan<byte> data, ref int offset)
        {
            ReadOnlySpan<byte> val = ReadTlvExpect(data, ref offset, TagBitString);
            if (val.Length < 1) throw new CryptographicException("Invalid BIT STRING.");
            byte[] res = new byte[val.Length - 1];
            for (int i = 0; i < res.Length; i++) res[i] = val[1 + i];
            return res;
        }

        public static byte[] ConvertIeeeP1363ToDer(byte[] ieee)
        {
            if (ieee == null || ieee.Length == 0 || (ieee.Length % 2) != 0)
                throw new CryptographicException("Invalid IEEE P1363 signature.");
            int half = ieee.Length / 2;
            byte[] r = new byte[half];
            byte[] s = new byte[half];
            for (int i = 0; i < half; i++) { r[i] = ieee[i]; s[i] = ieee[half + i]; }
            return EncodeSequence(EncodeUnsignedInteger(r), EncodeUnsignedInteger(s));
        }

        public static byte[] ConvertDerToIeeeP1363(byte[] der, int coordSize)
        {
            if (der == null || der.Length == 0) throw new CryptographicException("Invalid DER signature.");
            int off = 0;
            ReadOnlySpan<byte> seq = ReadTlvExpect(der, ref off, TagSequence);
            int seqOff = 0;
            byte[] r = ReadUnsignedIntegerPadded(seq, ref seqOff, coordSize);
            byte[] s = ReadUnsignedIntegerPadded(seq, ref seqOff, coordSize);
            if (seqOff != seq.Length) throw new CryptographicException("Invalid DER signature.");
            byte[] ieee = new byte[coordSize * 2];
            for (int i = 0; i < coordSize; i++) { ieee[i] = r[i]; ieee[coordSize + i] = s[i]; }
            return ieee;
        }

        public static byte[] EncodeRsaPublicKeyPkcs1(RSAParameters p)
        {
            if (p.Modulus == null || p.Exponent == null)
                throw new CryptographicException("Invalid RSA public parameters.");
            return EncodeSequence(EncodeUnsignedInteger(p.Modulus), EncodeUnsignedInteger(p.Exponent));
        }

        public static RSAParameters DecodeRsaPublicKeyPkcs1(ReadOnlySpan<byte> der, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = ReadTlvExpect(der, ref off, TagSequence);
            int seqOff = 0;
            byte[] n = ReadUnsignedInteger(seq, ref seqOff);
            byte[] e = ReadUnsignedInteger(seq, ref seqOff);
            bytesRead = off;
            return new RSAParameters { Modulus = n, Exponent = e };
        }

        public static byte[] EncodeRsaPrivateKeyPkcs1(RSAParameters p)
        {
            if (p.Modulus == null || p.Exponent == null || p.D == null || p.P == null || p.Q == null || p.DP == null || p.DQ == null || p.InverseQ == null)
                throw new CryptographicException("Incomplete RSA private parameters.");
            return EncodeSequence(
                EncodeInteger(0),
                EncodeUnsignedInteger(p.Modulus),
                EncodeUnsignedInteger(p.Exponent),
                EncodeUnsignedInteger(p.D),
                EncodeUnsignedInteger(p.P),
                EncodeUnsignedInteger(p.Q),
                EncodeUnsignedInteger(p.DP),
                EncodeUnsignedInteger(p.DQ),
                EncodeUnsignedInteger(p.InverseQ));
        }

        public static RSAParameters DecodeRsaPrivateKeyPkcs1(ReadOnlySpan<byte> der, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = ReadTlvExpect(der, ref off, TagSequence);
            int seqOff = 0;
            _ = ReadUnsignedInteger(seq, ref seqOff); // version
            byte[] n = ReadUnsignedInteger(seq, ref seqOff);
            byte[] e = ReadUnsignedInteger(seq, ref seqOff);
            byte[] d = ReadUnsignedInteger(seq, ref seqOff);
            byte[] p = ReadUnsignedInteger(seq, ref seqOff);
            byte[] q = ReadUnsignedInteger(seq, ref seqOff);
            byte[] dp = ReadUnsignedInteger(seq, ref seqOff);
            byte[] dq = ReadUnsignedInteger(seq, ref seqOff);
            byte[] iq = ReadUnsignedInteger(seq, ref seqOff);
            bytesRead = off;
            return new RSAParameters
            {
                Modulus = n, Exponent = e, D = d, P = p, Q = q, DP = dp, DQ = dq, InverseQ = iq
            };
        }

        public static byte[] EncodeRsaSubjectPublicKeyInfo(RSAParameters p)
        {
            byte[] algId = EncodeSequence(EncodeOid(OidRsaEncryption), EncodeNull());
            byte[] pkcs1 = EncodeRsaPublicKeyPkcs1(p);
            return EncodeSequence(algId, EncodeBitString(pkcs1));
        }

        public static byte[] EncodeRsaPkcs8PrivateKey(RSAParameters p)
        {
            byte[] algId = EncodeSequence(EncodeOid(OidRsaEncryption), EncodeNull());
            byte[] pkcs1 = EncodeRsaPrivateKeyPkcs1(p);
            return EncodeSequence(EncodeInteger(0), algId, EncodeOctetString(pkcs1));
        }

        public static string GetCurveOid(ECCurve curve)
        {
            if (curve.Oid != null && !string.IsNullOrEmpty(curve.Oid.Value))
                return curve.Oid.Value;
            if (curve.Oid != null && !string.IsNullOrEmpty(curve.Oid.FriendlyName))
            {
                switch (curve.Oid.FriendlyName)
                {
                    case "nistP256":
                    case "ECDSA_P256":
                    case "secP256r1":
                        return OidNistP256;
                    case "nistP384":
                    case "ECDSA_P384":
                    case "secP384r1":
                        return OidNistP384;
                    case "nistP521":
                    case "ECDSA_P521":
                    case "secP521r1":
                        return OidNistP521;
                }
            }
            throw new CryptographicException("Unsupported EC curve.");
        }

        public static byte[] EncodeEcSubjectPublicKeyInfo(ECParameters p)
        {
            string curveOid = GetCurveOid(p.Curve);
            byte[] algId = EncodeSequence(EncodeOid(OidEcPublicKey), EncodeOid(curveOid));
            int len = p.Q.X.Length;
            byte[] uncompressed = new byte[1 + len * 2];
            uncompressed[0] = 0x04;
            for (int i = 0; i < len; i++)
            {
                uncompressed[1 + i] = p.Q.X[i];
                uncompressed[1 + len + i] = p.Q.Y[i];
            }
            return EncodeSequence(algId, EncodeBitString(uncompressed));
        }

        public static ECParameters DecodeEcSubjectPublicKeyInfo(ReadOnlySpan<byte> der, out int bytesRead)
        {
            int off = 0;
            ReadOnlySpan<byte> seq = ReadTlvExpect(der, ref off, TagSequence);
            int seqOff = 0;
            ReadOnlySpan<byte> algId = ReadTlvExpect(seq, ref seqOff, TagSequence);
            int algOff = 0;
            string algOid = ReadOid(algId, ref algOff);
            if (algOid != OidEcPublicKey) throw new CryptographicException("Not an EC public key.");
            string curveOid = ReadOid(algId, ref algOff);
            byte[] point = ReadBitStringBytes(seq, ref seqOff);
            if (point.Length < 3 || point[0] != 0x04 || ((point.Length - 1) % 2) != 0)
                throw new CryptographicException("Unsupported EC point encoding.");
            int coordLen = (point.Length - 1) / 2;
            byte[] x = new byte[coordLen];
            byte[] y = new byte[coordLen];
            for (int i = 0; i < coordLen; i++)
            {
                x[i] = point[1 + i];
                y[i] = point[1 + coordLen + i];
            }
            bytesRead = off;
            return new ECParameters
            {
                Curve = ECCurve.CreateFromOid(new Oid(curveOid)),
                Q = new ECPoint { X = x, Y = y }
            };
        }
    }
}
