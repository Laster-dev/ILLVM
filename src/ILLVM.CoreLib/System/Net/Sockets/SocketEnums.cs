using System.IO;

namespace System.Net.Sockets
{
    public enum AddressFamily
    {
        Unspecified = 0,
        InterNetwork = 2,
        InterNetworkV6 = 23
    }

    public enum SocketType
    {
        Unknown = -1,
        Stream = 1,
        Dgram = 2,
        Raw = 3
    }

    public enum ProtocolType
    {
        Unknown = -1,
        Unspecified = 0,
        Tcp = 6,
        Udp = 17
    }

    public enum SocketShutdown
    {
        Receive = 0,
        Send = 1,
        Both = 2
    }

    public enum SocketOptionLevel
    {
        Socket = 0xFFFF,
        Tcp = 6,
        Udp = 17
    }

    public enum SocketOptionName
    {
        ReuseAddress = 0x0004,
        KeepAlive = 0x0008,
        NoDelay = 1,
        SendTimeout = 0x1005,
        ReceiveTimeout = 0x1006
    }

    /// <summary>发生套接字错误时引发的异常。</summary>
    public class SocketException : IOException
    {
        public int ErrorCode { get; }

        public SocketException() : base("Socket operation failed.") { ErrorCode = 0; }
        public SocketException(int errorCode) : base("Socket error: " + errorCode.ToString()) { ErrorCode = errorCode; }
        public SocketException(string message) : base(message) { ErrorCode = 0; }
    }
}
