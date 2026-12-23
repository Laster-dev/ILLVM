using System.Collections.Generic;
using System.Text;

namespace System.Security.Cryptography.X509Certificates
{
    public sealed class X500RelativeDistinguishedName
    {
        private readonly byte[] _rawData;
        private readonly Oid _oid;
        private readonly string _value;
        private readonly bool _hasMultiple;

        internal X500RelativeDistinguishedName(byte[] rawData, Oid oid, string value, bool hasMultiple)
        {
            _rawData = rawData ?? Array.Empty<byte>();
            _oid = oid;
            _value = value;
            _hasMultiple = hasMultiple;
        }

        public ReadOnlyMemory<byte> RawData => new ReadOnlyMemory<byte>(_rawData);
        public bool HasMultipleElements => _hasMultiple;

        public Oid GetSingleElementType()
        {
            if (_hasMultiple) throw new InvalidOperationException("RDN has multiple elements.");
            return _oid;
        }

        public string GetSingleElementValue()
        {
            if (_hasMultiple) throw new InvalidOperationException("RDN has multiple elements.");
            return _value;
        }
    }

    public sealed partial class X500DistinguishedNameBuilder
    {
        private readonly List<byte[]> _rdns = new List<byte[]>();

        public X500DistinguishedNameBuilder() { }

        public void Add(Oid oid, string value)
        {
            if (oid == null) throw new ArgumentNullException("oid");
            if (value == null) throw new ArgumentNullException("value");
            byte[] oidBytes = Asn1Helper.EncodeOid(oid.Value);
            byte[] valBytes = Asn1Helper.EncodeTlv(Asn1Helper.TagUtf8String, Encoding.UTF8.GetBytes(value));
            byte[] atv = Asn1Helper.EncodeSequence(oidBytes, valBytes);
            _rdns.Add(Asn1Helper.EncodeSet(atv));
        }

        public void Add(string oidValue, string value)
        {
            if (oidValue == null) throw new ArgumentNullException("oidValue");
            Add(new Oid(oidValue), value);
        }

        public void AddCommonName(string commonName) => Add("2.5.4.3", commonName);
        public void AddCountryOrRegion(string countryOrRegion) => Add("2.5.4.6", countryOrRegion);
        public void AddLocalityName(string localityName) => Add("2.5.4.7", localityName);
        public void AddStateOrProvinceName(string stateOrProvinceName) => Add("2.5.4.8", stateOrProvinceName);
        public void AddOrganizationName(string organizationName) => Add("2.5.4.10", organizationName);
        public void AddOrganizationalUnitName(string organizationalUnitName) => Add("2.5.4.11", organizationalUnitName);
        public void AddDomainComponent(string domainComponent) => Add("0.9.2342.19200300.100.1.25", domainComponent);
        public void AddEmailAddress(string emailAddress) => Add("1.2.840.113549.1.9.1", emailAddress);

        public X500DistinguishedName Build()
            => new X500DistinguishedName(Asn1Helper.EncodeSequence(_rdns));
    }
}
