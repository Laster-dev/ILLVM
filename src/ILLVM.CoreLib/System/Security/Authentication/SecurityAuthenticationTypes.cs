// SecurityAuthenticationTypes.cs
#nullable enable

using System;

namespace System.Security.Authentication
{
    public enum CipherAlgorithmType
    {
        None = 0,
        Des = 26113,
        Rc2 = 26114,
        TripleDes = 26115,
        Aes128 = 26126,
        Aes192 = 26127,
        Aes256 = 26128,
        Aes = 26129,
        Rc4 = 26625,
        Null = 24576
    }

    public enum ExchangeAlgorithmType
    {
        None = 0,
        RsaSign = 9216,
        RsaKeyX = 41984,
        DiffieHellman = 43522
    }

    public enum HashAlgorithmType
    {
        None = 0,
        Md5 = 32771,
        Sha1 = 32772,
        Sha256 = 32780,
        Sha384 = 32781,
        Sha512 = 32782
    }

    namespace ExtendedProtection
    {
        public enum ChannelBindingKind
        {
            Unknown = 0,
            Unique = 25,
            Endpoint = 26
        }

        public abstract class ChannelBinding : IDisposable
        {
            public abstract int Size { get; }

            public void Dispose()
            {
                Dispose(true);
                GC.SuppressFinalize(this);
            }

            protected virtual void Dispose(bool disposing)
            {
            }
        }
    }
}
