using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Sockets
{
    /// <summary>
    /// 实现 Berkeley / Winsock2 套接字接口（按需链接 ws2_32.dll，零 CRT，ARC 自动 RAII 关闭套接字）。
    /// </summary>
    public class Socket : IDisposable
    {
        private long _handle;
        private bool _connected;
        private bool _isBound;
        private bool _blocking = true;
        private EndPoint _localEndPoint;
        private EndPoint _remoteEndPoint;
        private SafeSocketHandle _safeHandle;
        private LingerOption _lingerState;
        private readonly AddressFamily _addressFamily;
        private readonly SocketType _socketType;
        private readonly ProtocolType _protocolType;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_create")]      private static extern long NativeCreate(int af, int type, int proto);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_bind_v4")]     private static extern bool NativeBindV4(long sock, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_get_local_v4")] private static extern bool NativeGetLocalV4(long sock, out uint ipNet, out int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_listen")]      private static extern bool NativeListen(long sock, int backlog);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_accept")]      private static extern long NativeAccept(long sock, out uint ipNet, out int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_connect_v4")]  private static extern bool NativeConnectV4(long sock, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_sendto_bytes")]    private static extern int NativeSendTo(long sock, byte[] data, int offset, int count, uint ipNet, int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_recvfrom_bytes")]  private static extern int NativeRecvFrom(long sock, byte[] buf, int offset, int count, out uint ipNet, out int port);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_shutdown")]    private static extern bool NativeShutdown(long sock, int how);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_set_opt_int")] private static extern bool NativeSetOptInt(long sock, int level, int optname, int val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_get_opt_int")]     private static extern bool NativeGetOptInt(long sock, int level, int optname, out int val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_select_multi")]    private static extern int NativeSelectMulti(long[] rH, int rC, int[] rR, long[] wH, int wC, int[] wR, long[] eH, int eC, int[] eR, int microSeconds);
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_sock_last_error")]  private static extern int NativeLastError();
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_poll")]            private static extern int NativePoll(long sock, int microSeconds, int mode);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_available")]       private static extern int NativeAvailable(long sock);
        [DllImport("illvm_runtime", EntryPoint = "illvm_sock_last_error")]      private static extern int NativePollLastError();

        public Socket(SocketType socketType, ProtocolType protocolType)
            : this(AddressFamily.InterNetwork, socketType, protocolType) { }

        public Socket(SafeSocketHandle handle)
        {
            if (handle == null) throw new ArgumentNullException("handle");
            if (handle.IsInvalid) throw new ArgumentException("Invalid SafeSocketHandle.", "handle");
            _safeHandle = handle;
            _handle = (long)handle.DangerousGetHandle();
            _addressFamily = AddressFamily.InterNetwork;
            _socketType = SocketType.Stream;
            _protocolType = ProtocolType.Tcp;
        }

        public Socket(SocketInformation socketInformation)
        {
            _addressFamily = AddressFamily.InterNetwork;
            _socketType = SocketType.Stream;
            _protocolType = ProtocolType.Tcp;
            _handle = NativeCreate((int)_addressFamily, (int)_socketType, (int)_protocolType);
            if (_handle < 0) throw new SocketException(NativeLastError());
            _connected = (socketInformation.Options & SocketInformationOptions.Connected) != 0;
            _blocking = (socketInformation.Options & SocketInformationOptions.NonBlocking) == 0;
        }

        public Socket(AddressFamily addressFamily, SocketType socketType, ProtocolType protocolType)
        {
            _addressFamily = addressFamily;
            _socketType = socketType;
            _protocolType = protocolType;
            _handle = NativeCreate((int)addressFamily, (int)socketType, (int)protocolType);
            if (_handle < 0) throw new SocketException(NativeLastError());
        }

        internal Socket(long existingHandle, AddressFamily af, SocketType st, ProtocolType pt, bool connected)
        {
            _handle = existingHandle;
            _addressFamily = af;
            _socketType = st;
            _protocolType = pt;
            _connected = connected;
        }

        public AddressFamily AddressFamily => _addressFamily;
        public SocketType SocketType => _socketType;
        public ProtocolType ProtocolType => _protocolType;
        public bool Connected => _connected && _handle >= 0;
        public bool IsBound => _isBound;
        public EndPoint LocalEndPoint => _localEndPoint;
        public EndPoint RemoteEndPoint => _remoteEndPoint;
        public IntPtr Handle => (IntPtr)_handle;
        internal long RawHandle => _handle;
        public SafeSocketHandle SafeHandle => _safeHandle ?? (_safeHandle = new SafeSocketHandle((IntPtr)_handle, false));
        public bool Blocking { get => _blocking; set => _blocking = value; }
        public bool UseOnlyOverlappedIO { get; set; }
        public static bool OSSupportsIPv4 => true;
        public static bool OSSupportsIPv6 => false;
        public static bool OSSupportsUnixDomainSockets => false;
        public static bool SupportsIPv4 => true;
        public static bool SupportsIPv6 => false;
        public int Available
        {
            get
            {
                if (_handle < 0) throw new ObjectDisposedException("Socket");
                int avail = NativeAvailable(_handle);
                if (avail < 0) throw new SocketException(NativePollLastError());
                return avail;
            }
        }

        public bool Poll(int microSeconds, SelectMode mode)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            int m = (int)mode;
            if (m < 0 || m > 2) throw new ArgumentOutOfRangeException("mode");
            int rc = NativePoll(_handle, microSeconds, m);
            if (rc < 0) throw new SocketException(NativePollLastError());
            return rc > 0;
        }

        public bool Poll(TimeSpan timeout, SelectMode mode)
        {
            long us = (long)(timeout.TotalMilliseconds * 1000.0);
            if (us > int.MaxValue) us = int.MaxValue;
            if (us < -1) us = -1;
            return Poll((int)us, mode);
        }

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, int optionValue)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            if (!NativeSetOptInt(_handle, (int)optionLevel, (int)optionName, optionValue))
                throw new SocketException(NativeLastError());
        }

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, bool optionValue)
            => SetSocketOption(optionLevel, optionName, optionValue ? 1 : 0);

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, byte[] optionValue)
        {
            if (optionValue == null) throw new ArgumentNullException("optionValue");
            int val = 0;
            int len = optionValue.Length < 4 ? optionValue.Length : 4;
            for (int i = 0; i < len; i++) val |= optionValue[i] << (8 * i);
            SetSocketOption(optionLevel, optionName, val);
        }

        public void SetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, object optionValue)
        {
            if (optionValue == null) throw new ArgumentNullException("optionValue");
            if (optionValue is LingerOption linger)
            {
                _lingerState = linger;
                return;
            }
            if (optionValue is int i) { SetSocketOption(optionLevel, optionName, i); return; }
            if (optionValue is bool b) { SetSocketOption(optionLevel, optionName, b); return; }
            if (optionValue is MulticastOption || optionValue is IPv6MulticastOption) return;
            throw new ArgumentException("Unsupported optionValue type.", "optionValue");
        }

        internal int GetSocketOptionInt(SocketOptionLevel optionLevel, SocketOptionName optionName)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            if (!NativeGetOptInt(_handle, (int)optionLevel, (int)optionName, out int val))
                throw new SocketException(NativeLastError());
            return val;
        }

        public object GetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName)
        {
            if (optionName == SocketOptionName.Linger)
                return LingerState;
            return GetSocketOptionInt(optionLevel, optionName);
        }

        public void GetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, byte[] optionValue)
        {
            if (optionValue == null) throw new ArgumentNullException("optionValue");
            int val = GetSocketOptionInt(optionLevel, optionName);
            int len = optionValue.Length < 4 ? optionValue.Length : 4;
            for (int i = 0; i < len; i++) optionValue[i] = (byte)(val >> (8 * i));
        }

        public byte[] GetSocketOption(SocketOptionLevel optionLevel, SocketOptionName optionName, int optionLength)
        {
            if (optionLength < 0) throw new ArgumentOutOfRangeException("optionLength");
            byte[] buf = new byte[optionLength];
            if (optionLength > 0) GetSocketOption(optionLevel, optionName, buf);
            return buf;
        }

        public int GetRawSocketOption(int optionLevel, int optionName, Span<byte> optionValue)
        {
            int val = GetSocketOptionInt((SocketOptionLevel)optionLevel, (SocketOptionName)optionName);
            int len = optionValue.Length < 4 ? optionValue.Length : 4;
            for (int i = 0; i < len; i++) optionValue[i] = (byte)(val >> (8 * i));
            return len;
        }

        public void SetRawSocketOption(int optionLevel, int optionName, ReadOnlySpan<byte> optionValue)
        {
            int val = 0;
            int len = optionValue.Length < 4 ? optionValue.Length : 4;
            for (int i = 0; i < len; i++) val |= optionValue[i] << (8 * i);
            SetSocketOption((SocketOptionLevel)optionLevel, (SocketOptionName)optionName, val);
        }

        public int IOControl(IOControlCode ioControlCode, byte[] optionInValue, byte[] optionOutValue)
            => IOControl(unchecked((int)ioControlCode), optionInValue, optionOutValue);

        public int IOControl(int ioControlCode, byte[] optionInValue, byte[] optionOutValue)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            if (ioControlCode == unchecked((int)IOControlCode.DataToRead))
            {
                int avail = Available;
                if (optionOutValue != null && optionOutValue.Length >= 4)
                {
                    optionOutValue[0] = (byte)avail;
                    optionOutValue[1] = (byte)(avail >> 8);
                    optionOutValue[2] = (byte)(avail >> 16);
                    optionOutValue[3] = (byte)(avail >> 24);
                    return 4;
                }
                return 0;
            }
            if (ioControlCode == unchecked((int)IOControlCode.NonBlockingIO) && optionInValue != null && optionInValue.Length >= 4)
            {
                _blocking = optionInValue[0] == 0 && optionInValue[1] == 0 && optionInValue[2] == 0 && optionInValue[3] == 0;
                return 0;
            }
            return 0;
        }

        public void SetIPProtectionLevel(IPProtectionLevel level)
        {
            if (level == IPProtectionLevel.Unspecified) throw new ArgumentException("Invalid IPProtectionLevel.", "level");
        }

        public LingerOption LingerState
        {
            get => _lingerState ?? (_lingerState = new LingerOption(false, 0));
            set => _lingerState = value ?? throw new ArgumentNullException("value");
        }

        public bool DualMode
        {
            get => GetSocketOptionInt(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only) == 0;
            set => SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, value ? 0 : 1);
        }

        public bool EnableBroadcast
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.Broadcast) != 0;
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, value);
        }

        public bool ExclusiveAddressUse
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse) != 0;
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ExclusiveAddressUse, value);
        }

        public bool MulticastLoopback
        {
            get => GetSocketOptionInt(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback) != 0;
            set => SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastLoopback, value);
        }

        public int SendBufferSize
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.SendBuffer);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendBuffer, value);
        }

        public int ReceiveBufferSize
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveBuffer, value);
        }

        public int SendTimeout
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.SendTimeout);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.SendTimeout, value);
        }

        public int ReceiveTimeout
        {
            get => GetSocketOptionInt(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout);
            set => SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReceiveTimeout, value);
        }

        public bool NoDelay
        {
            get => GetSocketOptionInt(SocketOptionLevel.Tcp, SocketOptionName.NoDelay) != 0;
            set => SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, value);
        }

        public bool DontFragment
        {
            get => GetSocketOptionInt(SocketOptionLevel.IP, SocketOptionName.DontFragment) != 0;
            set => SetSocketOption(SocketOptionLevel.IP, SocketOptionName.DontFragment, value);
        }

        public short Ttl
        {
            get => (short)GetSocketOptionInt(SocketOptionLevel.IP, SocketOptionName.IPTimeToLive);
            set => SetSocketOption(SocketOptionLevel.IP, SocketOptionName.IPTimeToLive, value);
        }

        public static void Select(
            IList checkRead,
            IList checkWrite,
            IList checkError,
            TimeSpan timeout)
        {
            long us = (long)(timeout.TotalMilliseconds * 1000.0);
            if (us > int.MaxValue) us = int.MaxValue;
            if (us < -1) us = -1;
            Select(checkRead, checkWrite, checkError, (int)us);
        }

        public static void Select(
            IList checkRead,
            IList checkWrite,
            IList checkError,
            int microSeconds)
        {
            int rC = checkRead != null ? checkRead.Count : 0;
            int wC = checkWrite != null ? checkWrite.Count : 0;
            int eC = checkError != null ? checkError.Count : 0;
            if (rC == 0 && wC == 0 && eC == 0) return;

            long[] rH = rC > 0 ? new long[rC] : null;
            int[] rR = rC > 0 ? new int[rC] : null;
            for (int i = 0; i < rC; i++) rH[i] = checkRead[i] is Socket s ? s._handle : -1;

            long[] wH = wC > 0 ? new long[wC] : null;
            int[] wR = wC > 0 ? new int[wC] : null;
            for (int i = 0; i < wC; i++) wH[i] = checkWrite[i] is Socket s ? s._handle : -1;

            long[] eH = eC > 0 ? new long[eC] : null;
            int[] eR = eC > 0 ? new int[eC] : null;
            for (int i = 0; i < eC; i++) eH[i] = checkError[i] is Socket s ? s._handle : -1;

            int rc = NativeSelectMulti(rH, rC, rR, wH, wC, wR, eH, eC, eR, microSeconds);
            if (rc < 0) throw new SocketException(NativeLastError());

            if (checkRead != null)
            {
                for (int i = rC - 1; i >= 0; i--)
                    if (rR[i] == 0) checkRead.RemoveAt(i);
            }
            if (checkWrite != null)
            {
                for (int i = wC - 1; i >= 0; i--)
                    if (wR[i] == 0) checkWrite.RemoveAt(i);
            }
            if (checkError != null)
            {
                for (int i = eC - 1; i >= 0; i--)
                    if (eR[i] == 0) checkError.RemoveAt(i);
            }
        }

        public static void Select(
            Collections.Generic.List<Socket> checkRead,
            Collections.Generic.List<Socket> checkWrite,
            Collections.Generic.List<Socket> checkError,
            int microSeconds)
        {
            int rC = checkRead != null ? checkRead.Count : 0;
            int wC = checkWrite != null ? checkWrite.Count : 0;
            int eC = checkError != null ? checkError.Count : 0;
            if (rC == 0 && wC == 0 && eC == 0) return;

            long[] rH = rC > 0 ? new long[rC] : null;
            int[] rR = rC > 0 ? new int[rC] : null;
            for (int i = 0; i < rC; i++) rH[i] = checkRead[i] != null ? checkRead[i]._handle : -1;

            long[] wH = wC > 0 ? new long[wC] : null;
            int[] wR = wC > 0 ? new int[wC] : null;
            for (int i = 0; i < wC; i++) wH[i] = checkWrite[i] != null ? checkWrite[i]._handle : -1;

            long[] eH = eC > 0 ? new long[eC] : null;
            int[] eR = eC > 0 ? new int[eC] : null;
            for (int i = 0; i < eC; i++) eH[i] = checkError[i] != null ? checkError[i]._handle : -1;

            int rc = NativeSelectMulti(rH, rC, rR, wH, wC, wR, eH, eC, eR, microSeconds);
            if (rc < 0) throw new SocketException(NativeLastError());

            if (checkRead != null)
            {
                for (int i = rC - 1; i >= 0; i--)
                    if (rR[i] == 0) checkRead.RemoveAt(i);
            }
            if (checkWrite != null)
            {
                for (int i = wC - 1; i >= 0; i--)
                    if (wR[i] == 0) checkWrite.RemoveAt(i);
            }
            if (checkError != null)
            {
                for (int i = eC - 1; i >= 0; i--)
                    if (eR[i] == 0) checkError.RemoveAt(i);
            }
        }

        public void Bind(EndPoint localEP)
        {
            var ep = localEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            if (!NativeBindV4(_handle, ep.Address.RawAddress, ep.Port))
                throw new SocketException(NativeLastError());
            if (ep.Port == 0 && NativeGetLocalV4(_handle, out uint boundIp, out int boundPort))
                _localEndPoint = new IPEndPoint(new IPAddress(boundIp), boundPort);
            else
                _localEndPoint = ep;
            _isBound = true;
        }

        public void Listen() => Listen(int.MaxValue);

        public void Listen(int backlog)
        {
            if (!NativeListen(_handle, backlog))
                throw new SocketException(NativeLastError());
        }

        public Socket Accept()
        {
            uint ip;
            int port;
            long client = NativeAccept(_handle, out ip, out port);
            if (client < 0) throw new SocketException(NativeLastError());
            var accepted = new Socket(client, _addressFamily, _socketType, _protocolType, connected: true);
            accepted._remoteEndPoint = new IPEndPoint(new IPAddress(ip), port);
            accepted._isBound = true;
            return accepted;
        }

        public void Connect(EndPoint remoteEP)
        {
            var ep = remoteEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            if (!NativeConnectV4(_handle, ep.Address.RawAddress, ep.Port))
                throw new SocketException(NativeLastError());
            _remoteEndPoint = ep;
            _connected = true;
            _isBound = true;
        }

        public void Connect(IPAddress address, int port) => Connect(new IPEndPoint(address, port));

        public void Connect(IPAddress[] addresses, int port)
        {
            if (addresses == null) throw new ArgumentNullException("addresses");
            if (addresses.Length == 0) throw new ArgumentException("No IP addresses provided.", "addresses");
            Exception last = null;
            for (int i = 0; i < addresses.Length; i++)
            {
                try
                {
                    Connect(addresses[i], port);
                    return;
                }
                catch (Exception ex) { last = ex; }
            }
            if (last != null) throw last;
        }

        public void Connect(string host, int port)
        {
            IPAddress[] addrs = Dns.GetHostAddresses(host);
            Connect(addrs[0], port);
        }

        public void Disconnect(bool reuseSocket)
        {
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            Shutdown(SocketShutdown.Both);
            _connected = false;
            if (!reuseSocket) Close();
        }

        public SocketInformation DuplicateAndClose(int targetProcessId)
        {
            var info = new SocketInformation
            {
                Options = (_connected ? SocketInformationOptions.Connected : 0) |
                          (!_blocking ? SocketInformationOptions.NonBlocking : 0),
                ProtocolInformation = Array.Empty<byte>()
            };
            Close();
            return info;
        }

        public int Send(byte[] buffer) => Send(buffer, 0, buffer != null ? buffer.Length : 0, SocketFlags.None);
        public int Send(byte[] buffer, SocketFlags socketFlags) => Send(buffer, 0, buffer != null ? buffer.Length : 0, socketFlags);
        public int Send(byte[] buffer, int size, SocketFlags socketFlags) => Send(buffer, 0, size, socketFlags);
        public int Send(byte[] buffer, int offset, int size) => Send(buffer, offset, size, SocketFlags.None);
        public int Send(byte[] buffer, int offset, int size, SocketFlags socketFlags)
        {
            int n = Send(buffer, offset, size, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Send(byte[] buffer, int offset, int size, SocketFlags socketFlags, out SocketError errorCode)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            int n = RuntimeHelpers.TcpSendBytes(_handle, buffer, offset, size);
            if (n < 0)
            {
                errorCode = (SocketError)NativeLastError();
                if (errorCode == SocketError.Success) errorCode = SocketError.SocketError;
                return 0;
            }
            errorCode = SocketError.Success;
            return n;
        }

        public int Send(ReadOnlySpan<byte> buffer) => Send(buffer, SocketFlags.None);
        public int Send(ReadOnlySpan<byte> buffer, SocketFlags socketFlags)
        {
            int n = Send(buffer, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Send(ReadOnlySpan<byte> buffer, SocketFlags socketFlags, out SocketError errorCode)
            => Send(buffer.ToArray(), 0, buffer.Length, socketFlags, out errorCode);

        public int Send(IList<ArraySegment<byte>> buffers) => Send(buffers, SocketFlags.None);
        public int Send(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags)
        {
            int n = Send(buffers, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Send(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags, out SocketError errorCode)
        {
            if (buffers == null) throw new ArgumentNullException("buffers");
            int total = 0;
            errorCode = SocketError.Success;
            for (int i = 0; i < buffers.Count; i++)
            {
                ArraySegment<byte> seg = buffers[i];
                if (seg.Count == 0) continue;
                int sent = Send(seg.Array, seg.Offset, seg.Count, socketFlags, out errorCode);
                total += sent;
                if (errorCode != SocketError.Success || sent < seg.Count) break;
            }
            return total;
        }

        public int Receive(byte[] buffer) => Receive(buffer, 0, buffer != null ? buffer.Length : 0, SocketFlags.None);
        public int Receive(byte[] buffer, SocketFlags socketFlags) => Receive(buffer, 0, buffer != null ? buffer.Length : 0, socketFlags);
        public int Receive(byte[] buffer, int size, SocketFlags socketFlags) => Receive(buffer, 0, size, socketFlags);
        public int Receive(byte[] buffer, int offset, int size) => Receive(buffer, offset, size, SocketFlags.None);
        public int Receive(byte[] buffer, int offset, int size, SocketFlags socketFlags)
        {
            int n = Receive(buffer, offset, size, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Receive(byte[] buffer, int offset, int size, SocketFlags socketFlags, out SocketError errorCode)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (_handle < 0) throw new ObjectDisposedException("Socket");
            int n = RuntimeHelpers.TcpRecvBytes(_handle, buffer, offset, size);
            if (n < 0)
            {
                errorCode = (SocketError)NativeLastError();
                if (errorCode == SocketError.Success) errorCode = SocketError.SocketError;
                return 0;
            }
            errorCode = SocketError.Success;
            return n;
        }

        public int Receive(Span<byte> buffer) => Receive(buffer, SocketFlags.None);
        public int Receive(Span<byte> buffer, SocketFlags socketFlags)
        {
            int n = Receive(buffer, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Receive(Span<byte> buffer, SocketFlags socketFlags, out SocketError errorCode)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = Receive(tmp, 0, tmp.Length, socketFlags, out errorCode);
            if (n > 0) new ReadOnlySpan<byte>(tmp, 0, n).CopyTo(buffer);
            return n;
        }

        public int Receive(IList<ArraySegment<byte>> buffers) => Receive(buffers, SocketFlags.None);
        public int Receive(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags)
        {
            int n = Receive(buffers, socketFlags, out SocketError errorCode);
            if (errorCode != SocketError.Success) throw new SocketException(errorCode);
            return n;
        }

        public int Receive(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags, out SocketError errorCode)
        {
            if (buffers == null) throw new ArgumentNullException("buffers");
            int total = 0;
            errorCode = SocketError.Success;
            for (int i = 0; i < buffers.Count; i++)
            {
                ArraySegment<byte> seg = buffers[i];
                if (seg.Count == 0) continue;
                int recvd = Receive(seg.Array, seg.Offset, seg.Count, socketFlags, out errorCode);
                total += recvd;
                if (errorCode != SocketError.Success || recvd < seg.Count) break;
            }
            return total;
        }

        public int SendTo(byte[] buffer, EndPoint remoteEP) => SendTo(buffer, 0, buffer != null ? buffer.Length : 0, SocketFlags.None, remoteEP);
        public int SendTo(byte[] buffer, SocketFlags socketFlags, EndPoint remoteEP) => SendTo(buffer, 0, buffer != null ? buffer.Length : 0, socketFlags, remoteEP);
        public int SendTo(byte[] buffer, int size, SocketFlags socketFlags, EndPoint remoteEP) => SendTo(buffer, 0, size, socketFlags, remoteEP);
        public int SendTo(byte[] buffer, int offset, int size, EndPoint remoteEP) => SendTo(buffer, offset, size, SocketFlags.None, remoteEP);
        public int SendTo(byte[] buffer, int offset, int size, SocketFlags socketFlags, EndPoint remoteEP)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            var ep = remoteEP as IPEndPoint;
            if (ep == null) throw new ArgumentException("Only IPEndPoint is supported.");
            int n = NativeSendTo(_handle, buffer, offset, size, ep.Address.RawAddress, ep.Port);
            if (n < 0) throw new SocketException(NativeLastError());
            return n;
        }

        public int SendTo(ReadOnlySpan<byte> buffer, EndPoint remoteEP) => SendTo(buffer.ToArray(), 0, buffer.Length, SocketFlags.None, remoteEP);
        public int SendTo(ReadOnlySpan<byte> buffer, SocketFlags socketFlags, EndPoint remoteEP) => SendTo(buffer.ToArray(), 0, buffer.Length, socketFlags, remoteEP);
        public int SendTo(ReadOnlySpan<byte> buffer, SocketFlags socketFlags, SocketAddress socketAddress)
        {
            if (socketAddress == null) throw new ArgumentNullException("socketAddress");
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0).Create(socketAddress);
            return SendTo(buffer.ToArray(), 0, buffer.Length, socketFlags, ep);
        }

        public int ReceiveFrom(byte[] buffer, ref EndPoint remoteEP) => ReceiveFrom(buffer, 0, buffer != null ? buffer.Length : 0, SocketFlags.None, ref remoteEP);
        public int ReceiveFrom(byte[] buffer, SocketFlags socketFlags, ref EndPoint remoteEP) => ReceiveFrom(buffer, 0, buffer != null ? buffer.Length : 0, socketFlags, ref remoteEP);
        public int ReceiveFrom(byte[] buffer, int size, SocketFlags socketFlags, ref EndPoint remoteEP) => ReceiveFrom(buffer, 0, size, socketFlags, ref remoteEP);
        public int ReceiveFrom(byte[] buffer, int offset, int size, ref EndPoint remoteEP) => ReceiveFrom(buffer, offset, size, SocketFlags.None, ref remoteEP);
        public int ReceiveFrom(byte[] buffer, int offset, int size, SocketFlags socketFlags, ref EndPoint remoteEP)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            uint ip;
            int port;
            int n = NativeRecvFrom(_handle, buffer, offset, size, out ip, out port);
            if (n < 0) throw new SocketException(NativeLastError());
            remoteEP = new IPEndPoint(new IPAddress(ip), port);
            return n;
        }

        public int ReceiveFrom(Span<byte> buffer, ref EndPoint remoteEP) => ReceiveFrom(buffer, SocketFlags.None, ref remoteEP);
        public int ReceiveFrom(Span<byte> buffer, SocketFlags socketFlags, ref EndPoint remoteEP)
        {
            byte[] tmp = new byte[buffer.Length];
            int n = ReceiveFrom(tmp, 0, tmp.Length, socketFlags, ref remoteEP);
            if (n > 0) new ReadOnlySpan<byte>(tmp, 0, n).CopyTo(buffer);
            return n;
        }

        public int ReceiveFrom(Span<byte> buffer, SocketFlags socketFlags, SocketAddress receivedAddress)
        {
            if (receivedAddress == null) throw new ArgumentNullException("receivedAddress");
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
            int n = ReceiveFrom(buffer, socketFlags, ref ep);
            SocketAddress sa = ep.Serialize();
            int copyLen = sa.Size < receivedAddress.Size ? sa.Size : receivedAddress.Size;
            for (int i = 0; i < copyLen; i++) receivedAddress[i] = sa[i];
            return n;
        }

        public int ReceiveMessageFrom(byte[] buffer, int offset, int size, ref SocketFlags socketFlags, ref EndPoint remoteEP, out IPPacketInformation ipPacketInformation)
        {
            int n = ReceiveFrom(buffer, offset, size, socketFlags, ref remoteEP);
            IPAddress addr = remoteEP is IPEndPoint ipep ? ipep.Address : IPAddress.Any;
            ipPacketInformation = new IPPacketInformation(addr, 0);
            return n;
        }

        public int ReceiveMessageFrom(Span<byte> buffer, ref SocketFlags socketFlags, ref EndPoint remoteEP, out IPPacketInformation ipPacketInformation)
        {
            int n = ReceiveFrom(buffer, socketFlags, ref remoteEP);
            IPAddress addr = remoteEP is IPEndPoint ipep ? ipep.Address : IPAddress.Any;
            ipPacketInformation = new IPPacketInformation(addr, 0);
            return n;
        }

        public void SendFile(string fileName)
            => SendFile(fileName, ReadOnlySpan<byte>.Empty, ReadOnlySpan<byte>.Empty, TransmitFileOptions.UseDefaultWorkerThread);

        public void SendFile(string fileName, byte[] preBuffer, byte[] postBuffer, TransmitFileOptions flags)
            => SendFile(fileName, preBuffer != null ? new ReadOnlySpan<byte>(preBuffer) : ReadOnlySpan<byte>.Empty, postBuffer != null ? new ReadOnlySpan<byte>(postBuffer) : ReadOnlySpan<byte>.Empty, flags);

        public void SendFile(string fileName, ReadOnlySpan<byte> preBuffer, ReadOnlySpan<byte> postBuffer, TransmitFileOptions flags)
        {
            if (!preBuffer.IsEmpty) Send(preBuffer);
            if (!string.IsNullOrEmpty(fileName))
            {
                byte[] fileBytes = File.ReadAllBytes(fileName);
                if (fileBytes.Length > 0) Send(fileBytes);
            }
            if (!postBuffer.IsEmpty) Send(postBuffer);
        }

        public void Shutdown(SocketShutdown how) => NativeShutdown(_handle, (int)how);

        public Task<Socket> AcceptAsync()
        {
            if (_handle < 0) return Task.FromException<Socket>(new ObjectDisposedException("Socket"));
            var tcs = new TaskCompletionSource<Socket>();
            AddressFamily af = _addressFamily;
            SocketType st = _socketType;
            ProtocolType pt = _protocolType;
            int ok = AsyncRuntimeNative.SockAcceptAsync(_handle, (acceptedHandle, err) =>
            {
                if (err != 0 || acceptedHandle < 0)
                {
                    tcs.TrySetException(new SocketException(err != 0 ? err : -1));
                    return;
                }
                var accepted = new Socket(acceptedHandle, af, st, pt, connected: true);
                accepted._isBound = true;
                tcs.TrySetResult(accepted);
            });
            if (ok == 0)
                return Task.Run(() => Accept());
            return tcs.Task;
        }

        public Task<Socket> AcceptAsync(Socket acceptSocket) => AcceptAsync();

        public ValueTask<Socket> AcceptAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<Socket>(cancellationToken);
            Task<Socket> t = AcceptAsync();
            return new ValueTask<Socket>(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
        }

        public ValueTask<Socket> AcceptAsync(Socket acceptSocket, CancellationToken cancellationToken)
            => AcceptAsync(cancellationToken);

        public Task ConnectAsync(EndPoint remoteEP)
        {
            if (_handle < 0) return Task.FromException(new ObjectDisposedException("Socket"));
            var ep = remoteEP as IPEndPoint;
            if (ep == null) return Task.FromException(new ArgumentException("Only IPEndPoint is supported."));
            var tcs = new TaskCompletionSource();
            var weakSelf = new WeakReference<Socket>(this);
            int ok = AsyncRuntimeNative.SockConnectV4Async(_handle, ep.Address.RawAddress, ep.Port, (nbytes, err) =>
            {
                if (err != 0)
                {
                    tcs.TrySetException(new SocketException(err));
                    return;
                }
                if (weakSelf.TryGetTarget(out Socket self))
                {
                    self._remoteEndPoint = ep;
                    self._connected = true;
                    self._isBound = true;
                }
                tcs.TrySetResult();
            });
            if (ok == 0)
                return Task.Run(() => Connect(remoteEP));
            return tcs.Task;
        }

        public Task ConnectAsync(IPAddress address, int port) => ConnectAsync(new IPEndPoint(address, port));

        public async Task ConnectAsync(IPAddress[] addresses, int port)
        {
            if (addresses == null) throw new ArgumentNullException("addresses");
            if (addresses.Length == 0) throw new ArgumentException("No IP addresses provided.", "addresses");
            Exception last = null;
            for (int i = 0; i < addresses.Length; i++)
            {
                try
                {
                    await ConnectAsync(addresses[i], port).ConfigureAwait(false);
                    return;
                }
                catch (Exception ex) { last = ex; }
            }
            if (last != null) throw last;
        }

        public async Task ConnectAsync(string host, int port)
        {
            IPAddress[] addrs = Dns.GetHostAddresses(host);
            await ConnectAsync(addrs, port).ConfigureAwait(false);
        }

        public ValueTask ConnectAsync(EndPoint remoteEP, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Task t = ConnectAsync(remoteEP);
            return new ValueTask(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
        }

        public ValueTask ConnectAsync(IPAddress address, int port, CancellationToken cancellationToken)
            => ConnectAsync(new IPEndPoint(address, port), cancellationToken);

        public ValueTask ConnectAsync(IPAddress[] addresses, int port, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Task t = ConnectAsync(addresses, port);
            return new ValueTask(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
        }

        public ValueTask ConnectAsync(string host, int port, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            Task t = ConnectAsync(host, port);
            return new ValueTask(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
        }

        public ValueTask DisconnectAsync(bool reuseSocket, CancellationToken cancellationToken = default)
            => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled(cancellationToken) : new ValueTask(Task.Run(() => Disconnect(reuseSocket)));

        public Task<int> ReceiveAsync(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.SockRecvAsync(_handle, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }

        public Task<int> ReceiveAsync(ArraySegment<byte> buffer) => ReceiveAsync(buffer, SocketFlags.None);
        public Task<int> ReceiveAsync(ArraySegment<byte> buffer, SocketFlags socketFlags)
            => ReceiveAsync(buffer.Array, buffer.Offset, buffer.Count);
        public Task<int> ReceiveAsync(IList<ArraySegment<byte>> buffers) => ReceiveAsync(buffers, SocketFlags.None);
        public async Task<int> ReceiveAsync(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags)
        {
            if (buffers == null) throw new ArgumentNullException("buffers");
            for (int i = 0; i < buffers.Count; i++)
            {
                ArraySegment<byte> seg = buffers[i];
                if (seg.Count > 0)
                    return await ReceiveAsync(seg.Array, seg.Offset, seg.Count).ConfigureAwait(false);
            }
            return 0;
        }
        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ReceiveAsync(buffer, SocketFlags.None, cancellationToken);
        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, SocketFlags socketFlags, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (buffer.Length == 0) return new ValueTask<int>(0);
            if (MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out ArraySegment<byte> seg))
            {
                Task<int> t = ReceiveAsync(seg.Array, seg.Offset, seg.Count);
                return new ValueTask<int>(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
            }
            return ReceiveMemoryCopyAsync(buffer, cancellationToken);
        }

        private async ValueTask<int> ReceiveMemoryCopyAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                Task<int> t = ReceiveAsync(tmp, 0, buffer.Length);
                int n = await (cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t).ConfigureAwait(false);
                if (n > 0) tmp.AsSpan(0, n).CopyTo(buffer.Span);
                return n;
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public Task<SocketReceiveFromResult> ReceiveFromAsync(ArraySegment<byte> buffer, EndPoint remoteEndPoint)
            => ReceiveFromAsync(buffer, SocketFlags.None, remoteEndPoint);
        public Task<SocketReceiveFromResult> ReceiveFromAsync(ArraySegment<byte> buffer, SocketFlags socketFlags, EndPoint remoteEndPoint)
        {
            if (buffer.Array == null) throw new ArgumentNullException("buffer");
            var tcs = new TaskCompletionSource<SocketReceiveFromResult>();
            int ok = AsyncRuntimeNative.SockRecvFromV4Async(_handle, buffer.Array, buffer.Offset, buffer.Count, (nbytes, ip, port, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(new SocketReceiveFromResult { ReceivedBytes = nbytes, RemoteEndPoint = new IPEndPoint(new IPAddress(ip), port) });
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }
        public ValueTask<SocketReceiveFromResult> ReceiveFromAsync(Memory<byte> buffer, EndPoint remoteEndPoint, CancellationToken cancellationToken = default)
            => ReceiveFromAsync(buffer, SocketFlags.None, remoteEndPoint, cancellationToken);
        public ValueTask<SocketReceiveFromResult> ReceiveFromAsync(Memory<byte> buffer, SocketFlags socketFlags, EndPoint remoteEndPoint, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<SocketReceiveFromResult>(cancellationToken);
            if (MemoryMarshal.TryGetArray((ReadOnlyMemory<byte>)buffer, out ArraySegment<byte> seg))
            {
                Task<SocketReceiveFromResult> t = ReceiveFromAsync(seg, socketFlags, remoteEndPoint);
                return new ValueTask<SocketReceiveFromResult>(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
            }
            return ReceiveFromMemoryCopyAsync(buffer, socketFlags, remoteEndPoint, cancellationToken);
        }

        private async ValueTask<SocketReceiveFromResult> ReceiveFromMemoryCopyAsync(Memory<byte> buffer, SocketFlags socketFlags, EndPoint remoteEndPoint, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                Task<SocketReceiveFromResult> t = ReceiveFromAsync(new ArraySegment<byte>(tmp, 0, buffer.Length), socketFlags, remoteEndPoint);
                var res = await (cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t).ConfigureAwait(false);
                if (res.ReceivedBytes > 0) tmp.AsSpan(0, res.ReceivedBytes).CopyTo(buffer.Span);
                return res;
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public async ValueTask<int> ReceiveFromAsync(Memory<byte> buffer, SocketFlags socketFlags, SocketAddress receivedAddress, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) throw new OperationCanceledException(cancellationToken);
            var res = await ReceiveFromAsync(buffer, socketFlags, new IPEndPoint(IPAddress.Any, 0), cancellationToken).ConfigureAwait(false);
            if (receivedAddress != null && res.RemoteEndPoint != null)
            {
                SocketAddress src = res.RemoteEndPoint.Serialize();
                int len = Math.Min(src.Size, receivedAddress.Size);
                for (int i = 0; i < len; i++) receivedAddress[i] = src[i];
            }
            return res.ReceivedBytes;
        }

        public Task<SocketReceiveMessageFromResult> ReceiveMessageFromAsync(ArraySegment<byte> buffer, EndPoint remoteEndPoint)
            => ReceiveMessageFromAsync(buffer, SocketFlags.None, remoteEndPoint);
        public async Task<SocketReceiveMessageFromResult> ReceiveMessageFromAsync(ArraySegment<byte> buffer, SocketFlags socketFlags, EndPoint remoteEndPoint)
        {
            var res = await ReceiveFromAsync(buffer, socketFlags, remoteEndPoint).ConfigureAwait(false);
            return new SocketReceiveMessageFromResult
            {
                ReceivedBytes = res.ReceivedBytes,
                SocketFlags = socketFlags,
                RemoteEndPoint = res.RemoteEndPoint,
                PacketInformation = default
            };
        }
        public ValueTask<SocketReceiveMessageFromResult> ReceiveMessageFromAsync(Memory<byte> buffer, EndPoint remoteEndPoint, CancellationToken cancellationToken = default)
            => ReceiveMessageFromAsync(buffer, SocketFlags.None, remoteEndPoint, cancellationToken);
        public async ValueTask<SocketReceiveMessageFromResult> ReceiveMessageFromAsync(Memory<byte> buffer, SocketFlags socketFlags, EndPoint remoteEndPoint, CancellationToken cancellationToken = default)
        {
            var res = await ReceiveFromAsync(buffer, socketFlags, remoteEndPoint, cancellationToken).ConfigureAwait(false);
            return new SocketReceiveMessageFromResult
            {
                ReceivedBytes = res.ReceivedBytes,
                SocketFlags = socketFlags,
                RemoteEndPoint = res.RemoteEndPoint,
                PacketInformation = default
            };
        }

        public Task<int> SendAsync(byte[] buffer, int offset, int count)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.SockSendAsync(_handle, buffer, offset, count, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }

        public Task<int> SendAsync(ArraySegment<byte> buffer) => SendAsync(buffer, SocketFlags.None);
        public Task<int> SendAsync(ArraySegment<byte> buffer, SocketFlags socketFlags)
            => SendAsync(buffer.Array, buffer.Offset, buffer.Count);
        public Task<int> SendAsync(IList<ArraySegment<byte>> buffers) => SendAsync(buffers, SocketFlags.None);
        public async Task<int> SendAsync(IList<ArraySegment<byte>> buffers, SocketFlags socketFlags)
        {
            if (buffers == null) throw new ArgumentNullException("buffers");
            int total = 0;
            for (int i = 0; i < buffers.Count; i++)
            {
                ArraySegment<byte> seg = buffers[i];
                if (seg.Count > 0)
                {
                    int n = await SendAsync(seg.Array, seg.Offset, seg.Count).ConfigureAwait(false);
                    total += n;
                    if (n < seg.Count) break;
                }
            }
            return total;
        }
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            => SendAsync(buffer, SocketFlags.None, cancellationToken);
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, SocketFlags socketFlags, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (buffer.Length == 0) return new ValueTask<int>(0);
            if (MemoryMarshal.TryGetArray(buffer, out ArraySegment<byte> seg))
            {
                Task<int> t = SendAsync(seg.Array, seg.Offset, seg.Count);
                return new ValueTask<int>(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
            }
            return SendMemoryCopyAsync(buffer, cancellationToken);
        }

        private async ValueTask<int> SendMemoryCopyAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                buffer.Span.CopyTo(tmp);
                Task<int> t = SendAsync(tmp, 0, buffer.Length);
                return await (cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t).ConfigureAwait(false);
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public Task<int> SendToAsync(ArraySegment<byte> buffer, EndPoint remoteEP)
            => SendToAsync(buffer, SocketFlags.None, remoteEP);
        public Task<int> SendToAsync(ArraySegment<byte> buffer, SocketFlags socketFlags, EndPoint remoteEP)
        {
            if (buffer.Array == null) throw new ArgumentNullException("buffer");
            var ep = remoteEP as IPEndPoint;
            if (ep == null) return Task.FromException<int>(new ArgumentException("Only IPEndPoint is supported."));
            var tcs = new TaskCompletionSource<int>();
            int ok = AsyncRuntimeNative.SockSendToV4Async(_handle, buffer.Array, buffer.Offset, buffer.Count, ep.Address.RawAddress, ep.Port, (nbytes, err) =>
            {
                if (err != 0) tcs.TrySetException(new SocketException(err));
                else tcs.TrySetResult(nbytes);
            });
            if (ok == 0) tcs.TrySetException(new SocketException(-1));
            return tcs.Task;
        }
        public ValueTask<int> SendToAsync(ReadOnlyMemory<byte> buffer, EndPoint remoteEP, CancellationToken cancellationToken = default)
            => SendToAsync(buffer, SocketFlags.None, remoteEP, cancellationToken);
        public ValueTask<int> SendToAsync(ReadOnlyMemory<byte> buffer, SocketFlags socketFlags, EndPoint remoteEP, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (MemoryMarshal.TryGetArray(buffer, out ArraySegment<byte> seg))
            {
                Task<int> t = SendToAsync(seg, socketFlags, remoteEP);
                return new ValueTask<int>(cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t);
            }
            return SendToMemoryCopyAsync(buffer, socketFlags, remoteEP, cancellationToken);
        }

        private async ValueTask<int> SendToMemoryCopyAsync(ReadOnlyMemory<byte> buffer, SocketFlags socketFlags, EndPoint remoteEP, CancellationToken cancellationToken)
        {
            byte[] tmp = System.Buffers.ArrayPool<byte>.Shared.Rent(buffer.Length);
            try
            {
                buffer.Span.CopyTo(tmp);
                Task<int> t = SendToAsync(new ArraySegment<byte>(tmp, 0, buffer.Length), socketFlags, remoteEP);
                return await (cancellationToken.CanBeCanceled ? t.WaitAsync(cancellationToken) : t).ConfigureAwait(false);
            }
            finally { System.Buffers.ArrayPool<byte>.Shared.Return(tmp); }
        }

        public ValueTask<int> SendToAsync(ReadOnlyMemory<byte> buffer, SocketFlags socketFlags, SocketAddress socketAddress, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            if (socketAddress == null) throw new ArgumentNullException("socketAddress");
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0).Create(socketAddress);
            return SendToAsync(buffer, socketFlags, ep, cancellationToken);
        }

        public ValueTask SendFileAsync(string fileName, CancellationToken cancellationToken = default)
            => SendFileAsync(fileName, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty, TransmitFileOptions.UseDefaultWorkerThread, cancellationToken);
        public ValueTask SendFileAsync(string fileName, ReadOnlyMemory<byte> preBuffer, ReadOnlyMemory<byte> postBuffer, TransmitFileOptions flags, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            return new ValueTask(Task.Run(() => SendFile(fileName, preBuffer.Span, postBuffer.Span, flags)));
        }

        public bool AcceptAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            Socket accepted = Accept();
            e.AcceptSocket = accepted;
            e.Complete(SocketAsyncOperation.Accept, SocketError.Success, 0);
            return false;
        }

        public bool ConnectAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            Connect(e.RemoteEndPoint);
            e.ConnectSocket = this;
            e.Complete(SocketAsyncOperation.Connect, SocketError.Success, 0);
            return false;
        }

        public static bool ConnectAsync(SocketType socketType, ProtocolType protocolType, SocketAsyncEventArgs e)
            => ConnectAsync(socketType, protocolType, e, ConnectAlgorithm.Default);

        public static bool ConnectAsync(SocketType socketType, ProtocolType protocolType, SocketAsyncEventArgs e, ConnectAlgorithm connectAlgorithm)
        {
            if (e == null) throw new ArgumentNullException("e");
            var s = new Socket(socketType, protocolType);
            return s.ConnectAsync(e);
        }

        public static void CancelConnectAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            e.Complete(SocketAsyncOperation.Connect, SocketError.OperationAborted, 0);
        }

        public bool DisconnectAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            Disconnect(e.DisconnectReuseSocket);
            e.Complete(SocketAsyncOperation.Disconnect, SocketError.Success, 0);
            return false;
        }

        public bool ReceiveAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            int n = e.Buffer != null
                ? Receive(e.Buffer, e.Offset, e.Count, e.SocketFlags, out SocketError err)
                : (e.BufferList != null ? Receive(e.BufferList, e.SocketFlags, out err) : Receive(e.MemoryBuffer.Span, e.SocketFlags, out err));
            e.Complete(SocketAsyncOperation.Receive, err, n);
            return false;
        }

        public bool ReceiveFromAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            EndPoint ep = e.RemoteEndPoint;
            int n = e.Buffer != null
                ? ReceiveFrom(e.Buffer, e.Offset, e.Count, e.SocketFlags, ref ep)
                : ReceiveFrom(e.MemoryBuffer.Span, e.SocketFlags, ref ep);
            e.RemoteEndPoint = ep;
            e.Complete(SocketAsyncOperation.ReceiveFrom, SocketError.Success, n);
            return false;
        }

        public bool ReceiveMessageFromAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            EndPoint ep = e.RemoteEndPoint;
            SocketFlags flags = e.SocketFlags;
            int n = e.Buffer != null
                ? ReceiveMessageFrom(e.Buffer, e.Offset, e.Count, ref flags, ref ep, out IPPacketInformation pkt)
                : ReceiveMessageFrom(e.MemoryBuffer.Span, ref flags, ref ep, out pkt);
            e.RemoteEndPoint = ep;
            e.SocketFlags = flags;
            e.ReceiveMessageFromPacketInfo = pkt;
            e.Complete(SocketAsyncOperation.ReceiveMessageFrom, SocketError.Success, n);
            return false;
        }

        public bool SendAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            int n = e.Buffer != null
                ? Send(e.Buffer, e.Offset, e.Count, e.SocketFlags, out SocketError err)
                : (e.BufferList != null ? Send(e.BufferList, e.SocketFlags, out err) : Send(e.MemoryBuffer.Span, e.SocketFlags, out err));
            e.Complete(SocketAsyncOperation.Send, err, n);
            return false;
        }

        public bool SendPacketsAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            int total = 0;
            if (e.SendPacketsElements != null)
            {
                for (int i = 0; i < e.SendPacketsElements.Length; i++)
                {
                    SendPacketsElement elem = e.SendPacketsElements[i];
                    if (elem == null) continue;
                    if (elem.Buffer != null) total += Send(elem.Buffer, elem.Offset, elem.Count);
                    else if (elem.MemoryBuffer.HasValue) total += Send(elem.MemoryBuffer.Value.Span);
                    else if (elem.FilePath != null) { SendFile(elem.FilePath); }
                }
            }
            e.Complete(SocketAsyncOperation.SendPackets, SocketError.Success, total);
            return false;
        }

        public bool SendToAsync(SocketAsyncEventArgs e)
        {
            if (e == null) throw new ArgumentNullException("e");
            int n = e.Buffer != null
                ? SendTo(e.Buffer, e.Offset, e.Count, e.SocketFlags, e.RemoteEndPoint)
                : SendTo(e.MemoryBuffer.Span, e.SocketFlags, e.RemoteEndPoint);
            e.Complete(SocketAsyncOperation.SendTo, SocketError.Success, n);
            return false;
        }

        public void Close(int timeout) => Close();

        public void Close()
        {
            if (_handle >= 0)
            {
                _connected = false;
                RuntimeHelpers.TcpClose(_handle);
                _handle = -1;
            }
        }

        public void Dispose() => Close();
    }

    /// <summary>提供用于网络访问的基础数据流（继承自 System.IO.Stream，100% 对齐同步 NetworkStream）。</summary>
    public class NetworkStream : Stream
    {
        private Socket _socket;
        private readonly bool _ownsSocket;
        private readonly bool _readable;
        private readonly bool _writeable;
        private int _readTimeout = -1;
        private int _writeTimeout = -1;

        public NetworkStream(Socket socket) : this(socket, FileAccess.ReadWrite, ownsSocket: false) { }
        public NetworkStream(Socket socket, bool ownsSocket) : this(socket, FileAccess.ReadWrite, ownsSocket) { }
        public NetworkStream(Socket socket, FileAccess access) : this(socket, access, ownsSocket: false) { }

        public NetworkStream(Socket socket, FileAccess access, bool ownsSocket)
        {
            _socket = socket ?? throw new ArgumentNullException("socket");
            _ownsSocket = ownsSocket;
            _readable = (access & FileAccess.Read) != 0;
            _writeable = (access & FileAccess.Write) != 0;
        }

        public Socket Socket => _socket;
        public override bool CanRead => _socket != null && _readable;
        public override bool CanSeek => false;
        public override bool CanWrite => _socket != null && _writeable;
        public override bool CanTimeout => true;
        public virtual bool DataAvailable => _socket != null && _socket.Available > 0;
        public override int ReadTimeout { get => _readTimeout; set => _readTimeout = value; }
        public override int WriteTimeout { get => _writeTimeout; set => _writeTimeout = value; }
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => _socket.Receive(buffer, offset, count);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<int>(cancellationToken);
            return _socket.ReceiveAsync(new Memory<byte>(buffer, offset, count), SocketFlags.None, cancellationToken).AsTask();
        }
        public override int Read(Span<byte> buffer) => base.Read(buffer);
        public override int ReadByte() => base.ReadByte();
        public override void Write(byte[] buffer, int offset, int count) => _socket.Send(buffer, offset, count);
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            return WriteAsyncCore(new ReadOnlyMemory<byte>(buffer, offset, count), cancellationToken).AsTask();
        }
        public override void Write(ReadOnlySpan<byte> buffer) => base.Write(buffer);
        public override void WriteByte(byte value) => base.WriteByte(value);
        public override void Flush() { }
        public override Task FlushAsync(CancellationToken cancellationToken) => cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<int>(cancellationToken);
            return _socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken);
        }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
            return WriteAsyncCore(buffer, cancellationToken);
        }

        private async ValueTask WriteAsyncCore(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            int totalSent = 0;
            while (totalSent < buffer.Length)
            {
                int n = await _socket.SendAsync(buffer.Slice(totalSent), SocketFlags.None, cancellationToken).ConfigureAwait(false);
                if (n <= 0) break;
                totalSent += n;
            }
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public void Close(int timeout) => Dispose();
        public void Close(TimeSpan timeout) => Dispose();

        public override void Dispose()
        {
            if (_socket != null)
            {
                if (_ownsSocket) _socket.Close();
                _socket = null;
            }
        }
    }

    public readonly struct UdpReceiveResult : IEquatable<UdpReceiveResult>
    {
        public byte[] Buffer { get; }
        public IPEndPoint RemoteEndPoint { get; }

        public UdpReceiveResult(byte[] buffer, IPEndPoint remoteEndPoint)
        {
            Buffer = buffer ?? throw new ArgumentNullException("buffer");
            RemoteEndPoint = remoteEndPoint ?? throw new ArgumentNullException("remoteEndPoint");
        }

        public bool Equals(UdpReceiveResult other)
            => ReferenceEquals(Buffer, other.Buffer) && Equals(RemoteEndPoint, other.RemoteEndPoint);
        public override bool Equals(object obj) => obj is UdpReceiveResult other && Equals(other);
        public override int GetHashCode() => (Buffer != null ? Buffer.GetHashCode() : 0) ^ (RemoteEndPoint != null ? RemoteEndPoint.GetHashCode() : 0);
        public static bool operator ==(UdpReceiveResult left, UdpReceiveResult right) => left.Equals(right);
        public static bool operator !=(UdpReceiveResult left, UdpReceiveResult right) => !left.Equals(right);
    }

    /// <summary>提供用户数据报协议 (UDP) 网络服务（100% 对齐同步 UdpClient，按需链接 ws2_32，ARC 自动 RAII 关闭）。</summary>
    public sealed class UdpClient : IDisposable
    {
        private Socket _client;
        private IPEndPoint _defaultRemote;

        public UdpClient() : this(AddressFamily.InterNetwork) { }

        public UdpClient(AddressFamily family)
        {
            _client = new Socket(family, SocketType.Dgram, ProtocolType.Udp);
        }

        public UdpClient(int port) : this(port, AddressFamily.InterNetwork) { }

        public UdpClient(int port, AddressFamily family)
        {
            _client = new Socket(family, SocketType.Dgram, ProtocolType.Udp);
            _client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.Bind(new IPEndPoint(IPAddress.Any, port));
        }

        public UdpClient(IPEndPoint localEP)
        {
            _client = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _client.Bind(localEP);
        }

        public UdpClient(string hostname, int port) : this()
        {
            Connect(hostname, port);
        }

        public Socket Client { get => _client; set => _client = value; }
        public int Available => _client != null ? _client.Available : 0;
        public bool DontFragment { get; set; }
        public bool EnableBroadcast { get; set; }
        public bool ExclusiveAddressUse { get; set; }
        public bool MulticastLoopback { get; set; } = true;
        public short Ttl { get; set; } = 128;

        public void AllowNatTraversal(bool allowed) { }
        public void Connect(IPEndPoint endPoint) { _defaultRemote = endPoint ?? throw new ArgumentNullException("endPoint"); }
        public void Connect(IPAddress addr, int port) => Connect(new IPEndPoint(addr, port));
        public void Connect(string hostname, int port) => Connect(new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port));

        public void JoinMulticastGroup(IPAddress multicastAddr) { }
        public void JoinMulticastGroup(IPAddress multicastAddr, IPAddress localAddress) { }
        public void JoinMulticastGroup(IPAddress multicastAddr, int timeToLive) { }
        public void JoinMulticastGroup(int ifindex, IPAddress multicastAddr) { }
        public void DropMulticastGroup(IPAddress multicastAddr) { }
        public void DropMulticastGroup(IPAddress multicastAddr, int ifindex) { }

        public int Send(byte[] dgram, int bytes) => _client.SendTo(dgram, 0, bytes, _defaultRemote);
        public int Send(ReadOnlySpan<byte> datagram) => Send(datagram.ToArray(), datagram.Length);
        public int Send(ReadOnlySpan<byte> datagram, IPEndPoint endPoint) => Send(datagram.ToArray(), datagram.Length, endPoint);
        public int Send(ReadOnlySpan<byte> datagram, string hostname, int port) => Send(datagram.ToArray(), datagram.Length, hostname, port);

        public int Send(byte[] dgram, int bytes, IPEndPoint endPoint)
            => _client.SendTo(dgram, 0, bytes, endPoint);

        public int Send(byte[] dgram, int bytes, string hostname, int port)
            => _client.SendTo(dgram, 0, bytes, new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port));

        public byte[] Receive(ref IPEndPoint remoteEP)
        {
            byte[] buf = new byte[65507];
            EndPoint ep = remoteEP ?? new IPEndPoint(IPAddress.Any, 0);
            int n = _client.ReceiveFrom(buf, 0, buf.Length, ref ep);
            remoteEP = ep as IPEndPoint;
            byte[] trimmed = new byte[n];
            for (int i = 0; i < n; i++) trimmed[i] = buf[i];
            return trimmed;
        }

        public Task<int> SendAsync(byte[] datagram, int bytes)
            => _client.SendToAsync(new ArraySegment<byte>(datagram, 0, bytes), SocketFlags.None, _defaultRemote);
        public Task<int> SendAsync(byte[] datagram, int bytes, IPEndPoint endPoint)
            => _client.SendToAsync(new ArraySegment<byte>(datagram, 0, bytes), SocketFlags.None, endPoint);
        public Task<int> SendAsync(byte[] datagram, int bytes, string hostname, int port)
            => _client.SendToAsync(new ArraySegment<byte>(datagram, 0, bytes), SocketFlags.None, new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port));
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken = default)
            => _client.SendToAsync(datagram, SocketFlags.None, _defaultRemote, cancellationToken);
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, IPEndPoint endPoint, CancellationToken cancellationToken = default)
            => _client.SendToAsync(datagram, SocketFlags.None, endPoint, cancellationToken);
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> datagram, string hostname, int port, CancellationToken cancellationToken = default)
            => _client.SendToAsync(datagram, SocketFlags.None, new IPEndPoint(Dns.GetHostAddresses(hostname)[0], port), cancellationToken);

        public Task<UdpReceiveResult> ReceiveAsync() => ReceiveAsync(CancellationToken.None).AsTask();

        public async ValueTask<UdpReceiveResult> ReceiveAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                throw new OperationCanceledException(cancellationToken);
            byte[] buf = System.Buffers.ArrayPool<byte>.Shared.Rent(65507);
            try
            {
                var res = await _client.ReceiveFromAsync(new Memory<byte>(buf, 0, 65507), SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), cancellationToken).ConfigureAwait(false);
                byte[] trimmed = new byte[res.ReceivedBytes];
                if (res.ReceivedBytes > 0) Array.Copy(buf, 0, trimmed, 0, res.ReceivedBytes);
                return new UdpReceiveResult(trimmed, res.RemoteEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, 0));
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(buf);
            }
        }

        public void Close()
        {
            if (_client != null) { _client.Close(); _client = null; }
        }

        public void Dispose() => Close();
    }
}
