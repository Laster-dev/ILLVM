using System.Text;

namespace System.Security.Cryptography
{
    public readonly struct PemFields
    {
        internal PemFields(Range location, Range label, Range base64Data, int decodedDataLength)
        {
            Location = location;
            Label = label;
            Base64Data = base64Data;
            DecodedDataLength = decodedDataLength;
        }

        public Range Base64Data { get; }
        public Range Label { get; }
        public Range Location { get; }
        public int DecodedDataLength { get; }
    }

    public static class PemEncoding
    {
        private const string PreEncapsulationBoundaryPrefix = "-----BEGIN ";
        private const string PostEncapsulationBoundaryPrefix = "-----END ";
        private const string BoundarySuffix = "-----";

        public static PemFields Find(ReadOnlySpan<char> pemData)
        {
            if (!TryFind(pemData, out PemFields fields))
                throw new ArgumentException("The input text does not contain a valid PEM-encoded value.", "pemData");
            return fields;
        }

        public static PemFields FindUtf8(ReadOnlySpan<byte> pemData)
        {
            if (!TryFindUtf8(pemData, out PemFields fields))
                throw new ArgumentException("The input bytes do not contain a valid PEM-encoded value.", "pemData");
            return fields;
        }

        public static bool TryFind(ReadOnlySpan<char> pemData, out PemFields fields)
        {
            fields = default;
            int searchStart = 0;
            while (searchStart < pemData.Length)
            {
                int beginIdx = IndexOf(pemData, searchStart, PreEncapsulationBoundaryPrefix);
                if (beginIdx < 0) return false;

                int labelStart = beginIdx + PreEncapsulationBoundaryPrefix.Length;
                int labelEndRel = IndexOf(pemData.Slice(labelStart), 0, BoundarySuffix);
                if (labelEndRel < 0) return false;

                int labelEnd = labelStart + labelEndRel;
                ReadOnlySpan<char> label = pemData.Slice(labelStart, labelEnd - labelStart);
                if (!IsValidLabel(label))
                {
                    searchStart = labelStart;
                    continue;
                }

                int afterBegin = labelEnd + BoundarySuffix.Length;
                int endPrefixIdx = IndexOf(pemData, afterBegin, PostEncapsulationBoundaryPrefix);
                if (endPrefixIdx < 0) return false;

                int endLabelStart = endPrefixIdx + PostEncapsulationBoundaryPrefix.Length;
                if (endLabelStart + label.Length + BoundarySuffix.Length > pemData.Length) return false;

                if (!SequenceEqual(pemData.Slice(endLabelStart, label.Length), label) ||
                    !SequenceEqual(pemData.Slice(endLabelStart + label.Length, BoundarySuffix.Length), BoundarySuffix.AsSpan()))
                {
                    searchStart = labelStart;
                    continue;
                }

                int endOfLocation = endLabelStart + label.Length + BoundarySuffix.Length;
                ReadOnlySpan<char> base64Span = pemData.Slice(afterBegin, endPrefixIdx - afterBegin);
                if (!TryMeasureBase64(base64Span, out int decodedLen))
                {
                    searchStart = labelStart;
                    continue;
                }

                fields = new PemFields(
                    new Range(beginIdx, endOfLocation),
                    new Range(labelStart, labelEnd),
                    new Range(afterBegin, endPrefixIdx),
                    decodedLen);
                return true;
            }
            return false;
        }

        public static bool TryFindUtf8(ReadOnlySpan<byte> pemData, out PemFields fields)
        {
            char[] chars = Encoding.UTF8.GetChars(pemData.ToArray());
            return TryFind((ReadOnlySpan<char>)chars, out fields);
        }

        public static int GetEncodedSize(int labelLength, int dataLength)
        {
            if (labelLength < 0) throw new ArgumentOutOfRangeException("labelLength");
            if (dataLength < 0) throw new ArgumentOutOfRangeException("dataLength");

            int base64Len = ((dataLength + 2) / 3) * 4;
            int lineBreaks = base64Len == 0 ? 0 : (base64Len - 1) / 64;
            // "-----BEGIN " (11) + label + "-----\n" (6) + base64 + lineBreaks + "\n-----END " (10) + label + "-----" (5)
            return 11 + labelLength + 6 + base64Len + lineBreaks + 10 + labelLength + 5;
        }

        public static bool TryWrite(ReadOnlySpan<char> label, ReadOnlySpan<byte> data, Span<char> destination, out int charsWritten)
        {
            if (!IsValidLabel(label))
                throw new ArgumentException("Invalid PEM label.", "label");

            int needed = GetEncodedSize(label.Length, data.Length);
            if (destination.Length < needed)
            {
                charsWritten = 0;
                return false;
            }

            string b64 = Convert.ToBase64String(data.ToArray());
            int pos = 0;
            WriteChars(PreEncapsulationBoundaryPrefix.AsSpan(), destination, ref pos);
            WriteChars(label, destination, ref pos);
            WriteChars("-----\n".AsSpan(), destination, ref pos);

            for (int i = 0; i < b64.Length; i += 64)
            {
                if (i > 0) destination[pos++] = '\n';
                int take = b64.Length - i;
                if (take > 64) take = 64;
                for (int j = 0; j < take; j++) destination[pos++] = b64[i + j];
            }

            WriteChars("\n-----END ".AsSpan(), destination, ref pos);
            WriteChars(label, destination, ref pos);
            WriteChars(BoundarySuffix.AsSpan(), destination, ref pos);

            charsWritten = pos;
            return true;
        }

        public static bool TryWriteUtf8(ReadOnlySpan<byte> label, ReadOnlySpan<byte> data, Span<byte> destination, out int bytesWritten)
        {
            char[] labelChars = Encoding.ASCII.GetChars(label.ToArray());
            int needed = GetEncodedSize(labelChars.Length, data.Length);
            if (destination.Length < needed)
            {
                bytesWritten = 0;
                return false;
            }
            char[] buf = new char[needed];
            TryWrite((ReadOnlySpan<char>)labelChars, data, buf, out int charsWritten);
            for (int i = 0; i < charsWritten; i++) destination[i] = (byte)buf[i];
            bytesWritten = charsWritten;
            return true;
        }

        public static char[] Write(ReadOnlySpan<char> label, ReadOnlySpan<byte> data)
        {
            int size = GetEncodedSize(label.Length, data.Length);
            char[] result = new char[size];
            TryWrite(label, data, result, out int written);
            if (written == result.Length) return result;
            char[] trimmed = new char[written];
            for (int i = 0; i < written; i++) trimmed[i] = result[i];
            return trimmed;
        }

        public static byte[] WriteUtf8(ReadOnlySpan<byte> label, ReadOnlySpan<byte> data)
        {
            int size = GetEncodedSize(label.Length, data.Length);
            byte[] result = new byte[size];
            TryWriteUtf8(label, data, result, out int written);
            if (written == result.Length) return result;
            byte[] trimmed = new byte[written];
            for (int i = 0; i < written; i++) trimmed[i] = result[i];
            return trimmed;
        }

        public static string WriteString(ReadOnlySpan<char> label, ReadOnlySpan<byte> data)
            => new string(Write(label, data));

        private static bool IsValidLabel(ReadOnlySpan<char> label)
        {
            for (int i = 0; i < label.Length; i++)
            {
                char c = label[i];
                if (c < 0x20 || c > 0x7E) return false;
                if (c == '-' && i + 1 < label.Length && label[i + 1] == '-') return false;
            }
            return true;
        }

        private static bool TryMeasureBase64(ReadOnlySpan<char> span, out int decodedLength)
        {
            int nonWs = 0;
            int padding = 0;
            for (int i = 0; i < span.Length; i++)
            {
                char c = span[i];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') continue;
                if (c == '=')
                {
                    padding++;
                    nonWs++;
                    continue;
                }
                if (padding > 0) { decodedLength = 0; return false; }
                bool isB64 = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '+' || c == '/';
                if (!isB64) { decodedLength = 0; return false; }
                nonWs++;
            }
            if (nonWs % 4 != 0 || padding > 2) { decodedLength = 0; return false; }
            decodedLength = nonWs == 0 ? 0 : (nonWs / 4) * 3 - padding;
            return true;
        }

        private static int IndexOf(ReadOnlySpan<char> haystack, int start, string needle)
        {
            int limit = haystack.Length - needle.Length;
            for (int i = start; i <= limit; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                {
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                }
                if (match) return i;
            }
            return -1;
        }

        private static bool SequenceEqual(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static void WriteChars(ReadOnlySpan<char> src, Span<char> dst, ref int pos)
        {
            for (int i = 0; i < src.Length; i++) dst[pos++] = src[i];
        }
    }
}
