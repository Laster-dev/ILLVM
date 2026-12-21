using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace System.Text
{
    /// <summary>表示 Unicode 标量值（U+0000..U+D7FF 与 U+E000..U+10FFFF），与 .NET 11 System.Text.Rune 对齐。</summary>
    public readonly struct Rune : IComparable<Rune>, IEquatable<Rune>
    {
        private readonly uint _value;

        private const uint MaxUnicodeScalar = 0x10FFFFU;
        private const uint HighSurrogateStart = 0xD800U;
        private const uint HighSurrogateEnd = 0xDBFFU;
        private const uint LowSurrogateStart = 0xDC00U;
        private const uint LowSurrogateEnd = 0xDFFFU;

        private Rune(uint scalarValue, bool _)
        {
            _value = scalarValue;
        }

        /// <summary>从单个非代理 UTF-16 代码单元构造 Rune。</summary>
        public Rune(char ch)
        {
            if (char.IsSurrogate(ch))
                throw new ArgumentOutOfRangeException("ch", "A surrogate code unit is not a valid Unicode scalar value.");
            _value = ch;
        }

        /// <summary>从合法的 UTF-16 代理对构造 Rune。</summary>
        public Rune(char highSurrogate, char lowSurrogate)
        {
            if (!char.IsHighSurrogate(highSurrogate))
                throw new ArgumentOutOfRangeException("highSurrogate", "Expected a high surrogate code unit (U+D800..U+DBFF).");
            if (!char.IsLowSurrogate(lowSurrogate))
                throw new ArgumentOutOfRangeException("lowSurrogate", "Expected a low surrogate code unit (U+DC00..U+DFFF).");
            _value = ((uint)(highSurrogate - 0xD800) << 10) + (uint)(lowSurrogate - 0xDC00) + 0x10000U;
        }

        /// <summary>从 32 位有符号整数构造 Rune。</summary>
        public Rune(int value)
        {
            if (!IsValid((uint)value))
                throw new ArgumentOutOfRangeException("value", "Value is not a valid Unicode scalar value.");
            _value = (uint)value;
        }

        /// <summary>从 32 位无符号整数构造 Rune。</summary>
        public Rune(uint value)
        {
            if (!IsValid(value))
                throw new ArgumentOutOfRangeException("value", "Value is not a valid Unicode scalar value.");
            _value = value;
        }

        /// <summary>获取 Unicode 替换字符（U+FFFD）。</summary>
        public static Rune ReplacementChar => new Rune(0xFFFDU, true);

        /// <summary>获取标量值的整型表示。</summary>
        public int Value => (int)_value;

        /// <summary>指示此标量值是否为 ASCII（U+0000..U+007F）。</summary>
        public bool IsAscii => _value <= 0x7FU;

        /// <summary>指示此标量值是否位于基本多文种平面（U+0000..U+FFFF）。</summary>
        public bool IsBmp => _value <= 0xFFFFU;

        /// <summary>获取此标量值所在的 Unicode 平面编号（0..16）。</summary>
        public int Plane => (int)(_value >> 16);

        /// <summary>获取此标量值编码为 UTF-8 所需的字节数（1..4）。</summary>
        public int Utf8SequenceLength
        {
            get
            {
                if (_value <= 0x7FU) return 1;
                if (_value <= 0x7FFU) return 2;
                if (_value <= 0xFFFFU) return 3;
                return 4;
            }
        }

        /// <summary>获取此标量值编码为 UTF-16 所需的 char 数（1 或 2）。</summary>
        public int Utf16SequenceLength => _value <= 0xFFFFU ? 1 : 2;

        /* === 合法性校验与工厂方法 === */

        public static bool IsValid(int value) => IsValid((uint)value);

        public static bool IsValid(uint value)
            => value <= MaxUnicodeScalar && (value < HighSurrogateStart || value > LowSurrogateEnd);

        public static bool TryCreate(char ch, out Rune result)
        {
            if (!char.IsSurrogate(ch))
            {
                result = new Rune(ch, true);
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryCreate(char highSurrogate, char lowSurrogate, out Rune result)
        {
            if (char.IsHighSurrogate(highSurrogate) && char.IsLowSurrogate(lowSurrogate))
            {
                uint cp = ((uint)(highSurrogate - 0xD800) << 10) + (uint)(lowSurrogate - 0xDC00) + 0x10000U;
                result = new Rune(cp, true);
                return true;
            }
            result = default;
            return false;
        }

        public static bool TryCreate(int value, out Rune result)
            => TryCreate((uint)value, out result);

        public static bool TryCreate(uint value, out Rune result)
        {
            if (IsValid(value))
            {
                result = new Rune(value, true);
                return true;
            }
            result = default;
            return false;
        }

        /* === UTF-8 编解码（严格符合 RFC 3629） === */

        public int EncodeToUtf8(Span<byte> destination)
        {
            if (!TryEncodeToUtf8(destination, out int bytesWritten))
                throw new ArgumentException("Destination buffer is too small.", "destination");
            return bytesWritten;
        }

        public bool TryEncodeToUtf8(Span<byte> destination, out int bytesWritten)
        {
            uint v = _value;
            if (v <= 0x7FU)
            {
                if (destination.Length < 1) { bytesWritten = 0; return false; }
                destination[0] = (byte)v;
                bytesWritten = 1;
                return true;
            }
            if (v <= 0x7FFU)
            {
                if (destination.Length < 2) { bytesWritten = 0; return false; }
                destination[0] = (byte)(0xC0U | (v >> 6));
                destination[1] = (byte)(0x80U | (v & 0x3FU));
                bytesWritten = 2;
                return true;
            }
            if (v <= 0xFFFFU)
            {
                if (destination.Length < 3) { bytesWritten = 0; return false; }
                destination[0] = (byte)(0xE0U | (v >> 12));
                destination[1] = (byte)(0x80U | ((v >> 6) & 0x3FU));
                destination[2] = (byte)(0x80U | (v & 0x3FU));
                bytesWritten = 3;
                return true;
            }
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            destination[0] = (byte)(0xF0U | (v >> 18));
            destination[1] = (byte)(0x80U | ((v >> 12) & 0x3FU));
            destination[2] = (byte)(0x80U | ((v >> 6) & 0x3FU));
            destination[3] = (byte)(0x80U | (v & 0x3FU));
            bytesWritten = 4;
            return true;
        }

        public static OperationStatus DecodeFromUtf8(ReadOnlySpan<byte> source, out Rune result, out int bytesConsumed)
        {
            if (source.Length == 0)
            {
                result = ReplacementChar;
                bytesConsumed = 0;
                return OperationStatus.NeedMoreData;
            }

            byte b0 = source[0];
            if (b0 < 0x80)
            {
                result = new Rune(b0, true);
                bytesConsumed = 1;
                return OperationStatus.Done;
            }

            // 0x80..0xBF: 孤立续字节；0xC0..0xC1: 过长编码；0xF5..0xFF: 超出 U+10FFFF
            if (b0 < 0xC2 || b0 > 0xF4)
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.InvalidData;
            }

            if (b0 <= 0xDF)
            {
                // 2 字节序列：C2..DF 80..BF
                if (source.Length < 2)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.NeedMoreData;
                }
                byte b1 = source[1];
                if ((b1 & 0xC0) != 0x80)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.InvalidData;
                }
                uint cp = ((uint)(b0 & 0x1F) << 6) | (uint)(b1 & 0x3F);
                result = new Rune(cp, true);
                bytesConsumed = 2;
                return OperationStatus.Done;
            }

            if (b0 <= 0xEF)
            {
                // 3 字节序列：E0 A0..BF 80..BF | E1..EC 80..BF 80..BF | ED 80..9F 80..BF | EE..EF 80..BF 80..BF
                if (source.Length < 2)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.NeedMoreData;
                }
                byte b1 = source[1];
                if ((b1 & 0xC0) != 0x80 || (b0 == 0xE0 && b1 < 0xA0) || (b0 == 0xED && b1 >= 0xA0))
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.InvalidData;
                }
                if (source.Length < 3)
                {
                    result = ReplacementChar;
                    bytesConsumed = 2;
                    return OperationStatus.NeedMoreData;
                }
                byte b2 = source[2];
                if ((b2 & 0xC0) != 0x80)
                {
                    result = ReplacementChar;
                    bytesConsumed = 2;
                    return OperationStatus.InvalidData;
                }
                uint cp = ((uint)(b0 & 0x0F) << 12) | ((uint)(b1 & 0x3F) << 6) | (uint)(b2 & 0x3F);
                result = new Rune(cp, true);
                bytesConsumed = 3;
                return OperationStatus.Done;
            }

            // 4 字节序列：F0 90..BF 80..BF 80..BF | F1..F3 80..BF^3 | F4 80..8F 80..BF^2
            if (source.Length < 2)
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.NeedMoreData;
            }
            byte fb1 = source[1];
            if ((fb1 & 0xC0) != 0x80 || (b0 == 0xF0 && fb1 < 0x90) || (b0 == 0xF4 && fb1 >= 0x90))
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.InvalidData;
            }
            if (source.Length < 3)
            {
                result = ReplacementChar;
                bytesConsumed = 2;
                return OperationStatus.NeedMoreData;
            }
            byte fb2 = source[2];
            if ((fb2 & 0xC0) != 0x80)
            {
                result = ReplacementChar;
                bytesConsumed = 2;
                return OperationStatus.InvalidData;
            }
            if (source.Length < 4)
            {
                result = ReplacementChar;
                bytesConsumed = 3;
                return OperationStatus.NeedMoreData;
            }
            byte fb3 = source[3];
            if ((fb3 & 0xC0) != 0x80)
            {
                result = ReplacementChar;
                bytesConsumed = 3;
                return OperationStatus.InvalidData;
            }
            uint cp4 = ((uint)(b0 & 0x07) << 18) | ((uint)(fb1 & 0x3F) << 12) | ((uint)(fb2 & 0x3F) << 6) | (uint)(fb3 & 0x3F);
            result = new Rune(cp4, true);
            bytesConsumed = 4;
            return OperationStatus.Done;
        }

        /* === UTF-16 编解码 === */

        public int EncodeToUtf16(Span<char> destination)
        {
            if (!TryEncodeToUtf16(destination, out int charsWritten))
                throw new ArgumentException("Destination buffer is too small.", "destination");
            return charsWritten;
        }

        public bool TryEncodeToUtf16(Span<char> destination, out int charsWritten)
        {
            uint v = _value;
            if (v <= 0xFFFFU)
            {
                if (destination.Length < 1) { charsWritten = 0; return false; }
                destination[0] = (char)v;
                charsWritten = 1;
                return true;
            }
            if (destination.Length < 2) { charsWritten = 0; return false; }
            uint adj = v - 0x10000U;
            destination[0] = (char)((adj >> 10) + HighSurrogateStart);
            destination[1] = (char)((adj & 0x3FFU) + LowSurrogateStart);
            charsWritten = 2;
            return true;
        }

        public static OperationStatus DecodeFromUtf16(ReadOnlySpan<char> source, out Rune result, out int charsConsumed)
        {
            if (source.Length == 0)
            {
                result = ReplacementChar;
                charsConsumed = 0;
                return OperationStatus.NeedMoreData;
            }

            char c0 = source[0];
            if (!char.IsSurrogate(c0))
            {
                result = new Rune(c0, true);
                charsConsumed = 1;
                return OperationStatus.Done;
            }

            if (char.IsLowSurrogate(c0))
            {
                result = ReplacementChar;
                charsConsumed = 1;
                return OperationStatus.InvalidData;
            }

            if (source.Length < 2)
            {
                result = ReplacementChar;
                charsConsumed = 1;
                return OperationStatus.NeedMoreData;
            }

            char c1 = source[1];
            if (!char.IsLowSurrogate(c1))
            {
                result = ReplacementChar;
                charsConsumed = 1;
                return OperationStatus.InvalidData;
            }

            uint cp = ((uint)(c0 - 0xD800) << 10) + (uint)(c1 - 0xDC00) + 0x10000U;
            result = new Rune(cp, true);
            charsConsumed = 2;
            return OperationStatus.Done;
        }

        public static Rune GetRuneAt(string input, int index)
        {
            if (input == null) throw new ArgumentNullException("input");
            if ((uint)index >= (uint)input.Length) throw new ArgumentOutOfRangeException("index");
            if (!TryGetRuneAt(input, index, out Rune value))
                throw new ArgumentException("The character at the specified index is not a valid Unicode scalar value.", "index");
            return value;
        }

        public static bool TryGetRuneAt(string input, int index, out Rune value)
        {
            if (input == null) throw new ArgumentNullException("input");
            if ((uint)index >= (uint)input.Length) throw new ArgumentOutOfRangeException("index");

            if (DecodeFromUtf8String(input, index, out Rune decoded, out _) == OperationStatus.Done)
            {
                value = decoded;
                return true;
            }
            value = default;
            return false;
        }

        /// <summary>
        /// 按 ILLVM UTF-8 字符串存储语义从指定字节偏移解码一个 Unicode 标量值（严格遵循 RFC 3629）。
        /// </summary>
        internal static OperationStatus DecodeFromUtf8String(string source, int index, out Rune result, out int bytesConsumed)
        {
            int len = source.Length;
            if (index >= len)
            {
                result = ReplacementChar;
                bytesConsumed = 0;
                return OperationStatus.NeedMoreData;
            }

            byte b0 = (byte)source[index];
            if (b0 < 0x80)
            {
                result = new Rune(b0, true);
                bytesConsumed = 1;
                return OperationStatus.Done;
            }

            if (b0 < 0xC2 || b0 > 0xF4)
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.InvalidData;
            }

            int rem = len - index;
            if (b0 <= 0xDF)
            {
                if (rem < 2)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.NeedMoreData;
                }
                byte b1 = (byte)source[index + 1];
                if ((b1 & 0xC0) != 0x80)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.InvalidData;
                }
                uint cp = ((uint)(b0 & 0x1F) << 6) | (uint)(b1 & 0x3F);
                result = new Rune(cp, true);
                bytesConsumed = 2;
                return OperationStatus.Done;
            }

            if (b0 <= 0xEF)
            {
                if (rem < 2)
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.NeedMoreData;
                }
                byte b1 = (byte)source[index + 1];
                if ((b1 & 0xC0) != 0x80 || (b0 == 0xE0 && b1 < 0xA0) || (b0 == 0xED && b1 >= 0xA0))
                {
                    result = ReplacementChar;
                    bytesConsumed = 1;
                    return OperationStatus.InvalidData;
                }
                if (rem < 3)
                {
                    result = ReplacementChar;
                    bytesConsumed = 2;
                    return OperationStatus.NeedMoreData;
                }
                byte b2 = (byte)source[index + 2];
                if ((b2 & 0xC0) != 0x80)
                {
                    result = ReplacementChar;
                    bytesConsumed = 2;
                    return OperationStatus.InvalidData;
                }
                uint cp = ((uint)(b0 & 0x0F) << 12) | ((uint)(b1 & 0x3F) << 6) | (uint)(b2 & 0x3F);
                result = new Rune(cp, true);
                bytesConsumed = 3;
                return OperationStatus.Done;
            }

            if (rem < 2)
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.NeedMoreData;
            }
            byte fb1 = (byte)source[index + 1];
            if ((fb1 & 0xC0) != 0x80 || (b0 == 0xF0 && fb1 < 0x90) || (b0 == 0xF4 && fb1 >= 0x90))
            {
                result = ReplacementChar;
                bytesConsumed = 1;
                return OperationStatus.InvalidData;
            }
            if (rem < 3)
            {
                result = ReplacementChar;
                bytesConsumed = 2;
                return OperationStatus.NeedMoreData;
            }
            byte fb2 = (byte)source[index + 2];
            if ((fb2 & 0xC0) != 0x80)
            {
                result = ReplacementChar;
                bytesConsumed = 2;
                return OperationStatus.InvalidData;
            }
            if (rem < 4)
            {
                result = ReplacementChar;
                bytesConsumed = 3;
                return OperationStatus.NeedMoreData;
            }
            byte fb3 = (byte)source[index + 3];
            if ((fb3 & 0xC0) != 0x80)
            {
                result = ReplacementChar;
                bytesConsumed = 3;
                return OperationStatus.InvalidData;
            }
            uint cp4 = ((uint)(b0 & 0x07) << 18) | ((uint)(fb1 & 0x3F) << 12) | ((uint)(fb2 & 0x3F) << 6) | (uint)(fb3 & 0x3F);
            result = new Rune(cp4, true);
            bytesConsumed = 4;
            return OperationStatus.Done;
        }

        /* === Unicode 分类与大小写转换 === */

        public static bool IsUpper(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return (v - 'A') <= 25U;
            if (v >= 0xC0U && v <= 0xDEU && v != 0xD7U) return true;
            return false;
        }

        public static bool IsLower(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return (v - 'a') <= 25U;
            if (v >= 0xDFU && v <= 0xFFU && v != 0xF7U) return true;
            return false;
        }

        public static bool IsLetter(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return ((v | 0x20U) - 'a') <= 25U;
            if (IsUpper(value) || IsLower(value)) return true;
            if (v == 0xAAU || v == 0xB5U || v == 0xBAU) return true;
            // CJK 统一表意文字及扩展 A
            if ((v >= 0x4E00U && v <= 0x9FFFU) || (v >= 0x3400U && v <= 0x4DBFU)) return true;
            return false;
        }

        public static bool IsDigit(Rune value)
        {
            uint v = value._value;
            return (v - '0') <= 9U;
        }

        public static bool IsNumber(Rune value)
        {
            uint v = value._value;
            if ((v - '0') <= 9U) return true;
            if (v == 0xB2U || v == 0xB3U || v == 0xB9U || (v >= 0xBCU && v <= 0xBEU)) return true;
            return false;
        }

        public static bool IsLetterOrDigit(Rune value)
            => IsLetter(value) || IsDigit(value);

        public static bool IsWhiteSpace(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return v == ' ' || (v >= '\t' && v <= '\r');
            return v == 0x85U || v == 0xA0U || v == 0x1680U
                || (v >= 0x2000U && v <= 0x200AU)
                || v == 0x2028U || v == 0x2029U
                || v == 0x202FU || v == 0x205FU || v == 0x3000U;
        }

        public static bool IsControl(Rune value)
        {
            uint v = value._value;
            return v < 0x20U || (v >= 0x7FU && v <= 0x9FU);
        }

        public static bool IsSeparator(Rune value)
        {
            uint v = value._value;
            return v == ' ' || v == 0xA0U || v == 0x1680U
                || (v >= 0x2000U && v <= 0x200AU)
                || v == 0x2028U || v == 0x2029U
                || v == 0x202FU || v == 0x205FU || v == 0x3000U;
        }

        public static bool IsPunctuation(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return char.IsPunctuation((char)v);
            return v == 0xA1U || v == 0xA7U || v == 0xABU || v == 0xB6U || v == 0xB7U || v == 0xBBU || v == 0xBFU;
        }

        public static bool IsSymbol(Rune value)
        {
            uint v = value._value;
            if (v <= 0x7FU) return char.IsSymbol((char)v);
            return (v >= 0xA2U && v <= 0xA6U) || v == 0xA8U || v == 0xA9U || v == 0xACU
                || v == 0xAEU || v == 0xAFU || v == 0xB0U || v == 0xB1U || v == 0xB4U
                || v == 0xB8U || v == 0xD7U || v == 0xF7U;
        }

        public static UnicodeCategory GetUnicodeCategory(Rune value)
        {
            if (IsUpper(value)) return UnicodeCategory.UppercaseLetter;
            if (IsLower(value)) return UnicodeCategory.LowercaseLetter;
            if (IsLetter(value)) return UnicodeCategory.OtherLetter;
            if (IsDigit(value)) return UnicodeCategory.DecimalDigitNumber;
            if (IsNumber(value)) return UnicodeCategory.OtherNumber;
            if (IsControl(value)) return UnicodeCategory.Control;
            if (value._value == 0x2028U) return UnicodeCategory.LineSeparator;
            if (value._value == 0x2029U) return UnicodeCategory.ParagraphSeparator;
            if (IsSeparator(value)) return UnicodeCategory.SpaceSeparator;
            if (IsSymbol(value)) return UnicodeCategory.OtherSymbol;
            if (IsPunctuation(value)) return UnicodeCategory.OtherPunctuation;
            return UnicodeCategory.OtherNotAssigned;
        }

        public static Rune ToUpperInvariant(Rune value)
        {
            uint v = value._value;
            if ((v - 'a') <= 25U) return new Rune(v - 32U, true);
            if ((v >= 0xE0U && v <= 0xF6U) || (v >= 0xF8U && v <= 0xFEU))
                return new Rune(v - 32U, true);
            return value;
        }

        public static Rune ToLowerInvariant(Rune value)
        {
            uint v = value._value;
            if ((v - 'A') <= 25U) return new Rune(v + 32U, true);
            if ((v >= 0xC0U && v <= 0xD6U) || (v >= 0xD8U && v <= 0xDEU))
                return new Rune(v + 32U, true);
            return value;
        }

        public static Rune ToUpper(Rune value, CultureInfo culture)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            if (value.IsBmp) return new Rune(culture.TextInfo.ToUpper((char)value._value), true);
            return ToUpperInvariant(value);
        }

        public static Rune ToLower(Rune value, CultureInfo culture)
        {
            if (culture == null) throw new ArgumentNullException("culture");
            if (value.IsBmp) return new Rune(culture.TextInfo.ToLower((char)value._value), true);
            return ToLowerInvariant(value);
        }

        /* === 比较、相等与字符串转换 === */

        public int CompareTo(Rune other) => (int)_value - (int)other._value;

        public bool Equals(Rune other) => _value == other._value;

        public int GetHashCode() => (int)_value;

        public string ToString()
        {
            byte[] buf = new byte[4];
            int len = EncodeToUtf8(new Span<byte>(buf));
            return RuntimeHelpers.StringFromBytes(buf, len);
        }

        public static bool operator ==(Rune left, Rune right) => left._value == right._value;
        public static bool operator !=(Rune left, Rune right) => left._value != right._value;
        public static bool operator <(Rune left, Rune right) => left._value < right._value;
        public static bool operator <=(Rune left, Rune right) => left._value <= right._value;
        public static bool operator >(Rune left, Rune right) => left._value > right._value;
        public static bool operator >=(Rune left, Rune right) => left._value >= right._value;

        public static explicit operator Rune(char ch) => new Rune(ch);
        public static explicit operator Rune(int value) => new Rune(value);
        public static explicit operator Rune(uint value) => new Rune(value);
    }

    /// <summary>为字符串提供零分配 Unicode Rune 枚举器（正确处理 UTF-16 代理对与孤立代理）。</summary>
    public struct StringRuneEnumerator
    {
        private readonly string _str;
        private int _index;
        private Rune _current;

        internal StringRuneEnumerator(string str)
        {
            _str = str;
            _index = 0;
            _current = default;
        }

        public Rune Current => _current;
        public StringRuneEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_str == null || _index >= _str.Length)
            {
                _current = default;
                return false;
            }

            Rune.DecodeFromUtf8String(_str, _index, out _current, out int bytesConsumed);
            _index += bytesConsumed;
            return true;
        }
    }

    /// <summary>为字符 Span 提供零分配 Unicode Rune 枚举器。</summary>
    public struct SpanRuneEnumerator
    {
        private ReadOnlySpan<char> _remaining;
        private Rune _current;

        internal SpanRuneEnumerator(ReadOnlySpan<char> buffer)
        {
            _remaining = buffer;
            _current = default;
        }

        public Rune Current => _current;
        public SpanRuneEnumerator GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_remaining.IsEmpty)
            {
                _current = default;
                return false;
            }

            Rune.DecodeFromUtf16(_remaining, out _current, out int charsConsumed);
            _remaining = _remaining.Slice(charsConsumed);
            return true;
        }
    }

    /// <summary>为字符串和字符 Span 提供 EnumerateRunes 扩展方法。</summary>
    public static class StringRuneExtensions
    {
        public static StringRuneEnumerator EnumerateRunes(this string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            return new StringRuneEnumerator(value);
        }

        public static SpanRuneEnumerator EnumerateRunes(this ReadOnlySpan<char> span)
            => new SpanRuneEnumerator(span);

        public static SpanRuneEnumerator EnumerateRunes(this Span<char> span)
            => new SpanRuneEnumerator(span);
    }
}
