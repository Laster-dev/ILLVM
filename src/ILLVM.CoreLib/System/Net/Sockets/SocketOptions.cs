using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace System.Net.Sockets
{
    public struct IPPacketInformation : IEquatable<IPPacketInformation>
    {
        private readonly IPAddress _address;
        private readonly int _networkInterface;

        internal IPPacketInformation(IPAddress address, int networkInterface)
        {
            _address = address;
            _networkInterface = networkInterface;
        }

        public IPAddress Address => _address;
        public int Interface => _networkInterface;

        public bool Equals(IPPacketInformation comparand)
            => _networkInterface == comparand._networkInterface && Equals(_address, comparand._address);

        public override bool Equals(object comparand)
            => comparand is IPPacketInformation other && Equals(other);

        public override int GetHashCode()
            => (_address != null ? _address.GetHashCode() : 0) ^ (_networkInterface * 397);

        public static bool operator ==(IPPacketInformation packetInformation1, IPPacketInformation packetInformation2)
            => packetInformation1.Equals(packetInformation2);

        public static bool operator !=(IPPacketInformation packetInformation1, IPPacketInformation packetInformation2)
            => !packetInformation1.Equals(packetInformation2);
    }

    public class IPv6MulticastOption
    {
        private IPAddress _group;
        private long _interface;

        public IPv6MulticastOption(IPAddress group)
        {
            if (group == null) throw new ArgumentNullException("group");
            _group = group;
            _interface = 0;
        }

        public IPv6MulticastOption(IPAddress group, long ifindex)
        {
            if (group == null) throw new ArgumentNullException("group");
            if (ifindex < 0 || ifindex > 0xFFFFFFFFL) throw new ArgumentOutOfRangeException("ifindex");
            _group = group;
            _interface = ifindex;
        }

        public IPAddress Group
        {
            get => _group;
            set => _group = value ?? throw new ArgumentNullException("value");
        }

        public long InterfaceIndex
        {
            get => _interface;
            set
            {
                if (value < 0 || value > 0xFFFFFFFFL) throw new ArgumentOutOfRangeException("value");
                _interface = value;
            }
        }
    }

    public class MulticastOption
    {
        private IPAddress _group;
        private IPAddress _localAddress;
        private int _ifIndex;

        public MulticastOption(IPAddress group) : this(group, IPAddress.Any) { }

        public MulticastOption(IPAddress group, IPAddress mcint)
        {
            _group = group ?? throw new ArgumentNullException("group");
            _localAddress = mcint ?? throw new ArgumentNullException("mcint");
            _ifIndex = 0;
        }

        public MulticastOption(IPAddress group, int interfaceIndex)
        {
            _group = group ?? throw new ArgumentNullException("group");
            if (interfaceIndex < 0 || interfaceIndex > 0x00FFFFFF) throw new ArgumentOutOfRangeException("interfaceIndex");
            _ifIndex = interfaceIndex;
            _localAddress = null;
        }

        public IPAddress Group
        {
            get => _group;
            set => _group = value ?? throw new ArgumentNullException("value");
        }

        public IPAddress LocalAddress
        {
            get => _localAddress;
            set
            {
                _ifIndex = 0;
                _localAddress = value;
            }
        }

        public int InterfaceIndex
        {
            get => _ifIndex;
            set
            {
                if (value < 0 || value > 0x00FFFFFF) throw new ArgumentOutOfRangeException("value");
                _localAddress = null;
                _ifIndex = value;
            }
        }
    }

    public class SafeSocketHandle : IDisposable
    {
        private IntPtr _handle;
        private readonly bool _ownsHandle;
        private bool _closed;

        public SafeSocketHandle()
        {
            _handle = (nint)(-1);
            _ownsHandle = true;
        }

        public SafeSocketHandle(IntPtr preexistingHandle, bool ownsHandle)
        {
            _handle = preexistingHandle;
            _ownsHandle = ownsHandle;
        }

        public bool IsInvalid => (nint)_handle == (nint)0 || (nint)_handle == (nint)(-1);
        public bool IsClosed => _closed;

        public IntPtr DangerousGetHandle() => _handle;

        public void Close() => Dispose();

        public void Dispose()
        {
            if (!_closed)
            {
                _closed = true;
                if (_ownsHandle && !IsInvalid)
                {
                    RuntimeHelpers.TcpClose((long)_handle);
                    _handle = (nint)(-1);
                }
            }
        }
    }

    public class SendPacketsElement
    {
        public FileStream FileStream { get; }
        public string FilePath { get; }
        public byte[] Buffer { get; }
        public ReadOnlyMemory<byte>? MemoryBuffer { get; }
        public long OffsetLong { get; }
        public int Offset => checked((int)OffsetLong);
        public int Count { get; }
        public bool EndOfPacket { get; }

        public SendPacketsElement(string filepath) : this(filepath, 0L, 0, false) { }
        public SendPacketsElement(string filepath, int offset, int count) : this(filepath, (long)offset, count, false) { }
        public SendPacketsElement(string filepath, int offset, int count, bool endOfPacket) : this(filepath, (long)offset, count, endOfPacket) { }
        public SendPacketsElement(string filepath, long offset, int count) : this(filepath, offset, count, false) { }
        public SendPacketsElement(string filepath, long offset, int count, bool endOfPacket)
        {
            if (filepath == null) throw new ArgumentNullException("filepath");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            FilePath = filepath;
            OffsetLong = offset;
            Count = count;
            EndOfPacket = endOfPacket;
        }

        public SendPacketsElement(FileStream fileStream) : this(fileStream, 0L, 0, false) { }
        public SendPacketsElement(FileStream fileStream, long offset, int count) : this(fileStream, offset, count, false) { }
        public SendPacketsElement(FileStream fileStream, long offset, int count, bool endOfPacket)
        {
            if (fileStream == null) throw new ArgumentNullException("fileStream");
            if (offset < 0) throw new ArgumentOutOfRangeException("offset");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            FileStream = fileStream;
            OffsetLong = offset;
            Count = count;
            EndOfPacket = endOfPacket;
        }

        public SendPacketsElement(byte[] buffer) : this(buffer, 0, buffer != null ? buffer.Length : 0, false) { }
        public SendPacketsElement(byte[] buffer, int offset, int count) : this(buffer, offset, count, false) { }
        public SendPacketsElement(byte[] buffer, int offset, int count, bool endOfPacket)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || count > buffer.Length - offset) throw new ArgumentOutOfRangeException("count");
            Buffer = buffer;
            OffsetLong = offset;
            Count = count;
            EndOfPacket = endOfPacket;
        }

        public SendPacketsElement(ReadOnlyMemory<byte> buffer) : this(buffer, false) { }
        public SendPacketsElement(ReadOnlyMemory<byte> buffer, bool endOfPacket)
        {
            MemoryBuffer = buffer;
            OffsetLong = 0;
            Count = buffer.Length;
            EndOfPacket = endOfPacket;
        }
    }

    public struct SocketInformation
    {
        public SocketInformationOptions Options { get; set; }
        public byte[] ProtocolInformation { get; set; }
    }

    public struct SocketReceiveFromResult
    {
        public int ReceivedBytes;
        public EndPoint RemoteEndPoint;
    }

    public struct SocketReceiveMessageFromResult
    {
        public int ReceivedBytes;
        public SocketFlags SocketFlags;
        public EndPoint RemoteEndPoint;
        public IPPacketInformation PacketInformation;
    }

    public sealed class UnixDomainSocketEndPoint : EndPoint
    {
        private readonly string _path;
        private readonly byte[] _encodedPath;

        public UnixDomainSocketEndPoint(string path)
        {
            if (path == null) throw new ArgumentNullException("path");
            _path = path;
            _encodedPath = Encoding.UTF8.GetBytes(path);
            if (path.Length == 0 || _encodedPath.Length > 107)
                throw new ArgumentOutOfRangeException("path");
        }

        public override AddressFamily AddressFamily => AddressFamily.Unix;

        public override SocketAddress Serialize()
        {
            var sa = new SocketAddress(AddressFamily.Unix, 2 + _encodedPath.Length + 1);
            for (int i = 0; i < _encodedPath.Length; i++)
                sa[2 + i] = _encodedPath[i];
            sa[2 + _encodedPath.Length] = 0;
            return sa;
        }

        public override EndPoint Create(SocketAddress socketAddress)
        {
            if (socketAddress == null) throw new ArgumentNullException("socketAddress");
            if (socketAddress.Family != AddressFamily.Unix || socketAddress.Size < 2)
                throw new ArgumentException("Invalid UnixDomainSocketEndPoint SocketAddress.", "socketAddress");
            int len = 0;
            for (int i = 2; i < socketAddress.Size; i++)
            {
                if (socketAddress[i] == 0) break;
                len++;
            }
            if (len == 0) return new UnixDomainSocketEndPoint("/");
            byte[] bytes = new byte[len];
            for (int i = 0; i < len; i++) bytes[i] = socketAddress[2 + i];
            return new UnixDomainSocketEndPoint(Encoding.UTF8.GetString(bytes));
        }

        public override bool Equals(object obj)
            => obj is UnixDomainSocketEndPoint other && string.Equals(_path, other._path, StringComparison.Ordinal);

        public override int GetHashCode() => _path.GetHashCode();

        public override string ToString() => _path;
    }
}
