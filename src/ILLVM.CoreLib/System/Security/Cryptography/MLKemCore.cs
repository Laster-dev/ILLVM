#nullable enable

using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Complete NIST FIPS 203 ML-KEM (Module-Lattice-Based Key-Encapsulation Mechanism) engine
    /// supporting ML-KEM-512, ML-KEM-768, and ML-KEM-1024.
    /// Zero GC in hot paths (stack-allocated polynomials/vectors/buffers), zero CRT, zero reflection,
    /// constant-time modular arithmetic and implicit rejection.
    /// </summary>
    internal static class MLKemCore
    {
        private const int N = 256;
        private const int Q = 3329;
        private const int InvN128ModQ = 3303; // 128^-1 mod 3329
        private const int HalfQRoundUp = 1665; // ceil(3329 / 2) = Decompress_1(1)
        private const int SeedHalfSize = 32;
        private const int SeedSize = 64;
        private const int SharedSecretSize = 32;
        private const int EncodedPoly12Bytes = 384; // 32 * 12

        internal const string OidMLKem512 = "2.16.840.1.101.3.4.4.1";
        internal const string OidMLKem768 = "2.16.840.1.101.3.4.4.2";
        internal const string OidMLKem1024 = "2.16.840.1.101.3.4.4.3";

        // FIPS 203 Appendix A: zeta^{BitRev7(i)} mod 3329 for i in [0..127], zeta = 17.
        private static readonly ushort[] Zetas = new ushort[]
        {
               1, 1729, 2580, 3289, 2642,  630, 1897,  848, 1062, 1919,  193,  797, 2786, 3260,  569, 1746,
             296, 2447, 1339, 1476, 3046,   56, 2240, 1333, 1426, 2094,  535, 2882, 2393, 2879, 1974,  821,
             289,  331, 3253, 1756, 1197, 2304, 2277, 2055,  650, 1977, 2513,  632, 2865,   33, 1320, 1915,
            2319, 1435,  807,  452, 1438, 2868, 1534, 2402, 2647, 2617, 1481,  648, 2474, 3110, 1227,  910,
              17, 2761,  583, 2649, 1637,  723, 2288, 1100, 1409, 2662, 3281,  233,  756, 2156, 3015, 3050,
            1703, 1651, 2789, 1789, 1847,  952, 1461, 2687,  939, 2308, 2437, 2388,  733, 2337,  268,  641,
            1584, 2298, 2037, 3220,  375, 2549, 2090, 1645, 1063,  319, 2773,  757, 2099,  561, 2466, 2594,
            2804, 1092,  403, 1026, 1143, 2150, 2775,  886, 1722, 1212, 1874, 1029, 2110, 2935,  885, 2154
        };

        // FIPS 203 Appendix A / Algorithm 11: zeta^{2 * BitRev7(i) + 1} mod 3329 for i in [0..127].
        private static readonly ushort[] Gammas = new ushort[]
        {
              17, 3312, 2761,  568,  583, 2746, 2649,  680, 1637, 1692,  723, 2606, 2288, 1041, 1100, 2229,
            1409, 1920, 2662,  667, 3281,   48,  233, 3096,  756, 2573, 2156, 1173, 3015,  314, 3050,  279,
            1703, 1626, 1651, 1678, 2789,  540, 1789, 1540, 1847, 1482,  952, 2377, 1461, 1868, 2687,  642,
             939, 2390, 2308, 1021, 2437,  892, 2388,  941,  733, 2596, 2337,  992,  268, 3061,  641, 2688,
            1584, 1745, 2298, 1031, 2037, 1292, 3220,  109,  375, 2954, 2549,  780, 2090, 1239, 1645, 1684,
            1063, 2266,  319, 3010, 2773,  556,  757, 2572, 2099, 1230,  561, 2768, 2466,  863, 2594,  735,
            2804,  525, 1092, 2237,  403, 2926, 1026, 2303, 1143, 2186, 2150, 1179, 2775,  554,  886, 2443,
            1722, 1607, 1212, 2117, 1874, 1455, 1029, 2300, 2110, 1219, 2935,  394,  885, 2444, 2154, 1175
        };

        private readonly struct Params
        {
            public readonly int K;
            public readonly int Eta1;
            public readonly int Eta2;
            public readonly int Du;
            public readonly int Dv;
            public readonly int DkPkeBytes;
            public readonly int EkBytes;
            public readonly int DkBytes;
            public readonly int CtBytes;

            public Params(int k, int eta1, int eta2, int du, int dv)
            {
                K = k;
                Eta1 = eta1;
                Eta2 = eta2;
                Du = du;
                Dv = dv;
                DkPkeBytes = EncodedPoly12Bytes * k;
                EkBytes = DkPkeBytes + 32;
                DkBytes = DkPkeBytes + EkBytes + 64;
                CtBytes = 32 * (du * k + dv);
            }
        }

        private static bool TryGetParams(MLKemAlgorithm alg, out Params p)
        {
            switch (alg.Name)
            {
                case "ML-KEM-512":
                    p = new Params(k: 2, eta1: 3, eta2: 2, du: 10, dv: 4);
                    return true;
                case "ML-KEM-768":
                    p = new Params(k: 3, eta1: 2, eta2: 2, du: 10, dv: 4);
                    return true;
                case "ML-KEM-1024":
                    p = new Params(k: 4, eta1: 2, eta2: 2, du: 11, dv: 5);
                    return true;
                default:
                    p = default;
                    return false;
            }
        }

        private static Params GetParams(MLKemAlgorithm alg)
        {
            ArgumentNullException.ThrowIfNull(alg);
            if (!TryGetParams(alg, out Params p))
            {
                throw new CryptographicException($"Unsupported ML-KEM algorithm: '{alg.Name}'.");
            }
            return p;
        }

        internal static string GetOid(MLKemAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return algorithm.Name switch
            {
                "ML-KEM-512" => OidMLKem512,
                "ML-KEM-768" => OidMLKem768,
                "ML-KEM-1024" => OidMLKem1024,
                _ => throw new CryptographicException($"Unsupported ML-KEM algorithm: '{algorithm.Name}'.")
            };
        }

        internal static MLKemAlgorithm? TryGetAlgorithmByOid(string oid)
        {
            return oid switch
            {
                OidMLKem512 => MLKemAlgorithm.MLKem512,
                OidMLKem768 => MLKemAlgorithm.MLKem768,
                OidMLKem1024 => MLKemAlgorithm.MLKem1024,
                _ => null
            };
        }

        /// <summary>
        /// FIPS 203 Algorithm 16: ML-KEM.KeyGen_internal(d, z).
        /// </summary>
        internal static void KeyGenInternal(
            MLKemAlgorithm alg,
            ReadOnlySpan<byte> d,
            ReadOnlySpan<byte> z,
            Span<byte> ek,
            Span<byte> dk)
        {
            Params p = GetParams(alg);
            if (d.Length != SeedHalfSize)
                throw new ArgumentException("Seed d must be 32 bytes.", nameof(d));
            if (z.Length != SeedHalfSize)
                throw new ArgumentException("Seed z must be 32 bytes.", nameof(z));
            if (ek.Length != p.EkBytes)
                throw new ArgumentException("Encapsulation key buffer has invalid length.", nameof(ek));
            if (dk.Length != p.DkBytes)
                throw new ArgumentException("Decapsulation key buffer has invalid length.", nameof(dk));

            // dk = dk_PKE || ek || H(ek) || z
            Span<byte> dkPke = dk[..p.DkPkeBytes];
            KPkeKeyGen(p, d, ek, dkPke);

            ek.CopyTo(dk.Slice(p.DkPkeBytes, p.EkBytes));
            SHA3_256.HashData(ek, dk.Slice(p.DkPkeBytes + p.EkBytes, 32));
            z.CopyTo(dk.Slice(p.DkPkeBytes + p.EkBytes + 32, SeedHalfSize));
        }

        /// <summary>
        /// FIPS 203 Algorithm 19: ML-KEM.KeyGen().
        /// Generates random 64-byte seed (d || z) and derives (ek, dk).
        /// </summary>
        internal static void KeyGen(
            MLKemAlgorithm alg,
            Span<byte> seed64,
            Span<byte> ek,
            Span<byte> dk)
        {
            Params p = GetParams(alg);
            if (seed64.Length != SeedSize)
                throw new ArgumentException("Seed buffer must be 64 bytes.", nameof(seed64));
            if (ek.Length != p.EkBytes)
                throw new ArgumentException("Encapsulation key buffer has invalid length.", nameof(ek));
            if (dk.Length != p.DkBytes)
                throw new ArgumentException("Decapsulation key buffer has invalid length.", nameof(dk));

            RandomNumberGenerator.Fill(seed64);
            KeyGenInternal(alg, seed64[..SeedHalfSize], seed64[SeedHalfSize..SeedSize], ek, dk);
        }

        /// <summary>
        /// Extracts the embedded encapsulation key from a decapsulation key (dk[384*k .. 768*k + 32]).
        /// </summary>
        internal static void ExtractEkFromDk(MLKemAlgorithm alg, ReadOnlySpan<byte> dk, Span<byte> ek)
        {
            Params p = GetParams(alg);
            if (dk.Length != p.DkBytes)
                throw new CryptographicException("Invalid ML-KEM decapsulation key length.");
            if (ek.Length != p.EkBytes)
                throw new ArgumentException("Encapsulation key buffer has invalid length.", nameof(ek));

            dk.Slice(p.DkPkeBytes, p.EkBytes).CopyTo(ek);
        }

        /// <summary>
        /// FIPS 203 Section 7.2: Encapsulation key check (length + 12-bit coefficient modulus check &lt; 3329).
        /// </summary>
        internal static bool ValidateEncapsulationKey(MLKemAlgorithm alg, ReadOnlySpan<byte> ek)
        {
            ArgumentNullException.ThrowIfNull(alg);
            if (!TryGetParams(alg, out Params p))
                return false;
            if (ek.Length != p.EkBytes)
                return false;

            // Modulus check: every 12-bit encoded coefficient in t_hat[0..k-1] must be strictly < Q (3329).
            int tHatBytes = p.DkPkeBytes;
            for (int i = 0; i < tHatBytes; i += 3)
            {
                int b0 = ek[i];
                int b1 = ek[i + 1];
                int b2 = ek[i + 2];

                int d0 = b0 | ((b1 & 0x0F) << 8);
                int d1 = (b1 >> 4) | (b2 << 4);
                if (d0 >= Q || d1 >= Q)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// FIPS 203 Section 7.3: Decapsulation key check (length + H(ek) hash check).
        /// </summary>
        internal static bool ValidateDecapsulationKey(MLKemAlgorithm alg, ReadOnlySpan<byte> dk)
        {
            ArgumentNullException.ThrowIfNull(alg);
            if (!TryGetParams(alg, out Params p))
                return false;
            if (dk.Length != p.DkBytes)
                return false;

            ReadOnlySpan<byte> ek = dk.Slice(p.DkPkeBytes, p.EkBytes);
            ReadOnlySpan<byte> expectedHash = dk.Slice(p.DkPkeBytes + p.EkBytes, 32);

            Span<byte> computedHash = stackalloc byte[32];
            SHA3_256.HashData(ek, computedHash);
            return CryptographicOperations.FixedTimeEquals(computedHash, expectedHash);
        }

        /// <summary>
        /// FIPS 203 Algorithm 17: ML-KEM.Encaps_internal(ek, m).
        /// </summary>
        internal static void EncapsInternal(
            MLKemAlgorithm alg,
            ReadOnlySpan<byte> ek,
            ReadOnlySpan<byte> m32,
            Span<byte> ct,
            Span<byte> ss)
        {
            Params p = GetParams(alg);
            if (m32.Length != SeedHalfSize)
                throw new ArgumentException("Randomness m must be 32 bytes.", nameof(m32));
            if (ct.Length != p.CtBytes)
                throw new ArgumentException("Ciphertext buffer has invalid length.", nameof(ct));
            if (ss.Length != SharedSecretSize)
                throw new ArgumentException("Shared secret buffer must be 32 bytes.", nameof(ss));
            if (!ValidateEncapsulationKey(alg, ek))
                throw new CryptographicException("Invalid ML-KEM encapsulation key.");

            Span<byte> mAndH = stackalloc byte[64];
            Span<byte> kr = stackalloc byte[64];
            try
            {
                m32.CopyTo(mAndH[..32]);
                SHA3_256.HashData(ek, mAndH[32..64]);
                SHA3_512.HashData(mAndH, kr);

                KPkeEncrypt(p, ek, m32, kr[32..64], ct);
                kr[..SharedSecretSize].CopyTo(ss);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(mAndH);
                CryptographicOperations.ZeroMemory(kr);
            }
        }

        /// <summary>
        /// FIPS 203 Algorithm 20: ML-KEM.Encaps(ek).
        /// </summary>
        internal static void Encaps(
            MLKemAlgorithm alg,
            ReadOnlySpan<byte> ek,
            Span<byte> ct,
            Span<byte> ss)
        {
            Params p = GetParams(alg);
            if (ct.Length != p.CtBytes)
                throw new ArgumentException("Ciphertext buffer has invalid length.", nameof(ct));
            if (ss.Length != SharedSecretSize)
                throw new ArgumentException("Shared secret buffer must be 32 bytes.", nameof(ss));
            if (!ValidateEncapsulationKey(alg, ek))
                throw new CryptographicException("Invalid ML-KEM encapsulation key.");

            Span<byte> m32 = stackalloc byte[32];
            try
            {
                RandomNumberGenerator.Fill(m32);
                EncapsInternal(alg, ek, m32, ct, ss);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(m32);
            }
        }

        /// <summary>
        /// FIPS 203 Algorithms 18 &amp; 21: ML-KEM.Decaps(dk, c) with constant-time implicit rejection.
        /// </summary>
        internal static void Decaps(
            MLKemAlgorithm alg,
            ReadOnlySpan<byte> dk,
            ReadOnlySpan<byte> ct,
            Span<byte> ss)
        {
            Params p = GetParams(alg);
            if (ct.Length != p.CtBytes)
                throw new ArgumentException("Ciphertext has invalid length.", nameof(ct));
            if (ss.Length != SharedSecretSize)
                throw new ArgumentException("Shared secret buffer must be 32 bytes.", nameof(ss));
            if (!ValidateDecapsulationKey(alg, dk))
                throw new CryptographicException("Invalid ML-KEM decapsulation key.");

            ReadOnlySpan<byte> dkPke = dk[..p.DkPkeBytes];
            ReadOnlySpan<byte> ekPke = dk.Slice(p.DkPkeBytes, p.EkBytes);
            ReadOnlySpan<byte> h = dk.Slice(p.DkPkeBytes + p.EkBytes, 32);
            ReadOnlySpan<byte> z = dk.Slice(p.DkPkeBytes + p.EkBytes + 32, 32);

            Span<byte> mPrime = stackalloc byte[32];
            Span<byte> mAndH = stackalloc byte[64];
            Span<byte> krPrime = stackalloc byte[64];
            Span<byte> kBar = stackalloc byte[32];
            Span<byte> zAndC = stackalloc byte[32 + p.CtBytes];
            Span<byte> cPrime = stackalloc byte[p.CtBytes];

            try
            {
                // Step 5: m' <- K-PKE.Decrypt(dk_PKE, c)
                KPkeDecrypt(p, dkPke, ct, mPrime);

                // Step 6: (K', r') <- G(m' || h)
                mPrime.CopyTo(mAndH[..32]);
                h.CopyTo(mAndH[32..64]);
                SHA3_512.HashData(mAndH, krPrime);

                // Step 7: K_bar <- J(z || c) = SHAKE256(z || c, 32)
                z.CopyTo(zAndC[..32]);
                ct.CopyTo(zAndC[32..]);
                Shake256.HashData(zAndC, kBar);

                // Step 8: c' <- K-PKE.Encrypt(ek_PKE, m', r')
                KPkeEncrypt(p, ekPke, mPrime, krPrime[32..64], cPrime);

                // Steps 9-12: Constant-time comparison and implicit rejection selection
                bool valid = CryptographicOperations.FixedTimeEquals(ct, cPrime);
                byte selectMask = unchecked((byte)-(valid ? 1 : 0));
                byte rejectMask = (byte)~selectMask;

                for (int i = 0; i < SharedSecretSize; i++)
                {
                    ss[i] = (byte)((krPrime[i] & selectMask) | (kBar[i] & rejectMask));
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(mPrime);
                CryptographicOperations.ZeroMemory(mAndH);
                CryptographicOperations.ZeroMemory(krPrime);
                CryptographicOperations.ZeroMemory(kBar);
                CryptographicOperations.ZeroMemory(zAndC);
                CryptographicOperations.ZeroMemory(cPrime);
            }
        }

        // =====================================================================
        // K-PKE Core (FIPS 203 Section 5: Algorithms 13, 14, 15)
        // =====================================================================

        /// <summary>
        /// FIPS 203 Algorithm 13: K-PKE.KeyGen(d).
        /// </summary>
        private static void KPkeKeyGen(
            in Params p,
            ReadOnlySpan<byte> d,
            Span<byte> ekPke,
            Span<byte> dkPke)
        {
            int k = p.K;

            // Step 1: (rho, sigma) <- G(d || k)  [FIPS 203 domain separation byte k]
            Span<byte> dAndK = stackalloc byte[33];
            d.CopyTo(dAndK[..32]);
            dAndK[32] = (byte)k;

            Span<byte> rhoSigma = stackalloc byte[64];
            SHA3_512.HashData(dAndK, rhoSigma);
            ReadOnlySpan<byte> rho = rhoSigma[..32];
            ReadOnlySpan<byte> sigma = rhoSigma[32..64];

            Span<ushort> sHat = stackalloc ushort[k * N];
            Span<ushort> aHat = stackalloc ushort[N];
            Span<ushort> acc = stackalloc ushort[N];
            Span<ushort> prod = stackalloc ushort[N];
            Span<ushort> ePoly = stackalloc ushort[N];

            try
            {
                // Steps 8-11 & 16: Sample s[0..k-1] with N = 0..k-1, compute s_hat = NTT(s)
                for (int i = 0; i < k; i++)
                {
                    Span<ushort> si = sHat.Slice(i * N, N);
                    SamplePolyCbd(p.Eta1, sigma, (byte)i, si);
                    Ntt(si);
                    ByteEncode12(si, dkPke.Slice(i * EncodedPoly12Bytes, EncodedPoly12Bytes));
                }

                // Steps 3-7, 12-15, 17-19: For each row i, compute t_hat[i] = sum_j (A_hat[i,j] * s_hat[j]) + NTT(e[i])
                for (int i = 0; i < k; i++)
                {
                    acc.Clear();
                    for (int j = 0; j < k; j++)
                    {
                        // A_hat[i, j] = SampleNTT(rho || j || i)
                        SampleNtt(rho, (byte)j, (byte)i, aHat);
                        MultiplyNtts(aHat, sHat.Slice(j * N, N), prod);
                        PolyAddInPlace(acc, prod);
                    }

                    // e[i] uses N = k + i
                    SamplePolyCbd(p.Eta1, sigma, (byte)(k + i), ePoly);
                    Ntt(ePoly);
                    PolyAddInPlace(acc, ePoly);

                    ByteEncode12(acc, ekPke.Slice(i * EncodedPoly12Bytes, EncodedPoly12Bytes));
                }

                // Step 20: ek_PKE = ByteEncode_12(t_hat) || rho
                rho.CopyTo(ekPke.Slice(p.DkPkeBytes, 32));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(dAndK);
                CryptographicOperations.ZeroMemory(rhoSigma);
                sHat.Clear();
                aHat.Clear();
                acc.Clear();
                prod.Clear();
                ePoly.Clear();
            }
        }

        /// <summary>
        /// FIPS 203 Algorithm 14: K-PKE.Encrypt(ek_PKE, m, r).
        /// </summary>
        private static void KPkeEncrypt(
            in Params p,
            ReadOnlySpan<byte> ekPke,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> r,
            Span<byte> ct)
        {
            int k = p.K;
            ReadOnlySpan<byte> rho = ekPke.Slice(p.DkPkeBytes, 32);

            Span<ushort> yHat = stackalloc ushort[k * N];
            Span<ushort> aHat = stackalloc ushort[N];
            Span<ushort> acc = stackalloc ushort[N];
            Span<ushort> prod = stackalloc ushort[N];
            Span<ushort> noise = stackalloc ushort[N];
            Span<ushort> tHatI = stackalloc ushort[N];

            try
            {
                // Steps 9-12 & 18: Sample y[0..k-1] with N = 0..k-1, compute y_hat = NTT(y)
                for (int i = 0; i < k; i++)
                {
                    Span<ushort> yi = yHat.Slice(i * N, N);
                    SamplePolyCbd(p.Eta1, r, (byte)i, yi);
                    Ntt(yi);
                }

                // Steps 13-16, 19, 22: u[i] = InvNTT(sum_j A_hat[j, i] * y_hat[j]) + e1[i], encode into c1
                int uPolyBytes = 32 * p.Du;
                for (int i = 0; i < k; i++)
                {
                    acc.Clear();
                    for (int j = 0; j < k; j++)
                    {
                        // (A_hat^T)[i, j] = A_hat[j, i] = SampleNTT(rho || i || j)
                        SampleNtt(rho, (byte)i, (byte)j, aHat);
                        MultiplyNtts(aHat, yHat.Slice(j * N, N), prod);
                        PolyAddInPlace(acc, prod);
                    }

                    InvNtt(acc);

                    // e1[i] uses N = k + i with eta2
                    SamplePolyCbd(p.Eta2, r, (byte)(k + i), noise);
                    PolyAddInPlace(acc, noise);

                    CompressAndEncode(acc, p.Du, ct.Slice(i * uPolyBytes, uPolyBytes));
                }

                // Steps 17, 20, 21, 23: v = InvNTT(t_hat^T * y_hat) + e2 + Decompress_1(ByteDecode_1(m))
                acc.Clear();
                for (int i = 0; i < k; i++)
                {
                    ByteDecode12(ekPke.Slice(i * EncodedPoly12Bytes, EncodedPoly12Bytes), tHatI);
                    MultiplyNtts(tHatI, yHat.Slice(i * N, N), prod);
                    PolyAddInPlace(acc, prod);
                }

                InvNtt(acc);

                // e2 uses N = 2*k with eta2
                SamplePolyCbd(p.Eta2, r, (byte)(2 * k), noise);
                PolyAddInPlace(acc, noise);

                // mu = Decompress_1(ByteDecode_1(m))
                Decompress1FromBytes(m, noise);
                PolyAddInPlace(acc, noise);

                CompressAndEncode(acc, p.Dv, ct.Slice(k * uPolyBytes, 32 * p.Dv));
            }
            finally
            {
                yHat.Clear();
                aHat.Clear();
                acc.Clear();
                prod.Clear();
                noise.Clear();
                tHatI.Clear();
            }
        }

        /// <summary>
        /// FIPS 203 Algorithm 15: K-PKE.Decrypt(dk_PKE, c).
        /// </summary>
        private static void KPkeDecrypt(
            in Params p,
            ReadOnlySpan<byte> dkPke,
            ReadOnlySpan<byte> ct,
            Span<byte> m)
        {
            int k = p.K;
            int uPolyBytes = 32 * p.Du;

            Span<ushort> uPoly = stackalloc ushort[N];
            Span<ushort> sPoly = stackalloc ushort[N];
            Span<ushort> prod = stackalloc ushort[N];
            Span<ushort> acc = stackalloc ushort[N];
            Span<ushort> vPoly = stackalloc ushort[N];

            try
            {
                acc.Clear();
                for (int i = 0; i < k; i++)
                {
                    DecodeAndDecompress(ct.Slice(i * uPolyBytes, uPolyBytes), p.Du, uPoly);
                    Ntt(uPoly);
                    ByteDecode12(dkPke.Slice(i * EncodedPoly12Bytes, EncodedPoly12Bytes), sPoly);
                    MultiplyNtts(sPoly, uPoly, prod);
                    PolyAddInPlace(acc, prod);
                }

                InvNtt(acc);

                DecodeAndDecompress(ct.Slice(k * uPolyBytes, 32 * p.Dv), p.Dv, vPoly);
                PolySubInPlace(vPoly, acc); // w = v' - InvNTT(s_hat^T * NTT(u'))

                Compress1ToBytes(vPoly, m);
            }
            finally
            {
                uPoly.Clear();
                sPoly.Clear();
                prod.Clear();
                acc.Clear();
                vPoly.Clear();
            }
        }

        // =====================================================================
        // Modular Arithmetic (Constant-Time, q = 3329)
        // =====================================================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int AddQ(int a, int b)
        {
            int s = a + b - Q;
            return s + ((s >> 31) & Q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int SubQ(int a, int b)
        {
            int d = a - b;
            return d + ((d >> 31) & Q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ModQ(uint x)
        {
            // Barrett reduction valid for all x <= 2^31: floor(2^32 / 3329) = 1290167.
            uint t = (uint)(((ulong)x * 1290167UL) >> 32);
            int r = (int)(x - t * (uint)Q);
            int d = r - Q;
            return d + ((d >> 31) & Q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int MulQ(int a, int b)
        {
            return ModQ((uint)(a * b));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Reduce12BitModQ(int v)
        {
            // v in [0..4095], Q = 3329, so v < 2*Q
            int d = v - Q;
            return d + ((d >> 31) & Q);
        }

        private static void PolyAddInPlace(Span<ushort> dst, ReadOnlySpan<ushort> src)
        {
            for (int i = 0; i < N; i++)
            {
                dst[i] = (ushort)AddQ(dst[i], src[i]);
            }
        }

        private static void PolySubInPlace(Span<ushort> dst, ReadOnlySpan<ushort> src)
        {
            for (int i = 0; i < N; i++)
            {
                dst[i] = (ushort)SubQ(dst[i], src[i]);
            }
        }

        // =====================================================================
        // NTT, invNTT, MultiplyNTTs (FIPS 203 Algorithms 9, 10, 11, 12)
        // =====================================================================

        /// <summary>
        /// FIPS 203 Algorithm 9: NTT(f) in-place.
        /// </summary>
        private static void Ntt(Span<ushort> f)
        {
            ushort[] zetas = Zetas;
            int i = 1;
            for (int len = 128; len >= 2; len >>= 1)
            {
                for (int start = 0; start < N; start += len << 1)
                {
                    int zeta = zetas[i++];
                    for (int j = start; j < start + len; j++)
                    {
                        int t = MulQ(zeta, f[j + len]);
                        int fj = f[j];
                        f[j + len] = (ushort)SubQ(fj, t);
                        f[j] = (ushort)AddQ(fj, t);
                    }
                }
            }
        }

        /// <summary>
        /// FIPS 203 Algorithm 10: NTT^-1(f_hat) in-place.
        /// </summary>
        private static void InvNtt(Span<ushort> f)
        {
            ushort[] zetas = Zetas;
            int i = 127;
            for (int len = 2; len <= 128; len <<= 1)
            {
                for (int start = 0; start < N; start += len << 1)
                {
                    int zeta = zetas[i--];
                    for (int j = start; j < start + len; j++)
                    {
                        int t = f[j];
                        int fjLen = f[j + len];
                        f[j] = (ushort)AddQ(t, fjLen);
                        f[j + len] = (ushort)MulQ(zeta, SubQ(fjLen, t));
                    }
                }
            }

            for (int j = 0; j < N; j++)
            {
                f[j] = (ushort)MulQ(f[j], InvN128ModQ);
            }
        }

        /// <summary>
        /// FIPS 203 Algorithms 11 &amp; 12: MultiplyNTTs(f_hat, g_hat) using BaseCaseMultiply.
        /// </summary>
        private static void MultiplyNtts(ReadOnlySpan<ushort> fHat, ReadOnlySpan<ushort> gHat, Span<ushort> hHat)
        {
            ushort[] gammas = Gammas;
            for (int i = 0; i < 128; i++)
            {
                int idx = i << 1;
                int a0 = fHat[idx];
                int a1 = fHat[idx + 1];
                int b0 = gHat[idx];
                int b1 = gHat[idx + 1];
                int gamma = gammas[i];

                // c0 = (a0*b0 + a1*b1*gamma) mod q
                // c1 = (a0*b1 + a1*b0) mod q
                int a1b1 = MulQ(a1, b1);
                uint c0Raw = (uint)(a0 * b0) + (uint)(a1b1 * gamma);
                uint c1Raw = (uint)(a0 * b1 + a1 * b0);

                hHat[idx] = (ushort)ModQ(c0Raw);
                hHat[idx + 1] = (ushort)ModQ(c1Raw);
            }
        }

        // =====================================================================
        // Sampling (FIPS 203 Algorithms 7 & 8)
        // =====================================================================

        /// <summary>
        /// FIPS 203 Algorithm 7: SampleNTT(rho || col || row) using SHAKE128.
        /// </summary>
        private static void SampleNtt(ReadOnlySpan<byte> rho, byte col, byte row, Span<ushort> aHat)
        {
            Span<byte> seed = stackalloc byte[34];
            rho.CopyTo(seed);
            seed[32] = col;
            seed[33] = row;

            // 4 SHAKE128 rate blocks (672 bytes = 448 12-bit candidates, expected ~364 accepted;
            // failure probability < 10^-39, with unbounded streaming fallback below).
            Span<byte> buf = stackalloc byte[672];
            Shake128.HashData(seed, buf);

            int j = 0;
            for (int offset = 0; offset + 3 <= buf.Length && j < N; offset += 3)
            {
                int b0 = buf[offset];
                int b1 = buf[offset + 1];
                int b2 = buf[offset + 2];

                int d1 = b0 | ((b1 & 0x0F) << 8);
                int d2 = (b1 >> 4) | (b2 << 4);

                if (d1 < Q)
                {
                    aHat[j++] = (ushort)d1;
                }

                if (d2 < Q && j < N)
                {
                    aHat[j++] = (ushort)d2;
                }
            }

            if (j < N)
            {
                using Shake128 xof = new Shake128();
                xof.AppendData(seed);
                xof.Read(buf); // advance past already-consumed 672 bytes
                Span<byte> block = stackalloc byte[168]; // 56 * 3 bytes (exact SHAKE128 rate)
                while (j < N)
                {
                    xof.Read(block);
                    for (int offset = 0; offset < block.Length && j < N; offset += 3)
                    {
                        int d1 = block[offset] | ((block[offset + 1] & 0x0F) << 8);
                        int d2 = (block[offset + 1] >> 4) | (block[offset + 2] << 4);
                        if (d1 < Q)
                        {
                            aHat[j++] = (ushort)d1;
                        }
                        if (d2 < Q && j < N)
                        {
                            aHat[j++] = (ushort)d2;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// FIPS 203 Algorithm 8: SamplePolyCBD_eta(PRF_eta(sigma, nonce)) using SHAKE256.
        /// </summary>
        private static void SamplePolyCbd(int eta, ReadOnlySpan<byte> sigma, byte nonce, Span<ushort> f)
        {
            Span<byte> input = stackalloc byte[33];
            sigma.CopyTo(input);
            input[32] = nonce;

            Span<byte> prfBuf = stackalloc byte[192]; // max 64 * 3 = 192
            Span<byte> bytes = prfBuf[..(64 * eta)];
            Shake256.HashData(input, bytes);

            if (eta == 2)
            {
                for (int i = 0; i < 128; i++)
                {
                    int b = bytes[i];
                    int x0 = (b & 1) + ((b >> 1) & 1);
                    int y0 = ((b >> 2) & 1) + ((b >> 3) & 1);
                    f[2 * i] = (ushort)SubQ(x0, y0);

                    int x1 = ((b >> 4) & 1) + ((b >> 5) & 1);
                    int y1 = ((b >> 6) & 1) + ((b >> 7) & 1);
                    f[2 * i + 1] = (ushort)SubQ(x1, y1);
                }
            }
            else
            {
                // eta == 3
                for (int i = 0; i < 64; i++)
                {
                    int o = 3 * i;
                    uint t = (uint)bytes[o] | ((uint)bytes[o + 1] << 8) | ((uint)bytes[o + 2] << 16);
                    for (int j = 0; j < 4; j++)
                    {
                        uint v = (t >> (6 * j)) & 0x3Fu;
                        int x = (int)((v & 1u) + ((v >> 1) & 1u) + ((v >> 2) & 1u));
                        int y = (int)(((v >> 3) & 1u) + ((v >> 4) & 1u) + ((v >> 5) & 1u));
                        f[4 * i + j] = (ushort)SubQ(x, y);
                    }
                }
            }

            CryptographicOperations.ZeroMemory(input);
            CryptographicOperations.ZeroMemory(bytes);
        }

        // =====================================================================
        // Compression, Decompression, ByteEncode_d, ByteDecode_d (FIPS 203 Sec 4.2.1)
        // =====================================================================

        /// <summary>
        /// Constant-time Compress_d(x) = round((2^d / q) * x) mod 2^d for x in [0..3328], d in {1, 4, 5, 10, 11}.
        /// Exact because q = 3329 is odd and ceil(2^36 / 3329) = 20642679 gives exact quotient for all numerators &lt;= 6,817,408.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CompressD(int x, int d)
        {
            ulong num = (ulong)((x << d) + 1664);
            return (int)((num * 20642679UL) >> 36) & ((1 << d) - 1);
        }

        /// <summary>
        /// Constant-time Decompress_d(y) = round((q / 2^d) * y) for y in [0..2^d - 1], d in {1, 4, 5, 10, 11}.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ushort DecompressD(int y, int d)
        {
            return (ushort)((Q * y + (1 << (d - 1))) >> d);
        }

        private static void Decompress1FromBytes(ReadOnlySpan<byte> msg, Span<ushort> f)
        {
            for (int i = 0; i < 32; i++)
            {
                int b = msg[i];
                int baseIdx = i << 3;
                for (int j = 0; j < 8; j++)
                {
                    int bit = (b >> j) & 1;
                    f[baseIdx + j] = (ushort)(-bit & HalfQRoundUp);
                }
            }
        }

        private static void Compress1ToBytes(ReadOnlySpan<ushort> f, Span<byte> msg)
        {
            for (int i = 0; i < 32; i++)
            {
                int baseIdx = i << 3;
                int b = 0;
                for (int j = 0; j < 8; j++)
                {
                    b |= CompressD(f[baseIdx + j], 1) << j;
                }
                msg[i] = (byte)b;
            }
        }

        private static void ByteEncode12(ReadOnlySpan<ushort> f, Span<byte> dst)
        {
            for (int i = 0; i < 128; i++)
            {
                int t0 = f[2 * i];
                int t1 = f[2 * i + 1];
                int o = 3 * i;
                dst[o] = (byte)t0;
                dst[o + 1] = (byte)((t0 >> 8) | (t1 << 4));
                dst[o + 2] = (byte)(t1 >> 4);
            }
        }

        private static void ByteDecode12(ReadOnlySpan<byte> src, Span<ushort> f)
        {
            for (int i = 0; i < 128; i++)
            {
                int o = 3 * i;
                int b0 = src[o];
                int b1 = src[o + 1];
                int b2 = src[o + 2];
                f[2 * i] = (ushort)Reduce12BitModQ(b0 | ((b1 & 0x0F) << 8));
                f[2 * i + 1] = (ushort)Reduce12BitModQ((b1 >> 4) | (b2 << 4));
            }
        }

        private static void CompressAndEncode(ReadOnlySpan<ushort> f, int d, Span<byte> dst)
        {
            switch (d)
            {
                case 4:
                    for (int i = 0; i < 128; i++)
                    {
                        int t0 = CompressD(f[2 * i], 4);
                        int t1 = CompressD(f[2 * i + 1], 4);
                        dst[i] = (byte)(t0 | (t1 << 4));
                    }
                    break;

                case 5:
                    for (int i = 0; i < 32; i++)
                    {
                        int baseIdx = i << 3;
                        int t0 = CompressD(f[baseIdx], 5);
                        int t1 = CompressD(f[baseIdx + 1], 5);
                        int t2 = CompressD(f[baseIdx + 2], 5);
                        int t3 = CompressD(f[baseIdx + 3], 5);
                        int t4 = CompressD(f[baseIdx + 4], 5);
                        int t5 = CompressD(f[baseIdx + 5], 5);
                        int t6 = CompressD(f[baseIdx + 6], 5);
                        int t7 = CompressD(f[baseIdx + 7], 5);

                        int o = 5 * i;
                        dst[o] = (byte)(t0 | (t1 << 5));
                        dst[o + 1] = (byte)((t1 >> 3) | (t2 << 2) | (t3 << 7));
                        dst[o + 2] = (byte)((t3 >> 1) | (t4 << 4));
                        dst[o + 3] = (byte)((t4 >> 4) | (t5 << 1) | (t6 << 6));
                        dst[o + 4] = (byte)((t6 >> 2) | (t7 << 3));
                    }
                    break;

                case 10:
                    for (int i = 0; i < 64; i++)
                    {
                        int baseIdx = i << 2;
                        int t0 = CompressD(f[baseIdx], 10);
                        int t1 = CompressD(f[baseIdx + 1], 10);
                        int t2 = CompressD(f[baseIdx + 2], 10);
                        int t3 = CompressD(f[baseIdx + 3], 10);

                        int o = 5 * i;
                        dst[o] = (byte)t0;
                        dst[o + 1] = (byte)((t0 >> 8) | (t1 << 2));
                        dst[o + 2] = (byte)((t1 >> 6) | (t2 << 4));
                        dst[o + 3] = (byte)((t2 >> 4) | (t3 << 6));
                        dst[o + 4] = (byte)(t3 >> 2);
                    }
                    break;

                case 11:
                    for (int i = 0; i < 32; i++)
                    {
                        int baseIdx = i << 3;
                        int t0 = CompressD(f[baseIdx], 11);
                        int t1 = CompressD(f[baseIdx + 1], 11);
                        int t2 = CompressD(f[baseIdx + 2], 11);
                        int t3 = CompressD(f[baseIdx + 3], 11);
                        int t4 = CompressD(f[baseIdx + 4], 11);
                        int t5 = CompressD(f[baseIdx + 5], 11);
                        int t6 = CompressD(f[baseIdx + 6], 11);
                        int t7 = CompressD(f[baseIdx + 7], 11);

                        int o = 11 * i;
                        dst[o] = (byte)t0;
                        dst[o + 1] = (byte)((t0 >> 8) | (t1 << 3));
                        dst[o + 2] = (byte)((t1 >> 5) | (t2 << 6));
                        dst[o + 3] = (byte)(t2 >> 2);
                        dst[o + 4] = (byte)((t2 >> 10) | (t3 << 1));
                        dst[o + 5] = (byte)((t3 >> 7) | (t4 << 4));
                        dst[o + 6] = (byte)((t4 >> 4) | (t5 << 7));
                        dst[o + 7] = (byte)(t5 >> 1);
                        dst[o + 8] = (byte)((t5 >> 9) | (t6 << 2));
                        dst[o + 9] = (byte)((t6 >> 6) | (t7 << 5));
                        dst[o + 10] = (byte)(t7 >> 3);
                    }
                    break;

                default:
                    throw new CryptographicException($"Unsupported ML-KEM compression bit width: {d}.");
            }
        }

        private static void DecodeAndDecompress(ReadOnlySpan<byte> src, int d, Span<ushort> f)
        {
            switch (d)
            {
                case 4:
                    for (int i = 0; i < 128; i++)
                    {
                        int b = src[i];
                        f[2 * i] = DecompressD(b & 0x0F, 4);
                        f[2 * i + 1] = DecompressD(b >> 4, 4);
                    }
                    break;

                case 5:
                    for (int i = 0; i < 32; i++)
                    {
                        int o = 5 * i;
                        int b0 = src[o];
                        int b1 = src[o + 1];
                        int b2 = src[o + 2];
                        int b3 = src[o + 3];
                        int b4 = src[o + 4];

                        int baseIdx = i << 3;
                        f[baseIdx] = DecompressD(b0 & 0x1F, 5);
                        f[baseIdx + 1] = DecompressD(((b0 >> 5) | (b1 << 3)) & 0x1F, 5);
                        f[baseIdx + 2] = DecompressD((b1 >> 2) & 0x1F, 5);
                        f[baseIdx + 3] = DecompressD(((b1 >> 7) | (b2 << 1)) & 0x1F, 5);
                        f[baseIdx + 4] = DecompressD(((b2 >> 4) | (b3 << 4)) & 0x1F, 5);
                        f[baseIdx + 5] = DecompressD((b3 >> 1) & 0x1F, 5);
                        f[baseIdx + 6] = DecompressD(((b3 >> 6) | (b4 << 2)) & 0x1F, 5);
                        f[baseIdx + 7] = DecompressD((b4 >> 3) & 0x1F, 5);
                    }
                    break;

                case 10:
                    for (int i = 0; i < 64; i++)
                    {
                        int o = 5 * i;
                        int b0 = src[o];
                        int b1 = src[o + 1];
                        int b2 = src[o + 2];
                        int b3 = src[o + 3];
                        int b4 = src[o + 4];

                        int baseIdx = i << 2;
                        f[baseIdx] = DecompressD((b0 | (b1 << 8)) & 0x3FF, 10);
                        f[baseIdx + 1] = DecompressD(((b1 >> 2) | (b2 << 6)) & 0x3FF, 10);
                        f[baseIdx + 2] = DecompressD(((b2 >> 4) | (b3 << 4)) & 0x3FF, 10);
                        f[baseIdx + 3] = DecompressD(((b3 >> 6) | (b4 << 2)) & 0x3FF, 10);
                    }
                    break;

                case 11:
                    for (int i = 0; i < 32; i++)
                    {
                        int o = 11 * i;
                        int b0 = src[o];
                        int b1 = src[o + 1];
                        int b2 = src[o + 2];
                        int b3 = src[o + 3];
                        int b4 = src[o + 4];
                        int b5 = src[o + 5];
                        int b6 = src[o + 6];
                        int b7 = src[o + 7];
                        int b8 = src[o + 8];
                        int b9 = src[o + 9];
                        int b10 = src[o + 10];

                        int baseIdx = i << 3;
                        f[baseIdx] = DecompressD((b0 | (b1 << 8)) & 0x7FF, 11);
                        f[baseIdx + 1] = DecompressD(((b1 >> 3) | (b2 << 5)) & 0x7FF, 11);
                        f[baseIdx + 2] = DecompressD(((b2 >> 6) | (b3 << 2) | (b4 << 10)) & 0x7FF, 11);
                        f[baseIdx + 3] = DecompressD(((b4 >> 1) | (b5 << 7)) & 0x7FF, 11);
                        f[baseIdx + 4] = DecompressD(((b5 >> 4) | (b6 << 4)) & 0x7FF, 11);
                        f[baseIdx + 5] = DecompressD(((b6 >> 7) | (b7 << 1) | (b8 << 9)) & 0x7FF, 11);
                        f[baseIdx + 6] = DecompressD(((b8 >> 2) | (b9 << 6)) & 0x7FF, 11);
                        f[baseIdx + 7] = DecompressD(((b9 >> 5) | (b10 << 3)) & 0x7FF, 11);
                    }
                    break;

                default:
                    throw new CryptographicException($"Unsupported ML-KEM compression bit width: {d}.");
            }
        }
    }
}
