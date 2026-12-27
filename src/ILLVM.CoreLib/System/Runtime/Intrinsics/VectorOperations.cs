#pragma warning disable CS8500
using System.Numerics;
using System.Runtime.CompilerServices;

namespace System.Runtime.Intrinsics
{
    public readonly struct Vector64<T> where T : struct
    {
        internal readonly ulong _e0;
        public static int Count => 8 / SizeOfT();
        public static Vector64<T> Zero => default;
        internal Vector64(ulong e0) { _e0 = e0; }
        public unsafe T ToScalar()
        {
            ulong v = _e0;
            return Unsafe.ReadUnaligned<T>(&v);
        }
        public Vector64<byte> AsByte() => new Vector64<byte>(_e0);
        public Vector64<int> AsInt32() => new Vector64<int>(_e0);
        public Vector64<uint> AsUInt32() => new Vector64<uint>(_e0);
        public Vector64<float> AsSingle() => new Vector64<float>(_e0);
        private static int SizeOfT()
        {
            if (typeof(T) == typeof(byte) || typeof(T) == typeof(sbyte)) return 1;
            if (typeof(T) == typeof(short) || typeof(T) == typeof(ushort)) return 2;
            if (typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(float)) return 4;
            return 8;
        }
    }

    public static partial class Vector128
    {
        public static bool IsHardwareAccelerated => X86.Sse2.IsSupported;

        public static Vector128<ushort> Create(ushort value)
        {
            ulong w = value;
            w = w | (w << 16) | (w << 32) | (w << 48);
            return new Vector128<ushort>(w, w);
        }

        public static Vector128<ushort> Create(ushort e0, ushort e1, ushort e2, ushort e3, ushort e4, ushort e5, ushort e6, ushort e7)
            => new Vector128<ushort>(
                (ulong)e0 | ((ulong)e1 << 16) | ((ulong)e2 << 32) | ((ulong)e3 << 48),
                (ulong)e4 | ((ulong)e5 << 16) | ((ulong)e6 << 32) | ((ulong)e7 << 48));

        public static Vector128<short> Create(short e0, short e1, short e2, short e3, short e4, short e5, short e6, short e7)
            => new Vector128<short>(
                (ulong)(ushort)e0 | ((ulong)(ushort)e1 << 16) | ((ulong)(ushort)e2 << 32) | ((ulong)(ushort)e3 << 48),
                (ulong)(ushort)e4 | ((ulong)(ushort)e5 << 16) | ((ulong)(ushort)e6 << 32) | ((ulong)(ushort)e7 << 48));

        public static Vector128<uint> Create(uint e0, uint e1, uint e2, uint e3)
            => new Vector128<uint>((ulong)e0 | ((ulong)e1 << 32), (ulong)e2 | ((ulong)e3 << 32));

        public static Vector128<long> Create(long value)
            => new Vector128<long>(unchecked((ulong)value), unchecked((ulong)value));

        public static Vector128<ulong> Create(ulong value)
            => new Vector128<ulong>(value, value);

        public static Vector128<double> Create(double value)
        {
            ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
            return new Vector128<double>(bits, bits);
        }

        public static Vector128<T> CreateScalarUnsafe<T>(T value) where T : struct
            => Vector128<T>.Zero.WithElement(0, value);

        public static unsafe Vector128<T> Load<T>(T* source) where T : struct
            => new Vector128<T>(*(ulong*)source, *(ulong*)((byte*)source + 8));

        public static unsafe Vector128<T> LoadUnsafe<T>(ref readonly T source) where T : struct
        {
            ref byte b = ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in source));
            return new Vector128<T>(Unsafe.ReadUnaligned<ulong>(ref b), Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref b, 8)));
        }

        public static unsafe Vector128<T> LoadUnsafe<T>(ref readonly T source, nuint elementOffset) where T : struct
        {
            ref T shifted = ref Unsafe.Add(ref Unsafe.AsRef(in source), elementOffset);
            return LoadUnsafe(in shifted);
        }

        public static unsafe void Store<T>(this Vector128<T> source, T* destination) where T : struct
        {
            *(ulong*)destination = source._e0;
            *(ulong*)((byte*)destination + 8) = source._e1;
        }

        public static void StoreUnsafe<T>(this Vector128<T> source, ref T destination) where T : struct
        {
            ref byte b = ref Unsafe.As<T, byte>(ref destination);
            Unsafe.WriteUnaligned(ref b, source._e0);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref b, 8), source._e1);
        }

        public static void StoreUnsafe<T>(this Vector128<T> source, ref T destination, nuint elementOffset) where T : struct
            => StoreUnsafe(source, ref Unsafe.Add(ref destination, elementOffset));

        public static Vector128<float> AsVector128(this Vector4 value)
            => Create(value.X, value.Y, value.Z, value.W);

        public static Vector128<float> AsVector128(this Vector3 value)
            => Create(value.X, value.Y, value.Z, 0f);

        public static Vector128<float> AsVector128(this Vector2 value)
            => Create(value.X, value.Y, 0f, 0f);

        public static Vector128<T> ConditionalSelect<T>(Vector128<T> condition, Vector128<T> left, Vector128<T> right) where T : struct
            => new Vector128<T>((left._e0 & condition._e0) | (right._e0 & ~condition._e0), (left._e1 & condition._e1) | (right._e1 & ~condition._e1));

        public static Vector128<float> ConvertToSingle(Vector128<int> value)
            => Create((float)value.GetElement(0), (float)value.GetElement(1), (float)value.GetElement(2), (float)value.GetElement(3));

        public static Vector128<float> ConvertToSingle(Vector128<uint> value)
            => Create((float)value.GetElement(0), (float)value.GetElement(1), (float)value.GetElement(2), (float)value.GetElement(3));

        public static Vector128<int> ConvertToInt32(Vector128<float> value)
            => Create((int)value.GetElement(0), (int)value.GetElement(1), (int)value.GetElement(2), (int)value.GetElement(3));

        public static Vector128<uint> ConvertToUInt32(Vector128<float> value)
            => Create((uint)value.GetElement(0), (uint)value.GetElement(1), (uint)value.GetElement(2), (uint)value.GetElement(3));

        public static Vector128<ushort> Narrow(Vector128<uint> lower, Vector128<uint> upper)
            => Create((ushort)lower.GetElement(0), (ushort)lower.GetElement(1), (ushort)lower.GetElement(2), (ushort)lower.GetElement(3),
                      (ushort)upper.GetElement(0), (ushort)upper.GetElement(1), (ushort)upper.GetElement(2), (ushort)upper.GetElement(3));

        public static Vector128<short> Narrow(Vector128<int> lower, Vector128<int> upper)
            => Create((short)lower.GetElement(0), (short)lower.GetElement(1), (short)lower.GetElement(2), (short)lower.GetElement(3),
                      (short)upper.GetElement(0), (short)upper.GetElement(1), (short)upper.GetElement(2), (short)upper.GetElement(3));

        public static unsafe Vector128<byte> Narrow(Vector128<ushort> lower, Vector128<ushort> upper)
        {
            byte* r = stackalloc byte[16];
            for (int i = 0; i < 8; i++) r[i] = (byte)lower.GetElement(i);
            for (int i = 0; i < 8; i++) r[8 + i] = (byte)upper.GetElement(i);
            return new Vector128<byte>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static unsafe Vector128<ushort> WidenLower(Vector128<byte> source)
        {
            ushort* r = stackalloc ushort[8];
            for (int i = 0; i < 8; i++) r[i] = source.GetElement(i);
            return new Vector128<ushort>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static unsafe Vector128<ushort> WidenUpper(Vector128<byte> source)
        {
            ushort* r = stackalloc ushort[8];
            for (int i = 0; i < 8; i++) r[i] = source.GetElement(8 + i);
            return new Vector128<ushort>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector128<uint> WidenLower(Vector128<ushort> source)
            => Create((uint)source.GetElement(0), (uint)source.GetElement(1), (uint)source.GetElement(2), (uint)source.GetElement(3));

        public static Vector128<uint> WidenUpper(Vector128<ushort> source)
            => Create((uint)source.GetElement(4), (uint)source.GetElement(5), (uint)source.GetElement(6), (uint)source.GetElement(7));

        public static Vector128<int> WidenLower(Vector128<short> source)
            => Create((int)source.GetElement(0), (int)source.GetElement(1), (int)source.GetElement(2), (int)source.GetElement(3));

        public static Vector128<int> WidenUpper(Vector128<short> source)
            => Create((int)source.GetElement(4), (int)source.GetElement(5), (int)source.GetElement(6), (int)source.GetElement(7));

        public static Vector128<T> Shuffle<T>(Vector128<T> vector, Vector128<int> indices) where T : struct
        {
            int c = Vector128<T>.Count;
            Vector128<T> res = default;
            for (int i = 0; i < c; i++)
            {
                int idx = indices.GetElement(i);
                res = res.WithElement(i, (uint)idx < (uint)c ? vector.GetElement(idx) : default);
            }
            return res;
        }

        public static unsafe Vector128<byte> Shuffle(Vector128<byte> vector, Vector128<byte> indices)
        {
            byte* r = stackalloc byte[16];
            for (int i = 0; i < 16; i++)
            {
                byte idx = indices.GetElement(i);
                r[i] = idx < 16 ? vector.GetElement(idx) : (byte)0;
            }
            return new Vector128<byte>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static Vector128<float> Min(Vector128<float> left, Vector128<float> right)
            => Create(MathF.Min(left.GetElement(0), right.GetElement(0)), MathF.Min(left.GetElement(1), right.GetElement(1)),
                      MathF.Min(left.GetElement(2), right.GetElement(2)), MathF.Min(left.GetElement(3), right.GetElement(3)));

        public static Vector128<float> Max(Vector128<float> left, Vector128<float> right)
            => Create(MathF.Max(left.GetElement(0), right.GetElement(0)), MathF.Max(left.GetElement(1), right.GetElement(1)),
                      MathF.Max(left.GetElement(2), right.GetElement(2)), MathF.Max(left.GetElement(3), right.GetElement(3)));

        public static Vector128<int> Min(Vector128<int> left, Vector128<int> right)
            => Create(Math.Min(left.GetElement(0), right.GetElement(0)), Math.Min(left.GetElement(1), right.GetElement(1)),
                      Math.Min(left.GetElement(2), right.GetElement(2)), Math.Min(left.GetElement(3), right.GetElement(3)));

        public static Vector128<int> Max(Vector128<int> left, Vector128<int> right)
            => Create(Math.Max(left.GetElement(0), right.GetElement(0)), Math.Max(left.GetElement(1), right.GetElement(1)),
                      Math.Max(left.GetElement(2), right.GetElement(2)), Math.Max(left.GetElement(3), right.GetElement(3)));

        public static Vector128<uint> Min(Vector128<uint> left, Vector128<uint> right)
            => Create(Math.Min(left.GetElement(0), right.GetElement(0)), Math.Min(left.GetElement(1), right.GetElement(1)),
                      Math.Min(left.GetElement(2), right.GetElement(2)), Math.Min(left.GetElement(3), right.GetElement(3)));

        public static Vector128<uint> Max(Vector128<uint> left, Vector128<uint> right)
            => Create(Math.Max(left.GetElement(0), right.GetElement(0)), Math.Max(left.GetElement(1), right.GetElement(1)),
                      Math.Max(left.GetElement(2), right.GetElement(2)), Math.Max(left.GetElement(3), right.GetElement(3)));

        public static Vector128<float> Abs(Vector128<float> value)
            => Create(MathF.Abs(value.GetElement(0)), MathF.Abs(value.GetElement(1)), MathF.Abs(value.GetElement(2)), MathF.Abs(value.GetElement(3)));

        public static Vector128<float> Sqrt(Vector128<float> value)
            => Create(MathF.Sqrt(value.GetElement(0)), MathF.Sqrt(value.GetElement(1)), MathF.Sqrt(value.GetElement(2)), MathF.Sqrt(value.GetElement(3)));

        public static Vector128<float> Floor(Vector128<float> value)
            => Create(MathF.Floor(value.GetElement(0)), MathF.Floor(value.GetElement(1)), MathF.Floor(value.GetElement(2)), MathF.Floor(value.GetElement(3)));

        public static Vector128<uint> ShiftLeft(Vector128<uint> value, int shiftCount)
            => Create(value.GetElement(0) << shiftCount, value.GetElement(1) << shiftCount, value.GetElement(2) << shiftCount, value.GetElement(3) << shiftCount);

        public static Vector128<int> ShiftLeft(Vector128<int> value, int shiftCount)
            => Create(value.GetElement(0) << shiftCount, value.GetElement(1) << shiftCount, value.GetElement(2) << shiftCount, value.GetElement(3) << shiftCount);

        public static Vector128<ushort> ShiftLeft(Vector128<ushort> value, int shiftCount)
            => Create((ushort)(value.GetElement(0) << shiftCount), (ushort)(value.GetElement(1) << shiftCount), (ushort)(value.GetElement(2) << shiftCount), (ushort)(value.GetElement(3) << shiftCount),
                      (ushort)(value.GetElement(4) << shiftCount), (ushort)(value.GetElement(5) << shiftCount), (ushort)(value.GetElement(6) << shiftCount), (ushort)(value.GetElement(7) << shiftCount));

        public static Vector128<uint> ShiftRightLogical(Vector128<uint> value, int shiftCount)
            => Create(value.GetElement(0) >> shiftCount, value.GetElement(1) >> shiftCount, value.GetElement(2) >> shiftCount, value.GetElement(3) >> shiftCount);

        public static Vector128<int> ShiftRightLogical(Vector128<int> value, int shiftCount)
            => Create(unchecked((int)((uint)value.GetElement(0) >> shiftCount)), unchecked((int)((uint)value.GetElement(1) >> shiftCount)),
                      unchecked((int)((uint)value.GetElement(2) >> shiftCount)), unchecked((int)((uint)value.GetElement(3) >> shiftCount)));

        public static Vector128<ushort> ShiftRightLogical(Vector128<ushort> value, int shiftCount)
            => Create((ushort)(value.GetElement(0) >> shiftCount), (ushort)(value.GetElement(1) >> shiftCount), (ushort)(value.GetElement(2) >> shiftCount), (ushort)(value.GetElement(3) >> shiftCount),
                      (ushort)(value.GetElement(4) >> shiftCount), (ushort)(value.GetElement(5) >> shiftCount), (ushort)(value.GetElement(6) >> shiftCount), (ushort)(value.GetElement(7) >> shiftCount));

        public static Vector128<T> LessThan<T>(Vector128<T> left, Vector128<T> right) where T : struct => CompareMask(left, right, -2);
        public static Vector128<T> LessThanOrEqual<T>(Vector128<T> left, Vector128<T> right) where T : struct => CompareMask(left, right, -1);
        public static Vector128<T> GreaterThan<T>(Vector128<T> left, Vector128<T> right) where T : struct => CompareMask(left, right, 2);
        public static Vector128<T> GreaterThanOrEqual<T>(Vector128<T> left, Vector128<T> right) where T : struct => CompareMask(left, right, 1);

        public static bool LessThanOrEqualAll<T>(Vector128<T> left, Vector128<T> right) where T : struct
        {
            var m = LessThanOrEqual(left, right);
            return m._e0 == ulong.MaxValue && m._e1 == ulong.MaxValue;
        }

        public static bool GreaterThanOrEqualAll<T>(Vector128<T> left, Vector128<T> right) where T : struct
        {
            var m = GreaterThanOrEqual(left, right);
            return m._e0 == ulong.MaxValue && m._e1 == ulong.MaxValue;
        }

        private static unsafe Vector128<T> CompareMask<T>(Vector128<T> left, Vector128<T> right, int mode) where T : struct
        {
            int c = Vector128<T>.Count;
            byte* r = stackalloc byte[16];
            int elemSize = 16 / c;
            for (int i = 0; i < c; i++)
            {
                int cmp = CompilerIntrinsics.GenericCompare(left.GetElement(i), right.GetElement(i));
                bool hit = mode == -2 ? cmp < 0 : mode == -1 ? cmp <= 0 : mode == 2 ? cmp > 0 : cmp >= 0;
                byte fill = hit ? (byte)0xFF : (byte)0;
                for (int b = 0; b < elemSize; b++) r[i * elemSize + b] = fill;
            }
            return new Vector128<T>(*(ulong*)r, *(ulong*)(r + 8));
        }

        internal static unsafe Vector128<T> BinaryOp<T>(Vector128<T> left, Vector128<T> right, int op) where T : struct
        {
            byte* a = stackalloc byte[16];
            byte* b = stackalloc byte[16];
            byte* r = stackalloc byte[16];
            *(ulong*)a = left._e0; *(ulong*)(a + 8) = left._e1;
            *(ulong*)b = right._e0; *(ulong*)(b + 8) = right._e1;
            if (typeof(T) == typeof(float))
            {
                float* sa = (float*)a; float* sb = (float*)b; float* sr = (float*)r;
                for (int i = 0; i < 4; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(double))
            {
                double* sa = (double*)a; double* sb = (double*)b; double* sr = (double*)r;
                for (int i = 0; i < 2; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(int))
            {
                int* sa = (int*)a; int* sb = (int*)b; int* sr = (int*)r;
                for (int i = 0; i < 4; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(uint))
            {
                uint* sa = (uint*)a; uint* sb = (uint*)b; uint* sr = (uint*)r;
                for (int i = 0; i < 4; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(short))
            {
                short* sa = (short*)a; short* sb = (short*)b; short* sr = (short*)r;
                for (int i = 0; i < 8; i++) sr[i] = (short)(op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i]);
            }
            else if (typeof(T) == typeof(ushort))
            {
                ushort* sa = (ushort*)a; ushort* sb = (ushort*)b; ushort* sr = (ushort*)r;
                for (int i = 0; i < 8; i++) sr[i] = (ushort)(op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i]);
            }
            else if (typeof(T) == typeof(byte))
            {
                for (int i = 0; i < 16; i++) r[i] = (byte)(op == 0 ? a[i] + b[i] : op == 1 ? a[i] - b[i] : op == 2 ? a[i] * b[i] : a[i] / b[i]);
            }
            else if (typeof(T) == typeof(long))
            {
                long* sa = (long*)a; long* sb = (long*)b; long* sr = (long*)r;
                for (int i = 0; i < 2; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(ulong))
            {
                ulong* sa = (ulong*)a; ulong* sb = (ulong*)b; ulong* sr = (ulong*)r;
                for (int i = 0; i < 2; i++) sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            return new Vector128<T>(*(ulong*)r, *(ulong*)(r + 8));
        }
    }

    public static partial class Vector256
    {
        public static bool IsHardwareAccelerated => X86.Avx2.IsSupported;

        public static Vector256<uint> Create(uint value) { var v = Vector128.Create(value); return new Vector256<uint>(v, v); }
        public static Vector256<ushort> Create(ushort value) { var v = Vector128.Create(value); return new Vector256<ushort>(v, v); }
        public static Vector256<short> Create(short value) { var v = Vector128.Create(value); return new Vector256<short>(v, v); }
        public static Vector256<double> Create(double value) { var v = Vector128.Create(value); return new Vector256<double>(v, v); }
        public static Vector256<float> Create(float e0, float e1, float e2, float e3, float e4, float e5, float e6, float e7)
            => new Vector256<float>(Vector128.Create(e0, e1, e2, e3), Vector128.Create(e4, e5, e6, e7));
        public static Vector256<int> Create(int e0, int e1, int e2, int e3, int e4, int e5, int e6, int e7)
            => new Vector256<int>(Vector128.Create(e0, e1, e2, e3), Vector128.Create(e4, e5, e6, e7));
        public static Vector256<uint> Create(uint e0, uint e1, uint e2, uint e3, uint e4, uint e5, uint e6, uint e7)
            => new Vector256<uint>(Vector128.Create(e0, e1, e2, e3), Vector128.Create(e4, e5, e6, e7));

        public static unsafe Vector256<T> Load<T>(T* source) where T : struct
            => new Vector256<T>(Vector128.Load(source), Vector128.Load((T*)((byte*)source + 16)));

        public static Vector256<T> LoadUnsafe<T>(ref readonly T source) where T : struct
        {
            ref byte b = ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in source));
            return new Vector256<T>(
                Vector128.LoadUnsafe(ref Unsafe.As<byte, T>(ref b)),
                Vector128.LoadUnsafe(ref Unsafe.As<byte, T>(ref Unsafe.Add(ref b, 16))));
        }

        public static unsafe void Store<T>(this Vector256<T> source, T* destination) where T : struct
        {
            source._lower.Store(destination);
            source._upper.Store((T*)((byte*)destination + 16));
        }

        public static void StoreUnsafe<T>(this Vector256<T> source, ref T destination) where T : struct
        {
            ref byte b = ref Unsafe.As<T, byte>(ref destination);
            source._lower.StoreUnsafe(ref Unsafe.As<byte, T>(ref b));
            source._upper.StoreUnsafe(ref Unsafe.As<byte, T>(ref Unsafe.Add(ref b, 16)));
        }

        public static Vector256<T> ConditionalSelect<T>(Vector256<T> condition, Vector256<T> left, Vector256<T> right) where T : struct
            => new Vector256<T>(Vector128.ConditionalSelect(condition._lower, left._lower, right._lower),
                                Vector128.ConditionalSelect(condition._upper, left._upper, right._upper));

        public static Vector256<float> ConvertToSingle(Vector256<int> value)
            => new Vector256<float>(Vector128.ConvertToSingle(value._lower), Vector128.ConvertToSingle(value._upper));
        public static Vector256<float> ConvertToSingle(Vector256<uint> value)
            => new Vector256<float>(Vector128.ConvertToSingle(value._lower), Vector128.ConvertToSingle(value._upper));
        public static Vector256<int> ConvertToInt32(Vector256<float> value)
            => new Vector256<int>(Vector128.ConvertToInt32(value._lower), Vector128.ConvertToInt32(value._upper));

        public static Vector256<uint> WidenLower(Vector256<ushort> source)
            => new Vector256<uint>(Vector128.WidenLower(source._lower), Vector128.WidenUpper(source._lower));
        public static Vector256<ushort> WidenLower(Vector256<byte> source)
            => new Vector256<ushort>(Vector128.WidenLower(source._lower), Vector128.WidenUpper(source._lower));

        public static Vector256<float> Min(Vector256<float> left, Vector256<float> right)
            => new Vector256<float>(Vector128.Min(left._lower, right._lower), Vector128.Min(left._upper, right._upper));
        public static Vector256<float> Max(Vector256<float> left, Vector256<float> right)
            => new Vector256<float>(Vector128.Max(left._lower, right._lower), Vector128.Max(left._upper, right._upper));
        public static Vector256<int> Min(Vector256<int> left, Vector256<int> right)
            => new Vector256<int>(Vector128.Min(left._lower, right._lower), Vector128.Min(left._upper, right._upper));
        public static Vector256<int> Max(Vector256<int> left, Vector256<int> right)
            => new Vector256<int>(Vector128.Max(left._lower, right._lower), Vector128.Max(left._upper, right._upper));
        public static Vector256<uint> Min(Vector256<uint> left, Vector256<uint> right)
            => new Vector256<uint>(Vector128.Min(left._lower, right._lower), Vector128.Min(left._upper, right._upper));
        public static Vector256<uint> Max(Vector256<uint> left, Vector256<uint> right)
            => new Vector256<uint>(Vector128.Max(left._lower, right._lower), Vector128.Max(left._upper, right._upper));

        public static Vector256<float> Abs(Vector256<float> value)
            => new Vector256<float>(Vector128.Abs(value._lower), Vector128.Abs(value._upper));
        public static Vector256<float> Sqrt(Vector256<float> value)
            => new Vector256<float>(Vector128.Sqrt(value._lower), Vector128.Sqrt(value._upper));
        public static Vector256<float> Floor(Vector256<float> value)
            => new Vector256<float>(Vector128.Floor(value._lower), Vector128.Floor(value._upper));

        public static Vector256<uint> ShiftLeft(Vector256<uint> value, int shiftCount)
            => new Vector256<uint>(Vector128.ShiftLeft(value._lower, shiftCount), Vector128.ShiftLeft(value._upper, shiftCount));
        public static Vector256<int> ShiftLeft(Vector256<int> value, int shiftCount)
            => new Vector256<int>(Vector128.ShiftLeft(value._lower, shiftCount), Vector128.ShiftLeft(value._upper, shiftCount));
        public static Vector256<uint> ShiftRightLogical(Vector256<uint> value, int shiftCount)
            => new Vector256<uint>(Vector128.ShiftRightLogical(value._lower, shiftCount), Vector128.ShiftRightLogical(value._upper, shiftCount));
        public static Vector256<int> ShiftRightLogical(Vector256<int> value, int shiftCount)
            => new Vector256<int>(Vector128.ShiftRightLogical(value._lower, shiftCount), Vector128.ShiftRightLogical(value._upper, shiftCount));

        public static Vector256<T> LessThan<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => new Vector256<T>(Vector128.LessThan(left._lower, right._lower), Vector128.LessThan(left._upper, right._upper));
        public static Vector256<T> LessThanOrEqual<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => new Vector256<T>(Vector128.LessThanOrEqual(left._lower, right._lower), Vector128.LessThanOrEqual(left._upper, right._upper));
        public static Vector256<T> GreaterThan<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => new Vector256<T>(Vector128.GreaterThan(left._lower, right._lower), Vector128.GreaterThan(left._upper, right._upper));
        public static Vector256<T> GreaterThanOrEqual<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => new Vector256<T>(Vector128.GreaterThanOrEqual(left._lower, right._lower), Vector128.GreaterThanOrEqual(left._upper, right._upper));

        public static bool LessThanOrEqualAll<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => Vector128.LessThanOrEqualAll(left._lower, right._lower) && Vector128.LessThanOrEqualAll(left._upper, right._upper);
        public static bool GreaterThanOrEqualAll<T>(Vector256<T> left, Vector256<T> right) where T : struct
            => Vector128.GreaterThanOrEqualAll(left._lower, right._lower) && Vector128.GreaterThanOrEqualAll(left._upper, right._upper);
    }
}
