namespace System.Runtime.Intrinsics
{
    public readonly struct Vector128<T> where T : struct
    {
        public static Vector128<T> Zero => default;
        public static Vector128<T> AllBitsSet => default;
    }

    public readonly struct Vector256<T> where T : struct
    {
        public static Vector256<T> Zero => default;
        public static Vector256<T> AllBitsSet => default;
    }

    public static class Vector128
    {
        public static Vector128<byte> Create(byte value) => default;
        public static Vector128<byte> Create(
            byte e0, byte e1, byte e2, byte e3, byte e4, byte e5, byte e6, byte e7,
            byte e8, byte e9, byte e10, byte e11, byte e12, byte e13, byte e14, byte e15) => default;
        public static Vector128<short> Create(short value) => default;
        public static Vector128<int> Create(int value) => default;
        public static Vector128<uint> Create(uint value) => default;
        public static Vector128<float> Create(float value) => default;
        public static Vector128<TTo> As<TFrom, TTo>(this Vector128<TFrom> vector) where TFrom : struct where TTo : struct => default;
        public static Vector128<byte> AsByte<T>(this Vector128<T> vector) where T : struct => default;
        public static Vector128<short> AsInt16<T>(this Vector128<T> vector) where T : struct => default;
        public static Vector128<int> AsInt32<T>(this Vector128<T> vector) where T : struct => default;
        public static Vector128<uint> AsUInt32<T>(this Vector128<T> vector) where T : struct => default;
    }

    public static class Vector256
    {
        public static Vector256<byte> Create(byte value) => default;
        public static Vector256<int> Create(int value) => default;
        public static Vector256<float> Create(float value) => default;
        public static Vector256<TTo> As<TFrom, TTo>(this Vector256<TFrom> vector) where TFrom : struct where TTo : struct => default;
    }
}

namespace System.Runtime.Intrinsics.X86
{
    public static unsafe class Sse2
    {
        public static bool IsSupported => false;
        public static Vector128<byte> LoadVector128(byte* address) => throw new PlatformNotSupportedException();
        public static Vector128<short> LoadVector128(short* address) => throw new PlatformNotSupportedException();
        public static Vector128<int> LoadVector128(int* address) => throw new PlatformNotSupportedException();
        public static Vector128<uint> LoadVector128(uint* address) => throw new PlatformNotSupportedException();
        public static void Store(byte* address, Vector128<byte> source) => throw new PlatformNotSupportedException();
        public static void Store(short* address, Vector128<short> source) => throw new PlatformNotSupportedException();
        public static void Store(int* address, Vector128<int> source) => throw new PlatformNotSupportedException();
        public static void Store(uint* address, Vector128<uint> source) => throw new PlatformNotSupportedException();
        public static Vector128<byte> Or(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<byte> And(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<byte> UnpackLow(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<byte> UnpackHigh(Vector128<byte> left, Vector128<byte> right) => throw new PlatformNotSupportedException();
        public static Vector128<short> UnpackLow(Vector128<short> left, Vector128<short> right) => throw new PlatformNotSupportedException();
        public static Vector128<short> UnpackHigh(Vector128<short> left, Vector128<short> right) => throw new PlatformNotSupportedException();
        public static Vector128<int> UnpackLow(Vector128<int> left, Vector128<int> right) => throw new PlatformNotSupportedException();
        public static Vector128<int> UnpackHigh(Vector128<int> left, Vector128<int> right) => throw new PlatformNotSupportedException();
        public static Vector128<byte> ShiftRightLogical128BitLane(Vector128<byte> value, byte numBytes) => throw new PlatformNotSupportedException();
        public static Vector128<byte> ShiftLeftLogical128BitLane(Vector128<byte> value, byte numBytes) => throw new PlatformNotSupportedException();
    }

    public static class Ssse3
    {
        public static bool IsSupported => false;
        public static Vector128<byte> Shuffle(Vector128<byte> value, Vector128<byte> mask) => throw new PlatformNotSupportedException();
    }

    public static class Avx2
    {
        public static bool IsSupported => false;
    }
}

namespace System.Runtime.Intrinsics.Arm
{
    public static class AdvSimd
    {
        public static bool IsSupported => false;
    }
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

    public abstract class MethodBase
    {
        public virtual Type DeclaringType => null;
        public virtual string Name => string.Empty;
    }

    public abstract class MethodInfo : MethodBase { }

    internal sealed class RuntimeMethodInfo : MethodInfo
    {
#pragma warning disable CS0649
        internal Type _declaringType;
#pragma warning restore CS0649
        public override Type DeclaringType => _declaringType;
    }
}
