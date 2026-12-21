using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace System
{
    /// <summary>
    /// 将基础数据类型与字节数组相互转换（与官方 .NET 11 System.BitConverter 100% 对齐）。
    /// </summary>
    public static class BitConverter
    {
        public static readonly bool IsLittleEndian = true;

        [DllImport("illvm_runtime", EntryPoint = "illvm_f64_to_bits")] private static extern long NativeF64ToBits(double value);
        [DllImport("illvm_runtime", EntryPoint = "illvm_bits_to_f64")] private static extern double NativeBitsToF64(long bits);
        [DllImport("illvm_runtime", EntryPoint = "illvm_f32_to_bits")] private static extern int NativeF32ToBits(float value);
        [DllImport("illvm_runtime", EntryPoint = "illvm_bits_to_f32")] private static extern float NativeBitsToF32(int bits);

        /* === IEEE 754 位重解释 === */
        public static long DoubleToInt64Bits(double value) => NativeF64ToBits(value);
        public static ulong DoubleToUInt64Bits(double value) => unchecked((ulong)NativeF64ToBits(value));
        public static double Int64BitsToDouble(long value) => NativeBitsToF64(value);
        public static double UInt64BitsToDouble(ulong value) => NativeBitsToF64(unchecked((long)value));

        public static int SingleToInt32Bits(float value) => NativeF32ToBits(value);
        public static uint SingleToUInt32Bits(float value) => unchecked((uint)NativeF32ToBits(value));
        public static float Int32BitsToSingle(int value) => NativeBitsToF32(value);
        public static float UInt32BitsToSingle(uint value) => NativeBitsToF32(unchecked((int)value));

        public static short HalfToInt16Bits(Half value) => unchecked((short)value._value);
        public static ushort HalfToUInt16Bits(Half value) => value._value;
        public static Half Int16BitsToHalf(short value) => new Half(unchecked((ushort)value));
        public static Half UInt16BitsToHalf(ushort value) => new Half(value);

        public static short BFloat16ToInt16Bits(BFloat16 value) => unchecked((short)value._value);
        public static ushort BFloat16ToUInt16Bits(BFloat16 value) => value._value;
        public static BFloat16 Int16BitsToBFloat16(short value) => new BFloat16(unchecked((ushort)value));
        public static BFloat16 UInt16BitsToBFloat16(ushort value) => new BFloat16(value);

        /* === GetBytes === */
        public static byte[] GetBytes(bool value) => new byte[] { value ? (byte)1 : (byte)0 };

        public static byte[] GetBytes(char value) => GetBytes((ushort)value);

        public static byte[] GetBytes(short value) => GetBytes(unchecked((ushort)value));

        public static byte[] GetBytes(ushort value)
            => new byte[] { (byte)(value & 0xFF), (byte)(value >> 8) };

        public static byte[] GetBytes(int value) => GetBytes(unchecked((uint)value));

        public static byte[] GetBytes(uint value)
            => new byte[] { (byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF), (byte)(value >> 24) };

        public static byte[] GetBytes(long value) => GetBytes(unchecked((ulong)value));

        public static byte[] GetBytes(ulong value) => new byte[]
        {
            (byte)(value & 0xFF), (byte)((value >> 8) & 0xFF), (byte)((value >> 16) & 0xFF), (byte)((value >> 24) & 0xFF),
            (byte)((value >> 32) & 0xFF), (byte)((value >> 40) & 0xFF), (byte)((value >> 48) & 0xFF), (byte)(value >> 56)
        };

        public static byte[] GetBytes(float value) => GetBytes(SingleToUInt32Bits(value));
        public static byte[] GetBytes(double value) => GetBytes(DoubleToUInt64Bits(value));
        public static byte[] GetBytes(Half value) => GetBytes(value._value);
        public static byte[] GetBytes(BFloat16 value) => GetBytes(value._value);

        public static byte[] GetBytes(UInt128 value)
        {
            byte[] b = new byte[16];
            WriteUInt64(b, 0, value.Lower);
            WriteUInt64(b, 8, value.Upper);
            return b;
        }

        public static byte[] GetBytes(Int128 value)
        {
            byte[] b = new byte[16];
            WriteUInt64(b, 0, value.Lower);
            WriteUInt64(b, 8, value.Upper);
            return b;
        }

        private static void WriteUInt64(byte[] b, int off, ulong v)
        {
            for (int i = 0; i < 8; i++) b[off + i] = (byte)((v >> (i * 8)) & 0xFF);
        }

        /* === TryWriteBytes === */
        public static bool TryWriteBytes(Span<byte> destination, bool value)
        {
            if (destination.Length < 1) return false;
            destination[0] = value ? (byte)1 : (byte)0;
            return true;
        }

        public static bool TryWriteBytes(Span<byte> destination, char value) => TryWriteBytes(destination, (ushort)value);
        public static bool TryWriteBytes(Span<byte> destination, short value) => TryWriteBytes(destination, unchecked((ushort)value));

        public static bool TryWriteBytes(Span<byte> destination, ushort value)
        {
            if (destination.Length < 2) return false;
            destination[0] = (byte)(value & 0xFF);
            destination[1] = (byte)(value >> 8);
            return true;
        }

        public static bool TryWriteBytes(Span<byte> destination, int value) => TryWriteBytes(destination, unchecked((uint)value));

        public static bool TryWriteBytes(Span<byte> destination, uint value)
        {
            if (destination.Length < 4) return false;
            destination[0] = (byte)(value & 0xFF);
            destination[1] = (byte)((value >> 8) & 0xFF);
            destination[2] = (byte)((value >> 16) & 0xFF);
            destination[3] = (byte)(value >> 24);
            return true;
        }

        public static bool TryWriteBytes(Span<byte> destination, long value) => TryWriteBytes(destination, unchecked((ulong)value));

        public static bool TryWriteBytes(Span<byte> destination, ulong value)
        {
            if (destination.Length < 8) return false;
            for (int i = 0; i < 8; i++) destination[i] = (byte)((value >> (i * 8)) & 0xFF);
            return true;
        }

        public static bool TryWriteBytes(Span<byte> destination, float value) => TryWriteBytes(destination, SingleToUInt32Bits(value));
        public static bool TryWriteBytes(Span<byte> destination, double value) => TryWriteBytes(destination, DoubleToUInt64Bits(value));
        public static bool TryWriteBytes(Span<byte> destination, Half value) => TryWriteBytes(destination, value._value);
        public static bool TryWriteBytes(Span<byte> destination, BFloat16 value) => TryWriteBytes(destination, value._value);

        public static bool TryWriteBytes(Span<byte> destination, UInt128 value)
        {
            if (destination.Length < 16) return false;
            for (int i = 0; i < 8; i++) destination[i] = (byte)((value.Lower >> (i * 8)) & 0xFF);
            for (int i = 0; i < 8; i++) destination[8 + i] = (byte)((value.Upper >> (i * 8)) & 0xFF);
            return true;
        }

        public static bool TryWriteBytes(Span<byte> destination, Int128 value)
        {
            if (destination.Length < 16) return false;
            for (int i = 0; i < 8; i++) destination[i] = (byte)((value.Lower >> (i * 8)) & 0xFF);
            for (int i = 0; i < 8; i++) destination[8 + i] = (byte)((value.Upper >> (i * 8)) & 0xFF);
            return true;
        }

        /* === To* (byte[], int) === */
        private static void Validate(byte[] value, int startIndex, int size)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || startIndex > value.Length - size) throw new ArgumentOutOfRangeException("startIndex");
        }

        public static bool ToBoolean(byte[] value, int startIndex) { Validate(value, startIndex, 1); return value[startIndex] != 0; }
        public static char ToChar(byte[] value, int startIndex) => (char)ToUInt16(value, startIndex);
        public static short ToInt16(byte[] value, int startIndex) => unchecked((short)ToUInt16(value, startIndex));

        public static ushort ToUInt16(byte[] value, int startIndex)
        {
            Validate(value, startIndex, 2);
            return (ushort)(value[startIndex] | (value[startIndex + 1] << 8));
        }

        public static int ToInt32(byte[] value, int startIndex) => unchecked((int)ToUInt32(value, startIndex));

        public static uint ToUInt32(byte[] value, int startIndex)
        {
            Validate(value, startIndex, 4);
            return (uint)value[startIndex]
                 | ((uint)value[startIndex + 1] << 8)
                 | ((uint)value[startIndex + 2] << 16)
                 | ((uint)value[startIndex + 3] << 24);
        }

        public static long ToInt64(byte[] value, int startIndex) => unchecked((long)ToUInt64(value, startIndex));

        public static ulong ToUInt64(byte[] value, int startIndex)
        {
            Validate(value, startIndex, 8);
            ulong lo = ToUInt32(value, startIndex);
            ulong hi = ToUInt32(value, startIndex + 4);
            return lo | (hi << 32);
        }

        public static float ToSingle(byte[] value, int startIndex) => UInt32BitsToSingle(ToUInt32(value, startIndex));
        public static double ToDouble(byte[] value, int startIndex) => UInt64BitsToDouble(ToUInt64(value, startIndex));
        public static Half ToHalf(byte[] value, int startIndex) => new Half(ToUInt16(value, startIndex));
        public static BFloat16 ToBFloat16(byte[] value, int startIndex) => new BFloat16(ToUInt16(value, startIndex));

        public static UInt128 ToUInt128(byte[] value, int startIndex)
        {
            Validate(value, startIndex, 16);
            return new UInt128(ToUInt64(value, startIndex + 8), ToUInt64(value, startIndex));
        }

        public static Int128 ToInt128(byte[] value, int startIndex)
        {
            Validate(value, startIndex, 16);
            return new Int128(ToUInt64(value, startIndex + 8), ToUInt64(value, startIndex));
        }

        /* === To* (ReadOnlySpan<byte>) === */
        public static bool ToBoolean(ReadOnlySpan<byte> value)
        {
            if (value.Length < 1) throw new ArgumentOutOfRangeException("value");
            return value[0] != 0;
        }

        public static char ToChar(ReadOnlySpan<byte> value) => (char)ToUInt16(value);
        public static short ToInt16(ReadOnlySpan<byte> value) => unchecked((short)ToUInt16(value));

        public static ushort ToUInt16(ReadOnlySpan<byte> value)
        {
            if (value.Length < 2) throw new ArgumentOutOfRangeException("value");
            return (ushort)(value[0] | (value[1] << 8));
        }

        public static int ToInt32(ReadOnlySpan<byte> value) => unchecked((int)ToUInt32(value));

        public static uint ToUInt32(ReadOnlySpan<byte> value)
        {
            if (value.Length < 4) throw new ArgumentOutOfRangeException("value");
            return (uint)value[0] | ((uint)value[1] << 8) | ((uint)value[2] << 16) | ((uint)value[3] << 24);
        }

        public static long ToInt64(ReadOnlySpan<byte> value) => unchecked((long)ToUInt64(value));

        public static ulong ToUInt64(ReadOnlySpan<byte> value)
        {
            if (value.Length < 8) throw new ArgumentOutOfRangeException("value");
            ulong res = 0;
            for (int i = 0; i < 8; i++) res |= ((ulong)value[i]) << (i * 8);
            return res;
        }

        public static float ToSingle(ReadOnlySpan<byte> value) => UInt32BitsToSingle(ToUInt32(value));
        public static double ToDouble(ReadOnlySpan<byte> value) => UInt64BitsToDouble(ToUInt64(value));
        public static Half ToHalf(ReadOnlySpan<byte> value) => new Half(ToUInt16(value));
        public static BFloat16 ToBFloat16(ReadOnlySpan<byte> value) => new BFloat16(ToUInt16(value));

        public static UInt128 ToUInt128(ReadOnlySpan<byte> value)
        {
            if (value.Length < 16) throw new ArgumentOutOfRangeException("value");
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 8; i++) lo |= ((ulong)value[i]) << (i * 8);
            for (int i = 0; i < 8; i++) hi |= ((ulong)value[8 + i]) << (i * 8);
            return new UInt128(hi, lo);
        }

        public static Int128 ToInt128(ReadOnlySpan<byte> value)
        {
            if (value.Length < 16) throw new ArgumentOutOfRangeException("value");
            ulong lo = 0, hi = 0;
            for (int i = 0; i < 8; i++) lo |= ((ulong)value[i]) << (i * 8);
            for (int i = 0; i < 8; i++) hi |= ((ulong)value[8 + i]) << (i * 8);
            return new Int128(hi, lo);
        }

        /* === ToString (十六进制连字符格式化) === */
        public static string ToString(byte[] value)
        {
            if (value == null) throw new ArgumentNullException("value");
            return ToString(value, 0, value.Length);
        }

        public static string ToString(byte[] value, int startIndex)
        {
            if (value == null) throw new ArgumentNullException("value");
            return ToString(value, startIndex, value.Length - startIndex);
        }

        public static string ToString(byte[] value, int startIndex, int length)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (startIndex < 0 || (startIndex >= value.Length && startIndex > 0))
                throw new ArgumentOutOfRangeException("startIndex");
            if (length < 0 || startIndex > value.Length - length)
                throw new ArgumentOutOfRangeException("length");
            if (length == 0) return "";

            const string hex = "0123456789ABCDEF";
            var sb = new StringBuilder(length * 3 - 1);
            for (int i = 0; i < length; i++)
            {
                if (i > 0) sb.Append('-');
                byte b = value[startIndex + i];
                sb.Append((char)hex[b >> 4]);
                sb.Append((char)hex[b & 0x0F]);
            }
            return sb.ToString();
        }
    }
}
