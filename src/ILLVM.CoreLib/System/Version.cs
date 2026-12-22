using System;

namespace System
{
    /// <summary>表示程序集、操作系统或公共语言运行时的版本号（对齐 .NET 11 System.Version）。</summary>
    public sealed class Version : IComparable<Version>, IEquatable<Version>
    {
        public int Major { get; }
        public int Minor { get; }
        public int Build { get; }
        public int Revision { get; }

        public short MajorRevision => (short)(Revision >> 16);
        public short MinorRevision => (short)(Revision & 0xFFFF);

        public Version()
        {
            Major = 0;
            Minor = 0;
            Build = -1;
            Revision = -1;
        }

        public Version(int major, int minor)
        {
            if (major < 0) throw new ArgumentOutOfRangeException("major");
            if (minor < 0) throw new ArgumentOutOfRangeException("minor");
            Major = major;
            Minor = minor;
            Build = -1;
            Revision = -1;
        }

        public Version(int major, int minor, int build)
        {
            if (major < 0) throw new ArgumentOutOfRangeException("major");
            if (minor < 0) throw new ArgumentOutOfRangeException("minor");
            if (build < 0) throw new ArgumentOutOfRangeException("build");
            Major = major;
            Minor = minor;
            Build = build;
            Revision = -1;
        }

        public Version(int major, int minor, int build, int revision)
        {
            if (major < 0) throw new ArgumentOutOfRangeException("major");
            if (minor < 0) throw new ArgumentOutOfRangeException("minor");
            if (build < 0) throw new ArgumentOutOfRangeException("build");
            if (revision < 0) throw new ArgumentOutOfRangeException("revision");
            Major = major;
            Minor = minor;
            Build = build;
            Revision = revision;
        }

        public Version(string version)
        {
            Version parsed = Parse(version);
            Major = parsed.Major;
            Minor = parsed.Minor;
            Build = parsed.Build;
            Revision = parsed.Revision;
        }

        public static Version Parse(string input)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (!TryParse(input.AsSpan(), out Version v)) throw new FormatException("Invalid Version format.");
            return v;
        }

        public static Version Parse(ReadOnlySpan<char> input)
        {
            if (!TryParse(input, out Version v)) throw new FormatException("Invalid Version format.");
            return v;
        }

        public static Version Parse(ReadOnlySpan<byte> utf8Input)
        {
            if (!TryParse(utf8Input, out Version v)) throw new FormatException("Invalid Version format.");
            return v;
        }

        public static bool TryParse(string input, out Version result)
        {
            if (input == null) { result = null; return false; }
            return TryParse(input.AsSpan(), out result);
        }

        public static bool TryParse(ReadOnlySpan<char> input, out Version result)
        {
            result = null;
            if (input.Length == 0) return false;
            int idx = 0;
            if (!TryParseComponent(input, ref idx, out int maj)) return false;
            if (idx >= input.Length || input[idx] != '.') return false;
            idx++;
            if (!TryParseComponent(input, ref idx, out int min)) return false;
            if (idx == input.Length) { result = new Version(maj, min); return true; }
            if (input[idx] != '.') return false;
            idx++;
            if (!TryParseComponent(input, ref idx, out int bld)) return false;
            if (idx == input.Length) { result = new Version(maj, min, bld); return true; }
            if (input[idx] != '.') return false;
            idx++;
            if (!TryParseComponent(input, ref idx, out int rev)) return false;
            if (idx != input.Length) return false;
            result = new Version(maj, min, bld, rev);
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Input, out Version result)
        {
            result = null;
            if (utf8Input.Length == 0) return false;
            int idx = 0;
            if (!TryParseComponentUtf8(utf8Input, ref idx, out int maj)) return false;
            if (idx >= utf8Input.Length || utf8Input[idx] != (byte)'.') return false;
            idx++;
            if (!TryParseComponentUtf8(utf8Input, ref idx, out int min)) return false;
            if (idx == utf8Input.Length) { result = new Version(maj, min); return true; }
            if (utf8Input[idx] != (byte)'.') return false;
            idx++;
            if (!TryParseComponentUtf8(utf8Input, ref idx, out int bld)) return false;
            if (idx == utf8Input.Length) { result = new Version(maj, min, bld); return true; }
            if (utf8Input[idx] != (byte)'.') return false;
            idx++;
            if (!TryParseComponentUtf8(utf8Input, ref idx, out int rev)) return false;
            if (idx != utf8Input.Length) return false;
            result = new Version(maj, min, bld, rev);
            return true;
        }

        private static bool TryParseComponent(ReadOnlySpan<char> input, ref int index, out int value)
        {
            value = 0;
            int start = index;
            long acc = 0;
            while (index < input.Length)
            {
                char c = input[index];
                if (c < '0' || c > '9') break;
                acc = acc * 10 + (c - '0');
                if (acc > int.MaxValue) return false;
                index++;
            }
            if (index == start) return false;
            value = (int)acc;
            return true;
        }

        private static bool TryParseComponentUtf8(ReadOnlySpan<byte> input, ref int index, out int value)
        {
            value = 0;
            int start = index;
            long acc = 0;
            while (index < input.Length)
            {
                byte b = input[index];
                if (b < (byte)'0' || b > (byte)'9') break;
                acc = acc * 10 + (b - (byte)'0');
                if (acc > int.MaxValue) return false;
                index++;
            }
            if (index == start) return false;
            value = (int)acc;
            return true;
        }

        public object Clone()
        {
            if (Build == -1) return new Version(Major, Minor);
            if (Revision == -1) return new Version(Major, Minor, Build);
            return new Version(Major, Minor, Build, Revision);
        }

        public int CompareTo(object version)
        {
            if (version == null) return 1;
            if (version is Version v) return CompareTo(v);
            throw new ArgumentException("Object must be of type Version.");
        }

        public int CompareTo(Version value)
        {
            if (value == null) return 1;
            if (Major != value.Major) return Major > value.Major ? 1 : -1;
            if (Minor != value.Minor) return Minor > value.Minor ? 1 : -1;
            if (Build != value.Build) return Build > value.Build ? 1 : -1;
            if (Revision != value.Revision) return Revision > value.Revision ? 1 : -1;
            return 0;
        }

        public override bool Equals(object obj) => Equals(obj as Version);

        public bool Equals(Version obj)
        {
            if (obj == null) return false;
            return Major == obj.Major && Minor == obj.Minor && Build == obj.Build && Revision == obj.Revision;
        }

        public override int GetHashCode()
        {
            int accumulator = 0;
            accumulator |= (Major & 0x0000000F) << 28;
            accumulator |= (Minor & 0x000000FF) << 20;
            accumulator |= (Build & 0x000000FF) << 12;
            accumulator |= (Revision & 0x00000FFF);
            return accumulator;
        }

        private int DefaultFieldCount => Build == -1 ? 2 : (Revision == -1 ? 3 : 4);

        public override string ToString() => ToString(DefaultFieldCount);

        public string ToString(int fieldCount)
        {
            switch (fieldCount)
            {
                case 0: return string.Empty;
                case 1: return Major.ToString();
                case 2: return Major.ToString() + "." + Minor.ToString();
                case 3:
                    if (Build == -1) throw new ArgumentException("Build is undefined.", "fieldCount");
                    return Major.ToString() + "." + Minor.ToString() + "." + Build.ToString();
                case 4:
                    if (Build == -1 || Revision == -1) throw new ArgumentException("Build or Revision is undefined.", "fieldCount");
                    return Major.ToString() + "." + Minor.ToString() + "." + Build.ToString() + "." + Revision.ToString();
                default:
                    throw new ArgumentException("Field count must be between 0 and 4.", "fieldCount");
            }
        }

        public bool TryFormat(Span<char> destination, out int charsWritten)
            => TryFormat(destination, DefaultFieldCount, out charsWritten);

        public bool TryFormat(Span<char> destination, int fieldCount, out int charsWritten)
        {
            if ((uint)fieldCount > 4) throw new ArgumentException("Field count must be between 0 and 4.", "fieldCount");
            if (fieldCount >= 3 && Build == -1) throw new ArgumentException("Build is undefined.", "fieldCount");
            if (fieldCount == 4 && Revision == -1) throw new ArgumentException("Revision is undefined.", "fieldCount");

            string s = ToString(fieldCount);
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten)
            => TryFormat(utf8Destination, DefaultFieldCount, out bytesWritten);

        public bool TryFormat(Span<byte> utf8Destination, int fieldCount, out int bytesWritten)
        {
            if ((uint)fieldCount > 4) throw new ArgumentException("Field count must be between 0 and 4.", "fieldCount");
            if (fieldCount >= 3 && Build == -1) throw new ArgumentException("Build is undefined.", "fieldCount");
            if (fieldCount == 4 && Revision == -1) throw new ArgumentException("Revision is undefined.", "fieldCount");

            string s = ToString(fieldCount);
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static bool operator ==(Version v1, Version v2)
        {
            if ((object)v1 == null) return (object)v2 == null;
            return v1.Equals(v2);
        }

        public static bool operator !=(Version v1, Version v2) => !(v1 == v2);
        public static bool operator <(Version v1, Version v2) => v1 != null && v1.CompareTo(v2) < 0;
        public static bool operator <=(Version v1, Version v2) => v1 == null || v1.CompareTo(v2) <= 0;
        public static bool operator >(Version v1, Version v2) => v2 < v1;
        public static bool operator >=(Version v1, Version v2) => v2 <= v1;
    }
}
