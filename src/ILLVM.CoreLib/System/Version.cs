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
            if (!TryParse(input, out Version v)) throw new FormatException("Invalid Version format.");
            return v;
        }

        public static bool TryParse(string input, out Version result)
        {
            result = null;
            if (string.IsNullOrEmpty(input)) return false;
            string[] parts = input.Split('.');
            if (parts.Length < 2 || parts.Length > 4) return false;
            if (!int.TryParse(parts[0], out int maj) || maj < 0) return false;
            if (!int.TryParse(parts[1], out int min) || min < 0) return false;
            if (parts.Length == 2) { result = new Version(maj, min); return true; }
            if (!int.TryParse(parts[2], out int bld) || bld < 0) return false;
            if (parts.Length == 3) { result = new Version(maj, min, bld); return true; }
            if (!int.TryParse(parts[3], out int rev) || rev < 0) return false;
            result = new Version(maj, min, bld, rev);
            return true;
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

        public bool Equals(Version obj)
        {
            if (obj == null) return false;
            return Major == obj.Major && Minor == obj.Minor && Build == obj.Build && Revision == obj.Revision;
        }

        public override string ToString()
        {
            if (Build == -1) return Major.ToString() + "." + Minor.ToString();
            if (Revision == -1) return Major.ToString() + "." + Minor.ToString() + "." + Build.ToString();
            return Major.ToString() + "." + Minor.ToString() + "." + Build.ToString() + "." + Revision.ToString();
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
