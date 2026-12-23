using System;
using System.Globalization;

namespace System.Numerics
{
    public struct Vector4 : IEquatable<Vector4>, IFormattable
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public static Vector4 Zero => default;
        public static Vector4 One => new Vector4(1f, 1f, 1f, 1f);
        public static Vector4 UnitX => new Vector4(1f, 0f, 0f, 0f);
        public static Vector4 UnitY => new Vector4(0f, 1f, 0f, 0f);
        public static Vector4 UnitZ => new Vector4(0f, 0f, 1f, 0f);
        public static Vector4 UnitW => new Vector4(0f, 0f, 0f, 1f);
        public static Vector4 E => new Vector4(MathF.E, MathF.E, MathF.E, MathF.E);
        public static Vector4 Pi => new Vector4(MathF.PI, MathF.PI, MathF.PI, MathF.PI);
        public static Vector4 Tau => new Vector4(MathF.Tau, MathF.Tau, MathF.Tau, MathF.Tau);
        public static Vector4 NegativeZero => new Vector4(-0.0f, -0.0f, -0.0f, -0.0f);
        public static Vector4 AllBitsSet
        {
            get
            {
                float allOnes = BitConverter.Int32BitsToSingle(-1);
                return new Vector4(allOnes, allOnes, allOnes, allOnes);
            }
        }

        public Vector4(float value) { X = value; Y = value; Z = value; W = value; }
        public Vector4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public Vector4(Vector2 value, float z, float w) { X = value.X; Y = value.Y; Z = z; W = w; }
        public Vector4(Vector3 v, float w) { X = v.X; Y = v.Y; Z = v.Z; W = w; }
        public Vector4(ReadOnlySpan<float> values)
        {
            if (values.Length < 4)
                throw new ArgumentOutOfRangeException(nameof(values));
            X = values[0]; Y = values[1]; Z = values[2]; W = values[3];
        }

        public static Vector4 Create(float value) => new Vector4(value);
        public static Vector4 Create(float x, float y, float z, float w) => new Vector4(x, y, z, w);
        public static Vector4 Create(Vector2 value, float z, float w) => new Vector4(value, z, w);
        public static Vector4 Create(Vector3 v, float w) => new Vector4(v, w);
        public static Vector4 CreateScalar(float value) => new Vector4(value, 0f, 0f, 0f);
        public static Vector4 CreateScalarUnsafe(float value) => new Vector4(value, 0f, 0f, 0f);

        public float this[int index]
        {
            get => index switch
            {
                0 => X,
                1 => Y,
                2 => Z,
                3 => W,
                _ => throw new ArgumentOutOfRangeException(nameof(index)),
            };
            set
            {
                switch (index)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    case 3: W = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(index));
                }
            }
        }

        public float GetElement(int index) => this[index];
        public Vector4 WithElement(int index, float value)
        {
            Vector4 copy = this;
            copy[index] = value;
            return copy;
        }
        public float ToScalar() => X;

        public Vector2 AsVector2() => new Vector2(X, Y);
        public Vector3 AsVector3() => new Vector3(X, Y, Z);

        public void CopyTo(float[] array)
        {
            if (array is null) throw new NullReferenceException();
            if (array.Length < 4) throw new ArgumentException("Destination array is not long enough.", nameof(array));
            array[0] = X; array[1] = Y; array[2] = Z; array[3] = W;
        }

        public void CopyTo(float[] array, int index)
        {
            if (array is null) throw new NullReferenceException();
            if ((uint)index >= (uint)array.Length) throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < 4) throw new ArgumentException("Destination array is not long enough.");
            array[index] = X; array[index + 1] = Y; array[index + 2] = Z; array[index + 3] = W;
        }

        public void CopyTo(Span<float> destination)
        {
            if (destination.Length < 4) throw new ArgumentException("Destination span is not long enough.", nameof(destination));
            destination[0] = X; destination[1] = Y; destination[2] = Z; destination[3] = W;
        }

        public bool TryCopyTo(Span<float> destination)
        {
            if (destination.Length < 4) return false;
            destination[0] = X; destination[1] = Y; destination[2] = Z; destination[3] = W;
            return true;
        }

        public float LengthSquared() => X * X + Y * Y + Z * Z + W * W;
        public float Length() => MathF.Sqrt(LengthSquared());
        public static float Dot(Vector4 a, Vector4 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        public static Vector4 Cross(Vector4 vector1, Vector4 vector2)
            => new Vector4(
                vector1.Y * vector2.Z - vector1.Z * vector2.Y,
                vector1.Z * vector2.X - vector1.X * vector2.Z,
                vector1.X * vector2.Y - vector1.Y * vector2.X,
                vector1.W * vector2.W);
        public static float DistanceSquared(Vector4 a, Vector4 b)
        {
            Vector4 diff = a - b;
            return Dot(diff, diff);
        }
        public static float Distance(Vector4 a, Vector4 b) => MathF.Sqrt(DistanceSquared(a, b));
        public static Vector4 Normalize(Vector4 v) => v / v.Length();
        public static Vector4 Clamp(Vector4 value1, Vector4 min, Vector4 max) => Min(Max(value1, min), max);
        public static Vector4 Lerp(Vector4 a, Vector4 b, float t) => (a * (1f - t)) + (b * t);
        public static Vector4 Lerp(Vector4 a, Vector4 b, Vector4 t) => (a * (One - t)) + (b * t);

        public static Vector4 Transform(Vector2 position, Matrix4x4 matrix)
            => new Vector4(
                position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41,
                position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42,
                position.X * matrix.M13 + position.Y * matrix.M23 + matrix.M43,
                position.X * matrix.M14 + position.Y * matrix.M24 + matrix.M44);

        public static Vector4 Transform(Vector2 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wz2 = rotation.W * z2, xy2 = rotation.X * y2, xz2 = rotation.X * z2, wy2 = rotation.W * y2, yz2 = rotation.Y * z2, wx2 = rotation.W * x2;
            float ww = rotation.W * rotation.W, xx = rotation.X * rotation.X, yy = rotation.Y * rotation.Y, zz = rotation.Z * rotation.Z;
            return new Vector4(
                value.X * (ww + xx - yy - zz) + value.Y * (xy2 - wz2),
                value.X * (xy2 + wz2) + value.Y * (ww - xx + yy - zz),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2),
                ww + xx + yy + zz);
        }

        public static Vector4 Transform(Vector3 position, Matrix4x4 matrix)
            => new Vector4(
                position.X * matrix.M11 + position.Y * matrix.M21 + position.Z * matrix.M31 + matrix.M41,
                position.X * matrix.M12 + position.Y * matrix.M22 + position.Z * matrix.M32 + matrix.M42,
                position.X * matrix.M13 + position.Y * matrix.M23 + position.Z * matrix.M33 + matrix.M43,
                position.X * matrix.M14 + position.Y * matrix.M24 + position.Z * matrix.M34 + matrix.M44);

        public static Vector4 Transform(Vector3 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wx2 = rotation.W * x2, wy2 = rotation.W * y2, wz2 = rotation.W * z2;
            float xy2 = rotation.X * y2, xz2 = rotation.X * z2, yz2 = rotation.Y * z2;
            float ww = rotation.W * rotation.W, xx = rotation.X * rotation.X, yy = rotation.Y * rotation.Y, zz = rotation.Z * rotation.Z;
            return new Vector4(
                value.X * (ww + xx - yy - zz) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (ww - xx + yy - zz) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (ww - xx - yy + zz),
                ww + xx + yy + zz);
        }

        public static Vector4 Transform(Vector4 vector, Matrix4x4 matrix)
            => new Vector4(
                vector.X * matrix.M11 + vector.Y * matrix.M21 + vector.Z * matrix.M31 + vector.W * matrix.M41,
                vector.X * matrix.M12 + vector.Y * matrix.M22 + vector.Z * matrix.M32 + vector.W * matrix.M42,
                vector.X * matrix.M13 + vector.Y * matrix.M23 + vector.Z * matrix.M33 + vector.W * matrix.M43,
                vector.X * matrix.M14 + vector.Y * matrix.M24 + vector.Z * matrix.M34 + vector.W * matrix.M44);

        public static Vector4 Transform(Vector4 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wx2 = rotation.W * x2, wy2 = rotation.W * y2, wz2 = rotation.W * z2;
            float xy2 = rotation.X * y2, xz2 = rotation.X * z2, yz2 = rotation.Y * z2;
            float ww = rotation.W * rotation.W, xx = rotation.X * rotation.X, yy = rotation.Y * rotation.Y, zz = rotation.Z * rotation.Z;
            return new Vector4(
                value.X * (ww + xx - yy - zz) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (ww - xx + yy - zz) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (ww - xx - yy + zz),
                value.W);
        }

        public static Vector4 Abs(Vector4 value) => new Vector4(MathF.Abs(value.X), MathF.Abs(value.Y), MathF.Abs(value.Z), MathF.Abs(value.W));
        public static Vector4 Add(Vector4 left, Vector4 right) => left + right;
        public static Vector4 Subtract(Vector4 left, Vector4 right) => left - right;
        public static Vector4 Multiply(Vector4 left, Vector4 right) => left * right;
        public static Vector4 Multiply(Vector4 left, float right) => left * right;
        public static Vector4 Multiply(float left, Vector4 right) => left * right;
        public static Vector4 Divide(Vector4 left, Vector4 right) => left / right;
        public static Vector4 Divide(Vector4 left, float divisor) => left / divisor;
        public static Vector4 Negate(Vector4 value) => -value;
        public static Vector4 SquareRoot(Vector4 value) => new Vector4(MathF.Sqrt(value.X), MathF.Sqrt(value.Y), MathF.Sqrt(value.Z), MathF.Sqrt(value.W));
        public static Vector4 FusedMultiplyAdd(Vector4 left, Vector4 right, Vector4 addend)
            => new Vector4(MathF.FusedMultiplyAdd(left.X, right.X, addend.X), MathF.FusedMultiplyAdd(left.Y, right.Y, addend.Y), MathF.FusedMultiplyAdd(left.Z, right.Z, addend.Z), MathF.FusedMultiplyAdd(left.W, right.W, addend.W));
        public static Vector4 MultiplyAddEstimate(Vector4 left, Vector4 right, Vector4 addend) => left * right + addend;
        public static Vector4 CopySign(Vector4 value, Vector4 sign)
            => new Vector4(MathF.CopySign(value.X, sign.X), MathF.CopySign(value.Y, sign.Y), MathF.CopySign(value.Z, sign.Z), MathF.CopySign(value.W, sign.W));
        public static Vector4 Sin(Vector4 x) => new Vector4(MathF.Sin(x.X), MathF.Sin(x.Y), MathF.Sin(x.Z), MathF.Sin(x.W));
        public static Vector4 Cos(Vector4 x) => new Vector4(MathF.Cos(x.X), MathF.Cos(x.Y), MathF.Cos(x.Z), MathF.Cos(x.W));
        public static (Vector4 Sin, Vector4 Cos) SinCos(Vector4 x)
        {
            (float sx, float cx) = MathF.SinCos(x.X);
            (float sy, float cy) = MathF.SinCos(x.Y);
            (float sz, float cz) = MathF.SinCos(x.Z);
            (float sw, float cw) = MathF.SinCos(x.W);
            return (new Vector4(sx, sy, sz, sw), new Vector4(cx, cy, cz, cw));
        }
        public static Vector4 Exp(Vector4 x) => new Vector4(MathF.Exp(x.X), MathF.Exp(x.Y), MathF.Exp(x.Z), MathF.Exp(x.W));
        public static Vector4 Log(Vector4 x) => new Vector4(MathF.Log(x.X), MathF.Log(x.Y), MathF.Log(x.Z), MathF.Log(x.W));
        public static Vector4 Log2(Vector4 x) => new Vector4(MathF.Log2(x.X), MathF.Log2(x.Y), MathF.Log2(x.Z), MathF.Log2(x.W));
        public static Vector4 Round(Vector4 x) => new Vector4(MathF.Round(x.X), MathF.Round(x.Y), MathF.Round(x.Z), MathF.Round(x.W));
        public static Vector4 Round(Vector4 x, MidpointRounding mode) => new Vector4(MathF.Round(x.X, mode), MathF.Round(x.Y, mode), MathF.Round(x.Z, mode), MathF.Round(x.W, mode));
        public static Vector4 Truncate(Vector4 x) => new Vector4(MathF.Truncate(x.X), MathF.Truncate(x.Y), MathF.Truncate(x.Z), MathF.Truncate(x.W));
        public static Vector4 Hypot(Vector4 x, Vector4 y)
            => new Vector4(VectorScalarHelper.Hypot(x.X, y.X), VectorScalarHelper.Hypot(x.Y, y.Y), VectorScalarHelper.Hypot(x.Z, y.Z), VectorScalarHelper.Hypot(x.W, y.W));
        public static Vector4 DegreesToRadians(Vector4 degrees) => degrees * (MathF.PI / 180.0f);
        public static Vector4 RadiansToDegrees(Vector4 radians) => radians * (180.0f / MathF.PI);

        public static Vector4 Min(Vector4 value1, Vector4 value2)
            => new Vector4(VectorScalarHelper.Min(value1.X, value2.X), VectorScalarHelper.Min(value1.Y, value2.Y), VectorScalarHelper.Min(value1.Z, value2.Z), VectorScalarHelper.Min(value1.W, value2.W));
        public static Vector4 Max(Vector4 value1, Vector4 value2)
            => new Vector4(VectorScalarHelper.Max(value1.X, value2.X), VectorScalarHelper.Max(value1.Y, value2.Y), VectorScalarHelper.Max(value1.Z, value2.Z), VectorScalarHelper.Max(value1.W, value2.W));
        public static Vector4 MinNumber(Vector4 x, Vector4 y)
            => new Vector4(float.MinNumber(x.X, y.X), float.MinNumber(x.Y, y.Y), float.MinNumber(x.Z, y.Z), float.MinNumber(x.W, y.W));
        public static Vector4 MaxNumber(Vector4 x, Vector4 y)
            => new Vector4(float.MaxNumber(x.X, y.X), float.MaxNumber(x.Y, y.Y), float.MaxNumber(x.Z, y.Z), float.MaxNumber(x.W, y.W));
        public static Vector4 MinMagnitude(Vector4 x, Vector4 y)
            => new Vector4(float.MinMagnitude(x.X, y.X), float.MinMagnitude(x.Y, y.Y), float.MinMagnitude(x.Z, y.Z), float.MinMagnitude(x.W, y.W));
        public static Vector4 MaxMagnitude(Vector4 x, Vector4 y)
            => new Vector4(float.MaxMagnitude(x.X, y.X), float.MaxMagnitude(x.Y, y.Y), float.MaxMagnitude(x.Z, y.Z), float.MaxMagnitude(x.W, y.W));
        public static Vector4 MinMagnitudeNumber(Vector4 x, Vector4 y)
            => new Vector4(float.MinMagnitudeNumber(x.X, y.X), float.MinMagnitudeNumber(x.Y, y.Y), float.MinMagnitudeNumber(x.Z, y.Z), float.MinMagnitudeNumber(x.W, y.W));
        public static Vector4 MaxMagnitudeNumber(Vector4 x, Vector4 y)
            => new Vector4(float.MaxMagnitudeNumber(x.X, y.X), float.MaxMagnitudeNumber(x.Y, y.Y), float.MaxMagnitudeNumber(x.Z, y.Z), float.MaxMagnitudeNumber(x.W, y.W));

        public static float Sum(Vector4 value) => value.X + value.Y + value.Z + value.W;
        public static Vector4 Shuffle(Vector4 vector, byte xIndex, byte yIndex, byte zIndex, byte wIndex)
            => new Vector4(vector[xIndex], vector[yIndex], vector[zIndex], vector[wIndex]);

        public static Vector4 ConditionalSelect(Vector4 condition, Vector4 left, Vector4 right)
            => new Vector4(
                VectorScalarHelper.Select(condition.X, left.X, right.X),
                VectorScalarHelper.Select(condition.Y, left.Y, right.Y),
                VectorScalarHelper.Select(condition.Z, left.Z, right.Z),
                VectorScalarHelper.Select(condition.W, left.W, right.W));

        public static bool All(Vector4 vector, float value) => vector.X == value && vector.Y == value && vector.Z == value && vector.W == value;
        public static bool Any(Vector4 vector, float value) => vector.X == value || vector.Y == value || vector.Z == value || vector.W == value;
        public static bool None(Vector4 vector, float value) => vector.X != value && vector.Y != value && vector.Z != value && vector.W != value;
        public static bool AllWhereAllBitsSet(Vector4 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) && VectorScalarHelper.IsAllBitsSet(vector.Y) && VectorScalarHelper.IsAllBitsSet(vector.Z) && VectorScalarHelper.IsAllBitsSet(vector.W);
        public static bool AnyWhereAllBitsSet(Vector4 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) || VectorScalarHelper.IsAllBitsSet(vector.Y) || VectorScalarHelper.IsAllBitsSet(vector.Z) || VectorScalarHelper.IsAllBitsSet(vector.W);
        public static bool NoneWhereAllBitsSet(Vector4 vector)
            => !VectorScalarHelper.IsAllBitsSet(vector.X) && !VectorScalarHelper.IsAllBitsSet(vector.Y) && !VectorScalarHelper.IsAllBitsSet(vector.Z) && !VectorScalarHelper.IsAllBitsSet(vector.W);
        public static int Count(Vector4 vector, float value)
            => (vector.X == value ? 1 : 0) + (vector.Y == value ? 1 : 0) + (vector.Z == value ? 1 : 0) + (vector.W == value ? 1 : 0);
        public static int CountWhereAllBitsSet(Vector4 vector)
            => (VectorScalarHelper.IsAllBitsSet(vector.X) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.Z) ? 1 : 0) + (VectorScalarHelper.IsAllBitsSet(vector.W) ? 1 : 0);
        public static int IndexOf(Vector4 vector, float value)
            => vector.X == value ? 0 : (vector.Y == value ? 1 : (vector.Z == value ? 2 : (vector.W == value ? 3 : -1)));
        public static int LastIndexOf(Vector4 vector, float value)
            => vector.W == value ? 3 : (vector.Z == value ? 2 : (vector.Y == value ? 1 : (vector.X == value ? 0 : -1)));
        public static int IndexOfWhereAllBitsSet(Vector4 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : (VectorScalarHelper.IsAllBitsSet(vector.Z) ? 2 : (VectorScalarHelper.IsAllBitsSet(vector.W) ? 3 : -1)));
        public static int LastIndexOfWhereAllBitsSet(Vector4 vector)
            => VectorScalarHelper.IsAllBitsSet(vector.W) ? 3 : (VectorScalarHelper.IsAllBitsSet(vector.Z) ? 2 : (VectorScalarHelper.IsAllBitsSet(vector.Y) ? 1 : (VectorScalarHelper.IsAllBitsSet(vector.X) ? 0 : -1)));

        public static bool EqualsAny(Vector4 left, Vector4 right) => left.X == right.X || left.Y == right.Y || left.Z == right.Z || left.W == right.W;
        public static bool GreaterThanAll(Vector4 left, Vector4 right) => left.X > right.X && left.Y > right.Y && left.Z > right.Z && left.W > right.W;
        public static bool GreaterThanAny(Vector4 left, Vector4 right) => left.X > right.X || left.Y > right.Y || left.Z > right.Z || left.W > right.W;
        public static bool GreaterThanOrEqualAll(Vector4 left, Vector4 right) => left.X >= right.X && left.Y >= right.Y && left.Z >= right.Z && left.W >= right.W;
        public static bool GreaterThanOrEqualAny(Vector4 left, Vector4 right) => left.X >= right.X || left.Y >= right.Y || left.Z >= right.Z || left.W >= right.W;
        public static bool LessThanAll(Vector4 left, Vector4 right) => left.X < right.X && left.Y < right.Y && left.Z < right.Z && left.W < right.W;
        public static bool LessThanAny(Vector4 left, Vector4 right) => left.X < right.X || left.Y < right.Y || left.Z < right.Z || left.W < right.W;
        public static bool LessThanOrEqualAll(Vector4 left, Vector4 right) => left.X <= right.X && left.Y <= right.Y && left.Z <= right.Z && left.W <= right.W;
        public static bool LessThanOrEqualAny(Vector4 left, Vector4 right) => left.X <= right.X || left.Y <= right.Y || left.Z <= right.Z || left.W <= right.W;

        public uint ExtractMostSignificantBits()
            => VectorScalarHelper.SignBit(X) | (VectorScalarHelper.SignBit(Y) << 1) | (VectorScalarHelper.SignBit(Z) << 2) | (VectorScalarHelper.SignBit(W) << 3);

        public static Vector4 IsEvenInteger(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsEvenInteger(vector.W)));
        public static Vector4 IsOddInteger(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsOddInteger(vector.W)));
        public static Vector4 IsInteger(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsInteger(vector.W)));
        public static Vector4 IsFinite(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsFinite(vector.W)));
        public static Vector4 IsInfinity(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsInfinity(vector.W)));
        public static Vector4 IsPositiveInfinity(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsPositiveInfinity(vector.W)));
        public static Vector4 IsNegativeInfinity(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsNegativeInfinity(vector.W)));
        public static Vector4 IsNaN(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsNaN(vector.W)));
        public static Vector4 IsNegative(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsNegative(vector.W)));
        public static Vector4 IsPositive(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsPositive(vector.W)));
        public static Vector4 IsNormal(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsNormal(vector.W)));
        public static Vector4 IsSubnormal(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.X)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.Y)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.Z)), VectorScalarHelper.AllBitsOrZero(float.IsSubnormal(vector.W)));
        public static Vector4 IsZero(Vector4 vector) => new Vector4(VectorScalarHelper.AllBitsOrZero(vector.X == 0f), VectorScalarHelper.AllBitsOrZero(vector.Y == 0f), VectorScalarHelper.AllBitsOrZero(vector.Z == 0f), VectorScalarHelper.AllBitsOrZero(vector.W == 0f));

        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
        public static Vector4 operator -(Vector4 v) => new Vector4(-v.X, -v.Y, -v.Z, -v.W);
        public static Vector4 operator *(Vector4 a, Vector4 b) => new Vector4(a.X * b.X, a.Y * b.Y, a.Z * b.Z, a.W * b.W);
        public static Vector4 operator *(Vector4 v, float s) => new Vector4(v.X * s, v.Y * s, v.Z * s, v.W * s);
        public static Vector4 operator *(float s, Vector4 v) => new Vector4(v.X * s, v.Y * s, v.Z * s, v.W * s);
        public static Vector4 operator /(Vector4 a, Vector4 b) => new Vector4(a.X / b.X, a.Y / b.Y, a.Z / b.Z, a.W / b.W);
        public static Vector4 operator /(Vector4 v, float s) => new Vector4(v.X / s, v.Y / s, v.Z / s, v.W / s);

        public bool Equals(Vector4 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        public override bool Equals(object obj) => obj is Vector4 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z, W);
        public static bool operator ==(Vector4 a, Vector4 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.W == b.W;
        public static bool operator !=(Vector4 a, Vector4 b) => !(a == b);

        public override string ToString() => ToString("G", CultureInfo.CurrentCulture);
        public string ToString(string format) => ToString(format, CultureInfo.CurrentCulture);
        public string ToString(string format, IFormatProvider formatProvider)
        {
            string sep = NumberFormatInfo.GetInstance(formatProvider).NumberGroupSeparator;
            return "<" + X.ToString(format, formatProvider) + sep + " " + Y.ToString(format, formatProvider) + sep + " " + Z.ToString(format, formatProvider) + sep + " " + W.ToString(format, formatProvider) + ">";
        }
    }
}
