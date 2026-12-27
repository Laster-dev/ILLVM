using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class CryptographyTests
{
    [IllvmTest("crypto", Name = "PnseWaveCryptoAsn1X509", Order = 800)]
    public static void TestPnseWaveCryptoAsn1X509()
    {
        Console.WriteLine("\n[Test] PNSE Wave: SHAKE128/256 Clone+Read, CNG/DSA PBES2+CSP+XML, X500/SAN/AKI/AIA, CSR, CRL & PKCS#12");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Formats.Asn1;
            using System.Numerics;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;

            public static class Program
            {
                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    byte[] msg = Encoding.UTF8.GetBytes("ILLVM-PNSE-Wave-Crypto-ASN1-X509-Vector");
                    byte[] tampered = Encoding.UTF8.GetBytes("ILLVM-PNSE-Wave-Crypto-ASN1-X509-Tamper");
                    string pwd = "correct-horse-battery-staple";
                    string wrongPwd = "wrong-password-123";

                    // 1. Shake128 / Shake256 streaming Clone() + incremental Read() byte-exact equality
                    bool shakeOk;
                    {
                        byte[] part1 = Encoding.ASCII.GetBytes("The quick brown fox ");
                        byte[] part2 = Encoding.ASCII.GetBytes("jumps over the lazy dog");
                        byte[] full = Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog");

                        byte[] ref128 = Shake128.HashData(full, 64);
                        using var s128 = new Shake128();
                        s128.AppendData(part1);
                        using var s128Clone = s128.Clone();
                        s128.AppendData(part2);
                        s128Clone.AppendData(part2);

                        byte[] chunkA = s128.Read(21);
                        byte[] chunkB = new byte[43];
                        s128.Read(chunkB);
                        byte[] combined128 = new byte[64];
                        Buffer.BlockCopy(chunkA, 0, combined128, 0, 21);
                        Buffer.BlockCopy(chunkB, 0, combined128, 21, 43);
                        byte[] cloneAll128 = s128Clone.Read(64);

                        byte[] ref256 = Shake256.HashData(full, 96);
                        using var s256 = new Shake256();
                        s256.AppendData(part1);
                        using var s256Clone = s256.Clone();
                        s256.AppendData(part2);
                        s256Clone.AppendData(part2);

                        byte[] c256A = s256.Read(33);
                        byte[] c256B = new byte[63];
                        s256.Read(c256B);
                        byte[] combined256 = new byte[96];
                        Buffer.BlockCopy(c256A, 0, combined256, 0, 33);
                        Buffer.BlockCopy(c256B, 0, combined256, 33, 63);
                        byte[] cloneAll256 = s256Clone.Read(96);

                        shakeOk =
                            ref128.AsSpan().SequenceEqual(combined128) &&
                            ref128.AsSpan().SequenceEqual(cloneAll128) &&
                            ref256.AsSpan().SequenceEqual(combined256) &&
                            ref256.AsSpan().SequenceEqual(cloneAll256);
                    }
                    Console.WriteLine($"SHAKE={shakeOk}");

                    // 2. RSACng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + sign/verify + wrong password
                    bool rsaOk;
                    using (var rsa = new RSACng(1024))
                    {
                        byte[] spki = rsa.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = rsa.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = rsa.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string pubPem = rsa.ExportSubjectPublicKeyInfoPem();
                        string encPem = rsa.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        byte[] sig = rsa.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaPub = new RSACng();
                        rsaPub.ImportSubjectPublicKeyInfo(spki, out _);
                        bool spkiVerifies = rsaPub.VerifyData(msg, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                            && !rsaPub.VerifyData(tampered, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaPriv = new RSACng();
                        rsaPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sig2 = rsaPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool pkcs8Verifies = rsaPub.VerifyData(msg, sig2, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaEnc = new RSACng();
                        rsaEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sig3 = rsaEnc.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool encVerifies = rsaPub.VerifyData(msg, sig3, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new RSACng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var rsaPemPub = new RSACng();
                        rsaPemPub.ImportFromPem(pubPem);
                        using var rsaPemPriv = new RSACng();
                        rsaPemPriv.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sig4 = rsaPemPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool pemVerifies = rsaPemPub.VerifyData(msg, sig4, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        rsaOk = spkiVerifies && pkcs8Verifies && encVerifies && wrongPwdRejected && pemVerifies;
                        Console.WriteLine($"RSA={rsaOk}(spki={spkiVerifies},pkcs8={pkcs8Verifies},enc={encVerifies},wrongPwd={wrongPwdRejected},pem={pemVerifies})");
                    }

                    // 3. ECDsaCng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + sign/verify + wrong password
                    bool ecdsaOk;
                    using (var ec = new ECDsaCng(ECCurve.NamedCurves.nistP256))
                    {
                        byte[] spki = ec.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = ec.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = ec.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string pubPem = ec.ExportSubjectPublicKeyInfoPem();
                        string encPem = ec.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        byte[] sig = ec.SignData(msg, HashAlgorithmName.SHA256);

                        using var ecPub = new ECDsaCng();
                        ecPub.ImportSubjectPublicKeyInfo(spki, out _);
                        bool spkiVerifies = ecPub.VerifyData(msg, sig, HashAlgorithmName.SHA256)
                            && !ecPub.VerifyData(tampered, sig, HashAlgorithmName.SHA256);

                        using var ecPriv = new ECDsaCng();
                        ecPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sig2 = ecPriv.SignData(msg, HashAlgorithmName.SHA256);
                        bool pkcs8Verifies = ecPub.VerifyData(msg, sig2, HashAlgorithmName.SHA256);

                        using var ecEnc = new ECDsaCng();
                        ecEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sig3 = ecEnc.SignData(msg, HashAlgorithmName.SHA256);
                        bool encVerifies = ecPub.VerifyData(msg, sig3, HashAlgorithmName.SHA256);
                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new ECDsaCng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var ecPemPub = new ECDsaCng();
                        ecPemPub.ImportFromPem(pubPem);
                        using var ecPemPriv = new ECDsaCng();
                        ecPemPriv.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sig4 = ecPemPriv.SignData(msg, HashAlgorithmName.SHA256);
                        bool pemVerifies = ecPemPub.VerifyData(msg, sig4, HashAlgorithmName.SHA256);

                        ecdsaOk = spkiVerifies && pkcs8Verifies && encVerifies && wrongPwdRejected && pemVerifies;
                    }
                    Console.WriteLine($"ECDSA={ecdsaOk}");

                    // 4. ECDiffieHellmanCng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + secret agreement + wrong password
                    bool ecdhOk;
                    using (var alice = new ECDiffieHellmanCng(ECCurve.NamedCurves.nistP256))
                    using (var bob = new ECDiffieHellmanCng(ECCurve.NamedCurves.nistP256))
                    {
                        byte[] expectedSecret = alice.DeriveRawSecretAgreement(bob.PublicKey);
                        byte[] bobSpki = bob.ExportSubjectPublicKeyInfo();
                        byte[] alicePkcs8 = alice.ExportPkcs8PrivateKey();
                        byte[] aliceEnc = alice.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string aliceEncPem = alice.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);
                        string bobPubPem = bob.ExportSubjectPublicKeyInfoPem();

                        using var bobFromSpki = new ECDiffieHellmanCng();
                        bobFromSpki.ImportSubjectPublicKeyInfo(bobSpki, out _);
                        using var aliceFromPkcs8 = new ECDiffieHellmanCng();
                        aliceFromPkcs8.ImportPkcs8PrivateKey(alicePkcs8, out _);
                        byte[] s1 = aliceFromPkcs8.DeriveRawSecretAgreement(bobFromSpki.PublicKey);

                        using var aliceFromEnc = new ECDiffieHellmanCng();
                        aliceFromEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), aliceEnc, out _);
                        byte[] s2 = aliceFromEnc.DeriveRawSecretAgreement(bob.PublicKey);

                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new ECDiffieHellmanCng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), aliceEnc, out _);
                        });

                        using var aliceFromPem = new ECDiffieHellmanCng();
                        aliceFromPem.ImportFromEncryptedPem(aliceEncPem, pwd);
                        using var bobFromPem = new ECDiffieHellmanCng();
                        bobFromPem.ImportFromPem(bobPubPem);
                        byte[] s3 = aliceFromPem.DeriveRawSecretAgreement(bobFromPem.PublicKey);

                        ecdhOk = expectedSecret.Length == 32
                            && expectedSecret.AsSpan().SequenceEqual(s1)
                            && expectedSecret.AsSpan().SequenceEqual(s2)
                            && expectedSecret.AsSpan().SequenceEqual(s3)
                            && wrongPwdRejected;
                    }
                    Console.WriteLine($"ECDH={ecdhOk}");

                    // 5. DSA / DSACng / DSACryptoServiceProvider: CSP blob, XML, SPKI, PKCS#8, Encrypted PKCS#8, PEM
                    bool dsaOk;
                    using (var dsaCsp = new DSACryptoServiceProvider(1024))
                    {
                        byte[] sig = dsaCsp.SignData(msg, HashAlgorithmName.SHA1);
                        byte[] privBlob = dsaCsp.ExportCspBlob(includePrivateParameters: true);
                        byte[] pubBlob = dsaCsp.ExportCspBlob(includePrivateParameters: false);

                        using var dsaFromPubBlob = new DSACryptoServiceProvider();
                        dsaFromPubBlob.ImportCspBlob(pubBlob);
                        bool cspPubVerifies = dsaFromPubBlob.VerifyData(msg, sig, HashAlgorithmName.SHA1)
                            && !dsaFromPubBlob.VerifyData(tampered, sig, HashAlgorithmName.SHA1);

                        using var dsaFromPrivBlob = new DSACryptoServiceProvider();
                        dsaFromPrivBlob.ImportCspBlob(privBlob);
                        byte[] sigBlob = dsaFromPrivBlob.SignData(msg, HashAlgorithmName.SHA1);
                        bool cspPrivVerifies = dsaFromPubBlob.VerifyData(msg, sigBlob, HashAlgorithmName.SHA1);

                        string xmlPriv = dsaCsp.ToXmlString(includePrivateParameters: true);
                        string xmlPub = dsaCsp.ToXmlString(includePrivateParameters: false);
                        using var dsaFromXmlPriv = DSA.Create();
                        dsaFromXmlPriv.FromXmlString(xmlPriv);
                        using var dsaFromXmlPub = DSA.Create();
                        dsaFromXmlPub.FromXmlString(xmlPub);
                        byte[] sigXml = dsaFromXmlPriv.SignData(msg, HashAlgorithmName.SHA1);
                        bool xmlOk = dsaFromXmlPub.VerifyData(msg, sigXml, HashAlgorithmName.SHA1);

                        byte[] spki = dsaCsp.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = dsaCsp.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = dsaCsp.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string encPem = dsaCsp.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        using var dsaCngPub = new DSACng();
                        dsaCngPub.ImportSubjectPublicKeyInfo(spki, out _);
                        using var dsaCngPriv = new DSACng();
                        dsaCngPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sigCng = dsaCngPriv.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngSpkiPkcs8Ok = dsaCngPub.VerifyData(msg, sigCng, HashAlgorithmName.SHA1);

                        using var dsaCngEnc = new DSACng();
                        dsaCngEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sigCngEnc = dsaCngEnc.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngEncOk = dsaCngPub.VerifyData(msg, sigCngEnc, HashAlgorithmName.SHA1);

                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new DSACng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var dsaCngPem = new DSACng();
                        dsaCngPem.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sigCngPem = dsaCngPem.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngPemOk = dsaCngPub.VerifyData(msg, sigCngPem, HashAlgorithmName.SHA1);

                        dsaOk = cspPubVerifies && cspPrivVerifies && xmlOk && cngSpkiPkcs8Ok && cngEncOk && wrongPwdRejected && cngPemOk;
                    }
                    Console.WriteLine($"DSA={dsaOk}");

                    // 6. X500DistinguishedNameBuilder.Add, SubjectAlternativeNameBuilder.AddRegisteredId, X509AuthorityKeyIdentifierExtension, X509AuthorityInformationAccessExtension
                    bool extOk;
                    {
                        var dnBuilder = new X500DistinguishedNameBuilder();
                        dnBuilder.Add("2.5.4.3", "illvm.example.test", UniversalTagNumber.UTF8String);
                        dnBuilder.Add(new Oid("2.5.4.10"), "ILLVM Org", UniversalTagNumber.PrintableString);
                        dnBuilder.Add("1.2.840.113549.1.9.1", "security@illvm.test", UniversalTagNumber.IA5String);
                        X500DistinguishedName dn = dnBuilder.Build();
                        bool dnOk = dn.RawData != null && dn.RawData.Length > 10 && dn.Name.Contains("illvm.example.test");

                        var sanBuilder = new SubjectAlternativeNameBuilder();
                        sanBuilder.AddDnsName("illvm.example.test");
                        sanBuilder.AddRegisteredId("1.2.840.113549.1.1.11");
                        X509Extension sanExt = sanBuilder.Build();
                        bool sanHasRegIdTag = false;
                        for (int i = 0; i < sanExt.RawData.Length; i++)
                        {
                            if (sanExt.RawData[i] == 0x88) { sanHasRegIdTag = true; break; }
                        }

                        byte[] keyIdBytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0xAA, 0xBB, 0xCC, 0xDD };
                        byte[] serialBytes = new byte[] { 0x10, 0x20, 0x30 };
                        var aki = X509AuthorityKeyIdentifierExtension.Create(keyIdBytes, dn, serialBytes);
                        bool akiOk = aki.RawData != null && aki.RawData.Length > keyIdBytes.Length;

                        var aia = new X509AuthorityInformationAccessExtension(
                            new[] { "http://ca.illvm.test/ca.crt" },
                            new[] { "http://ocsp.illvm.test/" },
                            critical: false);
                        var aiaReloaded = new X509AuthorityInformationAccessExtension(aia.RawData, critical: false);
                        var caUris = new List<string>(aiaReloaded.EnumerateCAIssuersUris());
                        var ocspUris = new List<string>(aiaReloaded.EnumerateOcspUris());
                        var byOid = new List<string>(aiaReloaded.EnumerateUris("1.3.6.1.5.5.7.48.1"));
                        bool aiaOk = caUris.Count == 1 && caUris[0] == "http://ca.illvm.test/ca.crt"
                            && ocspUris.Count == 1 && ocspUris[0] == "http://ocsp.illvm.test/"
                            && byOid.Count == 1 && byOid[0] == "http://ocsp.illvm.test/";

                        extOk = dnOk && sanHasRegIdTag && akiOk && aiaOk;
                    }
                    Console.WriteLine($"EXT={extOk}");

                    // 7. CertificateRequest.LoadSigningRequest / LoadSigningRequestPem round-trip + signature verification
                    bool csrOk;
                    using (var csrKey = new ECDsaCng(ECCurve.NamedCurves.nistP256))
                    {
                        var req = new CertificateRequest("CN=csr.illvm.test", csrKey, HashAlgorithmName.SHA256);
                        byte[] csrDer = req.CreateSigningRequest();
                        string csrPem = req.CreateSigningRequestPem();

                        CertificateRequest loadedDer = CertificateRequest.LoadSigningRequest(csrDer, HashAlgorithmName.SHA256);
                        CertificateRequest loadedPem = CertificateRequest.LoadSigningRequestPem(csrPem, HashAlgorithmName.SHA256);
                        bool roundTripOk = loadedDer.SubjectName.Name.Contains("csr.illvm.test")
                            && loadedPem.SubjectName.Name.Contains("csr.illvm.test")
                            && loadedDer.PublicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(csrKey.ExportSubjectPublicKeyInfo())
                            && loadedPem.PublicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(csrKey.ExportSubjectPublicKeyInfo());

                        // Tamper last byte of CSR signature: default LoadSigningRequest must reject, SkipSignatureValidation must allow
                        byte[] badCsr = (byte[])csrDer.Clone();
                        badCsr[badCsr.Length - 1] ^= 0xFF;
                        bool tamperedRejected = ExpectCryptoThrow(() =>
                            CertificateRequest.LoadSigningRequest(badCsr, HashAlgorithmName.SHA256));
                        CertificateRequest skipped = CertificateRequest.LoadSigningRequest(badCsr, HashAlgorithmName.SHA256, CertificateRequestLoadOptions.SkipSignatureValidation);
                        csrOk = roundTripOk && tamperedRejected && skipped.SubjectName.Name.Contains("csr.illvm.test");
                    }
                    Console.WriteLine($"CSR={csrOk}");

                    // 8. CertificateRevocationListBuilder.Build(X509Certificate2, ...) + Load/LoadPem checking nextCrlNumber
                    // 9. X509Certificate.ExportPkcs12 + X509CertificateLoader.LoadPkcs12 preserving cert & private key
                    bool crlOk;
                    bool pkcs12Ok;
                    using (var caRsa = new RSACng(1024))
                    {
                        var caReq = new CertificateRequest("CN=ILLVM-Test-CA", caRsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        DateTimeOffset now = DateTimeOffset.UtcNow.AddMinutes(-5);
                        using var caCertRaw = caReq.CreateSelfSigned(now, now.AddYears(1));
                        using var caCert = caCertRaw.CopyWithPrivateKey(caRsa);

                        var crlBuilder = new CertificateRevocationListBuilder();
                        crlBuilder.AddEntry(new byte[] { 0x01, 0x02, 0x03, 0x04 }, now, X509RevocationReason.KeyCompromise);
                        byte[] crlDer = crlBuilder.Build(
                            caCert,
                            new BigInteger(41),
                            now.AddDays(30),
                            HashAlgorithmName.SHA256,
                            signaturePadding: RSASignaturePadding.Pkcs1);
                        string crlPem = PemEncoding.WriteString("X509 CRL", crlDer);

                        var loadedFromDer = CertificateRevocationListBuilder.Load(crlDer, out BigInteger nextFromDer);
                        var loadedFromPem = CertificateRevocationListBuilder.LoadPem(crlPem, out BigInteger nextFromPem);
                        crlOk = loadedFromDer != null && loadedFromPem != null
                            && nextFromDer == new BigInteger(42)
                            && nextFromPem == new BigInteger(42);

                        // PKCS#12 round-trip preserving cert & private key
                        byte[] pfx = caCert.ExportPkcs12(pbe, pwd);
                        using var loadedPfx = X509CertificateLoader.LoadPkcs12(pfx, pwd, X509KeyStorageFlags.DefaultKeySet, System.Security.Cryptography.X509Certificates.Pkcs12LoaderLimits.Defaults);
                        using var loadedPriv = loadedPfx.GetRSAPrivateKey();
                        using var origPub = caCert.GetRSAPublicKey();
                        bool pfxKeyWorks = false;
                        if (loadedPriv != null && origPub != null)
                        {
                            byte[] pfxSig = loadedPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                            pfxKeyWorks = origPub.VerifyData(msg, pfxSig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        }
                        bool pfxWrongPwdRejected = ExpectCryptoThrow(() =>
                            X509CertificateLoader.LoadPkcs12(pfx, wrongPwd, X509KeyStorageFlags.DefaultKeySet, System.Security.Cryptography.X509Certificates.Pkcs12LoaderLimits.Defaults));

                        pkcs12Ok = loadedPfx.HasPrivateKey && loadedPfx.Subject == caCert.Subject && pfxKeyWorks && pfxWrongPwdRejected;
                    }

                    Console.WriteLine($"SHAKE={shakeOk} RSA={rsaOk} ECDSA={ecdsaOk} ECDH={ecdhOk} DSA={dsaOk} EXT={extOk} CSR={csrOk} CRL={crlOk} PKCS12={pkcs12Ok}");
                    bool allOk = shakeOk && rsaOk && ecdsaOk && ecdhOk && dsaOk && extOk && csrOk && crlOk && pkcs12Ok;
                    Console.WriteLine($"PNSE_WAVE2_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave2Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave2Test", code);
            var exe = Path.Combine(dir, "PnseWave2Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveCryptoAsn1X509 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveCryptoAsn1X509 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveCryptoAsn1X509 zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveCryptoAsn1X509 all checks pass", rOut.Contains("PNSE_WAVE2_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [IllvmTest("crypto", Name = "PnseWaveX25519AndSlhDsaKat", Order = 810)]
    public static void TestPnseWaveX25519AndSlhDsaKat()
    {
        Console.WriteLine("\n[Test] PNSE Wave: RFC 7748 X25519 Official KAT + NIST FIPS 205 SLH-DSA (SHA2-128f & SHAKE-128f)");
        const string code = """
            using System;
            using System.Security.Cryptography;
            using System.Text;

            public static class Program
            {
                private static byte[] FromHex(string hex)
                {
                    byte[] bytes = new byte[hex.Length / 2];
                    for (int i = 0; i < bytes.Length; i++)
                    {
                        bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                    }
                    return bytes;
                }

                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                private static bool TestSlhDsaVariant(SlhDsaAlgorithm alg, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("NIST FIPS 205 SLH-DSA test message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("NIST FIPS 205 SLH-DSA TAMPERED message for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("illvm-slhdsa-ctx");
                    byte[] wrongCtx = Encoding.UTF8.GetBytes("illvm-wrong-ctx");

                    using var key = SlhDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool sigLenOk = sig.Length == alg.SignatureSizeInBytes;
                    bool verifyOk = key.VerifyData(msg, sig, ctx);
                    bool rejectTamperedMsg = !key.VerifyData(tamperedMsg, sig, ctx);
                    bool rejectWrongCtx = !key.VerifyData(msg, sig, wrongCtx);

                    byte[] tamperedSig = (byte[])sig.Clone();
                    tamperedSig[tamperedSig.Length / 2] ^= 0x01;
                    bool rejectTamperedSig = !key.VerifyData(msg, tamperedSig, ctx);

                    // PreHash sign/verify (SHA-256 OID 2.16.840.1.101.3.4.2.1)
                    const string sha256Oid = "2.16.840.1.101.3.4.2.1";
                    byte[] hash = SHA256.HashData(msg);
                    byte[] badHash = SHA256.HashData(tamperedMsg);
                    byte[] phSig = key.SignPreHash(hash, ctx, sha256Oid);
                    bool phVerifyOk = key.VerifyPreHash(hash, ctx, phSig, sha256Oid)
                        && !key.VerifyPreHash(badHash, ctx, phSig, sha256Oid)
                        && !key.VerifyPreHash(hash, wrongCtx, phSig, sha256Oid);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = key.ExportSubjectPublicKeyInfoPem();
                    string privPem = key.ExportPkcs8PrivateKeyPem();
                    string encPem = key.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = SlhDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = SlhDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = SlhDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = SlhDsa.ImportFromPem(pubPem);
                    using var fromPrivPem = SlhDsa.ImportFromPem(privPem);
                    using var fromEncPem = SlhDsa.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => SlhDsa.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => SlhDsa.ImportFromEncryptedPem(encPem, wrongPwd));

                    byte[] sigFromEnc = fromEnc.SignData(msg, ctx);
                    byte[] sigFromPrivPem = fromPrivPem.SignData(msg, ctx);
                    byte[] sigFromEncPem = fromEncPem.SignData(msg, ctx);

                    bool roundTripOk =
                        fromSpki.Algorithm == alg &&
                        fromPkcs8.Algorithm == alg &&
                        fromSpki.VerifyData(msg, sig, ctx) &&
                        fromSpki.VerifyData(msg, sigFromEnc, ctx) &&
                        fromPubPem.VerifyData(msg, sigFromPrivPem, ctx) &&
                        fromPubPem.VerifyData(msg, sigFromEncPem, ctx) &&
                        wrongPwdRejected;

                    return sigLenOk && verifyOk && rejectTamperedMsg && rejectWrongCtx && rejectTamperedSig && phVerifyOk && roundTripOk;
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    string pwd = "pqc-wave-password";
                    string wrongPwd = "pqc-wrong-password";

                    // 1. RFC 7748 Section 6.1 EXACT official test vector
                    byte[] alicePriv = FromHex("77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a");
                    byte[] expectedAlicePub = FromHex("8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a");
                    byte[] bobPriv = FromHex("5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb");
                    byte[] expectedBobPub = FromHex("de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f");
                    byte[] expectedShared = FromHex("4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742");

                    using var alice = X25519DiffieHellman.ImportPrivateKey(alicePriv);
                    using var bob = X25519DiffieHellman.ImportPrivateKey(bobPriv);

                    byte[] actualAlicePub = alice.ExportPublicKey();
                    byte[] actualBobPub = bob.ExportPublicKey();
                    byte[] sharedAB = alice.DeriveRawSecretAgreement(actualBobPub);
                    byte[] sharedBA = bob.DeriveRawSecretAgreement(actualAlicePub);

                    bool rfc7748Exact =
                        actualAlicePub.AsSpan().SequenceEqual(expectedAlicePub) &&
                        actualBobPub.AsSpan().SequenceEqual(expectedBobPub) &&
                        sharedAB.AsSpan().SequenceEqual(expectedShared) &&
                        sharedBA.AsSpan().SequenceEqual(expectedShared);

                    // Low-order all-zero public key MUST be rejected
                    byte[] zeroPub = new byte[32];
                    bool lowOrderRejected = ExpectCryptoThrow(() => alice.DeriveRawSecretAgreement(zeroPub));

                    // X25519 SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] bobSpki = bob.ExportSubjectPublicKeyInfo();
                    byte[] alicePkcs8 = alice.ExportPkcs8PrivateKey();
                    byte[] aliceEnc = alice.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string bobPubPem = bob.ExportSubjectPublicKeyInfoPem();
                    string alicePrivPem = alice.ExportPkcs8PrivateKeyPem();
                    string aliceEncPem = alice.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var bobSpkiKey = X25519DiffieHellman.ImportSubjectPublicKeyInfo(bobSpki);
                    using var alicePkcs8Key = X25519DiffieHellman.ImportPkcs8PrivateKey(alicePkcs8);
                    using var aliceEncKey = X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(pwd, aliceEnc);
                    using var bobPemKey = X25519DiffieHellman.ImportFromPem(bobPubPem);
                    using var alicePemKey = X25519DiffieHellman.ImportFromPem(alicePrivPem);
                    using var aliceEncPemKey = X25519DiffieHellman.ImportFromEncryptedPem(aliceEncPem, pwd);

                    bool x25519WrongPwdRejected =
                        ExpectCryptoThrow(() => X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(wrongPwd, aliceEnc)) &&
                        ExpectCryptoThrow(() => X25519DiffieHellman.ImportFromEncryptedPem(aliceEncPem, wrongPwd));

                    bool x25519RoundTripOk =
                        alicePkcs8Key.DeriveRawSecretAgreement(bobSpkiKey).AsSpan().SequenceEqual(expectedShared) &&
                        aliceEncKey.DeriveRawSecretAgreement(bobPemKey).AsSpan().SequenceEqual(expectedShared) &&
                        alicePemKey.DeriveRawSecretAgreement(bob).AsSpan().SequenceEqual(expectedShared) &&
                        aliceEncPemKey.DeriveRawSecretAgreement(bobSpkiKey).AsSpan().SequenceEqual(expectedShared) &&
                        x25519WrongPwdRejected;

                    bool x25519Ok = rfc7748Exact && lowOrderRejected && x25519RoundTripOk;

                    // 2. NIST FIPS 205 SLH-DSA fast variants (SHA2-128f and SHAKE-128f)
                    bool slhSha2Ok = TestSlhDsaVariant(SlhDsaAlgorithm.SlhDsaSha2_128f, pbe, pwd, wrongPwd);
                    bool slhShakeOk = TestSlhDsaVariant(SlhDsaAlgorithm.SlhDsaShake128f, pbe, pwd, wrongPwd);

                    Console.WriteLine($"X25519_RFC7748={rfc7748Exact} LOW_ORDER={lowOrderRejected} X25519_RT={x25519RoundTripOk} SLH_SHA2={slhSha2Ok} SLH_SHAKE={slhShakeOk}");
                    bool allOk = x25519Ok && slhSha2Ok && slhShakeOk;
                    Console.WriteLine($"PNSE_WAVE3_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave3Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave3Test", code);
            var exe = Path.Combine(dir, "PnseWave3Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveX25519AndSlhDsaKat compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveX25519AndSlhDsaKat native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveX25519AndSlhDsaKat zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveX25519AndSlhDsaKat all checks pass", rOut.Contains("PNSE_WAVE3_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [IllvmTest("crypto", Name = "PnseWaveMLKemMLDsaCompositeAndX509Pqc", Order = 820)]
    public static void TestPnseWaveMLKemMLDsaCompositeAndX509Pqc()
    {
        Console.WriteLine("\n[Test] PNSE Wave: FIPS 203 ML-KEM, FIPS 204 ML-DSA, CompositeMLKem/MLDsa & X.509 PQC");
        const string code = """
            using System;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;

            public static class Program
            {
                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                private static bool ExpectArgThrow(Action action)
                {
                    try { action(); return false; }
                    catch (ArgumentException) { return true; }
                }

                private static bool TestMLKemParamSet(MLKemAlgorithm alg, byte seedBase, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] seed = new byte[alg.PrivateSeedSizeInBytes];
                    for (int i = 0; i < seed.Length; i++) seed[i] = (byte)(seedBase + i * 7);

                    using var k1 = MLKem.ImportPrivateSeed(alg, seed);
                    using var k2 = MLKem.ImportPrivateSeed(alg, seed);
                    byte[] ek1 = k1.ExportEncapsulationKey();
                    byte[] ek2 = k2.ExportEncapsulationKey();
                    byte[] dk1 = k1.ExportDecapsulationKey();
                    byte[] dk2 = k2.ExportDecapsulationKey();
                    bool detKeygenOk = ek1.Length == alg.EncapsulationKeySizeInBytes
                        && dk1.Length == alg.DecapsulationKeySizeInBytes
                        && ek1.AsSpan().SequenceEqual(ek2)
                        && dk1.AsSpan().SequenceEqual(dk2);

                    k1.Encapsulate(out byte[] ct, out byte[] ssEnc);
                    byte[] ssDec = k1.Decapsulate(ct);
                    bool encapsDecapsOk = ct.Length == alg.CiphertextSizeInBytes
                        && ssEnc.Length == 32
                        && ssEnc.AsSpan().SequenceEqual(ssDec);

                    // Implicit rejection (FIPS 203): tampered ciphertext does NOT throw, produces a different deterministic 32-byte secret
                    byte[] badCt = (byte[])ct.Clone();
                    badCt[badCt.Length / 2] ^= 0x80;
                    byte[] rej1 = k1.Decapsulate(badCt);
                    byte[] rej2 = k1.Decapsulate(badCt);
                    bool implicitRejectOk = rej1.Length == 32
                        && !rej1.AsSpan().SequenceEqual(ssEnc)
                        && rej1.AsSpan().SequenceEqual(rej2);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = k1.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = k1.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = k1.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = k1.ExportSubjectPublicKeyInfoPem();
                    string privPem = k1.ExportPkcs8PrivateKeyPem();
                    string encPem = k1.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = MLKem.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = MLKem.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = MLKem.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = MLKem.ImportFromPem(pubPem);
                    using var fromPrivPem = MLKem.ImportFromPem(privPem);
                    using var fromEncPem = MLKem.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => MLKem.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => MLKem.ImportFromEncryptedPem(encPem, wrongPwd));

                    fromSpki.Encapsulate(out byte[] ctSpki, out byte[] ssSpki);
                    fromPubPem.Encapsulate(out byte[] ctPem, out byte[] ssPem);

                    bool rtOk =
                        fromSpki.Algorithm == alg &&
                        fromPkcs8.Decapsulate(ctSpki).AsSpan().SequenceEqual(ssSpki) &&
                        fromEnc.Decapsulate(ctSpki).AsSpan().SequenceEqual(ssSpki) &&
                        fromPrivPem.Decapsulate(ctPem).AsSpan().SequenceEqual(ssPem) &&
                        fromEncPem.Decapsulate(ctPem).AsSpan().SequenceEqual(ssPem) &&
                        wrongPwdRejected;

                    return detKeygenOk && encapsDecapsOk && implicitRejectOk && rtOk;
                }

                private static bool TestMLDsaParamSet(MLDsaAlgorithm alg, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("NIST FIPS 204 ML-DSA message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("NIST FIPS 204 ML-DSA TAMPERED for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("illvm-mldsa-ctx");
                    byte[] wrongCtx = Encoding.UTF8.GetBytes("illvm-bad-ctx");

                    using var key = MLDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool signVerifyOk = sig.Length == alg.SignatureSizeInBytes
                        && key.VerifyData(msg, sig, ctx)
                        && !key.VerifyData(tamperedMsg, sig, ctx)
                        && !key.VerifyData(msg, sig, wrongCtx);

                    // SignMu / VerifyMu (64-byte external mu)
                    byte[] mu = Shake256.HashData(msg, 64);
                    byte[] badMu = (byte[])mu.Clone();
                    badMu[0] ^= 0x01;
                    byte[] muSig = key.SignMu(mu);
                    bool muOk = key.VerifyMu(mu, muSig) && !key.VerifyMu(badMu, muSig);

                    // SignPreHash / VerifyPreHash (SHA-256)
                    const string sha256Oid = "2.16.840.1.101.3.4.2.1";
                    byte[] hash = SHA256.HashData(msg);
                    byte[] badHash = SHA256.HashData(tamperedMsg);
                    byte[] phSig = key.SignPreHash(hash, sha256Oid, ctx);
                    bool phOk = key.VerifyPreHash(hash, sha256Oid, phSig, ctx)
                        && !key.VerifyPreHash(badHash, sha256Oid, phSig, ctx)
                        && !key.VerifyPreHash(hash, sha256Oid, phSig, wrongCtx);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = key.ExportSubjectPublicKeyInfoPem();
                    string privPem = key.ExportPkcs8PrivateKeyPem();
                    string encPem = key.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = MLDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = MLDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = MLDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = MLDsa.ImportFromPem(pubPem);
                    using var fromPrivPem = MLDsa.ImportFromPem(privPem);
                    using var fromEncPem = MLDsa.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => MLDsa.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => MLDsa.ImportFromEncryptedPem(encPem, wrongPwd));

                    byte[] sigPkcs8 = fromPkcs8.SignData(msg, ctx);
                    byte[] sigEnc = fromEnc.SignData(msg, ctx);
                    byte[] sigPem = fromPrivPem.SignData(msg, ctx);
                    byte[] sigEncPem = fromEncPem.SignData(msg, ctx);

                    bool rtOk =
                        fromSpki.Algorithm == alg &&
                        fromSpki.VerifyData(msg, sig, ctx) &&
                        fromSpki.VerifyData(msg, sigPkcs8, ctx) &&
                        fromSpki.VerifyData(msg, sigEnc, ctx) &&
                        fromPubPem.VerifyData(msg, sigPem, ctx) &&
                        fromPubPem.VerifyData(msg, sigEncPem, ctx) &&
                        wrongPwdRejected;

                    return signVerifyOk && muOk && phOk && rtOk;
                }

                private static bool TestCompositeKem(CompositeMLKemAlgorithm alg, PbeParameters pbe, string pwd)
                {
                    using var key = CompositeMLKem.GenerateKey(alg);
                    byte[] ct = new byte[alg.CiphertextSizeInBytes];
                    byte[] ssEnc = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ssDec = new byte[alg.SharedSecretSizeInBytes];

                    key.Encapsulate(ct, ssEnc);
                    key.Decapsulate(ct, ssDec);
                    bool matchOk = ssEnc.Length == 32 && ssEnc.AsSpan().SequenceEqual(ssDec);

                    // Tamper ML-KEM ciphertext component -> must not yield same secret
                    byte[] badCt = (byte[])ct.Clone();
                    badCt[10] ^= 0x40;
                    bool tamperRejected = false;
                    try
                    {
                        byte[] badSs = new byte[alg.SharedSecretSizeInBytes];
                        key.Decapsulate(badCt, badSs);
                        tamperRejected = !badSs.AsSpan().SequenceEqual(ssEnc);
                    }
                    catch (CryptographicException)
                    {
                        tamperRejected = true;
                    }

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    using var fromSpki = CompositeMLKem.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = CompositeMLKem.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = CompositeMLKem.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);

                    byte[] ct2 = new byte[alg.CiphertextSizeInBytes];
                    byte[] ss2Enc = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ss2Dec1 = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ss2Dec2 = new byte[alg.SharedSecretSizeInBytes];
                    fromSpki.Encapsulate(ct2, ss2Enc);
                    fromPkcs8.Decapsulate(ct2, ss2Dec1);
                    fromEnc.Decapsulate(ct2, ss2Dec2);

                    bool rtOk = fromSpki.Algorithm == alg
                        && ss2Enc.AsSpan().SequenceEqual(ss2Dec1)
                        && ss2Enc.AsSpan().SequenceEqual(ss2Dec2);

                    return matchOk && tamperRejected && rtOk;
                }

                private static bool TestCompositeDsa(CompositeMLDsaAlgorithm alg, PbeParameters pbe, string pwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("Composite ML-DSA message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("Composite ML-DSA TAMPERED for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("comp-ctx");

                    using var key = CompositeMLDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool signOk = key.VerifyData(msg, sig, ctx)
                        && !key.VerifyData(tamperedMsg, sig, ctx)
                        && !key.VerifyData(msg, sig, Encoding.UTF8.GetBytes("bad-ctx"));

                    byte[] badSig = (byte[])sig.Clone();
                    badSig[badSig.Length - 1] ^= 0x01;
                    bool tamperSigRejected = !key.VerifyData(msg, badSig, ctx);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    using var fromSpki = CompositeMLDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = CompositeMLDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = CompositeMLDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);

                    byte[] sig2 = fromPkcs8.SignData(msg, ctx);
                    byte[] sig3 = fromEnc.SignData(msg, ctx);
                    bool rtOk = fromSpki.Algorithm == alg
                        && fromSpki.VerifyData(msg, sig, ctx)
                        && fromSpki.VerifyData(msg, sig2, ctx)
                        && fromSpki.VerifyData(msg, sig3, ctx);

                    return signOk && tamperSigRejected && rtOk;
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    string pwd = "pqc-wave4-password";
                    string wrongPwd = "pqc-wave4-wrong";

                    // 1. NIST FIPS 203 ML-KEM (512, 768, 1024)
                    bool kem512 = TestMLKemParamSet(MLKemAlgorithm.MLKem512, 0x11, pbe, pwd, wrongPwd);
                    bool kem768 = TestMLKemParamSet(MLKemAlgorithm.MLKem768, 0x22, pbe, pwd, wrongPwd);
                    bool kem1024 = TestMLKemParamSet(MLKemAlgorithm.MLKem1024, 0x33, pbe, pwd, wrongPwd);
                    bool kemOk = kem512 && kem768 && kem1024;

                    // 2. NIST FIPS 204 ML-DSA (44, 65, 87)
                    bool dsa44 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa44, pbe, pwd, wrongPwd);
                    bool dsa65 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa65, pbe, pwd, wrongPwd);
                    bool dsa87 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa87, pbe, pwd, wrongPwd);
                    bool dsaOk = dsa44 && dsa65 && dsa87;

                    // 3. CompositeMLKem & CompositeMLDsa
                    bool compKemX25519 = TestCompositeKem(CompositeMLKemAlgorithm.MLKem768WithX25519, pbe, pwd);
                    bool compKemP256 = TestCompositeKem(CompositeMLKemAlgorithm.MLKem768WithP256, pbe, pwd);
                    bool compDsaEcdsa = TestCompositeDsa(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256, pbe, pwd);
                    bool compDsaRsa = TestCompositeDsa(CompositeMLDsaAlgorithm.MLDsa65WithRSA3072Pss, pbe, pwd);
                    bool compOk = compKemX25519 && compKemP256 && compDsaEcdsa && compDsaRsa;

                    // 4. X.509 PQC: CertificateRequest + X509SignatureGenerator.CreateForMLDsa / CreateForSlhDsa / CreateForCompositeMLDsa
                    //    -> self-signed cert -> PublicKey.Get*PublicKey() -> CopyWithPrivateKey (plus mismatch throws ArgumentException)
                    DateTimeOffset now = DateTimeOffset.UtcNow.AddMinutes(-5);
                    byte[] payload = Encoding.UTF8.GetBytes("x509-pqc-payload");

                    bool x509MlDsaOk;
                    using (var k = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65))
                    using (var wrongK = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65))
                    {
                        var req = new CertificateRequest("CN=mldsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForMLDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x01, 0x02, 0x03 });
                        using var pubFromCert = cert.PublicKey.GetMLDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetMLDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509MlDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509SlhDsaOk;
                    using (var k = SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaSha2_128f))
                    using (var wrongK = SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaSha2_128f))
                    {
                        var req = new CertificateRequest("CN=slhdsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForSlhDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x04, 0x05, 0x06 });
                        using var pubFromCert = cert.PublicKey.GetSlhDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetSlhDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509SlhDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509CompDsaOk;
                    using (var k = CompositeMLDsa.GenerateKey(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256))
                    using (var wrongK = CompositeMLDsa.GenerateKey(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256))
                    {
                        var req = new CertificateRequest("CN=composite-mldsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForCompositeMLDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x07, 0x08, 0x09 });
                        using var pubFromCert = cert.PublicKey.GetCompositeMLDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetCompositeMLDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509CompDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509PqcOk = x509MlDsaOk && x509SlhDsaOk && x509CompDsaOk;
                    Console.WriteLine($"MLKEM={kemOk}({kem512},{kem768},{kem1024}) MLDSA={dsaOk}({dsa44},{dsa65},{dsa87}) COMP={compOk}({compKemX25519},{compKemP256},{compDsaEcdsa},{compDsaRsa}) X509PQC={x509PqcOk}({x509MlDsaOk},{x509SlhDsaOk},{x509CompDsaOk})");
                    bool allOk = kemOk && dsaOk && compOk && x509PqcOk;
                    Console.WriteLine($"PNSE_WAVE4_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave4Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave4Test", code);
            var exe = Path.Combine(dir, "PnseWave4Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc all checks pass", rOut.Contains("PNSE_WAVE4_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [IllvmTest("crypto", Name = "SystemFormatsAsn1RoundTrip", Order = 830)]
    public static void TestSystemFormatsAsn1RoundTrip()
    {
        Console.WriteLine("\n[Test] Stage D: Public System.Formats.Asn1 (Asn1Tag / AsnWriter / AsnReader DER round-trip)");
        const string code = """
            using System;
            using System.Formats.Asn1;
            using System.Numerics;

            public static class Program
            {
                public static int Main()
                {
                    var writer = new AsnWriter(AsnEncodingRules.DER);
                    using (writer.PushSequence())
                    {
                        writer.WriteBoolean(true);
                        writer.WriteInteger(42);
                        writer.WriteInteger(BigInteger.Parse("123456789012345678901234567890"));
                        writer.WriteObjectIdentifier("1.2.840.113549.1.1.11");
                        writer.WriteOctetString(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
                        writer.WriteBitString(new byte[] { 0xA0 }, unusedBitCount: 4);
                        writer.WriteCharacterString(UniversalTagNumber.UTF8String, "ILLVM-ASN1");
                        writer.WriteNull();
                    }

                    byte[] der = writer.Encode();
                    var reader = new AsnReader(der, AsnEncodingRules.DER);
                    var seq = reader.ReadSequence();
                    reader.ThrowIfNotEmpty();

                    bool b = seq.ReadBoolean();
                    bool iOk = seq.TryReadInt32(out int i32) && i32 == 42;
                    BigInteger bi = seq.ReadInteger();
                    string oid = seq.ReadObjectIdentifier();
                    byte[] oct = seq.ReadOctetString();
                    byte[] bits = seq.ReadBitString(out int unused);
                    string text = seq.ReadCharacterString(UniversalTagNumber.UTF8String);
                    seq.ReadNull();
                    seq.ThrowIfNotEmpty();

                    bool ok = b && iOk
                        && bi == BigInteger.Parse("123456789012345678901234567890")
                        && oid == "1.2.840.113549.1.1.11"
                        && oct.Length == 4 && oct[0] == 0xDE && oct[3] == 0xEF
                        && bits.Length == 1 && bits[0] == 0xA0 && unused == 4
                        && text == "ILLVM-ASN1";
                    Console.WriteLine($"ASN1_OK={ok}");
                    return ok ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("StageD System.Formats.Asn1", "StageDAsn1Test", code, "ASN1_OK=True");
    }

}
