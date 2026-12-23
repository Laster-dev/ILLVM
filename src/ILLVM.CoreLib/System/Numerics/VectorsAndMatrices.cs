namespace System.Numerics
{
    public struct Vector2 : IEquatable<Vector2>
    {
        public float X;
        public float Y;

        public static Vector2 Zero => new Vector2(0f, 0f);
        public static Vector2 One => new Vector2(1f, 1f);
        public static Vector2 UnitX => new Vector2(1f, 0f);
        public static Vector2 UnitY => new Vector2(0f, 1f);
        public static Vector2 E => new Vector2(MathF.E, MathF.E);
        public static Vector2 Pi => new Vector2(MathF.PI, MathF.PI);
        public static Vector2 Tau => new Vector2(MathF.Tau, MathF.Tau);
        public static Vector2 NegativeZero => new Vector2(-0.0f, -0.0f);

        public Vector2(float value) { X = value; Y = value; }
        public Vector2(float x, float y) { X = x; Y = y; }

        public static Vector2 Create(float value) => new Vector2(value);
        public static Vector2 Create(float x, float y) => new Vector2(x, y);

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

        public float LengthSquared() => X * X + Y * Y;
        public float Length() => MathF.Sqrt(X * X + Y * Y);
        public static float Dot(Vector2 a, Vector2 b) => a.X * b.X + a.Y * b.Y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).Length();
        public static Vector2 Normalize(Vector2 v) { float inv = 1f / v.Length(); return new Vector2(v.X * inv, v.Y * inv); }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => new Vector2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        public static Vector2 Transform(Vector2 position, Matrix3x2 matrix)
            => new Vector2(position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M31,
                           position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M32);
        public static Vector2 TransformNormal(Vector2 normal, Matrix3x2 matrix)
            => new Vector2(normal.X * matrix.M11 + normal.Y * matrix.M21,
                           normal.X * matrix.M12 + normal.Y * matrix.M22);
        public static Vector2 Transform(Vector2 position, Matrix4x4 matrix)
            => new Vector2(position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41,
                           position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42);

        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.X + b.X, a.Y + b.Y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.X - b.X, a.Y - b.Y);
        public static Vector2 operator -(Vector2 v) => new Vector2(-v.X, -v.Y);
        public static Vector2 operator *(Vector2 a, Vector2 b) => new Vector2(a.X * b.X, a.Y * b.Y);
        public static Vector2 operator *(Vector2 v, float s) => new Vector2(v.X * s, v.Y * s);
        public static Vector2 operator *(float s, Vector2 v) => new Vector2(v.X * s, v.Y * s);
        public static Vector2 operator /(Vector2 v, float s) => new Vector2(v.X / s, v.Y / s);

        public bool Equals(Vector2 other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object obj) => obj is Vector2 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public static bool operator ==(Vector2 a, Vector2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override string ToString() => "<" + X.ToString() + ", " + Y.ToString() + ">";
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float X;
        public float Y;
        public float Z;

        public static Vector3 Zero => new Vector3(0f, 0f, 0f);
        public static Vector3 One => new Vector3(1f, 1f, 1f);
        public static Vector3 UnitX => new Vector3(1f, 0f, 0f);
        public static Vector3 UnitY => new Vector3(0f, 1f, 0f);
        public static Vector3 UnitZ => new Vector3(0f, 0f, 1f);
        public static Vector3 E => new Vector3(MathF.E, MathF.E, MathF.E);
        public static Vector3 Pi => new Vector3(MathF.PI, MathF.PI, MathF.PI);
        public static Vector3 Tau => new Vector3(MathF.Tau, MathF.Tau, MathF.Tau);
        public static Vector3 NegativeZero => new Vector3(-0.0f, -0.0f, -0.0f);

        public Vector3(float value) { X = value; Y = value; Z = value; }
        public Vector3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public Vector3(Vector2 value, float z) { X = value.X; Y = value.Y; Z = z; }

        public static Vector3 Create(float value) => new Vector3(value);
        public static Vector3 Create(float x, float y, float z) => new Vector3(x, y, z);
        public static Vector3 Create(Vector2 value, float z) => new Vector3(value, z);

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

        public float LengthSquared() => X * X + Y * Y + Z * Z;
        public float Length() => MathF.Sqrt(X * X + Y * Y + Z * Z);
        public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vector3 Cross(Vector3 a, Vector3 b)
            => new Vector3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).Length();
        public static Vector3 Normalize(Vector3 v) { float inv = 1f / v.Length(); return new Vector3(v.X * inv, v.Y * inv, v.Z * inv); }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => new Vector3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

        public static Vector3 Transform(Vector3 v, Matrix4x4 m)
            => new Vector3(
                v.X * m.M11 + v.Y * m.M21 + v.Z * m.M31 + m.M41,
                v.X * m.M12 + v.Y * m.M22 + v.Z * m.M32 + m.M42,
                v.X * m.M13 + v.Y * m.M23 + v.Z * m.M33 + m.M43);

        public static Vector3 Transform(Vector3 value, Quaternion rotation)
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
            return new Vector3(
                value.X * (1.0f - yy2 - zz2) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (1.0f - xx2 - zz2) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (1.0f - xx2 - yy2));
        }

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vector3 operator -(Vector3 v) => new Vector3(-v.X, -v.Y, -v.Z);
        public static Vector3 operator *(Vector3 a, Vector3 b) => new Vector3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
        public static Vector3 operator *(Vector3 v, float s) => new Vector3(v.X * s, v.Y * s, v.Z * s);
        public static Vector3 operator *(float s, Vector3 v) => new Vector3(v.X * s, v.Y * s, v.Z * s);
        public static Vector3 operator /(Vector3 v, float s) => new Vector3(v.X / s, v.Y / s, v.Z / s);

        public bool Equals(Vector3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);
        public override bool Equals(object obj) => obj is Vector3 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public static bool operator ==(Vector3 a, Vector3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public override string ToString() => "<" + X.ToString() + ", " + Y.ToString() + ", " + Z.ToString() + ">";
    }

    public struct Vector4 : IEquatable<Vector4>
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public static Vector4 Zero => new Vector4(0f, 0f, 0f, 0f);
        public static Vector4 One => new Vector4(1f, 1f, 1f, 1f);
        public static Vector4 UnitX => new Vector4(1f, 0f, 0f, 0f);
        public static Vector4 UnitY => new Vector4(0f, 1f, 0f, 0f);
        public static Vector4 UnitZ => new Vector4(0f, 0f, 1f, 0f);
        public static Vector4 UnitW => new Vector4(0f, 0f, 0f, 1f);
        public static Vector4 E => new Vector4(MathF.E, MathF.E, MathF.E, MathF.E);
        public static Vector4 Pi => new Vector4(MathF.PI, MathF.PI, MathF.PI, MathF.PI);
        public static Vector4 Tau => new Vector4(MathF.Tau, MathF.Tau, MathF.Tau, MathF.Tau);
        public static Vector4 NegativeZero => new Vector4(-0.0f, -0.0f, -0.0f, -0.0f);

        public Vector4(float value) { X = value; Y = value; Z = value; W = value; }
        public Vector4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public Vector4(Vector2 value, float z, float w) { X = value.X; Y = value.Y; Z = z; W = w; }
        public Vector4(Vector3 v, float w) { X = v.X; Y = v.Y; Z = v.Z; W = w; }

        public static Vector4 Create(float value) => new Vector4(value);
        public static Vector4 Create(float x, float y, float z, float w) => new Vector4(x, y, z, w);
        public static Vector4 Create(Vector2 value, float z, float w) => new Vector4(value, z, w);
        public static Vector4 Create(Vector3 v, float w) => new Vector4(v, w);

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

        public float LengthSquared() => X * X + Y * Y + Z * Z + W * W;
        public float Length() => MathF.Sqrt(LengthSquared());
        public static float Dot(Vector4 a, Vector4 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        public static Vector4 Normalize(Vector4 v) { float inv = 1f / v.Length(); return new Vector4(v.X * inv, v.Y * inv, v.Z * inv, v.W * inv); }

        public static Vector4 Transform(Vector2 position, Matrix4x4 matrix)
            => new Vector4(
                position.X * matrix.M11 + position.Y * matrix.M21 + matrix.M41,
                position.X * matrix.M12 + position.Y * matrix.M22 + matrix.M42,
                position.X * matrix.M13 + position.Y * matrix.M23 + matrix.M43,
                position.X * matrix.M14 + position.Y * matrix.M24 + matrix.M44);

        public static Vector4 Transform(Vector2 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wx2 = rotation.W * x2, wy2 = rotation.W * y2, wz2 = rotation.W * z2;
            float xx2 = rotation.X * x2, xy2 = rotation.X * y2, xz2 = rotation.X * z2;
            float yy2 = rotation.Y * y2, yz2 = rotation.Y * z2, zz2 = rotation.Z * z2;
            return new Vector4(
                value.X * (1f - yy2 - zz2) + value.Y * (xy2 - wz2),
                value.X * (xy2 + wz2) + value.Y * (1f - xx2 - zz2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2),
                1f);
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
            float xx2 = rotation.X * x2, xy2 = rotation.X * y2, xz2 = rotation.X * z2;
            float yy2 = rotation.Y * y2, yz2 = rotation.Y * z2, zz2 = rotation.Z * z2;
            return new Vector4(
                value.X * (1f - yy2 - zz2) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (1f - xx2 - zz2) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (1f - xx2 - yy2),
                1f);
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
            float xx2 = rotation.X * x2, xy2 = rotation.X * y2, xz2 = rotation.X * z2;
            float yy2 = rotation.Y * y2, yz2 = rotation.Y * z2, zz2 = rotation.Z * z2;
            return new Vector4(
                value.X * (1f - yy2 - zz2) + value.Y * (xy2 - wz2) + value.Z * (xz2 + wy2),
                value.X * (xy2 + wz2) + value.Y * (1f - xx2 - zz2) + value.Z * (yz2 - wx2),
                value.X * (xz2 - wy2) + value.Y * (yz2 + wx2) + value.Z * (1f - xx2 - yy2),
                value.W);
        }

        public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
        public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
        public static Vector4 operator -(Vector4 v) => new Vector4(-v.X, -v.Y, -v.Z, -v.W);
        public static Vector4 operator *(Vector4 v, float s) => new Vector4(v.X * s, v.Y * s, v.Z * s, v.W * s);
        public static Vector4 operator *(float s, Vector4 v) => new Vector4(v.X * s, v.Y * s, v.Z * s, v.W * s);
        public static Vector4 operator /(Vector4 v, float s) => new Vector4(v.X / s, v.Y / s, v.Z / s, v.W / s);

        public bool Equals(Vector4 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        public override bool Equals(object obj) => obj is Vector4 other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z, W);
        public static bool operator ==(Vector4 a, Vector4 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.W == b.W;
        public static bool operator !=(Vector4 a, Vector4 b) => !(a == b);
        public override string ToString() => "<" + X.ToString() + ", " + Y.ToString() + ", " + Z.ToString() + ", " + W.ToString() + ">";
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float X;
        public float Y;
        public float Z;
        public float W;

        public static Quaternion Zero => default;
        public static Quaternion Identity => new Quaternion(0f, 0f, 0f, 1f);
        public bool IsIdentity => X == 0f && Y == 0f && Z == 0f && W == 1f;

        public Quaternion(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public Quaternion(Vector3 vectorPart, float scalarPart) { X = vectorPart.X; Y = vectorPart.Y; Z = vectorPart.Z; W = scalarPart; }

        public static Quaternion Create(float x, float y, float z, float w) => new Quaternion(x, y, z, w);
        public static Quaternion Create(Vector3 vectorPart, float scalarPart) => new Quaternion(vectorPart, scalarPart);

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

        public float LengthSquared() => X * X + Y * Y + Z * Z + W * W;
        public float Length() => MathF.Sqrt(LengthSquared());
        public static float Dot(Quaternion quaternion1, Quaternion quaternion2)
            => quaternion1.X * quaternion2.X + quaternion1.Y * quaternion2.Y + quaternion1.Z * quaternion2.Z + quaternion1.W * quaternion2.W;

        public static Quaternion Normalize(Quaternion value)
        {
            float invNorm = 1.0f / value.Length();
            return new Quaternion(value.X * invNorm, value.Y * invNorm, value.Z * invNorm, value.W * invNorm);
        }

        public static Quaternion Conjugate(Quaternion value) => new Quaternion(-value.X, -value.Y, -value.Z, value.W);

        public static Quaternion Inverse(Quaternion value)
        {
            float ls = value.LengthSquared();
            if (ls == 0f)
                return value;
            float invNorm = 1.0f / ls;
            return new Quaternion(-value.X * invNorm, -value.Y * invNorm, -value.Z * invNorm, value.W * invNorm);
        }

        public static Quaternion CreateFromAxisAngle(Vector3 axis, float angle)
        {
            float halfAngle = angle * 0.5f;
            float s = MathF.Sin(halfAngle);
            float c = MathF.Cos(halfAngle);
            return new Quaternion(axis.X * s, axis.Y * s, axis.Z * s, c);
        }

        public static Quaternion CreateFromYawPitchRoll(float yaw, float pitch, float roll)
        {
            float halfRoll = roll * 0.5f;
            float sr = MathF.Sin(halfRoll), cr = MathF.Cos(halfRoll);
            float halfPitch = pitch * 0.5f;
            float sp = MathF.Sin(halfPitch), cp = MathF.Cos(halfPitch);
            float halfYaw = yaw * 0.5f;
            float sy = MathF.Sin(halfYaw), cy = MathF.Cos(halfYaw);

            return new Quaternion(
                cy * sp * cr + sy * cp * sr,
                sy * cp * cr - cy * sp * sr,
                cy * cp * sr - sy * sp * cr,
                cy * cp * cr + sy * sp * sr);
        }

        public static Quaternion CreateFromRotationMatrix(Matrix4x4 matrix)
        {
            float trace = matrix.M11 + matrix.M22 + matrix.M33;
            Quaternion q = default;
            if (trace > 0.0f)
            {
                float s = MathF.Sqrt(trace + 1.0f);
                q.W = s * 0.5f;
                s = 0.5f / s;
                q.X = (matrix.M23 - matrix.M32) * s;
                q.Y = (matrix.M31 - matrix.M13) * s;
                q.Z = (matrix.M12 - matrix.M21) * s;
            }
            else if (matrix.M11 >= matrix.M22 && matrix.M11 >= matrix.M33)
            {
                float s = MathF.Sqrt(1.0f + matrix.M11 - matrix.M22 - matrix.M33);
                float invS = 0.5f / s;
                q.X = 0.5f * s;
                q.Y = (matrix.M12 + matrix.M21) * invS;
                q.Z = (matrix.M13 + matrix.M31) * invS;
                q.W = (matrix.M23 - matrix.M32) * invS;
            }
            else if (matrix.M22 > matrix.M33)
            {
                float s = MathF.Sqrt(1.0f + matrix.M22 - matrix.M11 - matrix.M33);
                float invS = 0.5f / s;
                q.X = (matrix.M21 + matrix.M12) * invS;
                q.Y = 0.5f * s;
                q.Z = (matrix.M32 + matrix.M23) * invS;
                q.W = (matrix.M31 - matrix.M13) * invS;
            }
            else
            {
                float s = MathF.Sqrt(1.0f + matrix.M33 - matrix.M11 - matrix.M22);
                float invS = 0.5f / s;
                q.X = (matrix.M31 + matrix.M13) * invS;
                q.Y = (matrix.M32 + matrix.M23) * invS;
                q.Z = 0.5f * s;
                q.W = (matrix.M12 - matrix.M21) * invS;
            }
            return q;
        }

        public static Quaternion Lerp(Quaternion quaternion1, Quaternion quaternion2, float amount)
        {
            float t = amount;
            float t1 = 1.0f - t;
            Quaternion r = default;
            float dot = Dot(quaternion1, quaternion2);
            if (dot >= 0.0f)
            {
                r.X = t1 * quaternion1.X + t * quaternion2.X;
                r.Y = t1 * quaternion1.Y + t * quaternion2.Y;
                r.Z = t1 * quaternion1.Z + t * quaternion2.Z;
                r.W = t1 * quaternion1.W + t * quaternion2.W;
            }
            else
            {
                r.X = t1 * quaternion1.X - t * quaternion2.X;
                r.Y = t1 * quaternion1.Y - t * quaternion2.Y;
                r.Z = t1 * quaternion1.Z - t * quaternion2.Z;
                r.W = t1 * quaternion1.W - t * quaternion2.W;
            }
            float ls = r.LengthSquared();
            float invNorm = 1.0f / MathF.Sqrt(ls);
            return new Quaternion(r.X * invNorm, r.Y * invNorm, r.Z * invNorm, r.W * invNorm);
        }

        public static Quaternion Slerp(Quaternion quaternion1, Quaternion quaternion2, float amount)
        {
            const float SlerpEpsilon = 1e-6f;
            float t = amount;
            float cosOmega = Dot(quaternion1, quaternion2);
            bool flip = false;
            if (cosOmega < 0.0f)
            {
                flip = true;
                cosOmega = -cosOmega;
            }
            float s1, s2;
            if (cosOmega > (1.0f - SlerpEpsilon))
            {
                s1 = 1.0f - t;
                s2 = flip ? -t : t;
            }
            else
            {
                float omega = MathF.Acos(cosOmega);
                float invSinOmega = 1.0f / MathF.Sin(omega);
                s1 = MathF.Sin((1.0f - t) * omega) * invSinOmega;
                s2 = flip ? -MathF.Sin(t * omega) * invSinOmega : MathF.Sin(t * omega) * invSinOmega;
            }
            return new Quaternion(
                s1 * quaternion1.X + s2 * quaternion2.X,
                s1 * quaternion1.Y + s2 * quaternion2.Y,
                s1 * quaternion1.Z + s2 * quaternion2.Z,
                s1 * quaternion1.W + s2 * quaternion2.W);
        }

        public static Quaternion Concatenate(Quaternion value1, Quaternion value2)
            => value2 * value1;

        public static Quaternion Add(Quaternion value1, Quaternion value2) => value1 + value2;
        public static Quaternion Subtract(Quaternion value1, Quaternion value2) => value1 - value2;
        public static Quaternion Negate(Quaternion value) => -value;
        public static Quaternion Multiply(Quaternion value1, Quaternion value2) => value1 * value2;
        public static Quaternion Multiply(Quaternion value1, float value2) => value1 * value2;
        public static Quaternion Divide(Quaternion value1, Quaternion value2) => value1 / value2;

        public static Quaternion operator +(Quaternion value1, Quaternion value2)
            => new Quaternion(value1.X + value2.X, value1.Y + value2.Y, value1.Z + value2.Z, value1.W + value2.W);

        public static Quaternion operator -(Quaternion value1, Quaternion value2)
            => new Quaternion(value1.X - value2.X, value1.Y - value2.Y, value1.Z - value2.Z, value1.W - value2.W);

        public static Quaternion operator -(Quaternion value)
            => new Quaternion(-value.X, -value.Y, -value.Z, -value.W);

        public static Quaternion operator *(Quaternion a, Quaternion b)
            => new Quaternion(
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        public static Quaternion operator *(Quaternion value1, float value2)
            => new Quaternion(value1.X * value2, value1.Y * value2, value1.Z * value2, value1.W * value2);

        public static Quaternion operator /(Quaternion value1, Quaternion value2)
            => value1 * Inverse(value2);

        public bool Equals(Quaternion other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
        public override bool Equals(object obj) => obj is Quaternion other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z, W);
        public static bool operator ==(Quaternion value1, Quaternion value2)
            => value1.X == value2.X && value1.Y == value2.Y && value1.Z == value2.Z && value1.W == value2.W;
        public static bool operator !=(Quaternion value1, Quaternion value2) => !(value1 == value2);
        public override string ToString()
            => "{X:" + X.ToString() + " Y:" + Y.ToString() + " Z:" + Z.ToString() + " W:" + W.ToString() + "}";
    }

    public struct Matrix4x4 : IEquatable<Matrix4x4>
    {
        public float M11, M12, M13, M14;
        public float M21, M22, M23, M24;
        public float M31, M32, M33, M34;
        public float M41, M42, M43, M44;

        public static Matrix4x4 Identity => new Matrix4x4(
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1);

        public bool IsIdentity
            => M11 == 1f && M22 == 1f && M33 == 1f && M44 == 1f
            && M12 == 0f && M13 == 0f && M14 == 0f
            && M21 == 0f && M23 == 0f && M24 == 0f
            && M31 == 0f && M32 == 0f && M34 == 0f
            && M41 == 0f && M42 == 0f && M43 == 0f;

        public Vector3 Translation
        {
            get => new Vector3(M41, M42, M43);
            set { M41 = value.X; M42 = value.Y; M43 = value.Z; }
        }

        public Vector4 X
        {
            get => new Vector4(M11, M12, M13, M14);
            set { M11 = value.X; M12 = value.Y; M13 = value.Z; M14 = value.W; }
        }

        public Vector4 Y
        {
            get => new Vector4(M21, M22, M23, M24);
            set { M21 = value.X; M22 = value.Y; M23 = value.Z; M24 = value.W; }
        }

        public Vector4 Z
        {
            get => new Vector4(M31, M32, M33, M34);
            set { M31 = value.X; M32 = value.Y; M33 = value.Z; M34 = value.W; }
        }

        public Vector4 W
        {
            get => new Vector4(M41, M42, M43, M44);
            set { M41 = value.X; M42 = value.Y; M43 = value.Z; M44 = value.W; }
        }

        public Vector4 this[int row]
        {
            get => GetRow(row);
            set
            {
                switch (row)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    case 3: W = value; break;
                    default: throw new ArgumentOutOfRangeException(nameof(row));
                }
            }
        }

        public float this[int row, int column]
        {
            get
            {
                if ((uint)row >= 4u) throw new ArgumentOutOfRangeException(nameof(row));
                if ((uint)column >= 4u) throw new ArgumentOutOfRangeException(nameof(column));
                return this[row][column];
            }
            set
            {
                if ((uint)row >= 4u) throw new ArgumentOutOfRangeException(nameof(row));
                if ((uint)column >= 4u) throw new ArgumentOutOfRangeException(nameof(column));
                Vector4 r = this[row];
                r[column] = value;
                this[row] = r;
            }
        }

        public Vector4 GetRow(int index) => index switch
        {
            0 => X,
            1 => Y,
            2 => Z,
            3 => W,
            _ => throw new ArgumentOutOfRangeException(nameof(index)),
        };

        public Matrix4x4 WithRow(int index, Vector4 value)
        {
            Matrix4x4 copy = this;
            copy[index] = value;
            return copy;
        }

        public Matrix4x4(
            float m11, float m12, float m13, float m14,
            float m21, float m22, float m23, float m24,
            float m31, float m32, float m33, float m34,
            float m41, float m42, float m43, float m44)
        {
            M11 = m11; M12 = m12; M13 = m13; M14 = m14;
            M21 = m21; M22 = m22; M23 = m23; M24 = m24;
            M31 = m31; M32 = m32; M33 = m33; M34 = m34;
            M41 = m41; M42 = m42; M43 = m43; M44 = m44;
        }

        public Matrix4x4(Matrix3x2 value)
        {
            M11 = value.M11; M12 = value.M12; M13 = 0f; M14 = 0f;
            M21 = value.M21; M22 = value.M22; M23 = 0f; M24 = 0f;
            M31 = 0f; M32 = 0f; M33 = 1f; M34 = 0f;
            M41 = value.M31; M42 = value.M32; M43 = 0f; M44 = 1f;
        }

        public static Matrix4x4 Create(float value)
            => new Matrix4x4(
                value, value, value, value,
                value, value, value, value,
                value, value, value, value,
                value, value, value, value);

        public static Matrix4x4 Create(Vector4 value)
            => Create(value, value, value, value);

        public static Matrix4x4 Create(Vector4 x, Vector4 y, Vector4 z, Vector4 w)
            => new Matrix4x4(
                x.X, x.Y, x.Z, x.W,
                y.X, y.Y, y.Z, y.W,
                z.X, z.Y, z.Z, z.W,
                w.X, w.Y, w.Z, w.W);

        public float GetElement(int row, int column) => this[row, column];

        public Matrix4x4 WithElement(int row, int column, float value)
        {
            Matrix4x4 copy = this;
            copy[row, column] = value;
            return copy;
        }

        public static Matrix4x4 CreateTranslation(Vector3 position)
            => new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, position.X, position.Y, position.Z, 1);

        public static Matrix4x4 CreateTranslation(float xPosition, float yPosition, float zPosition)
            => new Matrix4x4(1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, xPosition, yPosition, zPosition, 1);

        public static Matrix4x4 CreateScale(float xScale, float yScale, float zScale)
            => new Matrix4x4(xScale, 0, 0, 0, 0, yScale, 0, 0, 0, 0, zScale, 0, 0, 0, 0, 1);

        public static Matrix4x4 CreateScale(float xScale, float yScale, float zScale, Vector3 centerPoint)
            => new Matrix4x4(
                xScale, 0, 0, 0,
                0, yScale, 0, 0,
                0, 0, zScale, 0,
                centerPoint.X * (1f - xScale), centerPoint.Y * (1f - yScale), centerPoint.Z * (1f - zScale), 1);

        public static Matrix4x4 CreateScale(Vector3 scales)
            => CreateScale(scales.X, scales.Y, scales.Z);

        public static Matrix4x4 CreateScale(Vector3 scales, Vector3 centerPoint)
            => CreateScale(scales.X, scales.Y, scales.Z, centerPoint);

        public static Matrix4x4 CreateScale(float scale)
            => CreateScale(scale, scale, scale);

        public static Matrix4x4 CreateScale(float scale, Vector3 centerPoint)
            => CreateScale(scale, scale, scale, centerPoint);

        public static Matrix4x4 CreateRotationX(float radians)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            return new Matrix4x4(1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, 0, 0, 1);
        }

        public static Matrix4x4 CreateRotationX(float radians, Vector3 centerPoint)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            float y = centerPoint.Y * (1f - c) + centerPoint.Z * s;
            float z = centerPoint.Z * (1f - c) - centerPoint.Y * s;
            return new Matrix4x4(1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, 0, y, z, 1);
        }

        public static Matrix4x4 CreateRotationY(float radians)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            return new Matrix4x4(c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, 0, 0, 0, 1);
        }

        public static Matrix4x4 CreateRotationY(float radians, Vector3 centerPoint)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            float x = centerPoint.X * (1f - c) - centerPoint.Z * s;
            float z = centerPoint.Z * (1f - c) + centerPoint.X * s;
            return new Matrix4x4(c, 0, -s, 0, 0, 1, 0, 0, s, 0, c, 0, x, 0, z, 1);
        }

        public static Matrix4x4 CreateRotationZ(float radians)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            return new Matrix4x4(c, s, 0, 0, -s, c, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
        }

        public static Matrix4x4 CreateRotationZ(float radians, Vector3 centerPoint)
        {
            float c = MathF.Cos(radians), s = MathF.Sin(radians);
            float x = centerPoint.X * (1f - c) + centerPoint.Y * s;
            float y = centerPoint.Y * (1f - c) - centerPoint.X * s;
            return new Matrix4x4(c, s, 0, 0, -s, c, 0, 0, 0, 0, 1, 0, x, y, 0, 1);
        }

        public static Matrix4x4 CreateFromAxisAngle(Vector3 axis, float angle)
        {
            float x = axis.X, y = axis.Y, z = axis.Z;
            float sa = MathF.Sin(angle), ca = MathF.Cos(angle);
            float xx = x * x, yy = y * y, zz = z * z;
            float xy = x * y, xz = x * z, yz = y * z;
            return new Matrix4x4(
                xx + ca * (1f - xx), xy - ca * xy + sa * z, xz - ca * xz - sa * y, 0f,
                xy - ca * xy - sa * z, yy + ca * (1f - yy), yz - ca * yz + sa * x, 0f,
                xz - ca * xz + sa * y, yz - ca * yz - sa * x, zz + ca * (1f - zz), 0f,
                0f, 0f, 0f, 1f);
        }

        public static Matrix4x4 CreateFromQuaternion(Quaternion quaternion)
        {
            float xx = quaternion.X * quaternion.X;
            float yy = quaternion.Y * quaternion.Y;
            float zz = quaternion.Z * quaternion.Z;
            float xy = quaternion.X * quaternion.Y;
            float wz = quaternion.Z * quaternion.W;
            float xz = quaternion.Z * quaternion.X;
            float wy = quaternion.Y * quaternion.W;
            float yz = quaternion.Y * quaternion.Z;
            float wx = quaternion.X * quaternion.W;
            return new Matrix4x4(
                1f - 2f * (yy + zz), 2f * (xy + wz), 2f * (xz - wy), 0f,
                2f * (xy - wz), 1f - 2f * (zz + xx), 2f * (yz + wx), 0f,
                2f * (xz + wy), 2f * (yz - wx), 1f - 2f * (yy + xx), 0f,
                0f, 0f, 0f, 1f);
        }

        public static Matrix4x4 CreateFromYawPitchRoll(float yaw, float pitch, float roll)
            => CreateFromQuaternion(Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll));

        public static Matrix4x4 CreatePerspectiveFieldOfView(float fieldOfView, float aspectRatio, float nearPlaneDistance, float farPlaneDistance)
        {
            if (fieldOfView <= 0f || fieldOfView >= MathF.PI) throw new ArgumentOutOfRangeException(nameof(fieldOfView));
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float yScale = 1f / MathF.Tan(fieldOfView * 0.5f);
            float xScale = yScale / aspectRatio;
            float negFarRange = float.IsPositiveInfinity(farPlaneDistance) ? -1f : farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            return new Matrix4x4(
                xScale, 0f, 0f, 0f,
                0f, yScale, 0f, 0f,
                0f, 0f, negFarRange, -1f,
                0f, 0f, nearPlaneDistance * negFarRange, 0f);
        }

        public static Matrix4x4 CreatePerspective(float width, float height, float nearPlaneDistance, float farPlaneDistance)
        {
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float negFarRange = float.IsPositiveInfinity(farPlaneDistance) ? -1f : farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            return new Matrix4x4(
                2f * nearPlaneDistance / width, 0f, 0f, 0f,
                0f, 2f * nearPlaneDistance / height, 0f, 0f,
                0f, 0f, negFarRange, -1f,
                0f, 0f, nearPlaneDistance * negFarRange, 0f);
        }

        public static Matrix4x4 CreatePerspectiveOffCenter(float left, float right, float bottom, float top, float nearPlaneDistance, float farPlaneDistance)
        {
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float negFarRange = float.IsPositiveInfinity(farPlaneDistance) ? -1f : farPlaneDistance / (nearPlaneDistance - farPlaneDistance);
            return new Matrix4x4(
                2f * nearPlaneDistance / (right - left), 0f, 0f, 0f,
                0f, 2f * nearPlaneDistance / (top - bottom), 0f, 0f,
                (left + right) / (right - left), (top + bottom) / (top - bottom), negFarRange, -1f,
                0f, 0f, nearPlaneDistance * negFarRange, 0f);
        }

        public static Matrix4x4 CreateOrthographic(float width, float height, float zNearPlane, float zFarPlane)
            => new Matrix4x4(
                2f / width, 0f, 0f, 0f,
                0f, 2f / height, 0f, 0f,
                0f, 0f, 1f / (zNearPlane - zFarPlane), 0f,
                0f, 0f, zNearPlane / (zNearPlane - zFarPlane), 1f);

        public static Matrix4x4 CreateOrthographicOffCenter(float left, float right, float bottom, float top, float zNearPlane, float zFarPlane)
            => new Matrix4x4(
                2f / (right - left), 0f, 0f, 0f,
                0f, 2f / (top - bottom), 0f, 0f,
                0f, 0f, 1f / (zNearPlane - zFarPlane), 0f,
                (left + right) / (left - right), (top + bottom) / (bottom - top), zNearPlane / (zNearPlane - zFarPlane), 1f);

        public static Matrix4x4 CreatePerspectiveFieldOfViewLeftHanded(float fieldOfView, float aspectRatio, float nearPlaneDistance, float farPlaneDistance)
        {
            if (fieldOfView <= 0f || fieldOfView >= MathF.PI) throw new ArgumentOutOfRangeException(nameof(fieldOfView));
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float yScale = 1f / MathF.Tan(fieldOfView * 0.5f);
            float xScale = yScale / aspectRatio;
            float farRange = float.IsPositiveInfinity(farPlaneDistance) ? 1f : farPlaneDistance / (farPlaneDistance - nearPlaneDistance);
            return new Matrix4x4(
                xScale, 0f, 0f, 0f,
                0f, yScale, 0f, 0f,
                0f, 0f, farRange, 1f,
                0f, 0f, -nearPlaneDistance * farRange, 0f);
        }

        public static Matrix4x4 CreatePerspectiveLeftHanded(float width, float height, float nearPlaneDistance, float farPlaneDistance)
        {
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float farRange = float.IsPositiveInfinity(farPlaneDistance) ? 1f : farPlaneDistance / (farPlaneDistance - nearPlaneDistance);
            return new Matrix4x4(
                2f * nearPlaneDistance / width, 0f, 0f, 0f,
                0f, 2f * nearPlaneDistance / height, 0f, 0f,
                0f, 0f, farRange, 1f,
                0f, 0f, -nearPlaneDistance * farRange, 0f);
        }

        public static Matrix4x4 CreatePerspectiveOffCenterLeftHanded(float left, float right, float bottom, float top, float nearPlaneDistance, float farPlaneDistance)
        {
            if (nearPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));
            if (farPlaneDistance <= 0f) throw new ArgumentOutOfRangeException(nameof(farPlaneDistance));
            if (nearPlaneDistance >= farPlaneDistance) throw new ArgumentOutOfRangeException(nameof(nearPlaneDistance));

            float farRange = float.IsPositiveInfinity(farPlaneDistance) ? 1f : farPlaneDistance / (farPlaneDistance - nearPlaneDistance);
            return new Matrix4x4(
                2f * nearPlaneDistance / (right - left), 0f, 0f, 0f,
                0f, 2f * nearPlaneDistance / (top - bottom), 0f, 0f,
                -(left + right) / (right - left), -(top + bottom) / (top - bottom), farRange, 1f,
                0f, 0f, -nearPlaneDistance * farRange, 0f);
        }

        public static Matrix4x4 CreateOrthographicLeftHanded(float width, float height, float zNearPlane, float zFarPlane)
            => new Matrix4x4(
                2f / width, 0f, 0f, 0f,
                0f, 2f / height, 0f, 0f,
                0f, 0f, 1f / (zFarPlane - zNearPlane), 0f,
                0f, 0f, zNearPlane / (zNearPlane - zFarPlane), 1f);

        public static Matrix4x4 CreateOrthographicOffCenterLeftHanded(float left, float right, float bottom, float top, float zNearPlane, float zFarPlane)
            => new Matrix4x4(
                2f / (right - left), 0f, 0f, 0f,
                0f, 2f / (top - bottom), 0f, 0f,
                0f, 0f, 1f / (zFarPlane - zNearPlane), 0f,
                (left + right) / (left - right), (top + bottom) / (bottom - top), zNearPlane / (zNearPlane - zFarPlane), 1f);

        public static Matrix4x4 CreateLookAtLeftHanded(Vector3 cameraPosition, Vector3 cameraTarget, Vector3 cameraUpVector)
            => CreateLookToLeftHanded(cameraPosition, cameraTarget - cameraPosition, cameraUpVector);

        public static Matrix4x4 CreateLookToLeftHanded(Vector3 cameraPosition, Vector3 cameraDirection, Vector3 cameraUpVector)
        {
            Vector3 zaxis = Vector3.Normalize(cameraDirection);
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(cameraUpVector, zaxis));
            Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
            return new Matrix4x4(
                xaxis.X, yaxis.X, zaxis.X, 0f,
                xaxis.Y, yaxis.Y, zaxis.Y, 0f,
                xaxis.Z, yaxis.Z, zaxis.Z, 0f,
                -Vector3.Dot(xaxis, cameraPosition), -Vector3.Dot(yaxis, cameraPosition), -Vector3.Dot(zaxis, cameraPosition), 1f);
        }

        public static Matrix4x4 CreateBillboardLeftHanded(Vector3 objectPosition, Vector3 cameraPosition, Vector3 cameraUpVector, Vector3 cameraForwardVector)
        {
            const float Epsilon = 1e-4f;
            Vector3 zaxis = cameraPosition - objectPosition;
            float norm = zaxis.LengthSquared();
            zaxis = norm < Epsilon ? cameraForwardVector : zaxis * (1f / MathF.Sqrt(norm));
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(cameraUpVector, zaxis));
            Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
            return new Matrix4x4(
                xaxis.X, xaxis.Y, xaxis.Z, 0f,
                yaxis.X, yaxis.Y, yaxis.Z, 0f,
                zaxis.X, zaxis.Y, zaxis.Z, 0f,
                objectPosition.X, objectPosition.Y, objectPosition.Z, 1f);
        }

        public static Matrix4x4 CreateConstrainedBillboardLeftHanded(Vector3 objectPosition, Vector3 cameraPosition, Vector3 rotateAxis, Vector3 cameraForwardVector, Vector3 objectForwardVector)
        {
            const float Epsilon = 1e-4f;
            const float MinAngle = 1.0f - (0.1f * (MathF.PI / 180.0f));
            Vector3 faceDir = cameraPosition - objectPosition;
            float norm = faceDir.LengthSquared();
            faceDir = norm < Epsilon ? cameraForwardVector : faceDir * (1f / MathF.Sqrt(norm));
            Vector3 yaxis = rotateAxis;
            float dot = Vector3.Dot(rotateAxis, faceDir);
            Vector3 zaxis;
            if (MathF.Abs(dot) > MinAngle)
            {
                zaxis = -objectForwardVector;
                dot = Vector3.Dot(rotateAxis, zaxis);
                if (MathF.Abs(dot) > MinAngle)
                    zaxis = MathF.Abs(rotateAxis.Z) > MinAngle ? new Vector3(-1, 0, 0) : new Vector3(0, 0, -1);
            }
            else
            {
                zaxis = faceDir;
            }
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(yaxis, zaxis));
            zaxis = Vector3.Normalize(Vector3.Cross(xaxis, yaxis));
            return new Matrix4x4(
                xaxis.X, xaxis.Y, xaxis.Z, 0f,
                yaxis.X, yaxis.Y, yaxis.Z, 0f,
                zaxis.X, zaxis.Y, zaxis.Z, 0f,
                objectPosition.X, objectPosition.Y, objectPosition.Z, 1f);
        }

        public static Matrix4x4 CreateViewport(float x, float y, float width, float height, float minDepth, float maxDepth)
            => new Matrix4x4(
                width * 0.5f, 0f, 0f, 0f,
                0f, -height * 0.5f, 0f, 0f,
                0f, 0f, minDepth - maxDepth, 0f,
                x + width * 0.5f, y + height * 0.5f, minDepth, 1f);

        public static Matrix4x4 CreateViewportLeftHanded(float x, float y, float width, float height, float minDepth, float maxDepth)
            => new Matrix4x4(
                width * 0.5f, 0f, 0f, 0f,
                0f, -height * 0.5f, 0f, 0f,
                0f, 0f, maxDepth - minDepth, 0f,
                x + width * 0.5f, y + height * 0.5f, minDepth, 1f);

        public static Matrix4x4 CreateLookAt(Vector3 cameraPosition, Vector3 cameraTarget, Vector3 cameraUpVector)
            => CreateLookTo(cameraPosition, cameraTarget - cameraPosition, cameraUpVector);

        public static Matrix4x4 CreateLookTo(Vector3 cameraPosition, Vector3 cameraDirection, Vector3 cameraUpVector)
        {
            Vector3 zaxis = Vector3.Normalize(-cameraDirection);
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(cameraUpVector, zaxis));
            Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
            return new Matrix4x4(
                xaxis.X, yaxis.X, zaxis.X, 0f,
                xaxis.Y, yaxis.Y, zaxis.Y, 0f,
                xaxis.Z, yaxis.Z, zaxis.Z, 0f,
                -Vector3.Dot(xaxis, cameraPosition), -Vector3.Dot(yaxis, cameraPosition), -Vector3.Dot(zaxis, cameraPosition), 1f);
        }

        public static Matrix4x4 CreateWorld(Vector3 position, Vector3 forward, Vector3 up)
        {
            Vector3 zaxis = Vector3.Normalize(-forward);
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(up, zaxis));
            Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
            return new Matrix4x4(
                xaxis.X, xaxis.Y, xaxis.Z, 0f,
                yaxis.X, yaxis.Y, yaxis.Z, 0f,
                zaxis.X, zaxis.Y, zaxis.Z, 0f,
                position.X, position.Y, position.Z, 1f);
        }

        public static Matrix4x4 CreateBillboard(Vector3 objectPosition, Vector3 cameraPosition, Vector3 cameraUpVector, Vector3 cameraForwardVector)
        {
            const float Epsilon = 1e-4f;
            Vector3 zaxis = objectPosition - cameraPosition;
            float norm = zaxis.LengthSquared();
            zaxis = norm < Epsilon ? -cameraForwardVector : zaxis * (1f / MathF.Sqrt(norm));
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(cameraUpVector, zaxis));
            Vector3 yaxis = Vector3.Cross(zaxis, xaxis);
            return new Matrix4x4(
                xaxis.X, xaxis.Y, xaxis.Z, 0f,
                yaxis.X, yaxis.Y, yaxis.Z, 0f,
                zaxis.X, zaxis.Y, zaxis.Z, 0f,
                objectPosition.X, objectPosition.Y, objectPosition.Z, 1f);
        }

        public static Matrix4x4 CreateConstrainedBillboard(Vector3 objectPosition, Vector3 cameraPosition, Vector3 rotateAxis, Vector3 cameraForwardVector, Vector3 objectForwardVector)
        {
            const float Epsilon = 1e-4f;
            const float MinAngle = 1.0f - (0.1f * (MathF.PI / 180.0f));
            Vector3 faceDir = objectPosition - cameraPosition;
            float norm = faceDir.LengthSquared();
            faceDir = norm < Epsilon ? -cameraForwardVector : faceDir * (1f / MathF.Sqrt(norm));
            Vector3 yaxis = rotateAxis;
            float dot = Vector3.Dot(rotateAxis, faceDir);
            Vector3 zaxis;
            if (MathF.Abs(dot) > MinAngle)
            {
                zaxis = objectForwardVector;
                dot = Vector3.Dot(rotateAxis, zaxis);
                if (MathF.Abs(dot) > MinAngle)
                    zaxis = MathF.Abs(rotateAxis.Z) > MinAngle ? new Vector3(1, 0, 0) : new Vector3(0, 0, -1);
            }
            else
            {
                zaxis = faceDir;
            }
            Vector3 xaxis = Vector3.Normalize(Vector3.Cross(yaxis, zaxis));
            zaxis = Vector3.Normalize(Vector3.Cross(xaxis, yaxis));
            return new Matrix4x4(
                xaxis.X, xaxis.Y, xaxis.Z, 0f,
                yaxis.X, yaxis.Y, yaxis.Z, 0f,
                zaxis.X, zaxis.Y, zaxis.Z, 0f,
                objectPosition.X, objectPosition.Y, objectPosition.Z, 1f);
        }

        public static Matrix4x4 CreateShadow(Vector3 lightDirection, Plane plane)
        {
            Plane p = Plane.Normalize(plane);
            float dot = p.Normal.X * lightDirection.X + p.Normal.Y * lightDirection.Y + p.Normal.Z * lightDirection.Z;
            float a = -p.Normal.X, b = -p.Normal.Y, c = -p.Normal.Z, d = -p.D;
            return new Matrix4x4(
                a * lightDirection.X + dot, a * lightDirection.Y, a * lightDirection.Z, 0f,
                b * lightDirection.X, b * lightDirection.Y + dot, b * lightDirection.Z, 0f,
                c * lightDirection.X, c * lightDirection.Y, c * lightDirection.Z + dot, 0f,
                d * lightDirection.X, d * lightDirection.Y, d * lightDirection.Z, dot);
        }

        public static Matrix4x4 CreateReflection(Plane value)
        {
            Plane p = Plane.Normalize(value);
            float a = p.Normal.X, b = p.Normal.Y, c = p.Normal.Z;
            float fa = -2f * a, fb = -2f * b, fc = -2f * c;
            return new Matrix4x4(
                fa * a + 1f, fb * a, fc * a, 0f,
                fa * b, fb * b + 1f, fc * b, 0f,
                fa * c, fb * c, fc * c + 1f, 0f,
                fa * p.D, fb * p.D, fc * p.D, 1f);
        }

        public float GetDeterminant()
        {
            float a = M11, b = M12, c = M13, d = M14;
            float e = M21, f = M22, g = M23, h = M24;
            float i = M31, j = M32, k = M33, l = M34;
            float m = M41, n = M42, o = M43, p = M44;

            float kp_lo = k * p - l * o;
            float jp_ln = j * p - l * n;
            float jo_kn = j * o - k * n;
            float ip_lm = i * p - l * m;
            float io_km = i * o - k * m;
            float in_jm = i * n - j * m;

            return a * (f * kp_lo - g * jp_ln + h * jo_kn)
                 - b * (e * kp_lo - g * ip_lm + h * io_km)
                 + c * (e * jp_ln - f * ip_lm + h * in_jm)
                 - d * (e * jo_kn - f * io_km + g * in_jm);
        }

        public static bool Invert(Matrix4x4 matrix, out Matrix4x4 result)
        {
            float a = matrix.M11, b = matrix.M12, c = matrix.M13, d = matrix.M14;
            float e = matrix.M21, f = matrix.M22, g = matrix.M23, h = matrix.M24;
            float i = matrix.M31, j = matrix.M32, k = matrix.M33, l = matrix.M34;
            float m = matrix.M41, n = matrix.M42, o = matrix.M43, p = matrix.M44;

            float kp_lo = k * p - l * o;
            float jp_ln = j * p - l * n;
            float jo_kn = j * o - k * n;
            float ip_lm = i * p - l * m;
            float io_km = i * o - k * m;
            float in_jm = i * n - j * m;

            float a11 = +(f * kp_lo - g * jp_ln + h * jo_kn);
            float a12 = -(e * kp_lo - g * ip_lm + h * io_km);
            float a13 = +(e * jp_ln - f * ip_lm + h * in_jm);
            float a14 = -(e * jo_kn - f * io_km + g * in_jm);

            float det = a * a11 + b * a12 + c * a13 + d * a14;
            if (MathF.Abs(det) < float.Epsilon)
            {
                result = new Matrix4x4(
                    float.NaN, float.NaN, float.NaN, float.NaN,
                    float.NaN, float.NaN, float.NaN, float.NaN,
                    float.NaN, float.NaN, float.NaN, float.NaN,
                    float.NaN, float.NaN, float.NaN, float.NaN);
                return false;
            }

            float invDet = 1.0f / det;
            float gp_ho = g * p - h * o;
            float fp_hn = f * p - h * n;
            float fo_gn = f * o - g * n;
            float ep_hm = e * p - h * m;
            float eo_gm = e * o - g * m;
            float en_fm = e * n - f * m;

            float gl_hk = g * l - h * k;
            float fl_hj = f * l - h * j;
            float fk_gj = f * k - g * j;
            float el_hi = e * l - h * i;
            float ek_gi = e * k - g * i;
            float ej_fi = e * j - f * i;

            result = new Matrix4x4(
                a11 * invDet, -(b * kp_lo - c * jp_ln + d * jo_kn) * invDet, +(b * gp_ho - c * fp_hn + d * fo_gn) * invDet, -(b * gl_hk - c * fl_hj + d * fk_gj) * invDet,
                a12 * invDet, +(a * kp_lo - c * ip_lm + d * io_km) * invDet, -(a * gp_ho - c * ep_hm + d * eo_gm) * invDet, +(a * gl_hk - c * el_hi + d * ek_gi) * invDet,
                a13 * invDet, -(a * jp_ln - b * ip_lm + d * in_jm) * invDet, +(a * fp_hn - b * ep_hm + d * en_fm) * invDet, -(a * fl_hj - b * el_hi + d * ej_fi) * invDet,
                a14 * invDet, +(a * jo_kn - b * io_km + c * in_jm) * invDet, -(a * fo_gn - b * eo_gm + c * en_fm) * invDet, +(a * fk_gj - b * ek_gi + c * ej_fi) * invDet);
            return true;
        }

        public static bool Decompose(Matrix4x4 matrix, out Vector3 scale, out Quaternion rotation, out Vector3 translation)
        {
            translation = new Vector3(matrix.M41, matrix.M42, matrix.M43);

            if (matrix.M14 != 0f || matrix.M24 != 0f || matrix.M34 != 0f || matrix.M44 != 1f)
            {
                scale = default;
                rotation = Quaternion.Identity;
                return false;
            }

            float xs = MathF.Sqrt(matrix.M11 * matrix.M11 + matrix.M12 * matrix.M12 + matrix.M13 * matrix.M13);
            float ys = MathF.Sqrt(matrix.M21 * matrix.M21 + matrix.M22 * matrix.M22 + matrix.M23 * matrix.M23);
            float zs = MathF.Sqrt(matrix.M31 * matrix.M31 + matrix.M32 * matrix.M32 + matrix.M33 * matrix.M33);

            Vector3 r0 = new Vector3(matrix.M11, matrix.M12, matrix.M13);
            Vector3 r1 = new Vector3(matrix.M21, matrix.M22, matrix.M23);
            Vector3 r2 = new Vector3(matrix.M31, matrix.M32, matrix.M33);

            const float DecomposeEpsilon = 1e-5f;
            Vector3 xAxis = xs >= DecomposeEpsilon ? r0 * (1f / xs) : Vector3.UnitX;
            Vector3 yAxis = ys >= DecomposeEpsilon ? r1 * (1f / ys) : Vector3.UnitY;
            Vector3 zAxis = zs >= DecomposeEpsilon ? r2 * (1f / zs) : Vector3.UnitZ;

            if (xs < DecomposeEpsilon)
            {
                if (ys >= DecomposeEpsilon && zs >= DecomposeEpsilon)
                    xAxis = Vector3.Normalize(Vector3.Cross(yAxis, zAxis));
                else if (ys >= DecomposeEpsilon)
                    xAxis = Vector3.Normalize(Vector3.Cross(yAxis, MathF.Abs(yAxis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX));
                else if (zs >= DecomposeEpsilon)
                    xAxis = Vector3.Normalize(Vector3.Cross(MathF.Abs(zAxis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, zAxis));
            }
            if (ys < DecomposeEpsilon)
            {
                yAxis = Vector3.Normalize(Vector3.Cross(zAxis, xAxis));
            }
            if (zs < DecomposeEpsilon)
            {
                zAxis = Vector3.Normalize(Vector3.Cross(xAxis, yAxis));
            }

            if (MathF.Abs(Vector3.Dot(xAxis, yAxis)) > 1e-4f ||
                MathF.Abs(Vector3.Dot(xAxis, zAxis)) > 1e-4f ||
                MathF.Abs(Vector3.Dot(yAxis, zAxis)) > 1e-4f)
            {
                scale = new Vector3(xs, ys, zs);
                rotation = Quaternion.Identity;
                return false;
            }

            float det = Vector3.Dot(xAxis, Vector3.Cross(yAxis, zAxis));
            if (det < 0f)
            {
                xs = -xs;
                xAxis = -xAxis;
            }

            scale = new Vector3(xs, ys, zs);
            Matrix4x4 rotMat = new Matrix4x4(
                xAxis.X, xAxis.Y, xAxis.Z, 0f,
                yAxis.X, yAxis.Y, yAxis.Z, 0f,
                zAxis.X, zAxis.Y, zAxis.Z, 0f,
                0f, 0f, 0f, 1f);
            rotation = Quaternion.CreateFromRotationMatrix(rotMat);
            return true;
        }

        public static Matrix4x4 Transform(Matrix4x4 value, Quaternion rotation)
        {
            float x2 = rotation.X + rotation.X, y2 = rotation.Y + rotation.Y, z2 = rotation.Z + rotation.Z;
            float wx2 = rotation.W * x2, wy2 = rotation.W * y2, wz2 = rotation.W * z2;
            float xx2 = rotation.X * x2, xy2 = rotation.X * y2, xz2 = rotation.X * z2;
            float yy2 = rotation.Y * y2, yz2 = rotation.Y * z2, zz2 = rotation.Z * z2;

            float q11 = 1f - yy2 - zz2, q21 = xy2 - wz2, q31 = xz2 + wy2;
            float q12 = xy2 + wz2, q22 = 1f - xx2 - zz2, q32 = yz2 - wx2;
            float q13 = xz2 - wy2, q23 = yz2 + wx2, q33 = 1f - xx2 - yy2;

            return new Matrix4x4(
                value.M11 * q11 + value.M12 * q21 + value.M13 * q31,
                value.M11 * q12 + value.M12 * q22 + value.M13 * q32,
                value.M11 * q13 + value.M12 * q23 + value.M13 * q33,
                value.M14,
                value.M21 * q11 + value.M22 * q21 + value.M23 * q31,
                value.M21 * q12 + value.M22 * q22 + value.M23 * q32,
                value.M21 * q13 + value.M22 * q23 + value.M23 * q33,
                value.M24,
                value.M31 * q11 + value.M32 * q21 + value.M33 * q31,
                value.M31 * q12 + value.M32 * q22 + value.M33 * q32,
                value.M31 * q13 + value.M32 * q23 + value.M33 * q33,
                value.M34,
                value.M41 * q11 + value.M42 * q21 + value.M43 * q31,
                value.M41 * q12 + value.M42 * q22 + value.M43 * q32,
                value.M41 * q13 + value.M42 * q23 + value.M43 * q33,
                value.M44);
        }

        public static Matrix4x4 Transpose(Matrix4x4 m)
            => new Matrix4x4(
                m.M11, m.M21, m.M31, m.M41,
                m.M12, m.M22, m.M32, m.M42,
                m.M13, m.M23, m.M33, m.M43,
                m.M14, m.M24, m.M34, m.M44);

        public static Matrix4x4 Lerp(Matrix4x4 matrix1, Matrix4x4 matrix2, float amount)
            => new Matrix4x4(
                matrix1.M11 + (matrix2.M11 - matrix1.M11) * amount, matrix1.M12 + (matrix2.M12 - matrix1.M12) * amount,
                matrix1.M13 + (matrix2.M13 - matrix1.M13) * amount, matrix1.M14 + (matrix2.M14 - matrix1.M14) * amount,
                matrix1.M21 + (matrix2.M21 - matrix1.M21) * amount, matrix1.M22 + (matrix2.M22 - matrix1.M22) * amount,
                matrix1.M23 + (matrix2.M23 - matrix1.M23) * amount, matrix1.M24 + (matrix2.M24 - matrix1.M24) * amount,
                matrix1.M31 + (matrix2.M31 - matrix1.M31) * amount, matrix1.M32 + (matrix2.M32 - matrix1.M32) * amount,
                matrix1.M33 + (matrix2.M33 - matrix1.M33) * amount, matrix1.M34 + (matrix2.M34 - matrix1.M34) * amount,
                matrix1.M41 + (matrix2.M41 - matrix1.M41) * amount, matrix1.M42 + (matrix2.M42 - matrix1.M42) * amount,
                matrix1.M43 + (matrix2.M43 - matrix1.M43) * amount, matrix1.M44 + (matrix2.M44 - matrix1.M44) * amount);

        public static Matrix4x4 Negate(Matrix4x4 value) => -value;
        public static Matrix4x4 Add(Matrix4x4 value1, Matrix4x4 value2) => value1 + value2;
        public static Matrix4x4 Subtract(Matrix4x4 value1, Matrix4x4 value2) => value1 - value2;
        public static Matrix4x4 Multiply(Matrix4x4 value1, Matrix4x4 value2) => value1 * value2;
        public static Matrix4x4 Multiply(Matrix4x4 value1, float value2) => value1 * value2;

        public static Matrix4x4 operator -(Matrix4x4 value)
            => new Matrix4x4(
                -value.M11, -value.M12, -value.M13, -value.M14,
                -value.M21, -value.M22, -value.M23, -value.M24,
                -value.M31, -value.M32, -value.M33, -value.M34,
                -value.M41, -value.M42, -value.M43, -value.M44);

        public static Matrix4x4 operator +(Matrix4x4 value1, Matrix4x4 value2)
            => new Matrix4x4(
                value1.M11 + value2.M11, value1.M12 + value2.M12, value1.M13 + value2.M13, value1.M14 + value2.M14,
                value1.M21 + value2.M21, value1.M22 + value2.M22, value1.M23 + value2.M23, value1.M24 + value2.M24,
                value1.M31 + value2.M31, value1.M32 + value2.M32, value1.M33 + value2.M33, value1.M34 + value2.M34,
                value1.M41 + value2.M41, value1.M42 + value2.M42, value1.M43 + value2.M43, value1.M44 + value2.M44);

        public static Matrix4x4 operator -(Matrix4x4 value1, Matrix4x4 value2)
            => new Matrix4x4(
                value1.M11 - value2.M11, value1.M12 - value2.M12, value1.M13 - value2.M13, value1.M14 - value2.M14,
                value1.M21 - value2.M21, value1.M22 - value2.M22, value1.M23 - value2.M23, value1.M24 - value2.M24,
                value1.M31 - value2.M31, value1.M32 - value2.M32, value1.M33 - value2.M33, value1.M34 - value2.M34,
                value1.M41 - value2.M41, value1.M42 - value2.M42, value1.M43 - value2.M43, value1.M44 - value2.M44);

        public static Matrix4x4 operator *(Matrix4x4 value1, float value2)
            => new Matrix4x4(
                value1.M11 * value2, value1.M12 * value2, value1.M13 * value2, value1.M14 * value2,
                value1.M21 * value2, value1.M22 * value2, value1.M23 * value2, value1.M24 * value2,
                value1.M31 * value2, value1.M32 * value2, value1.M33 * value2, value1.M34 * value2,
                value1.M41 * value2, value1.M42 * value2, value1.M43 * value2, value1.M44 * value2);

        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b)
            => new Matrix4x4(
                a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31 + a.M14 * b.M41,
                a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32 + a.M14 * b.M42,
                a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33 + a.M14 * b.M43,
                a.M11 * b.M14 + a.M12 * b.M24 + a.M13 * b.M34 + a.M14 * b.M44,

                a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31 + a.M24 * b.M41,
                a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32 + a.M24 * b.M42,
                a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33 + a.M24 * b.M43,
                a.M21 * b.M14 + a.M22 * b.M24 + a.M23 * b.M34 + a.M24 * b.M44,

                a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31 + a.M34 * b.M41,
                a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32 + a.M34 * b.M42,
                a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33 + a.M34 * b.M43,
                a.M31 * b.M14 + a.M32 * b.M24 + a.M33 * b.M34 + a.M34 * b.M44,

                a.M41 * b.M11 + a.M42 * b.M21 + a.M43 * b.M31 + a.M44 * b.M41,
                a.M41 * b.M12 + a.M42 * b.M22 + a.M43 * b.M32 + a.M44 * b.M42,
                a.M41 * b.M13 + a.M42 * b.M23 + a.M43 * b.M33 + a.M44 * b.M43,
                a.M41 * b.M14 + a.M42 * b.M24 + a.M43 * b.M34 + a.M44 * b.M44);

        public bool Equals(Matrix4x4 o)
            => M11.Equals(o.M11) && M12.Equals(o.M12) && M13.Equals(o.M13) && M14.Equals(o.M14)
            && M21.Equals(o.M21) && M22.Equals(o.M22) && M23.Equals(o.M23) && M24.Equals(o.M24)
            && M31.Equals(o.M31) && M32.Equals(o.M32) && M33.Equals(o.M33) && M34.Equals(o.M34)
            && M41.Equals(o.M41) && M42.Equals(o.M42) && M43.Equals(o.M43) && M44.Equals(o.M44);

        public override bool Equals(object obj) => obj is Matrix4x4 other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(X, Y, Z, W);

        public static bool operator ==(Matrix4x4 value1, Matrix4x4 value2)
            => value1.M11 == value2.M11 && value1.M12 == value2.M12 && value1.M13 == value2.M13 && value1.M14 == value2.M14
            && value1.M21 == value2.M21 && value1.M22 == value2.M22 && value1.M23 == value2.M23 && value1.M24 == value2.M24
            && value1.M31 == value2.M31 && value1.M32 == value2.M32 && value1.M33 == value2.M33 && value1.M34 == value2.M34
            && value1.M41 == value2.M41 && value1.M42 == value2.M42 && value1.M43 == value2.M43 && value1.M44 == value2.M44;
        public static bool operator !=(Matrix4x4 value1, Matrix4x4 value2) => !(value1 == value2);

        public override string ToString()
            => "{ {M11:" + M11.ToString() + " M12:" + M12.ToString() + " M13:" + M13.ToString() + " M14:" + M14.ToString() + "} "
             + "{M21:" + M21.ToString() + " M22:" + M22.ToString() + " M23:" + M23.ToString() + " M24:" + M24.ToString() + "} "
             + "{M31:" + M31.ToString() + " M32:" + M32.ToString() + " M33:" + M33.ToString() + " M34:" + M34.ToString() + "} "
             + "{M41:" + M41.ToString() + " M42:" + M42.ToString() + " M43:" + M43.ToString() + " M44:" + M44.ToString() + "} }";
    }
}
