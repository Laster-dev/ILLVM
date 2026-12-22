using System.Runtime.CompilerServices;

namespace System
{
    /// <summary>标准 .NET 11 增量哈希组合器（零装箱泛型 HashCode.Combine / Add / ToHashCode）。</summary>
    public struct HashCode
    {
        private uint _acc;
        private bool _init;

        private void Mix(int hash)
        {
            if (!_init)
            {
                _acc = 2166136261u;
                _init = true;
            }
            _acc = (_acc ^ (uint)hash) * 16777619u;
        }

        public void Add<T>(T value) => Mix(CompilerIntrinsics.GenericGetHashCode(value));
        public void Add<T>(T value, Collections.Generic.IEqualityComparer<T> comparer)
            => Mix(comparer != null ? comparer.GetHashCode(value) : CompilerIntrinsics.GenericGetHashCode(value));

        public void AddBytes(ReadOnlySpan<byte> value)
        {
            for (int i = 0; i < value.Length; i++) Mix(value[i]);
        }

        public int ToHashCode() => _init ? (int)_acc : 0;

        public static int Combine<T1>(T1 value1)
        {
            var hc = new HashCode();
            hc.Add(value1);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2>(T1 value1, T2 value2)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3); hc.Add(value4);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3); hc.Add(value4); hc.Add(value5);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3); hc.Add(value4); hc.Add(value5); hc.Add(value6);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6, T7>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3); hc.Add(value4); hc.Add(value5); hc.Add(value6); hc.Add(value7);
            return hc.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6, T7, T8>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8)
        {
            var hc = new HashCode();
            hc.Add(value1); hc.Add(value2); hc.Add(value3); hc.Add(value4); hc.Add(value5); hc.Add(value6); hc.Add(value7); hc.Add(value8);
            return hc.ToHashCode();
        }

        public override int GetHashCode() => throw new NotSupportedException("HashCode is a mutable struct and should not be compared with other HashCodes. Use ToHashCode to retrieve the computed hash code.");
        public override bool Equals(object obj) => throw new NotSupportedException("HashCode is a mutable struct and should not be compared with other HashCodes.");
    }
}
