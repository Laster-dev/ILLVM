using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace System.Net.NetworkInformation
{
    /// <summary>指定网络接口的类型（对齐 .NET 11 / IANA 接口类型值）。</summary>
    public enum NetworkInterfaceType
    {
        Unknown = 1,
        Ethernet = 6,
        TokenRing = 9,
        Fddi = 15,
        BasicIsdn = 20,
        PrimaryIsdn = 21,
        Ppp = 23,
        Loopback = 24,
        Ethernet3Megabit = 26,
        Slip = 28,
        Atm = 37,
        GenericModem = 48,
        FastEthernetT = 62,
        Isdn = 63,
        FastEthernetFx = 69,
        Wireless80211 = 71,
        AsymmetricDsl = 94,
        RateAdaptDsl = 95,
        SymmetricDsl = 96,
        VeryHighSpeedDsl = 97,
        IPOverAtm = 114,
        GigabitEthernet = 117,
        Tunnel = 131,
        MultiRateSymmetricDsl = 143,
        HighPerformanceSerialBus = 144,
        Wman = 237,
        Wwanpp = 243,
        Wwanpp2 = 244
    }

    /// <summary>指定网络接口的操作状态（对齐 .NET 11 / Win32 IF_OPER_STATUS）。</summary>
    public enum OperationalStatus
    {
        Up = 1,
        Down = 2,
        Testing = 3,
        Unknown = 4,
        Dormant = 5,
        NotPresent = 6,
        LowerLayerDown = 7
    }

    /// <summary>提供网络接口的媒体访问控制 (MAC) 物理地址。</summary>
    public sealed class PhysicalAddress
    {
        private readonly byte[] _address;

        public static readonly PhysicalAddress None = new PhysicalAddress(new byte[0]);

        public PhysicalAddress(byte[] address)
        {
            if (address == null || address.Length == 0)
            {
                _address = new byte[0];
            }
            else
            {
                _address = new byte[address.Length];
                for (int i = 0; i < address.Length; i++)
                {
                    _address[i] = address[i];
                }
            }
        }

        public byte[] GetAddressBytes()
        {
            byte[] copy = new byte[_address.Length];
            for (int i = 0; i < _address.Length; i++)
            {
                copy[i] = _address[i];
            }
            return copy;
        }

        public static PhysicalAddress Parse(string address)
        {
            if (!TryParse(address, out PhysicalAddress result))
            {
                throw new FormatException("An invalid physical address was specified.");
            }
            return result;
        }

        public static bool TryParse(string address, out PhysicalAddress value)
        {
            if (address == null)
            {
                value = None;
                return true;
            }

            if (address.Length == 0)
            {
                value = None;
                return true;
            }

            // 检测分隔符格式：AA-BB-CC-DD-EE-FF、AA:BB:CC:DD:EE:FF、AABB.CCDD.EEFF 或无分隔符 AABBCCDDEEFF
            char sep = '\0';
            int groupLen = 0;
            if (address.Length >= 3 && (address[2] == '-' || address[2] == ':'))
            {
                sep = address[2];
                groupLen = 2;
            }
            else if (address.Length >= 5 && address[4] == '.')
            {
                sep = '.';
                groupLen = 4;
            }

            int hexCount = 0;
            if (sep == '\0')
            {
                if ((address.Length & 1) != 0)
                {
                    value = null;
                    return false;
                }
                hexCount = address.Length;
            }
            else
            {
                int stride = groupLen + 1;
                if ((address.Length + 1) % stride != 0)
                {
                    value = null;
                    return false;
                }
                int groups = (address.Length + 1) / stride;
                hexCount = groups * groupLen;
            }

            byte[] buffer = new byte[hexCount / 2];
            int bufIdx = 0;
            int highNibble = -1;
            int inGroup = 0;

            for (int i = 0; i < address.Length; i++)
            {
                char c = address[i];
                if (sep != '\0' && inGroup == groupLen)
                {
                    if (c != sep)
                    {
                        value = null;
                        return false;
                    }
                    inGroup = 0;
                    continue;
                }

                int nibble = HexVal(c);
                if (nibble < 0)
                {
                    value = null;
                    return false;
                }

                if (highNibble < 0)
                {
                    highNibble = nibble;
                }
                else
                {
                    buffer[bufIdx++] = (byte)((highNibble << 4) | nibble);
                    highNibble = -1;
                }

                if (sep != '\0')
                {
                    inGroup++;
                }
            }

            if (highNibble >= 0 || bufIdx != buffer.Length)
            {
                value = null;
                return false;
            }

            value = new PhysicalAddress(buffer);
            return true;
        }

        private static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            return -1;
        }

        private static char HexChar(int nibble)
        {
            return (char)(nibble < 10 ? ('0' + nibble) : ('A' + (nibble - 10)));
        }

        public bool Equals(PhysicalAddress comparand)
        {
            if (comparand == null) return false;
            if (_address.Length != comparand._address.Length) return false;
            for (int i = 0; i < _address.Length; i++)
            {
                if (_address[i] != comparand._address[i]) return false;
            }
            return true;
        }

        public override int GetHashCode()
        {
            int hash = 17;
            for (int i = 0; i < _address.Length; i++)
            {
                hash = unchecked(hash * 31 + _address[i]);
            }
            return hash;
        }

        public override string ToString()
        {
            if (_address.Length == 0) return string.Empty;
            char[] chars = new char[_address.Length * 2];
            for (int i = 0; i < _address.Length; i++)
            {
                byte b = _address[i];
                chars[i * 2] = HexChar((b >> 4) & 0x0F);
                chars[i * 2 + 1] = HexChar(b & 0x0F);
            }
            return new string(chars);
        }
    }

    /// <summary>提供有关网络接口单播地址的信息。</summary>
    public sealed class UnicastIPAddressInformation
    {
        public IPAddress Address { get; }

        internal UnicastIPAddressInformation(IPAddress address)
        {
            Address = address;
        }
    }

    /// <summary>提供有关支持 IPv4/IPv6 网络接口的 IP 属性信息。</summary>
    public sealed class IPInterfaceProperties
    {
        public List<UnicastIPAddressInformation> UnicastAddresses { get; }

        internal IPInterfaceProperties(List<UnicastIPAddressInformation> unicastAddresses)
        {
            UnicastAddresses = unicastAddresses;
        }
    }

    /// <summary>提供网络接口的配置与统计信息（基于零 CRT Win32 iphlpapi.dll 动态加载 PAL）。</summary>
    public sealed class NetworkInterface
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_create_snapshot")]
        private static extern long NativeCreateSnapshot();

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_free_snapshot")]
        private static extern void NativeFreeSnapshot(long snapshot);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_count")]
        private static extern int NativeGetCount(long snapshot);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_id")]
        private static extern string NativeGetId(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_name")]
        private static extern string NativeGetName(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_description")]
        private static extern string NativeGetDescription(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_oper_status")]
        private static extern int NativeGetOperStatus(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_if_type")]
        private static extern int NativeGetIfType(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_speed")]
        private static extern long NativeGetSpeed(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_mac")]
        private static extern byte[] NativeGetMac(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_ipv4_count")]
        private static extern int NativeGetIpv4Count(long snapshot, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_netinfo_get_ipv4_at")]
        private static extern uint NativeGetIpv4At(long snapshot, int index, int addrIndex);

        private readonly PhysicalAddress _physicalAddress;
        private readonly IPInterfaceProperties _ipProperties;

        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public NetworkInterfaceType NetworkInterfaceType { get; }
        public OperationalStatus OperationalStatus { get; }
        public long Speed { get; }

        private NetworkInterface(
            string id,
            string name,
            string description,
            NetworkInterfaceType interfaceType,
            OperationalStatus operationalStatus,
            long speed,
            PhysicalAddress physicalAddress,
            IPInterfaceProperties ipProperties)
        {
            Id = id;
            Name = name;
            Description = description;
            NetworkInterfaceType = interfaceType;
            OperationalStatus = operationalStatus;
            Speed = speed;
            _physicalAddress = physicalAddress;
            _ipProperties = ipProperties;
        }

        public PhysicalAddress GetPhysicalAddress() => _physicalAddress;

        public IPInterfaceProperties GetIPProperties() => _ipProperties;

        public static NetworkInterface[] GetAllNetworkInterfaces()
        {
            long snapshot = NativeCreateSnapshot();
            if (snapshot == 0)
            {
                return new NetworkInterface[0];
            }

            try
            {
                int count = NativeGetCount(snapshot);
                if (count <= 0)
                {
                    return new NetworkInterface[0];
                }

                NetworkInterface[] result = new NetworkInterface[count];
                for (int i = 0; i < count; i++)
                {
                    string id = NativeGetId(snapshot, i) ?? string.Empty;
                    string name = NativeGetName(snapshot, i) ?? string.Empty;
                    string description = NativeGetDescription(snapshot, i) ?? string.Empty;
                    NetworkInterfaceType ifType = (NetworkInterfaceType)NativeGetIfType(snapshot, i);
                    OperationalStatus operStatus = (OperationalStatus)NativeGetOperStatus(snapshot, i);
                    long speed = NativeGetSpeed(snapshot, i);

                    byte[] macBytes = NativeGetMac(snapshot, i);
                    PhysicalAddress mac = (macBytes != null && macBytes.Length > 0)
                        ? new PhysicalAddress(macBytes)
                        : PhysicalAddress.None;

                    int ipv4Count = NativeGetIpv4Count(snapshot, i);
                    List<UnicastIPAddressInformation> unicast = new List<UnicastIPAddressInformation>(ipv4Count);
                    for (int j = 0; j < ipv4Count; j++)
                    {
                        uint ipv4Net = NativeGetIpv4At(snapshot, i, j);
                        unicast.Add(new UnicastIPAddressInformation(new IPAddress(ipv4Net)));
                    }

                    result[i] = new NetworkInterface(
                        id,
                        name,
                        description,
                        ifType,
                        operStatus,
                        speed,
                        mac,
                        new IPInterfaceProperties(unicast));
                }

                return result;
            }
            finally
            {
                NativeFreeSnapshot(snapshot);
            }
        }

        public static bool GetIsNetworkAvailable()
        {
            NetworkInterface[] interfaces = GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface ni = interfaces[i];
                if (ni.OperationalStatus == OperationalStatus.Up &&
                    ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
