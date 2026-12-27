#nullable enable

using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Constant-time RFC 7748 X25519 scalar multiplication over GF(2^255 - 19)
    /// using 10-limb signed radix-2^25.5 field arithmetic (zero heap allocations, zero CRT).
    /// </summary>
    internal static class X25519Math
    {
        internal const int KeySize = 32;

        internal static void ClampScalar(Span<byte> scalar)
        {
            scalar[0] &= 248;
            scalar[31] &= 127;
            scalar[31] |= 64;
        }

        internal static void ScalarBaseMult(ReadOnlySpan<byte> scalar, Span<byte> destination)
        {
            Span<byte> basePoint = stackalloc byte[KeySize];
            basePoint.Clear();
            basePoint[0] = 9;
            ScalarMult(scalar, basePoint, destination);
        }

        /// <summary>
        /// Computes RFC 7748 X25519(scalar, uCoordinate) into <paramref name="destination"/>.
        /// Returns <c>true</c> if the resulting 32-byte shared secret is non-zero, or <c>false</c>
        /// if the output is all zeros (e.g., low-order input point).
        /// </summary>
        internal static bool ScalarMult(ReadOnlySpan<byte> scalar, ReadOnlySpan<byte> uCoordinate, Span<byte> destination)
        {
            if (scalar.Length != KeySize)
                throw new CryptographicException("X25519 scalar must be 32 bytes.");
            if (uCoordinate.Length != KeySize)
                throw new CryptographicException("X25519 u-coordinate must be 32 bytes.");
            if (destination.Length < KeySize)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            Span<byte> e = stackalloc byte[KeySize];
            scalar.CopyTo(e);
            ClampScalar(e);

            try
            {
                Fe25519 x1 = Fe25519.FromBytes(uCoordinate);
                Fe25519 x2 = Fe25519.One;
                Fe25519 z2 = Fe25519.Zero;
                Fe25519 x3 = x1;
                Fe25519 z3 = Fe25519.One;

                int swap = 0;

                for (int t = 254; t >= 0; t--)
                {
                    int kt = (e[t >> 3] >> (t & 7)) & 1;
                    swap ^= kt;
                    Fe25519.ConditionalSwap(swap, ref x2, ref x3);
                    Fe25519.ConditionalSwap(swap, ref z2, ref z3);
                    swap = kt;

                    Fe25519 a = Fe25519.Add(in x2, in z2);
                    Fe25519 aa = Fe25519.Square(in a);
                    Fe25519 b = Fe25519.Sub(in x2, in z2);
                    Fe25519 bb = Fe25519.Square(in b);
                    Fe25519 diff = Fe25519.Sub(in aa, in bb);

                    Fe25519 c = Fe25519.Add(in x3, in z3);
                    Fe25519 d = Fe25519.Sub(in x3, in z3);
                    Fe25519 da = Fe25519.Mul(in d, in a);
                    Fe25519 cb = Fe25519.Mul(in c, in b);

                    Fe25519 daPlusCb = Fe25519.Add(in da, in cb);
                    Fe25519 daMinusCb = Fe25519.Sub(in da, in cb);

                    x3 = Fe25519.Square(in daPlusCb);
                    Fe25519 daMinusCbSq = Fe25519.Square(in daMinusCb);
                    z3 = Fe25519.Mul(in x1, in daMinusCbSq);

                    x2 = Fe25519.Mul(in aa, in bb);
                    Fe25519 a24E = Fe25519.Mul121665(in diff);
                    Fe25519 aaPlusA24E = Fe25519.Add(in aa, in a24E);
                    z2 = Fe25519.Mul(in diff, in aaPlusA24E);
                }

                Fe25519.ConditionalSwap(swap, ref x2, ref x3);
                Fe25519.ConditionalSwap(swap, ref z2, ref z3);

                Fe25519 z2Inv = Fe25519.Invert(in z2);
                Fe25519 result = Fe25519.Mul(in x2, in z2Inv);
                result.ToBytes(destination.Slice(0, KeySize));

                int nonZero = 0;
                for (int i = 0; i < KeySize; i++)
                {
                    nonZero |= destination[i];
                }

                return nonZero != 0;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(e);
            }
        }

        private struct Fe25519
        {
            public long H0, H1, H2, H3, H4, H5, H6, H7, H8, H9;

            public static Fe25519 Zero => default;

            public static Fe25519 One
            {
                get
                {
                    Fe25519 r = default;
                    r.H0 = 1;
                    return r;
                }
            }

            public static Fe25519 FromBytes(ReadOnlySpan<byte> s)
            {
                ulong w0 = ReadUInt64LE(s, 0);
                ulong w1 = ReadUInt64LE(s, 8);
                ulong w2 = ReadUInt64LE(s, 16);
                ulong w3 = ReadUInt64LE(s, 24) & 0x7FFFFFFFFFFFFFFFUL; // RFC 7748: clear MSB (bit 255)

                Fe25519 r;
                r.H0 = (long)(w0 & 0x3FFFFFFUL);
                r.H1 = (long)((w0 >> 26) & 0x1FFFFFFUL);
                r.H2 = (long)(((w0 >> 51) | (w1 << 13)) & 0x3FFFFFFUL);
                r.H3 = (long)((w1 >> 13) & 0x1FFFFFFUL);
                r.H4 = (long)((w1 >> 38) & 0x3FFFFFFUL);
                r.H5 = (long)(w2 & 0x1FFFFFFUL);
                r.H6 = (long)((w2 >> 25) & 0x3FFFFFFUL);
                r.H7 = (long)(((w2 >> 51) | (w3 << 13)) & 0x1FFFFFFUL);
                r.H8 = (long)((w3 >> 12) & 0x3FFFFFFUL);
                r.H9 = (long)((w3 >> 38) & 0x1FFFFFFUL);
                return r;
            }

            public readonly void ToBytes(Span<byte> destination)
            {
                long h0 = H0, h1 = H1, h2 = H2, h3 = H3, h4 = H4;
                long h5 = H5, h6 = H6, h7 = H7, h8 = H8, h9 = H9;

                // Two full floor-carry passes bring all limbs strictly into
                // [0, 2^26) for even limbs and [0, 2^25) for odd limbs, so total is in [0, 2^255 - 1].
                long c;
                c = h0 >> 26; h1 += c; h0 -= c << 26;
                c = h1 >> 25; h2 += c; h1 -= c << 25;
                c = h2 >> 26; h3 += c; h2 -= c << 26;
                c = h3 >> 25; h4 += c; h3 -= c << 25;
                c = h4 >> 26; h5 += c; h4 -= c << 26;
                c = h5 >> 25; h6 += c; h5 -= c << 25;
                c = h6 >> 26; h7 += c; h6 -= c << 26;
                c = h7 >> 25; h8 += c; h7 -= c << 25;
                c = h8 >> 26; h9 += c; h8 -= c << 26;
                c = h9 >> 25; h0 += c * 19; h9 -= c << 25;

                c = h0 >> 26; h1 += c; h0 -= c << 26;
                c = h1 >> 25; h2 += c; h1 -= c << 25;
                c = h2 >> 26; h3 += c; h2 -= c << 26;
                c = h3 >> 25; h4 += c; h3 -= c << 25;
                c = h4 >> 26; h5 += c; h4 -= c << 26;
                c = h5 >> 25; h6 += c; h5 -= c << 25;
                c = h6 >> 26; h7 += c; h6 -= c << 26;
                c = h7 >> 25; h8 += c; h7 -= c << 25;
                c = h8 >> 26; h9 += c; h8 -= c << 26;
                c = h9 >> 25; h0 += c * 19; h9 -= c << 25;

                c = h0 >> 26; h1 += c; h0 -= c << 26;

                // Constant-time canonical reduction: if H >= 2^255 - 19, replace with H + 19 - 2^255.
                long t0 = h0 + 19;
                c = t0 >> 26; t0 &= 0x3FFFFFFL;
                long t1 = h1 + c; c = t1 >> 25; t1 &= 0x1FFFFFFL;
                long t2 = h2 + c; c = t2 >> 26; t2 &= 0x3FFFFFFL;
                long t3 = h3 + c; c = t3 >> 25; t3 &= 0x1FFFFFFL;
                long t4 = h4 + c; c = t4 >> 26; t4 &= 0x3FFFFFFL;
                long t5 = h5 + c; c = t5 >> 25; t5 &= 0x1FFFFFFL;
                long t6 = h6 + c; c = t6 >> 26; t6 &= 0x3FFFFFFL;
                long t7 = h7 + c; c = t7 >> 25; t7 &= 0x1FFFFFFL;
                long t8 = h8 + c; c = t8 >> 26; t8 &= 0x3FFFFFFL;
                long t9 = h9 + c;
                long q = t9 >> 25;
                t9 &= 0x1FFFFFFL;

                long mask = -q;
                h0 ^= mask & (h0 ^ t0);
                h1 ^= mask & (h1 ^ t1);
                h2 ^= mask & (h2 ^ t2);
                h3 ^= mask & (h3 ^ t3);
                h4 ^= mask & (h4 ^ t4);
                h5 ^= mask & (h5 ^ t5);
                h6 ^= mask & (h6 ^ t6);
                h7 ^= mask & (h7 ^ t7);
                h8 ^= mask & (h8 ^ t8);
                h9 ^= mask & (h9 ^ t9);

                ulong w0 = (ulong)h0 | ((ulong)h1 << 26) | ((ulong)h2 << 51);
                ulong w1 = ((ulong)h2 >> 13) | ((ulong)h3 << 13) | ((ulong)h4 << 38);
                ulong w2 = (ulong)h5 | ((ulong)h6 << 25) | ((ulong)h7 << 51);
                ulong w3 = ((ulong)h7 >> 13) | ((ulong)h8 << 12) | ((ulong)h9 << 38);

                WriteUInt64LE(destination, 0, w0);
                WriteUInt64LE(destination, 8, w1);
                WriteUInt64LE(destination, 16, w2);
                WriteUInt64LE(destination, 24, w3);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Fe25519 Add(in Fe25519 a, in Fe25519 b)
            {
                Fe25519 r;
                r.H0 = a.H0 + b.H0;
                r.H1 = a.H1 + b.H1;
                r.H2 = a.H2 + b.H2;
                r.H3 = a.H3 + b.H3;
                r.H4 = a.H4 + b.H4;
                r.H5 = a.H5 + b.H5;
                r.H6 = a.H6 + b.H6;
                r.H7 = a.H7 + b.H7;
                r.H8 = a.H8 + b.H8;
                r.H9 = a.H9 + b.H9;
                return r;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Fe25519 Sub(in Fe25519 a, in Fe25519 b)
            {
                Fe25519 r;
                r.H0 = a.H0 - b.H0;
                r.H1 = a.H1 - b.H1;
                r.H2 = a.H2 - b.H2;
                r.H3 = a.H3 - b.H3;
                r.H4 = a.H4 - b.H4;
                r.H5 = a.H5 - b.H5;
                r.H6 = a.H6 - b.H6;
                r.H7 = a.H7 - b.H7;
                r.H8 = a.H8 - b.H8;
                r.H9 = a.H9 - b.H9;
                return r;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static void ConditionalSwap(int swap, ref Fe25519 f, ref Fe25519 g)
            {
                long mask = -(long)(swap & 1);
                long t;
                t = mask & (f.H0 ^ g.H0); f.H0 ^= t; g.H0 ^= t;
                t = mask & (f.H1 ^ g.H1); f.H1 ^= t; g.H1 ^= t;
                t = mask & (f.H2 ^ g.H2); f.H2 ^= t; g.H2 ^= t;
                t = mask & (f.H3 ^ g.H3); f.H3 ^= t; g.H3 ^= t;
                t = mask & (f.H4 ^ g.H4); f.H4 ^= t; g.H4 ^= t;
                t = mask & (f.H5 ^ g.H5); f.H5 ^= t; g.H5 ^= t;
                t = mask & (f.H6 ^ g.H6); f.H6 ^= t; g.H6 ^= t;
                t = mask & (f.H7 ^ g.H7); f.H7 ^= t; g.H7 ^= t;
                t = mask & (f.H8 ^ g.H8); f.H8 ^= t; g.H8 ^= t;
                t = mask & (f.H9 ^ g.H9); f.H9 ^= t; g.H9 ^= t;
            }

            public static Fe25519 Mul121665(in Fe25519 f)
            {
                long h0 = f.H0 * 121665L;
                long h1 = f.H1 * 121665L;
                long h2 = f.H2 * 121665L;
                long h3 = f.H3 * 121665L;
                long h4 = f.H4 * 121665L;
                long h5 = f.H5 * 121665L;
                long h6 = f.H6 * 121665L;
                long h7 = f.H7 * 121665L;
                long h8 = f.H8 * 121665L;
                long h9 = f.H9 * 121665L;

                return CarryReduce(h0, h1, h2, h3, h4, h5, h6, h7, h8, h9);
            }

            public static Fe25519 Mul(in Fe25519 f, in Fe25519 g)
            {
                long f0 = f.H0, f1 = f.H1, f2 = f.H2, f3 = f.H3, f4 = f.H4;
                long f5 = f.H5, f6 = f.H6, f7 = f.H7, f8 = f.H8, f9 = f.H9;
                long g0 = g.H0, g1 = g.H1, g2 = g.H2, g3 = g.H3, g4 = g.H4;
                long g5 = g.H5, g6 = g.H6, g7 = g.H7, g8 = g.H8, g9 = g.H9;

                long f1_2 = 2 * f1;
                long f3_2 = 2 * f3;
                long f5_2 = 2 * f5;
                long f7_2 = 2 * f7;
                long f9_2 = 2 * f9;

                long g1_19 = 19 * g1;
                long g2_19 = 19 * g2;
                long g3_19 = 19 * g3;
                long g4_19 = 19 * g4;
                long g5_19 = 19 * g5;
                long g6_19 = 19 * g6;
                long g7_19 = 19 * g7;
                long g8_19 = 19 * g8;
                long g9_19 = 19 * g9;

                long h0 = f0 * g0 + f1_2 * g9_19 + f2 * g8_19 + f3_2 * g7_19 + f4 * g6_19 + f5_2 * g5_19 + f6 * g4_19 + f7_2 * g3_19 + f8 * g2_19 + f9_2 * g1_19;
                long h1 = f0 * g1 + f1 * g0 + f2 * g9_19 + f3 * g8_19 + f4 * g7_19 + f5 * g6_19 + f6 * g5_19 + f7 * g4_19 + f8 * g3_19 + f9 * g2_19;
                long h2 = f0 * g2 + f1_2 * g1 + f2 * g0 + f3_2 * g9_19 + f4 * g8_19 + f5_2 * g7_19 + f6 * g6_19 + f7_2 * g5_19 + f8 * g4_19 + f9_2 * g3_19;
                long h3 = f0 * g3 + f1 * g2 + f2 * g1 + f3 * g0 + f4 * g9_19 + f5 * g8_19 + f6 * g7_19 + f7 * g6_19 + f8 * g5_19 + f9 * g4_19;
                long h4 = f0 * g4 + f1_2 * g3 + f2 * g2 + f3_2 * g1 + f4 * g0 + f5_2 * g9_19 + f6 * g8_19 + f7_2 * g7_19 + f8 * g6_19 + f9_2 * g5_19;
                long h5 = f0 * g5 + f1 * g4 + f2 * g3 + f3 * g2 + f4 * g1 + f5 * g0 + f6 * g9_19 + f7 * g8_19 + f8 * g7_19 + f9 * g6_19;
                long h6 = f0 * g6 + f1_2 * g5 + f2 * g4 + f3_2 * g3 + f4 * g2 + f5_2 * g1 + f6 * g0 + f7_2 * g9_19 + f8 * g8_19 + f9_2 * g7_19;
                long h7 = f0 * g7 + f1 * g6 + f2 * g5 + f3 * g4 + f4 * g3 + f5 * g2 + f6 * g1 + f7 * g0 + f8 * g9_19 + f9 * g8_19;
                long h8 = f0 * g8 + f1_2 * g7 + f2 * g6 + f3_2 * g5 + f4 * g4 + f5_2 * g3 + f6 * g2 + f7_2 * g1 + f8 * g0 + f9_2 * g9_19;
                long h9 = f0 * g9 + f1 * g8 + f2 * g7 + f3 * g6 + f4 * g5 + f5 * g4 + f6 * g3 + f7 * g2 + f8 * g1 + f9 * g0;

                return CarryReduce(h0, h1, h2, h3, h4, h5, h6, h7, h8, h9);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static Fe25519 Square(in Fe25519 f) => Mul(in f, in f);

            private static Fe25519 SquareN(Fe25519 f, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    f = Square(in f);
                }
                return f;
            }

            /// <summary>
            /// Computes z^(2^255 - 21) mod (2^255 - 19) using the standard 254-squaring, 11-multiplication chain.
            /// </summary>
            public static Fe25519 Invert(in Fe25519 z)
            {
                Fe25519 t0 = Square(in z);          // z^2
                Fe25519 t1 = Square(in t0);         // z^4
                t1 = Square(in t1);                 // z^8
                t1 = Mul(in z, in t1);              // z^9
                t0 = Mul(in t0, in t1);             // z^11
                Fe25519 t2 = Square(in t0);         // z^22
                t1 = Mul(in t1, in t2);             // z^(2^5 - 1)
                t2 = SquareN(t1, 5);                // z^(2^10 - 2^5)
                t1 = Mul(in t2, in t1);             // z^(2^10 - 1)
                t2 = SquareN(t1, 10);               // z^(2^20 - 2^10)
                t2 = Mul(in t2, in t1);             // z^(2^20 - 1)
                Fe25519 t3 = SquareN(t2, 20);       // z^(2^40 - 2^20)
                t2 = Mul(in t3, in t2);             // z^(2^40 - 1)
                t2 = SquareN(t2, 10);               // z^(2^50 - 2^10)
                t1 = Mul(in t2, in t1);             // z^(2^50 - 1)
                t2 = SquareN(t1, 50);               // z^(2^100 - 2^50)
                t2 = Mul(in t2, in t1);             // z^(2^100 - 1)
                t3 = SquareN(t2, 100);              // z^(2^200 - 2^100)
                t2 = Mul(in t3, in t2);             // z^(2^200 - 1)
                t2 = SquareN(t2, 50);               // z^(2^250 - 2^50)
                t1 = Mul(in t2, in t1);             // z^(2^250 - 1)
                t1 = SquareN(t1, 5);                // z^(2^255 - 2^5)
                return Mul(in t1, in t0);           // z^(2^255 - 21)
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static Fe25519 CarryReduce(
                long h0, long h1, long h2, long h3, long h4,
                long h5, long h6, long h7, long h8, long h9)
            {
                long c;
                c = (h0 + (1L << 25)) >> 26; h1 += c; h0 -= c << 26;
                c = (h1 + (1L << 24)) >> 25; h2 += c; h1 -= c << 25;
                c = (h2 + (1L << 25)) >> 26; h3 += c; h2 -= c << 26;
                c = (h3 + (1L << 24)) >> 25; h4 += c; h3 -= c << 25;
                c = (h4 + (1L << 25)) >> 26; h5 += c; h4 -= c << 26;
                c = (h5 + (1L << 24)) >> 25; h6 += c; h5 -= c << 25;
                c = (h6 + (1L << 25)) >> 26; h7 += c; h6 -= c << 26;
                c = (h7 + (1L << 24)) >> 25; h8 += c; h7 -= c << 25;
                c = (h8 + (1L << 25)) >> 26; h9 += c; h8 -= c << 26;
                c = (h9 + (1L << 24)) >> 25; h0 += c * 19; h9 -= c << 25;
                c = (h0 + (1L << 25)) >> 26; h1 += c; h0 -= c << 26;

                Fe25519 r;
                r.H0 = h0; r.H1 = h1; r.H2 = h2; r.H3 = h3; r.H4 = h4;
                r.H5 = h5; r.H6 = h6; r.H7 = h7; r.H8 = h8; r.H9 = h9;
                return r;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static ulong ReadUInt64LE(ReadOnlySpan<byte> s, int offset)
            {
                return (ulong)s[offset]
                     | ((ulong)s[offset + 1] << 8)
                     | ((ulong)s[offset + 2] << 16)
                     | ((ulong)s[offset + 3] << 24)
                     | ((ulong)s[offset + 4] << 32)
                     | ((ulong)s[offset + 5] << 40)
                     | ((ulong)s[offset + 6] << 48)
                     | ((ulong)s[offset + 7] << 56);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void WriteUInt64LE(Span<byte> dst, int offset, ulong v)
            {
                dst[offset] = (byte)v;
                dst[offset + 1] = (byte)(v >> 8);
                dst[offset + 2] = (byte)(v >> 16);
                dst[offset + 3] = (byte)(v >> 24);
                dst[offset + 4] = (byte)(v >> 32);
                dst[offset + 5] = (byte)(v >> 40);
                dst[offset + 6] = (byte)(v >> 48);
                dst[offset + 7] = (byte)(v >> 56);
            }
        }
    }
}
