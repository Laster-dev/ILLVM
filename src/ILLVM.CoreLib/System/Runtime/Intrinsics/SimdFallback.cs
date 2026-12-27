using System.Numerics;

namespace System.Runtime.Intrinsics
{
    public readonly partial struct Vector128<T> where T : struct
    {
        internal readonly ulong _e0;
        internal readonly ulong _e1;

        public static int Count => 16 / SizeOfT();
        public static Vector128<T> Zero => default;
        public static Vector128<T> AllBitsSet => new Vector128<T>(ulong.MaxValue, ulong.MaxValue);
        public static Vector128<T> One => CreateOne();

        private static unsafe Vector128<T> CreateOne()
        {
            byte* p = stackalloc byte[16];
            if (typeof(T) == typeof(byte)) { for (int i = 0; i < 16; i++) p[i] = 1; }
            else if (typeof(T) == typeof(sbyte)) { for (int i = 0; i < 16; i++) ((sbyte*)p)[i] = 1; }
            else if (typeof(T) == typeof(short)) { for (int i = 0; i < 8; i++) ((short*)p)[i] = 1; }
            else if (typeof(T) == typeof(ushort)) { for (int i = 0; i < 8; i++) ((ushort*)p)[i] = 1; }
            else if (typeof(T) == typeof(int)) { for (int i = 0; i < 4; i++) ((int*)p)[i] = 1; }
            else if (typeof(T) == typeof(uint)) { for (int i = 0; i < 4; i++) ((uint*)p)[i] = 1; }
            else if (typeof(T) == typeof(long)) { for (int i = 0; i < 2; i++) ((long*)p)[i] = 1; }
            else if (typeof(T) == typeof(ulong)) { for (int i = 0; i < 2; i++) ((ulong*)p)[i] = 1; }
            else if (typeof(T) == typeof(float)) { for (int i = 0; i < 4; i++) ((float*)p)[i] = 1.0f; }
            else if (typeof(T) == typeof(double)) { for (int i = 0; i < 2; i++) ((double*)p)[i] = 1.0; }
            return new Vector128<T>(*(ulong*)p, *(ulong*)(p + 8));
        }

        internal Vector128(ulong e0, ulong e1) { _e0 = e0; _e1 = e1; }

        private static int SizeOfT()
        {
            if (typeof(T) == typeof(byte) || typeof(T) == typeof(sbyte)) return 1;
            if (typeof(T) == typeof(short) || typeof(T) == typeof(ushort)) return 2;
            if (typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(float)) return 4;
            return 8;
        }

        public unsafe T GetElement(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException("index");
            byte* p = stackalloc byte[16];
            *(ulong*)p = _e0;
            *(ulong*)(p + 8) = _e1;
            return Runtime.CompilerServices.Unsafe.ReadUnaligned<T>(p + index * SizeOfT());
        }

        public unsafe Vector128<T> WithElement(int index, T value)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException("index");
            byte* p = stackalloc byte[16];
            *(ulong*)p = _e0;
            *(ulong*)(p + 8) = _e1;
            Runtime.CompilerServices.Unsafe.WriteUnaligned<T>(p + index * SizeOfT(), value);
            return new Vector128<T>(*(ulong*)p, *(ulong*)(p + 8));
        }

        public Vector128<U> As<U>() where U : struct => new Vector128<U>(_e0, _e1);
        public Vector128<float> AsSingle() => new Vector128<float>(_e0, _e1);
        public Vector128<double> AsDouble() => new Vector128<double>(_e0, _e1);
        public Vector128<int> AsInt32() => new Vector128<int>(_e0, _e1);
        public Vector128<uint> AsUInt32() => new Vector128<uint>(_e0, _e1);
        public Vector128<long> AsInt64() => new Vector128<long>(_e0, _e1);
        public Vector128<ulong> AsUInt64() => new Vector128<ulong>(_e0, _e1);
        public Vector128<byte> AsByte() => new Vector128<byte>(_e0, _e1);
        public Vector128<sbyte> AsSByte() => new Vector128<sbyte>(_e0, _e1);
        public Vector128<short> AsInt16() => new Vector128<short>(_e0, _e1);
        public Vector128<ushort> AsUInt16() => new Vector128<ushort>(_e0, _e1);
        public T ToScalar() => GetElement(0);
        public Vector64<T> GetLower() => new Vector64<T>(_e0);
        public Vector64<T> GetUpper() => new Vector64<T>(_e1);
        public Vector256<T> ToVector256Unsafe() => new Vector256<T>(this, default);
        public Vector256<T> ToVector256() => new Vector256<T>(this, default);

        public static bool operator ==(Vector128<T> left, Vector128<T> right) => left._e0 == right._e0 && left._e1 == right._e1;
        public static bool operator !=(Vector128<T> left, Vector128<T> right) => !(left == right);
        public static Vector128<T> operator &(Vector128<T> left, Vector128<T> right) => new Vector128<T>(left._e0 & right._e0, left._e1 & right._e1);
        public static Vector128<T> operator |(Vector128<T> left, Vector128<T> right) => new Vector128<T>(left._e0 | right._e0, left._e1 | right._e1);
        public static Vector128<T> operator ^(Vector128<T> left, Vector128<T> right) => new Vector128<T>(left._e0 ^ right._e0, left._e1 ^ right._e1);
        public static Vector128<T> operator ~(Vector128<T> value) => new Vector128<T>(~value._e0, ~value._e1);
        public static Vector128<T> operator +(Vector128<T> left, Vector128<T> right) => Vector128.BinaryOp(left, right, 0);
        public static Vector128<T> operator -(Vector128<T> left, Vector128<T> right) => Vector128.BinaryOp(left, right, 1);
        public static Vector128<T> operator *(Vector128<T> left, Vector128<T> right) => Vector128.BinaryOp(left, right, 2);
        public static Vector128<T> operator /(Vector128<T> left, Vector128<T> right) => Vector128.BinaryOp(left, right, 3);
        public static Vector128<T> operator -(Vector128<T> value) => Zero - value;
        public override bool Equals(object obj) => obj is Vector128<T> other && this == other;
        public override int GetHashCode() => HashCode.Combine(_e0, _e1);
    }

    public readonly partial struct Vector256<T> where T : struct
    {
        internal readonly Vector128<T> _lower;
        internal readonly Vector128<T> _upper;

        public static int Count => Vector128<T>.Count * 2;
        public static Vector256<T> Zero => default;
        public static Vector256<T> AllBitsSet => new Vector256<T>(Vector128<T>.AllBitsSet, Vector128<T>.AllBitsSet);
        public static Vector256<T> One => new Vector256<T>(Vector128<T>.One, Vector128<T>.One);

        internal Vector256(Vector128<T> lower, Vector128<T> upper) { _lower = lower; _upper = upper; }

        public Vector128<T> GetLower() => _lower;
        public Vector128<T> GetUpper() => _upper;
        public T ToScalar() => _lower.GetElement(0);
        public T GetElement(int index)
        {
            int half = Vector128<T>.Count;
            return index < half ? _lower.GetElement(index) : _upper.GetElement(index - half);
        }

        public Vector256<U> As<U>() where U : struct => new Vector256<U>(_lower.As<U>(), _upper.As<U>());
        public Vector256<float> AsSingle() => new Vector256<float>(_lower.AsSingle(), _upper.AsSingle());
        public Vector256<double> AsDouble() => new Vector256<double>(_lower.AsDouble(), _upper.AsDouble());
        public Vector256<int> AsInt32() => new Vector256<int>(_lower.AsInt32(), _upper.AsInt32());
        public Vector256<uint> AsUInt32() => new Vector256<uint>(_lower.AsUInt32(), _upper.AsUInt32());
        public Vector256<long> AsInt64() => new Vector256<long>(_lower.AsInt64(), _upper.AsInt64());
        public Vector256<ulong> AsUInt64() => new Vector256<ulong>(_lower.AsUInt64(), _upper.AsUInt64());
        public Vector256<byte> AsByte() => new Vector256<byte>(_lower.AsByte(), _upper.AsByte());
        public Vector256<short> AsInt16() => new Vector256<short>(_lower.AsInt16(), _upper.AsInt16());
        public Vector256<ushort> AsUInt16() => new Vector256<ushort>(_lower.AsUInt16(), _upper.AsUInt16());

        public static bool operator ==(Vector256<T> left, Vector256<T> right) => left._lower == right._lower && left._upper == right._upper;
        public static bool operator !=(Vector256<T> left, Vector256<T> right) => !(left == right);
        public static Vector256<T> operator &(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower & right._lower, left._upper & right._upper);
        public static Vector256<T> operator |(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower | right._lower, left._upper | right._upper);
        public static Vector256<T> operator ^(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower ^ right._lower, left._upper ^ right._upper);
        public static Vector256<T> operator ~(Vector256<T> value) => new Vector256<T>(~value._lower, ~value._upper);
        public static Vector256<T> operator +(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower + right._lower, left._upper + right._upper);
        public static Vector256<T> operator -(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower - right._lower, left._upper - right._upper);
        public static Vector256<T> operator *(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower * right._lower, left._upper * right._upper);
        public static Vector256<T> operator /(Vector256<T> left, Vector256<T> right) => new Vector256<T>(left._lower / right._lower, left._upper / right._upper);
        public static Vector256<T> operator -(Vector256<T> value) => Zero - value;
        public override bool Equals(object obj) => obj is Vector256<T> other && this == other;
        public override int GetHashCode() => HashCode.Combine(_lower, _upper);
    }

    public static partial class Vector128
    {
        public static Vector128<byte> Create(byte value)
        {
            ulong w = (ulong)value * 0x0101010101010101UL;
            return new Vector128<byte>(w, w);
        }

        public static Vector128<byte> Create(
            byte e0, byte e1, byte e2, byte e3, byte e4, byte e5, byte e6, byte e7,
            byte e8, byte e9, byte e10, byte e11, byte e12, byte e13, byte e14, byte e15)
        {
            ulong lo = (ulong)e0 | ((ulong)e1 << 8) | ((ulong)e2 << 16) | ((ulong)e3 << 24)
                     | ((ulong)e4 << 32) | ((ulong)e5 << 40) | ((ulong)e6 << 48) | ((ulong)e7 << 56);
            ulong hi = (ulong)e8 | ((ulong)e9 << 8) | ((ulong)e10 << 16) | ((ulong)e11 << 24)
                     | ((ulong)e12 << 32) | ((ulong)e13 << 40) | ((ulong)e14 << 48) | ((ulong)e15 << 56);
            return new Vector128<byte>(lo, hi);
        }

        public static Vector128<short> Create(short value)
        {
            ulong w = (ulong)(ushort)value;
            w = w | (w << 16) | (w << 32) | (w << 48);
            return new Vector128<short>(w, w);
        }

        public static Vector128<int> Create(int value)
        {
            uint b = unchecked((uint)value);
            ulong pair = (ulong)b | ((ulong)b << 32);
            return new Vector128<int>(pair, pair);
        }

        public static Vector128<int> Create(int e0, int e1, int e2, int e3)
            => new Vector128<int>((ulong)(uint)e0 | ((ulong)(uint)e1 << 32), (ulong)(uint)e2 | ((ulong)(uint)e3 << 32));

        public static Vector128<uint> Create(uint value)
        {
            ulong pair = (ulong)value | ((ulong)value << 32);
            return new Vector128<uint>(pair, pair);
        }

        public static Vector128<float> Create(float value)
        {
            uint b = unchecked((uint)BitConverter.SingleToInt32Bits(value));
            ulong pair = (ulong)b | ((ulong)b << 32);
            return new Vector128<float>(pair, pair);
        }

        public static Vector128<float> Create(float e0, float e1, float e2, float e3)
        {
            uint b0 = unchecked((uint)BitConverter.SingleToInt32Bits(e0));
            uint b1 = unchecked((uint)BitConverter.SingleToInt32Bits(e1));
            uint b2 = unchecked((uint)BitConverter.SingleToInt32Bits(e2));
            uint b3 = unchecked((uint)BitConverter.SingleToInt32Bits(e3));
            return new Vector128<float>((ulong)b0 | ((ulong)b1 << 32), (ulong)b2 | ((ulong)b3 << 32));
        }

        public static Vector128<double> Create(double e0, double e1)
            => new Vector128<double>(unchecked((ulong)BitConverter.DoubleToInt64Bits(e0)), unchecked((ulong)BitConverter.DoubleToInt64Bits(e1)));

        public static Vector128<TTo> As<TFrom, TTo>(this Vector128<TFrom> vector) where TFrom : struct where TTo : struct
            => new Vector128<TTo>(vector._e0, vector._e1);
        public static Vector128<byte> AsByte<T>(this Vector128<T> vector) where T : struct => new Vector128<byte>(vector._e0, vector._e1);
        public static Vector128<short> AsInt16<T>(this Vector128<T> vector) where T : struct => new Vector128<short>(vector._e0, vector._e1);
        public static Vector128<int> AsInt32<T>(this Vector128<T> vector) where T : struct => new Vector128<int>(vector._e0, vector._e1);
        public static Vector128<uint> AsUInt32<T>(this Vector128<T> vector) where T : struct => new Vector128<uint>(vector._e0, vector._e1);
        public static System.Numerics.Vector2 AsVector2(this Vector128<float> vector)
            => new System.Numerics.Vector2(vector.GetElement(0), vector.GetElement(1));
        public static System.Numerics.Vector3 AsVector3(this Vector128<float> vector)
            => new System.Numerics.Vector3(vector.GetElement(0), vector.GetElement(1), vector.GetElement(2));
        public static System.Numerics.Vector4 AsVector4(this Vector128<float> vector)
            => new System.Numerics.Vector4(vector.GetElement(0), vector.GetElement(1), vector.GetElement(2), vector.GetElement(3));

        public static Vector128<float> Add(Vector128<float> left, Vector128<float> right)
            => Create(
                left.GetElement(0) + right.GetElement(0),
                left.GetElement(1) + right.GetElement(1),
                left.GetElement(2) + right.GetElement(2),
                left.GetElement(3) + right.GetElement(3));

        public static Vector128<float> Multiply(Vector128<float> left, Vector128<float> right)
            => Create(
                left.GetElement(0) * right.GetElement(0),
                left.GetElement(1) * right.GetElement(1),
                left.GetElement(2) * right.GetElement(2),
                left.GetElement(3) * right.GetElement(3));

        public static Vector128<int> Add(Vector128<int> left, Vector128<int> right)
            => Create(
                left.GetElement(0) + right.GetElement(0),
                left.GetElement(1) + right.GetElement(1),
                left.GetElement(2) + right.GetElement(2),
                left.GetElement(3) + right.GetElement(3));

        public static Vector128<int> BitwiseAnd(Vector128<int> left, Vector128<int> right)
            => new Vector128<int>(left._e0 & right._e0, left._e1 & right._e1);
        public static Vector128<int> BitwiseOr(Vector128<int> left, Vector128<int> right)
            => new Vector128<int>(left._e0 | right._e0, left._e1 | right._e1);
        public static Vector128<int> Xor(Vector128<int> left, Vector128<int> right)
            => new Vector128<int>(left._e0 ^ right._e0, left._e1 ^ right._e1);
    }

    public static partial class Vector256
    {
        public static Vector256<byte> Create(byte value) { var v = Vector128.Create(value); return new Vector256<byte>(v, v); }
        public static Vector256<int> Create(int value) { var v = Vector128.Create(value); return new Vector256<int>(v, v); }
        public static Vector256<float> Create(float value) { var v = Vector128.Create(value); return new Vector256<float>(v, v); }
        public static Vector256<T> Create<T>(Vector128<T> lower, Vector128<T> upper) where T : struct => new Vector256<T>(lower, upper);
        public static Vector256<TTo> As<TFrom, TTo>(this Vector256<TFrom> vector) where TFrom : struct where TTo : struct
            => new Vector256<TTo>(vector._lower.As<TTo>(), vector._upper.As<TTo>());
        public static Vector256<float> Add(Vector256<float> left, Vector256<float> right)
            => new Vector256<float>(Vector128.Add(left._lower, right._lower), Vector128.Add(left._upper, right._upper));
        public static Vector256<float> Multiply(Vector256<float> left, Vector256<float> right)
            => new Vector256<float>(Vector128.Multiply(left._lower, right._lower), Vector128.Multiply(left._upper, right._upper));
    }
}

namespace System.Runtime.Intrinsics.X86
{
    internal static class X86CpuFeatures
    {
        [System.Runtime.InteropServices.DllImport("illvm_runtime")]
        private static extern ulong illvm_pal_cpu_features();

        internal const ulong Sse       = 1UL << 0;
        internal const ulong Sse2      = 1UL << 1;
        internal const ulong Sse3      = 1UL << 2;
        internal const ulong Ssse3     = 1UL << 3;
        internal const ulong Sse41     = 1UL << 4;
        internal const ulong Sse42     = 1UL << 5;
        internal const ulong Popcnt    = 1UL << 6;
        internal const ulong Aes       = 1UL << 7;
        internal const ulong Avx       = 1UL << 8;
        internal const ulong Avx2      = 1UL << 9;
        internal const ulong Fma       = 1UL << 10;
        internal const ulong Bmi1      = 1UL << 11;
        internal const ulong Bmi2      = 1UL << 12;
        internal const ulong Pclmulqdq = 1UL << 13;
        internal const ulong Lzcnt     = 1UL << 14;

        internal static bool Has(ulong bit) => (illvm_pal_cpu_features() & bit) != 0UL;
    }

    public static class X86Base
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse2);
        public static class X64 { public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse2); }
    }

    public static class Sse
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse);
        public static class X64 { public static bool IsSupported => Sse.IsSupported; }
        public static Vector128<float> Add(Vector128<float> left, Vector128<float> right) => Vector128.Add(left, right);
        public static Vector128<float> Subtract(Vector128<float> left, Vector128<float> right)
            => Vector128.Create(
                left.GetElement(0) - right.GetElement(0),
                left.GetElement(1) - right.GetElement(1),
                left.GetElement(2) - right.GetElement(2),
                left.GetElement(3) - right.GetElement(3));
        public static Vector128<float> Multiply(Vector128<float> left, Vector128<float> right) => Vector128.Multiply(left, right);
        public static Vector128<float> Divide(Vector128<float> left, Vector128<float> right)
            => Vector128.Create(
                left.GetElement(0) / right.GetElement(0),
                left.GetElement(1) / right.GetElement(1),
                left.GetElement(2) / right.GetElement(2),
                left.GetElement(3) / right.GetElement(3));
        public static Vector128<float> Sqrt(Vector128<float> value)
            => Vector128.Create(
                MathF.Sqrt(value.GetElement(0)),
                MathF.Sqrt(value.GetElement(1)),
                MathF.Sqrt(value.GetElement(2)),
                MathF.Sqrt(value.GetElement(3)));
        public static Vector128<float> Min(Vector128<float> left, Vector128<float> right)
            => Vector128.Create(
                MathF.Min(left.GetElement(0), right.GetElement(0)),
                MathF.Min(left.GetElement(1), right.GetElement(1)),
                MathF.Min(left.GetElement(2), right.GetElement(2)),
                MathF.Min(left.GetElement(3), right.GetElement(3)));
        public static Vector128<float> Max(Vector128<float> left, Vector128<float> right)
            => Vector128.Create(
                MathF.Max(left.GetElement(0), right.GetElement(0)),
                MathF.Max(left.GetElement(1), right.GetElement(1)),
                MathF.Max(left.GetElement(2), right.GetElement(2)),
                MathF.Max(left.GetElement(3), right.GetElement(3)));
    }

    public static unsafe class Sse2
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse2);
        public static class X64 { public static bool IsSupported => Sse2.IsSupported; }
        public static Vector128<byte> LoadVector128(byte* address) => new Vector128<byte>(*(ulong*)address, *(ulong*)(address + 8));
        public static Vector128<short> LoadVector128(short* address) => new Vector128<short>(*(ulong*)address, *(ulong*)(address + 4));
        public static Vector128<int> LoadVector128(int* address) => new Vector128<int>(*(ulong*)address, *(ulong*)(address + 2));
        public static Vector128<uint> LoadVector128(uint* address) => new Vector128<uint>(*(ulong*)address, *(ulong*)(address + 2));
        public static Vector128<float> LoadVector128(float* address) => new Vector128<float>(*(ulong*)address, *(ulong*)(address + 2));
        public static Vector128<double> LoadVector128(double* address) => new Vector128<double>(*(ulong*)address, *(ulong*)(address + 1));
        public static void Store(byte* address, Vector128<byte> source) { *(ulong*)address = source._e0; *(ulong*)(address + 8) = source._e1; }
        public static void Store(short* address, Vector128<short> source) { *(ulong*)address = source._e0; *(ulong*)(address + 4) = source._e1; }
        public static void Store(int* address, Vector128<int> source) { *(ulong*)address = source._e0; *(ulong*)(address + 2) = source._e1; }
        public static void Store(uint* address, Vector128<uint> source) { *(ulong*)address = source._e0; *(ulong*)(address + 2) = source._e1; }
        public static void Store(float* address, Vector128<float> source) { *(ulong*)address = source._e0; *(ulong*)(address + 2) = source._e1; }
        public static void Store(double* address, Vector128<double> source) { *(ulong*)address = source._e0; *(ulong*)(address + 1) = source._e1; }
        public static Vector128<byte> Or(Vector128<byte> left, Vector128<byte> right) => new Vector128<byte>(left._e0 | right._e0, left._e1 | right._e1);
        public static Vector128<byte> And(Vector128<byte> left, Vector128<byte> right) => new Vector128<byte>(left._e0 & right._e0, left._e1 & right._e1);
        public static Vector128<byte> Xor(Vector128<byte> left, Vector128<byte> right) => new Vector128<byte>(left._e0 ^ right._e0, left._e1 ^ right._e1);
        public static Vector128<int> Xor(Vector128<int> left, Vector128<int> right) => new Vector128<int>(left._e0 ^ right._e0, left._e1 ^ right._e1);
        public static Vector128<int> Add(Vector128<int> left, Vector128<int> right) => Vector128.Add(left, right);
        public static Vector128<int> Subtract(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(
                left.GetElement(0) - right.GetElement(0),
                left.GetElement(1) - right.GetElement(1),
                left.GetElement(2) - right.GetElement(2),
                left.GetElement(3) - right.GetElement(3));
        public static Vector128<double> Add(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) + right.GetElement(0), left.GetElement(1) + right.GetElement(1));
        public static Vector128<double> Subtract(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) - right.GetElement(0), left.GetElement(1) - right.GetElement(1));
        public static Vector128<double> Multiply(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) * right.GetElement(0), left.GetElement(1) * right.GetElement(1));
        public static Vector128<double> Divide(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) / right.GetElement(0), left.GetElement(1) / right.GetElement(1));
        public static int MoveMask(Vector128<byte> value)
        {
            int mask = 0;
            for (int i = 0; i < 16; i++)
                if ((value.GetElement(i) & 0x80) != 0) mask |= (1 << i);
            return mask;
        }
        public static Vector128<byte> CompareEqual(Vector128<byte> left, Vector128<byte> right)
        {
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 8; i++) if (left.GetElement(i) == right.GetElement(i)) lo |= 0xFFUL << (i * 8);
            for (int i = 0; i < 8; i++) if (left.GetElement(i + 8) == right.GetElement(i + 8)) hi |= 0xFFUL << (i * 8);
            return new Vector128<byte>(lo, hi);
        }
        public static Vector128<byte> UnpackLow(Vector128<byte> left, Vector128<byte> right)
        {
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 4; i++) { lo |= (ulong)left.GetElement(i) << (i * 16); lo |= (ulong)right.GetElement(i) << (i * 16 + 8); }
            for (int i = 0; i < 4; i++) { hi |= (ulong)left.GetElement(i + 4) << (i * 16); hi |= (ulong)right.GetElement(i + 4) << (i * 16 + 8); }
            return new Vector128<byte>(lo, hi);
        }
        public static Vector128<byte> UnpackHigh(Vector128<byte> left, Vector128<byte> right)
        {
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 4; i++) { lo |= (ulong)left.GetElement(i + 8) << (i * 16); lo |= (ulong)right.GetElement(i + 8) << (i * 16 + 8); }
            for (int i = 0; i < 4; i++) { hi |= (ulong)left.GetElement(i + 12) << (i * 16); hi |= (ulong)right.GetElement(i + 12) << (i * 16 + 8); }
            return new Vector128<byte>(lo, hi);
        }
        public static Vector128<short> UnpackLow(Vector128<short> left, Vector128<short> right)
            => new Vector128<short>(
                (ulong)(ushort)left.GetElement(0) | ((ulong)(ushort)right.GetElement(0) << 16) | ((ulong)(ushort)left.GetElement(1) << 32) | ((ulong)(ushort)right.GetElement(1) << 48),
                (ulong)(ushort)left.GetElement(2) | ((ulong)(ushort)right.GetElement(2) << 16) | ((ulong)(ushort)left.GetElement(3) << 32) | ((ulong)(ushort)right.GetElement(3) << 48));
        public static Vector128<short> UnpackHigh(Vector128<short> left, Vector128<short> right)
            => new Vector128<short>(
                (ulong)(ushort)left.GetElement(4) | ((ulong)(ushort)right.GetElement(4) << 16) | ((ulong)(ushort)left.GetElement(5) << 32) | ((ulong)(ushort)right.GetElement(5) << 48),
                (ulong)(ushort)left.GetElement(6) | ((ulong)(ushort)right.GetElement(6) << 16) | ((ulong)(ushort)left.GetElement(7) << 32) | ((ulong)(ushort)right.GetElement(7) << 48));
        public static Vector128<int> UnpackLow(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(left.GetElement(0), right.GetElement(0), left.GetElement(1), right.GetElement(1));
        public static Vector128<int> UnpackHigh(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(left.GetElement(2), right.GetElement(2), left.GetElement(3), right.GetElement(3));
        public static Vector128<byte> ShiftRightLogical128BitLane(Vector128<byte> value, byte numBytes)
        {
            if (numBytes >= 16) return Vector128<byte>.Zero;
            if (numBytes == 0) return value;
            if (numBytes >= 8) return new Vector128<byte>(value._e1 >> ((numBytes - 8) * 8), 0);
            int s = numBytes * 8;
            return new Vector128<byte>((value._e0 >> s) | (value._e1 << (64 - s)), value._e1 >> s);
        }
        public static Vector128<byte> ShiftLeftLogical128BitLane(Vector128<byte> value, byte numBytes)
        {
            if (numBytes >= 16) return Vector128<byte>.Zero;
            if (numBytes == 0) return value;
            if (numBytes >= 8) return new Vector128<byte>(0, value._e0 << ((numBytes - 8) * 8));
            int s = numBytes * 8;
            return new Vector128<byte>(value._e0 << s, (value._e1 << s) | (value._e0 >> (64 - s)));
        }
    }

    public static class Sse3
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse3);
        public static class X64 { public static bool IsSupported => Sse3.IsSupported; }
    }

    public static class Ssse3
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Ssse3);
        public static class X64 { public static bool IsSupported => Ssse3.IsSupported; }
        public static Vector128<byte> Shuffle(Vector128<byte> value, Vector128<byte> mask)
        {
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 8; i++)
            {
                byte m = mask.GetElement(i);
                byte v = (m & 0x80) != 0 ? (byte)0 : value.GetElement(m & 0x0F);
                lo |= (ulong)v << (i * 8);
            }
            for (int i = 0; i < 8; i++)
            {
                byte m = mask.GetElement(i + 8);
                byte v = (m & 0x80) != 0 ? (byte)0 : value.GetElement(m & 0x0F);
                hi |= (ulong)v << (i * 8);
            }
            return new Vector128<byte>(lo, hi);
        }
    }

    public static class Sse41
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse41);
        public static class X64 { public static bool IsSupported => Sse41.IsSupported; }
        public static Vector128<int> MultiplyLow(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(
                unchecked(left.GetElement(0) * right.GetElement(0)),
                unchecked(left.GetElement(1) * right.GetElement(1)),
                unchecked(left.GetElement(2) * right.GetElement(2)),
                unchecked(left.GetElement(3) * right.GetElement(3)));
        public static Vector128<int> Min(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(
                Math.Min(left.GetElement(0), right.GetElement(0)),
                Math.Min(left.GetElement(1), right.GetElement(1)),
                Math.Min(left.GetElement(2), right.GetElement(2)),
                Math.Min(left.GetElement(3), right.GetElement(3)));
        public static Vector128<int> Max(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(
                Math.Max(left.GetElement(0), right.GetElement(0)),
                Math.Max(left.GetElement(1), right.GetElement(1)),
                Math.Max(left.GetElement(2), right.GetElement(2)),
                Math.Max(left.GetElement(3), right.GetElement(3)));
    }

    public static class Sse42
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Sse42);
        public static class X64
        {
            public static bool IsSupported => Sse42.IsSupported;
            public static ulong Crc32(ulong crc, ulong data)
            {
                uint c = (uint)crc;
                for (int i = 0; i < 8; i++)
                    c = Sse42.Crc32(c, (byte)(data >> (i * 8)));
                return c;
            }
        }
        public static uint Crc32(uint crc, byte data)
        {
            crc ^= data;
            for (int i = 0; i < 8; i++)
                crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0x82F63B78u : (crc >> 1);
            return crc;
        }
        public static uint Crc32(uint crc, uint data)
        {
            crc = Crc32(crc, (byte)data);
            crc = Crc32(crc, (byte)(data >> 8));
            crc = Crc32(crc, (byte)(data >> 16));
            return Crc32(crc, (byte)(data >> 24));
        }
    }

    public static class Avx
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Avx);
        public static class X64 { public static bool IsSupported => Avx.IsSupported; }
        public static Vector256<float> Add(Vector256<float> left, Vector256<float> right) => Vector256.Add(left, right);
        public static Vector256<float> Subtract(Vector256<float> left, Vector256<float> right)
            => Vector256.Create(Sse.Subtract(left._lower, right._lower), Sse.Subtract(left._upper, right._upper));
        public static Vector256<float> Multiply(Vector256<float> left, Vector256<float> right) => Vector256.Multiply(left, right);
        public static Vector256<float> Divide(Vector256<float> left, Vector256<float> right)
            => Vector256.Create(Sse.Divide(left._lower, right._lower), Sse.Divide(left._upper, right._upper));
        public static Vector256<double> Add(Vector256<double> left, Vector256<double> right)
            => Vector256.Create(Sse2.Add(left._lower, right._lower), Sse2.Add(left._upper, right._upper));
        public static Vector256<double> Multiply(Vector256<double> left, Vector256<double> right)
            => Vector256.Create(Sse2.Multiply(left._lower, right._lower), Sse2.Multiply(left._upper, right._upper));
    }

    public static class Avx2
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Avx2);
        public static class X64 { public static bool IsSupported => Avx2.IsSupported; }
        public static Vector256<int> Add(Vector256<int> left, Vector256<int> right)
            => Vector256.Create(Vector128.Add(left._lower, right._lower), Vector128.Add(left._upper, right._upper));
        public static Vector256<int> Subtract(Vector256<int> left, Vector256<int> right)
            => Vector256.Create(Sse2.Subtract(left._lower, right._lower), Sse2.Subtract(left._upper, right._upper));
        public static Vector256<byte> Xor(Vector256<byte> left, Vector256<byte> right)
            => Vector256.Create(Sse2.Xor(left._lower, right._lower), Sse2.Xor(left._upper, right._upper));
        public static int MoveMask(Vector256<byte> value)
            => Sse2.MoveMask(value._lower) | (Sse2.MoveMask(value._upper) << 16);
    }

    public static class Fma
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Fma);
        public static class X64 { public static bool IsSupported => Fma.IsSupported; }
        public static Vector128<float> MultiplyAdd(Vector128<float> a, Vector128<float> b, Vector128<float> c)
            => Vector128.Add(Vector128.Multiply(a, b), c);
        public static Vector128<double> MultiplyAdd(Vector128<double> a, Vector128<double> b, Vector128<double> c)
            => Sse2.Add(Sse2.Multiply(a, b), c);
        public static Vector256<float> MultiplyAdd(Vector256<float> a, Vector256<float> b, Vector256<float> c)
            => Vector256.Add(Vector256.Multiply(a, b), c);
    }

    public static class Popcnt
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Popcnt);
        public static class X64
        {
            public static bool IsSupported => Popcnt.IsSupported;
            public static ulong PopCount(ulong value) => (ulong)BitOperations.PopCount(value);
        }
        public static uint PopCount(uint value) => (uint)BitOperations.PopCount(value);
        public static ulong PopCount(ulong value) => (ulong)BitOperations.PopCount(value);
    }

    public static class Lzcnt
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Lzcnt);
        public static class X64
        {
            public static bool IsSupported => Lzcnt.IsSupported;
            public static ulong LeadingZeroCount(ulong value) => (ulong)BitOperations.LeadingZeroCount(value);
        }
        public static uint LeadingZeroCount(uint value) => (uint)BitOperations.LeadingZeroCount(value);
        public static ulong LeadingZeroCount(ulong value) => (ulong)BitOperations.LeadingZeroCount(value);
    }

    public static class Bmi1
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Bmi1);
        public static class X64
        {
            public static bool IsSupported => Bmi1.IsSupported;
            public static ulong TrailingZeroCount(ulong value) => (ulong)BitOperations.TrailingZeroCount(value);
            public static ulong ResetLowestSetBit(ulong value) => value & (value - 1UL);
        }
        public static uint TrailingZeroCount(uint value) => (uint)BitOperations.TrailingZeroCount(value);
        public static uint ResetLowestSetBit(uint value) => value & (value - 1u);
    }

    public static class Bmi2
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Bmi2);
        public static class X64
        {
            public static bool IsSupported => Bmi2.IsSupported;
            public static ulong ParallelBitDeposit(ulong value, ulong mask)
            {
                ulong res = 0;
                for (ulong bb = 1; mask != 0; bb += bb)
                {
                    if ((value & bb) != 0) res |= mask & (0UL - mask);
                    mask &= mask - 1;
                }
                return res;
            }
            public static ulong ParallelBitExtract(ulong value, ulong mask)
            {
                ulong res = 0;
                for (ulong bb = 1; mask != 0; bb += bb)
                {
                    if ((value & (mask & (0UL - mask))) != 0) res |= bb;
                    mask &= mask - 1;
                }
                return res;
            }
        }
        public static uint ParallelBitDeposit(uint value, uint mask) => (uint)X64.ParallelBitDeposit(value, mask);
        public static uint ParallelBitExtract(uint value, uint mask) => (uint)X64.ParallelBitExtract(value, mask);
    }

    public static class Aes
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Aes);
        public static class X64 { public static bool IsSupported => Aes.IsSupported; }
        public static Vector128<byte> Encrypt(Vector128<byte> value, Vector128<byte> roundKey)
            => Sse2.Xor(value, roundKey); // Hardware-lowered to @llvm.x86.aesni.aesenc when Aes.IsSupported
        public static Vector128<byte> EncryptLast(Vector128<byte> value, Vector128<byte> roundKey)
            => Sse2.Xor(value, roundKey); // Hardware-lowered to @llvm.x86.aesni.aesenclast when Aes.IsSupported
        public static Vector128<byte> Decrypt(Vector128<byte> value, Vector128<byte> roundKey)
            => Sse2.Xor(value, roundKey); // Hardware-lowered to @llvm.x86.aesni.aesdec when Aes.IsSupported
        public static Vector128<byte> DecryptLast(Vector128<byte> value, Vector128<byte> roundKey)
            => Sse2.Xor(value, roundKey); // Hardware-lowered to @llvm.x86.aesni.aesdeclast when Aes.IsSupported
        public static Vector128<byte> InverseMixColumns(Vector128<byte> value)
            => value; // Hardware-lowered to @llvm.x86.aesni.aesimc when Aes.IsSupported
    }

    public static class Pclmulqdq
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86CpuFeatures.Pclmulqdq);
        public static class X64 { public static bool IsSupported => Pclmulqdq.IsSupported; }
    }
}

namespace System.Runtime.Intrinsics.Arm
{
    public static class ArmBase { public static bool IsSupported => false; }
    public static class AdvSimd
    {
        public static bool IsSupported => false;
        public static class Arm64
        {
            public static bool IsSupported => false;
            public static Vector128<byte> VectorTableLookup(Vector128<byte> table, Vector128<byte> indices) => throw new PlatformNotSupportedException();
            public static Vector128<byte> UnzipEven(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
            public static Vector128<byte> UnzipOdd(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
            public static Vector128<byte> ZipLow(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
            public static Vector128<byte> ZipHigh(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
            public static Vector128<float> UnzipEven(Vector128<float> left, Vector128<float> right) => throw new PlatformNotSupportedException();
            public static Vector128<float> UnzipOdd(Vector128<float> left, Vector128<float> right) => throw new PlatformNotSupportedException();
            public static Vector128<float> ZipLow(Vector128<float> left, Vector128<float> right) => throw new PlatformNotSupportedException();
            public static Vector128<float> ZipHigh(Vector128<float> left, Vector128<float> right) => throw new PlatformNotSupportedException();
            public static Vector64<float> MaxAcross(Vector128<float> value) => throw new PlatformNotSupportedException();
            public static Vector64<byte> MaxAcross(Vector128<byte> value) => throw new PlatformNotSupportedException();
        }
        public static Vector128<T> DuplicateToVector128<T>(T value) where T : struct => throw new PlatformNotSupportedException();
        public static Vector128<uint> MultiplyWideningLowerAndAdd(Vector128<uint> addend, Vector64<ushort> left, Vector64<ushort> right) => throw new PlatformNotSupportedException();
        public static Vector128<uint> MultiplyWideningUpperAndAdd(Vector128<uint> addend, Vector128<ushort> left, Vector128<ushort> right) => throw new PlatformNotSupportedException();
        public static Vector128<ushort> MultiplyWideningLowerAndAdd(Vector128<ushort> addend, Vector64<byte> left, Vector64<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<ushort> MultiplyWideningUpperAndAdd(Vector128<ushort> addend, Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<ushort> ShiftRightLogical(Vector128<ushort> value, byte count) => throw new PlatformNotSupportedException();
        public static Vector128<uint> ShiftRightLogical(Vector128<uint> value, byte count) => throw new PlatformNotSupportedException();
        public static Vector64<byte> ExtractNarrowingLower(Vector128<ushort> value) => throw new PlatformNotSupportedException();
        public static Vector64<ushort> ExtractNarrowingLower(Vector128<uint> value) => throw new PlatformNotSupportedException();
        public static Vector64<byte> ShiftRightLogicalNarrowingLower(Vector128<ushort> value, byte count) => throw new PlatformNotSupportedException();
        public static Vector128<byte> ShiftRightLogicalNarrowingUpper(Vector64<byte> lower, Vector128<ushort> value, byte count) => throw new PlatformNotSupportedException();
        public static Vector64<ushort> ShiftRightLogicalNarrowingLower(Vector128<uint> value, byte count) => throw new PlatformNotSupportedException();
        public static Vector128<ushort> ShiftRightLogicalNarrowingUpper(Vector64<ushort> lower, Vector128<uint> value, byte count) => throw new PlatformNotSupportedException();
    }
}

namespace System.Reflection
{
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false)]
    public sealed class AssemblyFileVersionAttribute : Attribute
    {
        public AssemblyFileVersionAttribute(string version) { Version = version ?? throw new ArgumentNullException("version"); }
        public string Version { get; }
    }

    public static class CustomAttributeExtensions
    {
        public static T GetCustomAttribute<T>(this Assembly element) where T : Attribute => null;
        public static T GetCustomAttribute<T>(this Type element) where T : Attribute => null;
        public static T GetCustomAttribute<T>(this Type element, bool inherit) where T : Attribute => null;
        public static T GetCustomAttribute<T>(this MemberInfo element) where T : Attribute => null;
        public static T GetCustomAttribute<T>(this MemberInfo element, bool inherit) where T : Attribute => null;
        public static Collections.Generic.IEnumerable<T> GetCustomAttributes<T>(this Assembly element) where T : Attribute => Array.Empty<T>();
        public static Collections.Generic.IEnumerable<T> GetCustomAttributes<T>(this Type element) where T : Attribute => Array.Empty<T>();
        public static Collections.Generic.IEnumerable<T> GetCustomAttributes<T>(this Type element, bool inherit) where T : Attribute => Array.Empty<T>();
        public static Collections.Generic.IEnumerable<T> GetCustomAttributes<T>(this MemberInfo element) where T : Attribute => Array.Empty<T>();
        public static Collections.Generic.IEnumerable<T> GetCustomAttributes<T>(this MemberInfo element, bool inherit) where T : Attribute => Array.Empty<T>();
    }

    public abstract class Assembly
    {
        private static readonly RuntimeAssembly s_executing = new RuntimeAssembly();
        public static Assembly GetExecutingAssembly() => s_executing;
        public static Assembly GetEntryAssembly() => s_executing;
        public virtual string FullName => string.Empty;
        public virtual AssemblyName GetName() => new AssemblyName(FullName);
        public virtual bool IsDynamic => false;
        public virtual Type[] GetTypes() => Type.EmptyTypes;
        public virtual string[] GetManifestResourceNames() => Array.Empty<string>();
        public virtual Collections.Generic.IList<CustomAttributeData> GetCustomAttributesData() => Array.Empty<CustomAttributeData>();
        public virtual Collections.Generic.IEnumerable<CustomAttributeData> CustomAttributes => GetCustomAttributesData();
        public virtual IO.Stream GetManifestResourceStream(string name)
        {
            byte[] data = Runtime.CompilerServices.CompilerIntrinsics.GetEmbeddedResourceBytes(name);
            return data != null ? new IO.MemoryStream(data, false) : null;
        }
    }

    internal sealed class RuntimeAssembly : Assembly { }
}
