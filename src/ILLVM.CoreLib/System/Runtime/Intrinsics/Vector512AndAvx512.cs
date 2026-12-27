#nullable enable

using System;
using System.Runtime.CompilerServices;

namespace System.Runtime.Intrinsics
{
    public readonly struct Vector512<T> : IEquatable<Vector512<T>> where T : struct
    {
        internal readonly Vector256<T> _lower;
        internal readonly Vector256<T> _upper;

        internal Vector512(Vector256<T> lower, Vector256<T> upper)
        {
            _lower = lower;
            _upper = upper;
        }

        public static int Count => Unsafe.SizeOf<T>() == 0 ? 0 : 64 / Unsafe.SizeOf<T>();
        public static Vector512<T> Zero => default;
        public static bool IsSupported => true;

        public Vector256<T> GetLower() => _lower;
        public Vector256<T> GetUpper() => _upper;

        public T GetElement(int index)
        {
            int half = Count / 2;
            return index < half ? _lower.GetElement(index) : _upper.GetElement(index - half);
        }

        public bool Equals(Vector512<T> other) => _lower.Equals(other._lower) && _upper.Equals(other._upper);
        public override bool Equals(object? obj) => obj is Vector512<T> other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(_lower.GetHashCode(), _upper.GetHashCode());
        public static bool operator ==(Vector512<T> left, Vector512<T> right) => left.Equals(right);
        public static bool operator !=(Vector512<T> left, Vector512<T> right) => !left.Equals(right);
    }

    public static class Vector512
    {
        public static bool IsHardwareAccelerated => X86.Avx512F.IsSupported;

        public static Vector512<T> Create<T>(Vector256<T> lower, Vector256<T> upper) where T : struct
            => new Vector512<T>(lower, upper);

        public static Vector512<float> Create(float value)
            => new Vector512<float>(
                Vector256.Create(Vector128.Create(value), Vector128.Create(value)),
                Vector256.Create(Vector128.Create(value), Vector128.Create(value)));

        public static Vector512<double> Create(double value)
            => new Vector512<double>(
                Vector256.Create(Vector128.Create(value, value), Vector128.Create(value, value)),
                Vector256.Create(Vector128.Create(value, value), Vector128.Create(value, value)));

        public static Vector512<int> Create(int value)
            => new Vector512<int>(
                Vector256.Create(Vector128.Create(value), Vector128.Create(value)),
                Vector256.Create(Vector128.Create(value), Vector128.Create(value)));

        public static Vector512<float> Add(Vector512<float> left, Vector512<float> right)
            => new Vector512<float>(Vector256.Add(left._lower, right._lower), Vector256.Add(left._upper, right._upper));

        public static Vector512<float> Multiply(Vector512<float> left, Vector512<float> right)
            => new Vector512<float>(Vector256.Multiply(left._lower, right._lower), Vector256.Multiply(left._upper, right._upper));

        public static Vector512<double> Add(Vector512<double> left, Vector512<double> right)
            => new Vector512<double>(X86.Avx.Add(left._lower, right._lower), X86.Avx.Add(left._upper, right._upper));

        public static Vector512<int> Add(Vector512<int> left, Vector512<int> right)
            => new Vector512<int>(X86.Avx2.Add(left._lower, right._lower), X86.Avx2.Add(left._upper, right._upper));
    }
}

namespace System.Runtime.Intrinsics.X86
{
    internal static class X86Avx512Features
    {
        public const ulong Avx512F    = 1UL << 15;
        public const ulong Avx512BW   = 1UL << 16;
        public const ulong Avx512CD   = 1UL << 17;
        public const ulong Avx512DQ   = 1UL << 18;
        public const ulong Avx512Vbmi = 1UL << 19;
    }

    public static class Avx512F
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86Avx512Features.Avx512F);
        public static class X64 { public static bool IsSupported => Avx512F.IsSupported; }
        public static class VL  { public static bool IsSupported => Avx512F.IsSupported; }

        public static Vector512<float> Add(Vector512<float> left, Vector512<float> right)
            => Vector512.Add(left, right);
        public static Vector512<float> Subtract(Vector512<float> left, Vector512<float> right)
            => new Vector512<float>(Avx.Subtract(left._lower, right._lower), Avx.Subtract(left._upper, right._upper));
        public static Vector512<float> Multiply(Vector512<float> left, Vector512<float> right)
            => Vector512.Multiply(left, right);
        public static Vector512<float> Divide(Vector512<float> left, Vector512<float> right)
            => new Vector512<float>(Avx.Divide(left._lower, right._lower), Avx.Divide(left._upper, right._upper));
        public static Vector512<float> FusedMultiplyAdd(Vector512<float> a, Vector512<float> b, Vector512<float> c)
            => new Vector512<float>(Fma.MultiplyAdd(a._lower, b._lower, c._lower), Fma.MultiplyAdd(a._upper, b._upper, c._upper));
        public static Vector512<double> Add(Vector512<double> left, Vector512<double> right)
            => Vector512.Add(left, right);
        public static Vector512<double> Multiply(Vector512<double> left, Vector512<double> right)
            => new Vector512<double>(Avx.Multiply(left._lower, right._lower), Avx.Multiply(left._upper, right._upper));
        public static Vector512<int> Add(Vector512<int> left, Vector512<int> right)
            => Vector512.Add(left, right);
        public static Vector512<int> Subtract(Vector512<int> left, Vector512<int> right)
            => new Vector512<int>(Avx2.Subtract(left._lower, right._lower), Avx2.Subtract(left._upper, right._upper));
    }

    public static class Avx512BW
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86Avx512Features.Avx512BW);
        public static class X64 { public static bool IsSupported => Avx512BW.IsSupported; }
        public static class VL  { public static bool IsSupported => Avx512BW.IsSupported; }
    }

    public static class Avx512CD
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86Avx512Features.Avx512CD);
        public static class X64 { public static bool IsSupported => Avx512CD.IsSupported; }
        public static class VL  { public static bool IsSupported => Avx512CD.IsSupported; }
    }

    public static class Avx512DQ
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86Avx512Features.Avx512DQ);
        public static class X64 { public static bool IsSupported => Avx512DQ.IsSupported; }
        public static class VL  { public static bool IsSupported => Avx512DQ.IsSupported; }
    }

    public static class Avx512Vbmi
    {
        public static bool IsSupported => X86CpuFeatures.Has(X86Avx512Features.Avx512Vbmi);
        public static class X64 { public static bool IsSupported => Avx512Vbmi.IsSupported; }
        public static class VL  { public static bool IsSupported => Avx512Vbmi.IsSupported; }
    }
}
