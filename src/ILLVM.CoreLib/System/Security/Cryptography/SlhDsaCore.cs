#nullable enable

using System.Runtime.CompilerServices;

namespace System.Security.Cryptography
{
    /// <summary>
    /// Complete NIST FIPS 205 SLH-DSA (Stateless Hash-Based Digital Signature Algorithm) implementation
    /// supporting all 12 standard parameter sets (SHA2 and SHAKE variants: 128s/128f/192s/192f/256s/256f),
    /// pure SLH-DSA (Section 10.2) and HashSLH-DSA pre-hash (Section 10.3).
    /// Zero GC in hot loops (stack-allocated WOTS+/XMSS/FORS), zero CRT, zero reflection.
    /// </summary>
    internal static class SlhDsaCore
    {
        private const uint AdrsTypeWotsHash = 0;
        private const uint AdrsTypeWotsPk = 1;
        private const uint AdrsTypeTree = 2;
        private const uint AdrsTypeForsTree = 3;
        private const uint AdrsTypeForsRoots = 4;
        private const uint AdrsTypeWotsPrf = 5;
        private const uint AdrsTypeForsPrf = 6;

        internal const string OidSha2_128s = "2.16.840.1.101.3.4.3.20";
        internal const string OidSha2_128f = "2.16.840.1.101.3.4.3.21";
        internal const string OidSha2_192s = "2.16.840.1.101.3.4.3.22";
        internal const string OidSha2_192f = "2.16.840.1.101.3.4.3.23";
        internal const string OidSha2_256s = "2.16.840.1.101.3.4.3.24";
        internal const string OidSha2_256f = "2.16.840.1.101.3.4.3.25";
        internal const string OidShake_128s = "2.16.840.1.101.3.4.3.26";
        internal const string OidShake_128f = "2.16.840.1.101.3.4.3.27";
        internal const string OidShake_192s = "2.16.840.1.101.3.4.3.28";
        internal const string OidShake_192f = "2.16.840.1.101.3.4.3.29";
        internal const string OidShake_256s = "2.16.840.1.101.3.4.3.30";
        internal const string OidShake_256f = "2.16.840.1.101.3.4.3.31";

        internal readonly struct Params
        {
            public readonly SlhDsaAlgorithm Algorithm;
            public readonly string Oid;
            public readonly bool IsShake;
            public readonly int N;
            public readonly int H;
            public readonly int D;
            public readonly int HPrime;
            public readonly int A;
            public readonly int K;
            public readonly int M;
            public readonly int Len1;
            public readonly int Len2;
            public readonly int Len;
            public readonly int SigBytes;

            public Params(
                SlhDsaAlgorithm algorithm,
                string oid,
                bool isShake,
                int n,
                int h,
                int d,
                int a,
                int k,
                int m)
            {
                Algorithm = algorithm;
                Oid = oid;
                IsShake = isShake;
                N = n;
                H = h;
                D = d;
                HPrime = h / d;
                A = a;
                K = k;
                M = m;
                Len1 = 2 * n;
                Len2 = 3; // For w = 16 and n in {16, 24, 32}, floor(log2(len1 * 15) / 4) + 1 == 3
                Len = Len1 + Len2;
                SigBytes = (1 + k * (1 + a) + h + d * Len) * n;
            }
        }

        internal static Params GetParams(SlhDsaAlgorithm algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            return algorithm.Name switch
            {
                "SLH-DSA-SHA2-128s" => new Params(SlhDsaAlgorithm.SlhDsaSha2_128s, OidSha2_128s, false, 16, 63, 7, 12, 14, 30),
                "SLH-DSA-SHA2-128f" => new Params(SlhDsaAlgorithm.SlhDsaSha2_128f, OidSha2_128f, false, 16, 66, 22, 6, 33, 34),
                "SLH-DSA-SHA2-192s" => new Params(SlhDsaAlgorithm.SlhDsaSha2_192s, OidSha2_192s, false, 24, 63, 7, 14, 17, 39),
                "SLH-DSA-SHA2-192f" => new Params(SlhDsaAlgorithm.SlhDsaSha2_192f, OidSha2_192f, false, 24, 66, 22, 8, 33, 42),
                "SLH-DSA-SHA2-256s" => new Params(SlhDsaAlgorithm.SlhDsaSha2_256s, OidSha2_256s, false, 32, 64, 8, 14, 22, 47),
                "SLH-DSA-SHA2-256f" => new Params(SlhDsaAlgorithm.SlhDsaSha2_256f, OidSha2_256f, false, 32, 68, 17, 9, 35, 49),
                "SLH-DSA-SHAKE-128s" => new Params(SlhDsaAlgorithm.SlhDsaShake128s, OidShake_128s, true, 16, 63, 7, 12, 14, 30),
                "SLH-DSA-SHAKE-128f" => new Params(SlhDsaAlgorithm.SlhDsaShake128f, OidShake_128f, true, 16, 66, 22, 6, 33, 34),
                "SLH-DSA-SHAKE-192s" => new Params(SlhDsaAlgorithm.SlhDsaShake192s, OidShake_192s, true, 24, 63, 7, 14, 17, 39),
                "SLH-DSA-SHAKE-192f" => new Params(SlhDsaAlgorithm.SlhDsaShake192f, OidShake_192f, true, 24, 66, 22, 8, 33, 42),
                "SLH-DSA-SHAKE-256s" => new Params(SlhDsaAlgorithm.SlhDsaShake256s, OidShake_256s, true, 32, 64, 8, 14, 22, 47),
                "SLH-DSA-SHAKE-256f" => new Params(SlhDsaAlgorithm.SlhDsaShake256f, OidShake_256f, true, 32, 68, 17, 9, 35, 49),
                _ => throw new CryptographicException($"Unsupported SLH-DSA algorithm: '{algorithm.Name}'.")
            };
        }

        internal static SlhDsaAlgorithm GetAlgorithmFromOid(string oid)
        {
            return oid switch
            {
                OidSha2_128s => SlhDsaAlgorithm.SlhDsaSha2_128s,
                OidSha2_128f => SlhDsaAlgorithm.SlhDsaSha2_128f,
                OidSha2_192s => SlhDsaAlgorithm.SlhDsaSha2_192s,
                OidSha2_192f => SlhDsaAlgorithm.SlhDsaSha2_192f,
                OidSha2_256s => SlhDsaAlgorithm.SlhDsaSha2_256s,
                OidSha2_256f => SlhDsaAlgorithm.SlhDsaSha2_256f,
                OidShake_128s => SlhDsaAlgorithm.SlhDsaShake128s,
                OidShake_128f => SlhDsaAlgorithm.SlhDsaShake128f,
                OidShake_192s => SlhDsaAlgorithm.SlhDsaShake192s,
                OidShake_192f => SlhDsaAlgorithm.SlhDsaShake192f,
                OidShake_256s => SlhDsaAlgorithm.SlhDsaShake256s,
                OidShake_256f => SlhDsaAlgorithm.SlhDsaShake256f,
                _ => throw new CryptographicException($"Unsupported SLH-DSA algorithm OID: '{oid}'.")
            };
        }

        internal static string GetOid(SlhDsaAlgorithm algorithm) => GetParams(algorithm).Oid;

        /// <summary>
        /// FIPS 205 Algorithm 21: slh_keygen().
        /// Generates SK = SK.seed || SK.prf || PK.seed || PK.root (4n bytes)
        /// and PK = PK.seed || PK.root (2n bytes).
        /// </summary>
        internal static void GenerateKey(SlhDsaAlgorithm algorithm, out byte[] privateKey, out byte[] publicKey)
        {
            Params p = GetParams(algorithm);
            int n = p.N;
            byte[] sk = new byte[4 * n];
            RandomNumberGenerator.Fill(sk.AsSpan(0, 3 * n));

            ReadOnlySpan<byte> skSeed = sk.AsSpan(0, n);
            ReadOnlySpan<byte> pkSeed = sk.AsSpan(2 * n, n);
            Span<byte> pkRoot = sk.AsSpan(3 * n, n);

            HashContext ctx = new HashContext(in p, pkSeed);
            Adrs adrs = default;
            adrs.SetLayerAddress((uint)(p.D - 1));
            XmssNode(in ctx, skSeed, 0, p.HPrime, pkSeed, adrs, pkRoot);

            byte[] pk = new byte[2 * n];
            Buffer.BlockCopy(sk, 2 * n, pk, 0, 2 * n);
            privateKey = sk;
            publicKey = pk;
        }

        /// <summary>
        /// FIPS 205 Algorithm 18: slh_keygen_internal(SK.seed, SK.prf, PK.seed).
        /// Deterministic key generation from a 3n-byte seed.
        /// </summary>
        internal static void GenerateKeyFromSeed(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> skPrf,
            ReadOnlySpan<byte> pkSeed,
            out byte[] privateKey,
            out byte[] publicKey)
        {
            Params p = GetParams(algorithm);
            int n = p.N;
            if (skSeed.Length != n || skPrf.Length != n || pkSeed.Length != n)
                throw new CryptographicException("Invalid SLH-DSA seed component length.");

            byte[] sk = new byte[4 * n];
            skSeed.CopyTo(sk.AsSpan(0, n));
            skPrf.CopyTo(sk.AsSpan(n, n));
            pkSeed.CopyTo(sk.AsSpan(2 * n, n));

            HashContext ctx = new HashContext(in p, pkSeed);
            Adrs adrs = default;
            adrs.SetLayerAddress((uint)(p.D - 1));
            XmssNode(in ctx, skSeed, 0, p.HPrime, pkSeed, adrs, sk.AsSpan(3 * n, n));

            byte[] pk = new byte[2 * n];
            Buffer.BlockCopy(sk, 2 * n, pk, 0, 2 * n);
            privateKey = sk;
            publicKey = pk;
        }

        /// <summary>
        /// FIPS 205 Algorithm 22: slh_sign(M, ctx, SK) — Pure SLH-DSA signing.
        /// M' = 0x00 || len(ctx) || ctx || M.
        /// </summary>
        internal static void SignData(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> privateKey,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            Span<byte> destination)
        {
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");

            Params p = GetParams(algorithm);
            if (privateKey.Length != 4 * p.N)
                throw new CryptographicException("Invalid SLH-DSA private key length.");
            if (destination.Length < p.SigBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] mPrime = new byte[2 + context.Length + data.Length];
            mPrime[0] = 0x00;
            mPrime[1] = (byte)context.Length;
            context.CopyTo(mPrime.AsSpan(2));
            data.CopyTo(mPrime.AsSpan(2 + context.Length));

            Span<byte> addrnd = stackalloc byte[p.N];
            RandomNumberGenerator.Fill(addrnd);
            try
            {
                SignInternal(in p, mPrime, privateKey, addrnd, destination);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(addrnd);
            }
        }

        /// <summary>
        /// FIPS 205 Algorithm 24: slh_verify(M, SIG, ctx, PK) — Pure SLH-DSA verification.
        /// </summary>
        internal static bool VerifyData(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> data,
            ReadOnlySpan<byte> context,
            ReadOnlySpan<byte> signature)
        {
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");

            Params p = GetParams(algorithm);
            if (publicKey.Length != 2 * p.N || signature.Length != p.SigBytes)
                return false;

            byte[] mPrime = new byte[2 + context.Length + data.Length];
            mPrime[0] = 0x00;
            mPrime[1] = (byte)context.Length;
            context.CopyTo(mPrime.AsSpan(2));
            data.CopyTo(mPrime.AsSpan(2 + context.Length));

            return VerifyInternal(in p, mPrime, signature, publicKey);
        }

        /// <summary>
        /// FIPS 205 Algorithm 23: hash_slh_sign(PH_M, ctx, OID, SK) — HashSLH-DSA pre-hash signing.
        /// M' = 0x01 || len(ctx) || ctx || DER(OID) || PH_M.
        /// </summary>
        internal static void SignPreHash(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> privateKey,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            Span<byte> destination)
        {
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);

            Params p = GetParams(algorithm);
            if (privateKey.Length != 4 * p.N)
                throw new CryptographicException("Invalid SLH-DSA private key length.");
            if (destination.Length < p.SigBytes)
                throw new ArgumentException("Destination buffer is too small.", nameof(destination));

            byte[] oidDer = Asn1Helper.EncodeOid(hashAlgorithmOid);
            byte[] mPrime = new byte[2 + context.Length + oidDer.Length + hash.Length];
            mPrime[0] = 0x01;
            mPrime[1] = (byte)context.Length;
            context.CopyTo(mPrime.AsSpan(2));
            oidDer.CopyTo(mPrime.AsSpan(2 + context.Length));
            hash.CopyTo(mPrime.AsSpan(2 + context.Length + oidDer.Length));

            Span<byte> addrnd = stackalloc byte[p.N];
            RandomNumberGenerator.Fill(addrnd);
            try
            {
                SignInternal(in p, mPrime, privateKey, addrnd, destination);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(addrnd);
            }
        }

        /// <summary>
        /// FIPS 205 Algorithm 25: hash_slh_verify(PH_M, SIG, ctx, OID, PK) — HashSLH-DSA pre-hash verification.
        /// </summary>
        internal static bool VerifyPreHash(
            SlhDsaAlgorithm algorithm,
            ReadOnlySpan<byte> publicKey,
            ReadOnlySpan<byte> hash,
            ReadOnlySpan<byte> context,
            string hashAlgorithmOid,
            ReadOnlySpan<byte> signature)
        {
            if (context.Length > 255)
                throw new ArgumentOutOfRangeException(nameof(context), "SLH-DSA context length must not exceed 255 bytes.");
            ArgumentException.ThrowIfNullOrEmpty(hashAlgorithmOid);

            Params p = GetParams(algorithm);
            if (publicKey.Length != 2 * p.N || signature.Length != p.SigBytes)
                return false;

            byte[] oidDer = Asn1Helper.EncodeOid(hashAlgorithmOid);
            byte[] mPrime = new byte[2 + context.Length + oidDer.Length + hash.Length];
            mPrime[0] = 0x01;
            mPrime[1] = (byte)context.Length;
            context.CopyTo(mPrime.AsSpan(2));
            oidDer.CopyTo(mPrime.AsSpan(2 + context.Length));
            hash.CopyTo(mPrime.AsSpan(2 + context.Length + oidDer.Length));

            return VerifyInternal(in p, mPrime, signature, publicKey);
        }

        /// <summary>
        /// FIPS 205 Algorithm 19: slh_sign_internal(M', SK, addrnd).
        /// </summary>
        internal static void SignInternal(
            in Params p,
            ReadOnlySpan<byte> mPrime,
            ReadOnlySpan<byte> sk,
            ReadOnlySpan<byte> optRand,
            Span<byte> sig)
        {
            int n = p.N;
            ReadOnlySpan<byte> skSeed = sk.Slice(0, n);
            ReadOnlySpan<byte> skPrf = sk.Slice(n, n);
            ReadOnlySpan<byte> pkSeed = sk.Slice(2 * n, n);
            ReadOnlySpan<byte> pkRoot = sk.Slice(3 * n, n);

            HashContext ctx = new HashContext(in p, pkSeed);

            // R = PRF_msg(SK.prf, opt_rand, M')
            Span<byte> r = sig.Slice(0, n);
            PrfMsg(in p, skPrf, optRand, mPrime, r);

            // digest = H_msg(R, PK.seed, PK.root, M')
            Span<byte> digest = stackalloc byte[p.M];
            HMsg(in p, r, pkSeed, pkRoot, mPrime, digest);

            ParseDigest(in p, digest, out ReadOnlySpan<byte> md, out ulong idxTree, out uint idxLeaf);

            // FORS signature
            Adrs adrs = default;
            adrs.SetTreeAddress(idxTree);
            adrs.SetTypeAndClear(AdrsTypeForsTree);
            adrs.SetKeyPairAddress(idxLeaf);

            int forsSigLen = p.K * (1 + p.A) * n;
            Span<byte> sigFors = sig.Slice(n, forsSigLen);
            ForsSign(in ctx, md, skSeed, pkSeed, adrs, sigFors);

            // Compute FORS public key to sign with Hypertree
            Span<byte> pkFors = stackalloc byte[n];
            ForsPkFromSig(in ctx, sigFors, md, pkSeed, adrs, pkFors);

            // Hypertree signature
            Span<byte> sigHt = sig.Slice(n + forsSigLen, p.SigBytes - n - forsSigLen);
            HtSign(in ctx, pkFors, skSeed, pkSeed, idxTree, idxLeaf, sigHt);
        }

        /// <summary>
        /// FIPS 205 Algorithm 20: slh_verify_internal(M', SIG, PK).
        /// </summary>
        internal static bool VerifyInternal(
            in Params p,
            ReadOnlySpan<byte> mPrime,
            ReadOnlySpan<byte> sig,
            ReadOnlySpan<byte> pk)
        {
            int n = p.N;
            if (sig.Length != p.SigBytes || pk.Length != 2 * n)
                return false;

            ReadOnlySpan<byte> pkSeed = pk.Slice(0, n);
            ReadOnlySpan<byte> pkRoot = pk.Slice(n, n);

            HashContext ctx = new HashContext(in p, pkSeed);

            ReadOnlySpan<byte> r = sig.Slice(0, n);
            int forsSigLen = p.K * (1 + p.A) * n;
            ReadOnlySpan<byte> sigFors = sig.Slice(n, forsSigLen);
            ReadOnlySpan<byte> sigHt = sig.Slice(n + forsSigLen, p.SigBytes - n - forsSigLen);

            Span<byte> digest = stackalloc byte[p.M];
            HMsg(in p, r, pkSeed, pkRoot, mPrime, digest);

            ParseDigest(in p, digest, out ReadOnlySpan<byte> md, out ulong idxTree, out uint idxLeaf);

            Adrs adrs = default;
            adrs.SetTreeAddress(idxTree);
            adrs.SetTypeAndClear(AdrsTypeForsTree);
            adrs.SetKeyPairAddress(idxLeaf);

            Span<byte> pkFors = stackalloc byte[n];
            ForsPkFromSig(in ctx, sigFors, md, pkSeed, adrs, pkFors);

            return HtVerify(in ctx, pkFors, sigHt, pkSeed, idxTree, idxLeaf, pkRoot);
        }

        private static void ParseDigest(
            in Params p,
            ReadOnlySpan<byte> digest,
            out ReadOnlySpan<byte> md,
            out ulong idxTree,
            out uint idxLeaf)
        {
            int mdLen = (p.K * p.A + 7) >> 3;
            int treeBits = p.H - p.HPrime;
            int treeLen = (treeBits + 7) >> 3;
            int leafLen = (p.HPrime + 7) >> 3;

            md = digest.Slice(0, mdLen);
            ReadOnlySpan<byte> tmpTree = digest.Slice(mdLen, treeLen);
            ReadOnlySpan<byte> tmpLeaf = digest.Slice(mdLen + treeLen, leafLen);

            ulong rawTree = ToUInt64BigEndian(tmpTree);
            ulong treeMask = treeBits >= 64 ? ulong.MaxValue : ((1UL << treeBits) - 1UL);
            idxTree = rawTree & treeMask;

            ulong rawLeaf = ToUInt64BigEndian(tmpLeaf);
            idxLeaf = (uint)(rawLeaf & ((1UL << p.HPrime) - 1UL));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong ToUInt64BigEndian(ReadOnlySpan<byte> bytes)
        {
            ulong acc = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                acc = (acc << 8) | bytes[i];
            }
            return acc;
        }

        // =========================================================================
        // WOTS+ (FIPS 205 Section 5, Algorithms 5-8)
        // =========================================================================

        private static void WotsChain(
            in HashContext ctx,
            ReadOnlySpan<byte> x,
            int start,
            int steps,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            x.Slice(0, n).CopyTo(output);
            for (int j = start; j < start + steps; j++)
            {
                adrs.SetHashAddress((uint)j);
                ctx.F(pkSeed, in adrs, output.Slice(0, n), output.Slice(0, n));
            }
        }

        private static void WotsPkGen(
            in HashContext ctx,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            int len = ctx.P.Len;
            uint keyPair = adrs.GetKeyPairAddress();

            Adrs skAdrs = adrs;
            skAdrs.SetTypeAndClear(AdrsTypeWotsPrf);
            skAdrs.SetKeyPairAddress(keyPair);

            Span<byte> tmp = stackalloc byte[len * n];
            Span<byte> sk = stackalloc byte[n];

            for (int i = 0; i < len; i++)
            {
                skAdrs.SetChainAddress((uint)i);
                ctx.Prf(pkSeed, skSeed, in skAdrs, sk);
                adrs.SetChainAddress((uint)i);
                WotsChain(in ctx, sk, 0, 15, pkSeed, adrs, tmp.Slice(i * n, n));
            }

            CryptographicOperations.ZeroMemory(sk);

            Adrs wotsPkAdrs = adrs;
            wotsPkAdrs.SetTypeAndClear(AdrsTypeWotsPk);
            wotsPkAdrs.SetKeyPairAddress(keyPair);
            ctx.TL(pkSeed, in wotsPkAdrs, tmp, output);
        }

        private static void ComputeWotsDigits(in Params p, ReadOnlySpan<byte> m, Span<int> digits)
        {
            int n = p.N;
            int len1 = p.Len1;
            int csum = 0;
            for (int i = 0; i < n; i++)
            {
                int hi = m[i] >> 4;
                int lo = m[i] & 0x0F;
                digits[2 * i] = hi;
                digits[2 * i + 1] = lo;
                csum += (15 - hi) + (15 - lo);
            }

            // len2 = 3, lg_w = 4 -> 12-bit checksum left-shifted by 4 into 2 bytes -> 3 nibbles
            digits[len1] = (csum >> 8) & 0x0F;
            digits[len1 + 1] = (csum >> 4) & 0x0F;
            digits[len1 + 2] = csum & 0x0F;
        }

        private static void WotsSign(
            in HashContext ctx,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> sig)
        {
            int n = ctx.P.N;
            int len = ctx.P.Len;
            Span<int> digits = stackalloc int[len];
            ComputeWotsDigits(in ctx.P, m, digits);

            uint keyPair = adrs.GetKeyPairAddress();
            Adrs skAdrs = adrs;
            skAdrs.SetTypeAndClear(AdrsTypeWotsPrf);
            skAdrs.SetKeyPairAddress(keyPair);

            Span<byte> sk = stackalloc byte[n];
            for (int i = 0; i < len; i++)
            {
                skAdrs.SetChainAddress((uint)i);
                ctx.Prf(pkSeed, skSeed, in skAdrs, sk);
                adrs.SetChainAddress((uint)i);
                WotsChain(in ctx, sk, 0, digits[i], pkSeed, adrs, sig.Slice(i * n, n));
            }

            CryptographicOperations.ZeroMemory(sk);
        }

        private static void WotsPkFromSig(
            in HashContext ctx,
            ReadOnlySpan<byte> sig,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            int len = ctx.P.Len;
            Span<int> digits = stackalloc int[len];
            ComputeWotsDigits(in ctx.P, m, digits);

            Span<byte> tmp = stackalloc byte[len * n];
            for (int i = 0; i < len; i++)
            {
                adrs.SetChainAddress((uint)i);
                WotsChain(in ctx, sig.Slice(i * n, n), digits[i], 15 - digits[i], pkSeed, adrs, tmp.Slice(i * n, n));
            }

            Adrs wotsPkAdrs = adrs;
            wotsPkAdrs.SetTypeAndClear(AdrsTypeWotsPk);
            wotsPkAdrs.SetKeyPairAddress(adrs.GetKeyPairAddress());
            ctx.TL(pkSeed, in wotsPkAdrs, tmp, output);
        }

        // =========================================================================
        // XMSS (FIPS 205 Section 6, Algorithms 9-11)
        // =========================================================================

        private static void XmssNode(
            in HashContext ctx,
            ReadOnlySpan<byte> skSeed,
            uint i,
            int z,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            if (z == 0)
            {
                adrs.SetTypeAndClear(AdrsTypeWotsHash);
                adrs.SetKeyPairAddress(i);
                WotsPkGen(in ctx, skSeed, pkSeed, adrs, output);
            }
            else
            {
                int n = ctx.P.N;
                Span<byte> children = stackalloc byte[2 * n];
                XmssNode(in ctx, skSeed, 2 * i, z - 1, pkSeed, adrs, children.Slice(0, n));
                XmssNode(in ctx, skSeed, 2 * i + 1, z - 1, pkSeed, adrs, children.Slice(n, n));
                adrs.SetTypeAndClear(AdrsTypeTree);
                adrs.SetTreeHeight((uint)z);
                adrs.SetTreeIndex(i);
                ctx.H(pkSeed, in adrs, children, output);
            }
        }

        private static void XmssSign(
            in HashContext ctx,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> skSeed,
            uint idx,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> sigXmss)
        {
            int n = ctx.P.N;
            int wotsSigLen = ctx.P.Len * n;

            // Compute authentication path AUTH[0..h'-1]
            for (int j = 0; j < ctx.P.HPrime; j++)
            {
                uint k = (idx >> j) ^ 1u;
                XmssNode(in ctx, skSeed, k, j, pkSeed, adrs, sigXmss.Slice(wotsSigLen + j * n, n));
            }

            adrs.SetTypeAndClear(AdrsTypeWotsHash);
            adrs.SetKeyPairAddress(idx);
            WotsSign(in ctx, m, skSeed, pkSeed, adrs, sigXmss.Slice(0, wotsSigLen));
        }

        private static void XmssPkFromSig(
            in HashContext ctx,
            uint idx,
            ReadOnlySpan<byte> sigXmss,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            int wotsSigLen = ctx.P.Len * n;

            adrs.SetTypeAndClear(AdrsTypeWotsHash);
            adrs.SetKeyPairAddress(idx);
            WotsPkFromSig(in ctx, sigXmss.Slice(0, wotsSigLen), m, pkSeed, adrs, output);

            adrs.SetTypeAndClear(AdrsTypeTree);
            adrs.SetTreeIndex(idx);

            Span<byte> pair = stackalloc byte[2 * n];
            for (int k = 0; k < ctx.P.HPrime; k++)
            {
                adrs.SetTreeHeight((uint)(k + 1));
                ReadOnlySpan<byte> authK = sigXmss.Slice(wotsSigLen + k * n, n);
                uint curIdx = adrs.GetTreeIndex();
                if (((idx >> k) & 1u) == 0)
                {
                    adrs.SetTreeIndex(curIdx >> 1);
                    output.Slice(0, n).CopyTo(pair.Slice(0, n));
                    authK.CopyTo(pair.Slice(n, n));
                }
                else
                {
                    adrs.SetTreeIndex((curIdx - 1u) >> 1);
                    authK.CopyTo(pair.Slice(0, n));
                    output.Slice(0, n).CopyTo(pair.Slice(n, n));
                }
                ctx.H(pkSeed, in adrs, pair, output);
            }
        }

        // =========================================================================
        // Hypertree (FIPS 205 Section 7, Algorithms 12-13)
        // =========================================================================

        private static void HtSign(
            in HashContext ctx,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> pkSeed,
            ulong idxTree,
            uint idxLeaf,
            Span<byte> sigHt)
        {
            int n = ctx.P.N;
            int xmssSigLen = (ctx.P.Len + ctx.P.HPrime) * n;
            ulong leafMask = (1UL << ctx.P.HPrime) - 1UL;

            Adrs adrs = default;
            adrs.SetLayerAddress(0);
            adrs.SetTreeAddress(idxTree);

            Span<byte> sigTmp = sigHt.Slice(0, xmssSigLen);
            XmssSign(in ctx, m, skSeed, idxLeaf, pkSeed, adrs, sigTmp);

            Span<byte> root = stackalloc byte[n];
            if (ctx.P.D > 1)
            {
                XmssPkFromSig(in ctx, idxLeaf, sigTmp, m, pkSeed, adrs, root);
            }

            for (int j = 1; j < ctx.P.D; j++)
            {
                idxLeaf = (uint)(idxTree & leafMask);
                idxTree >>= ctx.P.HPrime;
                adrs.SetLayerAddress((uint)j);
                adrs.SetTreeAddress(idxTree);

                sigTmp = sigHt.Slice(j * xmssSigLen, xmssSigLen);
                XmssSign(in ctx, root, skSeed, idxLeaf, pkSeed, adrs, sigTmp);

                if (j < ctx.P.D - 1)
                {
                    XmssPkFromSig(in ctx, idxLeaf, sigTmp, root, pkSeed, adrs, root);
                }
            }
        }

        private static bool HtVerify(
            in HashContext ctx,
            ReadOnlySpan<byte> m,
            ReadOnlySpan<byte> sigHt,
            ReadOnlySpan<byte> pkSeed,
            ulong idxTree,
            uint idxLeaf,
            ReadOnlySpan<byte> pkRoot)
        {
            int n = ctx.P.N;
            int xmssSigLen = (ctx.P.Len + ctx.P.HPrime) * n;
            ulong leafMask = (1UL << ctx.P.HPrime) - 1UL;

            Adrs adrs = default;
            adrs.SetLayerAddress(0);
            adrs.SetTreeAddress(idxTree);

            Span<byte> node = stackalloc byte[n];
            XmssPkFromSig(in ctx, idxLeaf, sigHt.Slice(0, xmssSigLen), m, pkSeed, adrs, node);

            for (int j = 1; j < ctx.P.D; j++)
            {
                idxLeaf = (uint)(idxTree & leafMask);
                idxTree >>= ctx.P.HPrime;
                adrs.SetLayerAddress((uint)j);
                adrs.SetTreeAddress(idxTree);
                XmssPkFromSig(in ctx, idxLeaf, sigHt.Slice(j * xmssSigLen, xmssSigLen), node, pkSeed, adrs, node);
            }

            return CryptographicOperations.FixedTimeEquals(node, pkRoot);
        }

        // =========================================================================
        // FORS (FIPS 205 Section 8, Algorithms 14-17)
        // =========================================================================

        private static void Base2B(ReadOnlySpan<byte> x, int b, Span<uint> output)
        {
            int inIdx = 0;
            int bits = 0;
            uint total = 0;
            uint mask = (1u << b) - 1u;

            for (int outIdx = 0; outIdx < output.Length; outIdx++)
            {
                while (bits < b)
                {
                    total = (total << 8) | x[inIdx++];
                    bits += 8;
                }
                bits -= b;
                output[outIdx] = (total >> bits) & mask;
            }
        }

        private static void ForsSkGen(
            in HashContext ctx,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> pkSeed,
            in Adrs adrs,
            uint idx,
            Span<byte> output)
        {
            Adrs skAdrs = adrs;
            skAdrs.SetTypeAndClear(AdrsTypeForsPrf);
            skAdrs.SetKeyPairAddress(adrs.GetKeyPairAddress());
            skAdrs.SetTreeIndex(idx);
            ctx.Prf(pkSeed, skSeed, in skAdrs, output);
        }

        private static void ForsNode(
            in HashContext ctx,
            ReadOnlySpan<byte> skSeed,
            uint i,
            int z,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            if (z == 0)
            {
                Span<byte> sk = stackalloc byte[n];
                ForsSkGen(in ctx, skSeed, pkSeed, in adrs, i, sk);
                adrs.SetTreeHeight(0);
                adrs.SetTreeIndex(i);
                ctx.F(pkSeed, in adrs, sk, output);
                CryptographicOperations.ZeroMemory(sk);
            }
            else
            {
                Span<byte> children = stackalloc byte[2 * n];
                ForsNode(in ctx, skSeed, 2 * i, z - 1, pkSeed, adrs, children.Slice(0, n));
                ForsNode(in ctx, skSeed, 2 * i + 1, z - 1, pkSeed, adrs, children.Slice(n, n));
                adrs.SetTreeHeight((uint)z);
                adrs.SetTreeIndex(i);
                ctx.H(pkSeed, in adrs, children, output);
            }
        }

        private static void ForsSign(
            in HashContext ctx,
            ReadOnlySpan<byte> md,
            ReadOnlySpan<byte> skSeed,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> sigFors)
        {
            int n = ctx.P.N;
            int k = ctx.P.K;
            int a = ctx.P.A;

            Span<uint> indices = stackalloc uint[k];
            Base2B(md, a, indices);

            int treeEntryLen = (1 + a) * n;
            for (int i = 0; i < k; i++)
            {
                Span<byte> entry = sigFors.Slice(i * treeEntryLen, treeEntryLen);
                uint idx = indices[i];
                ForsSkGen(in ctx, skSeed, pkSeed, in adrs, ((uint)i << a) + idx, entry.Slice(0, n));
                for (int j = 0; j < a; j++)
                {
                    uint s = (idx >> j) ^ 1u;
                    ForsNode(in ctx, skSeed, ((uint)i << (a - j)) + s, j, pkSeed, adrs, entry.Slice((1 + j) * n, n));
                }
            }
        }

        private static void ForsPkFromSig(
            in HashContext ctx,
            ReadOnlySpan<byte> sigFors,
            ReadOnlySpan<byte> md,
            ReadOnlySpan<byte> pkSeed,
            Adrs adrs,
            Span<byte> output)
        {
            int n = ctx.P.N;
            int k = ctx.P.K;
            int a = ctx.P.A;

            Span<uint> indices = stackalloc uint[k];
            Base2B(md, a, indices);

            Span<byte> roots = stackalloc byte[k * n];
            Span<byte> node = stackalloc byte[n];
            Span<byte> pair = stackalloc byte[2 * n];
            int treeEntryLen = (1 + a) * n;

            for (int i = 0; i < k; i++)
            {
                ReadOnlySpan<byte> entry = sigFors.Slice(i * treeEntryLen, treeEntryLen);
                ReadOnlySpan<byte> sk = entry.Slice(0, n);
                uint idx = indices[i];

                adrs.SetTreeHeight(0);
                adrs.SetTreeIndex(((uint)i << a) + idx);
                ctx.F(pkSeed, in adrs, sk, node);

                for (int j = 0; j < a; j++)
                {
                    adrs.SetTreeHeight((uint)(j + 1));
                    ReadOnlySpan<byte> authJ = entry.Slice((1 + j) * n, n);
                    uint curIdx = adrs.GetTreeIndex();
                    if (((idx >> j) & 1u) == 0)
                    {
                        adrs.SetTreeIndex(curIdx >> 1);
                        node.CopyTo(pair.Slice(0, n));
                        authJ.CopyTo(pair.Slice(n, n));
                    }
                    else
                    {
                        adrs.SetTreeIndex((curIdx - 1u) >> 1);
                        authJ.CopyTo(pair.Slice(0, n));
                        node.CopyTo(pair.Slice(n, n));
                    }
                    ctx.H(pkSeed, in adrs, pair, node);
                }

                node.CopyTo(roots.Slice(i * n, n));
            }

            Adrs forsPkAdrs = adrs;
            forsPkAdrs.SetTypeAndClear(AdrsTypeForsRoots);
            forsPkAdrs.SetKeyPairAddress(adrs.GetKeyPairAddress());
            ctx.TL(pkSeed, in forsPkAdrs, roots, output);
        }

        // =========================================================================
        // H_msg and PRF_msg (FIPS 205 Section 11.1 & 11.2)
        // =========================================================================

        private static void PrfMsg(
            in Params p,
            ReadOnlySpan<byte> skPrf,
            ReadOnlySpan<byte> optRand,
            ReadOnlySpan<byte> mPrime,
            Span<byte> output)
        {
            int n = p.N;
            if (p.IsShake)
            {
                byte[] buf = new byte[n + n + mPrime.Length];
                try
                {
                    skPrf.CopyTo(buf.AsSpan(0, n));
                    optRand.CopyTo(buf.AsSpan(n, n));
                    mPrime.CopyTo(buf.AsSpan(2 * n));
                    Shake256.HashData(buf, output.Slice(0, n));
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(buf);
                }
            }
            else if (n == 16)
            {
                // Cat 1 SHA2: Trunc_n(HMAC-SHA-256(SK.prf, opt_rand || M'))
                byte[] data = new byte[n + mPrime.Length];
                optRand.CopyTo(data.AsSpan(0, n));
                mPrime.CopyTo(data.AsSpan(n));
                Span<byte> mac = stackalloc byte[32];
                HMACSHA256.HashData(skPrf, data, mac);
                mac.Slice(0, n).CopyTo(output);
                CryptographicOperations.ZeroMemory(mac);
            }
            else
            {
                // Cat 3/5 SHA2: Trunc_n(HMAC-SHA-512(SK.prf, opt_rand || M'))
                byte[] data = new byte[n + mPrime.Length];
                optRand.CopyTo(data.AsSpan(0, n));
                mPrime.CopyTo(data.AsSpan(n));
                Span<byte> mac = stackalloc byte[64];
                HMACSHA512.HashData(skPrf, data, mac);
                mac.Slice(0, n).CopyTo(output);
                CryptographicOperations.ZeroMemory(mac);
            }
        }

        private static void HMsg(
            in Params p,
            ReadOnlySpan<byte> r,
            ReadOnlySpan<byte> pkSeed,
            ReadOnlySpan<byte> pkRoot,
            ReadOnlySpan<byte> mPrime,
            Span<byte> output)
        {
            int n = p.N;
            byte[] buf = new byte[3 * n + mPrime.Length];
            r.CopyTo(buf.AsSpan(0, n));
            pkSeed.CopyTo(buf.AsSpan(n, n));
            pkRoot.CopyTo(buf.AsSpan(2 * n, n));
            mPrime.CopyTo(buf.AsSpan(3 * n));

            if (p.IsShake)
            {
                Shake256.HashData(buf, output.Slice(0, p.M));
            }
            else if (n == 16)
            {
                // MGF1-SHA-256(R || PK.seed || SHA-256(R || PK.seed || PK.root || M'), m)
                Span<byte> mgfSeed = stackalloc byte[2 * n + 32];
                r.CopyTo(mgfSeed.Slice(0, n));
                pkSeed.CopyTo(mgfSeed.Slice(n, n));
                SHA256.HashData(buf, mgfSeed.Slice(2 * n, 32));
                Mgf1Sha256(mgfSeed, output.Slice(0, p.M));
            }
            else
            {
                // MGF1-SHA-512(R || PK.seed || SHA-512(R || PK.seed || PK.root || M'), m)
                Span<byte> mgfSeed = stackalloc byte[2 * n + 64];
                r.CopyTo(mgfSeed.Slice(0, n));
                pkSeed.CopyTo(mgfSeed.Slice(n, n));
                SHA512.HashData(buf, mgfSeed.Slice(2 * n, 64));
                Mgf1Sha512(mgfSeed, output.Slice(0, p.M));
            }
        }

        private static void Mgf1Sha256(ReadOnlySpan<byte> seed, Span<byte> output)
        {
            Span<byte> input = stackalloc byte[seed.Length + 4];
            seed.CopyTo(input);
            Span<byte> digest = stackalloc byte[32];

            uint counter = 0;
            int offset = 0;
            while (offset < output.Length)
            {
                WriteBE32(input, seed.Length, counter++);
                SHA256.HashData(input, digest);
                int take = Math.Min(32, output.Length - offset);
                digest.Slice(0, take).CopyTo(output.Slice(offset, take));
                offset += take;
            }
        }

        private static void Mgf1Sha512(ReadOnlySpan<byte> seed, Span<byte> output)
        {
            Span<byte> input = stackalloc byte[seed.Length + 4];
            seed.CopyTo(input);
            Span<byte> digest = stackalloc byte[64];

            uint counter = 0;
            int offset = 0;
            while (offset < output.Length)
            {
                WriteBE32(input, seed.Length, counter++);
                SHA512.HashData(input, digest);
                int take = Math.Min(64, output.Length - offset);
                digest.Slice(0, take).CopyTo(output.Slice(offset, take));
                offset += take;
            }
        }

        // =========================================================================
        // 32-byte ADRS & 22-byte Compressed ADRS^c (FIPS 205 Section 4.2 & 11.2)
        // =========================================================================

        private struct Adrs
        {
            public uint Layer;      // bytes 0..3
            public uint TreeHi;     // bytes 4..7 (always 0 for h - h' <= 64)
            public uint TreeMid;    // bytes 8..11 (high 32 bits of 64-bit tree address)
            public uint TreeLo;     // bytes 12..15 (low 32 bits of 64-bit tree address)
            public uint Type;       // bytes 16..19
            public uint Word5;      // bytes 20..23 (KeyPairAddress)
            public uint Word6;      // bytes 24..27 (ChainAddress / TreeHeight)
            public uint Word7;      // bytes 28..31 (HashAddress / TreeIndex)

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetLayerAddress(uint layer) => Layer = layer;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetTreeAddress(ulong tree)
            {
                TreeHi = 0;
                TreeMid = (uint)(tree >> 32);
                TreeLo = (uint)tree;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetTypeAndClear(uint type)
            {
                Type = type;
                Word5 = 0;
                Word6 = 0;
                Word7 = 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetKeyPairAddress(uint keyPair) => Word5 = keyPair;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly uint GetKeyPairAddress() => Word5;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetChainAddress(uint chain) => Word6 = chain;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetTreeHeight(uint height) => Word6 = height;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetHashAddress(uint hash) => Word7 = hash;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void SetTreeIndex(uint index) => Word7 = index;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly uint GetTreeIndex() => Word7;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly void WriteFull(Span<byte> dst)
            {
                WriteBE32(dst, 0, Layer);
                WriteBE32(dst, 4, TreeHi);
                WriteBE32(dst, 8, TreeMid);
                WriteBE32(dst, 12, TreeLo);
                WriteBE32(dst, 16, Type);
                WriteBE32(dst, 20, Word5);
                WriteBE32(dst, 24, Word6);
                WriteBE32(dst, 28, Word7);
            }

            /// <summary>
            /// Writes 22-byte compressed ADRS^c = ADRS[3] || ADRS[8..15] || ADRS[19] || ADRS[20..31].
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public readonly void WriteCompressed(Span<byte> dst)
            {
                dst[0] = (byte)Layer;
                WriteBE32(dst, 1, TreeMid);
                WriteBE32(dst, 5, TreeLo);
                dst[9] = (byte)Type;
                WriteBE32(dst, 10, Word5);
                WriteBE32(dst, 14, Word6);
                WriteBE32(dst, 18, Word7);
            }
        }

        // =========================================================================
        // Stack-only Tweakable Hash Context (precomputed SHA-256 / SHA-512 midstates)
        // =========================================================================

        private readonly struct HashContext
        {
            public readonly Params P;
            private readonly Sha256State _sha256Mid;
            private readonly Sha512State _sha512Mid;

            public HashContext(in Params p, ReadOnlySpan<byte> pkSeed)
            {
                P = p;
                if (!p.IsShake)
                {
                    Span<byte> block64 = stackalloc byte[64];
                    block64.Clear();
                    pkSeed.CopyTo(block64);
                    Sha256State s256 = Sha256State.Initial;
                    s256.Compress(block64);
                    _sha256Mid = s256;

                    if (p.N > 16)
                    {
                        Span<byte> block128 = stackalloc byte[128];
                        block128.Clear();
                        pkSeed.CopyTo(block128);
                        Sha512State s512 = Sha512State.Initial;
                        s512.Compress(block128);
                        _sha512Mid = s512;
                    }
                    else
                    {
                        _sha512Mid = default;
                    }
                }
                else
                {
                    _sha256Mid = default;
                    _sha512Mid = default;
                }
            }

            public void Prf(ReadOnlySpan<byte> pkSeed, ReadOnlySpan<byte> skSeed, in Adrs adrs, Span<byte> output)
            {
                F(pkSeed, in adrs, skSeed, output);
            }

            public void F(ReadOnlySpan<byte> pkSeed, in Adrs adrs, ReadOnlySpan<byte> m1, Span<byte> output)
            {
                int n = P.N;
                if (P.IsShake)
                {
                    Span<byte> buf = stackalloc byte[n + 32 + n];
                    pkSeed.CopyTo(buf.Slice(0, n));
                    adrs.WriteFull(buf.Slice(n, 32));
                    m1.Slice(0, n).CopyTo(buf.Slice(n + 32, n));
                    Shake256.HashData(buf, output.Slice(0, n));
                }
                else
                {
                    // Both Cat 1 and Cat 3/5 use SHA-256(PK.seed || pad(64-n) || ADRS^c || M1)
                    HashFromSha256Midstate(in _sha256Mid, in adrs, m1.Slice(0, n), output.Slice(0, n));
                }
            }

            public void H(ReadOnlySpan<byte> pkSeed, in Adrs adrs, ReadOnlySpan<byte> m2, Span<byte> output)
            {
                int n = P.N;
                if (P.IsShake)
                {
                    Span<byte> buf = stackalloc byte[n + 32 + 2 * n];
                    pkSeed.CopyTo(buf.Slice(0, n));
                    adrs.WriteFull(buf.Slice(n, 32));
                    m2.Slice(0, 2 * n).CopyTo(buf.Slice(n + 32, 2 * n));
                    Shake256.HashData(buf, output.Slice(0, n));
                }
                else if (n == 16)
                {
                    HashFromSha256Midstate(in _sha256Mid, in adrs, m2.Slice(0, 2 * n), output.Slice(0, n));
                }
                else
                {
                    HashFromSha512Midstate(in _sha512Mid, in adrs, m2.Slice(0, 2 * n), output.Slice(0, n));
                }
            }

            public void TL(ReadOnlySpan<byte> pkSeed, in Adrs adrs, ReadOnlySpan<byte> ml, Span<byte> output)
            {
                int n = P.N;
                if (P.IsShake)
                {
                    int total = n + 32 + ml.Length;
                    Span<byte> buf = stackalloc byte[total];
                    pkSeed.CopyTo(buf.Slice(0, n));
                    adrs.WriteFull(buf.Slice(n, 32));
                    ml.CopyTo(buf.Slice(n + 32));
                    Shake256.HashData(buf, output.Slice(0, n));
                }
                else if (n == 16)
                {
                    HashFromSha256Midstate(in _sha256Mid, in adrs, ml, output.Slice(0, n));
                }
                else
                {
                    HashFromSha512Midstate(in _sha512Mid, in adrs, ml, output.Slice(0, n));
                }
            }

            private static void HashFromSha256Midstate(in Sha256State midstate, in Adrs adrs, ReadOnlySpan<byte> payload, Span<byte> output)
            {
                Sha256State state = midstate;
                Span<byte> block = stackalloc byte[64];
                adrs.WriteCompressed(block.Slice(0, 22));

                int pos = 22;
                int offset = 0;
                while (offset < payload.Length)
                {
                    int space = 64 - pos;
                    int take = Math.Min(space, payload.Length - offset);
                    payload.Slice(offset, take).CopyTo(block.Slice(pos, take));
                    pos += take;
                    offset += take;
                    if (pos == 64)
                    {
                        state.Compress(block);
                        pos = 0;
                    }
                }

                ulong totalBitLen = (ulong)(64 + 22 + payload.Length) * 8UL;
                block[pos++] = 0x80;
                if (pos > 56)
                {
                    block.Slice(pos).Clear();
                    state.Compress(block);
                    block.Clear();
                }
                else
                {
                    block.Slice(pos, 56 - pos).Clear();
                }

                WriteBE64(block, 56, totalBitLen);
                state.Compress(block);
                state.WriteTruncated(output);
            }

            private static void HashFromSha512Midstate(in Sha512State midstate, in Adrs adrs, ReadOnlySpan<byte> payload, Span<byte> output)
            {
                Sha512State state = midstate;
                Span<byte> block = stackalloc byte[128];
                adrs.WriteCompressed(block.Slice(0, 22));

                int pos = 22;
                int offset = 0;
                while (offset < payload.Length)
                {
                    int space = 128 - pos;
                    int take = Math.Min(space, payload.Length - offset);
                    payload.Slice(offset, take).CopyTo(block.Slice(pos, take));
                    pos += take;
                    offset += take;
                    if (pos == 128)
                    {
                        state.Compress(block);
                        pos = 0;
                    }
                }

                ulong totalBitLen = (ulong)(128 + 22 + payload.Length) * 8UL;
                block[pos++] = 0x80;
                if (pos > 112)
                {
                    block.Slice(pos).Clear();
                    state.Compress(block);
                    block.Clear();
                }
                else
                {
                    block.Slice(pos, 112 - pos).Clear();
                }

                WriteBE64(block, 112, 0UL);
                WriteBE64(block, 120, totalBitLen);
                state.Compress(block);
                state.WriteTruncated(output);
            }
        }

        // =========================================================================
        // Stack-only SHA-256 & SHA-512 block compression for midstate reuse
        // =========================================================================

        private static readonly uint[] Sha256K = new uint[]
        {
            0x428a2f98u, 0x71374491u, 0xb5c0fbcfu, 0xe9b5dba5u, 0x3956c25bu, 0x59f111f1u, 0x923f82a4u, 0xab1c5ed5u,
            0xd807aa98u, 0x12835b01u, 0x243185beu, 0x550c7dc3u, 0x72be5d74u, 0x80deb1feu, 0x9bdc06a7u, 0xc19bf174u,
            0xe49b69c1u, 0xefbe4786u, 0x0fc19dc6u, 0x240ca1ccu, 0x2de92c6fu, 0x4a7484aau, 0x5cb0a9dcu, 0x76f988dau,
            0x983e5152u, 0xa831c66du, 0xb00327c8u, 0xbf597fc7u, 0xc6e00bf3u, 0xd5a79147u, 0x06ca6351u, 0x14292967u,
            0x27b70a85u, 0x2e1b2138u, 0x4d2c6dfcu, 0x53380d13u, 0x650a7354u, 0x766a0abbu, 0x81c2c92eu, 0x92722c85u,
            0xa2bfe8a1u, 0xa81a664bu, 0xc24b8b70u, 0xc76c51a3u, 0xd192e819u, 0xd6990624u, 0xf40e3585u, 0x106aa070u,
            0x19a4c116u, 0x1e376c08u, 0x2748774cu, 0x34b0bcb5u, 0x391c0cb3u, 0x4ed8aa4au, 0x5b9cca4fu, 0x682e6ff3u,
            0x748f82eeu, 0x78a5636fu, 0x84c87814u, 0x8cc70208u, 0x90befffau, 0xa4506cebu, 0xbef9a3f7u, 0xc67178f2u
        };

        private static readonly ulong[] Sha512K = new ulong[]
        {
            0x428a2f98d728ae22UL, 0x7137449123ef65cdUL, 0xb5c0fbcfec4d3b2fUL, 0xe9b5dba58189dbbcUL,
            0x3956c25bf348b538UL, 0x59f111f1b605d019UL, 0x923f82a4af194f9bUL, 0xab1c5ed5da6d8118UL,
            0xd807aa98a3030242UL, 0x12835b0145706fbeUL, 0x243185be4ee4b28cUL, 0x550c7dc3d5ffb4e2UL,
            0x72be5d74f27b896fUL, 0x80deb1fe3b1696b1UL, 0x9bdc06a725c71235UL, 0xc19bf174cf692694UL,
            0xe49b69c19ef14ad2UL, 0xefbe4786384f25e3UL, 0x0fc19dc68b8cd5b5UL, 0x240ca1cc77ac9c65UL,
            0x2de92c6f592b0275UL, 0x4a7484aa6ea6e483UL, 0x5cb0a9dcbd41fbd4UL, 0x76f988da831153b5UL,
            0x983e5152ee66dfabUL, 0xa831c66d2db43210UL, 0xb00327c898fb213fUL, 0xbf597fc7beef0ee4UL,
            0xc6e00bf33da88fc2UL, 0xd5a79147930aa725UL, 0x06ca6351e003826fUL, 0x142929670a0e6e70UL,
            0x27b70a8546d22ffcUL, 0x2e1b21385c26c926UL, 0x4d2c6dfc5ac42aedUL, 0x53380d139d95b3dfUL,
            0x650a73548baf63deUL, 0x766a0abb3c77b2a8UL, 0x81c2c92e47edaee6UL, 0x92722c851482353bUL,
            0xa2bfe8a14cf10364UL, 0xa81a664bbc423001UL, 0xc24b8b70d0f89791UL, 0xc76c51a30654be30UL,
            0xd192e819d6ef5218UL, 0xd69906245565a910UL, 0xf40e35855771202aUL, 0x106aa07032bbd1b8UL,
            0x19a4c116b8d2d0c8UL, 0x1e376c085141ab53UL, 0x2748774cdf8eeb99UL, 0x34b0bcb5e19b48a8UL,
            0x391c0cb3c5c95a63UL, 0x4ed8aa4ae3418acbUL, 0x5b9cca4f7763e373UL, 0x682e6ff3d6b2b8a3UL,
            0x748f82ee5defb2fcUL, 0x78a5636f43172f60UL, 0x84c87814a1f0ab72UL, 0x8cc702081a6439ecUL,
            0x90befffa23631e28UL, 0xa4506cebde82bde9UL, 0xbef9a3f7b2c67915UL, 0xc67178f2e372532bUL,
            0xca273eceea26619cUL, 0xd186b8c721c0c207UL, 0xeada7dd6cde0eb1eUL, 0xf57d4f7fee6ed178UL,
            0x06f067aa72176fbaUL, 0x0a637dc5a2c898a6UL, 0x113f9804bef90daeUL, 0x1b710b35131c471bUL,
            0x28db77f523047d84UL, 0x32caab7b40c72493UL, 0x3c9ebe0a15c9bebcUL, 0x431d67c49c100d4cUL,
            0x4cc5d4becb3e42b6UL, 0x597f299cfc657e2aUL, 0x5fcb6fab3ad6faecUL, 0x6c44198c4a475817UL
        };

        private struct Sha256State
        {
            public uint H0, H1, H2, H3, H4, H5, H6, H7;

            public static Sha256State Initial => new Sha256State
            {
                H0 = 0x6a09e667u,
                H1 = 0xbb67ae85u,
                H2 = 0x3c6ef372u,
                H3 = 0xa54ff53au,
                H4 = 0x510e527fu,
                H5 = 0x9b05688cu,
                H6 = 0x1f83d9abu,
                H7 = 0x5be0cd19u
            };

            public void Compress(ReadOnlySpan<byte> block)
            {
                Span<uint> w = stackalloc uint[64];
                for (int i = 0; i < 16; i++)
                {
                    int o = i * 4;
                    w[i] = ((uint)block[o] << 24) | ((uint)block[o + 1] << 16) | ((uint)block[o + 2] << 8) | block[o + 3];
                }
                for (int i = 16; i < 64; i++)
                {
                    uint s0 = RotR32(w[i - 15], 7) ^ RotR32(w[i - 15], 18) ^ (w[i - 15] >> 3);
                    uint s1 = RotR32(w[i - 2], 17) ^ RotR32(w[i - 2], 19) ^ (w[i - 2] >> 10);
                    w[i] = unchecked(w[i - 16] + s0 + w[i - 7] + s1);
                }

                uint a = H0, b = H1, c = H2, d = H3, e = H4, f = H5, g = H6, h = H7;
                uint[] k = Sha256K;
                for (int i = 0; i < 64; i++)
                {
                    uint s1 = RotR32(e, 6) ^ RotR32(e, 11) ^ RotR32(e, 25);
                    uint ch = (e & f) ^ (~e & g);
                    uint t1 = unchecked(h + s1 + ch + k[i] + w[i]);
                    uint s0 = RotR32(a, 2) ^ RotR32(a, 13) ^ RotR32(a, 22);
                    uint maj = (a & b) ^ (a & c) ^ (b & c);
                    uint t2 = unchecked(s0 + maj);

                    h = g; g = f; f = e; e = unchecked(d + t1);
                    d = c; c = b; b = a; a = unchecked(t1 + t2);
                }

                H0 = unchecked(H0 + a); H1 = unchecked(H1 + b); H2 = unchecked(H2 + c); H3 = unchecked(H3 + d);
                H4 = unchecked(H4 + e); H5 = unchecked(H5 + f); H6 = unchecked(H6 + g); H7 = unchecked(H7 + h);
            }

            public readonly void WriteTruncated(Span<byte> output)
            {
                Span<byte> full = stackalloc byte[32];
                WriteBE32(full, 0, H0); WriteBE32(full, 4, H1); WriteBE32(full, 8, H2); WriteBE32(full, 12, H3);
                WriteBE32(full, 16, H4); WriteBE32(full, 20, H5); WriteBE32(full, 24, H6); WriteBE32(full, 28, H7);
                full.Slice(0, output.Length).CopyTo(output);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static uint RotR32(uint x, int n) => (x >> n) | (x << (32 - n));
        }

        private struct Sha512State
        {
            public ulong H0, H1, H2, H3, H4, H5, H6, H7;

            public static Sha512State Initial => new Sha512State
            {
                H0 = 0x6a09e667f3bcc908UL,
                H1 = 0xbb67ae8584caa73bUL,
                H2 = 0x3c6ef372fe94f82bUL,
                H3 = 0xa54ff53a5f1d36f1UL,
                H4 = 0x510e527fade682d1UL,
                H5 = 0x9b05688c2b3e6c1fUL,
                H6 = 0x1f83d9abfb41bd6bUL,
                H7 = 0x5be0cd19137e2179UL
            };

            public void Compress(ReadOnlySpan<byte> block)
            {
                Span<ulong> w = stackalloc ulong[80];
                for (int i = 0; i < 16; i++)
                {
                    int o = i * 8;
                    w[i] = ((ulong)block[o] << 56) | ((ulong)block[o + 1] << 48) | ((ulong)block[o + 2] << 40) | ((ulong)block[o + 3] << 32)
                         | ((ulong)block[o + 4] << 24) | ((ulong)block[o + 5] << 16) | ((ulong)block[o + 6] << 8) | block[o + 7];
                }
                for (int i = 16; i < 80; i++)
                {
                    ulong s0 = RotR64(w[i - 15], 1) ^ RotR64(w[i - 15], 8) ^ (w[i - 15] >> 7);
                    ulong s1 = RotR64(w[i - 2], 19) ^ RotR64(w[i - 2], 61) ^ (w[i - 2] >> 6);
                    w[i] = unchecked(w[i - 16] + s0 + w[i - 7] + s1);
                }

                ulong a = H0, b = H1, c = H2, d = H3, e = H4, f = H5, g = H6, h = H7;
                ulong[] k = Sha512K;
                for (int i = 0; i < 80; i++)
                {
                    ulong s1 = RotR64(e, 14) ^ RotR64(e, 18) ^ RotR64(e, 41);
                    ulong ch = (e & f) ^ (~e & g);
                    ulong t1 = unchecked(h + s1 + ch + k[i] + w[i]);
                    ulong s0 = RotR64(a, 28) ^ RotR64(a, 34) ^ RotR64(a, 39);
                    ulong maj = (a & b) ^ (a & c) ^ (b & c);
                    ulong t2 = unchecked(s0 + maj);

                    h = g; g = f; f = e; e = unchecked(d + t1);
                    d = c; c = b; b = a; a = unchecked(t1 + t2);
                }

                H0 = unchecked(H0 + a); H1 = unchecked(H1 + b); H2 = unchecked(H2 + c); H3 = unchecked(H3 + d);
                H4 = unchecked(H4 + e); H5 = unchecked(H5 + f); H6 = unchecked(H6 + g); H7 = unchecked(H7 + h);
            }

            public readonly void WriteTruncated(Span<byte> output)
            {
                Span<byte> full = stackalloc byte[64];
                WriteBE64(full, 0, H0); WriteBE64(full, 8, H1); WriteBE64(full, 16, H2); WriteBE64(full, 24, H3);
                WriteBE64(full, 32, H4); WriteBE64(full, 40, H5); WriteBE64(full, 48, H6); WriteBE64(full, 56, H7);
                full.Slice(0, output.Length).CopyTo(output);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static ulong RotR64(ulong x, int n) => (x >> n) | (x << (64 - n));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteBE32(Span<byte> dst, int offset, uint val)
        {
            dst[offset] = (byte)(val >> 24);
            dst[offset + 1] = (byte)(val >> 16);
            dst[offset + 2] = (byte)(val >> 8);
            dst[offset + 3] = (byte)val;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteBE64(Span<byte> dst, int offset, ulong val)
        {
            dst[offset] = (byte)(val >> 56);
            dst[offset + 1] = (byte)(val >> 48);
            dst[offset + 2] = (byte)(val >> 40);
            dst[offset + 3] = (byte)(val >> 32);
            dst[offset + 4] = (byte)(val >> 24);
            dst[offset + 5] = (byte)(val >> 16);
            dst[offset + 6] = (byte)(val >> 8);
            dst[offset + 7] = (byte)val;
        }
    }
}
