using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    /// <summary>表示标准 128 位全局唯一标识符（与 Windows COM GUID / .NET 11 System.Guid 二进制布局 100% 一致，零装箱）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct Guid : IComparable<Guid>, IEquatable<Guid>
    {
        public static readonly Guid Empty = new Guid();
        public static Guid AllBitsSet => new Guid(-1, -1, -1, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF);

        // 与 Win32 COM GUID / 原版 .NET System.Guid 100% 一致的二进制内存布局（16 字节）：
        // Data1 (i32 LE), Data2 (i16 LE), Data3 (i16 LE), Data4[8] (8 bytes)
        private readonly int _a;
        private readonly short _b;
        private readonly short _c;
        private readonly byte _d;
        private readonly byte _e;
        private readonly byte _f;
        private readonly byte _g;
        private readonly byte _h;
        private readonly byte _i;
        private readonly byte _j;
        private readonly byte _k;

        private ulong DisplayLo => ((ulong)unchecked((uint)_a) << 32) | ((ulong)unchecked((ushort)_b) << 16) | unchecked((ushort)_c);
        private ulong DisplayHi => ((ulong)_d << 56) | ((ulong)_e << 48) | ((ulong)_f << 40) | ((ulong)_g << 32)
            | ((ulong)_h << 24) | ((ulong)_i << 16) | ((ulong)_j << 8) | _k;

        private Guid(ulong displayLo, ulong displayHi)
        {
            _a = unchecked((int)(uint)(displayLo >> 32));
            _b = unchecked((short)(ushort)(displayLo >> 16));
            _c = unchecked((short)(ushort)displayLo);
            _d = (byte)(displayHi >> 56);
            _e = (byte)(displayHi >> 48);
            _f = (byte)(displayHi >> 40);
            _g = (byte)(displayHi >> 32);
            _h = (byte)(displayHi >> 24);
            _i = (byte)(displayHi >> 16);
            _j = (byte)(displayHi >> 8);
            _k = (byte)displayHi;
        }

        public Guid(int a, short b, short c, byte d, byte e, byte f, byte g, byte h, byte i, byte j, byte k)
        {
            _a = a; _b = b; _c = c;
            _d = d; _e = e; _f = f; _g = g; _h = h; _i = i; _j = j; _k = k;
        }

        public Guid(uint a, ushort b, ushort c, byte d, byte e, byte f, byte g, byte h, byte i, byte j, byte k)
        {
            _a = unchecked((int)a);
            _b = unchecked((short)b);
            _c = unchecked((short)c);
            _d = d; _e = e; _f = f; _g = g; _h = h; _i = i; _j = j; _k = k;
        }

        public Guid(int a, short b, short c, byte[] d)
        {
            if (d == null) throw new ArgumentNullException("d");
            if (d.Length != 8) throw new ArgumentException("Byte array for Guid must be exactly 8 bytes long.");
            _a = a; _b = b; _c = c;
            _d = d[0]; _e = d[1]; _f = d[2]; _g = d[3]; _h = d[4]; _i = d[5]; _j = d[6]; _k = d[7];
        }

        public Guid(byte[] b)
        {
            if (b == null) throw new ArgumentNullException("b");
            this = new Guid((ReadOnlySpan<byte>)b, bigEndian: false);
        }

        public Guid(ReadOnlySpan<byte> b) : this(b, bigEndian: false) { }

        public Guid(ReadOnlySpan<byte> b, bool bigEndian)
        {
            if (b.Length != 16) throw new ArgumentException("Byte array for Guid must be exactly 16 bytes long.");
            uint a;
            ushort b1, c1;
            if (bigEndian)
            {
                a = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
                b1 = (ushort)((b[4] << 8) | b[5]);
                c1 = (ushort)((b[6] << 8) | b[7]);
            }
            else
            {
                a = b[0] | ((uint)b[1] << 8) | ((uint)b[2] << 16) | ((uint)b[3] << 24);
                b1 = (ushort)(b[4] | (b[5] << 8));
                c1 = (ushort)(b[6] | (b[7] << 8));
            }
            _a = unchecked((int)a);
            _b = unchecked((short)b1);
            _c = unchecked((short)c1);
            _d = b[8]; _e = b[9]; _f = b[10]; _g = b[11];
            _h = b[12]; _i = b[13]; _j = b[14]; _k = b[15];
        }

        public Guid(string g)
        {
            if (g == null) throw new ArgumentNullException("g");
            this = Parse(g);
        }

        public int Version => (int)((unchecked((ushort)_c) >> 12) & 0xF);
        public int Variant => (int)((_d >> 4) & 0xF);

        public static Guid NewGuid()
        {
            var rng = Random.Shared;
            ulong lo = rng.NextUInt64();
            ulong hi = rng.NextUInt64();
            lo = (lo & 0xFFFFFFFFFFFF0FFFUL) | 0x0000000000004000UL; // Version 4
            hi = (hi & 0x3FFFFFFFFFFFFFFFUL) | 0x8000000000000000UL; // RFC 4122 Variant
            return new Guid(lo, hi);
        }

        public static Guid CreateVersion7() => CreateVersion7(DateTimeOffset.UtcNow);

        public static Guid CreateVersion7(DateTimeOffset timestamp)
        {
            ulong unixMs = unchecked((ulong)timestamp.ToUnixTimeMilliseconds()) & 0xFFFFFFFFFFFFUL;
            var rng = Random.Shared;
            ulong randA = rng.NextUInt64() & 0xFFFUL;
            ulong randB = rng.NextUInt64();
            ulong lo = (unixMs << 16) | 0x7000UL | randA;             // Version 7
            ulong hi = (randB & 0x3FFFFFFFFFFFFFFFUL) | 0x8000000000000000UL; // RFC 9562 Variant
            return new Guid(lo, hi);
        }

        // ── Bytes ────────────────────────────────────────────────────────────────

        public byte[] ToByteArray() => ToByteArray(bigEndian: false);

        public byte[] ToByteArray(bool bigEndian)
        {
            byte[] res = new byte[16];
            TryWriteBytes((Span<byte>)res, bigEndian, out _);
            return res;
        }

        public bool TryWriteBytes(Span<byte> destination) => TryWriteBytes(destination, bigEndian: false, out _);

        public bool TryWriteBytes(Span<byte> destination, bool bigEndian, out int bytesWritten)
        {
            if (destination.Length < 16) { bytesWritten = 0; return false; }
            uint a = unchecked((uint)_a);
            ushort b = unchecked((ushort)_b);
            ushort c = unchecked((ushort)_c);
            if (bigEndian)
            {
                destination[0] = (byte)(a >> 24); destination[1] = (byte)(a >> 16);
                destination[2] = (byte)(a >> 8);  destination[3] = (byte)a;
                destination[4] = (byte)(b >> 8);  destination[5] = (byte)b;
                destination[6] = (byte)(c >> 8);  destination[7] = (byte)c;
            }
            else
            {
                destination[0] = (byte)a;        destination[1] = (byte)(a >> 8);
                destination[2] = (byte)(a >> 16); destination[3] = (byte)(a >> 24);
                destination[4] = (byte)b;        destination[5] = (byte)(b >> 8);
                destination[6] = (byte)c;        destination[7] = (byte)(c >> 8);
            }
            destination[8]  = _d; destination[9]  = _e;
            destination[10] = _f; destination[11] = _g;
            destination[12] = _h; destination[13] = _i;
            destination[14] = _j; destination[15] = _k;
            bytesWritten = 16;
            return true;
        }

        // ── Comparison ───────────────────────────────────────────────────────────

        public int CompareTo(Guid value)
        {
            ulong lo1 = DisplayLo, lo2 = value.DisplayLo;
            if (lo1 != lo2) return lo1 < lo2 ? -1 : 1;
            ulong hi1 = DisplayHi, hi2 = value.DisplayHi;
            if (hi1 != hi2) return hi1 < hi2 ? -1 : 1;
            return 0;
        }

        public bool Equals(Guid g) =>
            _a == g._a && _b == g._b && _c == g._c &&
            _d == g._d && _e == g._e && _f == g._f && _g == g._g &&
            _h == g._h && _i == g._i && _j == g._j && _k == g._k;

        public override int GetHashCode()
            => _a ^ ((_b << 16) | unchecked((ushort)_c)) ^ ((_f << 24) | _k);

        public static bool operator ==(Guid a, Guid b) => a.Equals(b);
        public static bool operator !=(Guid a, Guid b) => !a.Equals(b);
        public static bool operator <(Guid left, Guid right) => left.CompareTo(right) < 0;
        public static bool operator <=(Guid left, Guid right) => left.CompareTo(right) <= 0;
        public static bool operator >(Guid left, Guid right) => left.CompareTo(right) > 0;
        public static bool operator >=(Guid left, Guid right) => left.CompareTo(right) >= 0;

        // ── Formatting ───────────────────────────────────────────────────────────

        public override string ToString() => ToString("D", null);
        public string ToString(string format) => ToString(format, null);
        public string ToString(string format, IFormatProvider provider)
        {
            ulong lo = DisplayLo;
            ulong hi = DisplayHi;
            char fmt = string.IsNullOrEmpty(format) ? 'D' : format[0];
            if (fmt == 'n' || fmt == 'N')
            {
                byte[] buf = new byte[32];
                WriteHex(buf, 0, lo, 16);
                WriteHex(buf, 16, hi, 16);
                return RuntimeHelpers.StringFromBytes(buf, 32);
            }
            byte[] dBuf = new byte[36];
            WriteHex(dBuf, 0, lo >> 32, 8);
            dBuf[8] = (byte)'-';
            WriteHex(dBuf, 9, lo >> 16, 4);
            dBuf[13] = (byte)'-';
            WriteHex(dBuf, 14, lo, 4);
            dBuf[18] = (byte)'-';
            WriteHex(dBuf, 19, hi >> 48, 4);
            dBuf[23] = (byte)'-';
            WriteHex(dBuf, 24, hi, 12);
            string core = RuntimeHelpers.StringFromBytes(dBuf, 36);
            if (fmt == 'B' || fmt == 'b') return "{" + core + "}";
            if (fmt == 'P' || fmt == 'p') return "(" + core + ")";
            return core;
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default)
        {
            string s = ToString(format.Length > 0 ? new string(format) : "D", null);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default)
        {
            string s = ToString(format.Length > 0 ? new string(format) : "D", null);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        private static void WriteHex(byte[] buf, int offset, ulong val, int digits)
        {
            for (int i = digits - 1; i >= 0; i--)
            {
                int nibble = (int)(val & 0xFUL);
                buf[offset + i] = (byte)(nibble < 10 ? ('0' + nibble) : ('a' + nibble - 10));
                val >>= 4;
            }
        }

        // ── Parsing ──────────────────────────────────────────────────────────────

        public static Guid Parse(string input) => Parse(input, null);
        public static Guid Parse(string s, IFormatProvider provider)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s, provider, out Guid r)) throw new FormatException("Unrecognized Guid format.");
            return r;
        }
        public static Guid Parse(ReadOnlySpan<char> input) => Parse(input, null);
        public static Guid Parse(ReadOnlySpan<char> s, IFormatProvider provider)
        {
            if (!TryParse(s, provider, out Guid r)) throw new FormatException("Unrecognized Guid format.");
            return r;
        }
        public static Guid Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, null);
        public static Guid Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider)
        {
            if (!TryParse(utf8Text, provider, out Guid r)) throw new FormatException("Unrecognized Guid format.");
            return r;
        }

        public static Guid ParseExact(string input, string format)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (!TryParseExact(input, format, out Guid r)) throw new FormatException("Unrecognized Guid format.");
            return r;
        }
        public static Guid ParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format)
        {
            if (!TryParseExact(input, format, out Guid r)) throw new FormatException("Unrecognized Guid format.");
            return r;
        }

        public static bool TryParse(string input, out Guid result) => TryParse(input, null, out result);
        public static bool TryParse(string s, IFormatProvider provider, out Guid result)
        {
            if (string.IsNullOrEmpty(s)) { result = Empty; return false; }
            return TryParse(s.AsSpan(), provider, out result);
        }
        public static bool TryParse(ReadOnlySpan<char> input, out Guid result) => TryParse(input, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out Guid result) => TryParse(utf8Text, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out Guid result)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParse(new ReadOnlySpan<char>(buf), provider, out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out Guid result)
        {
            result = Empty;
            string str = new string(s).Trim();
            if (str.Length == 38 && ((str[0] == '{' && str[37] == '}') || (str[0] == '(' && str[37] == ')')))
                str = str.Substring(1, 36);

            char[] hex = new char[32];
            int h = 0;
            if (str.Length == 36)
            {
                if (str[8] != '-' || str[13] != '-' || str[18] != '-' || str[23] != '-') return false;
                for (int i = 0; i < 36; i++)
                {
                    if (i == 8 || i == 13 || i == 18 || i == 23) continue;
                    hex[h++] = str[i];
                }
            }
            else if (str.Length == 32)
            {
                for (int i = 0; i < 32; i++) hex[h++] = str[i];
            }
            else
            {
                return false;
            }

            ulong lo = 0, hi = 0;
            for (int i = 0; i < 16; i++)
            {
                int v = HexVal(hex[i]);
                if (v < 0) return false;
                lo = (lo << 4) | (ulong)(uint)v;
            }
            for (int i = 16; i < 32; i++)
            {
                int v = HexVal(hex[i]);
                if (v < 0) return false;
                hi = (hi << 4) | (ulong)(uint)v;
            }
            result = new Guid(lo, hi);
            return true;
        }

        public static bool TryParseExact(string input, string format, out Guid result) => TryParse(input, out result);
        public static bool TryParseExact(ReadOnlySpan<char> input, ReadOnlySpan<char> format, out Guid result) => TryParse(input, out result);

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
