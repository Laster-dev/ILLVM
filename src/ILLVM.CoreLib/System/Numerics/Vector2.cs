using System;
using System.Globalization;

namespace System.Numerics
{
    public struct Vector2 : IEquatable<Vector2>, IFormattable
    {
        public float X;
        public float Y;

        public static Vector2 Zero => default;
        public static Vector2 One => new Vector2(1f, 1f);
        public static Vector2 UnitX => new Vector2(1f, 0f);
        public static Vector2 UnitY => new Vector2(0f, 1f);
        public static Vector2 E => new Vector2(MathF.E, MathF.E);
        public static Vector2 Pi => new Vector2(MathF.PI, MathF.PI);
        public static Vector2 Tau => new Vector2(MathF.Tau, MathF.Tau);
        public static Vector2 NegativeZero => new Vector2(-0.0f, -0.0f);
        public static Vector2 AllBitsSet
        {
            get
            {
                float allOnes = BitConverter.Int32BitsToSingle(-1);
                return new Vector2(allOnes, allOnes);
            }
        }

        public Vector2(float value)
        {
            X = value;
            Y = value;
        }

        public Vector2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public Vector2(ReadOnlySpan<float> values)
        {
            if (values.Length < 2)
                throw new ArgumentOutOfRangeException(nameof(values));
            X = values[0];
            Y = values[1];
        }

        public static Vector2 Create(float value) => new Vector2(value);
        public static Vector2 Create(float x, float y) => new Vector2(x, y);
        public static Vector2 CreateScalar(float value) => new Vector2(value, 0f);
        public static Vector2 CreateScalarUnsafe(float value) => new Vector2(value, 0f);

        public float this[int index]
        {
            get => index switch
            {
                0 => X,
                1 => Y,
                _ => throw new ArgumentOutOfRangeException(nameof(index)),
            };
            set
            {
                switch (index)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(index));
                }
            }
        }

        public float GetElement(int index) => this[index];

        public Vector2 WithElement(int index, float value)
        {
            Vector2 copy = this;
            copy[index] = value;
            return copy;
        }

        public float ToScalar() => X;

        public Vector3 AsVector3() => new Vector3(X, Y, 0f);
        public Vector3 AsVector3Unsafe() => new Vector3(X, Y, 0f);

        public void CopyTo(float[] array)
        {
            if (array is null) throw new NullReferenceException();
            if (array.Length < 2) throw new ArgumentException("Destination array is not long enough.", nameof(array));
            array[0] = X;
            array[1] = Y;
        }

        public void CopyTo(float[] array, int index)
        {
            if (array is null) throw new NullReferenceException();
            if ((uint)index >= (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < 2) throw new ArgumentException("Destination array is not long enough.");
            array[index] = X;
            array[index + 1] = Y;
        }

        public void CopyTo(Span<float> destination)
        {
            if (destination.Length < 2) throw new ArgumentException("Destination span is not long enough.", nameof(destination));
            destination[0] = X;
            destination[1] = Y;
        }

        public bool TryCopyTo(Span<float> destination)
        {
            if (destination.Length < 2) return false;
            destination[0] = X;
            destination[1] = Y;
            return true;
        }

        public float LengthSquared() => X * X + Y * Y;
        public float Length() => MathF.Sqrt(X * X + Y * Y);
        public static float Dot(Vector2 value1, Vector2 value2) => value1.X * value2.X + value1.Y * value2.Y;
        public static float Cross(Vector2 value1, Vector2 value2) => value1.X * value2.Y - value1.Y * value2.X;
        public static float DistanceSquared(Vector2 value1, Vector2 value2)
        {
            Vector2 difference = value1 - value2;
            return Dot(difference, difference);
        }
        public static float Distance(Vector2 value1, Vector2 value2) => MathF.Sqrt(DistanceSquared(value1, value2));
        public static Vector2 Normalize(Vector2 value) => value / value.Length();
        public static Vector2 Reflect(Vector2 vector, Vector2 normal) => vector - (2f * Dot(vector, normal) * normal);

        public static Vector2 Clamp(Vector2 value1, Vector2 min, Vector2 max)
            => Min(Max(value1, min), max);

        public static Vector2 Lerp(Vector2 value1, Vector2 value2, float amount)
            => (value1 * (1f - amount)) + (value2 * amount);

        public static Vector2 Lerp(Vector2 value1, Vector2 value2, Vector2 amount)
            => (value1 * (One - amount)) + (value2 * amount);

        public static Vector2 Transform(Vector2 position, Matrix3x2 matrix)
            => new Vector2(
                position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M31,
                position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M32);

        public static Vector2 Transform(Vector2 position, Matrix4x4 matrix)
            => new Vector2(
                position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41,
                position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42);

        public static Vector2 Transform(Vector2 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X;
            float y2 = rotation.Y + rotation.Y;
            float z2 = rotation.Z + rotation.Z;
            float wz2 = rotation.W * z2;
            float xy2 = rotation.X * y2;
            float ww = rotation.W * rotation.W;
            float xx = rotation.X * rotation.X;
            float yy = rotation.Y * rotation.Y;
            float zz = rotation.Z * rotation.Z;
            return new Vector2(
                value.X * (ww + xx - yy - zz) + value.Y * (xy2 - wz2),
                value.X * (xy2 + wz2) + value.Y * (ww - xx + yy - zz));
        }

        public static Vector2 TransformNormal(Vector2 normal, Matrix3x2 matrix)
            => new Vector2(
                normal.X * matrix.M11 + normal.Y * matrix.M21,
                normal.X * matrix.M12 + normal.Y * matrix.M22);

        public static Vector2 TransformNormal(Vector2 normal, Matrix4x4 matrix)
            => new Vector2(
                normal.X * matrix.M11 + normal.Y * matrix.M21,
                normal.X * matrix.M12 + normal.Y * matrix.M22);

        public static Vector2 Abs(Vector2 value) => new Vector2(MathF.Abs(value.X), MathF.Abs(value.Y));
        public static Vector2 Add(Vector2 left, Vector2 right) => left + right;
        public static Vector2 Subtract(Vector2 left, Vector2 right) => left - right;
        public static Vector2 Multiply(Vector2 left, Vector2 right) => left * right;
        public static Vector2 Multiply(Vector2 left, float right) => left * right;
        public static Vector2 Multiply(float left, Vector2 right) => left * right;
        public static Vector2 Divide(Vector2 left, Vector2 right) => left / right;
        public static Vector2 Divide(Vector2 left, float divisor) => left / divisor;
        public static Vector2 Negate(Vector2 value) => -value;
        public static Vector2 SquareRoot(Vector2 value) => new Vector2(MathF.Sqrt(value.X), MathF.Sqrt(value.Y));
        public static Vector2 FusedMultiplyAdd(Vector2 left, Vector2 right, Vector2 addend)
            => new Vector2(MathF.FusedMultiplyAdd(left.X, right.X, addend.X), MathF.FusedMultiplyAdd(left.Y, right.Y, addend.Y));
        public static Vector2 MultiplyAddEstimate(Vector2 left, Vector2 right, Vector2 addend)
            => left * right + addend;
        public static Vector2 CopySign(Vector2 value, Vector2 sign)
            => new Vector2(MathF.CopySign(value.X, sign.X), MathF.CopySign(value.Y, sign.Y));
        public static Vector2 Sin(Vector2 x) => new Vector2(MathF.Sin(x.X), MathF.Sin(x.Y));
        public static Vector2 Cos(Vector2 x) => new Vector2(MathF.Cos(x.X), MathF.Cos(x.Y));
        public static (Vector2 Sin, Vector2 Cos) SinCos(Vector2 x)
        {
            (float sx, float cx) = MathF.SinCos(x.X);
            (float sy, float cy) = MathF.SinCos(x.Y);
            return (new Vector2(sx, sy), new Vector2(cx, cy));
        }
        public static Vector2 Exp(Vector2 x) => new Vector2(MathF.Exp(x.X), MathF.Exp(x.Y));
        public static Vector2 Log(Vector2 x) => new Vector2(MathF.Log(x.X), MathF.Log(x.Y));
        public static Vector2 Log2(Vector2 x) => new Vector2(MathF.Log2(x.X), MathF.Log2(x.Y));
        public static Vector2 Round(Vector2 x) => new Vector2(MathF.Round(x.X), MathF.Round(x.Y));
        public static Vector2 Round(Vector2 x, MidpointRounding mode) => new Vector2(MathF.Round(x.X, mode), MathF.Round(x.Y, mode));
        public static Vector2 Truncate(Vector2 x) => new Vector2(MathF.Truncate(x.X), MathF.Truncate(x.Y));
        public static Vector2 Hypot(Vector2 x, Vector2 y) => new Vector2(VectorScalarHelper.Hypot(x.X, y.X), VectorScalarHelper.Hypot(x.Y, y.Y));
        public static Vector2 DegreesToRadians(Vector2 degrees) => degrees * (MathF.PI / 180.0f);
        public static Vector2 RadiansToDegrees(Vector2 radians) => radians * (180.0f / MathF.PI);

        public static Vector2 Min(Vector2 value1, Vector2 value2)
            => new Vector2(VectorScalarHelper.Min(value1.X, value2.X), VectorScalarHelper.Min(value1.Y, value2.Y));
        public static Vector2 Max(Vector2 value1, Vector2 value2)
            => new Vector2(VectorScalarHelper.Max(value1.X, value2.X), VectorScalarHelper.Max(value1.Y, value2.Y));
        public static Vector2 MinNumber(Vector2 x, Vector2 y)
            => new Vector2(float.MinNumber(x.X, y.X), float.MinNumber(x.Y, y.Y));
        public static Vector2 MaxNumber(Vector2 x, Vector2 y)
            => new Vector2(float.MaxNumber(x.X, y.X), float.MaxNumber(x.Y, y.Y));
        public static Vector2 MinMagnitude(Vector2 x, Vector2 y)
            => new Vector2(float.MinMagnitude(x.X, y.X), float.MinMagnitude(x.Y, y.Y));
        public static Vector2 MaxMagnitude(Vector2 x, Vector2 y)
            => new Vector2(float.MaxMagnitude(x.X, y.X), float.MaxMagnitude(x.Y, y.Y));
        public static Vector2 MinMagnitudeNumber(Vector2 x, Vector2 y)
            => new Vector2(float.MinMagnitudeNumber(x.X, y.X), float.MinMagnitudeNumber(x.Y, y.Y));
        public static Vector2 MaxMagnitudeNumber(Vector2 x, Vector2 y)
            => new Vector2(float.MaxMagnitudeNumber(x.X, y.X), float.MaxMagnitudeNumber(x.Y, y.Y));

        public static float Sum(Vector2 value) => value.X + value.Y;
        public static Vector2 Shuffle(Vector2 vector, byte xIndex, byte yIndex)
            => new Vector2(vector[xIndex], vector[yIndex]);

        public static Vector2 ConditionalSelect(Vector2 condition, Vector2 left, Vector2 right)
            => new Vector2(
                VectorScalarHelper.Select(condition.X, left.X, right.X),
                VectorScalarHelper.Select(condition.Y, left.Y, right.Y));

        public static bool All(Vector2 vector, float value) => vector.X == value && vector.Y == value;
        public static bool Any(Vector2 vector, float value) => vector.X == value || vector.Y == value;
        public static bool None(Vector2 vector, float value) => vector.X != value && vector.Y != value;
        public static bool AllWhereAllBitsSet(Vector2 vector) => VectorScalarHelper.IsAllBitsSet(vector.X) && VectorScalarHelper.IsAllBitsSet(vector.Y);
        public static bool AnyWhereAllBitsSet(Vector2 vector) => VectorScalarHelper.IsAllBitsSet(vector.X) || VectorScalarHelper.IsAllBitsSet(vector.Y);
        public static bool NoneWhereAllBitsSet(Vector2 vector) => !VectorScalarHelper.IsAllBitsSet(vector.X) && !VectorScalarHelper.IsAllBitsSet(vector.Y);
        public static int Count(Vector2 vector, float value) => (vector.X == value ? 1 : 0) + (vector.Y == value ? 1 : 0);
        public static int CountWhereAllBitsSet(Vector2 vector) => (VectorScalarHelper.IsAllBitsSet(vector.X) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : 0);
        public static int IndexOf(Vector2 vector, float value) => vector.X == value ? 0 : (vector.Y == value ? 1 : -1);
        public static int LastIndexOf(Vector2 vector, float value) => vector.Y == value ? 1 : (vector.X == value ? 0 : -1);
        public static int IndexOfWhereAllBitsSet(Vector2 vector) => VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : -1);
        public static int LastIndexOfWhereAllBitsSet(Vector2 vector) => VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : (VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : -1);

        public static bool EqualsAny(Vector2 left, Vector2 right) => left.X == right.X || left.Y == right.Y;
        public static bool GreaterThanAll(Vector2 left, Vector2 right) => left.X > right.X && left.Y > right.Y;
        public static bool GreaterThanAny(Vector2 left, Vector2 right) => left.X > right.X || left.Y > right.Y;
        public static bool GreaterThanOrEqualAll(Vector2 left, Vector2 right) => left.X >= right.X && left.Y >= right.Y;
        public static bool GreaterThanOrEqualAny(Vector2 left, Vector2 right) => left.X >= right.X || left.Y >= right.Y;
        public static bool LessThanAll(Vector2 left, Vector2 right) => left.X < right.X && left.Y < right.Y;
        public static bool LessThanAny(Vector2 left, Vector2 right) => left.X < right.X || left.Y < right.Y;
        public static bool LessThanOrEqualAll(Vector2 left, Vector2 right) => left.X <= right.X && left.Y <= right.Y;
        public static bool LessThanOrEqualAny(Vector2 left, Vector2 right) => left.X <= right.X || left.Y <= right.Y;

        public uint ExtractMostSignificantBits()
        {
            uint bx = (uint)BitConverter.SingleToInt32Bits(X) >> 31;
            uint by = (uint)BitConverter.SingleToInt32Bits(Y) >> 31;
            return bx | (by << 1);
        }

        public static Vector2 IsEvenInteger(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.Y)));
        public static Vector2 IsOddInteger(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.Y)));
        public static Vector2 IsInteger(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.Y)));
        public static Vector2 IsFinite(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.Y)));
        public static Vector2 IsInfinity(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.Y)));
        public static Vector2 IsPositiveInfinity(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.Y)));
        public static Vector2 IsNegativeInfinity(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.Y)));
        public static Vector2 IsNaN(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.Y)));
        public static Vector2 IsNegative(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.Y)));
        public static Vector2 IsPositive(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.Y)));
        public static Vector2 IsNormal(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.Y)));
        public static Vector2 IsSubnormal(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.Y)));
        public static Vector2 IsZero(Vector2 vector) => new Vector2(VectorScalarHelper.AllBitsOrZero(vector.X == 0f), VectorScalarHelper.AllBitsOrZero(vector.Y == 0f));

        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.X + b.X, a.Y + b.Y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.X - b.X, a.Y - b.Y);
        public static Vector2 operator -(Vector2 v) => new Vector2(-v.X, -v.Y);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.X * b.X, a.Y * b.Y);
        public static Vector2 operator *(Vector2 v, float s) => new Vector2(v.X * s, v.Y * s);
        public static Vector2 operator *(float s, Vector2 v) => new Vector2(v.X * s, v.Y * s);
        public static Vector2 operator /(Vector2 a, Vector2 b) => new Vector2(a.X / b.X, a.Y / b.Y);
        public static Vector2 operator /(Vector2 v, float s) => new Vector2(v.X / s, v.Y / s);

        public bool Equals(Vector2 other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is Vector2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public static bool operator ==(Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);

        public override string ToString() => ToString("G", CultureInfo.CurrentCulture);
        public string ToString(string format) => ToString(format, CultureInfo.CurrentCulture);
        public string ToString(string format, IFormatProvider formatProvider)
        {
            string sep = NumberFormatInfo.GetInstance(formatProvider).NumberGroupSeparator;
            return "<" + X.ToString(format, formatProvider) + sep + " " + Y.ToString(format, formatProvider) + ">";
        }
    }

    internal static class VectorScalarHelper
    {
        internal static float Hypot(float x, float y)
        {
            x = MathF.Abs(x);
            y = MathF.Abs(y);
            if (float.IsInfinity(x) || float.IsInfinity(y)) return float.PositiveInfinity;
            if (float.IsNaN(x)) return x;
            if (float.IsNaN(y)) return y;
            float max = Max(x, y);
            if (max == 0f) return 0f;
            float rx = x / max;
            float ry = y / max;
            return max * MathF.Sqrt(rx * rx + ry * ry);
        }

        internal static float Min(float a, float b)
        {
            if (float.IsNaN(a)) return a;
            if (float.IsNaN(b)) return b;
            if (a == 0f && b == 0f)
                return float.IsNegative(a) ? a : b;
            return a < b ? a : b;
        }

        internal static float Max(float a, float b)
        {
            if (float.IsNaN(a)) return a;
            if (float.IsNaN(b)) return b;
            if (a == 0f && b == 0f)
                return float.IsNegative(a) ? b : a;
            return a > b ? a : b;
        }

        internal static float Select(float condition, float left, float right)
        {
            int c = BitConverter.SingleToInt32Bits(condition);
            int l = BitConverter.SingleToInt32Bits(left);
            int r = BitConverter.SingleToInt32Bits(right);
            return BitConverter.Int32BitsToSingle((l & c) | (r & ~c));
        }

        internal static bool IsAllBitsSet(float f) => BitConverter.SingleToInt32Bits(f) == -1;
        internal static float AllBitsOrZero(bool cond) => cond ? BitConverter.Int32BitsToSingle(-1) : 0f;
        internal static uint SignBit(float f) => (uint)BitConverter.SingleToInt32Bits(f) >> 31;
    }
}
