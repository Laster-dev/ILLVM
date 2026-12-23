using System.Collections;
using System.Collections.Generic;

namespace System.Security.Cryptography.X509Certificates
{
    public struct X509ChainStatus
    {
        public X509ChainStatusFlags Status { get; set; }
        public string StatusInformation { get; set; }
    }

    public sealed class X509ChainElement
    {
        internal X509ChainElement(X509Certificate2 certificate, X509ChainStatus[] status, string information)
        {
            Certificate = certificate;
            ChainElementStatus = status ?? Array.Empty<X509ChainStatus>();
            Information = information ?? string.Empty;
        }

        public X509Certificate2 Certificate { get; }
        public X509ChainStatus[] ChainElementStatus { get; }
        public string Information { get; }
    }

    public sealed class X509ChainElementCollection : ICollection, IEnumerable
    {
        private readonly List<X509ChainElement> _list = new List<X509ChainElement>();

        internal X509ChainElementCollection() { }

        internal void Add(X509ChainElement element) => _list.Add(element);
        internal void Clear() => _list.Clear();

        public int Count => _list.Count;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public X509ChainElement this[int index] => _list[index];

        public void CopyTo(X509ChainElement[] array, int index) => _list.CopyTo(array, index);

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Multidimensional array is not supported.", "array");
            if (index < 0 || index + _list.Count > array.Length) throw new ArgumentOutOfRangeException("index");
            if (array is X509ChainElement[] typed) { CopyTo(typed, index); return; }
            if (array is object[] objArr)
            {
                for (int i = 0; i < _list.Count; i++) objArr[index + i] = _list[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public X509ChainElementEnumerator GetEnumerator() => new X509ChainElementEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class X509ChainElementEnumerator : IEnumerator
    {
        private readonly X509ChainElementCollection _collection;
        private int _current = -1;

        internal X509ChainElementEnumerator(X509ChainElementCollection collection)
        {
            _collection = collection;
        }

        public X509ChainElement Current => _collection[_current];
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_current >= _collection.Count - 1) return false;
            _current++;
            return true;
        }

        public void Reset() => _current = -1;
    }

    public sealed class X509ChainPolicy
    {
        public X509ChainPolicy()
        {
            Reset();
        }

        public OidCollection ApplicationPolicy { get; } = new OidCollection();
        public OidCollection CertificatePolicy { get; } = new OidCollection();
        public X509Certificate2Collection CustomTrustStore { get; } = new X509Certificate2Collection();
        public X509Certificate2Collection ExtraStore { get; } = new X509Certificate2Collection();
        public X509RevocationMode RevocationMode { get; set; }
        public X509RevocationFlag RevocationFlag { get; set; }
        public X509VerificationFlags VerificationFlags { get; set; }
        public X509ChainTrustMode TrustMode { get; set; }
        public DateTime VerificationTime { get; set; }
        public bool VerificationTimeIgnored { get; set; }
        public TimeSpan UrlRetrievalTimeout { get; set; }
        public bool DisableCertificateDownloads { get; set; }

        public void Reset()
        {
            ApplicationPolicy.GetEnumerator();
            RevocationMode = X509RevocationMode.Online;
            RevocationFlag = X509RevocationFlag.ExcludeRoot;
            VerificationFlags = X509VerificationFlags.NoFlag;
            TrustMode = X509ChainTrustMode.System;
            VerificationTime = DateTime.UtcNow;
            VerificationTimeIgnored = true;
            UrlRetrievalTimeout = TimeSpan.Zero;
            DisableCertificateDownloads = false;
        }

        public X509ChainPolicy Clone()
        {
            var copy = new X509ChainPolicy
            {
                RevocationMode = RevocationMode,
                RevocationFlag = RevocationFlag,
                VerificationFlags = VerificationFlags,
                TrustMode = TrustMode,
                VerificationTime = VerificationTime,
                VerificationTimeIgnored = VerificationTimeIgnored,
                UrlRetrievalTimeout = UrlRetrievalTimeout,
                DisableCertificateDownloads = DisableCertificateDownloads
            };
            for (int i = 0; i < ApplicationPolicy.Count; i++) copy.ApplicationPolicy.Add(new Oid(ApplicationPolicy[i]));
            for (int i = 0; i < CertificatePolicy.Count; i++) copy.CertificatePolicy.Add(new Oid(CertificatePolicy[i]));
            copy.CustomTrustStore.AddRange(CustomTrustStore);
            copy.ExtraStore.AddRange(ExtraStore);
            return copy;
        }
    }

    public partial class X509Chain : IDisposable
    {
        private X509ChainPolicy _policy = new X509ChainPolicy();
        private readonly X509ChainElementCollection _elements = new X509ChainElementCollection();
        private X509ChainStatus[] _status = Array.Empty<X509ChainStatus>();

        public X509Chain() { }
        public X509Chain(bool useMachineContext) { }
        public X509Chain(IntPtr chainContext) { }

        public static X509Chain Create() => new X509Chain();

        public IntPtr ChainContext => IntPtr.Zero;
        public X509ChainElementCollection ChainElements => _elements;
        public X509ChainPolicy ChainPolicy
        {
            get => _policy;
            set => _policy = value ?? throw new ArgumentNullException("value");
        }
        public X509ChainStatus[] ChainStatus => _status;

        public bool Build(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            Reset();

            var statuses = new List<X509ChainStatus>();
            DateTime checkTime = _policy.VerificationTimeIgnored ? DateTime.UtcNow : _policy.VerificationTime;

            if ((_policy.VerificationFlags & X509VerificationFlags.IgnoreNotTimeValid) == 0)
            {
                if (checkTime < certificate.NotBefore || checkTime > certificate.NotAfter)
                {
                    statuses.Add(new X509ChainStatus
                    {
                        Status = X509ChainStatusFlags.NotTimeValid,
                        StatusInformation = "A required certificate is not within its validity period."
                    });
                }
            }

            // Check if self-signed or in CustomTrustStore
            bool trusted = false;
            if (_policy.TrustMode == X509ChainTrustMode.CustomRootTrust)
            {
                for (int i = 0; i < _policy.CustomTrustStore.Count; i++)
                {
                    if (_policy.CustomTrustStore[i].Equals(certificate))
                    {
                        trusted = true;
                        break;
                    }
                }
            }

            if (!trusted && (_policy.VerificationFlags & X509VerificationFlags.AllowUnknownCertificateAuthority) == 0)
            {
                statuses.Add(new X509ChainStatus
                {
                    Status = X509ChainStatusFlags.UntrustedRoot,
                    StatusInformation = "A certificate chain processed, but terminated in a root certificate which is not trusted."
                });
            }

            _status = statuses.ToArray();
            _elements.Add(new X509ChainElement(certificate, _status, string.Empty));
            return _status.Length == 0;
        }

        public void Reset()
        {
            _elements.Clear();
            _status = Array.Empty<X509ChainStatus>();
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            Reset();
        }
    }

    public sealed class X509Store : IDisposable
    {
        private readonly X509Certificate2Collection _certificates = new X509Certificate2Collection();
        private bool _isOpen;

        public X509Store() : this(StoreName.My, StoreLocation.CurrentUser) { }
        public X509Store(string storeName) : this(storeName, StoreLocation.CurrentUser) { }
        public X509Store(StoreName storeName) : this(storeName, StoreLocation.CurrentUser) { }
        public X509Store(StoreLocation storeLocation) : this(StoreName.My, storeLocation) { }
        public X509Store(StoreName storeName, StoreLocation storeLocation)
        {
            Name = storeName.ToString();
            Location = storeLocation;
        }
        public X509Store(StoreName storeName, StoreLocation storeLocation, OpenFlags flags)
            : this(storeName, storeLocation)
        {
            Open(flags);
        }
        public X509Store(string storeName, StoreLocation storeLocation)
        {
            Name = storeName ?? throw new ArgumentNullException("storeName");
            Location = storeLocation;
        }
        public X509Store(string storeName, StoreLocation storeLocation, OpenFlags flags)
            : this(storeName, storeLocation)
        {
            Open(flags);
        }
        public X509Store(IntPtr storeHandle) { }

        public IntPtr StoreHandle => IntPtr.Zero;
        public StoreLocation Location { get; }
        public string Name { get; }
        public bool IsOpen => _isOpen;
        public X509Certificate2Collection Certificates => _certificates;

        public void Open(OpenFlags flags) => _isOpen = true;
        public void Close() => _isOpen = false;

        public void Add(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            _certificates.Add(certificate);
        }

        public void AddRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            _certificates.AddRange(certificates);
        }

        public void Remove(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            _certificates.Remove(certificate);
        }

        public void RemoveRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            _certificates.RemoveRange(certificates);
        }

        public void Dispose() => Close();
    }
}
