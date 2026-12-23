// CspAndAsnCollections.cs
#nullable enable

using System.Collections;
using System.Runtime.InteropServices;

namespace System.Security.Cryptography
{
    public enum KeyNumber
    {
        Exchange = 1,
        Signature = 2,
    }

    [Flags]
    public enum CspProviderFlags
    {
        NoFlags = 0,
        UseMachineKeyStore = 1,
        UseDefaultKeyContainer = 2,
        UseNonExportableKey = 4,
        UseExistingKey = 8,
        UseArchivableKey = 16,
        UseUserProtectedKey = 32,
        NoPrompt = 64,
        CreateEphemeralKey = 128,
    }

    public sealed partial class CspParameters
    {
        public int ProviderType;
        public string? ProviderName;
        public string? KeyContainerName;
        public int KeyNumber;
        public IntPtr ParentWindowHandle { get; set; }

        private CspProviderFlags _flags;

        public CspParameters()
            : this(24, null, null) // PROV_RSA_AES = 24
        {
        }

        public CspParameters(int dwTypeIn)
            : this(dwTypeIn, null, null)
        {
        }

        public CspParameters(int dwTypeIn, string? strProviderNameIn)
            : this(dwTypeIn, strProviderNameIn, null)
        {
        }

        public CspParameters(int dwTypeIn, string? strProviderNameIn, string? strContainerNameIn)
            : this(dwTypeIn, strProviderNameIn, strContainerNameIn, CspProviderFlags.NoFlags)
        {
        }

        internal CspParameters(
            int providerType,
            string? providerName,
            string? keyContainerName,
            CspProviderFlags flags)
        {
            ProviderType = providerType;
            ProviderName = providerName;
            KeyContainerName = keyContainerName;
            KeyNumber = -1;
            _flags = flags;
        }

        public CspProviderFlags Flags
        {
            get => _flags;
            set => _flags = value;
        }
    }

    public sealed partial class CspKeyContainerInfo
    {
        private readonly CspParameters _parameters;
        private readonly bool _randomKeyContainer;

        public CspKeyContainerInfo(CspParameters parameters)
            : this(parameters, randomKeyContainer: false)
        {
        }

        internal CspKeyContainerInfo(CspParameters parameters, bool randomKeyContainer)
        {
            ArgumentNullException.ThrowIfNull(parameters);

            _parameters = new CspParameters(
                parameters.ProviderType,
                parameters.ProviderName,
                parameters.KeyContainerName,
                parameters.Flags)
            {
                KeyNumber = parameters.KeyNumber,
                ParentWindowHandle = parameters.ParentWindowHandle,
            };
            _randomKeyContainer = randomKeyContainer;
        }

        public bool Accessible => false;

        public bool Exportable => (_parameters.Flags & CspProviderFlags.UseNonExportableKey) == 0;

        public bool HardwareDevice => false;

        public string KeyContainerName => _parameters.KeyContainerName ?? string.Empty;

        public KeyNumber KeyNumber => (KeyNumber)_parameters.KeyNumber;

        public bool MachineKeyStore => (_parameters.Flags & CspProviderFlags.UseMachineKeyStore) != 0;

        public bool Protected => false;

        public string ProviderName => _parameters.ProviderName ?? string.Empty;

        public int ProviderType => _parameters.ProviderType;

        public bool RandomlyGenerated => _randomKeyContainer;

        public bool Removable => false;

        public string UniqueKeyContainerName => KeyContainerName;
    }

    public interface ICspAsymmetricAlgorithm
    {
        CspKeyContainerInfo CspKeyContainerInfo { get; }

        byte[] ExportCspBlob(bool includePrivateParameters);

        void ImportCspBlob(byte[] rawData);
    }
}
