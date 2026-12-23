using System;
using System.Globalization;

namespace System.Numerics
{
    public struct Vector3 : IEquatable<Vector3>, IFormattable
    {
        public float X;
        public float Y;
        public float Z;

        public static Vector3 Zero => default;
        public static Vector3 One => new Vector3(1f, 1f, 1f);
        public static Vector3 UnitX => new Vector3(1f, 0f, 0f);
        public static Vector3 UnitY => new Vector3(0f, 1f, 0f);
        public static Vector3 UnitZ => new Vector3(0f, 0f, 1f);
        public static Vector3 E => new Vector3(MathF.E, MathF.E, MathF.E);
        public static Vector3 Pi => new Vector3(MathF.PI, MathF.PI, MathF.PI);
        public static Vector3 Tau => new Vector3(MathF.Tau, MathF.Tau, MathF.Tau);
        public static Vector3 NegativeZero => new Vector3(-0.0f, -0.0f, -0.0f);
        public static Vector3 AllBitsSet
        {
            get
            {
                float allOnes = BitConverter.Int32BitsToSingle(-1);
                return new Vector3(allOnes, allOnes, allOnes);
            }
        }

        public Vector3(float value) { X = value; Y = value; Z = value; }
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public Vector3(Vector2 value, float z) { X = value.X; Y = value.Y; Z = z; }
        public Vector3(ReadOnlySpan<float> values)
        {
            if (values.Length < 3)
                throw new ArgumentOutOfRangeException(nameof(values));
            X = values[0];
            Y = values[1];
            Z = values[2];
        }

        public static Vector3 Create(float value) => new Vector3(value);
        public static Vector3 Create(float x, float y, float z) => new Vector3(x, y, z);
        public static Vector3 Create(Vector2 value, float z) => new Vector3(value, z);
        public static Vector3 CreateScalar(float value) => new Vector3(value, 0f, 0f);
        public static Vector3 CreateScalarUnsafe(float value) => new Vector3(value, 0f, 0f);

        public float this[int index]
        {
            get => index switch
            {
                0 => X,
                1 => Y,
                2 => Z,
                _ => throw new ArgumentOutOfRangeException(nameof(index)),
            };
            set
            {
                switch (index)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(index));
                }
            }
        }

        public float GetElement(int index) => this[index];
        public Vector3 WithElement(int index, float value)
        {
            Vector3 copy = this;
            copy[index] = value;
            return copy;
        }
        public float ToScalar() => X;

        public Vector2 AsVector2() => new Vector2(X, Y);
        public Vector4 AsVector4() => new Vector4(X, Y, Z, 0f);
        public Vector4 AsVector4Unsafe() => new Vector4(X, Y, Z, 0f);

        public void CopyTo(float[] array)
        {
            if (array is null) throw new NullReferenceException();
            if (array.Length < 3) throw new ArgumentException("Destination array is not long enough.", nameof(array));
            array[0] = X; array[1] = Y; array[2] = Z;
        }

        public void CopyTo(float[] array, int index)
        {
            if (array is null) throw new NullReferenceException();
            if ((uint)index >= (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < 3) throw new ArgumentException("Destination array is not long enough.");
            array[index] = X; array[index + 1] = Y; array[index + 2] = Z;
        }

        public void CopyTo(Span<float> destination)
        {
            if (destination.Length < 3) throw new ArgumentException("Destination span is not long enough.", nameof(destination));
            destination[0] = X; destination[1] = Y; destination[2] = Z;
        }

        public bool TryCopyTo(Span<float> destination)
        {
            if (destination.Length < 3) return false;
            destination[0] = X; destination[1] = Y; destination[2] = Z;
            return true;
        }

        public float LengthSquared() => X * X + Y * Y + Z * Z;
        public float Length() => MathF.Sqrt(LengthSquared());
        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vector3 Cross(Vector3 a, Vector3 b)
            => new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static float DistanceSquared(Vector3 a, Vector3 b)
        {
            Vector3 diff = a - b;
            return Dot(diff, diff);
        }
        public static float Distance(Vector3 a, Vector3 b) => MathF.Sqrt(DistanceSquared(a, b));
        public static Vector3 Normalize(Vector3 v) => v / v.Length();
        public static Vector3 Reflect(Vector3 vector, Vector3 normal) => vector - (2f * Dot(vector, normal) * normal);
        public static Vector3 Clamp(Vector3 value1, Vector3 min, Vector3 max) => Min(Max(value1, min), max);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => (a * (1f - t)) + (b * t);
        public static Vector3 Lerp(Vector3 a, Vector3 b, Vector3 t) => (a * (One - t)) + (b * t);

        public static Vector3 Transform(Vector3 v, Matrix4x4 m)
            => new Vector3(
                v.X * m.M11 + v.Y * m.M21 + v.Z * m.M31 + m.M41,
                v.X * m.M12 + v.Y * m.M22 + v.Z * m.M32 + m.M42,
                v.X * m.M13 + v.Y * m.M23 + v.Z * m.M33 + m.M43);

        public static Vector3 TransformNormal(Vector3 normal, Matrix4x4 matrix)
            => new Vector3(
                normal.X * matrix.M11 + normal.Y * matrix.M21 + normal.Z * matrix.M31,
                normal.X * matrix.M12 + normal.Y * matrix.M22 + normal.Z * matrix.M32,
                normal.X * matrix.M13 + normal.Y * matrix.M23 + normal.Z * matrix.M33);

        public static Vector3 Transform(Vector3 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wx2 = rotation.W * x2, wy2 = rotation.W * y2, wz2 = rotation.W * z2;
            float xy2 = rotation.X * y2, xz2 = rotation.X * z2, yz2 = rotation.Y * z2;
            float ww = rotation.W * rotation.W, xx = rotation.X * rotation.X, yy = rotation.Y * rotation.Y, zz = rotation.Z * rotation.Z;
            return new Vector3(
                value.X * (ww + xx - yy - zz) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (ww - xx + yy - zz) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (ww - xx - yy + zz));
        }

        public static Vector3 Abs(Vector3 value) => new Vector3(MathF.Abs(value.X), MathF.Abs(value.Y), MathF.Abs(value.Z));
        public static Vector3 Add(Vector3 left, Vector3 right) => left + right;
        public static Vector3 Subtract(Vector3 left, Vector3 right) => left - right;
        public static Vector3 Multiply(Vector3 left, Vector3 right) => left * right;
        public static Vector3 Multiply(Vector3 left, float right) => left * right;
        public static Vector3 Multiply(float left, Vector3 right) => left * right;
        public static Vector3 Divide(Vector3 left, Vector3 right) => left / right;
        public static Vector3 Divide(Vector3 left, float divisor) => left / divisor;
        public static Vector3 Negate(Vector3 value) => -value;
        public static Vector3 SquareRoot(Vector3 value) => new Vector3(MathF.Sqrt(value.X), MathF.Sqrt(value.Y), MathF.Sqrt(value.Z));
        public static Vector3 FusedMultiplyAdd(Vector3 left, Vector3 right, Vector3 addend)
            => new Vector3(MathF.FusedMultiplyAdd(left.X, right.X, addend.X), MathF.FusedMultiplyAdd(left.Y, right.Y, addend.Y), MathF.FusedMultiplyAdd(left.Z, right.Z, addend.Z));
        public static Vector3 MultiplyAddEstimate(Vector3 left, Vector3 right, Vector3 addend) => left * right + addend;
        public static Vector3 CopySign(Vector3 value, Vector3 sign)
            => new Vector3(MathF.CopySign(value.X, sign.X), MathF.CopySign(value.Y, sign.Y), MathF.CopySign(value.Z, sign.Z));
        public static Vector3 Sin(Vector3 x) => new Vector3(MathF.Sin(x.X), MathF.Sin(x.Y), MathF.Sin(x.Z));
        public static Vector3 Cos(Vector3 x) => new Vector3(MathF.Cos(x.X), MathF.Cos(x.Y), MathF.Cos(x.Z));
        public static (Vector3 Sin, Vector3 Cos) SinCos(Vector3 x)
        {
            (float sx, float cx) = MathF.SinCos(x.X);
            (float sy, float cy) = MathF.SinCos(x.Y);
            (float sz, float cz) = MathF.SinCos(x.Z);
            return (new Vector3(sx, sy, sz), new Vector3(cx, cy, cz));
        }
        public static Vector3 Exp(Vector3 x) => new Vector3(MathF.Exp(x.X), MathF.Exp(x.Y), MathF.Exp(x.Z));
        public static Vector3 Log(Vector3 x) => new Vector3(MathF.Log(x.X), MathF.Log(x.Y), MathF.Log(x.Z));
        public static Vector3 Log2(Vector3 x) => new Vector3(MathF.Log2(x.X), MathF.Log2(x.Y), MathF.Log2(x.Z));
        public static Vector3 Round(Vector3 x) => new Vector3(MathF.Round(x.X), MathF.Round(x.Y), MathF.Round(x.Z));
        public static Vector3 Round(Vector3 x, MidpointRounding mode) => new Vector3(MathF.Round(x.X, mode), MathF.Round(x.Y, mode), MathF.Round(x.Z, mode));
        public static Vector3 Truncate(Vector3 x) => new Vector3(MathF.Truncate(x.X), MathF.Truncate(x.Y), MathF.Truncate(x.Z));
        public static Vector3 Hypot(Vector3 x, Vector3 y)
            => new Vector3(VectorScalarHelper.Hypot(x.X, y.X), VectorScalarHelper.Hypot(x.Y, y.Y), VectorScalarHelper.Hypot(x.Z, y.Z));
        public static Vector3 DegreesToRadians(Vector3 degrees) => degrees * (MathF.PI / 180.0f);
        public static Vector3 RadiansToDegrees(Vector3 radians) => radians * (180.0f / MathF.PI);

        public static Vector3 Min(Vector3 value1, Vector3 value2)
            => new Vector3(VectorScalarHelper.Min(value1.X, value2.X), VectorScalarHelper.Min(value1.Y, value2.Y), VectorScalarHelper.Min(value1.Z, value2.Z));
        public static Vector3 Max(Vector3 value1, Vector3 value2)
            => new Vector3(VectorScalarHelper.Max(value1.X, value2.X), VectorScalarHelper.Max(value1.Y, value2.Y), VectorScalarHelper.Max(value1.Z, value2.Z));
        public static Vector3 MinNumber(Vector3 x, Vector3 y)
            => new Vector3(float.MinNumber(x.X, y.X), float.MinNumber(x.Y, y.Y), float.MinNumber(x.Z, y.Z));
        public static Vector3 MaxNumber(Vector3 x, Vector3 y)
            => new Vector3(float.MaxNumber(x.X, y.X), float.MaxNumber(x.Y, y.Y), float.MaxNumber(x.Z, y.Z));
        public static Vector3 MinMagnitude(Vector3 x, Vector3 y)
            => new Vector3(float.MinMagnitude(x.X, y.X), float.MinMagnitude(x.Y, y.Y), float.MinMagnitude(x.Z, y.Z));
        public static Vector3 MaxMagnitude(Vector3 x, Vector3 y)
            => new Vector3(float.MaxMagnitude(x.X, y.X), float.MaxMagnitude(x.Y, y.Y), float.MaxMagnitude(x.Z, y.Z));
        public static Vector3 MinMagnitudeNumber(Vector3 x, Vector3 y)
            => new Vector3(float.MinMagnitudeNumber(x.X, y.X), float.MinMagnitudeNumber(x.Y, y.Y), float.MinMagnitudeNumber(x.Z, y.Z));
        public static Vector3 MaxMagnitudeNumber(Vector3 x, Vector3 y)
            => new Vector3(float.MaxMagnitudeNumber(x.X, y.X), float.MaxMagnitudeNumber(x.Y, y.Y), float.MaxMagnitudeNumber(x.Z, y.Z));

        public static float Sum(Vector3 value) => value.X + value.Y + value.Z;
        public static Vector3 Shuffle(Vector3 vector, byte xIndex, byte yIndex, byte zIndex)
            => new Vector3(vector[xIndex], vector[yIndex], vector[zIndex]);

        public static Vector3 ConditionalSelect(Vector3 condition, Vector3 left, Vector3 right)
            => new Vector3(
                VectorScalarHelper.Select(condition.X, left.X, right.X),
                VectorScalarHelper.Select(condition.Y, left.Y, right.Y),
                VectorScalarHelper.Select(condition.Z, left.Z, right.Z));

        public static bool All(Vector3 vector, float value) => vector.X == value && vector.Y == value && vector.Z == value;
        public static bool Any(Vector3 vector, float value) => vector.X == value || vector.Y == value || vector.Z == value;
        public static bool None(Vector3 vector, float value) => vector.X != value && vector.Y != value && vector.Z != value;
        public static bool AllWhereAllBitsSet(Vector3 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) && VectorScalarHelper.IsAllBitsSet(vector.Y) && VectorScalarHelper.IsAllBitsSet(vector.Z);
        public static bool AnyWhereAllBitsSet(Vector3 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) || VectorScalarHelper.IsAllBitsSet(vector.Y) || VectorScalarHelper.IsAllBitsSet(vector.Z);
        public static bool NoneWhereAllBitsSet(Vector3 vector)
            => !VectorScalarHelper.IsAllBitsSet(vector.X) && !VectorScalarHelper.IsAllBitsSet(vector.Y) && !VectorScalarHelper.IsAllBitsSet(vector.Z);
        public static int Count(Vector3 vector, float value)
            => (vector.X == value ? 1 : 0) + (vector.Y == value ? 1 : 0) + (vector.Z == value ? 1 : 0);
        public static int CountWhereAllBitsSet(Vector3 vector)
            => (VectorScalarHelper.IsAllBitsSet(vector.X) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.Z) ? 1 : 0);
        public static int IndexOf(Vector3 vector, float value)
            => vector.X == value ? 0 : (vector.Y == value ? 1 : (vector.Z == value ? 2 : -1));
        public static int LastIndexOf(Vector3 vector, float value)
            => vector.Z == value ? 2 : (vector.Y == value ? 1 : (vector.X == value ? 0 : -1));
        public static int IndexOfWhereAllBitsSet(Vector3 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : (VectorScalarHelper.IsAllBitsSet(vector.Z) ? 2 : -1));
        public static int LastIndexOfWhereAllBitsSet(Vector3 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.Z) ? 2 : (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : (VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : -1));

        public static bool EqualsAny(Vector3 left, Vector3 right) => left.X == right.X || left.Y == right.Y || left.Z == right.Z;
        public static bool GreaterThanAll(Vector3 left, Vector3 right) => left.X > right.X && left.Y > right.Y && left.Z > right.Z;
        public static bool GreaterThanAny(Vector3 left, Vector3 right) => left.X > right.X || left.Y > right.Y || left.Z > right.Z;
        public static bool GreaterThanOrEqualAll(Vector3 left, Vector3 right) => left.X >= right.X && left.Y >= right.Y && left.Z >= right.Z;
        public static bool GreaterThanOrEqualAny(Vector3 left, Vector3 right) => left.X >= right.X || left.Y >= right.Y || left.Z >= right.Z;
        public static bool LessThanAll(Vector3 left, Vector3 right) => left.X < right.X && left.Y < right.Y && left.Z < right.Z;
        public static bool LessThanAny(Vector3 left, Vector3 right) => left.X < right.X || left.Y < right.Y || left.Z < right.Z;
        public static bool LessThanOrEqualAll(Vector3 left, Vector3 right) => left.X <= right.X && left.Y <= right.Y && left.Z <= right.Z;
        public static bool LessThanOrEqualAny(Vector3 left, Vector3 right) => left.X <= right.X || left.Y <= right.Y || left.Z <= right.Z;

        public uint ExtractMostSignificantBits()
            => VectorScalarHelper.SignBit(X) | (VectorScalarHelper.SignBit(Y) << 1) | (VectorScalarHelper.SignBit(Z) << 2);

        public static Vector3 IsEvenInteger(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.Z)));
        public static Vector3 IsOddInteger(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.Z)));
        public static Vector3 IsInteger(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.Z)));
        public static Vector3 IsFinite(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.Z)));
        public static Vector3 IsInfinity(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.Z)));
        public static Vector3 IsPositiveInfinity(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.Z)));
        public static Vector3 IsNegativeInfinity(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.Z)));
        public static Vector3 IsNaN(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.Z)));
        public static Vector3 IsNegative(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.Z)));
        public static Vector3 IsPositive(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.Z)));
        public static Vector3 IsNormal(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.Z)));
        public static Vector3 IsSubnormal(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.Z)));
        public static Vector3 IsZero(Vector3 vector) => new Vector3(VectorScalarHelper.AllBitsOrZero(vector.X == 0f), VectorScalarHelper.AllBitsOrZero(vector.Y == 0f), VectorScalarHelper.AllBitsOrZero(vector.Z == 0f));

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3 operator -(Vector3 v) => new Vector3(-v.X, -v.Y, -v.Z);
        public static Vector3 operator *(Vector3 a, Vector3 b) => new Vector3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
        public static Vector3 operator *(Vector3 v, float s) => new Vector3(v.X * s, v.Y * s, v.Z * s);
        public static Vector3 operator *(float s, Vector3 v) => new Vector3(v.X * s, v.Y * s, v.Z * s);
        public static Vector3 operator /(Vector3 a, Vector3 b) => new Vector3(a.X / b.X, a.Y / b.Y, a.Z / b.Z);
        public static Vector3 operator /(Vector3 v, float s) => new Vector3(v.X / s, v.Y / s, v.Z / s);

        public bool Equals(Vector3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is Vector3 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public static bool operator ==(Vector3 a, Vector3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);

        public override string ToString() => ToString("G", CultureInfo.CurrentCulture);
        public string ToString(string format) => ToString(format, CultureInfo.CurrentCulture);
        public string ToString(string format, IFormatProvider formatProvider)
        {
            string sep = NumberFormatInfo.GetInstance(formatProvider).NumberGroupSeparator;
            return "<" + X.ToString(format, formatProvider) + sep + " " + Y.ToString(format, formatProvider) + sep + " " + Z.ToString(format, formatProvider) + ">";
        }
    }
}
