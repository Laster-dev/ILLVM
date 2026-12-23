using System.Numerics;

namespace System.Runtime.Intrinsics
{
    public readonly struct Vector128<T> where T : struct
    {
        internal readonly ulong _e0;
        internal readonly ulong _e1;

        public static int Count => 16 / SizeOfT();
        public static Vector128<T> Zero => default;
        public static Vector128<T> AllBitsSet => new Vector128<T>(ulong.MaxValue, ulong.MaxValue);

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
    }

    public readonly struct Vector256<T> where T : struct
    {
        internal readonly Vector128<T> _lower;
        internal readonly Vector128<T> _upper;

        public static int Count => Vector128<T>.Count * 2;
        public static Vector256<T> Zero => default;
        public static Vector256<T> AllBitsSet => new Vector256<T>(Vector128<T>.AllBitsSet, Vector128<T>.AllBitsSet);

        internal Vector256(Vector128<T> lower, Vector128<T> upper) { _lower = lower; _upper = upper; }

        public Vector128<T> GetLower() => _lower;
        public Vector128<T> GetUpper() => _upper;
        public T GetElement(int index)
        {
            int half = Vector128<T>.Count;
            return index < half ? _lower.GetElement(index) : _upper.GetElement(index - half);
        }
    }

    public static class Vector128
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

    public static class Vector256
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
    public static class X86Base { public static bool IsSupported => true; }

    public static class Sse
    {
        public static bool IsSupported => true;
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
    }

    public static unsafe class Sse2
    {
        public static bool IsSupported => true;
        public static Vector128<byte> LoadVector128(byte* address) => new Vector128<byte>(*(ulong*)address, *(ulong*)(address + 8));
        public static Vector128<short> LoadVector128(short* address) => new Vector128<short>(*(ulong*)address, *(ulong*)(address + 4));
        public static Vector128<int> LoadVector128(int* address) => new Vector128<int>(*(ulong*)address, *(ulong*)(address + 2));
        public static Vector128<uint> LoadVector128(uint* address) => new Vector128<uint>(*(ulong*)address, *(ulong*)(address + 2));
        public static void Store(byte* address, Vector128<byte> source) { *(ulong*)address = source._e0; *(ulong*)(address + 8) = source._e1; }
        public static void Store(short* address, Vector128<short> source) { *(ulong*)address = source._e0; *(ulong*)(address + 4) = source._e1; }
        public static void Store(int* address, Vector128<int> source) { *(ulong*)address = source._e0; *(ulong*)(address + 2) = source._e1; }
        public static void Store(uint* address, Vector128<uint> source) { *(ulong*)address = source._e0; *(ulong*)(address + 2) = source._e1; }
        public static Vector128<byte> Or(Vector128<byte> left, Vector128<byte> right) => new Vector128<byte>(left._e0 | right._e0, left._e1 | right._e1);
        public static Vector128<byte> And(Vector128<byte> left, Vector128<byte> right) => new Vector128<byte>(left._e0 & right._e0, left._e1 & right._e1);
        public static Vector128<int> Add(Vector128<int> left, Vector128<int> right) => Vector128.Add(left, right);
        public static Vector128<int> Subtract(Vector128<int> left, Vector128<int> right)
            => Vector128.Create(
                left.GetElement(0) - right.GetElement(0),
                left.GetElement(1) - right.GetElement(1),
                left.GetElement(2) - right.GetElement(2),
                left.GetElement(3) - right.GetElement(3));
        public static Vector128<double> Add(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) + right.GetElement(0), left.GetElement(1) + right.GetElement(1));
        public static Vector128<double> Multiply(Vector128<double> left, Vector128<double> right)
            => Vector128.Create(left.GetElement(0) * right.GetElement(0), left.GetElement(1) * right.GetElement(1));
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

    public static class Sse3 { public static bool IsSupported => false; }

    public static class Ssse3
    {
        public static bool IsSupported => false;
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

    public static class Sse41 { public static bool IsSupported => false; }
    public static class Sse42 { public static bool IsSupported => false; }

    public static class Avx
    {
        public static bool IsSupported => false;
        public static Vector256<float> Add(Vector256<float> left, Vector256<float> right) => Vector256.Add(left, right);
        public static Vector256<float> Multiply(Vector256<float> left, Vector256<float> right) => Vector256.Multiply(left, right);
    }

    public static class Avx2
    {
        public static bool IsSupported => false;
        public static Vector256<int> Add(Vector256<int> left, Vector256<int> right)
            => Vector256.Create(Vector128.Add(left._lower, right._lower), Vector128.Add(left._upper, right._upper));
    }

    public static class Fma
    {
        public static bool IsSupported => false;
        public static Vector128<float> MultiplyAdd(Vector128<float> a, Vector128<float> b, Vector128<float> c)
            => Vector128.Add(Vector128.Multiply(a, b), c);
    }

    public static class Popcnt
    {
        public static bool IsSupported => true;
        public static uint PopCount(uint value) => (uint)BitOperations.PopCount(value);
        public static ulong PopCount(ulong value) => (ulong)BitOperations.PopCount(value);
    }

    public static class Lzcnt
    {
        public static bool IsSupported => true;
        public static uint LeadingZeroCount(uint value) => (uint)BitOperations.LeadingZeroCount(value);
        public static ulong LeadingZeroCount(ulong value) => (ulong)BitOperations.LeadingZeroCount(value);
    }

    public static class Bmi1
    {
        public static bool IsSupported => true;
        public static uint TrailingZeroCount(uint value) => (uint)BitOperations.TrailingZeroCount(value);
        public static uint ResetLowestSetBit(uint value) => value & (value - 1u);
    }

    public static class Bmi2 { public static bool IsSupported => false; }
}

namespace System.Runtime.Intrinsics.Arm
{
    public static class ArmBase { public static bool IsSupported => false; }
    public static class AdvSimd { public static bool IsSupported => false; }
}

namespace System.Reflection
{
    public abstract class Assembly
    {
        private static readonly RuntimeAssembly s_executing = new RuntimeAssembly();
        public static Assembly GetExecutingAssembly() => s_executing;
        public virtual string FullName => string.Empty;
        public virtual IO.Stream GetManifestResourceStream(string name)
        {
            byte[] data = Runtime.CompilerServices.CompilerIntrinsics.GetEmbeddedResourceBytes(name);
            return data != null ? new IO.MemoryStream(data, false) : null;
        }
    }

    internal sealed class RuntimeAssembly : Assembly { }
}
