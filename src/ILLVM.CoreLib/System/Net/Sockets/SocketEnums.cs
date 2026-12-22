using System.IO;

namespace System.Net.Sockets
{
    public enum AddressFamily
    {
        Unknown = -1,
        Unspecified = 0,
        Unix = 1,
        InterNetwork = 2,
        ImpLink = 3,
        Pup = 4,
        Chaos = 5,
        NS = 6,
        Ipx = 6,
        Iso = 7,
        Osi = 7,
        Ecma = 8,
        DataKit = 9,
        Ccitt = 10,
        Sna = 11,
        DecNet = 12,
        DataLink = 13,
        Lat = 14,
        HyperChannel = 15,
        AppleTalk = 16,
        NetBios = 17,
        VoiceView = 18,
        FireFox = 19,
        Banyan = 21,
        Atm = 22,
        InterNetworkV6 = 23,
        Cluster = 24,
        Ieee12844 = 25,
        Irda = 26,
        NetworkDesigners = 28,
        Max = 29,
        Packet = 65536,
        ControllerAreaNetwork = 65537
    }

    public enum SocketType
    {
        Unknown = -1,
        Stream = 1,
        Dgram = 2,
        Raw = 3,
        Rdm = 4,
        Seqpacket = 5
    }

    public enum ProtocolType
    {
        Unknown = -1,
        Unspecified = 0,
        IP = 0,
        IPv6HopByHopOptions = 0,
        Icmp = 1,
        Igmp = 2,
        Ggp = 3,
        IPv4 = 4,
        Tcp = 6,
        Pup = 12,
        Udp = 17,
        Idp = 22,
        IPv6 = 41,
        IPv6RoutingHeader = 43,
        IPv6FragmentHeader = 44,
        IPSecEncapsulatingSecurityPayload = 50,
        IPSecAuthenticationHeader = 51,
        IcmpV6 = 58,
        IPv6NoNextHeader = 59,
        IPv6DestinationOptions = 60,
        ND = 77,
        Raw = 255,
        Ipx = 1000,
        Spx = 1256,
        SpxII = 1257
    }

    public enum SocketShutdown
    {
        Receive = 0,
        Send = 1,
        Both = 2
    }

    public enum SocketOptionLevel
    {
        IP = 0,
        Tcp = 6,
        Udp = 17,
        IPv6 = 41,
        Socket = 0xFFFF
    }

    public enum SocketOptionName
    {
        Debug = 0x0001,
        AcceptConnection = 0x0002,
        ReuseAddress = 0x0004,
        KeepAlive = 0x0008,
        DontRoute = 0x0010,
        Broadcast = 0x0020,
        UseLoopback = 0x0040,
        Linger = 0x0080,
        OutOfBandInline = 0x0100,
        DontLinger = ~Linger,
        ExclusiveAddressUse = ~ReuseAddress,
        SendBuffer = 0x1001,
        ReceiveBuffer = 0x1002,
        SendLowWater = 0x1003,
        ReceiveLowWater = 0x1004,
        SendTimeout = 0x1005,
        ReceiveTimeout = 0x1006,
        Error = 0x1007,
        Type = 0x1008,
        ReuseUnicastPort = 12295,
        MaxConnections = 2147483647,
        UpdateAcceptContext = 28683,
        UpdateConnectContext = 28688,

        // IP / IPv6 / TCP / UDP
        IPOptions = 1,
        NoChecksum = 1,
        NoDelay = 1,
        BsdUrgent = 2,
        Expedited = 2,
        HeaderIncluded = 2,
        TcpKeepAliveTime = 3,
        TypeOfService = 3,
        IPTimeToLive = 4,
        IpTimeToLive = 4,
        MulticastInterface = 9,
        MulticastTimeToLive = 10,
        MulticastLoopback = 11,
        AddMembership = 12,
        DropMembership = 13,
        DontFragment = 14,
        AddSourceMembership = 15,
        FastOpen = 15,
        DropSourceMembership = 16,
        TcpKeepAliveRetryCount = 16,
        BlockSource = 17,
        TcpKeepAliveInterval = 17,
        UnblockSource = 18,
        PacketInformation = 19,
        ChecksumCoverage = 20,
        HopLimit = 21,
        IPProtectionLevel = 23,
        IPv6Only = 27
    }

    public enum SelectMode
    {
        SelectRead = 0,
        SelectWrite = 1,
        SelectError = 2
    }

    public enum SocketError
    {
        Success = 0,
        SocketError = -1,
        Interrupted = 10004,
        AccessDenied = 10013,
        Fault = 10014,
        InvalidArgument = 10022,
        TooManyOpenSockets = 10024,
        WouldBlock = 10035,
        InProgress = 10036,
        AlreadyInProgress = 10037,
        NotSocket = 10038,
        DestinationAddressRequired = 10039,
        MessageSize = 10040,
        ProtocolType = 10041,
        ProtocolOption = 10042,
        ProtocolNotSupported = 10043,
        SocketNotSupported = 10044,
        OperationNotSupported = 10045,
        ProtocolFamilyNotSupported = 10046,
        AddressFamilyNotSupported = 10047,
        AddressAlreadyInUse = 10048,
        AddressNotAvailable = 10049,
        NetworkDown = 10050,
        NetworkUnreachable = 10051,
        NetworkReset = 10052,
        ConnectionAborted = 10053,
        ConnectionReset = 10054,
        NoBufferSpaceAvailable = 10055,
        IsConnected = 10056,
        NotConnected = 10057,
        Shutdown = 10058,
        TimedOut = 10060,
        ConnectionRefused = 10061,
        HostDown = 10064,
        HostUnreachable = 10065,
        ProcessLimit = 10067,
        SystemNotReady = 10091,
        VersionNotSupported = 10092,
        NotInitialized = 10093,
        Disconnecting = 10101,
        TypeNotFound = 10109,
        HostNotFound = 11001,
        TryAgain = 11002,
        NoRecovery = 11003,
        NoData = 11004,
        OperationAborted = 995,
        IOPending = 997
    }

    /// <summary>发生套接字错误时引发的异常。</summary>
    public class SocketException : IOException
    {
        public int ErrorCode { get; }
        public int NativeErrorCode => ErrorCode;
        public SocketError SocketErrorCode => (SocketError)ErrorCode;

        public SocketException() : base("Socket operation failed.") { ErrorCode = 0; }
        public SocketException(int errorCode) : base("Socket error: " + errorCode.ToString()) { ErrorCode = errorCode; }
        public SocketException(int errorCode, string message) : base(message) { ErrorCode = errorCode; }
        public SocketException(SocketError errorCode) : this((int)errorCode) { }
        public SocketException(SocketError errorCode, string message) : base(message) { ErrorCode = (int)errorCode; }
        public SocketException(string message) : base(message) { ErrorCode = 0; }

        public override string Message => base.Message;
    }

    public enum ConnectAlgorithm
    {
        Default = 0,
        Parallel = 1
    }

    public enum IOControlCode : long
    {
        AsyncIO = 2147772029,
        NonBlockingIO = 2147772030,
        DataToRead = 1074030207,
        OobDataRead = 1074033415,
        AssociateHandle = 2281701377,
        EnableCircularQueuing = 671088642,
        Flush = 671088644,
        GetBroadcastAddress = 1207959557,
        GetExtensionFunctionPointer = 3355443206,
        GetQos = 3355443207,
        GetGroupQos = 3355443208,
        KeepAliveValues = 2550136836,
        MultipointLoopback = 2281701385,
        MulticastScope = 2281701386,
        SetQos = 2281701387,
        SetGroupQos = 2281701388,
        TranslateHandle = 3355443213,
        RoutingInterfaceQuery = 3355443220,
        RoutingInterfaceChange = 2281701397,
        AddressListQuery = 1207959574,
        AddressListChange = 671088663,
        QueryTargetPnpHandle = 1207959576,
        NamespaceChange = 2281701401,
        AddressListSort = 3355443225,
        ReceiveAll = 2550136833,
        ReceiveAllMulticast = 2550136834,
        ReceiveAllIgmpMulticast = 2550136835,
        AbsorbRouterAlert = 2550136837,
        UnicastInterface = 2550136838,
        LimitBroadcasts = 2550136839,
        BindToInterface = 2550136840,
        MulticastInterface = 2550136841,
        AddMulticastGroupOnInterface = 2550136842,
        DeleteMulticastGroupFromInterface = 2550136843
    }

    public enum IPProtectionLevel
    {
        Unspecified = -1,
        Unrestricted = 10,
        EdgeRestricted = 20,
        Restricted = 30
    }

    public enum ProtocolFamily
    {
        Unknown = -1,
        Unspecified = 0,
        Unix = 1,
        InterNetwork = 2,
        ImpLink = 3,
        Pup = 4,
        Chaos = 5,
        NS = 6,
        Ipx = 6,
        Iso = 7,
        Osi = 7,
        Ecma = 8,
        DataKit = 9,
        Ccitt = 10,
        Sna = 11,
        DecNet = 12,
        DataLink = 13,
        Lat = 14,
        HyperChannel = 15,
        AppleTalk = 16,
        NetBios = 17,
        VoiceView = 18,
        FireFox = 19,
        Banyan = 21,
        Atm = 22,
        InterNetworkV6 = 23,
        Cluster = 24,
        Ieee12844 = 25,
        Irda = 26,
        NetworkDesigners = 28,
        Max = 29,
        Packet = 65536,
        ControllerAreaNetwork = 65537
    }

    public enum SocketAsyncOperation
    {
        None = 0,
        Accept = 1,
        Connect = 2,
        Disconnect = 3,
        Receive = 4,
        ReceiveFrom = 5,
        ReceiveMessageFrom = 6,
        Send = 7,
        SendPackets = 8,
        SendTo = 9
    }

    [Flags]
    public enum SocketFlags
    {
        None = 0,
        OutOfBand = 1,
        Peek = 2,
        DontRoute = 4,
        Truncated = 256,
        ControlDataTruncated = 512,
        Broadcast = 1024,
        Multicast = 2048,
        Partial = 32768
    }

    [Flags]
    public enum SocketInformationOptions
    {
        NonBlocking = 1,
        Connected = 2,
        Listening = 4,
        UseOnlyOverlappedIO = 8
    }

    [Flags]
    public enum TransmitFileOptions
    {
        UseDefaultWorkerThread = 0,
        Disconnect = 1,
        ReuseSocket = 2,
        WriteBehind = 4,
        UseSystemThread = 16,
        UseKernelApc = 32
    }
}
