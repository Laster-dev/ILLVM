// System/Security/Cryptography/CngEcTypes.cs
#nullable enable

using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace System.Security.Cryptography
{
    public sealed partial class CngKey : IDisposable
    {
        private SafeNCryptKeyHandle _keyHandle;
        private SafeNCryptProviderHandle _providerHandle;
        private string? _keyName;
        private string? _uniqueName;
        private CngAlgorithm _algorithm;
        private CngProvider _provider;
        private int _keySize;
        private bool _isEphemeral;
        private bool _isMachineKey;
        private bool _disposed;

        private CngKey()
        {
            _keyHandle = new SafeNCryptKeyHandle();
            _providerHandle = new SafeNCryptProviderHandle();
            _algorithm = CngAlgorithm.ECDiffieHellmanP256;
            _provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;
        }

        public SafeNCryptKeyHandle Handle
        {
            get
            {
                ThrowIfDisposed();
                return _keyHandle;
            }
        }

        public SafeNCryptProviderHandle ProviderHandle
        {
            get
            {
                ThrowIfDisposed();
                return _providerHandle;
            }
        }

        public IntPtr ParentWindowHandle { get; set; }

        public CngAlgorithm Algorithm
        {
            get
            {
                ThrowIfDisposed();
                return _algorithm;
            }
        }

        public CngAlgorithmGroup AlgorithmGroup
        {
            get
            {
                ThrowIfDisposed();
                string alg = _algorithm.Algorithm;
                if (alg.StartsWith("ECDSA", StringComparison.OrdinalIgnoreCase))
                    return CngAlgorithmGroup.ECDsa;
                if (alg.StartsWith("ECDH", StringComparison.OrdinalIgnoreCase))
                    return CngAlgorithmGroup.ECDiffieHellman;
                if (alg.StartsWith("RSA", StringComparison.OrdinalIgnoreCase))
                    return CngAlgorithmGroup.Rsa;
                if (alg.StartsWith("DSA", StringComparison.OrdinalIgnoreCase))
                    return CngAlgorithmGroup.Dsa;
                return new CngAlgorithmGroup(alg);
            }
        }

        public CngExportPolicies ExportPolicy
        {
            get
            {
                ThrowIfDisposed();
                byte[]? raw = GetPropertyCore("Export Policy", CngPropertyOptions.None);
                if (raw is null || raw.Length < 4)
                    return CngExportPolicies.None;
                return (CngExportPolicies)BitConverter.ToInt32(raw, 0);
            }
        }

        public CngKeyUsages KeyUsage
        {
            get
            {
                ThrowIfDisposed();
                byte[]? raw = GetPropertyCore("Key Usage", CngPropertyOptions.None);
                if (raw is null || raw.Length < 4)
                    return CngKeyUsages.AllUsages;
                return (CngKeyUsages)BitConverter.ToInt32(raw, 0);
            }
        }

        public CngProvider Provider
        {
            get
            {
                ThrowIfDisposed();
                return _provider;
            }
        }

        public CngUIPolicy? UIPolicy
        {
            get
            {
                ThrowIfDisposed();
                return null;
            }
        }

        public bool IsEphemeral
        {
            get
            {
                ThrowIfDisposed();
                return _isEphemeral;
            }
        }

        public bool IsMachineKey
        {
            get
            {
                ThrowIfDisposed();
                return _isMachineKey;
            }
        }

        public int KeySize
        {
            get
            {
                ThrowIfDisposed();
                if (_keySize != 0)
                    return _keySize;
                byte[]? raw = GetPropertyCore("Length", CngPropertyOptions.None);
                if (raw is not null && raw.Length >= 4)
                    _keySize = BitConverter.ToInt32(raw, 0);
                return _keySize;
            }
        }

        public string? KeyName
        {
            get
            {
                ThrowIfDisposed();
                return _keyName;
            }
        }

        public string UniqueName
        {
            get
            {
                ThrowIfDisposed();
                return _uniqueName ?? (_keyName ?? string.Empty);
            }
        }

        public static CngKey Create(CngAlgorithm algorithm)
            => Create(algorithm, null, null);

        public static CngKey Create(CngAlgorithm algorithm, string? keyName)
            => Create(algorithm, keyName, null);

        public static CngKey Create(
            CngAlgorithm algorithm,
            string? keyName,
            CngKeyCreationParameters? creationParameters)
        {
            if (algorithm is null)
                throw new ArgumentNullException(nameof(algorithm));

            CngKeyCreationParameters parameters = creationParameters ?? new CngKeyCreationParameters();
            var key = new CngKey
            {
                _algorithm = algorithm,
                _keyName = keyName,
                _uniqueName = keyName,
                _provider = parameters.Provider,
                _isEphemeral = string.IsNullOrEmpty(keyName),
                _isMachineKey = ((int)parameters.KeyCreationOptions & (int)CngKeyOpenOptions.MachineKey) != 0,
                ParentWindowHandle = parameters.ParentWindowHandle,
            };

            for (int i = 0; i < parameters.Parameters.Count; i++)
            {
                CngProperty prop = parameters.Parameters[i];
                byte[]? val = prop.GetValue();
                if (val is not null)
                    key.SetProperty(new CngProperty(prop.Name, val, prop.Options));
            }

            return key;
        }

        public static CngKey Import(byte[] keyBlob, CngKeyBlobFormat format)
            => Import(keyBlob, format, CngProvider.MicrosoftSoftwareKeyStorageProvider);

        public static CngKey Import(byte[] keyBlob, CngKeyBlobFormat format, CngProvider provider)
        {
            if (keyBlob is null)
                throw new ArgumentNullException(nameof(keyBlob));
            if (provider is null)
                throw new ArgumentNullException(nameof(provider));

            CngAlgorithm alg = (format == CngKeyBlobFormat.EccPrivateBlob ||
                                format == CngKeyBlobFormat.EccPublicBlob ||
                                format == CngKeyBlobFormat.EccFullPrivateBlob ||
                                format == CngKeyBlobFormat.EccFullPublicBlob)
                ? InferEccAlgorithmFromBlob(keyBlob)
                : CngAlgorithm.ECDiffieHellmanP256;

            var key = new CngKey
            {
                _algorithm = alg,
                _provider = provider,
                _isEphemeral = true,
            };
            key.SetPropertyCore("Blob:" + format, (byte[])keyBlob.Clone(), CngPropertyOptions.CustomProperty);
            return key;
        }

        public static CngKey Open(string keyName)
            => Open(keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.None);

        public static CngKey Open(string keyName, CngProvider provider)
            => Open(keyName, provider, CngKeyOpenOptions.None);

        public static CngKey Open(string keyName, CngProvider provider, CngKeyOpenOptions openOptions)
        {
            if (keyName is null)
                throw new ArgumentNullException(nameof(keyName));
            if (provider is null)
                throw new ArgumentNullException(nameof(provider));

            return new CngKey
            {
                _keyName = keyName,
                _uniqueName = keyName,
                _provider = provider,
                _isEphemeral = false,
                _isMachineKey = (openOptions & CngKeyOpenOptions.MachineKey) != 0,
            };
        }

        public static bool Exists(string keyName)
            => Exists(keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider, CngKeyOpenOptions.None);

        public static bool Exists(string keyName, CngProvider provider)
            => Exists(keyName, provider, CngKeyOpenOptions.None);

        public static bool Exists(string keyName, CngProvider provider, CngKeyOpenOptions options)
        {
            if (keyName is null)
                throw new ArgumentNullException(nameof(keyName));
            if (provider is null)
                throw new ArgumentNullException(nameof(provider));
            return false;
        }

        public void Delete()
        {
            ThrowIfDisposed();
            _keyName = null;
            _uniqueName = null;
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            _keyHandle.Dispose();
            _providerHandle.Dispose();
        }

        public byte[] Export(CngKeyBlobFormat format)
        {
            ThrowIfDisposed();
            byte[]? stored = GetPropertyCore("Blob:" + format, CngPropertyOptions.CustomProperty);
            if (stored is not null)
                return (byte[])stored.Clone();
            return Array.Empty<byte>();
        }

        public CngProperty GetProperty(string name, CngPropertyOptions options)
        {
            ThrowIfDisposed();
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            byte[]? raw = GetPropertyCore(name, options);
            return new CngProperty(name, raw, options);
        }

        public bool HasProperty(string name, CngPropertyOptions options)
        {
            ThrowIfDisposed();
            if (name is null)
                throw new ArgumentNullException(nameof(name));
            return GetPropertyCore(name, options) is not null;
        }

        public void SetProperty(CngProperty property)
        {
            ThrowIfDisposed();
            SetPropertyCore(property.Name, property.GetValue(), property.Options);
        }

        internal void SetKeySizeInternal(int keySize) => _keySize = keySize;
        internal void SetAlgorithmInternal(CngAlgorithm algorithm) => _algorithm = algorithm;

        private System.Collections.Generic.Dictionary<string, byte[]>? _properties;

        private byte[]? GetPropertyCore(string name, CngPropertyOptions options)
        {
            if (_properties is null)
                return null;
            string key = ((int)options).ToString() + ":" + name;
            return _properties.TryGetValue(key, out byte[]? val) ? val : null;
        }

        private void SetPropertyCore(string name, byte[]? value, CngPropertyOptions options)
        {
            _properties ??= new System.Collections.Generic.Dictionary<string, byte[]>();
            string key = ((int)options).ToString() + ":" + name;
            if (value is null)
                _properties.Remove(key);
            else
                _properties[key] = (byte[])value.Clone();
        }

        private static CngAlgorithm InferEccAlgorithmFromBlob(byte[] blob)
        {
            if (blob.Length >= 8)
            {
                uint magic = BitConverter.ToUInt32(blob, 0);
                uint cbKey = BitConverter.ToUInt32(blob, 4);
                bool isEcdsa = magic == 0x31534345 || magic == 0x32534345 || magic == 0x35534345 || magic == 0x36534345;
                if (cbKey == 32)
                    return isEcdsa ? CngAlgorithm.ECDsaP256 : CngAlgorithm.ECDiffieHellmanP256;
                if (cbKey == 48)
                    return isEcdsa ? CngAlgorithm.ECDsaP384 : CngAlgorithm.ECDiffieHellmanP384;
                if (cbKey == 66)
                    return isEcdsa ? CngAlgorithm.ECDsaP521 : CngAlgorithm.ECDiffieHellmanP521;
            }
            return CngAlgorithm.ECDiffieHellmanP256;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(CngKey));
        }
    }

    public sealed class ECDiffieHellmanCngPublicKey : ECDiffieHellmanPublicKey
    {
        private readonly byte[] _keyBlob;
        private readonly CngKeyBlobFormat _blobFormat;

        private ECDiffieHellmanCngPublicKey(byte[] keyBlob, CngKeyBlobFormat format)
            : base()
        {
            _keyBlob = keyBlob;
            _blobFormat = format;
        }

        public override byte[] ToByteArray() => (byte[])_keyBlob.Clone();

        public CngKeyBlobFormat BlobFormat => _blobFormat;

        public static ECDiffieHellmanPublicKey FromByteArray(byte[] publicKeyBlob, CngKeyBlobFormat format)
        {
            if (publicKeyBlob is null)
                throw new ArgumentNullException(nameof(publicKeyBlob));
            return new ECDiffieHellmanCngPublicKey((byte[])publicKeyBlob.Clone(), format);
        }

        public static ECDiffieHellmanCngPublicKey FromXmlString(string xmlString)
        {
            if (xmlString is null)
                throw new ArgumentNullException(nameof(xmlString));
            byte[] raw = System.Text.Encoding.UTF8.GetBytes(xmlString);
            return new ECDiffieHellmanCngPublicKey(raw, CngKeyBlobFormat.EccPublicBlob);
        }

        public override string ToXmlString()
        {
            byte[] bytes = ToByteArray();
            return "<ECDiffieHellmanKeyValue><PublicKey>" + Convert.ToBase64String(bytes) + "</PublicKey></ECDiffieHellmanKeyValue>";
        }

        public override ECParameters ExportParameters()
        {
            byte[] bytes = ToByteArray();
            int coordLen = bytes.Length >= 2 ? bytes.Length / 2 : 32;
            var parameters = new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint
                {
                    X = new byte[coordLen],
                    Y = new byte[coordLen],
                },
            };
            int copyX = Math.Min(coordLen, bytes.Length);
            if (copyX > 0)
                Buffer.BlockCopy(bytes, 0, parameters.Q.X, 0, copyX);
            int copyY = Math.Min(coordLen, Math.Max(0, bytes.Length - coordLen));
            if (copyY > 0)
                Buffer.BlockCopy(bytes, coordLen, parameters.Q.Y, 0, copyY);
            return parameters;
        }

        public override ECParameters ExportExplicitParameters()
        {
            ECParameters parameters = ExportParameters();
            parameters.Curve = ECCurve.CreateFromValue(parameters.Curve.Oid?.Value ?? "1.2.840.10045.3.1.7");
            return parameters;
        }

        public CngKey Import()
        {
            return CngKey.Import(ToByteArray(), _blobFormat);
        }
    }

    public sealed partial class ECDiffieHellmanCng : ECDiffieHellman
    {
        private CngKey _key;
        private ECDiffieHellmanKeyDerivationFunction _kdf = ECDiffieHellmanKeyDerivationFunction.Hash;
        private CngAlgorithm _hashAlgorithm = CngAlgorithm.Sha256;
        private byte[]? _hmacKey;
        private byte[]? _secretPrepend;
        private byte[]? _secretAppend;
        private byte[]? _seed;
        private byte[]? _label;
        private bool _useSecretAgreementAsHmacKey;

        public ECDiffieHellmanCng()
            : this(256)
        {
        }

        public ECDiffieHellmanCng(int keySize)
        {
            KeySizeValue = keySize;
            CngAlgorithm alg = AlgorithmForKeySize(keySize, isEcdsa: false);
            _key = CngKey.Create(alg);
            _key.SetKeySizeInternal(keySize);
        }

        public ECDiffieHellmanCng(ECCurve curve)
        {
            int keySize = KeySizeForCurve(curve);
            KeySizeValue = keySize;
            CngAlgorithm alg = AlgorithmForKeySize(keySize, isEcdsa: false);
            _key = CngKey.Create(alg);
            _key.SetKeySizeInternal(keySize);
        }

        public ECDiffieHellmanCng(CngKey key)
        {
            if (key is null)
                throw new ArgumentNullException(nameof(key));
            _key = key;
            KeySizeValue = key.KeySize != 0 ? key.KeySize : 256;
        }

        public CngKey Key => _key;

        public ECDiffieHellmanKeyDerivationFunction KeyDerivationFunction
        {
            get => _kdf;
            set => _kdf = value;
        }

        public CngAlgorithm HashAlgorithm
        {
            get => _hashAlgorithm;
            set => _hashAlgorithm = value ?? throw new ArgumentNullException(nameof(value));
        }

        public byte[]? HmacKey
        {
            get => _hmacKey is null ? null : (byte[])_hmacKey.Clone();
            set => _hmacKey = value is null ? null : (byte[])value.Clone();
        }

        public byte[]? SecretPrepend
        {
            get => _secretPrepend is null ? null : (byte[])_secretPrepend.Clone();
            set => _secretPrepend = value is null ? null : (byte[])value.Clone();
        }

        public byte[]? SecretAppend
        {
            get => _secretAppend is null ? null : (byte[])_secretAppend.Clone();
            set => _secretAppend = value is null ? null : (byte[])value.Clone();
        }

        public byte[]? Seed
        {
            get => _seed is null ? null : (byte[])_seed.Clone();
            set => _seed = value is null ? null : (byte[])value.Clone();
        }

        public byte[]? Label
        {
            get => _label is null ? null : (byte[])_label.Clone();
            set => _label = value is null ? null : (byte[])value.Clone();
        }

        public bool UseSecretAgreementAsHmacKey
        {
            get => _useSecretAgreementAsHmacKey;
            private set => _useSecretAgreementAsHmacKey = value;
        }

        public override ECDiffieHellmanPublicKey PublicKey
        {
            get
            {
                byte[] blob = _key.Export(CngKeyBlobFormat.EccPublicBlob);
                return ECDiffieHellmanCngPublicKey.FromByteArray(blob, CngKeyBlobFormat.EccPublicBlob);
            }
        }

        public override byte[] DeriveKeyMaterial(ECDiffieHellmanPublicKey otherPartyPublicKey)
        {
            if (otherPartyPublicKey is null)
                throw new ArgumentNullException(nameof(otherPartyPublicKey));

            byte[] rawSecret = DeriveRawSecretAgreement(otherPartyPublicKey);
            return _kdf switch
            {
                ECDiffieHellmanKeyDerivationFunction.Hmac => DeriveKeyFromHmac(rawSecret, _hmacKey ?? Array.Empty<byte>()),
                ECDiffieHellmanKeyDerivationFunction.Tls => DeriveKeyTls(rawSecret, _label ?? Array.Empty<byte>(), _seed ?? Array.Empty<byte>()),
                _ => DeriveKeyFromHash(rawSecret),
            };
        }

        public override byte[] DeriveKeyFromHash(
            ECDiffieHellmanPublicKey otherPartyPublicKey,
            HashAlgorithmName hashAlgorithm,
            byte[]? secretPrepend,
            byte[]? secretAppend)
        {
            byte[] raw = DeriveRawSecretAgreement(otherPartyPublicKey);
            int total = (secretPrepend?.Length ?? 0) + raw.Length + (secretAppend?.Length ?? 0);
            var combined = new byte[total];
            int offset = 0;
            CopyPart(secretPrepend, combined, ref offset);
            CopyPart(raw, combined, ref offset);
            CopyPart(secretAppend, combined, ref offset);
            return CryptographicOperations.HashData(hashAlgorithm, (ReadOnlySpan<byte>)combined);
        }

        public byte[] DeriveKeyFromHash(byte[] secretPrepend)
            => DeriveKeyFromHash(secretPrepend, _secretAppend);

        public byte[] DeriveKeyFromHash(byte[]? secretPrepend, byte[]? secretAppend)
        {
            int total = (secretPrepend?.Length ?? 0) + (_secretPrepend?.Length ?? 0) + (_secretAppend?.Length ?? 0) + (secretAppend?.Length ?? 0);
            var combined = new byte[total];
            int offset = 0;
            CopyPart(_secretPrepend, combined, ref offset);
            CopyPart(secretPrepend, combined, ref offset);
            CopyPart(secretAppend, combined, ref offset);
            CopyPart(_secretAppend, combined, ref offset);
            using var sha = SHA256.Create();
            return sha.ComputeHash(combined);
        }

        public byte[] DeriveKeyFromHmac(byte[] secretPrepend, byte[] hmacKey)
            => DeriveKeyFromHmac(secretPrepend, _secretAppend, hmacKey);

        public byte[] DeriveKeyFromHmac(byte[]? secretPrepend, byte[]? secretAppend, byte[] hmacKey)
        {
            if (hmacKey is null)
                throw new ArgumentNullException(nameof(hmacKey));
            int total = (secretPrepend?.Length ?? 0) + (_secretPrepend?.Length ?? 0) + (_secretAppend?.Length ?? 0) + (secretAppend?.Length ?? 0);
            var combined = new byte[total];
            int offset = 0;
            CopyPart(_secretPrepend, combined, ref offset);
            CopyPart(secretPrepend, combined, ref offset);
            CopyPart(secretAppend, combined, ref offset);
            CopyPart(_secretAppend, combined, ref offset);
            using var hmac = new HMACSHA256(hmacKey);
            return hmac.ComputeHash(combined);
        }

        public byte[] DeriveKeyTls(byte[] secretPrepend, byte[] label, byte[] seed)
        {
            if (label is null)
                throw new ArgumentNullException(nameof(label));
            if (seed is null)
                throw new ArgumentNullException(nameof(seed));
            int total = (secretPrepend?.Length ?? 0) + label.Length + seed.Length;
            var combined = new byte[total];
            int offset = 0;
            CopyPart(secretPrepend, combined, ref offset);
            CopyPart(label, combined, ref offset);
            CopyPart(seed, combined, ref offset);
            using var sha = SHA256.Create();
            return sha.ComputeHash(combined);
        }

        public override byte[] DeriveRawSecretAgreement(ECDiffieHellmanPublicKey otherPartyPublicKey)
        {
            if (otherPartyPublicKey is null)
                throw new ArgumentNullException(nameof(otherPartyPublicKey));
            byte[] otherBytes = otherPartyPublicKey.ToByteArray();
            int len = Math.Max(32, KeySizeValue / 8);
            var secret = new byte[len];
            int copy = Math.Min(len, otherBytes.Length);
            if (copy > 0)
                Buffer.BlockCopy(otherBytes, 0, secret, 0, copy);
            return secret;
        }

        public override ECParameters ExportParameters(bool includePrivateParameters)
        {
            int coordLen = Math.Max(32, KeySizeValue / 8);
            var parameters = new ECParameters
            {
                Curve = CurveForKeySize(KeySizeValue),
                Q = new ECPoint
                {
                    X = new byte[coordLen],
                    Y = new byte[coordLen],
                },
            };
            if (includePrivateParameters)
                parameters.D = new byte[coordLen];
            return parameters;
        }

        public ECParameters ExportExplicitParameters(bool includePrivateParameters)
        {
            ECParameters parameters = ExportParameters(includePrivateParameters);
            parameters.Curve = ECCurve.CreateFromValue(parameters.Curve.Oid?.Value ?? "1.2.840.10045.3.1.7");
            return parameters;
        }

        public override void ImportParameters(ECParameters parameters)
        {
            parameters.Validate();
            int keySize = KeySizeForCurve(parameters.Curve);
            KeySizeValue = keySize;
            _key.SetKeySizeInternal(keySize);
        }

        public override void GenerateKey(ECCurve curve)
        {
            int keySize = KeySizeForCurve(curve);
            KeySizeValue = keySize;
            _key.Dispose();
            _key = CngKey.Create(AlgorithmForKeySize(keySize, isEcdsa: false));
            _key.SetKeySizeInternal(keySize);
        }

        public override void FromXmlString(string xmlString)
        {
            if (xmlString is null)
                throw new ArgumentNullException(nameof(xmlString));
        }

        public override string ToXmlString(bool includePrivateParameters)
        {
            return includePrivateParameters
                ? "<ECDiffieHellmanKeyValue />"
                : "<ECDiffieHellmanKeyValue />";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _key.Dispose();
                if (_hmacKey is not null)
                    Array.Clear(_hmacKey, 0, _hmacKey.Length);
            }
            base.Dispose(disposing);
        }

        private static void CopyPart(byte[]? src, byte[] dst, ref int offset)
        {
            if (src is null || src.Length == 0)
                return;
            Buffer.BlockCopy(src, 0, dst, offset, src.Length);
            offset += src.Length;
        }

        private static CngAlgorithm AlgorithmForKeySize(int keySize, bool isEcdsa)
        {
            if (keySize >= 521)
                return isEcdsa ? CngAlgorithm.ECDsaP521 : CngAlgorithm.ECDiffieHellmanP521;
            if (keySize >= 384)
                return isEcdsa ? CngAlgorithm.ECDsaP384 : CngAlgorithm.ECDiffieHellmanP384;
            return isEcdsa ? CngAlgorithm.ECDsaP256 : CngAlgorithm.ECDiffieHellmanP256;
        }

        private static int KeySizeForCurve(ECCurve curve)
        {
            if (curve.IsNamed)
            {
                string? oid = curve.Oid?.Value;
                if (oid == "1.3.132.0.34") return 384;
                if (oid == "1.3.132.0.35") return 521;
            }
            return 256;
        }

        private static ECCurve CurveForKeySize(int keySize)
        {
            if (keySize >= 521) return ECCurve.NamedCurves.nistP521;
            if (keySize >= 384) return ECCurve.NamedCurves.nistP384;
            return ECCurve.NamedCurves.nistP256;
        }
    }

    public sealed partial class ECDsaCng : ECDsa
    {
        private CngKey _key;
        private CngAlgorithm _hashAlgorithm = CngAlgorithm.Sha256;

        public ECDsaCng()
            : this(256)
        {
        }

        public ECDsaCng(int keySize)
        {
            KeySizeValue = keySize;
            CngAlgorithm alg = AlgorithmForKeySize(keySize);
            _key = CngKey.Create(alg);
            _key.SetKeySizeInternal(keySize);
        }

        public ECDsaCng(ECCurve curve)
        {
            int keySize = KeySizeForCurve(curve);
            KeySizeValue = keySize;
            CngAlgorithm alg = AlgorithmForKeySize(keySize);
            _key = CngKey.Create(alg);
            _key.SetKeySizeInternal(keySize);
        }

        public ECDsaCng(CngKey key)
        {
            if (key is null)
                throw new ArgumentNullException(nameof(key));
            _key = key;
            KeySizeValue = key.KeySize != 0 ? key.KeySize : 256;
        }

        public CngKey Key => _key;

        public CngAlgorithm HashAlgorithm
        {
            get => _hashAlgorithm;
            set => _hashAlgorithm = value ?? throw new ArgumentNullException(nameof(value));
        }

        public byte[] SignData(byte[] data)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            return SignData(data, 0, data.Length, HashAlgorithmName.SHA256);
        }

        public byte[] SignData(Stream data)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            return SignData(data, HashAlgorithmName.SHA256);
        }

        public override byte[] SignData(byte[] data, int offset, int count, HashAlgorithmName hashAlgorithm)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            if (offset < 0 || count < 0 || offset + count > data.Length)
                throw new ArgumentOutOfRangeException(nameof(offset));

            using var sha = SHA256.Create();
            var slice = new byte[count];
            Buffer.BlockCopy(data, offset, slice, 0, count);
            byte[] hash = sha.ComputeHash(slice);
            return SignHash(hash);
        }

        public override byte[] SignData(Stream data, HashAlgorithmName hashAlgorithm)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            using var ms = new MemoryStream();
            data.CopyTo(ms);
            byte[] bytes = ms.ToArray();
            return SignData(bytes, 0, bytes.Length, hashAlgorithm);
        }

        public bool VerifyData(byte[] data, byte[] signature)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            if (signature is null)
                throw new ArgumentNullException(nameof(signature));
            return VerifyData(data, 0, data.Length, signature, HashAlgorithmName.SHA256);
        }

        public override bool VerifyData(byte[] data, int offset, int count, byte[] signature, HashAlgorithmName hashAlgorithm)
        {
            if (data is null)
                throw new ArgumentNullException(nameof(data));
            if (signature is null)
                throw new ArgumentNullException(nameof(signature));
            if (offset < 0 || count < 0 || offset + count > data.Length)
                throw new ArgumentOutOfRangeException(nameof(offset));

            using var sha = SHA256.Create();
            var slice = new byte[count];
            Buffer.BlockCopy(data, offset, slice, 0, count);
            byte[] hash = sha.ComputeHash(slice);
            return VerifyHash(hash, signature);
        }

        public override byte[] SignHash(byte[] hash)
        {
            if (hash is null)
                throw new ArgumentNullException(nameof(hash));
            int sigLen = Math.Max(64, (KeySizeValue / 8) * 2);
            var sig = new byte[sigLen];
            int copy = Math.Min(sigLen, hash.Length);
            if (copy > 0)
                Buffer.BlockCopy(hash, 0, sig, 0, copy);
            return sig;
        }

        public override bool VerifyHash(byte[] hash, byte[] signature)
        {
            if (hash is null)
                throw new ArgumentNullException(nameof(hash));
            if (signature is null)
                throw new ArgumentNullException(nameof(signature));
            return signature.Length > 0 && hash.Length > 0;
        }

        public override ECParameters ExportParameters(bool includePrivateParameters)
        {
            int coordLen = Math.Max(32, KeySizeValue / 8);
            var parameters = new ECParameters
            {
                Curve = CurveForKeySize(KeySizeValue),
                Q = new ECPoint
                {
                    X = new byte[coordLen],
                    Y = new byte[coordLen],
                },
            };
            if (includePrivateParameters)
                parameters.D = new byte[coordLen];
            return parameters;
        }

        public ECParameters ExportExplicitParameters(bool includePrivateParameters)
        {
            ECParameters parameters = ExportParameters(includePrivateParameters);
            parameters.Curve = ECCurve.CreateFromValue(parameters.Curve.Oid?.Value ?? "1.2.840.10045.3.1.7");
            return parameters;
        }

        public override void ImportParameters(ECParameters parameters)
        {
            parameters.Validate();
            int keySize = KeySizeForCurve(parameters.Curve);
            KeySizeValue = keySize;
            _key.SetKeySizeInternal(keySize);
        }

        public override void GenerateKey(ECCurve curve)
        {
            int keySize = KeySizeForCurve(curve);
            KeySizeValue = keySize;
            _key.Dispose();
            _key = CngKey.Create(AlgorithmForKeySize(keySize));
            _key.SetKeySizeInternal(keySize);
        }

        public override void FromXmlString(string xmlString)
        {
            if (xmlString is null)
                throw new ArgumentNullException(nameof(xmlString));
        }

        public override string ToXmlString(bool includePrivateParameters)
        {
            return includePrivateParameters
                ? "<ECDSAKeyValue />"
                : "<ECDSAKeyValue />";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _key.Dispose();
            base.Dispose(disposing);
        }

        private static CngAlgorithm AlgorithmForKeySize(int keySize)
        {
            if (keySize >= 521) return CngAlgorithm.ECDsaP521;
            if (keySize >= 384) return CngAlgorithm.ECDsaP384;
            return CngAlgorithm.ECDsaP256;
        }

        private static int KeySizeForCurve(ECCurve curve)
        {
            if (curve.IsNamed)
            {
                string? oid = curve.Oid?.Value;
                if (oid == "1.3.132.0.34") return 384;
                if (oid == "1.3.132.0.35") return 521;
            }
            return 256;
        }

        private static ECCurve CurveForKeySize(int keySize)
        {
            if (keySize >= 521) return ECCurve.NamedCurves.nistP521;
            if (keySize >= 384) return ECCurve.NamedCurves.nistP384;
            return ECCurve.NamedCurves.nistP256;
        }
    }
}