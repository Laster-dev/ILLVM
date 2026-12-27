#nullable enable

using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Complete NIST FIPS 204 ML-DSA (Module-Lattice-Based Digital Signature Algorithm) implementation
    /// supporting ML-DSA-44, ML-DSA-65, and ML-DSA-87 in Pure, ExternalMu, and Pre-Hash (HashML-DSA) modes.
    /// Zero GC in hot loops, zero CRT, zero reflection.
    /// </summary>
    internal static class MLDsaCore
    {
        private const int Q = 8380417; // 2^23 - 2^13 + 1
        private const int HalfQ = (Q - 1) >> 1; // 4190208
        private const int N = 256;
        private const int D = 13;
        private const int HalfPow2D = 1 << (D - 1); // 4096
        private const int Pow2D = 1 << D; // 8192
        private const int InvN = 8347681; // 256^(-1) mod Q

        private const int SeedBytes = 32;
        private const int RhoBytes = 32;
        private const int KBytes = 32;
        private const int TrBytes = 64;
        private const int MuBytes = 64;
        private const int RndBytes = 32;
        private const int PolyT1PackedBytes = 320; // 256 * 10 / 8
        private const int PolyT0PackedBytes = 416; // 256 * 13 / 8

        private const int Shake128Rate = 168;
        private const int Shake256Rate = 136;

        internal const string OidMLDsa44 = "2.16.840.1.101.3.4.3.17";
        internal const string OidMLDsa65 = "2.16.840.1.101.3.4.3.18";
        internal const string OidMLDsa87 = "2.16.840.1.101.3.4.3.19";

        /// <summary>
        /// Exact FIPS 204 Appendix B NTT twiddle factor table:
        /// Zetas[i] = 1753^(BitRev8(i)) mod 8380417 for i = 0..255.
        /// </summary>
        private static readonly int[] Zetas = new int[]
        {
                  1, 4808194, 3765607, 3761513, 5178923, 5496691, 5234739, 5178987,
            7778734, 3542485, 2682288, 2129892, 3764867, 7375178,  557458, 7159240,
            5010068, 4317364, 2663378, 6705802, 4855975, 7946292,  676590, 7044481,
            5152541, 1714295, 2453983, 1460718, 7737789, 4795319, 2815639, 2283733,
            3602218, 3182878, 2740543, 4793971, 5269599, 2101410, 3704823, 1159875,
             394148,  928749, 1095468, 4874037, 2071829, 4361428, 3241972, 2156050,
            3415069, 1759347, 7562881, 4805951, 3756790, 6444618, 6663429, 4430364,
            5483103, 3192354,  556856, 3870317, 2917338, 1853806, 3345963, 1858416,
            3073009, 1277625, 5744944, 3852015, 4183372, 5157610, 5258977, 8106357,
            2508980, 2028118, 1937570, 4564692, 2811291, 5396636, 7270901, 4158088,
            1528066,  482649, 1148858, 5418153, 7814814,  169688, 2462444, 5046034,
            4213992, 4892034, 1987814, 5183169, 1736313,  235407, 5130263, 3258457,
            5801164, 1787943, 5989328, 6125690, 3482206, 4197502, 7080401, 6018354,
            7062739, 2461387, 3035980,  621164, 3901472, 7153756, 2925816, 3374250,
            1356448, 5604662, 2683270, 5601629, 4912752, 2312838, 7727142, 7921254,
             348812, 8052569, 1011223, 6026202, 4561790, 6458164, 6143691, 1744507,
               1753, 6444997, 5720892, 6924527, 2660408, 6600190, 8321269, 2772600,
            1182243,   87208,  636927, 4415111, 4423672, 6084020, 5095502, 4663471,
            8352605,  822541, 1009365, 5926272, 6400920, 1596822, 4423473, 4620952,
            6695264, 4969849, 2678278, 4611469, 4829411,  635956, 8129971, 5925040,
            4234153, 6607829, 2192938, 6653329, 2387513, 4768667, 8111961, 5199961,
            3747250, 2296099, 1239911, 4541938, 3195676, 2642980, 1254190, 8368000,
            2998219,  141835, 8291116, 2513018, 7025525,  613238, 7070156, 6161950,
            7921677, 6458423, 4040196, 4908348, 2039144, 6500539, 7561656, 6201452,
            6757063, 2105286, 6006015, 6346610,  586241, 7200804,  527981, 5637006,
            6903432, 1994046, 2491325, 6987258,  507927, 7192532, 7655613, 6545891,
            5346675, 8041997, 2647994, 3009748, 5767564, 4148469,  749577, 4357667,
            3980599, 2569011, 6764887, 1723229, 1665318, 2028038, 1163598, 5011144,
            3994671, 8368538, 7009900, 3020393, 3363542,  214880,  545376, 7609976,
            3105558, 7277073,  508145, 7826699,  860144, 3430436,  140244, 6866265,
            6195333, 3123762, 2358373, 6187330, 5365997, 6663603, 2926054, 7987710,
            8077412, 3531229, 4405932, 4606686, 1900052, 7598542, 1054478, 7648983
        };

        private readonly struct Params
        {
            public readonly string Oid;
            public readonly int K;
            public readonly int L;
            public readonly int Eta;
            public readonly int Tau;
            public readonly int Beta;
            public readonly int Gamma1;
            public readonly int Gamma2;
            public readonly int Omega;
            public readonly int CTildeBytes; // lambda / 4
            public readonly int PolyEtaPackedBytes;
            public readonly int PolyZPackedBytes;
            public readonly int PolyW1PackedBytes;
            public readonly int PkBytes;
            public readonly int SkBytes;
            public readonly int SigBytes;

            public Params(
                string oid,
                int k,
                int l,
                int eta,
                int tau,
                int gamma1,
                int gamma2,
                int omega,
                int lambda)
            {
                Oid = oid;
                K = k;
                L = l;
                Eta = eta;
                Tau = tau;
                Beta = tau * eta;
                Gamma1 = gamma1;
                Gamma2 = gamma2;
                Omega = omega;
                CTildeBytes = lambda >> 2;
                PolyEtaPackedBytes = eta == 2 ? 96 : 128;
                PolyZPackedBytes = gamma1 == (1 << 17) ? 576 : 640;
                PolyW1PackedBytes = gamma2 == ((Q - 1) / 88) ? 192 : 128;
                PkBytes = RhoBytes + k * PolyT1PackedBytes;
                SkBytes = RhoBytes + KBytes + TrBytes + (l + k) * PolyEtaPackedBytes + k * PolyT0PackedBytes;
                SigBytes = CTildeBytes + l * PolyZPackedBytes + omega + k;
            }
        }

        private static Params GetParams(MLDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return algorithm.Name switch
            {
                "ML-DSA-44" => new Params(OidMLDsa44, k: 4, l: 4, eta: 2, tau: 39, gamma1: 1 << 17, gamma2: (Q - 1) / 88, omega: 80, lambda: 128),
                "ML-DSA-65" => new Params(OidMLDsa65, k: 6, l: 5, eta: 4, tau: 49, gamma1: 1 << 19, gamma2: (Q - 1) / 32, omega: 55, lambda: 192),
                "ML-DSA-87" => new Params(OidMLDsa87, k: 8, l: 7, eta: 2, tau: 60, gamma1: 1 << 19, gamma2: (Q - 1) / 32, omega: 75, lambda: 256),
                _ => throw new CryptographicException($"Unsupported ML-DSA algorithm: '{algorithm.Name}'.")
            };
        }

        // =====================================================================
        // Public internal contract
        // =====================================================================

        internal static string GetOid(MLDsaAlgorithm algorithm) => GetParams(algorithm).Oid;

        internal static MLDsaAlgorithm? TryGetAlgorithmByOid(string oid)
        {
            return oid switch
            {
                OidMLDsa44 => MLDsaAlgorithm.MLDsa44,
                OidMLDsa65 => MLDsaAlgorithm.MLDsa65,
                OidMLDsa87 => MLDsaAlgorithm.MLDsa87,
                _ => null
            };
        }

        /// <summary>
        /// FIPS 204 Algorithm 6: ML-DSA.KeyGen_internal(xi).
        /// Deterministically generates (pk, sk) from a 32-byte seed.
        /// </summary>
        internal static void KeyGenInternal(MLDsaAlgorithm alg, ReadOnlySpan<byte> seed32, Span<byte> pk, Span<byte> sk)
        {
            Params p = GetParams(alg);
            if (seed32.Length != SeedBytes)
                throw new ArgumentException("ML-DSA seed must be 32 bytes.", nameof(seed32));
            if (pk.Length < p.PkBytes)
                throw new ArgumentException("Public key buffer is too small.", nameof(pk));
            if (sk.Length < p.SkBytes)
                throw new ArgumentException("Private key buffer is too small.", nameof(sk));

            Span<byte> seedInput = stackalloc byte[SeedBytes + 2];
            Span<byte> expanded = stackalloc byte[128];
            int[] s1 = new int[p.L * N];
            int[] s2 = new int[p.K * N];
            int[] s1Hat = new int[p.L * N];
            int[] t1 = new int[p.K * N];
            int[] t0 = new int[p.K * N];

            try
            {
                // (rho, rho', K) <- H(xi || IntegerToBytes(k, 1) || IntegerToBytes(l, 1), 128)
                seed32.CopyTo(seedInput);
                seedInput[SeedBytes] = (byte)p.K;
                seedInput[SeedBytes + 1] = (byte)p.L;
                Keccak1600.SpongeHash(seedInput, expanded, Shake256Rate, 0x1F);

                ReadOnlySpan<byte> rho = expanded.Slice(0, RhoBytes);
                ReadOnlySpan<byte> rhoPrime = expanded.Slice(RhoBytes, 64);
                ReadOnlySpan<byte> keyK = expanded.Slice(RhoBytes + 64, KBytes);

                // (s1, s2) <- ExpandS(rho')
                ExpandS(in p, rhoPrime, s1, s2);

                // s1Hat = NTT(s1)
                for (int i = 0; i < p.L; i++)
                {
                    Span<int> src = s1.AsSpan(i * N, N);
                    Span<int> dst = s1Hat.AsSpan(i * N, N);
                    for (int j = 0; j < N; j++)
                        dst[j] = ReducePositive(src[j]);
                    Ntt(dst);
                }

                // t = NTT^-1(ExpandA(rho) * s1Hat) + s2, then (t1, t0) = Power2Round(t)
                Span<int> aPoly = stackalloc int[N];
                Span<int> acc = stackalloc int[N];
                for (int r = 0; r < p.K; r++)
                {
                    acc.Clear();
                    for (int s = 0; s < p.L; s++)
                    {
                        SampleMatrixEntry(rho, (byte)s, (byte)r, aPoly);
                        PointwiseMulAccumulate(acc, aPoly, s1Hat.AsSpan(s * N, N));
                    }

                    InvNtt(acc);

                    Span<int> s2Row = s2.AsSpan(r * N, N);
                    Span<int> t1Row = t1.AsSpan(r * N, N);
                    Span<int> t0Row = t0.AsSpan(r * N, N);
                    for (int j = 0; j < N; j++)
                    {
                        int tj = acc[j] + s2Row[j];
                        if (tj < 0) tj += Q;
                        else if (tj >= Q) tj -= Q;
                        Power2Round(tj, out t1Row[j], out t0Row[j]);
                    }
                }

                // pk <- pkEncode(rho, t1)
                Span<byte> pkSlice = pk.Slice(0, p.PkBytes);
                PkEncode(in p, rho, t1, pkSlice);

                // tr <- H(pk, 64)
                Span<byte> tr = stackalloc byte[TrBytes];
                Keccak1600.SpongeHash(pkSlice, tr, Shake256Rate, 0x1F);

                // sk <- skEncode(rho, K, tr, s1, s2, t0)
                SkEncode(in p, rho, keyK, tr, s1, s2, t0, sk.Slice(0, p.SkBytes));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(seedInput);
                CryptographicOperations.ZeroMemory(expanded);
                Array.Clear(s1);
                Array.Clear(s2);
                Array.Clear(s1Hat);
                Array.Clear(t0);
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 1: ML-DSA.KeyGen().
        /// Generates a fresh 32-byte random seed and derives (pk, sk).
        /// </summary>
        internal static void KeyGen(MLDsaAlgorithm alg, Span<byte> seed32, Span<byte> pk, Span<byte> sk)
        {
            ArgumentNullException.ThrowIfNull(alg);
            if (seed32.Length != SeedBytes)
                throw new ArgumentException("ML-DSA seed must be 32 bytes.", nameof(seed32));

            RandomNumberGenerator.Fill(seed32);
            KeyGenInternal(alg, seed32, pk, sk);
        }

        /// <summary>
        /// Reconstructs the public key pk = pkEncode(rho, t1) from an expanded private key sk.
        /// </summary>
        internal static void ExtractPkFromSk(MLDsaAlgorithm alg, ReadOnlySpan<byte> sk, Span<byte> pk)
        {
            Params p = GetParams(alg);
            if (sk.Length != p.SkBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");
            if (pk.Length < p.PkBytes)
                throw new ArgumentException("Public key buffer is too small.", nameof(pk));

            ReadOnlySpan<byte> rho = sk.Slice(0, RhoBytes);
            int[] s1 = new int[p.L * N];
            int[] s2 = new int[p.K * N];
            int[] s1Hat = new int[p.L * N];
            int[] t1 = new int[p.K * N];

            try
            {
                int offset = RhoBytes + KBytes + TrBytes;
                for (int i = 0; i < p.L; i++)
                {
                    UnpackEta(sk.Slice(offset, p.PolyEtaPackedBytes), p.Eta, s1.AsSpan(i * N, N));
                    offset += p.PolyEtaPackedBytes;
                }
                for (int i = 0; i < p.K; i++)
                {
                    UnpackEta(sk.Slice(offset, p.PolyEtaPackedBytes), p.Eta, s2.AsSpan(i * N, N));
                    offset += p.PolyEtaPackedBytes;
                }

                for (int i = 0; i < p.L; i++)
                {
                    Span<int> src = s1.AsSpan(i * N, N);
                    Span<int> dst = s1Hat.AsSpan(i * N, N);
                    for (int j = 0; j < N; j++)
                        dst[j] = ReducePositive(src[j]);
                    Ntt(dst);
                }

                Span<int> aPoly = stackalloc int[N];
                Span<int> acc = stackalloc int[N];
                for (int r = 0; r < p.K; r++)
                {
                    acc.Clear();
                    for (int s = 0; s < p.L; s++)
                    {
                        SampleMatrixEntry(rho, (byte)s, (byte)r, aPoly);
                        PointwiseMulAccumulate(acc, aPoly, s1Hat.AsSpan(s * N, N));
                    }

                    InvNtt(acc);

                    Span<int> s2Row = s2.AsSpan(r * N, N);
                    Span<int> t1Row = t1.AsSpan(r * N, N);
                    for (int j = 0; j < N; j++)
                    {
                        int tj = acc[j] + s2Row[j];
                        if (tj < 0) tj += Q;
                        else if (tj >= Q) tj -= Q;
                        Power2Round(tj, out t1Row[j], out _);
                    }
                }

                PkEncode(in p, rho, t1, pk.Slice(0, p.PkBytes));
            }
            finally
            {
                Array.Clear(s1);
                Array.Clear(s2);
                Array.Clear(s1Hat);
            }
        }

        /// <summary>
        /// Computes pure-mode external mu = SHAKE256(SHAKE256(pk, 64) || 0x00 || len(ctx) || ctx || data, 64).
        /// </summary>
        internal static void ComputeExternalMu(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            Span<byte> mu64)
        {
            Params p = GetParams(alg);
            if (pk.Length != p.PkBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (mu64.Length < MuBytes)
                throw new ArgumentException("Destination mu buffer must be at least 64 bytes.", nameof(mu64));

            Span<byte> tr = stackalloc byte[TrBytes];
            Keccak1600.SpongeHash(pk, tr, Shake256Rate, 0x1F);
            ComputePureMuFromTr(tr, data, context, mu64.Slice(0, MuBytes));
        }

        /// <summary>
        /// Computes pre-hash mode mu = SHAKE256(SHAKE256(pk, 64) || 0x01 || len(ctx) || ctx || DER(OID) || hash, 64).
        /// </summary>
        internal static void ComputePreHashMu(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> mu64)
        {
            Params p = GetParams(alg);
            if (pk.Length != p.PkBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (mu64.Length < MuBytes)
                throw new ArgumentException("Destination mu buffer must be at least 64 bytes.", nameof(mu64));

            Span<byte> oidDer = stackalloc byte[128];
            int oidLen = EncodeOidDer(hashAlgorithmOid, oidDer);

            Span<byte> tr = stackalloc byte[TrBytes];
            Keccak1600.SpongeHash(pk, tr, Shake256Rate, 0x1F);
            ComputePreHashMuFromTr(tr, hash, context, oidDer.Slice(0, oidLen), mu64.Slice(0, MuBytes));
        }

        /// <summary>
        /// FIPS 204 Algorithm 7 (ExternalMu variant): signs a 64-byte message representative mu.
        /// </summary>
        internal static void SignMu(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> sk,
            ReadOnlySpan<byte> mu64,
            Span<byte> signature,
            bool deterministic = false)
        {
            Params p = GetParams(alg);
            if (sk.Length != p.SkBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");
            if (mu64.Length != MuBytes)
                throw new ArgumentException("ML-DSA mu must be 64 bytes.", nameof(mu64));
            if (signature.Length < p.SigBytes)
                throw new ArgumentException("Signature destination buffer is too small.", nameof(signature));

            Span<byte> rnd = stackalloc byte[RndBytes];
            try
            {
                if (deterministic)
                    rnd.Clear();
                else
                    RandomNumberGenerator.Fill(rnd);

                SignMuInternal(in p, sk, mu64, rnd, signature.Slice(0, p.SigBytes));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(rnd);
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 8 (ExternalMu variant): verifies a signature against a 64-byte mu.
        /// </summary>
        internal static bool VerifyMu(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> mu64,
            ReadOnlySpan<byte> signature)
        {
            Params p = GetParams(alg);
            if (pk.Length != p.PkBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");
            if (mu64.Length != MuBytes)
                throw new ArgumentException("ML-DSA mu must be 64 bytes.", nameof(mu64));
            if (signature.Length != p.SigBytes)
                return false;

            return VerifyMuInternal(in p, pk, mu64, signature);
        }

        /// <summary>
        /// FIPS 204 Algorithm 2: ML-DSA.Sign(sk, M, ctx) — Pure ML-DSA signing.
        /// </summary>
        internal static void SignData(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> sk,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            Span<byte> signature)
        {
            Params p = GetParams(alg);
            if (sk.Length != p.SkBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (signature.Length < p.SigBytes)
                throw new ArgumentException("Signature destination buffer is too small.", nameof(signature));

            Span<byte> mu = stackalloc byte[MuBytes];
            Span<byte> rnd = stackalloc byte[RndBytes];
            try
            {
                ReadOnlySpan<byte> tr = sk.Slice(RhoBytes + KBytes, TrBytes);
                ComputePureMuFromTr(tr, data, context, mu);
                RandomNumberGenerator.Fill(rnd);
                SignMuInternal(in p, sk, mu, rnd, signature.Slice(0, p.SigBytes));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(mu);
                CryptographicOperations.ZeroMemory(rnd);
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 3: ML-DSA.Verify(pk, M, sigma, ctx) — Pure ML-DSA verification.
        /// </summary>
        internal static bool VerifyData(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature)
        {
            Params p = GetParams(alg);
            if (pk.Length != p.PkBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (signature.Length != p.SigBytes)
                return false;

            Span<byte> tr = stackalloc byte[TrBytes];
            Span<byte> mu = stackalloc byte[MuBytes];
            Keccak1600.SpongeHash(pk, tr, Shake256Rate, 0x1F);
            ComputePureMuFromTr(tr, data, context, mu);
            return VerifyMuInternal(in p, pk, mu, signature);
        }

        /// <summary>
        /// FIPS 204 Algorithm 4: HashML-DSA.Sign(sk, PH_M, ctx, OID) — Pre-Hash ML-DSA signing.
        /// </summary>
        internal static void SignPreHash(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> sk,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> signature)
        {
            Params p = GetParams(alg);
            if (sk.Length != p.SkBytes)
                throw new CryptographicException("Invalid ML-DSA private key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");
            if (signature.Length < p.SigBytes)
                throw new ArgumentException("Signature destination buffer is too small.", nameof(signature));

            Span<byte> oidDer = stackalloc byte[128];
            int oidLen = EncodeOidDer(hashAlgorithmOid, oidDer);

            Span<byte> mu = stackalloc byte[MuBytes];
            Span<byte> rnd = stackalloc byte[RndBytes];
            try
            {
                ReadOnlySpan<byte> tr = sk.Slice(RhoBytes + KBytes, TrBytes);
                ComputePreHashMuFromTr(tr, hash, context, oidDer.Slice(0, oidLen), mu);
                RandomNumberGenerator.Fill(rnd);
                SignMuInternal(in p, sk, mu, rnd, signature.Slice(0, p.SigBytes));
            }
            finally
            {
                CryptographicOperations.ZeroMemory(mu);
                CryptographicOperations.ZeroMemory(rnd);
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 5: HashML-DSA.Verify(pk, PH_M, sigma, ctx, OID) — Pre-Hash ML-DSA verification.
        /// </summary>
        internal static bool VerifyPreHash(
            MLDsaAlgorithm alg,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature)
        {
            Params p = GetParams(alg);
            if (pk.Length != p.PkBytes)
                throw new CryptographicException("Invalid ML-DSA public key length.");
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "ML-DSA context length must not exceed 255 bytes.");

            Span<byte> oidDer = stackalloc byte[128];
            int oidLen = EncodeOidDer(hashAlgorithmOid, oidDer);

            if (signature.Length != p.SigBytes)
                return false;

            Span<byte> tr = stackalloc byte[TrBytes];
            Span<byte> mu = stackalloc byte[MuBytes];
            Keccak1600.SpongeHash(pk, tr, Shake256Rate, 0x1F);
            ComputePreHashMuFromTr(tr, hash, context, oidDer.Slice(0, oidLen), mu);
            return VerifyMuInternal(in p, pk, mu, signature);
        }

        // =====================================================================
        // Core FIPS 204 Sign / Verify internals (Algorithms 7 & 8)
        // =====================================================================

        private static void SignMuInternal(
            in Params p,
            ReadOnlySpan<byte> sk,
            ReadOnlySpan<byte> mu64,
            ReadOnlySpan<byte> rnd32,
            Span<byte> signature)
        {
            ReadOnlySpan<byte> rho = sk.Slice(0, RhoBytes);
            ReadOnlySpan<byte> keyK = sk.Slice(RhoBytes, KBytes);

            int[] s1Hat = new int[p.L * N];
            int[] s2Hat = new int[p.K * N];
            int[] t0Hat = new int[p.K * N];
            int[] aHat = new int[p.K * p.L * N];
            int[] y = new int[p.L * N];
            int[] w = new int[p.K * N];
            int[] w1 = new int[p.K * N];
            int[] z = new int[p.L * N];
            int[] cs2 = new int[p.K * N];
            int[] ct0 = new int[p.K * N];
            byte[] hints = new byte[p.K * N];

            Span<byte> rhoDoublePrime = stackalloc byte[64];
            Span<byte> cTilde = stackalloc byte[64];
            Span<byte> w1Encoded = stackalloc byte[p.K * p.PolyW1PackedBytes];
            Span<int> cPoly = stackalloc int[N];
            Span<int> cHat = stackalloc int[N];
            Span<int> tmpPoly = stackalloc int[N];

            try
            {
                // Decode s1, s2, t0 from sk and transform to NTT domain
                int offset = RhoBytes + KBytes + TrBytes;
                for (int i = 0; i < p.L; i++)
                {
                    Span<int> poly = s1Hat.AsSpan(i * N, N);
                    UnpackEta(sk.Slice(offset, p.PolyEtaPackedBytes), p.Eta, poly);
                    offset += p.PolyEtaPackedBytes;
                    for (int j = 0; j < N; j++)
                        poly[j] = ReducePositive(poly[j]);
                    Ntt(poly);
                }

                for (int i = 0; i < p.K; i++)
                {
                    Span<int> poly = s2Hat.AsSpan(i * N, N);
                    UnpackEta(sk.Slice(offset, p.PolyEtaPackedBytes), p.Eta, poly);
                    offset += p.PolyEtaPackedBytes;
                    for (int j = 0; j < N; j++)
                        poly[j] = ReducePositive(poly[j]);
                    Ntt(poly);
                }

                for (int i = 0; i < p.K; i++)
                {
                    Span<int> poly = t0Hat.AsSpan(i * N, N);
                    UnpackT0(sk.Slice(offset, PolyT0PackedBytes), poly);
                    offset += PolyT0PackedBytes;
                    for (int j = 0; j < N; j++)
                        poly[j] = ReducePositive(poly[j]);
                    Ntt(poly);
                }

                // ExpandA(rho)
                for (int r = 0; r < p.K; r++)
                {
                    for (int s = 0; s < p.L; s++)
                    {
                        SampleMatrixEntry(rho, (byte)s, (byte)r, aHat.AsSpan((r * p.L + s) * N, N));
                    }
                }

                // rho'' <- H(K || rnd || mu, 64)
                Span<byte> rhoInput = stackalloc byte[KBytes + RndBytes + MuBytes];
                keyK.CopyTo(rhoInput);
                rnd32.CopyTo(rhoInput.Slice(KBytes));
                mu64.CopyTo(rhoInput.Slice(KBytes + RndBytes));
                Keccak1600.SpongeHash(rhoInput, rhoDoublePrime, Shake256Rate, 0x1F);
                CryptographicOperations.ZeroMemory(rhoInput);

                int gamma1MinusBeta = p.Gamma1 - p.Beta;
                int gamma2MinusBeta = p.Gamma2 - p.Beta;
                Span<byte> cTildeSlice = cTilde.Slice(0, p.CTildeBytes);

                int kappa = 0;
                while (true)
                {
                    if (kappa > 65535 - p.L)
                        throw new CryptographicException("ML-DSA signing exceeded maximum rejection iterations.");

                    // y <- ExpandMask(rho'', kappa)
                    ExpandMask(in p, rhoDoublePrime, kappa, y);

                    // w <- NTT^-1(A_hat * NTT(y))
                    Array.Clear(w);
                    for (int s = 0; s < p.L; s++)
                    {
                        Span<int> ys = y.AsSpan(s * N, N);
                        for (int j = 0; j < N; j++)
                            tmpPoly[j] = ReducePositive(ys[j]);
                        Ntt(tmpPoly);

                        for (int r = 0; r < p.K; r++)
                        {
                            PointwiseMulAccumulate(
                                w.AsSpan(r * N, N),
                                aHat.AsSpan((r * p.L + s) * N, N),
                                tmpPoly);
                        }
                    }

                    for (int r = 0; r < p.K; r++)
                    {
                        Span<int> wr = w.AsSpan(r * N, N);
                        InvNtt(wr);

                        Span<int> w1r = w1.AsSpan(r * N, N);
                        for (int j = 0; j < N; j++)
                            w1r[j] = HighBits(wr[j], p.Gamma2);
                    }

                    // c_tilde <- H(mu || w1Encode(w1), lambda/4)
                    W1Encode(in p, w1, w1Encoded);
                    ComputeChallengeHash(mu64, w1Encoded, cTildeSlice);

                    // c <- SampleInBall(c_tilde), c_hat <- NTT(c)
                    SampleInBall(cTildeSlice, p.Tau, cPoly);
                    for (int j = 0; j < N; j++)
                        cHat[j] = ReducePositive(cPoly[j]);
                    Ntt(cHat);

                    // z <- y + NTT^-1(c_hat * s1_hat), check ||z||_inf < gamma1 - beta
                    bool reject = false;
                    for (int i = 0; i < p.L; i++)
                    {
                        PointwiseMul(tmpPoly, cHat, s1Hat.AsSpan(i * N, N));
                        InvNtt(tmpPoly);

                        Span<int> yi = y.AsSpan(i * N, N);
                        Span<int> zi = z.AsSpan(i * N, N);
                        for (int j = 0; j < N; j++)
                        {
                            int cs1j = CenterModQ(tmpPoly[j]);
                            int zij = yi[j] + cs1j;
                            zi[j] = zij;
                            int absZ = zij < 0 ? -zij : zij;
                            if (absZ >= gamma1MinusBeta)
                            {
                                reject = true;
                                break;
                            }
                        }

                        if (reject)
                            break;
                    }

                    if (reject)
                    {
                        kappa += p.L;
                        continue;
                    }

                    // cs2 <- NTT^-1(c_hat * s2_hat), r0 <- LowBits(w - cs2), check ||r0||_inf < gamma2 - beta
                    for (int i = 0; i < p.K; i++)
                    {
                        Span<int> cs2i = cs2.AsSpan(i * N, N);
                        PointwiseMul(cs2i, cHat, s2Hat.AsSpan(i * N, N));
                        InvNtt(cs2i);

                        Span<int> wi = w.AsSpan(i * N, N);
                        for (int j = 0; j < N; j++)
                        {
                            int diff = wi[j] - cs2i[j];
                            if (diff < 0) diff += Q;
                            int r0 = LowBits(diff, p.Gamma2);
                            int absR0 = r0 < 0 ? -r0 : r0;
                            if (absR0 >= gamma2MinusBeta)
                            {
                                reject = true;
                                break;
                            }
                        }

                        if (reject)
                            break;
                    }

                    if (reject)
                    {
                        kappa += p.L;
                        continue;
                    }

                    // ct0 <- NTT^-1(c_hat * t0_hat), check ||ct0||_inf < gamma2
                    for (int i = 0; i < p.K; i++)
                    {
                        Span<int> ct0i = ct0.AsSpan(i * N, N);
                        PointwiseMul(ct0i, cHat, t0Hat.AsSpan(i * N, N));
                        InvNtt(ct0i);

                        for (int j = 0; j < N; j++)
                        {
                            int cVal = CenterModQ(ct0i[j]);
                            int absC = cVal < 0 ? -cVal : cVal;
                            if (absC >= p.Gamma2)
                            {
                                reject = true;
                                break;
                            }
                        }

                        if (reject)
                            break;
                    }

                    if (reject)
                    {
                        kappa += p.L;
                        continue;
                    }

                    // h <- MakeHint(-ct0, w - cs2 + ct0), check weight(h) <= omega
                    int hintCount = 0;
                    for (int i = 0; i < p.K; i++)
                    {
                        Span<int> wi = w.AsSpan(i * N, N);
                        Span<int> cs2i = cs2.AsSpan(i * N, N);
                        Span<int> ct0i = ct0.AsSpan(i * N, N);
                        Span<byte> hi = hints.AsSpan(i * N, N);

                        for (int j = 0; j < N; j++)
                        {
                            int ct0Mod = ct0i[j];
                            int negCt0 = ct0Mod == 0 ? 0 : Q - ct0Mod;

                            int r = wi[j] - cs2i[j];
                            if (r < 0) r += Q;
                            r += ct0Mod;
                            if (r >= Q) r -= Q;

                            byte hBit = MakeHint(negCt0, r, p.Gamma2);
                            hi[j] = hBit;
                            hintCount += hBit;
                        }

                        if (hintCount > p.Omega)
                        {
                            reject = true;
                            break;
                        }
                    }

                    if (reject)
                    {
                        kappa += p.L;
                        continue;
                    }

                    // sigma <- sigEncode(c_tilde, z, h)
                    SigEncode(in p, cTildeSlice, z, hints, signature);
                    return;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(rhoDoublePrime);
                Array.Clear(s1Hat);
                Array.Clear(s2Hat);
                Array.Clear(t0Hat);
                Array.Clear(y);
                Array.Clear(w);
                Array.Clear(z);
                Array.Clear(cs2);
                Array.Clear(ct0);
                tmpPoly.Clear();
            }
        }

        private static bool VerifyMuInternal(
            in Params p,
            ReadOnlySpan<byte> pk,
            ReadOnlySpan<byte> mu64,
            ReadOnlySpan<byte> signature)
        {
            ReadOnlySpan<byte> rho = pk.Slice(0, RhoBytes);
            ReadOnlySpan<byte> cTilde = signature.Slice(0, p.CTildeBytes);

            int[] zHat = new int[p.L * N];
            byte[] hints = new byte[p.K * N];

            // Decode z and check ||z||_inf < gamma1 - beta
            int gamma1MinusBeta = p.Gamma1 - p.Beta;
            int sigOffset = p.CTildeBytes;
            for (int i = 0; i < p.L; i++)
            {
                Span<int> zi = zHat.AsSpan(i * N, N);
                UnpackZ(signature.Slice(sigOffset, p.PolyZPackedBytes), p.Gamma1, zi);
                sigOffset += p.PolyZPackedBytes;

                for (int j = 0; j < N; j++)
                {
                    int v = zi[j];
                    int absV = v < 0 ? -v : v;
                    if (absV >= gamma1MinusBeta)
                        return false;
                    zi[j] = ReducePositive(v);
                }

                Ntt(zi);
            }

            // Decode hints with canonical check
            if (!HintBitUnpack(signature.Slice(sigOffset, p.Omega + p.K), p.K, p.Omega, hints))
                return false;

            // c <- SampleInBall(c_tilde), c_hat <- NTT(c)
            Span<int> cPoly = stackalloc int[N];
            Span<int> cHat = stackalloc int[N];
            SampleInBall(cTilde, p.Tau, cPoly);
            for (int j = 0; j < N; j++)
                cHat[j] = ReducePositive(cPoly[j]);
            Ntt(cHat);

            // w'_Approx = NTT^-1(A_hat * z_hat - c_hat * NTT(t1 * 2^d)), w1' = UseHint(h, w'_Approx)
            int[] w1Prime = new int[p.K * N];
            Span<int> aPoly = stackalloc int[N];
            Span<int> t1Poly = stackalloc int[N];
            Span<int> wRow = stackalloc int[N];

            int pkOffset = RhoBytes;
            for (int r = 0; r < p.K; r++)
            {
                wRow.Clear();
                for (int s = 0; s < p.L; s++)
                {
                    SampleMatrixEntry(rho, (byte)s, (byte)r, aPoly);
                    PointwiseMulAccumulate(wRow, aPoly, zHat.AsSpan(s * N, N));
                }

                // Unpack t1[r], shift left by d = 13, NTT, multiply by cHat, subtract from wRow
                UnpackT1(pk.Slice(pkOffset, PolyT1PackedBytes), t1Poly);
                pkOffset += PolyT1PackedBytes;
                for (int j = 0; j < N; j++)
                    t1Poly[j] <<= D;
                Ntt(t1Poly);

                for (int j = 0; j < N; j++)
                {
                    int prod = (int)((long)cHat[j] * t1Poly[j] % Q);
                    int diff = wRow[j] - prod;
                    if (diff < 0) diff += Q;
                    wRow[j] = diff;
                }

                InvNtt(wRow);

                Span<int> w1r = w1Prime.AsSpan(r * N, N);
                ReadOnlySpan<byte> hr = hints.AsSpan(r * N, N);
                for (int j = 0; j < N; j++)
                    w1r[j] = UseHint(hr[j], wRow[j], p.Gamma2);
            }

            // c_tilde' <- H(mu || w1Encode(w1'), lambda/4)
            Span<byte> w1Encoded = stackalloc byte[p.K * p.PolyW1PackedBytes];
            W1Encode(in p, w1Prime, w1Encoded);

            Span<byte> cTildePrime = stackalloc byte[64];
            Span<byte> cTildePrimeSlice = cTildePrime.Slice(0, p.CTildeBytes);
            ComputeChallengeHash(mu64, w1Encoded, cTildePrimeSlice);

            return CryptographicOperations.FixedTimeEquals(cTilde, cTildePrimeSlice);
        }

        // =====================================================================
        // NTT & Polynomial Arithmetic (FIPS 204 Algorithms 41, 42, 45)
        // =====================================================================

        /// <summary>
        /// FIPS 204 Algorithm 41: Forward NTT in-place on coefficients in [0, Q - 1].
        /// </summary>
        private static void Ntt(Span<int> w)
        {
            int[] zetas = Zetas;
            int m = 0;
            for (int len = 128; len >= 1; len >>= 1)
            {
                for (int start = 0; start < N; start += len << 1)
                {
                    int z = zetas[++m];
                    int end = start + len;
                    for (int j = start; j < end; j++)
                    {
                        int t = (int)((long)z * w[j + len] % Q);
                        int wj = w[j];
                        int sub = wj - t;
                        if (sub < 0) sub += Q;
                        int add = wj + t;
                        if (add >= Q) add -= Q;
                        w[j + len] = sub;
                        w[j] = add;
                    }
                }
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 42: Inverse NTT in-place on coefficients in [0, Q - 1],
        /// including final scaling by 256^(-1) mod Q = 8347681.
        /// </summary>
        private static void InvNtt(Span<int> w)
        {
            int[] zetas = Zetas;
            int m = 256;
            for (int len = 1; len < N; len <<= 1)
            {
                for (int start = 0; start < N; start += len << 1)
                {
                    int z = Q - zetas[--m]; // -zetas[m] mod Q
                    int end = start + len;
                    for (int j = start; j < end; j++)
                    {
                        int t = w[j];
                        int wjl = w[j + len];
                        int add = t + wjl;
                        if (add >= Q) add -= Q;
                        int sub = t - wjl;
                        if (sub < 0) sub += Q;
                        w[j] = add;
                        w[j + len] = (int)((long)z * sub % Q);
                    }
                }
            }

            for (int j = 0; j < N; j++)
                w[j] = (int)((long)InvN * w[j] % Q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void PointwiseMul(Span<int> dst, ReadOnlySpan<int> a, ReadOnlySpan<int> b)
        {
            for (int j = 0; j < N; j++)
                dst[j] = (int)((long)a[j] * b[j] % Q);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void PointwiseMulAccumulate(Span<int> acc, ReadOnlySpan<int> a, ReadOnlySpan<int> b)
        {
            for (int j = 0; j < N; j++)
            {
                int prod = (int)((long)a[j] * b[j] % Q);
                int sum = acc[j] + prod;
                if (sum >= Q) sum -= Q;
                acc[j] = sum;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ReducePositive(int x)
        {
            int r = x % Q;
            return r < 0 ? r + Q : r;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int CenterModQ(int r)
        {
            // Input r in [0, Q - 1], returns centered remainder in [-(Q-1)/2, (Q-1)/2].
            return r > HalfQ ? r - Q : r;
        }

        // =====================================================================
        // Rounding & Hints (FIPS 204 Algorithms 35–40)
        // =====================================================================

        /// <summary>
        /// FIPS 204 Algorithm 35: Power2Round(r) for r in [0, Q - 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Power2Round(int r, out int r1, out int r0)
        {
            int rem = r & (Pow2D - 1);
            if (rem > HalfPow2D)
                rem -= Pow2D;
            r0 = rem;
            r1 = (r - rem) >> D;
        }

        /// <summary>
        /// FIPS 204 Algorithm 36: Decompose(r, gamma2) for r in [0, Q - 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Decompose(int r, int gamma2, out int r1, out int r0)
        {
            int twoGamma2 = gamma2 << 1;
            int rem = r % twoGamma2;
            if (rem > gamma2)
                rem -= twoGamma2;

            int diff = r - rem;
            if (diff == Q - 1)
            {
                r1 = 0;
                r0 = rem - 1;
            }
            else
            {
                r1 = diff / twoGamma2;
                r0 = rem;
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 37: HighBits(r, gamma2).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HighBits(int r, int gamma2)
        {
            Decompose(r, gamma2, out int r1, out _);
            return r1;
        }

        /// <summary>
        /// FIPS 204 Algorithm 38: LowBits(r, gamma2).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int LowBits(int r, int gamma2)
        {
            Decompose(r, gamma2, out _, out int r0);
            return r0;
        }

        /// <summary>
        /// FIPS 204 Algorithm 39: MakeHint(z, r, gamma2) for z, r in [0, Q - 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static byte MakeHint(int z, int r, int gamma2)
        {
            int r1 = HighBits(r, gamma2);
            int sum = r + z;
            if (sum >= Q) sum -= Q;
            int v1 = HighBits(sum, gamma2);
            return r1 != v1 ? (byte)1 : (byte)0;
        }

        /// <summary>
        /// FIPS 204 Algorithm 40: UseHint(h, r, gamma2) for r in [0, Q - 1].
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int UseHint(byte h, int r, int gamma2)
        {
            int m = (Q - 1) / (gamma2 << 1);
            Decompose(r, gamma2, out int r1, out int r0);
            if (h == 1)
            {
                if (r0 > 0)
                    return r1 + 1 == m ? 0 : r1 + 1;
                else
                    return r1 == 0 ? m - 1 : r1 - 1;
            }
            return r1;
        }

        // =====================================================================
        // Sampling Algorithms (FIPS 204 Algorithms 29–34)
        // =====================================================================

        /// <summary>
        /// FIPS 204 Algorithm 29: SampleInBall(c_tilde).
        /// Outputs polynomial c with exactly tau entries in {-1, +1} and remaining 0.
        /// </summary>
        private static void SampleInBall(ReadOnlySpan<byte> cTilde, int tau, Span<int> c)
        {
            c.Clear();
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake256Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake256Rate);

            xof.Absorb(cTilde);

            Span<byte> signBytes = stackalloc byte[8];
            xof.Squeeze(signBytes);
            ulong signs = (ulong)signBytes[0]
                | ((ulong)signBytes[1] << 8)
                | ((ulong)signBytes[2] << 16)
                | ((ulong)signBytes[3] << 24)
                | ((ulong)signBytes[4] << 32)
                | ((ulong)signBytes[5] << 40)
                | ((ulong)signBytes[6] << 48)
                | ((ulong)signBytes[7] << 56);

            int start = N - tau;
            for (int i = start; i < N; i++)
            {
                int j;
                do
                {
                    j = xof.SqueezeByte();
                } while (j > i);

                c[i] = c[j];
                c[j] = ((signs >> (i - start)) & 1UL) != 0 ? -1 : 1;
            }

            xof.Clear();
        }

        /// <summary>
        /// FIPS 204 Algorithms 30 and 32: RejNTTPoly(rho || s || r) via SHAKE128.
        /// </summary>
        private static void SampleMatrixEntry(ReadOnlySpan<byte> rho, byte s, byte r, Span<int> poly)
        {
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake128Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake128Rate);

            xof.Absorb(rho);
            xof.AbsorbByte(s);
            xof.AbsorbByte(r);

            Span<byte> triple = stackalloc byte[3];
            int count = 0;
            while (count < N)
            {
                xof.Squeeze(triple);
                int val = triple[0] | (triple[1] << 8) | ((triple[2] & 0x7F) << 16);
                if (val < Q)
                    poly[count++] = val;
            }

            xof.Clear();
        }

        /// <summary>
        /// FIPS 204 Algorithms 31 and 33: ExpandS(rho') via SHAKE256.
        /// </summary>
        private static void ExpandS(in Params p, ReadOnlySpan<byte> rhoPrime, Span<int> s1, Span<int> s2)
        {
            for (int r = 0; r < p.L; r++)
                SampleBoundedPoly(rhoPrime, (ushort)r, p.Eta, s1.Slice(r * N, N));

            for (int r = 0; r < p.K; r++)
                SampleBoundedPoly(rhoPrime, (ushort)(r + p.L), p.Eta, s2.Slice(r * N, N));
        }

        private static void SampleBoundedPoly(ReadOnlySpan<byte> rhoPrime, ushort nonce, int eta, Span<int> poly)
        {
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake256Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake256Rate);

            xof.Absorb(rhoPrime);
            xof.AbsorbByte((byte)nonce);
            xof.AbsorbByte((byte)(nonce >> 8));

            int count = 0;
            if (eta == 2)
            {
                while (count < N)
                {
                    byte b = xof.SqueezeByte();
                    int z0 = b & 0x0F;
                    int z1 = b >> 4;
                    if (z0 < 15)
                        poly[count++] = 2 - (z0 % 5);
                    if (z1 < 15 && count < N)
                        poly[count++] = 2 - (z1 % 5);
                }
            }
            else
            {
                while (count < N)
                {
                    byte b = xof.SqueezeByte();
                    int z0 = b & 0x0F;
                    int z1 = b >> 4;
                    if (z0 < 9)
                        poly[count++] = 4 - z0;
                    if (z1 < 9 && count < N)
                        poly[count++] = 4 - z1;
                }
            }

            xof.Clear();
        }

        /// <summary>
        /// FIPS 204 Algorithm 34: ExpandMask(rho'', kappa) via SHAKE256.
        /// </summary>
        private static void ExpandMask(in Params p, ReadOnlySpan<byte> rhoDoublePrime, int kappa, Span<int> y)
        {
            Span<byte> seed = stackalloc byte[66];
            Span<byte> packed = stackalloc byte[p.PolyZPackedBytes];
            rhoDoublePrime.CopyTo(seed);

            try
            {
                for (int r = 0; r < p.L; r++)
                {
                    int nonce = kappa + r;
                    seed[64] = (byte)nonce;
                    seed[65] = (byte)(nonce >> 8);
                    Keccak1600.SpongeHash(seed, packed, Shake256Rate, 0x1F);
                    UnpackZ(packed, p.Gamma1, y.Slice(r * N, N));
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(seed);
                CryptographicOperations.ZeroMemory(packed);
            }
        }

        // =====================================================================
        // Encoding / Decoding & Bit Packing (FIPS 204 Algorithms 16–28)
        // =====================================================================

        private static void PkEncode(in Params p, ReadOnlySpan<byte> rho, ReadOnlySpan<int> t1, Span<byte> pk)
        {
            rho.CopyTo(pk);
            int offset = RhoBytes;
            for (int i = 0; i < p.K; i++)
            {
                PackT1(t1.Slice(i * N, N), pk.Slice(offset, PolyT1PackedBytes));
                offset += PolyT1PackedBytes;
            }
        }

        private static void SkEncode(
            in Params p,
            ReadOnlySpan<byte> rho,
            ReadOnlySpan<byte> keyK,
            ReadOnlySpan<byte> tr,
            ReadOnlySpan<int> s1,
            ReadOnlySpan<int> s2,
            ReadOnlySpan<int> t0,
            Span<byte> sk)
        {
            rho.CopyTo(sk);
            keyK.CopyTo(sk.Slice(RhoBytes));
            tr.CopyTo(sk.Slice(RhoBytes + KBytes));
            int offset = RhoBytes + KBytes + TrBytes;

            for (int i = 0; i < p.L; i++)
            {
                PackEta(s1.Slice(i * N, N), p.Eta, sk.Slice(offset, p.PolyEtaPackedBytes));
                offset += p.PolyEtaPackedBytes;
            }

            for (int i = 0; i < p.K; i++)
            {
                PackEta(s2.Slice(i * N, N), p.Eta, sk.Slice(offset, p.PolyEtaPackedBytes));
                offset += p.PolyEtaPackedBytes;
            }

            for (int i = 0; i < p.K; i++)
            {
                PackT0(t0.Slice(i * N, N), sk.Slice(offset, PolyT0PackedBytes));
                offset += PolyT0PackedBytes;
            }
        }

        private static void SigEncode(
            in Params p,
            ReadOnlySpan<byte> cTilde,
            ReadOnlySpan<int> z,
            ReadOnlySpan<byte> hints,
            Span<byte> signature)
        {
            cTilde.CopyTo(signature);
            int offset = p.CTildeBytes;

            for (int i = 0; i < p.L; i++)
            {
                PackZ(z.Slice(i * N, N), p.Gamma1, signature.Slice(offset, p.PolyZPackedBytes));
                offset += p.PolyZPackedBytes;
            }

            HintBitPack(hints, p.K, p.Omega, signature.Slice(offset, p.Omega + p.K));
        }

        private static void W1Encode(in Params p, ReadOnlySpan<int> w1, Span<byte> dst)
        {
            int offset = 0;
            if (p.PolyW1PackedBytes == 192)
            {
                // 6 bits per coefficient (ML-DSA-44)
                for (int i = 0; i < p.K; i++)
                {
                    ReadOnlySpan<int> poly = w1.Slice(i * N, N);
                    Span<byte> outPoly = dst.Slice(offset, 192);
                    for (int g = 0; g < 64; g++)
                    {
                        int c0 = poly[4 * g];
                        int c1 = poly[4 * g + 1];
                        int c2 = poly[4 * g + 2];
                        int c3 = poly[4 * g + 3];
                        outPoly[3 * g]     = (byte)(c0 | (c1 << 6));
                        outPoly[3 * g + 1] = (byte)((c1 >> 2) | (c2 << 4));
                        outPoly[3 * g + 2] = (byte)((c2 >> 4) | (c3 << 2));
                    }
                    offset += 192;
                }
            }
            else
            {
                // 4 bits per coefficient (ML-DSA-65, ML-DSA-87)
                for (int i = 0; i < p.K; i++)
                {
                    ReadOnlySpan<int> poly = w1.Slice(i * N, N);
                    Span<byte> outPoly = dst.Slice(offset, 128);
                    for (int g = 0; g < 128; g++)
                    {
                        outPoly[g] = (byte)(poly[2 * g] | (poly[2 * g + 1] << 4));
                    }
                    offset += 128;
                }
            }
        }

        private static void PackT1(ReadOnlySpan<int> poly, Span<byte> dst)
        {
            for (int g = 0; g < 64; g++)
            {
                int w0 = poly[4 * g];
                int w1 = poly[4 * g + 1];
                int w2 = poly[4 * g + 2];
                int w3 = poly[4 * g + 3];
                dst[5 * g]     = (byte)w0;
                dst[5 * g + 1] = (byte)((w0 >> 8) | (w1 << 2));
                dst[5 * g + 2] = (byte)((w1 >> 6) | (w2 << 4));
                dst[5 * g + 3] = (byte)((w2 >> 4) | (w3 << 6));
                dst[5 * g + 4] = (byte)(w3 >> 2);
            }
        }

        private static void UnpackT1(ReadOnlySpan<byte> src, Span<int> poly)
        {
            for (int g = 0; g < 64; g++)
            {
                int b0 = src[5 * g];
                int b1 = src[5 * g + 1];
                int b2 = src[5 * g + 2];
                int b3 = src[5 * g + 3];
                int b4 = src[5 * g + 4];
                poly[4 * g]     = (b0 | (b1 << 8)) & 0x3FF;
                poly[4 * g + 1] = ((b1 >> 2) | (b2 << 6)) & 0x3FF;
                poly[4 * g + 2] = ((b2 >> 4) | (b3 << 4)) & 0x3FF;
                poly[4 * g + 3] = ((b3 >> 6) | (b4 << 2)) & 0x3FF;
            }
        }

        private static void PackT0(ReadOnlySpan<int> poly, Span<byte> dst)
        {
            for (int g = 0; g < 32; g++)
            {
                int u0 = HalfPow2D - poly[8 * g];
                int u1 = HalfPow2D - poly[8 * g + 1];
                int u2 = HalfPow2D - poly[8 * g + 2];
                int u3 = HalfPow2D - poly[8 * g + 3];
                int u4 = HalfPow2D - poly[8 * g + 4];
                int u5 = HalfPow2D - poly[8 * g + 5];
                int u6 = HalfPow2D - poly[8 * g + 6];
                int u7 = HalfPow2D - poly[8 * g + 7];

                int o = 13 * g;
                dst[o]      = (byte)u0;
                dst[o + 1]  = (byte)((u0 >> 8) | (u1 << 5));
                dst[o + 2]  = (byte)(u1 >> 3);
                dst[o + 3]  = (byte)((u1 >> 11) | (u2 << 2));
                dst[o + 4]  = (byte)((u2 >> 6) | (u3 << 7));
                dst[o + 5]  = (byte)(u3 >> 1);
                dst[o + 6]  = (byte)((u3 >> 9) | (u4 << 4));
                dst[o + 7]  = (byte)(u4 >> 4);
                dst[o + 8]  = (byte)((u4 >> 12) | (u5 << 1));
                dst[o + 9]  = (byte)((u5 >> 7) | (u6 << 6));
                dst[o + 10] = (byte)(u6 >> 2);
                dst[o + 11] = (byte)((u6 >> 10) | (u7 << 3));
                dst[o + 12] = (byte)(u7 >> 5);
            }
        }

        private static void UnpackT0(ReadOnlySpan<byte> src, Span<int> poly)
        {
            for (int g = 0; g < 32; g++)
            {
                int o = 13 * g;
                int b0  = src[o];
                int b1  = src[o + 1];
                int b2  = src[o + 2];
                int b3  = src[o + 3];
                int b4  = src[o + 4];
                int b5  = src[o + 5];
                int b6  = src[o + 6];
                int b7  = src[o + 7];
                int b8  = src[o + 8];
                int b9  = src[o + 9];
                int b10 = src[o + 10];
                int b11 = src[o + 11];
                int b12 = src[o + 12];

                poly[8 * g]     = HalfPow2D - ((b0 | (b1 << 8)) & 0x1FFF);
                poly[8 * g + 1] = HalfPow2D - (((b1 >> 5) | (b2 << 3) | (b3 << 11)) & 0x1FFF);
                poly[8 * g + 2] = HalfPow2D - (((b3 >> 2) | (b4 << 6)) & 0x1FFF);
                poly[8 * g + 3] = HalfPow2D - (((b4 >> 7) | (b5 << 1) | (b6 << 9)) & 0x1FFF);
                poly[8 * g + 4] = HalfPow2D - (((b6 >> 4) | (b7 << 4) | (b8 << 12)) & 0x1FFF);
                poly[8 * g + 5] = HalfPow2D - (((b8 >> 1) | (b9 << 7)) & 0x1FFF);
                poly[8 * g + 6] = HalfPow2D - (((b9 >> 6) | (b10 << 2) | (b11 << 10)) & 0x1FFF);
                poly[8 * g + 7] = HalfPow2D - (((b11 >> 3) | (b12 << 5)) & 0x1FFF);
            }
        }

        private static void PackEta(ReadOnlySpan<int> poly, int eta, Span<byte> dst)
        {
            if (eta == 2)
            {
                for (int g = 0; g < 32; g++)
                {
                    int u0 = 2 - poly[8 * g];
                    int u1 = 2 - poly[8 * g + 1];
                    int u2 = 2 - poly[8 * g + 2];
                    int u3 = 2 - poly[8 * g + 3];
                    int u4 = 2 - poly[8 * g + 4];
                    int u5 = 2 - poly[8 * g + 5];
                    int u6 = 2 - poly[8 * g + 6];
                    int u7 = 2 - poly[8 * g + 7];

                    dst[3 * g]     = (byte)(u0 | (u1 << 3) | (u2 << 6));
                    dst[3 * g + 1] = (byte)((u2 >> 2) | (u3 << 1) | (u4 << 4) | (u5 << 7));
                    dst[3 * g + 2] = (byte)((u5 >> 1) | (u6 << 2) | (u7 << 5));
                }
            }
            else
            {
                for (int g = 0; g < 128; g++)
                {
                    int u0 = 4 - poly[2 * g];
                    int u1 = 4 - poly[2 * g + 1];
                    dst[g] = (byte)(u0 | (u1 << 4));
                }
            }
        }

        private static void UnpackEta(ReadOnlySpan<byte> src, int eta, Span<int> poly)
        {
            if (eta == 2)
            {
                for (int g = 0; g < 32; g++)
                {
                    int b0 = src[3 * g];
                    int b1 = src[3 * g + 1];
                    int b2 = src[3 * g + 2];

                    int u0 = b0 & 7;
                    int u1 = (b0 >> 3) & 7;
                    int u2 = ((b0 >> 6) | (b1 << 2)) & 7;
                    int u3 = (b1 >> 1) & 7;
                    int u4 = (b1 >> 4) & 7;
                    int u5 = ((b1 >> 7) | (b2 << 1)) & 7;
                    int u6 = (b2 >> 2) & 7;
                    int u7 = (b2 >> 5) & 7;

                    if (u0 > 4 || u1 > 4 || u2 > 4 || u3 > 4 || u4 > 4 || u5 > 4 || u6 > 4 || u7 > 4)
                        throw new CryptographicException("Invalid ML-DSA private key coefficient.");

                    poly[8 * g]     = 2 - u0;
                    poly[8 * g + 1] = 2 - u1;
                    poly[8 * g + 2] = 2 - u2;
                    poly[8 * g + 3] = 2 - u3;
                    poly[8 * g + 4] = 2 - u4;
                    poly[8 * g + 5] = 2 - u5;
                    poly[8 * g + 6] = 2 - u6;
                    poly[8 * g + 7] = 2 - u7;
                }
            }
            else
            {
                for (int g = 0; g < 128; g++)
                {
                    int b = src[g];
                    int u0 = b & 0x0F;
                    int u1 = b >> 4;

                    if (u0 > 8 || u1 > 8)
                        throw new CryptographicException("Invalid ML-DSA private key coefficient.");

                    poly[2 * g]     = 4 - u0;
                    poly[2 * g + 1] = 4 - u1;
                }
            }
        }

        private static void PackZ(ReadOnlySpan<int> poly, int gamma1, Span<byte> dst)
        {
            if (gamma1 == (1 << 17))
            {
                for (int g = 0; g < 64; g++)
                {
                    int u0 = gamma1 - poly[4 * g];
                    int u1 = gamma1 - poly[4 * g + 1];
                    int u2 = gamma1 - poly[4 * g + 2];
                    int u3 = gamma1 - poly[4 * g + 3];

                    int o = 9 * g;
                    dst[o]     = (byte)u0;
                    dst[o + 1] = (byte)(u0 >> 8);
                    dst[o + 2] = (byte)((u0 >> 16) | (u1 << 2));
                    dst[o + 3] = (byte)(u1 >> 6);
                    dst[o + 4] = (byte)((u1 >> 14) | (u2 << 4));
                    dst[o + 5] = (byte)(u2 >> 4);
                    dst[o + 6] = (byte)((u2 >> 12) | (u3 << 6));
                    dst[o + 7] = (byte)(u3 >> 2);
                    dst[o + 8] = (byte)(u3 >> 10);
                }
            }
            else
            {
                for (int g = 0; g < 128; g++)
                {
                    int u0 = gamma1 - poly[2 * g];
                    int u1 = gamma1 - poly[2 * g + 1];

                    int o = 5 * g;
                    dst[o]     = (byte)u0;
                    dst[o + 1] = (byte)(u0 >> 8);
                    dst[o + 2] = (byte)((u0 >> 16) | (u1 << 4));
                    dst[o + 3] = (byte)(u1 >> 4);
                    dst[o + 4] = (byte)(u1 >> 12);
                }
            }
        }

        private static void UnpackZ(ReadOnlySpan<byte> src, int gamma1, Span<int> poly)
        {
            if (gamma1 == (1 << 17))
            {
                for (int g = 0; g < 64; g++)
                {
                    int o = 9 * g;
                    int b0 = src[o];
                    int b1 = src[o + 1];
                    int b2 = src[o + 2];
                    int b3 = src[o + 3];
                    int b4 = src[o + 4];
                    int b5 = src[o + 5];
                    int b6 = src[o + 6];
                    int b7 = src[o + 7];
                    int b8 = src[o + 8];

                    poly[4 * g]     = gamma1 - ((b0 | (b1 << 8) | (b2 << 16)) & 0x3FFFF);
                    poly[4 * g + 1] = gamma1 - (((b2 >> 2) | (b3 << 6) | (b4 << 14)) & 0x3FFFF);
                    poly[4 * g + 2] = gamma1 - (((b4 >> 4) | (b5 << 4) | (b6 << 12)) & 0x3FFFF);
                    poly[4 * g + 3] = gamma1 - (((b6 >> 6) | (b7 << 2) | (b8 << 10)) & 0x3FFFF);
                }
            }
            else
            {
                for (int g = 0; g < 128; g++)
                {
                    int o = 5 * g;
                    int b0 = src[o];
                    int b1 = src[o + 1];
                    int b2 = src[o + 2];
                    int b3 = src[o + 3];
                    int b4 = src[o + 4];

                    poly[2 * g]     = gamma1 - ((b0 | (b1 << 8) | (b2 << 16)) & 0xFFFFF);
                    poly[2 * g + 1] = gamma1 - (((b2 >> 4) | (b3 << 4) | (b4 << 12)) & 0xFFFFF);
                }
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 20: HintBitPack(h).
        /// </summary>
        private static void HintBitPack(ReadOnlySpan<byte> hints, int k, int omega, Span<byte> dst)
        {
            dst.Clear();
            int index = 0;
            for (int i = 0; i < k; i++)
            {
                ReadOnlySpan<byte> hi = hints.Slice(i * N, N);
                for (int j = 0; j < N; j++)
                {
                    if (hi[j] != 0)
                        dst[index++] = (byte)j;
                }
                dst[omega + i] = (byte)index;
            }
        }

        /// <summary>
        /// FIPS 204 Algorithm 21: HintBitUnpack(y) with strict canonical validation.
        /// </summary>
        private static bool HintBitUnpack(ReadOnlySpan<byte> src, int k, int omega, Span<byte> hints)
        {
            hints.Clear();
            int index = 0;
            for (int i = 0; i < k; i++)
            {
                int limit = src[omega + i];
                if (limit < index || limit > omega)
                    return false;

                int first = index;
                Span<byte> hi = hints.Slice(i * N, N);
                while (index < limit)
                {
                    if (index > first && src[index - 1] >= src[index])
                        return false;
                    hi[src[index]] = 1;
                    index++;
                }
            }

            for (int i = index; i < omega; i++)
            {
                if (src[i] != 0)
                    return false;
            }

            return true;
        }

        // =====================================================================
        // Hashing & Domain-Separation Helpers
        // =====================================================================

        private static void ComputePureMuFromTr(
            ReadOnlySpan<byte> tr,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            Span<byte> mu64)
        {
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake256Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake256Rate);

            xof.Absorb(tr);
            xof.AbsorbByte(0x00);
            xof.AbsorbByte((byte)context.Length);
            xof.Absorb(context);
            xof.Absorb(data);
            xof.Squeeze(mu64);
            xof.Clear();
        }

        private static void ComputePreHashMuFromTr(
            ReadOnlySpan<byte> tr,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> oidDer,
            Span<byte> mu64)
        {
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake256Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake256Rate);

            xof.Absorb(tr);
            xof.AbsorbByte(0x01);
            xof.AbsorbByte((byte)context.Length);
            xof.Absorb(context);
            xof.Absorb(oidDer);
            xof.Absorb(hash);
            xof.Squeeze(mu64);
            xof.Clear();
        }

        private static void ComputeChallengeHash(
            ReadOnlySpan<byte> mu64,
            ReadOnlySpan<byte> w1Encoded,
            Span<byte> cTilde)
        {
            Span<ulong> state = stackalloc ulong[25];
            Span<byte> buf = stackalloc byte[Shake256Rate];
            ShakeXof xof = new ShakeXof(state, buf, Shake256Rate);

            xof.Absorb(mu64);
            xof.Absorb(w1Encoded);
            xof.Squeeze(cTilde);
            xof.Clear();
        }

        /// <summary>
        /// Encodes a dotted-decimal OID string into its complete DER TLV (0x06 || len || value)
        /// without heap allocations.
        /// </summary>
        private static int EncodeOidDer(string oid, Span<byte> destination)
        {
            ArgumentException.ThrowIfNullOrEmpty(oid);

            Span<byte> valueBuf = stackalloc byte[124];
            int valPos = 0;

            int pos = 0;
            int arcCount = 0;
            ulong firstArc = 0;

            while (pos < oid.Length)
            {
                int start = pos;
                ulong arc = 0;
                while (pos < oid.Length && oid[pos] != '.')
                {
                    char ch = oid[pos];
                    if (ch < '0' || ch > '9')
                        throw new CryptographicException($"Invalid OID format: '{oid}'.");
                    uint digit = (uint)(ch - '0');
                    if (arc > (ulong.MaxValue - digit) / 10UL)
                        throw new CryptographicException($"OID arc overflow: '{oid}'.");
                    arc = arc * 10UL + digit;
                    pos++;
                }

                if (pos == start)
                    throw new CryptographicException($"Invalid OID format: '{oid}'.");

                if (pos < oid.Length)
                {
                    pos++; // skip '.'
                    if (pos == oid.Length)
                        throw new CryptographicException($"Invalid trailing dot in OID: '{oid}'.");
                }

                if (arcCount == 0)
                {
                    if (arc > 2)
                        throw new CryptographicException($"Invalid first OID arc: '{oid}'.");
                    firstArc = arc;
                }
                else if (arcCount == 1)
                {
                    if (firstArc < 2 && arc >= 40)
                        throw new CryptographicException($"Invalid second OID arc: '{oid}'.");
                    ulong combined = firstArc * 40UL + arc;
                    valPos = WriteBase128(valueBuf, valPos, combined);
                }
                else
                {
                    valPos = WriteBase128(valueBuf, valPos, arc);
                }

                arcCount++;
            }

            if (arcCount < 2)
                throw new CryptographicException($"OID must contain at least two arcs: '{oid}'.");

            int headerLen = valPos < 0x80 ? 2 : 3;
            if (headerLen + valPos > destination.Length)
                throw new CryptographicException($"Encoded OID exceeds buffer size: '{oid}'.");

            destination[0] = 0x06; // ASN.1 OBJECT IDENTIFIER tag
            if (valPos < 0x80)
            {
                destination[1] = (byte)valPos;
            }
            else
            {
                destination[1] = 0x81;
                destination[2] = (byte)valPos;
            }

            valueBuf.Slice(0, valPos).CopyTo(destination.Slice(headerLen));
            return headerLen + valPos;
        }

        private static int WriteBase128(Span<byte> buf, int pos, ulong value)
        {
            if (value == 0)
            {
                if (pos >= buf.Length)
                    throw new CryptographicException("OID encoding buffer overflow.");
                buf[pos++] = 0;
                return pos;
            }

            Span<byte> tmp = stackalloc byte[10];
            int count = 0;
            while (value > 0)
            {
                tmp[count++] = (byte)(value & 0x7FUL);
                value >>= 7;
            }

            if (pos + count > buf.Length)
                throw new CryptographicException("OID encoding buffer overflow.");

            for (int i = count - 1; i >= 0; i--)
            {
                byte b = tmp[i];
                if (i > 0) b |= 0x80;
                buf[pos++] = b;
            }

            return pos;
        }

        // =====================================================================
        // Stack-Allocated SHAKE128 / SHAKE256 XOF Stream over Keccak1600
        // =====================================================================

        private ref struct ShakeXof
        {
            private const byte ShakeDomainSeparator = 0x1F;

            private readonly Span<ulong> _state;
            private readonly Span<byte> _buffer;
            private readonly int _rate;
            private int _pos;
            private bool _squeezed;

            public ShakeXof(Span<ulong> state25, Span<byte> buffer, int rateBytes)
            {
                _state = state25;
                _state.Clear();
                _buffer = buffer.Slice(0, rateBytes);
                _buffer.Clear();
                _rate = rateBytes;
                _pos = 0;
                _squeezed = false;
            }

            public void Absorb(ReadOnlySpan<byte> data)
            {
                int offset = 0;
                if (_pos > 0)
                {
                    int needed = _rate - _pos;
                    if (data.Length < needed)
                    {
                        data.CopyTo(_buffer.Slice(_pos));
                        _pos += data.Length;
                        return;
                    }

                    data.Slice(0, needed).CopyTo(_buffer.Slice(_pos));
                    Keccak1600.AbsorbBlock(_state, _buffer, _rate);
                    _pos = 0;
                    offset += needed;
                }

                while (data.Length - offset >= _rate)
                {
                    Keccak1600.AbsorbBlock(_state, data.Slice(offset, _rate), _rate);
                    offset += _rate;
                }

                int rem = data.Length - offset;
                if (rem > 0)
                {
                    data.Slice(offset, rem).CopyTo(_buffer);
                    _pos = rem;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void AbsorbByte(byte value)
            {
                _buffer[_pos++] = value;
                if (_pos == _rate)
                {
                    Keccak1600.AbsorbBlock(_state, _buffer, _rate);
                    _pos = 0;
                }
            }

            private void FinalizeAbsorb()
            {
                _buffer.Slice(_pos, _rate - _pos).Clear();
                _buffer[_pos] ^= ShakeDomainSeparator;
                _buffer[_rate - 1] ^= 0x80;
                Keccak1600.AbsorbBlock(_state, _buffer, _rate);
                Keccak1600.ExtractBlock(_state, _buffer, _rate);
                _pos = 0;
                _squeezed = true;
            }

            public void Squeeze(Span<byte> destination)
            {
                if (!_squeezed)
                    FinalizeAbsorb();

                int outOffset = 0;
                while (outOffset < destination.Length)
                {
                    if (_pos == _rate)
                    {
                        Keccak1600.Permute(_state);
                        Keccak1600.ExtractBlock(_state, _buffer, _rate);
                        _pos = 0;
                    }

                    int avail = _rate - _pos;
                    int chunk = destination.Length - outOffset;
                    if (chunk > avail) chunk = avail;
                    _buffer.Slice(_pos, chunk).CopyTo(destination.Slice(outOffset, chunk));
                    _pos += chunk;
                    outOffset += chunk;
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public byte SqueezeByte()
            {
                if (!_squeezed)
                    FinalizeAbsorb();

                if (_pos == _rate)
                {
                    Keccak1600.Permute(_state);
                    Keccak1600.ExtractBlock(_state, _buffer, _rate);
                    _pos = 0;
                }

                return _buffer[_pos++];
            }

            public void Clear()
            {
                _state.Clear();
                _buffer.Clear();
            }
        }
    }
}
