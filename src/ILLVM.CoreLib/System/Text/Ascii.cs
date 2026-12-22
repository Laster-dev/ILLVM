using System.Buffers;

namespace System.Text
{
    /// <summary>提供 ASCII 文本（字节或字符）处理的辅助方法。</summary>
    public static class Ascii
    {
        public static bool IsValid(byte value) => value <= 0x7F;

        public static bool IsValid(char value) => value <= 0x7F;

        public static bool IsValid(ReadOnlySpan<byte> value)
        {
            for (int i = 0; i < value.Length; i++)
                if (value[i] > 0x7F) return false;
            return true;
        }

        public static bool IsValid(ReadOnlySpan<char> value)
        {
            for (int i = 0; i < value.Length; i++)
                if (value[i] > 0x7F) return false;
            return true;
        }

        public static bool Equals(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0x7F || left[i] != right[i]) return false;
            return true;
        }

        public static bool Equals(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0x7F || left[i] != right[i]) return false;
            return true;
        }

        public static bool Equals(ReadOnlySpan<byte> left, ReadOnlySpan<char> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0x7F || left[i] != right[i]) return false;
            return true;
        }

        public static bool Equals(ReadOnlySpan<char> left, ReadOnlySpan<byte> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0x7F || left[i] != right[i]) return false;
            return true;
        }

        public static bool EqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                byte a = left[i], b = right[i];
                if (a > 0x7F || b > 0x7F) return false;
                if (Fold(a) != Fold(b)) return false;
            }
            return true;
        }

        public static bool EqualsIgnoreCase(ReadOnlySpan<char> left, ReadOnlySpan<char> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                char a = left[i], b = right[i];
                if (a > 0x7F || b > 0x7F) return false;
                if (Fold(a) != Fold(b)) return false;
            }
            return true;
        }

        public static bool EqualsIgnoreCase(ReadOnlySpan<byte> left, ReadOnlySpan<char> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                byte a = left[i];
                char b = right[i];
                if (a > 0x7F || b > 0x7F) return false;
                if (Fold(a) != Fold(b)) return false;
            }
            return true;
        }

        public static bool EqualsIgnoreCase(ReadOnlySpan<char> left, ReadOnlySpan<byte> right)
        {
            if (left.Length != right.Length) return false;
            for (int i = 0; i < left.Length; i++)
            {
                char a = left[i];
                byte b = right[i];
                if (a > 0x7F || b > 0x7F) return false;
                if (Fold(a) != Fold(b)) return false;
            }
            return true;
        }

        public static OperationStatus ToLower(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                byte b = source[i];
                if (b > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                destination[i] = Lower(b);
            }
            bytesWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToLower(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                byte b = source[i];
                if (b > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (char)Lower(b);
            }
            charsWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToLower(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                char c = source[i];
                if (c > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (byte)Lower(c);
            }
            bytesWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToLower(ReadOnlySpan<char> source, Span<char> destination, out int charsWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                char c = source[i];
                if (c > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (char)Lower(c);
            }
            charsWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToUpper(ReadOnlySpan<byte> source, Span<byte> destination, out int bytesWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                byte b = source[i];
                if (b > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                destination[i] = Upper(b);
            }
            bytesWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToUpper(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                byte b = source[i];
                if (b > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (char)Upper(b);
            }
            charsWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToUpper(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                char c = source[i];
                if (c > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (byte)Upper(c);
            }
            bytesWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToUpper(ReadOnlySpan<char> source, Span<char> destination, out int charsWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                char c = source[i];
                if (c > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (char)Upper(c);
            }
            charsWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToLowerInPlace(Span<byte> value, out int bytesWritten)
        {
            for (int i = 0; i < value.Length; i++)
            {
                byte b = value[i];
                if (b > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                value[i] = Lower(b);
            }
            bytesWritten = value.Length;
            return OperationStatus.Done;
        }

        public static OperationStatus ToLowerInPlace(Span<char> value, out int charsWritten)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                value[i] = (char)Lower(c);
            }
            charsWritten = value.Length;
            return OperationStatus.Done;
        }

        public static OperationStatus ToUpperInPlace(Span<byte> value, out int bytesWritten)
        {
            for (int i = 0; i < value.Length; i++)
            {
                byte b = value[i];
                if (b > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                value[i] = Upper(b);
            }
            bytesWritten = value.Length;
            return OperationStatus.Done;
        }

        public static OperationStatus ToUpperInPlace(Span<char> value, out int charsWritten)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                value[i] = (char)Upper(c);
            }
            charsWritten = value.Length;
            return OperationStatus.Done;
        }

        public static OperationStatus FromUtf16(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                char c = source[i];
                if (c > 0x7F) { bytesWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (byte)c;
            }
            bytesWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static OperationStatus ToUtf16(ReadOnlySpan<byte> source, Span<char> destination, out int charsWritten)
        {
            int n = source.Length < destination.Length ? source.Length : destination.Length;
            for (int i = 0; i < n; i++)
            {
                byte b = source[i];
                if (b > 0x7F) { charsWritten = i; return OperationStatus.InvalidData; }
                destination[i] = (char)b;
            }
            charsWritten = n;
            return n < source.Length ? OperationStatus.DestinationTooSmall : OperationStatus.Done;
        }

        public static Range Trim(ReadOnlySpan<byte> value)
        {
            int start = 0;
            int end = value.Length;
            while (start < end && IsWhiteSpace(value[start])) start++;
            while (end > start && IsWhiteSpace(value[end - 1])) end--;
            return new Range(start, end);
        }

        public static Range Trim(ReadOnlySpan<char> value)
        {
            int start = 0;
            int end = value.Length;
            while (start < end && IsWhiteSpace(value[start])) start++;
            while (end > start && IsWhiteSpace(value[end - 1])) end--;
            return new Range(start, end);
        }

        public static Range TrimStart(ReadOnlySpan<byte> value)
        {
            int start = 0;
            while (start < value.Length && IsWhiteSpace(value[start])) start++;
            return new Range(start, value.Length);
        }

        public static Range TrimStart(ReadOnlySpan<char> value)
        {
            int start = 0;
            while (start < value.Length && IsWhiteSpace(value[start])) start++;
            return new Range(start, value.Length);
        }

        public static Range TrimEnd(ReadOnlySpan<byte> value)
        {
            int end = value.Length;
            while (end > 0 && IsWhiteSpace(value[end - 1])) end--;
            return new Range(0, end);
        }

        public static Range TrimEnd(ReadOnlySpan<char> value)
        {
            int end = value.Length;
            while (end > 0 && IsWhiteSpace(value[end - 1])) end--;
            return new Range(0, end);
        }

        private static bool IsWhiteSpace(byte b) => b == 0x20 || (b >= 0x09 && b <= 0x0D);

        private static bool IsWhiteSpace(char c) => c == ' ' || (c >= '\t' && c <= '\r');

        private static int Fold(int c) => (c >= 'A' && c <= 'Z') ? c + 32 : c;

        private static byte Lower(byte b) => (b >= (byte)'A' && b <= (byte)'Z') ? (byte)(b + 32) : b;

        private static byte Upper(byte b) => (b >= (byte)'a' && b <= (byte)'z') ? (byte)(b - 32) : b;

        private static char Lower(char c) => (c >= 'A' && c <= 'Z') ? (char)(c + 32) : c;

        private static char Upper(char c) => (c >= 'a' && c <= 'z') ? (char)(c - 32) : c;
    }
}
