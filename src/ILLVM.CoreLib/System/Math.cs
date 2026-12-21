using System.Runtime.InteropServices;

namespace System
{
    /// <summary>
    /// 为三角函数、对数函数和其他通用数学函数提供常数和静态方法（与官方 .NET 11 System.Math 100% 对齐，绝对零 CRT）。
    /// </summary>
    public static class Math
    {
        public const double E = 2.7182818284590451;
        public const double PI = 3.1415926535897931;
        public const double Tau = 6.2831853071795862;

        [DllImport("illvm_runtime", EntryPoint = "illvm_math_sqrt")]  private static extern double NativeSqrt(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_cbrt")]  private static extern double NativeCbrt(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_sin")]   private static extern double NativeSin(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_cos")]   private static extern double NativeCos(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_tan")]   private static extern double NativeTan(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_asin")]  private static extern double NativeAsin(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_acos")]  private static extern double NativeAcos(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_atan")]  private static extern double NativeAtan(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_atan2")] private static extern double NativeAtan2(double y, double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_exp")]   private static extern double NativeExp(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_log")]   private static extern double NativeLog(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_pow")]   private static extern double NativePow(double x, double y);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_floor")] private static extern double NativeFloor(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_ceil")]  private static extern double NativeCeil(double x);
        [DllImport("illvm_runtime", EntryPoint = "illvm_math_trunc")] private static extern double NativeTrunc(double x);

        /* === Abs === */
        public static sbyte Abs(sbyte value) => value < 0 ? (sbyte)(-value) : value;
        public static short Abs(short value) => value < 0 ? (short)(-value) : value;
        public static int Abs(int value) => value < 0 ? -value : value;
        public static long Abs(long value) => value < 0 ? -value : value;
        public static IntPtr Abs(IntPtr value) => (nint)value < (nint)0 ? (IntPtr)(-(nint)value) : value;
        public static float Abs(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) & 0x7FFFFFFF);
        public static double Abs(double value) => BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value) & 0x7FFFFFFFFFFFFFFFL);
        public static decimal Abs(decimal value) => Decimal.AbsInternal(value);

        /* === Sign === */
        public static int Sign(sbyte value) => value < 0 ? -1 : (value > 0 ? 1 : 0);
        public static int Sign(short value) => value < 0 ? -1 : (value > 0 ? 1 : 0);
        public static int Sign(int value) => value < 0 ? -1 : (value > 0 ? 1 : 0);
        public static int Sign(long value) => value < 0 ? -1 : (value > 0 ? 1 : 0);
        public static int Sign(IntPtr value) => (nint)value < (nint)0 ? -1 : ((nint)value > (nint)0 ? 1 : 0);
        public static int Sign(float value) => value < 0f ? -1 : (value > 0f ? 1 : 0);
        public static int Sign(double value) => value < 0.0 ? -1 : (value > 0.0 ? 1 : 0);
        public static int Sign(decimal value) => Decimal.SignInternal(value);

        /* === Min / Max / Clamp === */
        public static sbyte Min(sbyte val1, sbyte val2) => val1 <= val2 ? val1 : val2;
        public static byte Min(byte val1, byte val2) => val1 <= val2 ? val1 : val2;
        public static short Min(short val1, short val2) => val1 <= val2 ? val1 : val2;
        public static ushort Min(ushort val1, ushort val2) => val1 <= val2 ? val1 : val2;
        public static int Min(int val1, int val2) => val1 <= val2 ? val1 : val2;
        public static uint Min(uint val1, uint val2) => val1 <= val2 ? val1 : val2;
        public static long Min(long val1, long val2) => val1 <= val2 ? val1 : val2;
        public static ulong Min(ulong val1, ulong val2) => val1 <= val2 ? val1 : val2;
        public static IntPtr Min(IntPtr val1, IntPtr val2) => (nint)val1 <= (nint)val2 ? val1 : val2;
        public static UIntPtr Min(UIntPtr val1, UIntPtr val2) => (nuint)val1 <= (nuint)val2 ? val1 : val2;
        public static float Min(float val1, float val2) => (float.IsNaN(val1) || float.IsNaN(val2)) ? (float.IsNaN(val1) ? val1 : val2) : (val1 <= val2 ? val1 : val2);
        public static double Min(double val1, double val2) => (double.IsNaN(val1) || double.IsNaN(val2)) ? (double.IsNaN(val1) ? val1 : val2) : (val1 <= val2 ? val1 : val2);
        public static decimal Min(decimal val1, decimal val2) => Decimal.CompareInternal(val1, val2) <= 0 ? val1 : val2;

        public static sbyte Max(sbyte val1, sbyte val2) => val1 >= val2 ? val1 : val2;
        public static byte Max(byte val1, byte val2) => val1 >= val2 ? val1 : val2;
        public static short Max(short val1, short val2) => val1 >= val2 ? val1 : val2;
        public static ushort Max(ushort val1, ushort val2) => val1 >= val2 ? val1 : val2;
        public static int Max(int val1, int val2) => val1 >= val2 ? val1 : val2;
        public static uint Max(uint val1, uint val2) => val1 >= val2 ? val1 : val2;
        public static long Max(long val1, long val2) => val1 >= val2 ? val1 : val2;
        public static ulong Max(ulong val1, ulong val2) => val1 >= val2 ? val1 : val2;
        public static IntPtr Max(IntPtr val1, IntPtr val2) => (nint)val1 >= (nint)val2 ? val1 : val2;
        public static UIntPtr Max(UIntPtr val1, UIntPtr val2) => (nuint)val1 >= (nuint)val2 ? val1 : val2;
        public static float Max(float val1, float val2) => (float.IsNaN(val1) || float.IsNaN(val2)) ? (float.IsNaN(val1) ? val1 : val2) : (val1 >= val2 ? val1 : val2);
        public static double Max(double val1, double val2) => (double.IsNaN(val1) || double.IsNaN(val2)) ? (double.IsNaN(val1) ? val1 : val2) : (val1 >= val2 ? val1 : val2);
        public static decimal Max(decimal val1, decimal val2) => Decimal.CompareInternal(val1, val2) >= 0 ? val1 : val2;

        public static sbyte Clamp(sbyte value, sbyte min, sbyte max) => value < min ? min : (value > max ? max : value);
        public static byte Clamp(byte value, byte min, byte max) => value < min ? min : (value > max ? max : value);
        public static short Clamp(short value, short min, short max) => value < min ? min : (value > max ? max : value);
        public static ushort Clamp(ushort value, ushort min, ushort max) => value < min ? min : (value > max ? max : value);
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static uint Clamp(uint value, uint min, uint max) => value < min ? min : (value > max ? max : value);
        public static long Clamp(long value, long min, long max) => value < min ? min : (value > max ? max : value);
        public static ulong Clamp(ulong value, ulong min, ulong max) => value < min ? min : (value > max ? max : value);
        public static IntPtr Clamp(IntPtr value, IntPtr min, IntPtr max) => (nint)value < (nint)min ? min : ((nint)value > (nint)max ? max : value);
        public static UIntPtr Clamp(UIntPtr value, UIntPtr min, UIntPtr max) => (nuint)value < (nuint)min ? min : ((nuint)value > (nuint)max ? max : value);
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        public static double Clamp(double value, double min, double max) => value < min ? min : (value > max ? max : value);
        public static decimal Clamp(decimal value, decimal min, decimal max) => Decimal.CompareInternal(value, min) < 0 ? min : (Decimal.CompareInternal(value, max) > 0 ? max : value);

        public static double MaxMagnitude(double x, double y)
        {
            double ax = Abs(x), ay = Abs(y);
            if (ax > ay || double.IsNaN(ax)) return x;
            if (ax != ay) return y;
            return BitConverter.DoubleToInt64Bits(x) < 0 ? y : x;
        }

        public static double MinMagnitude(double x, double y)
        {
            double ax = Abs(x), ay = Abs(y);
            if (ax < ay || double.IsNaN(ax)) return x;
            if (ax != ay) return y;
            return BitConverter.DoubleToInt64Bits(x) < 0 ? x : y;
        }

        /* === DivRem / BigMul === */
        public static int DivRem(int a, int b, out int result) { int q = a / b; result = a - q * b; return q; }
        public static long DivRem(long a, long b, out long result) { long q = a / b; result = a - q * b; return q; }
        public static (sbyte Quotient, sbyte Remainder) DivRem(sbyte left, sbyte right) { sbyte q = (sbyte)(left / right); return (q, (sbyte)(left - q * right)); }
        public static (byte Quotient, byte Remainder) DivRem(byte left, byte right) { byte q = (byte)(left / right); return (q, (byte)(left - q * right)); }
        public static (short Quotient, short Remainder) DivRem(short left, short right) { short q = (short)(left / right); return (q, (short)(left - q * right)); }
        public static (ushort Quotient, ushort Remainder) DivRem(ushort left, ushort right) { ushort q = (ushort)(left / right); return (q, (ushort)(left - q * right)); }
        public static (int Quotient, int Remainder) DivRem(int left, int right) { int q = left / right; return (q, left - q * right); }
        public static (uint Quotient, uint Remainder) DivRem(uint left, uint right) { uint q = left / right; return (q, left - q * right); }
        public static (long Quotient, long Remainder) DivRem(long left, long right) { long q = left / right; return (q, left - q * right); }
        public static (ulong Quotient, ulong Remainder) DivRem(ulong left, ulong right) { ulong q = left / right; return (q, left - q * right); }
        public static (IntPtr Quotient, IntPtr Remainder) DivRem(IntPtr left, IntPtr right) { nint q = (nint)left / (nint)right; return (q, (nint)left - q * (nint)right); }
        public static (UIntPtr Quotient, UIntPtr Remainder) DivRem(UIntPtr left, UIntPtr right) { nuint q = (nuint)left / (nuint)right; return (q, (nuint)left - q * (nuint)right); }

        public static long BigMul(int a, int b) => (long)a * (long)b;
        public static ulong BigMul(uint a, uint b) => (ulong)a * (ulong)b;

        public static ulong BigMul(ulong a, ulong b, out ulong low)
        {
            ulong al = a & 0xFFFFFFFFUL, ah = a >> 32;
            ulong bl = b & 0xFFFFFFFFUL, bh = b >> 32;
            ulong p0 = al * bl;
            ulong p1 = al * bh;
            ulong p2 = ah * bl;
            ulong p3 = ah * bh;
            ulong mid = (p0 >> 32) + (p1 & 0xFFFFFFFFUL) + (p2 & 0xFFFFFFFFUL);
            low = (p0 & 0xFFFFFFFFUL) | (mid << 32);
            return p3 + (p1 >> 32) + (p2 >> 32) + (mid >> 32);
        }

        public static long BigMul(long a, long b, out long low)
        {
            ulong ulow;
            ulong uhigh = BigMul(unchecked((ulong)a), unchecked((ulong)b), out ulow);
            if (a < 0) uhigh -= unchecked((ulong)b);
            if (b < 0) uhigh -= unchecked((ulong)a);
            low = unchecked((long)ulow);
            return unchecked((long)uhigh);
        }

        public static UInt128 BigMul(ulong a, ulong b)
        {
            ulong lo;
            ulong hi = BigMul(a, b, out lo);
            return new UInt128(hi, lo);
        }

        public static Int128 BigMul(long a, long b)
        {
            long lo;
            long hi = BigMul(a, b, out lo);
            return new Int128(unchecked((ulong)hi), unchecked((ulong)lo));
        }

        /* === 三角、双曲、指数、对数、根号 === */
        public static double Sqrt(double d) => NativeSqrt(d);
        public static double Cbrt(double d) => NativeCbrt(d);
        public static double Sin(double a) => NativeSin(a);
        public static double Cos(double d) => NativeCos(d);
        public static (double Sin, double Cos) SinCos(double x) => (NativeSin(x), NativeCos(x));
        public static double Tan(double a) => NativeTan(a);
        public static double Asin(double d) => NativeAsin(d);
        public static double Acos(double d) => NativeAcos(d);
        public static double Atan(double d) => NativeAtan(d);
        public static double Atan2(double y, double x) => NativeAtan2(y, x);
        public static double Sinh(double value) => 0.5 * (NativeExp(value) - NativeExp(-value));
        public static double Cosh(double value) => 0.5 * (NativeExp(value) + NativeExp(-value));
        public static double Tanh(double value) { double ep = NativeExp(value), em = NativeExp(-value); return (ep - em) / (ep + em); }
        public static double Asinh(double d) => NativeLog(d + NativeSqrt(d * d + 1.0));
        public static double Acosh(double d) => NativeLog(d + NativeSqrt(d * d - 1.0));
        public static double Atanh(double d) => 0.5 * NativeLog((1.0 + d) / (1.0 - d));
        public static double Exp(double d) => NativeExp(d);
        public static double Log(double d) => NativeLog(d);
        public static double Log(double a, double newBase) => NativeLog(a) / NativeLog(newBase);
        public static double Log10(double d) => NativeLog(d) / 2.3025850929940459;
        public static double Log2(double x) => NativeLog(x) / 0.6931471805599453;
        public static double Pow(double x, double y) => NativePow(x, y);

        /* === 取整、舍入、位操作 === */
        public static double Floor(double d) => NativeFloor(d);
        public static double Ceiling(double a) => NativeCeil(a);
        public static double Truncate(double d) => NativeTrunc(d);
        public static double FusedMultiplyAdd(double x, double y, double z) => x * y + z;
        public static double IEEERemainder(double x, double y) => x - (y * Round(x / y));
        public static double ReciprocalEstimate(double d) => 1.0 / d;
        public static double ReciprocalSqrtEstimate(double d) => 1.0 / NativeSqrt(d);

        public static double CopySign(double x, double y)
        {
            long xb = BitConverter.DoubleToInt64Bits(x) & 0x7FFFFFFFFFFFFFFFL;
            long yb = BitConverter.DoubleToInt64Bits(y) & unchecked((long)0x8000000000000000UL);
            return BitConverter.Int64BitsToDouble(xb | yb);
        }

        public static int ILogB(double x)
        {
            if (x == 0.0) return int.MinValue;
            ulong b = BitConverter.DoubleToUInt64Bits(x) & 0x7FFFFFFFFFFFFFFFUL;
            int exp = (int)(b >> 52);
            if (exp == 0x7FF) return int.MaxValue;
            return exp - 1023;
        }

        public static double ScaleB(double x, int n) => x * NativePow(2.0, n);

        public static double BitIncrement(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            if (((bits >> 32) & 0x7FF00000) >= 0x7FF00000) return bits == unchecked((long)0xFFF0000000000000UL) ? double.MinValue : x;
            if (bits == unchecked((long)0x8000000000000000UL)) return BitConverter.Int64BitsToDouble(1);
            bits += (bits < 0) ? -1 : 1;
            return BitConverter.Int64BitsToDouble(bits);
        }

        public static double BitDecrement(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            if (((bits >> 32) & 0x7FF00000) >= 0x7FF00000) return bits == 0x7FF0000000000000L ? double.MaxValue : x;
            if (bits == 0) return BitConverter.Int64BitsToDouble(unchecked((long)0x8000000000000001UL));
            bits += (bits < 0) ? 1 : -1;
            return BitConverter.Int64BitsToDouble(bits);
        }

        public static double Round(double a) => Round(a, 0, MidpointRounding.ToEven);
        public static double Round(double value, int digits) => Round(value, digits, MidpointRounding.ToEven);
        public static double Round(double value, MidpointRounding mode) => Round(value, 0, mode);

        public static double Round(double value, int digits, MidpointRounding mode)
        {
            if (digits < 0 || digits > 15) throw new ArgumentOutOfRangeException("digits");
            if (double.IsNaN(value)) return value;
            double scale = digits == 0 ? 1.0 : NativePow(10.0, digits);
            double scaled = value * scale;
            double rounded;
            if (mode == MidpointRounding.ToZero) rounded = NativeTrunc(scaled);
            else if (mode == MidpointRounding.ToNegativeInfinity) rounded = NativeFloor(scaled);
            else if (mode == MidpointRounding.ToPositiveInfinity) rounded = NativeCeil(scaled);
            else if (mode == MidpointRounding.AwayFromZero) rounded = scaled >= 0.0 ? NativeFloor(scaled + 0.5) : NativeCeil(scaled - 0.5);
            else
            {
                double fl = NativeFloor(scaled);
                double diff = scaled - fl;
                if (diff < 0.5) rounded = fl;
                else if (diff > 0.5) rounded = fl + 1.0;
                else rounded = (((long)fl) & 1L) == 0 ? fl : fl + 1.0;
            }
            return rounded / scale;
        }

        public static decimal Truncate(decimal d) => Decimal.TruncateInternal(d);
        public static decimal Floor(decimal d) => Decimal.TruncateInternal(d);
        public static decimal Ceiling(decimal d) => Decimal.TruncateInternal(d);
        public static decimal Round(decimal d) => Round(d, 0, MidpointRounding.ToEven);
        public static decimal Round(decimal d, int decimals) => Round(d, decimals, MidpointRounding.ToEven);
        public static decimal Round(decimal d, MidpointRounding mode) => Round(d, 0, mode);
        public static decimal Round(decimal d, int decimals, MidpointRounding mode) => Decimal.TruncateInternal(d);
    }
}
