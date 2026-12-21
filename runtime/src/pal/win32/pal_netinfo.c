/*
 * Win32 平台抽象层 - 网络接口信息枚举（System.Net.NetworkInformation）
 * 按需动态加载 iphlpapi.dll（GetAdaptersAddresses），绝对零 CRT、零额外链接库。
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

typedef void*    HMODULE;
typedef uint32_t DWORD;
typedef uint32_t ULONG;
typedef int32_t  BOOL;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage,
    DWORD dwFlags,
    const uint16_t* lpWideCharStr,
    int32_t cchWideChar,
    char* lpMultiByteStr,
    int32_t cbMultiByte,
    const char* lpDefaultChar,
    BOOL* lpUsedDefaultChar);

#define CP_UTF8                      65001U
#define AF_UNSPEC                    0U
#define AF_INET                      2U
#define GAA_FLAG_SKIP_ANYCAST        0x0002U
#define GAA_FLAG_SKIP_MULTICAST      0x0004U
#define GAA_FLAG_SKIP_DNS_SERVER     0x0008U
#define ERROR_SUCCESS                0U
#define ERROR_BUFFER_OVERFLOW        111U
#define MAX_ADAPTER_ADDRESS_LENGTH   8U

typedef struct Win32SockAddr {
    uint16_t sa_family;
    char     sa_data[14];
} Win32SockAddr;

typedef struct Win32SockAddrIn {
    uint16_t sin_family;
    uint16_t sin_port;
    uint32_t sin_addr;
    char     sin_zero[8];
} Win32SockAddrIn;

typedef struct Win32SocketAddress {
    Win32SockAddr* lpSockaddr;
    int32_t        iSockaddrLength;
    int32_t        _pad;
} Win32SocketAddress;

typedef struct Win32IpAdapterUnicastAddress {
    union {
        uint64_t Alignment;
        struct {
            ULONG Length;
            DWORD Flags;
        } s;
    } u;
    struct Win32IpAdapterUnicastAddress* Next;
    Win32SocketAddress                   Address;
    int32_t                              PrefixOrigin;
    int32_t                              SuffixOrigin;
    int32_t                              DadState;
    ULONG                                ValidLifetime;
    ULONG                                PreferredLifetime;
    ULONG                                LeaseLifetime;
    uint8_t                              OnLinkPrefixLength;
} Win32IpAdapterUnicastAddress;

/*
 * 精确对齐 Windows x64 SDK IPTypes.h 中的 IP_ADAPTER_ADDRESSES_LH 布局（直至 ReceiveLinkSpeed）。
 */
typedef struct Win32IpAdapterAddresses {
    union {
        uint64_t Alignment;
        struct {
            ULONG Length;
            ULONG IfIndex;
        } s;
    } u;
    struct Win32IpAdapterAddresses* Next;
    char*                           AdapterName;
    Win32IpAdapterUnicastAddress*   FirstUnicastAddress;
    void*                           FirstAnycastAddress;
    void*                           FirstMulticastAddress;
    void*                           FirstDnsServerAddress;
    uint16_t*                       DnsSuffix;
    uint16_t*                       Description;
    uint16_t*                       FriendlyName;
    uint8_t                         PhysicalAddress[MAX_ADAPTER_ADDRESS_LENGTH];
    ULONG                           PhysicalAddressLength;
    ULONG                           Flags;
    ULONG                           Mtu;
    ULONG                           IfType;
    int32_t                         OperStatus;
    ULONG                           Ipv6IfIndex;
    ULONG                           ZoneIndices[16];
    void*                           FirstPrefix;
    uint64_t                        TransmitLinkSpeed;
    uint64_t                        ReceiveLinkSpeed;
} Win32IpAdapterAddresses;

typedef ULONG (__stdcall *PFN_GetAdaptersAddresses)(
    ULONG Family,
    ULONG Flags,
    void* Reserved,
    Win32IpAdapterAddresses* AdapterAddresses,
    ULONG* SizePointer);

typedef struct IllvmNetInfoSnapshot {
    void*                     rawBuffer;
    Win32IpAdapterAddresses** adapters;
    int32_t                   count;
} IllvmNetInfoSnapshot;

static PFN_GetAdaptersAddresses g_get_adapters_addresses = (PFN_GetAdaptersAddresses)0;
static int32_t                  g_iphlpapi_loaded = 0;

static PFN_GetAdaptersAddresses ensure_iphlpapi_loaded(void) {
    if (__atomic_load_n(&g_iphlpapi_loaded, __ATOMIC_ACQUIRE)) {
        return g_get_adapters_addresses;
    }
    HMODULE mod = LoadLibraryA("iphlpapi.dll");
    PFN_GetAdaptersAddresses fn = (PFN_GetAdaptersAddresses)0;
    if (mod) {
        fn = (PFN_GetAdaptersAddresses)GetProcAddress(mod, "GetAdaptersAddresses");
    }
    g_get_adapters_addresses = fn;
    __atomic_store_n(&g_iphlpapi_loaded, 1, __ATOMIC_RELEASE);
    return fn;
}

static IllvmString* cstr_to_illvm_string(const char* cstr) {
    if (!cstr || cstr[0] == '\0') {
        return illvm_string_alloc(0);
    }
    int32_t len = 0;
    const volatile char* p = cstr;
    while (p[len] != '\0') {
        len++;
    }
    IllvmString* s = illvm_string_alloc(len);
    if (!s) return (IllvmString*)0;
    for (int32_t i = 0; i < len; i++) {
        s->data[i] = cstr[i];
    }
    s->data[len] = '\0';
    return s;
}

static IllvmString* wide_to_illvm_string(const uint16_t* wstr) {
    if (!wstr || wstr[0] == 0) {
        return illvm_string_alloc(0);
    }
    int32_t wlen = 0;
    const volatile uint16_t* wp = wstr;
    while (wp[wlen] != 0) {
        wlen++;
    }
    int32_t utf8Len = WideCharToMultiByte(
        CP_UTF8, 0, wstr, wlen, (char*)0, 0, (const char*)0, (BOOL*)0);
    if (utf8Len <= 0) {
        return illvm_string_alloc(0);
    }
    IllvmString* s = illvm_string_alloc(utf8Len);
    if (!s) return (IllvmString*)0;
    WideCharToMultiByte(
        CP_UTF8, 0, wstr, wlen, s->data, utf8Len, (const char*)0, (BOOL*)0);
    s->data[utf8Len] = '\0';
    return s;
}

static Win32IpAdapterAddresses* get_adapter_at(void* snapshot, int32_t index) {
    if (!snapshot || index < 0) return (Win32IpAdapterAddresses*)0;
    IllvmNetInfoSnapshot* snap = (IllvmNetInfoSnapshot*)snapshot;
    if (index >= snap->count) return (Win32IpAdapterAddresses*)0;
    return snap->adapters[index];
}

void* illvm_netinfo_create_snapshot(void) {
    PFN_GetAdaptersAddresses fn = ensure_iphlpapi_loaded();
    if (!fn) return (void*)0;

    ULONG flags = GAA_FLAG_SKIP_ANYCAST | GAA_FLAG_SKIP_MULTICAST | GAA_FLAG_SKIP_DNS_SERVER;
    ULONG bufSize = 16384U;
    void* buf = (void*)0;
    ULONG ret = ERROR_BUFFER_OVERFLOW;

    for (int32_t attempt = 0; attempt < 4; attempt++) {
        buf = illvm_pal_alloc((size_t)bufSize);
        if (!buf) return (void*)0;

        ret = fn(AF_UNSPEC, flags, (void*)0, (Win32IpAdapterAddresses*)buf, &bufSize);
        if (ret == ERROR_SUCCESS) {
            break;
        }
        illvm_pal_free(buf);
        buf = (void*)0;
        if (ret != ERROR_BUFFER_OVERFLOW || bufSize == 0U) {
            return (void*)0;
        }
    }

    if (ret != ERROR_SUCCESS || !buf) {
        if (buf) illvm_pal_free(buf);
        return (void*)0;
    }

    int32_t count = 0;
    for (Win32IpAdapterAddresses* cur = (Win32IpAdapterAddresses*)buf;
         cur != (Win32IpAdapterAddresses*)0;
         cur = cur->Next) {
        count++;
    }

    IllvmNetInfoSnapshot* snap = (IllvmNetInfoSnapshot*)illvm_pal_alloc(sizeof(IllvmNetInfoSnapshot));
    if (!snap) {
        illvm_pal_free(buf);
        return (void*)0;
    }

    Win32IpAdapterAddresses** list = (Win32IpAdapterAddresses**)0;
    if (count > 0) {
        list = (Win32IpAdapterAddresses**)illvm_pal_alloc((size_t)count * sizeof(Win32IpAdapterAddresses*));
        if (!list) {
            illvm_pal_free(snap);
            illvm_pal_free(buf);
            return (void*)0;
        }
        int32_t idx = 0;
        for (Win32IpAdapterAddresses* cur = (Win32IpAdapterAddresses*)buf;
             cur != (Win32IpAdapterAddresses*)0 && idx < count;
             cur = cur->Next) {
            list[idx++] = cur;
        }
    }

    snap->rawBuffer = buf;
    snap->adapters  = list;
    snap->count     = count;
    return (void*)snap;
}

void illvm_netinfo_free_snapshot(void* snapshot) {
    if (!snapshot) return;
    IllvmNetInfoSnapshot* snap = (IllvmNetInfoSnapshot*)snapshot;
    if (snap->adapters)  illvm_pal_free(snap->adapters);
    if (snap->rawBuffer) illvm_pal_free(snap->rawBuffer);
    illvm_pal_free(snap);
}

int32_t illvm_netinfo_get_count(void* snapshot) {
    if (!snapshot) return 0;
    IllvmNetInfoSnapshot* snap = (IllvmNetInfoSnapshot*)snapshot;
    return snap->count;
}

IllvmString* illvm_netinfo_get_id(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return illvm_string_alloc(0);
    return cstr_to_illvm_string(a->AdapterName);
}

IllvmString* illvm_netinfo_get_name(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return illvm_string_alloc(0);
    return wide_to_illvm_string(a->FriendlyName);
}

IllvmString* illvm_netinfo_get_description(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return illvm_string_alloc(0);
    return wide_to_illvm_string(a->Description);
}

int32_t illvm_netinfo_get_oper_status(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return 4; /* OperationalStatus.Unknown */
    return a->OperStatus;
}

int32_t illvm_netinfo_get_if_type(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return 1; /* NetworkInterfaceType.Unknown */
    return (int32_t)a->IfType;
}

int64_t illvm_netinfo_get_speed(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return 0;
    const ULONG minLen = (ULONG)(offsetof(Win32IpAdapterAddresses, TransmitLinkSpeed) + sizeof(uint64_t));
    if (a->u.s.Length < minLen) return 0;
    return (int64_t)a->TransmitLinkSpeed;
}

IllvmArray* illvm_netinfo_get_mac(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    int32_t len = 0;
    if (a) {
        ULONG rawLen = a->PhysicalAddressLength;
        if (rawLen > MAX_ADAPTER_ADDRESS_LENGTH) rawLen = MAX_ADAPTER_ADDRESS_LENGTH;
        len = (int32_t)rawLen;
    }
    IllvmArray* arr = illvm_array_alloc(len, 1, 0);
    if (!arr) return (IllvmArray*)0;
    if (len > 0 && a) {
        uint8_t* dst = (uint8_t*)(arr + 1);
        for (int32_t i = 0; i < len; i++) {
            dst[i] = a->PhysicalAddress[i];
        }
    }
    return arr;
}

int32_t illvm_netinfo_get_ipv4_count(void* snapshot, int32_t index) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a) return 0;

    int32_t count = 0;
    for (Win32IpAdapterUnicastAddress* ua = a->FirstUnicastAddress;
         ua != (Win32IpAdapterUnicastAddress*)0;
         ua = ua->Next) {
        if (ua->Address.lpSockaddr != (Win32SockAddr*)0 &&
            ua->Address.iSockaddrLength >= (int32_t)sizeof(Win32SockAddrIn) &&
            ua->Address.lpSockaddr->sa_family == AF_INET) {
            count++;
        }
    }
    return count;
}

uint32_t illvm_netinfo_get_ipv4_at(void* snapshot, int32_t index, int32_t addrIndex) {
    Win32IpAdapterAddresses* a = get_adapter_at(snapshot, index);
    if (!a || addrIndex < 0) return 0U;

    int32_t curIdx = 0;
    for (Win32IpAdapterUnicastAddress* ua = a->FirstUnicastAddress;
         ua != (Win32IpAdapterUnicastAddress*)0;
         ua = ua->Next) {
        if (ua->Address.lpSockaddr != (Win32SockAddr*)0 &&
            ua->Address.iSockaddrLength >= (int32_t)sizeof(Win32SockAddrIn) &&
            ua->Address.lpSockaddr->sa_family == AF_INET) {
            if (curIdx == addrIndex) {
                const Win32SockAddrIn* sin = (const Win32SockAddrIn*)ua->Address.lpSockaddr;
                return sin->sin_addr;
            }
            curIdx++;
        }
    }
    return 0U;
}
