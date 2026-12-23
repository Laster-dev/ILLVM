using System;

namespace System.Numerics
{
    /// <summary>
    /// 表示三维空间中的平面（标准 .NET System.Numerics.Plane，零装箱、零反射）。
    /// </summary>
    public struct Plane : IEquatable<Plane>
    {
        public Vector3 Normal;
        public float D;

        public Plane(float x, float y, float z, float d)
        {
            Normal = new Vector3(x, y, z);
            D = d;
        }

        public Plane(Vector3 normal, float d)
        {
            Normal = normal;
            D = d;
        }

        public Plane(Vector4 value)
        {
            Normal = new Vector3(value.X, value.Y, value.Z);
            D = value.W;
        }

        public static Plane CreateFromVertices(Vector3 point1, Vector3 point2, Vector3 point3)
        {
            float ax = point2.X - point1.X;
            float ay = point2.Y - point1.Y;
            float az = point2.Z - point1.Z;

            float bx = point3.X - point1.X;
            float by = point3.Y - point1.Y;
            float bz = point3.Z - point1.Z;

            float nx = ay * bz - az * by;
            float ny = az * bx - ax * bz;
            float nz = ax * by - ay * bx;

            float ls = nx * nx + ny * ny + nz * nz;
            float invNorm = 1.0f / MathF.Sqrt(ls);

            Vector3 normal = new Vector3(nx * invNorm, ny * invNorm, nz * invNorm);
            return new Plane(
                normal,
                -(normal.X * point1.X + normal.Y * point1.Y + normal.Z * point1.Z));
        }

        public static Plane Normalize(Plane value)
        {
            const float FltEpsilon = 1.192092896e-07f;
            float f = value.Normal.X * value.Normal.X + value.Normal.Y * value.Normal.Y + value.Normal.Z * value.Normal.Z;
            if (MathF.Abs(f - 1.0f) < FltEpsilon)
                return value;

            float fInv = 1.0f / MathF.Sqrt(f);
            return new Plane(
                value.Normal.X * fInv,
                value.Normal.Y * fInv,
                value.Normal.Z * fInv,
                value.D * fInv);
        }

        public static Plane Transform(Plane plane, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X;
            float y2 = rotation.Y + rotation.Y;
            float z2 = rotation.Z + rotation.Z;

            float wx2 = rotation.W * x2;
            float wy2 = rotation.W * y2;
            float wz2 = rotation.W * z2;
            float xx2 = rotation.X * x2;
            float xy2 = rotation.X * y2;
            float xz2 = rotation.X * z2;
            float yy2 = rotation.Y * y2;
            float yz2 = rotation.Y * z2;
            float zz2 = rotation.Z * z2;

            float m11 = 1.0f - yy2 - zz2;
            float m21 = xy2 - wz2;
            float m31 = xz2 + wy2;

            float m12 = xy2 + wz2;
            float m22 = 1.0f - xx2 - zz2;
            float m32 = yz2 - wx2;

            float m13 = xz2 - wy2;
            float m23 = yz2 + wx2;
            float m33 = 1.0f - xx2 - yy2;

            float x = plane.Normal.X, y = plane.Normal.Y, z = plane.Normal.Z;
            return new Plane(
                x * m11 + y * m21 + z * m31,
                x * m12 + y * m22 + z * m32,
                x * m13 + y * m23 + z * m33,
                plane.D);
        }

        public static Plane Transform(Plane plane, Matrix4x4 matrix)
        {
            Matrix4x4.Invert(matrix, out Matrix4x4 m);
            float x = plane.Normal.X, y = plane.Normal.Y, z = plane.Normal.Z, w = plane.D;
            return new Plane(
                x * m.M11 + y * m.M12 + z * m.M13 + w * m.M14,
                x * m.M21 + y * m.M22 + z * m.M23 + w * m.M24,
                x * m.M31 + y * m.M32 + z * m.M33 + w * m.M34,
                x * m.M41 + y * m.M42 + z * m.M43 + w * m.M44);
        }

        public static float Dot(Plane plane, Vector4 value)
            => plane.Normal.X * value.X + plane.Normal.Y * value.Y + plane.Normal.Z * value.Z + plane.D * value.W;

        public static float DotCoordinate(Plane plane, Vector3 value)
            => plane.Normal.X * value.X + plane.Normal.Y * value.Y + plane.Normal.Z * value.Z + plane.D;

        public static float DotNormal(Plane plane, Vector3 value)
            => plane.Normal.X * value.X + plane.Normal.Y * value.Y + plane.Normal.Z * value.Z;

        public bool Equals(Plane other)
            => Normal.Equals(other.Normal) && D.Equals(other.D);

        public override bool Equals(object obj)
            => obj is Plane other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(Normal, D);

        public static bool operator ==(Plane value1, Plane value2) => value1.Normal == value2.Normal && value1.D == value2.D;
        public static bool operator !=(Plane value1, Plane value2) => !(value1 == value2);

        public override string ToString()
            => "{Normal:" + Normal.ToString() + " D:" + D.ToString() + "}";
    }

    /// <summary>
    /// 表示 3x2 二维仿射变换矩阵（标准 .NET System.Numerics.Matrix3x2，零装箱、零反射）。
    /// </summary>
    public struct Matrix3x2 : IEquatable<Matrix3x2>
    {
        public float M11;
        public float M12;
        public float M21;
        public float M22;
        public float M31;
        public float M32;

        public static Matrix3x2 Identity => new Matrix3x2(1f, 0f, 0f, 1f, 0f, 0f);

        public bool IsIdentity
            => M11 == 1f && M22 == 1f && M12 == 0f && M21 == 0f && M31 == 0f && M32 == 0f;

        public Vector2 Translation
        {
            get => new Vector2(M31, M32);
            set { M31 = value.X; M32 = value.Y; }
        }

        public Vector2 X
        {
            get => new Vector2(M11, M12);
            set { M11 = value.X; M12 = value.Y; }
        }

        public Vector2 Y
        {
            get => new Vector2(M21, M22);
            set { M21 = value.X; M22 = value.Y; }
        }

        public Vector2 Z
        {
            get => new Vector2(M31, M32);
            set { M31 = value.X; M32 = value.Y; }
        }

        public Vector2 this[int row]
        {
            get => GetRow(row);
            set
            {
                switch (row)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(row));
                }
            }
        }

        public float this[int row, int column]
        {
            get
            {
                if ((uint)row >= 3u) throw new ArgumentOutOfRangeException(nameof(row));
                if ((uint)column >= 2u) throw new ArgumentOutOfRangeException(nameof(column));
                return row switch
                {
                    0 => column == 0 ? M11 : M12,
                    1 => column == 0 ? M21 : M22,
                    _ => column == 0 ? M31 : M32,
                };
            }
            set
            {
                if ((uint)row >= 3u) throw new ArgumentOutOfRangeException(nameof(row));
                if ((uint)column >= 2u) throw new ArgumentOutOfRangeException(nameof(column));
                switch (row)
                {
                    case 0: if (column == 0) M11 = value; else M12 = value; break;
                    case 1: if (column == 0) M21 = value; else M22 = value; break;
                    default: if (column == 0) M31 = value; else M32 = value; break;
                }
            }
        }

        public Vector2 GetRow(int index) => index switch
        {
            0 => X,
            1 => Y,
            2 => Z,
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };

        public Matrix3x2 WithRow(int index, Vector2 value)
        {
            Matrix3x2 copy = this;
            copy[index] = value;
            return copy;
        }

        public static Matrix3x2 Create(float value)
            => new Matrix3x2(value, value, value, value, value, value);

        public static Matrix3x2 Create(Vector2 value)
            => new Matrix3x2(value.X, value.Y, value.X, value.Y, value.X, value.Y);

        public static Matrix3x2 Create(Vector2 x, Vector2 y, Vector2 z)
            => new Matrix3x2(x.X, x.Y, y.X, y.Y, z.X, z.Y);

        public static Matrix3x2 Create(float m11, float m12, float m21, float m22, float m31, float m32)
            => new Matrix3x2(m11, m12, m21, m22, m31, m32);

        public float GetElement(int row, int column) => this[row, column];

        public Matrix3x2 WithElement(int row, int column, float value)
        {
            Matrix3x2 copy = this;
            copy[row, column] = value;
            return copy;
        }

        public Matrix3x2(float m11, float m12, float m21, float m22, float m31, float m32)
        {
            M11 = m11; M12 = m12;
            M21 = m21; M22 = m22;
            M31 = m31; M32 = m32;
        }

        public static Matrix3x2 CreateTranslation(Vector2 position)
            => new Matrix3x2(1f, 0f, 0f, 1f, position.X, position.Y);

        public static Matrix3x2 CreateTranslation(float xPosition, float yPosition)
            => new Matrix3x2(1f, 0f, 0f, 1f, xPosition, yPosition);

        public static Matrix3x2 CreateScale(float xScale, float yScale)
            => new Matrix3x2(xScale, 0f, 0f, yScale, 0f, 0f);

        public static Matrix3x2 CreateScale(float xScale, float yScale, Vector2 centerPoint)
        {
            float tx = centerPoint.X * (1f - xScale);
            float ty = centerPoint.Y * (1f - yScale);
            return new Matrix3x2(xScale, 0f, 0f, yScale, tx, ty);
        }

        public static Matrix3x2 CreateScale(Vector2 scales)
            => new Matrix3x2(scales.X, 0f, 0f, scales.Y, 0f, 0f);

        public static Matrix3x2 CreateScale(Vector2 scales, Vector2 centerPoint)
            => CreateScale(scales.X, scales.Y, centerPoint);

        public static Matrix3x2 CreateScale(float scale)
            => new Matrix3x2(scale, 0f, 0f, scale, 0f, 0f);

        public static Matrix3x2 CreateScale(float scale, Vector2 centerPoint)
            => CreateScale(scale, scale, centerPoint);

        public static Matrix3x2 CreateSkew(float radiansX, float radiansY)
        {
            float xTan = MathF.Tan(radiansX);
            float yTan = MathF.Tan(radiansY);
            return new Matrix3x2(1f, yTan, xTan, 1f, 0f, 0f);
        }

        public static Matrix3x2 CreateSkew(float radiansX, float radiansY, Vector2 centerPoint)
        {
            float xTan = MathF.Tan(radiansX);
            float yTan = MathF.Tan(radiansY);
            float tx = -centerPoint.Y * xTan;
            float ty = -centerPoint.X * yTan;
            return new Matrix3x2(1f, yTan, xTan, 1f, tx, ty);
        }

        private static void SinCosSnap(float radians, out float c, out float s)
        {
            radians = MathF.IEEERemainder(radians, MathF.PI * 2f);
            const float epsilon = 0.001f * MathF.PI / 180f;
            if (radians > -epsilon && radians < epsilon)
            {
                c = 1f;
                s = 0f;
            }
            else if (radians > MathF.PI / 2f - epsilon && radians < MathF.PI / 2f + epsilon)
            {
                c = 0f;
                s = 1f;
            }
            else if (radians < -MathF.PI + epsilon || radians > MathF.PI - epsilon)
            {
                c = -1f;
                s = 0f;
            }
            else if (radians > -MathF.PI / 2f - epsilon && radians < -MathF.PI / 2f + epsilon)
            {
                c = 0f;
                s = -1f;
            }
            else
            {
                c = MathF.Cos(radians);
                s = MathF.Sin(radians);
            }
        }

        public static Matrix3x2 CreateRotation(float radians)
        {
            SinCosSnap(radians, out float c, out float s);
            return new Matrix3x2(c, s, -s, c, 0f, 0f);
        }

        public static Matrix3x2 CreateRotation(float radians, Vector2 centerPoint)
        {
            SinCosSnap(radians, out float c, out float s);
            float x = centerPoint.X * (1f - c) + centerPoint.Y * s;
            float y = centerPoint.Y * (1f - c) - centerPoint.X * s;
            return new Matrix3x2(c, s, -s, c, x, y);
        }

        public float GetDeterminant() => M11 * M22 - M21 * M12;

        public static bool Invert(Matrix3x2 matrix, out Matrix3x2 result)
        {
            float det = matrix.M11 * matrix.M22 - matrix.M21 * matrix.M12;
            if (MathF.Abs(det) < float.Epsilon)
            {
                result = new Matrix3x2(float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN);
                return false;
            }

            float invDet = 1.0f / det;
            result = new Matrix3x2(
                matrix.M22 * invDet,
                -matrix.M12 * invDet,
                -matrix.M21 * invDet,
                matrix.M11 * invDet,
                (matrix.M21 * matrix.M32 - matrix.M31 * matrix.M22) * invDet,
                (matrix.M31 * matrix.M12 - matrix.M11 * matrix.M32) * invDet);
            return true;
        }

        public static Vector2 Transform(Vector2 position, Matrix3x2 matrix)
            => new Vector2(
                position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M31,
                position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M32);

        public static Vector2 TransformNormal(Vector2 normal, Matrix3x2 matrix)
            => new Vector2(
                normal.X * matrix.M11 + normal.Y * matrix.M21,
                normal.X * matrix.M12 + normal.Y * matrix.M22);

        public static Matrix3x2 Lerp(Matrix3x2 matrix1, Matrix3x2 matrix2, float amount)
            => new Matrix3x2(
                matrix1.M11 + (matrix2.M11 - matrix1.M11) * amount,
                matrix1.M12 + (matrix2.M12 - matrix1.M12) * amount,
                matrix1.M21 + (matrix2.M21 - matrix1.M21) * amount,
                matrix1.M22 + (matrix2.M22 - matrix1.M22) * amount,
                matrix1.M31 + (matrix2.M31 - matrix1.M31) * amount,
                matrix1.M32 + (matrix2.M32 - matrix1.M32) * amount);

        public static Matrix3x2 Negate(Matrix3x2 value)
            => new Matrix3x2(-value.M11, -value.M12, -value.M21, -value.M22, -value.M31, -value.M32);

        public static Matrix3x2 Add(Matrix3x2 value1, Matrix3x2 value2)
            => new Matrix3x2(
                value1.M11 + value2.M11, value1.M12 + value2.M12,
                value1.M21 + value2.M21, value1.M22 + value2.M22,
                value1.M31 + value2.M31, value1.M32 + value2.M32);

        public static Matrix3x2 Subtract(Matrix3x2 value1, Matrix3x2 value2)
            => new Matrix3x2(
                value1.M11 - value2.M11, value1.M12 - value2.M12,
                value1.M21 - value2.M21, value1.M22 - value2.M22,
                value1.M31 - value2.M31, value1.M32 - value2.M32);

        public static Matrix3x2 Multiply(Matrix3x2 value1, Matrix3x2 value2)
            => new Matrix3x2(
                value1.M11 * value2.M11 + value1.M12 * value2.M21,
                value1.M11 * value2.M12 + value1.M12 * value2.M22,
                value1.M21 * value2.M11 + value1.M22 * value2.M21,
                value1.M21 * value2.M12 + value1.M22 * value2.M22,
                value1.M31 * value2.M11 + value1.M32 * value2.M21 + value2.M31,
                value1.M31 * value2.M12 + value1.M32 * value2.M22 + value2.M32);

        public static Matrix3x2 Multiply(Matrix3x2 value1, float value2)
            => new Matrix3x2(
                value1.M11 * value2, value1.M12 * value2,
                value1.M21 * value2, value1.M22 * value2,
                value1.M31 * value2, value1.M32 * value2);

        public static Matrix3x2 operator -(Matrix3x2 value) => Negate(value);
        public static Matrix3x2 operator +(Matrix3x2 value1, Matrix3x2 value2) => Add(value1, value2);
        public static Matrix3x2 operator -(Matrix3x2 value1, Matrix3x2 value2) => Subtract(value1, value2);
        public static Matrix3x2 operator *(Matrix3x2 value1, Matrix3x2 value2) => Multiply(value1, value2);
        public static Matrix3x2 operator *(Matrix3x2 value1, float value2) => Multiply(value1, value2);

        public bool Equals(Matrix3x2 other)
            => M11.Equals(other.M11) && M12.Equals(other.M12)
            && M21.Equals(other.M21) && M22.Equals(other.M22)
            && M31.Equals(other.M31) && M32.Equals(other.M32);

        public override bool Equals(object obj)
            => obj is Matrix3x2 other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(X, Y, Z);

        public static bool operator ==(Matrix3x2 value1, Matrix3x2 value2)
            => value1.M11 == value2.M11 && value1.M12 == value2.M12
            && value1.M21 == value2.M21 && value1.M22 == value2.M22
            && value1.M31 == value2.M31 && value1.M32 == value2.M32;
        public static bool operator !=(Matrix3x2 value1, Matrix3x2 value2) => !(value1 == value2);

        public override string ToString()
            => "{ {M11:" + M11.ToString() + " M12:" + M12.ToString() + "} "
             + "{M21:" + M21.ToString() + " M22:" + M22.ToString() + "} "
             + "{M31:" + M31.ToString() + " M32:" + M32.ToString() + "} }";
    }
}

namespace System.Numerics.Tensors
{
    /// <summary>
    /// 标准 .NET 9/11 张量与向量基元运算（零分配、零装箱、零反射，覆盖 float/double 常用科学计算与 AI 算子）。
    /// </summary>
    public static class TensorPrimitives
    {
        private static void ValidateBinary(int xLen, int yLen, int dstLen)
        {
            if (xLen != yLen) throw new ArgumentException("Input spans must have the same length.");
            if (dstLen < xLen) throw new ArgumentException("Destination span is too short.");
        }

        private static void ValidateUnary(int xLen, int dstLen)
        {
            if (dstLen < xLen) throw new ArgumentException("Destination span is too short.");
        }

        // ==================== float ====================

        public static void Add(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] + y[i];
        }

        public static void Add(ReadOnlySpan<float> x, float y, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] + y;
        }

        public static void Subtract(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] - y[i];
        }

        public static void Subtract(ReadOnlySpan<float> x, float y, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] - y;
        }

        public static void Multiply(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y[i];
        }

        public static void Multiply(ReadOnlySpan<float> x, float y, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y;
        }

        public static void MultiplyAdd(ReadOnlySpan<float> x, ReadOnlySpan<float> y, ReadOnlySpan<float> addend, Span<float> destination)
        {
            if (x.Length != y.Length || x.Length != addend.Length)
                throw new ArgumentException("Input spans must have the same length.");
            if (destination.Length < x.Length)
                throw new ArgumentException("Destination span is too short.");
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y[i] + addend[i];
        }

        public static void Divide(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] / y[i];
        }

        public static void Divide(ReadOnlySpan<float> x, float y, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] / y;
        }

        public static void Abs(ReadOnlySpan<float> x, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = MathF.Abs(x[i]);
        }

        public static void Sqrt(ReadOnlySpan<float> x, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = MathF.Sqrt(x[i]);
        }

        public static float Dot(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            float sum = 0f;
            for (int i = 0; i < x.Length; i++) sum += x[i] * y[i];
            return sum;
        }

        public static float Sum(ReadOnlySpan<float> x)
        {
            float sum = 0f;
            for (int i = 0; i < x.Length; i++) sum += x[i];
            return sum;
        }

        public static float SumOfSquares(ReadOnlySpan<float> x)
        {
            float sum = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                sum += v * v;
            }
            return sum;
        }

        public static float Min(ReadOnlySpan<float> x)
        {
            if (x.IsEmpty) throw new ArgumentException("Span cannot be empty.", "x");
            float min = x[0];
            for (int i = 1; i < x.Length; i++)
                min = MathF.Min(min, x[i]);
            return min;
        }

        public static void Min(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = MathF.Min(x[i], y[i]);
        }

        public static float Max(ReadOnlySpan<float> x)
        {
            if (x.IsEmpty) throw new ArgumentException("Span cannot be empty.", "x");
            float max = x[0];
            for (int i = 1; i < x.Length; i++)
                max = MathF.Max(max, x[i]);
            return max;
        }

        public static void Max(ReadOnlySpan<float> x, ReadOnlySpan<float> y, Span<float> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = MathF.Max(x[i], y[i]);
        }

        public static float Norm(ReadOnlySpan<float> x)
            => MathF.Sqrt(SumOfSquares(x));

        public static float Distance(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            float sum = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float d = x[i] - y[i];
                sum += d * d;
            }
            return MathF.Sqrt(sum);
        }

        public static float CosineSimilarity(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            float dot = 0f, xSq = 0f, ySq = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float xi = x[i];
                float yi = y[i];
                dot += xi * yi;
                xSq += xi * xi;
                ySq += yi * yi;
            }
            return dot / (MathF.Sqrt(xSq) * MathF.Sqrt(ySq));
        }

        public static void SoftMax(ReadOnlySpan<float> x, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            if (x.IsEmpty) return;

            float max = x[0];
            for (int i = 1; i < x.Length; i++)
            {
                if (x[i] > max) max = x[i];
            }

            float sum = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                float e = MathF.Exp(x[i] - max);
                destination[i] = e;
                sum += e;
            }

            float invSum = 1.0f / sum;
            for (int i = 0; i < x.Length; i++)
                destination[i] *= invSum;
        }

        public static void Sigmoid(ReadOnlySpan<float> x, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                if (v >= 0f)
                {
                    destination[i] = 1.0f / (1.0f + MathF.Exp(-v));
                }
                else
                {
                    float e = MathF.Exp(v);
                    destination[i] = e / (1.0f + e);
                }
            }
        }

        public static void Tanh(ReadOnlySpan<float> x, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = MathF.Tanh(x[i]);
        }

        public static void Clamp(ReadOnlySpan<float> x, float min, float max, Span<float> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            if (min > max) throw new ArgumentException("min cannot be greater than max.");
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                destination[i] = v < min ? min : (v > max ? max : v);
            }
        }

        public static void Clamp(ReadOnlySpan<float> x, ReadOnlySpan<float> min, ReadOnlySpan<float> max, Span<float> destination)
        {
            if (x.Length != min.Length || x.Length != max.Length)
                throw new ArgumentException("Input spans must have the same length.");
            if (destination.Length < x.Length)
                throw new ArgumentException("Destination span is too short.");
            for (int i = 0; i < x.Length; i++)
            {
                float v = x[i];
                float lo = min[i];
                float hi = max[i];
                destination[i] = v < lo ? lo : (v > hi ? hi : v);
            }
        }

        // ==================== double ====================

        public static void Add(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] + y[i];
        }

        public static void Add(ReadOnlySpan<double> x, double y, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] + y;
        }

        public static void Subtract(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] - y[i];
        }

        public static void Subtract(ReadOnlySpan<double> x, double y, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] - y;
        }

        public static void Multiply(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y[i];
        }

        public static void Multiply(ReadOnlySpan<double> x, double y, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y;
        }

        public static void MultiplyAdd(ReadOnlySpan<double> x, ReadOnlySpan<double> y, ReadOnlySpan<double> addend, Span<double> destination)
        {
            if (x.Length != y.Length || x.Length != addend.Length)
                throw new ArgumentException("Input spans must have the same length.");
            if (destination.Length < x.Length)
                throw new ArgumentException("Destination span is too short.");
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] * y[i] + addend[i];
        }

        public static void Divide(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] / y[i];
        }

        public static void Divide(ReadOnlySpan<double> x, double y, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = x[i] / y;
        }

        public static void Abs(ReadOnlySpan<double> x, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = Math.Abs(x[i]);
        }

        public static void Sqrt(ReadOnlySpan<double> x, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = Math.Sqrt(x[i]);
        }

        public static double Dot(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            double sum = 0.0;
            for (int i = 0; i < x.Length; i++) sum += x[i] * y[i];
            return sum;
        }

        public static double Sum(ReadOnlySpan<double> x)
        {
            double sum = 0.0;
            for (int i = 0; i < x.Length; i++) sum += x[i];
            return sum;
        }

        public static double SumOfSquares(ReadOnlySpan<double> x)
        {
            double sum = 0.0;
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i];
                sum += v * v;
            }
            return sum;
        }

        public static double Min(ReadOnlySpan<double> x)
        {
            if (x.IsEmpty) throw new ArgumentException("Span cannot be empty.", "x");
            double min = x[0];
            for (int i = 1; i < x.Length; i++)
                min = Math.Min(min, x[i]);
            return min;
        }

        public static void Min(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = Math.Min(x[i], y[i]);
        }

        public static double Max(ReadOnlySpan<double> x)
        {
            if (x.IsEmpty) throw new ArgumentException("Span cannot be empty.", "x");
            double max = x[0];
            for (int i = 1; i < x.Length; i++)
                max = Math.Max(max, x[i]);
            return max;
        }

        public static void Max(ReadOnlySpan<double> x, ReadOnlySpan<double> y, Span<double> destination)
        {
            ValidateBinary(x.Length, y.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = Math.Max(x[i], y[i]);
        }

        public static double Norm(ReadOnlySpan<double> x)
            => Math.Sqrt(SumOfSquares(x));

        public static double Distance(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            double sum = 0.0;
            for (int i = 0; i < x.Length; i++)
            {
                double d = x[i] - y[i];
                sum += d * d;
            }
            return Math.Sqrt(sum);
        }

        public static double CosineSimilarity(ReadOnlySpan<double> x, ReadOnlySpan<double> y)
        {
            if (x.Length != y.Length) throw new ArgumentException("Input spans must have the same length.");
            double dot = 0.0, xSq = 0.0, ySq = 0.0;
            for (int i = 0; i < x.Length; i++)
            {
                double xi = x[i];
                double yi = y[i];
                dot += xi * yi;
                xSq += xi * xi;
                ySq += yi * yi;
            }
            return dot / (Math.Sqrt(xSq) * Math.Sqrt(ySq));
        }

        public static void SoftMax(ReadOnlySpan<double> x, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            if (x.IsEmpty) return;

            double max = x[0];
            for (int i = 1; i < x.Length; i++)
            {
                if (x[i] > max) max = x[i];
            }

            double sum = 0.0;
            for (int i = 0; i < x.Length; i++)
            {
                double e = Math.Exp(x[i] - max);
                destination[i] = e;
                sum += e;
            }

            double invSum = 1.0 / sum;
            for (int i = 0; i < x.Length; i++)
                destination[i] *= invSum;
        }

        public static void Sigmoid(ReadOnlySpan<double> x, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i];
                if (v >= 0.0)
                {
                    destination[i] = 1.0 / (1.0 + Math.Exp(-v));
                }
                else
                {
                    double e = Math.Exp(v);
                    destination[i] = e / (1.0 + e);
                }
            }
        }

        public static void Tanh(ReadOnlySpan<double> x, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            for (int i = 0; i < x.Length; i++) destination[i] = Math.Tanh(x[i]);
        }

        public static void Clamp(ReadOnlySpan<double> x, double min, double max, Span<double> destination)
        {
            ValidateUnary(x.Length, destination.Length);
            if (min > max) throw new ArgumentException("min cannot be greater than max.");
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i];
                destination[i] = v < min ? min : (v > max ? max : v);
            }
        }

        public static void Clamp(ReadOnlySpan<double> x, ReadOnlySpan<double> min, ReadOnlySpan<double> max, Span<double> destination)
        {
            if (x.Length != min.Length || x.Length != max.Length)
                throw new ArgumentException("Input spans must have the same length.");
            if (destination.Length < x.Length)
                throw new ArgumentException("Destination span is too short.");
            for (int i = 0; i < x.Length; i++)
            {
                double v = x[i];
                double lo = min[i];
                double hi = max[i];
                destination[i] = v < lo ? lo : (v > hi ? hi : v);
            }
        }
    }
}
