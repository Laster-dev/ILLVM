namespace System
{
    /// <summary>IEEE 754 半精度（16 位）浮点数。</summary>
    public readonly struct Half
    {
        internal readonly ushort _value;
        internal Half(ushort value) { _value = value; }
    }

    /// <summary>128 位有符号整数。</summary>
    public readonly struct Int128
    {
        private readonly ulong _lower;
        private readonly ulong _upper;

        public Int128(ulong upper, ulong lower)
        {
            _upper = upper;
            _lower = lower;
        }

        internal ulong Lower => _lower;
        internal ulong Upper => _upper;
    }

    /// <summary>128 位无符号整数。</summary>
    public readonly struct UInt128
    {
        private readonly ulong _lower;
        private readonly ulong _upper;

        public UInt128(ulong upper, ulong lower)
        {
            _upper = upper;
            _lower = lower;
        }

        internal ulong Lower => _lower;
        internal ulong Upper => _upper;
    }
}

namespace System.Numerics
{
    /// <summary>Brain Floating Point (16 位 bfloat16) 数值类型。</summary>
    public readonly struct BFloat16
    {
        internal readonly ushort _value;
        internal BFloat16(ushort value) { _value = value; }
    }
}
