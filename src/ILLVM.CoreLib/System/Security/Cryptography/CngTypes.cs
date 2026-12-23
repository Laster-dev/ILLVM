// CngTypes.cs
#nullable enable

using System;
using System.Collections.ObjectModel;

namespace System.Security.Cryptography
{
    [Flags]
    public enum CngExportPolicies
    {
        None = 0,
        AllowExport = 1,
        AllowPlaintextExport = 2,
        AllowArchiving = 4,
        AllowPlaintextArchiving = 8
    }

    [Flags]
    public enum CngKeyCreationOptions
    {
        None = 0,
        MachineKey = 32,
        OverwriteExistingKey = 128,
        PreferVbs = 65536,
        RequireVbs = 131072,
        UsePerBootKey = 262144,
    }

    [Flags]
    public enum CngKeyHandleOpenOptions
    {
        None = 0,
        EphemeralKey = 1
    }

    [Flags]
    public enum CngKeyOpenOptions
    {
        None = 0,
        UserKey = 0,
        MachineKey = 32,
        Silent = 64
    }

    [Flags]
    public enum CngKeyUsages
    {
        None = 0,
        Decryption = 1,
        Signing = 2,
        KeyAgreement = 4,
        AllUsages = 16777215
    }

    [Flags]
    public enum CngPropertyOptions
    {
        None = 0,
        Persist = unchecked((int)0x80000000),
        CustomProperty = 1073741824
    }

    [Flags]
    public enum CngUIProtectionLevels
    {
        None = 0,
        ProtectKey = 1,
        ForceHighProtection = 2
    }

    public sealed partial class CngAlgorithm : IEquatable<CngAlgorithm>
    {
        private readonly string _algorithm;

        public CngAlgorithm(string algorithm)
        {
            ArgumentNullException.ThrowIfNull(algorithm);
            if (algorithm.Length == 0)
            {
                throw new ArgumentException("Algorithm name cannot be empty.", nameof(algorithm));
            }

            _algorithm = algorithm;
        }

        public string Algorithm => _algorithm;

        public static CngAlgorithm ECDiffieHellman => field ??= new CngAlgorithm("ECDH");
        public static CngAlgorithm ECDiffieHellmanP256 => field ??= new CngAlgorithm("ECDH_P256");
        public static CngAlgorithm ECDiffieHellmanP384 => field ??= new CngAlgorithm("ECDH_P384");
        public static CngAlgorithm ECDiffieHellmanP521 => field ??= new CngAlgorithm("ECDH_P521");
        public static CngAlgorithm ECDsa => field ??= new CngAlgorithm("ECDSA");
        public static CngAlgorithm ECDsaP256 => field ??= new CngAlgorithm("ECDSA_P256");
        public static CngAlgorithm ECDsaP384 => field ??= new CngAlgorithm("ECDSA_P384");
        public static CngAlgorithm ECDsaP521 => field ??= new CngAlgorithm("ECDSA_P521");
        public static CngAlgorithm MD5 => field ??= new CngAlgorithm("MD5");
        public static CngAlgorithm Sha1 => field ??= new CngAlgorithm("SHA1");
        public static CngAlgorithm Sha256 => field ??= new CngAlgorithm("SHA256");
        public static CngAlgorithm Sha384 => field ??= new CngAlgorithm("SHA384");
        public static CngAlgorithm Sha512 => field ??= new CngAlgorithm("SHA512");
        public static CngAlgorithm Rsa => field ??= new CngAlgorithm("RSA");
        public static CngAlgorithm MLDsa => field ??= new CngAlgorithm("MLDSA");
        public static CngAlgorithm MLKem => field ??= new CngAlgorithm("MLKEM");
        public static CngAlgorithm SlhDsa => field ??= new CngAlgorithm("SLHDSA");

        public static bool operator ==(CngAlgorithm? left, CngAlgorithm? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(CngAlgorithm? left, CngAlgorithm? right) => !(left == right);

        public override bool Equals(object? obj) => obj is CngAlgorithm other && Equals(other);

        public bool Equals(CngAlgorithm? other)
        {
            if (other is null)
            {
                return false;
            }

            return string.Equals(_algorithm, other._algorithm, StringComparison.Ordinal);
        }

        public override int GetHashCode() => _algorithm.GetHashCode();

        public override string ToString() => _algorithm;
    }

    public sealed partial class CngAlgorithmGroup : IEquatable<CngAlgorithmGroup>
    {
        private readonly string _algorithmGroup;

        public CngAlgorithmGroup(string algorithmGroup)
        {
            ArgumentNullException.ThrowIfNull(algorithmGroup);
            if (algorithmGroup.Length == 0)
            {
                throw new ArgumentException("Algorithm group name cannot be empty.", nameof(algorithmGroup));
            }

            _algorithmGroup = algorithmGroup;
        }

        public string AlgorithmGroup => _algorithmGroup;

        public static CngAlgorithmGroup DiffieHellman => field ??= new CngAlgorithmGroup("DH");
        public static CngAlgorithmGroup Dsa => field ??= new CngAlgorithmGroup("DSA");
        public static CngAlgorithmGroup ECDiffieHellman => field ??= new CngAlgorithmGroup("ECDH");
        public static CngAlgorithmGroup ECDsa => field ??= new CngAlgorithmGroup("ECDSA");
        public static CngAlgorithmGroup Rsa => field ??= new CngAlgorithmGroup("RSA");
        public static CngAlgorithmGroup MLDsa => field ??= new CngAlgorithmGroup("MLDSA");
        public static CngAlgorithmGroup MLKem => field ??= new CngAlgorithmGroup("MLKEM");
        public static CngAlgorithmGroup SlhDsa => field ??= new CngAlgorithmGroup("SLHDSA");

        public static bool operator ==(CngAlgorithmGroup? left, CngAlgorithmGroup? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(CngAlgorithmGroup? left, CngAlgorithmGroup? right) => !(left == right);

        public override bool Equals(object? obj) => obj is CngAlgorithmGroup other && Equals(other);

        public bool Equals(CngAlgorithmGroup? other)
        {
            if (other is null)
            {
                return false;
            }

            return string.Equals(_algorithmGroup, other._algorithmGroup, StringComparison.Ordinal);
        }

        public override int GetHashCode() => _algorithmGroup.GetHashCode();

        public override string ToString() => _algorithmGroup;
    }

    public sealed partial class CngKeyBlobFormat : IEquatable<CngKeyBlobFormat>
    {
        private readonly string _format;

        public CngKeyBlobFormat(string format)
        {
            ArgumentNullException.ThrowIfNull(format);
            if (format.Length == 0)
            {
                throw new ArgumentException("Blob format name cannot be empty.", nameof(format));
            }

            _format = format;
        }

        public string Format => _format;

        public static CngKeyBlobFormat EccPrivateBlob => field ??= new CngKeyBlobFormat("ECCPRIVATEBLOB");
        public static CngKeyBlobFormat EccPublicBlob => field ??= new CngKeyBlobFormat("ECCPUBLICBLOB");
        public static CngKeyBlobFormat EccFullPrivateBlob => field ??= new CngKeyBlobFormat("ECCFULLPRIVATEBLOB");
        public static CngKeyBlobFormat EccFullPublicBlob => field ??= new CngKeyBlobFormat("ECCFULLPUBLICBLOB");
        public static CngKeyBlobFormat GenericPrivateBlob => field ??= new CngKeyBlobFormat("PRIVATEBLOB");
        public static CngKeyBlobFormat GenericPublicBlob => field ??= new CngKeyBlobFormat("PUBLICBLOB");
        public static CngKeyBlobFormat OpaqueTransportBlob => field ??= new CngKeyBlobFormat("OpaqueTransport");
        public static CngKeyBlobFormat Pkcs8PrivateBlob => field ??= new CngKeyBlobFormat("PKCS8_PRIVATEKEY");

        public static bool operator ==(CngKeyBlobFormat? left, CngKeyBlobFormat? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(CngKeyBlobFormat? left, CngKeyBlobFormat? right) => !(left == right);

        public override bool Equals(object? obj) => obj is CngKeyBlobFormat other && Equals(other);

        public bool Equals(CngKeyBlobFormat? other)
        {
            if (other is null)
            {
                return false;
            }

            return string.Equals(_format, other._format, StringComparison.Ordinal);
        }

        public override int GetHashCode() => _format.GetHashCode();

        public override string ToString() => _format;
    }

    public sealed class CngProvider : IEquatable<CngProvider>
    {
        private readonly string _provider;

        public CngProvider(string provider)
        {
            ArgumentNullException.ThrowIfNull(provider);
            if (provider.Length == 0)
            {
                throw new ArgumentException("Provider name cannot be empty.", nameof(provider));
            }

            _provider = provider;
        }

        public string Provider => _provider;

        public static CngProvider MicrosoftPlatformCryptoProvider =>
            field ??= new CngProvider("Microsoft Platform Crypto Provider");

        public static CngProvider MicrosoftSmartCardKeyStorageProvider =>
            field ??= new CngProvider("Microsoft Smart Card Key Storage Provider");

        public static CngProvider MicrosoftSoftwareKeyStorageProvider =>
            field ??= new CngProvider("Microsoft Software Key Storage Provider");

        public static bool operator ==(CngProvider? left, CngProvider? right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left is null || right is null)
            {
                return false;
            }

            return left.Equals(right);
        }

        public static bool operator !=(CngProvider? left, CngProvider? right) => !(left == right);

        public override bool Equals(object? obj) => obj is CngProvider other && Equals(other);

        public bool Equals(CngProvider? other)
        {
            if (other is null)
            {
                return false;
            }

            return string.Equals(_provider, other._provider, StringComparison.Ordinal);
        }

        public override int GetHashCode() => _provider.GetHashCode();

        public override string ToString() => _provider;
    }

    public readonly partial struct CngProperty : IEquatable<CngProperty>
    {
        private readonly string _name;
        private readonly byte[]? _value;
        private readonly CngPropertyOptions _options;

        public CngProperty(string name, byte[]? value, CngPropertyOptions options)
        {
            ArgumentNullException.ThrowIfNull(name);
            _name = name;
            _value = value is null ? null : (byte[])value.Clone();
            _options = options;
        }

        public string Name => _name;

        public CngPropertyOptions Options => _options;

        public byte[]? GetValue() => _value is null ? null : (byte[])_value.Clone();

        public static bool operator ==(CngProperty left, CngProperty right) => left.Equals(right);

        public static bool operator !=(CngProperty left, CngProperty right) => !left.Equals(right);

        public override bool Equals(object? obj) => obj is CngProperty other && Equals(other);

        public bool Equals(CngProperty other)
        {
            if (_options != other._options)
            {
                return false;
            }

            if (!string.Equals(_name, other._name, StringComparison.Ordinal))
            {
                return false;
            }

            if (ReferenceEquals(_value, other._value))
            {
                return true;
            }

            if (_value is null || other._value is null)
            {
                return false;
            }

            return _value.AsSpan().SequenceEqual(other._value);
        }

        public override int GetHashCode()
        {
            HashCode hash = new();
            hash.Add(_name);
            hash.Add(_options);
            if (_value is not null)
            {
                hash.AddBytes(_value);
            }

            return hash.ToHashCode();
        }
    }

    public sealed class CngPropertyCollection : Collection<CngProperty>
    {
        public CngPropertyCollection()
        {
        }
    }

    public sealed class CngUIPolicy
    {
        public CngUIPolicy(CngUIProtectionLevels protectionLevel)
            : this(protectionLevel, null, null, null, null)
        {
        }

        public CngUIPolicy(CngUIProtectionLevels protectionLevel, string? friendlyName)
            : this(protectionLevel, friendlyName, null, null, null)
        {
        }

        public CngUIPolicy(CngUIProtectionLevels protectionLevel, string? friendlyName, string? description)
            : this(protectionLevel, friendlyName, description, null, null)
        {
        }

        public CngUIPolicy(
            CngUIProtectionLevels protectionLevel,
            string? friendlyName,
            string? description,
            string? useContext)
            : this(protectionLevel, friendlyName, description, useContext, null)
        {
        }

        public CngUIPolicy(
            CngUIProtectionLevels protectionLevel,
            string? friendlyName,
            string? description,
            string? useContext,
            string? creationTitle)
        {
            ProtectionLevel = protectionLevel;
            FriendlyName = friendlyName;
            Description = description;
            UseContext = useContext;
            CreationTitle = creationTitle;
        }

        public CngUIProtectionLevels ProtectionLevel { get; }
        public string? FriendlyName { get; }
        public string? Description { get; }
        public string? UseContext { get; }
        public string? CreationTitle { get; }
    }

    public sealed class CngKeyCreationParameters
    {
        private readonly CngPropertyCollection _parameters = new();
        private CngProvider _provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;

        public CngKeyCreationParameters()
        {
        }

        public CngExportPolicies? ExportPolicy { get; set; }
        public CngKeyCreationOptions KeyCreationOptions { get; set; }
        public CngKeyUsages? KeyUsage { get; set; }
        public CngPropertyCollection Parameters => _parameters;
        public IntPtr ParentWindowHandle { get; set; }

        public CngProvider Provider
        {
            get => _provider;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _provider = value;
            }
        }

        public CngUIPolicy? UIPolicy { get; set; }
    }
}
