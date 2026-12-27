using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Numerics
{
    /// <summary>
    /// 128 位定宽通用数值向量（对齐 System.Numerics.Vector&lt;T&gt;，零 GC、零 CRT、零装箱）。
    /// 支持 byte / sbyte / short / ushort / int / uint / long / ulong / float / double / nint / nuint。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 16)]
    public readonly unsafe struct Vector<T> : IEquatable<Vector<T>>, IFormattable
    {
        internal readonly ulong _lo;
        internal readonly ulong _hi;

        public static bool IsSupported =>
            typeof(T) == typeof(byte) || typeof(T) == typeof(sbyte) ||
            typeof(T) == typeof(short) || typeof(T) == typeof(ushort) ||
            typeof(T) == typeof(int) || typeof(T) == typeof(uint) ||
            typeof(T) == typeof(long) || typeof(T) == typeof(ulong) ||
            typeof(T) == typeof(float) || typeof(T) == typeof(double) ||
            typeof(T) == typeof(nint) || typeof(T) == typeof(nuint);

        public static int Count
        {
            get
            {
                ThrowIfNotSupported();
                return 16 / Unsafe.SizeOf<T>();
            }
        }

        public static Vector<T> Zero { get { ThrowIfNotSupported(); return default; } }
        public static Vector<T> One => new Vector<T>(ConvertFromInt(1));
        public static Vector<T> AllBitsSet { get { ThrowIfNotSupported(); return new Vector<T>(ulong.MaxValue, ulong.MaxValue); } }
        public static Vector<T> Indices
        {
            get
            {
                int c = Count;
                ulong lo = 0, hi = 0;
                byte* dst = stackalloc byte[16];
                int sz = Unsafe.SizeOf<T>();
                for (int i = 0; i < c; i++)
                    Unsafe.WriteUnaligned(dst + i * sz, ConvertFromInt(i));
                lo = *(ulong*)dst;
                hi = *(ulong*)(dst + 8);
                return new Vector<T>(lo, hi);
            }
        }

        internal Vector(ulong lo, ulong hi)
        {
            _lo = lo;
            _hi = hi;
        }

        public Vector(T value)
        {
            ThrowIfNotSupported();
            byte* dst = stackalloc byte[16];
            int sz = Unsafe.SizeOf<T>();
            int c = 16 / sz;
            for (int i = 0; i < c; i++)
                Unsafe.WriteUnaligned(dst + i * sz, value);
            _lo = *(ulong*)dst;
            _hi = *(ulong*)(dst + 8);
        }

        public Vector(T[] values) : this(values, 0) { }

        public Vector(T[] values, int index)
        {
            ThrowIfNotSupported();
            if (values == null) throw new NullReferenceException();
            int c = Count;
            if (index < 0 || values.Length - index < c)
                throw new IndexOutOfRangeException();
            byte* dst = stackalloc byte[16];
            int sz = Unsafe.SizeOf<T>();
            for (int i = 0; i < c; i++)
                Unsafe.WriteUnaligned(dst + i * sz, values[index + i]);
            _lo = *(ulong*)dst;
            _hi = *(ulong*)(dst + 8);
        }

        public Vector(ReadOnlySpan<T> values)
        {
            ThrowIfNotSupported();
            int c = Count;
            if (values.Length < c) throw new ArgumentOutOfRangeException("values");
            byte* dst = stackalloc byte[16];
            int sz = Unsafe.SizeOf<T>();
            for (int i = 0; i < c; i++)
                Unsafe.WriteUnaligned(dst + i * sz, values[i]);
            _lo = *(ulong*)dst;
            _hi = *(ulong*)(dst + 8);
        }

        public Vector(Span<T> values) : this((ReadOnlySpan<T>)values) { }

        public Vector(ReadOnlySpan<byte> values)
        {
            ThrowIfNotSupported();
            if (values.Length < 16) throw new ArgumentOutOfRangeException("values");
            byte* dst = stackalloc byte[16];
            for (int i = 0; i < 16; i++) dst[i] = values[i];
            _lo = *(ulong*)dst;
            _hi = *(ulong*)(dst + 8);
        }

        public Vector(Span<byte> values) : this((ReadOnlySpan<byte>)values) { }

        public T this[int index]
        {
            get
            {
                int c = Count;
                if ((uint)index >= (uint)c) throw new IndexOutOfRangeException();
                byte* buf = stackalloc byte[16];
                *(ulong*)buf = _lo;
                *(ulong*)(buf + 8) = _hi;
                return Unsafe.ReadUnaligned<T>(buf + index * Unsafe.SizeOf<T>());
            }
        }

        public T GetElement(int index) => this[index];

        public Vector<T> WithElement(int index, T value)
        {
            int c = Count;
            if ((uint)index >= (uint)c) throw new ArgumentOutOfRangeException("index");
            byte* buf = stackalloc byte[16];
            *(ulong*)buf = _lo;
            *(ulong*)(buf + 8) = _hi;
            Unsafe.WriteUnaligned(buf + index * Unsafe.SizeOf<T>(), value);
            return new Vector<T>(*(ulong*)buf, *(ulong*)(buf + 8));
        }

        public void CopyTo(T[] destination) => CopyTo(destination, 0);

        public void CopyTo(T[] destination, int startIndex)
        {
            if (destination == null) throw new NullReferenceException();
            int c = Count;
            if (startIndex < 0 || startIndex >= destination.Length)
                throw new ArgumentOutOfRangeException("startIndex");
            if (destination.Length - startIndex < c)
                throw new ArgumentException("Destination array is not long enough.");
            for (int i = 0; i < c; i++)
                destination[startIndex + i] = this[i];
        }

        public void CopyTo(Span<T> destination)
        {
            int c = Count;
            if (destination.Length < c)
                throw new ArgumentException("Destination span is not long enough.");
            for (int i = 0; i < c; i++)
                destination[i] = this[i];
        }

        public bool TryCopyTo(Span<T> destination)
        {
            int c = Count;
            if (destination.Length < c) return false;
            for (int i = 0; i < c; i++)
                destination[i] = this[i];
            return true;
        }

        public void CopyTo(Span<byte> destination)
        {
            ThrowIfNotSupported();
            if (destination.Length < 16) throw new ArgumentException("Destination span is not long enough.");
            byte* buf = stackalloc byte[16];
            *(ulong*)buf = _lo; *(ulong*)(buf + 8) = _hi;
            for (int i = 0; i < 16; i++) destination[i] = buf[i];
        }

        public bool TryCopyTo(Span<byte> destination)
        {
            ThrowIfNotSupported();
            if (destination.Length < 16) return false;
            byte* buf = stackalloc byte[16];
            *(ulong*)buf = _lo; *(ulong*)(buf + 8) = _hi;
            for (int i = 0; i < 16; i++) destination[i] = buf[i];
            return true;
        }

        public static explicit operator Vector<byte>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<byte>(value._lo, value._hi); }
        public static explicit operator Vector<sbyte>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<sbyte>(value._lo, value._hi); }
        public static explicit operator Vector<short>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<short>(value._lo, value._hi); }
        public static explicit operator Vector<ushort>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<ushort>(value._lo, value._hi); }
        public static explicit operator Vector<int>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<int>(value._lo, value._hi); }
        public static explicit operator Vector<uint>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<uint>(value._lo, value._hi); }
        public static explicit operator Vector<long>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<long>(value._lo, value._hi); }
        public static explicit operator Vector<ulong>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<ulong>(value._lo, value._hi); }
        public static explicit operator Vector<float>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<float>(value._lo, value._hi); }
        public static explicit operator Vector<double>(Vector<T> value) { ThrowIfNotSupported(); return new Vector<double>(value._lo, value._hi); }

        public bool Equals(Vector<T> other)
        {
            int c = Count;
            for (int i = 0; i < c; i++)
                if (!CompilerIntrinsics.GenericEquals(this[i], other[i])) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is Vector<T> other && Equals(other);

        public override int GetHashCode()
        {
            int h = 17;
            int c = Count;
            for (int i = 0; i < c; i++)
                h = unchecked(h * 31 + CompilerIntrinsics.GenericGetHashCode(this[i]));
            return h;
        }

        public override string ToString() => ToString("G", null);
        public string ToString(string format) => ToString(format, null);

        public string ToString(string format, IFormatProvider formatProvider)
        {
            _ = format; _ = formatProvider;
            var sb = new Text.StringBuilder();
            sb.Append('<');
            int c = Count;
            for (int i = 0; i < c; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(this[i].ToString());
            }
            sb.Append('>');
            return sb.ToString();
        }

        public static bool operator ==(Vector<T> left, Vector<T> right) => left.Equals(right);
        public static bool operator !=(Vector<T> left, Vector<T> right) => !left.Equals(right);

        public static Vector<T> operator &(Vector<T> left, Vector<T> right) { ThrowIfNotSupported(); return new Vector<T>(left._lo & right._lo, left._hi & right._hi); }
        public static Vector<T> operator |(Vector<T> left, Vector<T> right) { ThrowIfNotSupported(); return new Vector<T>(left._lo | right._lo, left._hi | right._hi); }
        public static Vector<T> operator ^(Vector<T> left, Vector<T> right) { ThrowIfNotSupported(); return new Vector<T>(left._lo ^ right._lo, left._hi ^ right._hi); }
        public static Vector<T> operator ~(Vector<T> value) { ThrowIfNotSupported(); return new Vector<T>(~value._lo, ~value._hi); }

        public static Vector<T> operator +(Vector<T> left, Vector<T> right) => BinaryOp(left, right, 0);
        public static Vector<T> operator -(Vector<T> left, Vector<T> right) => BinaryOp(left, right, 1);
        public static Vector<T> operator *(Vector<T> left, Vector<T> right) => BinaryOp(left, right, 2);
        public static Vector<T> operator /(Vector<T> left, Vector<T> right) => BinaryOp(left, right, 3);
        public static Vector<T> operator *(Vector<T> left, T right) => left * new Vector<T>(right);
        public static Vector<T> operator *(T left, Vector<T> right) => new Vector<T>(left) * right;
        public static Vector<T> operator /(Vector<T> left, T right) => left / new Vector<T>(right);
        public static Vector<T> operator -(Vector<T> value) => Zero - value;
        public static Vector<T> operator +(Vector<T> value) => value;

        internal static Vector<T> BinaryOp(Vector<T> left, Vector<T> right, int op)
        {
            ThrowIfNotSupported();
            byte* a = stackalloc byte[16];
            byte* b = stackalloc byte[16];
            byte* r = stackalloc byte[16];
            *(ulong*)a = left._lo; *(ulong*)(a + 8) = left._hi;
            *(ulong*)b = right._lo; *(ulong*)(b + 8) = right._hi;

            if (typeof(T) == typeof(byte))
            {
                for (int i = 0; i < 16; i++)
                    r[i] = op == 0 ? (byte)(a[i] + b[i]) : op == 1 ? (byte)(a[i] - b[i]) : op == 2 ? (byte)(a[i] * b[i]) : (byte)(a[i] / b[i]);
            }
            else if (typeof(T) == typeof(sbyte))
            {
                sbyte* sa = (sbyte*)a; sbyte* sb = (sbyte*)b; sbyte* sr = (sbyte*)r;
                for (int i = 0; i < 16; i++)
                    sr[i] = op == 0 ? (sbyte)(sa[i] + sb[i]) : op == 1 ? (sbyte)(sa[i] - sb[i]) : op == 2 ? (sbyte)(sa[i] * sb[i]) : (sbyte)(sa[i] / sb[i]);
            }
            else if (typeof(T) == typeof(short))
            {
                short* sa = (short*)a; short* sb = (short*)b; short* sr = (short*)r;
                for (int i = 0; i < 8; i++)
                    sr[i] = op == 0 ? (short)(sa[i] + sb[i]) : op == 1 ? (short)(sa[i] - sb[i]) : op == 2 ? (short)(sa[i] * sb[i]) : (short)(sa[i] / sb[i]);
            }
            else if (typeof(T) == typeof(ushort))
            {
                ushort* sa = (ushort*)a; ushort* sb = (ushort*)b; ushort* sr = (ushort*)r;
                for (int i = 0; i < 8; i++)
                    sr[i] = op == 0 ? (ushort)(sa[i] + sb[i]) : op == 1 ? (ushort)(sa[i] - sb[i]) : op == 2 ? (ushort)(sa[i] * sb[i]) : (ushort)(sa[i] / sb[i]);
            }
            else if (typeof(T) == typeof(int))
            {
                int* sa = (int*)a; int* sb = (int*)b; int* sr = (int*)r;
                for (int i = 0; i < 4; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(uint))
            {
                uint* sa = (uint*)a; uint* sb = (uint*)b; uint* sr = (uint*)r;
                for (int i = 0; i < 4; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(long) || typeof(T) == typeof(nint))
            {
                long* sa = (long*)a; long* sb = (long*)b; long* sr = (long*)r;
                for (int i = 0; i < 2; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(ulong) || typeof(T) == typeof(nuint))
            {
                ulong* sa = (ulong*)a; ulong* sb = (ulong*)b; ulong* sr = (ulong*)r;
                for (int i = 0; i < 2; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(float))
            {
                float* sa = (float*)a; float* sb = (float*)b; float* sr = (float*)r;
                for (int i = 0; i < 4; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }
            else if (typeof(T) == typeof(double))
            {
                double* sa = (double*)a; double* sb = (double*)b; double* sr = (double*)r;
                for (int i = 0; i < 2; i++)
                    sr[i] = op == 0 ? sa[i] + sb[i] : op == 1 ? sa[i] - sb[i] : op == 2 ? sa[i] * sb[i] : sa[i] / sb[i];
            }

            return new Vector<T>(*(ulong*)r, *(ulong*)(r + 8));
        }

        private static T ConvertFromInt(int v)
        {
            byte* buf = stackalloc byte[8];
            if (typeof(T) == typeof(byte)) { *buf = (byte)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(sbyte)) { *(sbyte*)buf = (sbyte)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(short)) { *(short*)buf = (short)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(ushort)) { *(ushort*)buf = (ushort)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(int)) { *(int*)buf = v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(uint)) { *(uint*)buf = (uint)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(long) || typeof(T) == typeof(nint)) { *(long*)buf = v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(ulong) || typeof(T) == typeof(nuint)) { *(ulong*)buf = (ulong)v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(float)) { *(float*)buf = v; return Unsafe.ReadUnaligned<T>(buf); }
            if (typeof(T) == typeof(double)) { *(double*)buf = v; return Unsafe.ReadUnaligned<T>(buf); }
            throw new NotSupportedException("Unsupported Vector<T> element type.");
        }

        private static void ThrowIfNotSupported()
        {
            if (!IsSupported) throw new NotSupportedException("Unsupported Vector<T> element type.");
        }
    }

    /// <summary>通用向量静态辅助方法（对齐 System.Numerics.Vector）。</summary>
    public static unsafe class Vector
    {
        public static bool IsHardwareAccelerated => false;

        public static Vector<T> Add<T>(Vector<T> left, Vector<T> right) => left + right;
        public static Vector<T> Subtract<T>(Vector<T> left, Vector<T> right) => left - right;
        public static Vector<T> Multiply<T>(Vector<T> left, Vector<T> right) => left * right;
        public static Vector<T> Multiply<T>(Vector<T> left, T right) => left * right;
        public static Vector<T> Multiply<T>(T left, Vector<T> right) => left * right;
        public static Vector<T> Divide<T>(Vector<T> left, Vector<T> right) => left / right;
        public static Vector<T> Divide<T>(Vector<T> left, T right) => left / right;
        public static Vector<T> Negate<T>(Vector<T> value) => -value;
        public static Vector<T> BitwiseAnd<T>(Vector<T> left, Vector<T> right) => left & right;
        public static Vector<T> BitwiseOr<T>(Vector<T> left, Vector<T> right) => left | right;
        public static Vector<T> Xor<T>(Vector<T> left, Vector<T> right) => left ^ right;
        public static Vector<T> OnesComplement<T>(Vector<T> value) => ~value;
        public static Vector<T> AndNot<T>(Vector<T> left, Vector<T> right) => left & ~right;

        public static Vector<TTo> As<TFrom, TTo>(this Vector<TFrom> vector)
        {
            if (!Vector<TFrom>.IsSupported || !Vector<TTo>.IsSupported)
                throw new NotSupportedException("Unsupported Vector<T> element type.");
            return new Vector<TTo>(vector._lo, vector._hi);
        }

        public static Vector<byte> AsVectorByte<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<byte>(value._lo, value._hi); }
        public static Vector<sbyte> AsVectorSByte<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<sbyte>(value._lo, value._hi); }
        public static Vector<short> AsVectorInt16<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<short>(value._lo, value._hi); }
        public static Vector<ushort> AsVectorUInt16<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<ushort>(value._lo, value._hi); }
        public static Vector<int> AsVectorInt32<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<int>(value._lo, value._hi); }
        public static Vector<uint> AsVectorUInt32<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<uint>(value._lo, value._hi); }
        public static Vector<long> AsVectorInt64<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<long>(value._lo, value._hi); }
        public static Vector<ulong> AsVectorUInt64<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<ulong>(value._lo, value._hi); }
        public static Vector<float> AsVectorSingle<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<float>(value._lo, value._hi); }
        public static Vector<double> AsVectorDouble<T>(Vector<T> value) { if (!Vector<T>.IsSupported) throw new NotSupportedException(); return new Vector<double>(value._lo, value._hi); }

        public static Vector<T> ConditionalSelect<T>(Vector<T> condition, Vector<T> left, Vector<T> right)
            => (left & condition) | (right & ~condition);

        public static T Dot<T>(Vector<T> left, Vector<T> right)
            => Sum(left * right);

        public static T Sum<T>(Vector<T> value)
        {
            int c = Vector<T>.Count;
            Vector<T> acc = Vector<T>.Zero;
            for (int i = 0; i < c; i++)
                acc = acc + new Vector<T>(value[i]);
            return acc[0];
        }

        public static Vector<T> Abs<T>(Vector<T> value)
        {
            if (!Vector<T>.IsSupported) throw new NotSupportedException();
            byte* a = stackalloc byte[16];
            byte* r = stackalloc byte[16];
            *(ulong*)a = value._lo; *(ulong*)(a + 8) = value._hi;
            if (typeof(T) == typeof(sbyte))
            {
                sbyte* sa = (sbyte*)a; sbyte* sr = (sbyte*)r;
                for (int i = 0; i < 16; i++) sr[i] = sa[i] < 0 ? (sbyte)(-sa[i]) : sa[i];
            }
            else if (typeof(T) == typeof(short))
            {
                short* sa = (short*)a; short* sr = (short*)r;
                for (int i = 0; i < 8; i++) sr[i] = sa[i] < 0 ? (short)(-sa[i]) : sa[i];
            }
            else if (typeof(T) == typeof(int))
            {
                int* sa = (int*)a; int* sr = (int*)r;
                for (int i = 0; i < 4; i++) sr[i] = sa[i] < 0 ? -sa[i] : sa[i];
            }
            else if (typeof(T) == typeof(long) || typeof(T) == typeof(nint))
            {
                long* sa = (long*)a; long* sr = (long*)r;
                for (int i = 0; i < 2; i++) sr[i] = sa[i] < 0 ? -sa[i] : sa[i];
            }
            else if (typeof(T) == typeof(float))
            {
                float* sa = (float*)a; float* sr = (float*)r;
                for (int i = 0; i < 4; i++) sr[i] = MathF.Abs(sa[i]);
            }
            else if (typeof(T) == typeof(double))
            {
                double* sa = (double*)a; double* sr = (double*)r;
                for (int i = 0; i < 2; i++) sr[i] = Math.Abs(sa[i]);
            }
            else
            {
                return value;
            }
            return new Vector<T>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static Vector<T> SquareRoot<T>(Vector<T> value)
        {
            if (!Vector<T>.IsSupported) throw new NotSupportedException();
            byte* a = stackalloc byte[16];
            byte* r = stackalloc byte[16];
            *(ulong*)a = value._lo; *(ulong*)(a + 8) = value._hi;
            if (typeof(T) == typeof(float))
            {
                float* sa = (float*)a; float* sr = (float*)r;
                for (int i = 0; i < 4; i++) sr[i] = MathF.Sqrt(sa[i]);
            }
            else if (typeof(T) == typeof(double))
            {
                double* sa = (double*)a; double* sr = (double*)r;
                for (int i = 0; i < 2; i++) sr[i] = Math.Sqrt(sa[i]);
            }
            else
            {
                return value;
            }
            return new Vector<T>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static Vector<T> Min<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            Vector<T> res = default;
            for (int i = 0; i < c; i++)
            {
                T l = left[i], r = right[i];
                res = res.WithElement(i, CompilerIntrinsics.GenericCompare(l, r) <= 0 ? l : r);
            }
            return res;
        }

        public static Vector<T> Max<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            Vector<T> res = default;
            for (int i = 0; i < c; i++)
            {
                T l = left[i], r = right[i];
                res = res.WithElement(i, CompilerIntrinsics.GenericCompare(l, r) >= 0 ? l : r);
            }
            return res;
        }

        public static bool EqualsAll<T>(Vector<T> left, Vector<T> right) => left.Equals(right);
        public static bool EqualsAny<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            for (int i = 0; i < c; i++)
                if (CompilerIntrinsics.GenericEquals(left[i], right[i])) return true;
            return false;
        }

        public static Vector<T> LessThan<T>(Vector<T> left, Vector<T> right) => CompareMask(left, right, -2);
        public static Vector<T> LessThanOrEqual<T>(Vector<T> left, Vector<T> right) => CompareMask(left, right, -1);
        public static Vector<T> GreaterThan<T>(Vector<T> left, Vector<T> right) => CompareMask(left, right, 2);
        public static Vector<T> GreaterThanOrEqual<T>(Vector<T> left, Vector<T> right) => CompareMask(left, right, 1);

        public static bool LessThanAll<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            for (int i = 0; i < c; i++)
                if (CompilerIntrinsics.GenericCompare(left[i], right[i]) >= 0) return false;
            return true;
        }

        public static bool LessThanOrEqualAll<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            for (int i = 0; i < c; i++)
                if (CompilerIntrinsics.GenericCompare(left[i], right[i]) > 0) return false;
            return true;
        }

        public static bool GreaterThanOrEqualAll<T>(Vector<T> left, Vector<T> right)
        {
            int c = Vector<T>.Count;
            for (int i = 0; i < c; i++)
                if (CompilerIntrinsics.GenericCompare(left[i], right[i]) < 0) return false;
            return true;
        }

        private static Vector<T> CompareMask<T>(Vector<T> left, Vector<T> right, int mode)
        {
            int c = Vector<T>.Count;
            byte* r = stackalloc byte[16];
            int elemSize = 16 / c;
            for (int i = 0; i < c; i++)
            {
                int cmp = CompilerIntrinsics.GenericCompare(left[i], right[i]);
                bool hit = mode == -2 ? cmp < 0 : mode == -1 ? cmp <= 0 : mode == 2 ? cmp > 0 : cmp >= 0;
                byte fill = hit ? (byte)0xFF : (byte)0;
                for (int b = 0; b < elemSize; b++) r[i * elemSize + b] = fill;
            }
            return new Vector<T>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static Vector<float> ConvertToSingle(Vector<int> value)
        {
            float* r = stackalloc float[4];
            for (int i = 0; i < 4; i++) r[i] = (float)value[i];
            return new Vector<float>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector<float> ConvertToSingle(Vector<uint> value)
        {
            float* r = stackalloc float[4];
            for (int i = 0; i < 4; i++) r[i] = (float)value[i];
            return new Vector<float>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector<int> ConvertToInt32(Vector<float> value)
        {
            int* r = stackalloc int[4];
            for (int i = 0; i < 4; i++) r[i] = (int)value[i];
            return new Vector<int>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector<ushort> Narrow(Vector<uint> low, Vector<uint> high)
        {
            ushort* r = stackalloc ushort[8];
            for (int i = 0; i < 4; i++) r[i] = (ushort)low[i];
            for (int i = 0; i < 4; i++) r[4 + i] = (ushort)high[i];
            return new Vector<ushort>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector<byte> Narrow(Vector<ushort> low, Vector<ushort> high)
        {
            byte* r = stackalloc byte[16];
            for (int i = 0; i < 8; i++) r[i] = (byte)low[i];
            for (int i = 0; i < 8; i++) r[8 + i] = (byte)high[i];
            return new Vector<byte>(*(ulong*)r, *(ulong*)(r + 8));
        }

        public static Vector<short> Narrow(Vector<int> low, Vector<int> high)
        {
            short* r = stackalloc short[8];
            for (int i = 0; i < 4; i++) r[i] = (short)low[i];
            for (int i = 0; i < 4; i++) r[4 + i] = (short)high[i];
            return new Vector<short>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }

        public static Vector<float> Narrow(Vector<double> low, Vector<double> high)
        {
            float* r = stackalloc float[4];
            for (int i = 0; i < 2; i++) r[i] = (float)low[i];
            for (int i = 0; i < 2; i++) r[2 + i] = (float)high[i];
            return new Vector<float>(*(ulong*)r, *(ulong*)((byte*)r + 8));
        }
    }
}
