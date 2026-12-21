using System;

namespace System.Globalization
{
    /// <summary>提供有关特定区域性的信息（与原版 .NET System.Globalization.CultureInfo 对齐）。</summary>
    public class CultureInfo : IFormatProvider
    {
        private readonly string _name;
        private static CultureInfo s_invariant;

        public CultureInfo(string name)
        {
            _name = name ?? "";
        }

        public string Name => _name;

        public static CultureInfo InvariantCulture
        {
            get
            {
                if (s_invariant == null) s_invariant = new CultureInfo("");
                return s_invariant;
            }
        }

        public static CultureInfo CurrentCulture => InvariantCulture;
    }
}
