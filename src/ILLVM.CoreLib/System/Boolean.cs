namespace System
{
    /// <summary>表示布尔值（100% 对齐 .NET 11 System.Boolean，零装箱）。</summary>
    public struct Boolean : IComparable<bool>, IEquatable<bool>
    {
        public static readonly string TrueString = "True";
        public static readonly string FalseString = "False";

        public TypeCode GetTypeCode() => TypeCode.Boolean;
        public int CompareTo(bool value) => this == value ? 0 : (this ? 1 : -1);
        public bool Equals(bool obj) => this == obj;
        public override int GetHashCode() => this ? 1 : 0;

        public override string ToString() => this ? TrueString : FalseString;
        public string ToString(IFormatProvider provider) => ToString();

        public bool TryFormat(Span<char> destination, out int charsWritten)
        {
            string s = this ? TrueString : FalseString;
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public static bool Parse(string value)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (!TryParse(value, out bool r)) throw new FormatException("String was not recognized as a valid Boolean.");
            return r;
        }

        public static bool Parse(ReadOnlySpan<char> value)
        {
            if (!TryParse(value, out bool r)) throw new FormatException("String was not recognized as a valid Boolean.");
            return r;
        }

        public static bool TryParse(string value, out bool result)
        {
            result = false;
            if (value == null) return false;
            string t = value.Trim();
            if (string.Equals(t, TrueString, StringComparison.OrdinalIgnoreCase)) { result = true; return true; }
            if (string.Equals(t, FalseString, StringComparison.OrdinalIgnoreCase)) { result = false; return true; }
            return false;
        }

        public static bool TryParse(ReadOnlySpan<char> value, out bool result)
            => TryParse(new string(value), out result);
    }
}
