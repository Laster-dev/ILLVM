/*
 * Win32 平台抽象层 - Winsock2 TCP 套接字实现（按需链接 ws2_32.lib，零 CRT）
 */
#include "illvm/pal.h"

#pragma comment(lib, "ws2_32")

typedef uintptr_t SOCKET;
#define INVALID_SOCKET ((SOCKET)(~0))
#define AF_INET        2
#define SOCK_STREAM    1
#define IPPROTO_TCP    6
#define SOL_SOCKET     0xFFFF
#define SO_REUSEADDR   0x0004

typedef struct Win32SockAddrIn {
    int16_t  sin_family;
    uint16_t sin_port;
    uint32_t sin_addr;
    char     sin_zero[8];
} Win32SockAddrIn;

typedef struct Win32WsaData {
    uint16_t wVersion;
    uint16_t wHighVersion;
    uint16_t iMaxSockets;
    uint16_t iMaxUdpDg;
    char*    lpVendorInfo;
    char     szDescription[257];
    char     szSystemStatus[129];
} Win32WsaData;

extern void* memset(void* dst, int val, size_t count);

__declspec(dllimport) int      __stdcall WSAStartup(uint16_t wVersionRequired, Win32WsaData* lpWSAData);
__declspec(dllimport) SOCKET   __stdcall socket(int af, int type, int protocol);
__declspec(dllimport) int      __stdcall setsockopt(SOCKET s, int level, int optname, const char* optval, int optlen);
__declspec(dllimport) int      __stdcall bind(SOCKET s, const void* name, int namelen);
__declspec(dllimport) int      __stdcall listen(SOCKET s, int backlog);
__declspec(dllimport) SOCKET   __stdcall accept(SOCKET s, void* addr, int* addrlen);
__declspec(dllimport) int      __stdcall connect(SOCKET s, const void* name, int namelen);
__declspec(dllimport) int      __stdcall send(SOCKET s, const char* buf, int len, int flags);
__declspec(dllimport) int      __stdcall recv(SOCKET s, char* buf, int len, int flags);
__declspec(dllimport) int      __stdcall closesocket(SOCKET s);
typedef struct Win32HostEnt {
    char*  h_name;
    char** h_aliases;
    short  h_addrtype;
    short  h_length;
    char** h_addr_list;
} Win32HostEnt;

__declspec(dllimport) int      __stdcall sendto(SOCKET s, const char* buf, int len, int flags, const void* to, int tolen);
__declspec(dllimport) int      __stdcall recvfrom(SOCKET s, char* buf, int len, int flags, void* from, int* fromlen);
__declspec(dllimport) int      __stdcall shutdown(SOCKET s, int how);
__declspec(dllimport) int      __stdcall WSAGetLastError(void);
__declspec(dllimport) uint16_t __stdcall ntohs(uint16_t netshort);
__declspec(dllimport) uint16_t __stdcall htons(uint16_t hostshort);
__declspec(dllimport) uint32_t __stdcall inet_addr(const char* cp);
__declspec(dllimport) Win32HostEnt* __stdcall gethostbyname(const char* name);
__declspec(dllimport) int      __stdcall gethostname(char* name, int namelen);

static int32_t g_wsa_inited = 0;

static void ensure_wsa(void) {
    if (__atomic_load_n(&g_wsa_inited, __ATOMIC_ACQUIRE)) return;
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_wsa_inited, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        Win32WsaData wsa;
        memset(&wsa, 0, sizeof(wsa));
        WSAStartup(0x0202, &wsa);
    }
}

int64_t illvm_pal_tcp_listen(int32_t port) {
    ensure_wsa();
    SOCKET s = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
    if (s == INVALID_SOCKET) return -1;

    int32_t reuse = 1;
    setsockopt(s, SOL_SOCKET, SO_REUSEADDR, (const char*)&reuse, (int)sizeof(reuse));

    Win32SockAddrIn addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr = inet_addr("127.0.0.1");

    if (bind(s, &addr, (int)sizeof(addr)) != 0 || listen(s, 16) != 0) {
        closesocket(s);
        return -1;
    }
    return (int64_t)s;
}

int64_t illvm_pal_tcp_accept(int64_t listen_sock) {
    if (listen_sock < 0) return -1;
    SOCKET client = accept((SOCKET)listen_sock, (void*)0, (int*)0);
    return client == INVALID_SOCKET ? -1 : (int64_t)client;
}

int64_t illvm_pal_tcp_connect(const char* ipv4, int32_t port) {
    ensure_wsa();
    if (!ipv4) return -1;
    SOCKET s = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP);
    if (s == INVALID_SOCKET) return -1;

    Win32SockAddrIn addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr = inet_addr(ipv4);

    if (connect(s, &addr, (int)sizeof(addr)) != 0) {
        closesocket(s);
        return -1;
    }
    return (int64_t)s;
}

int32_t illvm_pal_tcp_send(int64_t sock, const void* data, int32_t length) {
    if (sock < 0 || !data || length <= 0) return 0;
    return (int32_t)send((SOCKET)sock, (const char*)data, length, 0);
}

int32_t illvm_pal_tcp_recv(int64_t sock, void* buffer, int32_t max_length) {
    if (sock < 0 || !buffer || max_length <= 0) return 0;
    return (int32_t)recv((SOCKET)sock, (char*)buffer, max_length, 0);
}

void illvm_pal_tcp_close(int64_t sock) {
    if (sock >= 0) closesocket((SOCKET)sock);
}

int64_t illvm_pal_sock_create(int32_t af, int32_t type, int32_t protocol) {
    ensure_wsa();
    SOCKET s = socket(af, type, protocol);
    return s == INVALID_SOCKET ? -1 : (int64_t)s;
}

__declspec(dllimport) int __stdcall getsockname(SOCKET s, void* name, int* namelen);

int32_t illvm_pal_sock_get_local_v4(int64_t sock, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0) return 0;
    Win32SockAddrIn addr;
    int addrlen = (int)sizeof(addr);
    memset(&addr, 0, sizeof(addr));
    if (getsockname((SOCKET)sock, &addr, &addrlen) != 0) return 0;
    if (out_ip_net) *out_ip_net = addr.sin_addr;
    if (out_port) *out_port = (int32_t)ntohs(addr.sin_port);
    return 1;
}

int32_t illvm_pal_sock_bind_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return -1;
    Win32SockAddrIn addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr = ip_net;
    return bind((SOCKET)sock, &addr, (int)sizeof(addr)) == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_listen(int64_t sock, int32_t backlog) {
    if (sock < 0) return 0;
    return listen((SOCKET)sock, backlog) == 0 ? 1 : 0;
}

int64_t illvm_pal_sock_accept(int64_t sock, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0) return -1;
    Win32SockAddrIn addr;
    int len = (int)sizeof(addr);
    memset(&addr, 0, sizeof(addr));
    SOCKET client = accept((SOCKET)sock, &addr, &len);
    if (client == INVALID_SOCKET) return -1;
    if (out_ip_net) *out_ip_net = addr.sin_addr;
    if (out_port)   *out_port = (int32_t)ntohs(addr.sin_port);
    return (int64_t)client;
}

int32_t illvm_pal_sock_connect_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return 0;
    Win32SockAddrIn addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr = ip_net;
    return connect((SOCKET)sock, &addr, (int)sizeof(addr)) == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_sendto_v4(int64_t sock, const void* data, int32_t len, uint32_t ip_net, int32_t port) {
    if (sock < 0 || !data || len <= 0) return 0;
    Win32SockAddrIn addr;
    memset(&addr, 0, sizeof(addr));
    addr.sin_family = AF_INET;
    addr.sin_port = htons((uint16_t)port);
    addr.sin_addr = ip_net;
    return (int32_t)sendto((SOCKET)sock, (const char*)data, len, 0, &addr, (int)sizeof(addr));
}

int32_t illvm_pal_sock_recvfrom_v4(int64_t sock, void* buf, int32_t max_len, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0 || !buf || max_len <= 0) return 0;
    Win32SockAddrIn addr;
    int len = (int)sizeof(addr);
    memset(&addr, 0, sizeof(addr));
    int n = recvfrom((SOCKET)sock, (char*)buf, max_len, 0, &addr, &len);
    if (n >= 0) {
        if (out_ip_net) *out_ip_net = addr.sin_addr;
        if (out_port)   *out_port = (int32_t)ntohs(addr.sin_port);
    }
    return (int32_t)n;
}

int32_t illvm_pal_sock_shutdown(int64_t sock, int32_t how) {
    if (sock < 0) return 0;
    return shutdown((SOCKET)sock, how) == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_set_opt_int(int64_t sock, int32_t level, int32_t optname, int32_t value) {
    if (sock < 0) return 0;
    return setsockopt((SOCKET)sock, level, optname, (const char*)&value, (int)sizeof(value)) == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_last_error(void) {
    return (int32_t)WSAGetLastError();
}

int32_t illvm_pal_dns_resolve_v4(const char* host, uint32_t* out_ip_net) {
    ensure_wsa();
    if (!host || !out_ip_net) return 0;
    uint32_t direct = inet_addr(host);
    if (direct != 0xFFFFFFFFu) {
        *out_ip_net = direct;
        return 1;
    }
    Win32HostEnt* he = gethostbyname(host);
    if (!he || !he->h_addr_list || !he->h_addr_list[0]) return 0;
    const uint8_t* b = (const uint8_t*)he->h_addr_list[0];
    *out_ip_net = (uint32_t)b[0] | ((uint32_t)b[1] << 8) | ((uint32_t)b[2] << 16) | ((uint32_t)b[3] << 24);
    return 1;
}

int32_t illvm_pal_dns_get_hostname(char* buf, int32_t cap) {
    ensure_wsa();
    if (!buf || cap <= 0) return 0;
    return gethostname(buf, cap) == 0 ? 1 : 0;
}
