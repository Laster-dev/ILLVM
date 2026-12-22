using System.Text;

namespace System.Net.Security
{
    public readonly struct SslApplicationProtocol : IEquatable<SslApplicationProtocol>
    {
        private readonly byte[] _readOnlyProtocol;

        public static readonly SslApplicationProtocol Http11 = new SslApplicationProtocol(Encoding.ASCII.GetBytes("http/1.1"), copy: false);
        public static readonly SslApplicationProtocol Http2 = new SslApplicationProtocol(Encoding.ASCII.GetBytes("h2"), copy: false);
        public static readonly SslApplicationProtocol Http3 = new SslApplicationProtocol(Encoding.ASCII.GetBytes("h3"), copy: false);

        private SslApplicationProtocol(byte[] protocol, bool copy)
        {
            _ = copy;
            _readOnlyProtocol = protocol;
        }

        public SslApplicationProtocol(byte[] protocol)
        {
            if (protocol == null) throw new ArgumentNullException(nameof(protocol));
            if (protocol.Length == 0 || protocol.Length > 255)
                throw new ArgumentException("Application protocol must be between 1 and 255 bytes.", nameof(protocol));
            byte[] copy = new byte[protocol.Length];
            for (int i = 0; i < protocol.Length; i++) copy[i] = protocol[i];
            _readOnlyProtocol = copy;
        }

        public SslApplicationProtocol(string protocol)
        {
            if (protocol == null) throw new ArgumentNullException(nameof(protocol));
            byte[] bytes = Encoding.UTF8.GetBytes(protocol);
            if (bytes.Length == 0 || bytes.Length > 255)
                throw new ArgumentException("Application protocol must be between 1 and 255 bytes.", nameof(protocol));
            _readOnlyProtocol = bytes;
        }

        public ReadOnlyMemory<byte> Protocol =>
            _readOnlyProtocol == null ? ReadOnlyMemory<byte>.Empty : new ReadOnlyMemory<byte>(_readOnlyProtocol);

        public bool Equals(SslApplicationProtocol other)
        {
            byte[] a = _readOnlyProtocol;
            byte[] b = other._readOnlyProtocol;
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        public override bool Equals(object obj) => obj is SslApplicationProtocol other && Equals(other);

        public override int GetHashCode()
        {
            byte[] a = _readOnlyProtocol;
            if (a == null || a.Length == 0) return 0;
            int hash = 17;
            for (int i = 0; i < a.Length; i++)
            {
                hash = hash * 31 + a[i];
            }
            return hash;
        }

        public static bool operator ==(SslApplicationProtocol left, SslApplicationProtocol right) => left.Equals(right);
        public static bool operator !=(SslApplicationProtocol left, SslApplicationProtocol right) => !left.Equals(right);

        public override string ToString()
        {
            if (_readOnlyProtocol == null || _readOnlyProtocol.Length == 0) return string.Empty;
            return Encoding.UTF8.GetString(_readOnlyProtocol, 0, _readOnlyProtocol.Length);
        }
    }
}
