using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace System.Security.Cryptography.X509Certificates
{
    internal static class X509Win32Native
    {
        [DllImport("illvm_runtime")]
        internal static extern long illvm_x509_store_open(string storeName, int location, int openFlags);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_x509_store_close(long hStore);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_x509_store_enum_next(long hStore, long prevCertCtx);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_x509_cert_get_raw_der(long certCtx);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_x509_store_add(long hStore, byte[] derBytes);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_x509_store_remove(long hStore, byte[] derBytes);

        [DllImport("illvm_runtime")]
        internal static extern long illvm_x509_chain_build(byte[] leafDer, int useMachine, int revMode, int revFlag, long verifyTimeTicks, out int outErrorStatus);

        [DllImport("illvm_runtime")]
        internal static extern int illvm_x509_chain_get_element_count(long hChain);

        [DllImport("illvm_runtime")]
        internal static extern byte[] illvm_x509_chain_get_element_der(long hChain, int index, out int outErrorStatus);

        [DllImport("illvm_runtime")]
        internal static extern void illvm_x509_chain_free(long hChain);
    }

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
        private SafeX509ChainHandle _safeHandle = SafeX509ChainHandle.InvalidHandle;
        private readonly bool _useMachineContext;

        public X509Chain() { }
        public X509Chain(bool useMachineContext) { _useMachineContext = useMachineContext; }
        public X509Chain(IntPtr chainContext)
        {
            if (chainContext != IntPtr.Zero)
                _safeHandle = new SafeX509ChainHandle(chainContext);
        }

        public static X509Chain Create() => new X509Chain();

        public IntPtr ChainContext => _safeHandle != null && !_safeHandle.IsInvalid ? _safeHandle.DangerousGetHandle() : IntPtr.Zero;
        public SafeX509ChainHandle SafeHandle => _safeHandle ?? SafeX509ChainHandle.InvalidHandle;
        public X509ChainElementCollection ChainElements => _elements;
        public X509ChainPolicy ChainPolicy
        {
            get => _policy;
            set => _policy = value ?? throw new ArgumentNullException("value");
        }
        public X509ChainStatus[] ChainStatus => _status;

        private static X509ChainStatus[] DecodeWin32TrustStatus(int errorBits, X509VerificationFlags ignoreFlags)
        {
            if (errorBits == 0) return Array.Empty<X509ChainStatus>();
            var list = new List<X509ChainStatus>();
            void Check(int mask, X509ChainStatusFlags flag, X509VerificationFlags ignoreMask, string info)
            {
                if ((errorBits & mask) != 0 && (ignoreFlags & ignoreMask) == 0)
                    list.Add(new X509ChainStatus { Status = flag, StatusInformation = info });
            }
            Check(0x00000001, X509ChainStatusFlags.NotTimeValid, X509VerificationFlags.IgnoreNotTimeValid, "A required certificate is not within its validity period.");
            Check(0x00000002, X509ChainStatusFlags.NotTimeNested, X509VerificationFlags.IgnoreNotTimeNested, "The validity periods of the certification chain do not nest correctly.");
            Check(0x00000004, X509ChainStatusFlags.Revoked, X509VerificationFlags.NoFlag, "A certificate was explicitly revoked by its issuer.");
            Check(0x00000008, X509ChainStatusFlags.NotSignatureValid, X509VerificationFlags.NoFlag, "The signature of the certificate cannot be verified.");
            Check(0x00000010, X509ChainStatusFlags.NotValidForUsage, X509VerificationFlags.IgnoreWrongUsage, "The certificate is not valid for the requested usage.");
            Check(0x00000020, X509ChainStatusFlags.UntrustedRoot, X509VerificationFlags.AllowUnknownCertificateAuthority, "A certificate chain processed, but terminated in a root certificate which is not trusted.");
            Check(0x00000040, X509ChainStatusFlags.RevocationStatusUnknown, X509VerificationFlags.IgnoreEndRevocationUnknown | X509VerificationFlags.IgnoreCertificateAuthorityRevocationUnknown | X509VerificationFlags.IgnoreRootRevocationUnknown, "The revocation function was unable to check revocation for the certificate.");
            Check(0x00000080, X509ChainStatusFlags.Cyclic, X509VerificationFlags.NoFlag, "A cyclic certificate chain was detected.");
            Check(0x00010000, X509ChainStatusFlags.PartialChain, X509VerificationFlags.AllowUnknownCertificateAuthority, "A certificate chain could not be built to a trusted root authority.");
            Check(0x01000000, X509ChainStatusFlags.OfflineRevocation, X509VerificationFlags.IgnoreEndRevocationUnknown | X509VerificationFlags.IgnoreCertificateAuthorityRevocationUnknown | X509VerificationFlags.IgnoreRootRevocationUnknown, "The revocation server was offline.");
            return list.ToArray();
        }

        public bool Build(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            Reset();

            if (_policy.TrustMode == X509ChainTrustMode.System && certificate.RawData != null && certificate.RawData.Length > 0)
            {
                long verifyTicks = _policy.VerificationTimeIgnored ? 0L : _policy.VerificationTime.ToUniversalTime().Ticks;
                long hChain = X509Win32Native.illvm_x509_chain_build(
                    certificate.RawData,
                    _useMachineContext ? 1 : 0,
                    (int)_policy.RevocationMode,
                    (int)_policy.RevocationFlag,
                    verifyTicks,
                    out int errStatus);

                if (hChain != 0)
                {
                    _safeHandle = new SafeX509ChainHandle(new IntPtr(hChain));
                    _status = DecodeWin32TrustStatus(errStatus, _policy.VerificationFlags);
                    int elemCount = X509Win32Native.illvm_x509_chain_get_element_count(hChain);
                    for (int i = 0; i < elemCount; i++)
                    {
                        byte[] elemDer = X509Win32Native.illvm_x509_chain_get_element_der(hChain, i, out int elemErr);
                        X509Certificate2 elemCert = (i == 0) ? certificate : new X509Certificate2(elemDer);
                        X509ChainStatus[] elemStatuses = DecodeWin32TrustStatus(elemErr, _policy.VerificationFlags);
                        _elements.Add(new X509ChainElement(elemCert, elemStatuses, string.Empty));
                    }
                    return _status.Length == 0;
                }
            }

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
            if (_safeHandle != null && !_safeHandle.IsInvalid && !ReferenceEquals(_safeHandle, SafeX509ChainHandle.InvalidHandle))
            {
                _safeHandle.Dispose();
                _safeHandle = SafeX509ChainHandle.InvalidHandle;
            }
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
        private long _nativeStoreHandle;
        private bool _isOpen;

        public X509Store() : this(StoreName.My, StoreLocation.CurrentUser) { }
        public X509Store(string storeName) : this(storeName, StoreLocation.CurrentUser) { }
        public X509Store(StoreName storeName) : this(storeName, StoreLocation.CurrentUser) { }
        public X509Store(StoreLocation storeLocation) : this(StoreName.My, storeLocation) { }
        public X509Store(StoreName storeName, StoreLocation storeLocation)
        {
            Name = MapStoreName(storeName);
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
        public X509Store(IntPtr storeHandle)
        {
            if (storeHandle == IntPtr.Zero) throw new ArgumentNullException("storeHandle");
            _nativeStoreHandle = storeHandle.ToInt64();
            _isOpen = true;
            RefreshFromNativeStore();
        }

        private static string MapStoreName(StoreName storeName) => storeName switch
        {
            StoreName.AddressBook => "AddressBook",
            StoreName.AuthRoot => "AuthRoot",
            StoreName.CertificateAuthority => "CA",
            StoreName.Disallowed => "Disallowed",
            StoreName.My => "My",
            StoreName.Root => "Root",
            StoreName.TrustedPeople => "TrustedPeople",
            StoreName.TrustedPublisher => "TrustedPublisher",
            _ => storeName.ToString()
        };

        public IntPtr StoreHandle => new IntPtr(_nativeStoreHandle);
        public StoreLocation Location { get; }
        public string Name { get; }
        public bool IsOpen => _isOpen;
        public X509Certificate2Collection Certificates => _certificates;

        private void RefreshFromNativeStore()
        {
            _certificates.Clear();
            if (_nativeStoreHandle == 0) return;
            long cur = 0;
            while ((cur = X509Win32Native.illvm_x509_store_enum_next(_nativeStoreHandle, cur)) != 0)
            {
                byte[] der = X509Win32Native.illvm_x509_cert_get_raw_der(cur);
                if (der != null && der.Length > 0)
                    _certificates.Add(new X509Certificate2(der));
            }
        }

        public void Open(OpenFlags flags)
        {
            Close();
            if (!string.IsNullOrEmpty(Name))
            {
                _nativeStoreHandle = X509Win32Native.illvm_x509_store_open(Name, (int)Location, (int)flags);
                if (_nativeStoreHandle == 0)
                    throw new CryptographicException("Failed to open Windows X.509 certificate store '" + Name + "'.");
                _isOpen = true;
                RefreshFromNativeStore();
            }
            else
            {
                _isOpen = true;
            }
        }

        public void Close()
        {
            if (_nativeStoreHandle != 0)
            {
                X509Win32Native.illvm_x509_store_close(_nativeStoreHandle);
                _nativeStoreHandle = 0;
            }
            _certificates.Clear();
            _isOpen = false;
        }

        public void Add(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            if (_nativeStoreHandle != 0 && certificate.RawData != null && certificate.RawData.Length > 0)
            {
                if (X509Win32Native.illvm_x509_store_add(_nativeStoreHandle, certificate.RawData) == 0)
                    throw new CryptographicException("Failed to add certificate to Windows X.509 store.");
            }
            _certificates.Add(certificate);
        }

        public void AddRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            for (int i = 0; i < certificates.Count; i++) Add(certificates[i]);
        }

        public void Remove(X509Certificate2 certificate)
        {
            if (certificate == null) throw new ArgumentNullException("certificate");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            if (_nativeStoreHandle != 0 && certificate.RawData != null && certificate.RawData.Length > 0)
                X509Win32Native.illvm_x509_store_remove(_nativeStoreHandle, certificate.RawData);
            _certificates.Remove(certificate);
        }

        public void RemoveRange(X509Certificate2Collection certificates)
        {
            if (certificates == null) throw new ArgumentNullException("certificates");
            if (!_isOpen) throw new CryptographicException("Store is not open.");
            for (int i = 0; i < certificates.Count; i++) Remove(certificates[i]);
        }

        public void Dispose() => Close();
    }
}
