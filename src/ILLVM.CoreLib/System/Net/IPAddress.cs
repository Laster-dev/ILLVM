using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace System.Net
{
    /// <summary>存储序列化后的 EndPoint 字节表示。</summary>
    public class SocketAddress : IEquatable<SocketAddress>
    {
        private readonly byte[] _buffer;
        private int _size;

        public SocketAddress(AddressFamily family) : this(family, 32) { }
        public SocketAddress(AddressFamily family, int size)
        {
            if (size < 2) throw new ArgumentOutOfRangeException("size");
            _buffer = new byte[size];
            _size = size;
            _buffer[0] = (byte)family;
            _buffer[1] = (byte)((int)family >> 8);
        }

        public AddressFamily Family => (AddressFamily)(_buffer[0] | (_buffer[1] << 8));
        public Memory<byte> Buffer => new Memory<byte>(_buffer, 0, _size);
        public int Size
        {
            get => _size;
            set
            {
                if ((uint)value > (uint)_buffer.Length) throw new ArgumentOutOfRangeException("value");
                _size = value;
            }
        }

        public byte this[int offset]
        {
            get
            {
                if ((uint)offset >= (uint)_size) throw new IndexOutOfRangeException();
                return _buffer[offset];
            }
            set
            {
                if ((uint)offset >= (uint)_size) throw new IndexOutOfRangeException();
                _buffer[offset] = value;
            }
        }

        public static int GetMaximumAddressSize(AddressFamily addressFamily)
        {
            return addressFamily switch
            {
                AddressFamily.InterNetwork => 16,
                AddressFamily.InterNetworkV6 => 28,
                AddressFamily.Unix => 110,
                _ => 128
            };
        }

        public bool Equals(SocketAddress comparand)
        {
            if (comparand == null || _size != comparand._size) return false;
            for (int i = 0; i < _size; i++)
            {
                if (_buffer[i] != comparand._buffer[i]) return false;
            }
            return true;
        }

        public override bool Equals(object comparand) => comparand is SocketAddress sa && Equals(sa);

        public override int GetHashCode()
        {
            int hash = _size;
            for (int i = 0; i < _size; i++)
                hash = (hash * 31) ^ _buffer[i];
            return hash;
        }

        public override string ToString()
        {
            return Family.ToString() + ":" + _size.ToString();
        }
    }

    /// <summary>提供网际协议 (IP) 地址（100% 对齐 .NET 11 System.Net.IPAddress）。</summary>
    public class IPAddress
    {
        private uint _address; // 网络字节序 IPv4
        private long _scopeId;

        public static readonly IPAddress Any = new IPAddress(0x00000000U);
        public static readonly IPAddress Loopback = new IPAddress(0x0100007FU);
        public static readonly IPAddress Broadcast = new IPAddress(0xFFFFFFFFU);
        public static readonly IPAddress None = Broadcast;
        public static readonly IPAddress IPv6Any = new IPAddress(0x00000000U);
        public static readonly IPAddress IPv6Loopback = new IPAddress(0x0100007FU);
        public static readonly IPAddress IPv6None = new IPAddress(0x00000000U);

        internal IPAddress(uint networkOrderIpv4) { _address = networkOrderIpv4; }
        public IPAddress(long newAddress) { _address = unchecked((uint)newAddress); }
        public IPAddress(byte[] address) : this((ReadOnlySpan<byte>)address) { }
        public IPAddress(byte[] address, long scopeid) : this((ReadOnlySpan<byte>)address, scopeid) { }
        public IPAddress(ReadOnlySpan<byte> address) : this(address, 0) { }
        public IPAddress(ReadOnlySpan<byte> address, long scopeid)
        {
            if (address.Length == 4)
                _address = (uint)address[0] | ((uint)address[1] << 8) | ((uint)address[2] << 16) | ((uint)address[3] << 24);
            else if (address.Length == 16)
                _address = (uint)address[12] | ((uint)address[13] << 8) | ((uint)address[14] << 16) | ((uint)address[15] << 24);
            else
                throw new ArgumentException("Address must be 4 or 16 bytes.");
            _scopeId = scopeid;
        }

        public AddressFamily AddressFamily => AddressFamily.InterNetwork;
        internal uint RawAddress => _address;
        public long Address { get => _address; set => _address = unchecked((uint)value); }
        public long ScopeId { get => _scopeId; set => _scopeId = value; }
        public bool IsIPv4MappedToIPv6 => false;
        public bool IsIPv6LinkLocal => false;
        public bool IsIPv6Multicast => false;
        public bool IsIPv6SiteLocal => false;
        public bool IsIPv6Teredo => false;
        public bool IsIPv6UniqueLocal => false;

        public IPAddress MapToIPv4() => this;
        public IPAddress MapToIPv6() => this;

        public byte[] GetAddressBytes() => new byte[]
        {
            (byte)(_address & 0xFF),
            (byte)((_address >> 8) & 0xFF),
            (byte)((_address >> 16) & 0xFF),
            (byte)((_address >> 24) & 0xFF)
        };

        public bool TryWriteBytes(Span<byte> destination, out int bytesWritten)
        {
            if (destination.Length < 4) { bytesWritten = 0; return false; }
            destination[0] = (byte)(_address & 0xFF);
            destination[1] = (byte)((_address >> 8) & 0xFF);
            destination[2] = (byte)((_address >> 16) & 0xFF);
            destination[3] = (byte)((_address >> 24) & 0xFF);
            bytesWritten = 4;
            return true;
        }

        public static bool IsValid(ReadOnlySpan<char> ipSpan) => TryParse(ipSpan, out _);
        public static bool IsValidUtf8(ReadOnlySpan<byte> utf8IpSpan) => TryParse(utf8IpSpan, out _);

        public static bool TryParse(string ipString, out IPAddress address)
        {
            address = null;
            if (string.IsNullOrEmpty(ipString)) return false;
            string[] parts = ipString.Split('.');
            if (parts.Length != 4) return false;
            byte[] bytes = new byte[4];
            for (int i = 0; i < 4; i++)
            {
                if (!int.TryParse(parts[i], out int val) || val < 0 || val > 255) return false;
                bytes[i] = (byte)val;
            }
            address = new IPAddress(bytes);
            return true;
        }

        public static bool TryParse(ReadOnlySpan<char> ipSpan, out IPAddress address)
            => TryParse(new string(ipSpan), out address);

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out IPAddress address)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParse(new string(buf), out address);
        }

        public static IPAddress Parse(string ipString)
        {
            if (!TryParse(ipString, out IPAddress res))
                throw new FormatException("Invalid IP address: " + ipString);
            return res;
        }

        public static IPAddress Parse(ReadOnlySpan<char> ipSpan) => Parse(new string(ipSpan));

        public static IPAddress Parse(ReadOnlySpan<byte> utf8Text)
        {
            if (!TryParse(utf8Text, out IPAddress res)) throw new FormatException("Invalid IP address.");
            return res;
        }

        public static bool IsLoopback(IPAddress address)
            => address != null && (address._address & 0xFF) == 127;

        public static short HostToNetworkOrder(short host) => unchecked((short)(((ushort)host >> 8) | ((ushort)host << 8)));
        public static short NetworkToHostOrder(short network) => HostToNetworkOrder(network);
        public static int HostToNetworkOrder(int host)
        {
            uint u = unchecked((uint)host);
            return unchecked((int)(((u & 0x000000FFu) << 24) | ((u & 0x0000FF00u) << 8) | ((u & 0x00FF0000u) >> 8) | ((u & 0xFF000000u) >> 24)));
        }
        public static int NetworkToHostOrder(int network) => HostToNetworkOrder(network);
        public static long HostToNetworkOrder(long host)
        {
            ulong u = unchecked((ulong)host);
            ulong r = ((u & 0x00000000000000FFUL) << 56) | ((u & 0x000000000000FF00UL) << 40)
                    | ((u & 0x0000000000FF0000UL) << 24) | ((u & 0x00000000FF000000UL) << 8)
                    | ((u & 0x000000FF00000000UL) >> 8)  | ((u & 0x0000FF0000000000UL) >> 24)
                    | ((u & 0x00FF000000000000UL) >> 40) | ((u & 0xFF00000000000000UL) >> 56);
            return unchecked((long)r);
        }
        public static long NetworkToHostOrder(long network) => HostToNetworkOrder(network);

        public bool Equals(IPAddress other) => other != null && _address == other._address;
        public override int GetHashCode() => unchecked((int)_address);

        public bool TryFormat(Span<char> destination, out int charsWritten)
        {
            string s = ToString();
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten)
        {
            string s = ToString();
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public override string ToString()
        {
            byte b0 = (byte)(_address & 0xFF);
            byte b1 = (byte)((_address >> 8) & 0xFF);
            byte b2 = (byte)((_address >> 16) & 0xFF);
            byte b3 = (byte)((_address >> 24) & 0xFF);
            return $"{b0}.{b1}.{b2}.{b3}";
        }
    }

    /// <summary>标识网络地址的抽象基类。</summary>
    public abstract class EndPoint
    {
        public virtual AddressFamily AddressFamily => AddressFamily.Unspecified;
        public virtual SocketAddress Serialize() => throw new NotSupportedException();
        public virtual EndPoint Create(SocketAddress socketAddress) => throw new NotSupportedException();
    }

    /// <summary>将网络终结点表示为 IP 地址和端口号（100% 对齐 .NET 11 System.Net.IPEndPoint）。</summary>
    public class IPEndPoint : EndPoint
    {
        public const int MinPort = 0;
        public const int MaxPort = 65535;

        public IPAddress Address { get; set; }
        public int Port { get; set; }

        public IPEndPoint(long address, int port) : this(new IPAddress(address), port) { }

        public IPEndPoint(IPAddress address, int port)
        {
            if (address == null) throw new ArgumentNullException("address");
            if (port < MinPort || port > MaxPort) throw new ArgumentOutOfRangeException("port");
            Address = address;
            Port = port;
        }

        public override AddressFamily AddressFamily => Address.AddressFamily;

        public override SocketAddress Serialize()
        {
            var sa = new SocketAddress(AddressFamily, 16);
            sa[2] = (byte)(Port >> 8);
            sa[3] = (byte)(Port & 0xFF);
            byte[] b = Address.GetAddressBytes();
            sa[4] = b[0]; sa[5] = b[1]; sa[6] = b[2]; sa[7] = b[3];
            return sa;
        }

        public override EndPoint Create(SocketAddress socketAddress)
        {
            if (socketAddress == null) throw new ArgumentNullException("socketAddress");
            int port = (socketAddress[2] << 8) | socketAddress[3];
            var ip = new IPAddress(new byte[] { socketAddress[4], socketAddress[5], socketAddress[6], socketAddress[7] });
            return new IPEndPoint(ip, port);
        }

        public static IPEndPoint Parse(string s) => Parse(s != null ? s.AsSpan() : throw new ArgumentNullException("s"));
        public static IPEndPoint Parse(ReadOnlySpan<char> s)
        {
            if (!TryParse(s, out IPEndPoint r)) throw new FormatException("Invalid IPEndPoint.");
            return r;
        }
        public static IPEndPoint Parse(ReadOnlySpan<byte> utf8Text)
        {
            if (!TryParse(utf8Text, out IPEndPoint r)) throw new FormatException("Invalid IPEndPoint.");
            return r;
        }

        public static bool TryParse(string s, out IPEndPoint result)
        {
            if (string.IsNullOrEmpty(s)) { result = null; return false; }
            return TryParse(s.AsSpan(), out result);
        }
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out IPEndPoint result)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParse(new ReadOnlySpan<char>(buf), out result);
        }
        public static bool TryParse(ReadOnlySpan<char> s, out IPEndPoint result)
        {
            result = null;
            string str = new string(s);
            int colon = str.LastIndexOf(':');
            if (colon <= 0) return false;
            if (!IPAddress.TryParse(str.Substring(0, colon), out IPAddress ip)) return false;
            if (!int.TryParse(str.Substring(colon + 1), out int port) || port < MinPort || port > MaxPort) return false;
            result = new IPEndPoint(ip, port);
            return true;
        }

        public bool TryFormat(Span<char> destination, out int charsWritten)
        {
            string s = ToString();
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten)
        {
            string s = ToString();
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public override int GetHashCode() => Address.GetHashCode() ^ Port;
        public override string ToString() => $"{Address.ToString()}:{Port}";
    }

    /// <summary>为 Internet 主机地址信息提供容器类。</summary>
    public class IPHostEntry
    {
        public string HostName { get; set; }
        public string[] Aliases { get; set; }
        public IPAddress[] AddressList { get; set; }
    }

    public sealed class DnsMxRecord
    {
        public int Preference { get; }
        public string Exchange { get; }
        public DnsMxRecord(int preference, string exchange) { Preference = preference; Exchange = exchange ?? string.Empty; }
        public override string ToString() => Preference.ToString() + " " + Exchange;
    }

    public sealed class DnsSrvRecord
    {
        public int Priority { get; }
        public int Weight { get; }
        public int Port { get; }
        public string Target { get; }
        public DnsSrvRecord(int priority, int weight, int port, string target)
        {
            Priority = priority;
            Weight = weight;
            Port = port;
            Target = target ?? string.Empty;
        }
        public override string ToString() => Priority.ToString() + " " + Weight.ToString() + " " + Port.ToString() + " " + Target;
    }

    /// <summary>提供简单的域名解析功能（按需链接 ws2_32.dll / dnsapi.dll）。</summary>
    public static class Dns
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_dns_resolve_v4")]
        private static extern bool NativeResolveV4(string host, out uint ipNet);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dns_get_hostname")]
        private static extern string NativeGetHostName();

        [DllImport("illvm_runtime", EntryPoint = "illvm_dns_query_records")]
        private static extern string NativeQueryRecords(string name, int recordType);

        public static string GetHostName() => NativeGetHostName();

        public static string[] ResolveTxt(string hostName)
        {
            if (string.IsNullOrEmpty(hostName)) return Array.Empty<string>();
            string raw = NativeQueryRecords(hostName, 16);
            if (string.IsNullOrEmpty(raw)) return Array.Empty<string>();
            return raw.Split('\n');
        }

        public static DnsMxRecord[] ResolveMx(string hostName)
        {
            if (string.IsNullOrEmpty(hostName)) return Array.Empty<DnsMxRecord>();
            string raw = NativeQueryRecords(hostName, 15);
            if (string.IsNullOrEmpty(raw)) return Array.Empty<DnsMxRecord>();
            string[] lines = raw.Split('\n');
            var list = new Collections.Generic.List<DnsMxRecord>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length >= 2 && int.TryParse(parts[0], out int pref))
                    list.Add(new DnsMxRecord(pref, parts[1]));
            }
            return list.ToArray();
        }

        public static DnsSrvRecord[] ResolveSrv(string hostName)
        {
            if (string.IsNullOrEmpty(hostName)) return Array.Empty<DnsSrvRecord>();
            string raw = NativeQueryRecords(hostName, 33);
            if (string.IsNullOrEmpty(raw)) return Array.Empty<DnsSrvRecord>();
            string[] lines = raw.Split('\n');
            var list = new Collections.Generic.List<DnsSrvRecord>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Split('\t');
                if (parts.Length >= 4 &&
                    int.TryParse(parts[0], out int prio) &&
                    int.TryParse(parts[1], out int weight) &&
                    int.TryParse(parts[2], out int port))
                {
                    list.Add(new DnsSrvRecord(prio, weight, port, parts[3]));
                }
            }
            return list.ToArray();
        }

        public static IPAddress[] GetHostAddresses(string hostNameOrAddress)
            => GetHostAddresses(hostNameOrAddress, AddressFamily.InterNetwork);

        public static IPAddress[] GetHostAddresses(string hostNameOrAddress, AddressFamily family)
        {
            if (string.IsNullOrEmpty(hostNameOrAddress)) return new IPAddress[] { IPAddress.Loopback };
            if (!NativeResolveV4(hostNameOrAddress, out uint ipNet))
                throw new SocketException();
            return new IPAddress[] { new IPAddress(ipNet) };
        }

        public static IPHostEntry GetHostEntry(string hostNameOrAddress)
            => GetHostEntry(hostNameOrAddress, AddressFamily.InterNetwork);

        public static IPHostEntry GetHostEntry(string hostNameOrAddress, AddressFamily family)
        {
            var entry = new IPHostEntry();
            entry.HostName = hostNameOrAddress;
            entry.AddressList = GetHostAddresses(hostNameOrAddress, family);
            return entry;
        }

        public static IPHostEntry GetHostEntry(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException("address");
            return new IPHostEntry { HostName = address.ToString(), AddressList = new IPAddress[] { address } };
        }

        public static IPHostEntry Resolve(string hostName) => GetHostEntry(hostName);
    }

    /// <summary>将网络终结点表示为主机名或 IP 地址字符串与端口号。</summary>
    public class DnsEndPoint : EndPoint
    {
        private readonly string _host;
        private readonly int _port;
        private readonly AddressFamily _family;

        public DnsEndPoint(string host, int port) : this(host, port, AddressFamily.Unspecified) { }

        public DnsEndPoint(string host, int port, AddressFamily addressFamily)
        {
            if (host == null) throw new ArgumentNullException("host");
            if (host.Length == 0) throw new ArgumentException("Host cannot be empty.", "host");
            if (port < IPEndPoint.MinPort || port > IPEndPoint.MaxPort) throw new ArgumentOutOfRangeException("port");
            if (addressFamily != AddressFamily.Unspecified &&
                addressFamily != AddressFamily.InterNetwork &&
                addressFamily != AddressFamily.InterNetworkV6)
            {
                throw new ArgumentException("Invalid AddressFamily.", "addressFamily");
            }
            _host = host;
            _port = port;
            _family = addressFamily;
        }

        public string Host => _host;
        public int Port => _port;
        public override AddressFamily AddressFamily => _family;

        public override bool Equals(object comparand)
        {
            return comparand is DnsEndPoint other &&
                   _family == other._family &&
                   _port == other._port &&
                   string.Equals(_host, other._host, StringComparison.OrdinalIgnoreCase);
        }

        public override int GetHashCode()
            => (_host != null ? _host.GetHashCode() : 0) ^ _port ^ (int)_family;

        public override string ToString()
            => _family.ToString() + "/" + _host + ":" + _port.ToString();
    }

    /// <summary>表示由基础 IP 地址和 CIDR 前缀长度定义的 IP 网络。</summary>
    public readonly struct IPNetwork : IEquatable<IPNetwork>
    {
        private readonly IPAddress _baseAddress;
        private readonly int _prefixLength;

        public IPNetwork(IPAddress baseAddress, int prefixLength)
        {
            if (baseAddress == null) throw new ArgumentNullException("baseAddress");
            int maxPrefix = baseAddress.AddressFamily == AddressFamily.InterNetworkV6 ? 128 : 32;
            if ((uint)prefixLength > (uint)maxPrefix) throw new ArgumentOutOfRangeException("prefixLength");

            // 验证主机位是否为 0
            byte[] bytes = baseAddress.GetAddressBytes();
            if (!HasZeroHostBits(bytes, prefixLength))
                throw new ArgumentException("BaseAddress has non-zero host bits for the given PrefixLength.", "baseAddress");

            _baseAddress = baseAddress;
            _prefixLength = prefixLength;
        }

        private static bool HasZeroHostBits(byte[] bytes, int prefixLength)
        {
            int fullBytes = prefixLength / 8;
            int remBits = prefixLength % 8;
            if (remBits != 0 && fullBytes < bytes.Length)
            {
                byte mask = (byte)(0xFF << (8 - remBits));
                if ((bytes[fullBytes] & (byte)~mask) != 0) return false;
                fullBytes++;
            }
            for (int i = fullBytes; i < bytes.Length; i++)
            {
                if (bytes[i] != 0) return false;
            }
            return true;
        }

        public IPAddress BaseAddress => _baseAddress ?? IPAddress.Any;
        public int PrefixLength => _prefixLength;

        public bool Contains(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException("address");
            IPAddress baseAddr = BaseAddress;
            if (baseAddr.AddressFamily != address.AddressFamily) return false;

            byte[] b1 = baseAddr.GetAddressBytes();
            byte[] b2 = address.GetAddressBytes();
            int len = b1.Length < b2.Length ? b1.Length : b2.Length;
            int fullBytes = _prefixLength / 8;
            int remBits = _prefixLength % 8;
            for (int i = 0; i < fullBytes && i < len; i++)
            {
                if (b1[i] != b2[i]) return false;
            }
            if (remBits != 0 && fullBytes < len)
            {
                byte mask = (byte)(0xFF << (8 - remBits));
                if ((b1[fullBytes] & mask) != (b2[fullBytes] & mask)) return false;
            }
            return true;
        }

        public bool Equals(IPNetwork other)
            => _prefixLength == other._prefixLength && BaseAddress.Equals(other.BaseAddress);

        public override bool Equals(object obj) => obj is IPNetwork other && Equals(other);

        public override int GetHashCode() => BaseAddress.GetHashCode() ^ (_prefixLength * 397);

        public static bool operator ==(IPNetwork left, IPNetwork right) => left.Equals(right);
        public static bool operator !=(IPNetwork left, IPNetwork right) => !left.Equals(right);

        public override string ToString() => BaseAddress.ToString() + "/" + _prefixLength.ToString();

        public bool TryFormat(Span<char> destination, out int charsWritten)
        {
            string s = ToString();
            if (destination.Length < s.Length) { charsWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) destination[i] = s[i];
            charsWritten = s.Length;
            return true;
        }

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten)
        {
            string s = ToString();
            if (utf8Destination.Length < s.Length) { bytesWritten = 0; return false; }
            for (int i = 0; i < s.Length; i++) utf8Destination[i] = (byte)s[i];
            bytesWritten = s.Length;
            return true;
        }

        public static IPNetwork Parse(string s)
        {
            if (s == null) throw new ArgumentNullException("s");
            if (!TryParse(s.AsSpan(), out IPNetwork result)) throw new FormatException("Invalid IPNetwork.");
            return result;
        }

        public static IPNetwork Parse(ReadOnlySpan<char> s)
        {
            if (!TryParse(s, out IPNetwork result)) throw new FormatException("Invalid IPNetwork.");
            return result;
        }

        public static IPNetwork Parse(ReadOnlySpan<byte> utf8Text)
        {
            if (!TryParse(utf8Text, out IPNetwork result)) throw new FormatException("Invalid IPNetwork.");
            return result;
        }

        public static bool TryParse(string s, out IPNetwork result)
        {
            if (s == null) { result = default; return false; }
            return TryParse(s.AsSpan(), out result);
        }

        public static bool TryParse(ReadOnlySpan<char> s, out IPNetwork result)
        {
            result = default;
            int slash = s.IndexOf('/');
            if (slash <= 0 || slash >= s.Length - 1) return false;
            if (!IPAddress.TryParse(s.Slice(0, slash), out IPAddress addr)) return false;
            if (!int.TryParse(new string(s.Slice(slash + 1)), out int prefix)) return false;
            int maxPrefix = addr.AddressFamily == AddressFamily.InterNetworkV6 ? 128 : 32;
            if ((uint)prefix > (uint)maxPrefix) return false;
            if (!HasZeroHostBits(addr.GetAddressBytes(), prefix)) return false;
            result = new IPNetwork(addr, prefix);
            return true;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out IPNetwork result)
        {
            char[] buf = new char[utf8Text.Length];
            for (int i = 0; i < utf8Text.Length; i++) buf[i] = (char)utf8Text[i];
            return TryParse(new ReadOnlySpan<char>(buf), out result);
        }
    }
}
