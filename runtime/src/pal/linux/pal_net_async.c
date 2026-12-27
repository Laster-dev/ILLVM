/*
 * Linux 平台抽象层 - 原生套接字、零 CRT DNS 与 epoll + eventfd 异步 IO（零 CRT）
 */
#include "illvm/pal.h"
#include "illvm/pal_async.h"
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "linux_syscall.h"

static volatile int32_t g_last_sock_err = 0;

static void set_sock_err(int64_t r) {
    if (r < 0) __atomic_store_n(&g_last_sock_err, (int32_t)(-r), __ATOMIC_RELAXED);
    else       __atomic_store_n(&g_last_sock_err, 0, __ATOMIC_RELAXED);
}

static int32_t parse_ipv4(const char* s, uint32_t* out_net) {
    if (!s || !out_net) return 0;
    uint32_t parts[4] = { 0, 0, 0, 0 };
    int idx = 0;
    const char* p = s;
    while (*p && idx < 4) {
        if (*p < '0' || *p > '9') return 0;
        uint32_t v = 0;
        while (*p >= '0' && *p <= '9') {
            v = v * 10u + (uint32_t)(*p - '0');
            if (v > 255u) return 0;
            p++;
        }
        parts[idx++] = v;
        if (*p == '.') p++;
        else if (*p != '\0') return 0;
    }
    if (idx != 4 || *p != '\0') return 0;
    *out_net = parts[0] | (parts[1] << 8) | (parts[2] << 16) | (parts[3] << 24);
    return 1;
}

static int32_t translate_sockopt_level(int32_t level) {
    if (level == 0xFFFF) return LINUX_SOL_SOCKET; /* Win32 SOL_SOCKET -> Linux SOL_SOCKET */
    return level;
}

static int32_t translate_sockopt_name(int32_t level, int32_t optname) {
    if (level == LINUX_SOL_SOCKET) {
        if (optname == 0x0004) return LINUX_SO_REUSEADDR;
        if (optname == 0x0008) return LINUX_SO_KEEPALIVE;
        if (optname == 0x0020) return LINUX_SO_BROADCAST;
        if (optname == 0x1001) return LINUX_SO_SNDBUF;
        if (optname == 0x1002) return LINUX_SO_RCVBUF;
        if (optname == 0x1005) return LINUX_SO_SNDTIMEO;
        if (optname == 0x1006) return LINUX_SO_RCVTIMEO;
        if (optname == 0x1007) return LINUX_SO_ERROR;
    }
    return optname;
}

/* ======================== 基础 TCP / 套接字接口 ======================== */

int64_t illvm_pal_tcp_listen(int32_t port) {
    int64_t fd = illvm_syscall3(LINUX_SYS_socket, LINUX_AF_INET, LINUX_SOCK_STREAM | LINUX_SOCK_CLOEXEC, LINUX_IPPROTO_TCP);
    if (fd < 0) { set_sock_err(fd); return -1; }
    int32_t reuse = 1;
    illvm_syscall5(LINUX_SYS_setsockopt, fd, LINUX_SOL_SOCKET, LINUX_SO_REUSEADDR,
                   (int64_t)(uintptr_t)&reuse, (int64_t)sizeof(reuse));
    struct linux_sockaddr_in addr;
    illvm_linux_memset(&addr, 0, sizeof(addr));
    addr.sin_family = LINUX_AF_INET;
    addr.sin_port = illvm_linux_htons((uint16_t)port);
    addr.sin_addr = 0x0100007Fu; /* 127.0.0.1 */
    if (illvm_syscall3(LINUX_SYS_bind, fd, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr)) < 0 ||
        illvm_syscall2(LINUX_SYS_listen, fd, 16) < 0) {
        illvm_syscall1(LINUX_SYS_close, fd);
        return -1;
    }
    return fd;
}

int64_t illvm_pal_tcp_accept(int64_t listen_sock) {
    if (listen_sock < 0) return -1;
    int64_t c = illvm_syscall4(LINUX_SYS_accept4, listen_sock, 0, 0, LINUX_SOCK_CLOEXEC);
    set_sock_err(c);
    return c < 0 ? -1 : c;
}

int64_t illvm_pal_tcp_connect(const char* ipv4, int32_t port) {
    uint32_t ip = 0;
    if (!parse_ipv4(ipv4, &ip)) return -1;
    int64_t fd = illvm_syscall3(LINUX_SYS_socket, LINUX_AF_INET, LINUX_SOCK_STREAM | LINUX_SOCK_CLOEXEC, LINUX_IPPROTO_TCP);
    if (fd < 0) { set_sock_err(fd); return -1; }
    struct linux_sockaddr_in addr;
    illvm_linux_memset(&addr, 0, sizeof(addr));
    addr.sin_family = LINUX_AF_INET;
    addr.sin_port = illvm_linux_htons((uint16_t)port);
    addr.sin_addr = ip;
    int64_t r = illvm_syscall3(LINUX_SYS_connect, fd, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    if (r < 0) { set_sock_err(r); illvm_syscall1(LINUX_SYS_close, fd); return -1; }
    return fd;
}

int32_t illvm_pal_tcp_send(int64_t sock, const void* data, int32_t length) {
    if (sock < 0 || !data || length <= 0) return 0;
    int64_t r = illvm_syscall6(LINUX_SYS_sendto, sock, (int64_t)(uintptr_t)data, (int64_t)length, 0x4000 /* MSG_NOSIGNAL */, 0, 0);
    set_sock_err(r);
    return r < 0 ? -1 : (int32_t)r;
}

int32_t illvm_pal_tcp_recv(int64_t sock, void* buffer, int32_t max_length) {
    if (sock < 0 || !buffer || max_length <= 0) return 0;
    int64_t r = illvm_syscall6(LINUX_SYS_recvfrom, sock, (int64_t)(uintptr_t)buffer, (int64_t)max_length, 0, 0, 0);
    set_sock_err(r);
    return r < 0 ? -1 : (int32_t)r;
}

void illvm_pal_tcp_close(int64_t sock) {
    if (sock >= 0) illvm_syscall1(LINUX_SYS_close, sock);
}

int64_t illvm_pal_sock_create(int32_t af, int32_t type, int32_t protocol) {
    int64_t fd = illvm_syscall3(LINUX_SYS_socket, af, type | LINUX_SOCK_CLOEXEC, protocol);
    set_sock_err(fd);
    return fd < 0 ? -1 : fd;
}

int32_t illvm_pal_sock_bind_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return -1;
    struct linux_sockaddr_in addr;
    illvm_linux_memset(&addr, 0, sizeof(addr));
    addr.sin_family = LINUX_AF_INET;
    addr.sin_port = illvm_linux_htons((uint16_t)port);
    addr.sin_addr = ip_net;
    int64_t r = illvm_syscall3(LINUX_SYS_bind, sock, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    set_sock_err(r);
    return r == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_listen(int64_t sock, int32_t backlog) {
    if (sock < 0) return 0;
    int64_t r = illvm_syscall2(LINUX_SYS_listen, sock, backlog);
    set_sock_err(r);
    return r == 0 ? 1 : 0;
}

int64_t illvm_pal_sock_accept(int64_t sock, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0) return -1;
    struct linux_sockaddr_in addr;
    uint32_t len = (uint32_t)sizeof(addr);
    illvm_linux_memset(&addr, 0, sizeof(addr));
    int64_t c = illvm_syscall4(LINUX_SYS_accept4, sock, (int64_t)(uintptr_t)&addr, (int64_t)(uintptr_t)&len, LINUX_SOCK_CLOEXEC);
    set_sock_err(c);
    if (c < 0) return -1;
    if (out_ip_net) *out_ip_net = addr.sin_addr;
    if (out_port)   *out_port = (int32_t)illvm_linux_ntohs(addr.sin_port);
    return c;
}

int32_t illvm_pal_sock_connect_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return 0;
    struct linux_sockaddr_in addr;
    illvm_linux_memset(&addr, 0, sizeof(addr));
    addr.sin_family = LINUX_AF_INET;
    addr.sin_port = illvm_linux_htons((uint16_t)port);
    addr.sin_addr = ip_net;
    int64_t r = illvm_syscall3(LINUX_SYS_connect, sock, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    set_sock_err(r);
    return r == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_sendto_v4(int64_t sock, const void* data, int32_t len, uint32_t ip_net, int32_t port) {
    if (sock < 0 || !data || len <= 0) return 0;
    struct linux_sockaddr_in addr;
    illvm_linux_memset(&addr, 0, sizeof(addr));
    addr.sin_family = LINUX_AF_INET;
    addr.sin_port = illvm_linux_htons((uint16_t)port);
    addr.sin_addr = ip_net;
    int64_t r = illvm_syscall6(LINUX_SYS_sendto, sock, (int64_t)(uintptr_t)data, (int64_t)len,
                               0x4000, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    set_sock_err(r);
    return r < 0 ? -1 : (int32_t)r;
}

int32_t illvm_pal_sock_recvfrom_v4(int64_t sock, void* buf, int32_t max_len, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0 || !buf || max_len <= 0) return 0;
    struct linux_sockaddr_in addr;
    uint32_t len = (uint32_t)sizeof(addr);
    illvm_linux_memset(&addr, 0, sizeof(addr));
    int64_t r = illvm_syscall6(LINUX_SYS_recvfrom, sock, (int64_t)(uintptr_t)buf, (int64_t)max_len,
                               0, (int64_t)(uintptr_t)&addr, (int64_t)(uintptr_t)&len);
    set_sock_err(r);
    if (r >= 0) {
        if (out_ip_net) *out_ip_net = addr.sin_addr;
        if (out_port)   *out_port = (int32_t)illvm_linux_ntohs(addr.sin_port);
    }
    return r < 0 ? -1 : (int32_t)r;
}

int32_t illvm_pal_sock_shutdown(int64_t sock, int32_t how) {
    if (sock < 0) return 0;
    int64_t r = illvm_syscall2(LINUX_SYS_shutdown, sock, how);
    set_sock_err(r);
    return r == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_set_opt_int(int64_t sock, int32_t level, int32_t optname, int32_t value) {
    if (sock < 0) return 0;
    int32_t lv = translate_sockopt_level(level);
    int32_t on = translate_sockopt_name(lv, optname);
    if (lv == LINUX_SOL_SOCKET && (on == LINUX_SO_RCVTIMEO || on == LINUX_SO_SNDTIMEO)) {
        struct linux_timeval tv;
        tv.tv_sec = value / 1000;
        tv.tv_usec = (value % 1000) * 1000;
        int64_t r = illvm_syscall5(LINUX_SYS_setsockopt, sock, lv, on, (int64_t)(uintptr_t)&tv, (int64_t)sizeof(tv));
        set_sock_err(r);
        return r == 0 ? 1 : 0;
    }
    int64_t r = illvm_syscall5(LINUX_SYS_setsockopt, sock, lv, on, (int64_t)(uintptr_t)&value, (int64_t)sizeof(value));
    set_sock_err(r);
    return r == 0 ? 1 : 0;
}

int32_t illvm_pal_sock_last_error(void) {
    return __atomic_load_n(&g_last_sock_err, __ATOMIC_RELAXED);
}

/* ======================== 零 CRT DNS（/etc/hosts + UDP A 记录查询） ======================== */

static int32_t ascii_eq_ci(const char* a, const char* b) {
    while (*a && *b) {
        char ca = *a, cb = *b;
        if (ca >= 'A' && ca <= 'Z') ca = (char)(ca + 32);
        if (cb >= 'A' && cb <= 'Z') cb = (char)(cb + 32);
        if (ca != cb) return 0;
        a++; b++;
    }
    return *a == *b;
}

static int32_t lookup_etc_hosts(const char* host, uint32_t* out_ip) {
    int64_t fd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)"/etc/hosts", LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
    if (fd < 0) return 0;
    char buf[8192];
    int64_t n = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)sizeof(buf) - 1);
    illvm_syscall1(LINUX_SYS_close, fd);
    if (n <= 0) return 0;
    buf[n] = '\0';

    const char* p = buf;
    while (*p) {
        while (*p == ' ' || *p == '\t') p++;
        if (*p == '#' || *p == '\n' || *p == '\r') {
            while (*p && *p != '\n') p++;
            if (*p == '\n') p++;
            continue;
        }
        char ip_tok[64];
        int il = 0;
        while (*p && *p != ' ' && *p != '\t' && *p != '\n' && *p != '\r' && il < 63) ip_tok[il++] = *p++;
        ip_tok[il] = '\0';
        uint32_t ip = 0;
        int32_t valid_ip = parse_ipv4(ip_tok, &ip);
        while (*p && *p != '\n') {
            while (*p == ' ' || *p == '\t') p++;
            if (*p == '#' || *p == '\n' || *p == '\r' || !*p) break;
            char name_tok[256];
            int nl = 0;
            while (*p && *p != ' ' && *p != '\t' && *p != '\n' && *p != '\r' && *p != '#' && nl < 255) name_tok[nl++] = *p++;
            name_tok[nl] = '\0';
            if (valid_ip && ascii_eq_ci(name_tok, host)) {
                *out_ip = ip;
                return 1;
            }
        }
        while (*p && *p != '\n') p++;
        if (*p == '\n') p++;
    }
    return 0;
}

static uint32_t read_nameserver_v4(void) {
    int64_t fd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)"/etc/resolv.conf", LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
    if (fd < 0) return 0x08080808u; /* fallback 8.8.8.8 */
    char buf[2048];
    int64_t n = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)sizeof(buf) - 1);
    illvm_syscall1(LINUX_SYS_close, fd);
    if (n <= 0) return 0x08080808u;
    buf[n] = '\0';
    const char* p = buf;
    while (*p) {
        if (p[0] == 'n' && p[1] == 'a' && p[2] == 'm' && p[3] == 'e' &&
            p[4] == 's' && p[5] == 'e' && p[6] == 'r' && p[7] == 'v' && p[8] == 'e' && p[9] == 'r') {
            p += 10;
            while (*p == ' ' || *p == '\t') p++;
            char ip_tok[64];
            int il = 0;
            while (*p && *p != ' ' && *p != '\t' && *p != '\n' && *p != '\r' && il < 63) ip_tok[il++] = *p++;
            ip_tok[il] = '\0';
            uint32_t ip = 0;
            if (parse_ipv4(ip_tok, &ip)) return ip;
        }
        while (*p && *p != '\n') p++;
        if (*p == '\n') p++;
    }
    return 0x08080808u;
}

static int32_t dns_udp_query_a(const char* host, uint32_t* out_ip) {
    uint8_t pkt[512];
    illvm_linux_memset(pkt, 0, sizeof(pkt));
    pkt[0] = 0x12; pkt[1] = 0x34; /* ID */
    pkt[2] = 0x01; pkt[3] = 0x00; /* RD=1 */
    pkt[5] = 1;                   /* QDCOUNT=1 */
    int32_t pos = 12;
    const char* p = host;
    while (*p) {
        const char* dot = p;
        while (*dot && *dot != '.') dot++;
        int32_t llen = (int32_t)(dot - p);
        if (llen <= 0 || llen > 63 || pos + 1 + llen + 5 >= (int32_t)sizeof(pkt)) return 0;
        pkt[pos++] = (uint8_t)llen;
        illvm_linux_memcpy(pkt + pos, p, (size_t)llen);
        pos += llen;
        p = (*dot == '.') ? dot + 1 : dot;
    }
    pkt[pos++] = 0;
    pkt[pos++] = 0; pkt[pos++] = 1; /* QTYPE=A */
    pkt[pos++] = 0; pkt[pos++] = 1; /* QCLASS=IN */

    int64_t s = illvm_syscall3(LINUX_SYS_socket, LINUX_AF_INET, LINUX_SOCK_DGRAM | LINUX_SOCK_CLOEXEC, LINUX_IPPROTO_UDP);
    if (s < 0) return 0;
    struct linux_sockaddr_in ns;
    illvm_linux_memset(&ns, 0, sizeof(ns));
    ns.sin_family = LINUX_AF_INET;
    ns.sin_port = illvm_linux_htons(53);
    ns.sin_addr = read_nameserver_v4();

    int64_t sent = illvm_syscall6(LINUX_SYS_sendto, s, (int64_t)(uintptr_t)pkt, pos, 0,
                                  (int64_t)(uintptr_t)&ns, (int64_t)sizeof(ns));
    if (sent != pos) { illvm_syscall1(LINUX_SYS_close, s); return 0; }

    struct linux_pollfd pfd = { (int32_t)s, LINUX_POLLIN, 0 };
    struct linux_timespec ts = { 3, 0 };
    if (illvm_syscall5(LINUX_SYS_ppoll, (int64_t)(uintptr_t)&pfd, 1, (int64_t)(uintptr_t)&ts, 0, 8) <= 0) {
        illvm_syscall1(LINUX_SYS_close, s);
        return 0;
    }

    uint8_t resp[512];
    int64_t rlen = illvm_syscall6(LINUX_SYS_recvfrom, s, (int64_t)(uintptr_t)resp, (int64_t)sizeof(resp), 0, 0, 0);
    illvm_syscall1(LINUX_SYS_close, s);
    if (rlen < 12) return 0;

    uint16_t ancount = (uint16_t)((resp[6] << 8) | resp[7]);
    int32_t off = pos;
    for (uint16_t i = 0; i < ancount && off + 12 <= rlen; i++) {
        if ((resp[off] & 0xC0) == 0xC0) off += 2;
        else {
            while (off < rlen && resp[off] != 0) off += 1 + resp[off];
            off++;
        }
        if (off + 10 > rlen) break;
        uint16_t rtype = (uint16_t)((resp[off] << 8) | resp[off + 1]);
        uint16_t rdlen = (uint16_t)((resp[off + 8] << 8) | resp[off + 9]);
        off += 10;
        if (rtype == 1 && rdlen == 4 && off + 4 <= rlen) {
            *out_ip = (uint32_t)resp[off] | ((uint32_t)resp[off + 1] << 8) |
                      ((uint32_t)resp[off + 2] << 16) | ((uint32_t)resp[off + 3] << 24);
            return 1;
        }
        off += rdlen;
    }
    return 0;
}

int32_t illvm_pal_dns_resolve_v4(const char* host, uint32_t* out_ip_net) {
    if (!host || !out_ip_net) return 0;
    if (parse_ipv4(host, out_ip_net)) return 1;
    if (ascii_eq_ci(host, "localhost")) { *out_ip_net = 0x0100007Fu; return 1; }
    if (lookup_etc_hosts(host, out_ip_net)) return 1;
    return dns_udp_query_a(host, out_ip_net);
}

int32_t illvm_pal_dns_get_hostname(char* buf, int32_t cap) {
    if (!buf || cap <= 0) return 0;
    struct linux_utsname u;
    illvm_linux_memset(&u, 0, sizeof(u));
    if (illvm_syscall1(LINUX_SYS_uname, (int64_t)(uintptr_t)&u) < 0) return 0;
    size_t n = illvm_linux_cstr_len(u.nodename);
    if ((int32_t)n >= cap) n = (size_t)(cap - 1);
    illvm_linux_memcpy(buf, u.nodename, n);
    buf[n] = '\0';
    return 1;
}

/* ======================== 扩展套接字轮询接口（pal_net_poll.c 对齐） ======================== */

int32_t illvm_sock_poll(int64_t sockHandle, int32_t microSeconds, int32_t mode) {
    if (sockHandle < 0 || mode < 0 || mode > 2) return -1;
    struct linux_pollfd pfd;
    pfd.fd = (int32_t)sockHandle;
    pfd.events = (mode == 0) ? LINUX_POLLIN : ((mode == 1) ? LINUX_POLLOUT : LINUX_POLLPRI);
    pfd.revents = 0;
    struct linux_timespec ts;
    struct linux_timespec* pts = (struct linux_timespec*)0;
    if (microSeconds >= 0) {
        ts.tv_sec  = (int64_t)(microSeconds / 1000000);
        ts.tv_nsec = (int64_t)(microSeconds % 1000000) * 1000LL;
        pts = &ts;
    }
    int64_t r = illvm_syscall5(LINUX_SYS_ppoll, (int64_t)(uintptr_t)&pfd, 1, (int64_t)(uintptr_t)pts, 0, 8);
    if (r < 0) return -1;
    if (r == 0) return 0;
    if (mode == 2) return (pfd.revents & (LINUX_POLLERR | LINUX_POLLHUP | LINUX_POLLNVAL | LINUX_POLLPRI)) ? 1 : 0;
    return (pfd.revents & pfd.events) ? 1 : 0;
}

int32_t illvm_sock_available(int64_t sockHandle) {
    if (sockHandle < 0) return -1;
    int32_t avail = 0;
    int64_t r = illvm_syscall3(LINUX_SYS_ioctl, sockHandle, LINUX_FIONREAD, (int64_t)(uintptr_t)&avail);
    return r < 0 ? -1 : avail;
}

int32_t illvm_sock_last_error(void) {
    return illvm_pal_sock_last_error();
}

int32_t illvm_sock_get_opt_int(int64_t sockHandle, int32_t level, int32_t optname, int32_t* outVal) {
    if (outVal) *outVal = 0;
    if (sockHandle < 0 || !outVal) return 0;
    int32_t lv = translate_sockopt_level(level);
    int32_t on = translate_sockopt_name(lv, optname);
    int32_t val = 0;
    uint32_t optlen = (uint32_t)sizeof(val);
    int64_t r = illvm_syscall5(LINUX_SYS_getsockopt, sockHandle, lv, on, (int64_t)(uintptr_t)&val, (int64_t)(uintptr_t)&optlen);
    if (r < 0) return 0;
    *outVal = val;
    return 1;
}

int32_t illvm_sock_select_multi(
    IllvmArray* readHandlesArr,  int32_t readCount,  IllvmArray* readReadyArr,
    IllvmArray* writeHandlesArr, int32_t writeCount, IllvmArray* writeReadyArr,
    IllvmArray* errorHandlesArr, int32_t errorCount, IllvmArray* errorReadyArr,
    int32_t microSeconds)
{
    const int64_t* rh = readHandlesArr  ? (const int64_t*)((uint8_t*)readHandlesArr  + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       rr = readReadyArr    ? (int32_t*)      ((uint8_t*)readReadyArr    + sizeof(IllvmArray)) : (int32_t*)0;
    const int64_t* wh = writeHandlesArr ? (const int64_t*)((uint8_t*)writeHandlesArr + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       wr = writeReadyArr   ? (int32_t*)      ((uint8_t*)writeReadyArr   + sizeof(IllvmArray)) : (int32_t*)0;
    const int64_t* eh = errorHandlesArr ? (const int64_t*)((uint8_t*)errorHandlesArr + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       er = errorReadyArr   ? (int32_t*)      ((uint8_t*)errorReadyArr   + sizeof(IllvmArray)) : (int32_t*)0;

    if (readCount  < 0) readCount  = 0;
    if (writeCount < 0) writeCount = 0;
    if (errorCount < 0) errorCount = 0;
    if (readCount  > 64) readCount  = 64;
    if (writeCount > 64) writeCount = 64;
    if (errorCount > 64) errorCount = 64;

    struct linux_pollfd pfds[192];
    int32_t total = 0;
    int32_t r_base = total;
    for (int32_t i = 0; i < readCount && rh; i++) {
        pfds[total].fd = (int32_t)rh[i]; pfds[total].events = LINUX_POLLIN; pfds[total].revents = 0; total++;
    }
    int32_t w_base = total;
    for (int32_t i = 0; i < writeCount && wh; i++) {
        pfds[total].fd = (int32_t)wh[i]; pfds[total].events = LINUX_POLLOUT; pfds[total].revents = 0; total++;
    }
    int32_t e_base = total;
    for (int32_t i = 0; i < errorCount && eh; i++) {
        pfds[total].fd = (int32_t)eh[i]; pfds[total].events = LINUX_POLLPRI; pfds[total].revents = 0; total++;
    }
    if (total == 0) return 0;

    struct linux_timespec ts;
    struct linux_timespec* pts = (struct linux_timespec*)0;
    if (microSeconds >= 0) {
        ts.tv_sec  = (int64_t)(microSeconds / 1000000);
        ts.tv_nsec = (int64_t)(microSeconds % 1000000) * 1000LL;
        pts = &ts;
    }
    int64_t rc = illvm_syscall5(LINUX_SYS_ppoll, (int64_t)(uintptr_t)pfds, total, (int64_t)(uintptr_t)pts, 0, 8);
    if (rc < 0) return -1;
    if (rr && rh) for (int32_t i = 0; i < readCount;  i++) rr[i] = (pfds[r_base + i].revents & (LINUX_POLLIN | LINUX_POLLHUP)) ? 1 : 0;
    if (wr && wh) for (int32_t i = 0; i < writeCount; i++) wr[i] = (pfds[w_base + i].revents & LINUX_POLLOUT) ? 1 : 0;
    if (er && eh) for (int32_t i = 0; i < errorCount; i++) er[i] = (pfds[e_base + i].revents & (LINUX_POLLERR | LINUX_POLLHUP | LINUX_POLLPRI)) ? 1 : 0;
    return (int32_t)rc;
}

IllvmString* illvm_dns_query_records(IllvmString* name, int32_t recordType) {
    (void)name; (void)recordType;
    return illvm_string_alloc(0);
}

/* ======================== epoll + eventfd 异步 IO 引擎（pal_async.h） ======================== */

typedef struct IllvmEpollOp {
    int32_t              fd;
    int32_t              is_write;
    void*                arc_owner;
    uint8_t*             buf_ptr;
    int32_t              len;
    IllvmAsyncIoCallback cb;
    void*                ctx;
} IllvmEpollOp;

struct IllvmAsyncLoop {
    int32_t epfd;
    int32_t wake_efd;
};

#define ILLVM_EPOLL_WAKE_TAG ((uint64_t)1ULL)

IllvmAsyncLoop* illvm_pal_async_loop_create(void) {
    int64_t epfd = illvm_syscall1(LINUX_SYS_epoll_create1, LINUX_EPOLL_CLOEXEC);
    if (epfd < 0) return (IllvmAsyncLoop*)0;
    int64_t efd = illvm_syscall2(LINUX_SYS_eventfd2, 0, LINUX_EFD_NONBLOCK | LINUX_EFD_CLOEXEC);
    if (efd < 0) {
        illvm_syscall1(LINUX_SYS_close, epfd);
        return (IllvmAsyncLoop*)0;
    }
    struct linux_epoll_event ev;
    ev.events = LINUX_EPOLLIN;
    ev.data = ILLVM_EPOLL_WAKE_TAG;
    if (illvm_syscall4(LINUX_SYS_epoll_ctl, epfd, LINUX_EPOLL_CTL_ADD, efd, (int64_t)(uintptr_t)&ev) < 0) {
        illvm_syscall1(LINUX_SYS_close, efd);
        illvm_syscall1(LINUX_SYS_close, epfd);
        return (IllvmAsyncLoop*)0;
    }
    IllvmAsyncLoop* loop = (IllvmAsyncLoop*)illvm_pal_alloc_zero(sizeof(IllvmAsyncLoop));
    if (!loop) {
        illvm_syscall1(LINUX_SYS_close, efd);
        illvm_syscall1(LINUX_SYS_close, epfd);
        return (IllvmAsyncLoop*)0;
    }
    loop->epfd = (int32_t)epfd;
    loop->wake_efd = (int32_t)efd;
    return loop;
}

void illvm_pal_async_loop_destroy(IllvmAsyncLoop* loop) {
    if (!loop) return;
    if (loop->wake_efd >= 0) illvm_syscall1(LINUX_SYS_close, loop->wake_efd);
    if (loop->epfd >= 0) illvm_syscall1(LINUX_SYS_close, loop->epfd);
    illvm_pal_free(loop);
}

void illvm_pal_async_loop_wake(IllvmAsyncLoop* loop) {
    if (!loop || loop->wake_efd < 0) return;
    uint64_t one = 1;
    illvm_syscall3(LINUX_SYS_write, loop->wake_efd, (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
}

int32_t illvm_pal_async_loop_poll(IllvmAsyncLoop* loop, int32_t timeout_ms) {
    if (!loop || loop->epfd < 0) return -1;
    struct linux_epoll_event events[16];
    int64_t n = illvm_syscall6(LINUX_SYS_epoll_pwait, loop->epfd, (int64_t)(uintptr_t)events, 16, timeout_ms, 0, 8);
    if (n <= 0) return 0;

    int32_t dispatched = 0;
    int32_t woke = 0;
    for (int64_t i = 0; i < n; i++) {
        if (events[i].data == ILLVM_EPOLL_WAKE_TAG) {
            uint64_t val = 0;
            illvm_syscall3(LINUX_SYS_read, loop->wake_efd, (int64_t)(uintptr_t)&val, (int64_t)sizeof(val));
            woke = 1;
            continue;
        }
        IllvmEpollOp* op = (IllvmEpollOp*)(uintptr_t)events[i].data;
        if (!op) continue;
        int64_t r;
        if (op->is_write) {
            r = illvm_syscall6(LINUX_SYS_sendto, op->fd, (int64_t)(uintptr_t)op->buf_ptr, op->len, 0x4000, 0, 0);
        } else {
            r = illvm_syscall6(LINUX_SYS_recvfrom, op->fd, (int64_t)(uintptr_t)op->buf_ptr, op->len, 0, 0, 0);
        }
        int32_t nbytes = r >= 0 ? (int32_t)r : 0;
        int32_t err = r < 0 ? (int32_t)(-r) : 0;
        void* owner = op->arc_owner;
        IllvmAsyncIoCallback cb = op->cb;
        void* ctx = op->ctx;
        illvm_pal_free(op);
        if (cb) cb(ctx, nbytes, err);
        if (owner) illvm_arc_release(owner);
        dispatched++;
    }
    if (woke && dispatched == 0) return -1;
    return dispatched;
}

int32_t illvm_pal_async_bind_socket(IllvmAsyncLoop* loop, int64_t sock) {
    if (!loop || loop->epfd < 0 || sock < 0) return 0;
    int64_t fl = illvm_syscall3(LINUX_SYS_fcntl, sock, LINUX_F_GETFL, 0);
    if (fl >= 0) {
        illvm_syscall3(LINUX_SYS_fcntl, sock, LINUX_F_SETFL, fl | LINUX_O_NONBLOCK);
    }
    return 1;
}

static int32_t async_sock_submit(
    IllvmAsyncLoop* loop, int64_t sock, int32_t is_write,
    void* arc_owner, uint8_t* buf_ptr, int32_t len,
    IllvmAsyncIoCallback cb, void* ctx)
{
    if (!loop || loop->epfd < 0 || sock < 0 || !buf_ptr || len < 0) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);

    /* 先尝试非阻塞立即完成 */
    int64_t r = is_write
        ? illvm_syscall6(LINUX_SYS_sendto, sock, (int64_t)(uintptr_t)buf_ptr, len, 0x4000 | 0x40 /* MSG_DONTWAIT */, 0, 0)
        : illvm_syscall6(LINUX_SYS_recvfrom, sock, (int64_t)(uintptr_t)buf_ptr, len, 0x40 /* MSG_DONTWAIT */, 0, 0);
    if (r >= 0 || (r != -LINUX_EAGAIN && r != -LINUX_EINPROGRESS)) {
        if (cb) cb(ctx, r >= 0 ? (int32_t)r : 0, r < 0 ? (int32_t)(-r) : 0);
        if (arc_owner) illvm_arc_release(arc_owner);
        return 1;
    }

    IllvmEpollOp* op = (IllvmEpollOp*)illvm_pal_alloc_zero(sizeof(IllvmEpollOp));
    if (!op) {
        if (arc_owner) illvm_arc_release(arc_owner);
        return 0;
    }
    op->fd = (int32_t)sock;
    op->is_write = is_write;
    op->arc_owner = arc_owner;
    op->buf_ptr = buf_ptr;
    op->len = len;
    op->cb = cb;
    op->ctx = ctx;

    struct linux_epoll_event ev;
    ev.events = (is_write ? LINUX_EPOLLOUT : LINUX_EPOLLIN) | LINUX_EPOLLONESHOT;
    ev.data = (uint64_t)(uintptr_t)op;
    int64_t rc = illvm_syscall4(LINUX_SYS_epoll_ctl, loop->epfd, LINUX_EPOLL_CTL_MOD, sock, (int64_t)(uintptr_t)&ev);
    if (rc < 0) {
        rc = illvm_syscall4(LINUX_SYS_epoll_ctl, loop->epfd, LINUX_EPOLL_CTL_ADD, sock, (int64_t)(uintptr_t)&ev);
    }
    if (rc < 0) {
        illvm_pal_free(op);
        if (arc_owner) illvm_arc_release(arc_owner);
        return 0;
    }
    return 1;
}

int32_t illvm_pal_async_sock_recv(
    IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, uint8_t* buf_ptr, int32_t len,
    IllvmAsyncIoCallback cb, void* ctx)
{
    return async_sock_submit(loop, sock, 0, arc_owner, buf_ptr, len, cb, ctx);
}

int32_t illvm_pal_async_sock_send(
    IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, const uint8_t* buf_ptr, int32_t len,
    IllvmAsyncIoCallback cb, void* ctx)
{
    return async_sock_submit(loop, sock, 1, arc_owner, (uint8_t*)buf_ptr, len, cb, ctx);
}

void* illvm_pal_async_file_open(IllvmAsyncLoop* loop, const uint16_t* path, int32_t mode, int32_t access, int32_t share) {
    (void)loop;
    return illvm_pal_fs_open(path, mode, access, share);
}

int32_t illvm_pal_async_file_read(
    IllvmAsyncLoop* loop, void* file_handle, int64_t offset,
    void* arc_owner, uint8_t* buf_ptr, int32_t len,
    IllvmAsyncIoCallback cb, void* ctx)
{
    (void)loop;
    if (!file_handle || !buf_ptr || len < 0) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    int32_t n = illvm_pal_fs_read_at(file_handle, buf_ptr, len, offset);
    if (cb) cb(ctx, n >= 0 ? n : 0, n < 0 ? 5 : 0);
    if (arc_owner) illvm_arc_release(arc_owner);
    return 1;
}

int32_t illvm_pal_async_file_write(
    IllvmAsyncLoop* loop, void* file_handle, int64_t offset,
    void* arc_owner, const uint8_t* buf_ptr, int32_t len,
    IllvmAsyncIoCallback cb, void* ctx)
{
    (void)loop;
    if (!file_handle || !buf_ptr || len < 0) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    int32_t n = illvm_pal_fs_write_at(file_handle, buf_ptr, len, offset);
    if (cb) cb(ctx, n >= 0 ? n : 0, n < 0 ? 5 : 0);
    if (arc_owner) illvm_arc_release(arc_owner);
    return 1;
}

void illvm_pal_async_file_close(void* file_handle) {
    illvm_pal_fs_close(file_handle);
}

int32_t illvm_pal_async_sock_accept(IllvmAsyncLoop* loop, int64_t listen_sock, IllvmAsyncAcceptCallback cb, void* ctx) { (void)loop; (void)listen_sock; (void)cb; (void)ctx; return 0; }
int32_t illvm_pal_async_sock_connect_v4(IllvmAsyncLoop* loop, int64_t sock, uint32_t ip_net, int32_t port, IllvmAsyncIoCallback cb, void* ctx) { (void)loop; (void)sock; (void)ip_net; (void)port; (void)cb; (void)ctx; return 0; }


int32_t illvm_pal_async_sock_recvfrom_v4(IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, uint8_t* buf_ptr, int32_t len, IllvmAsyncRecvFromCallback cb, void* ctx) { (void)loop; (void)sock; (void)arc_owner; (void)buf_ptr; (void)len; (void)cb; (void)ctx; return 0; }
int32_t illvm_pal_async_sock_sendto_v4(IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, const uint8_t* buf_ptr, int32_t len, uint32_t ip_net, int32_t port, IllvmAsyncIoCallback cb, void* ctx) { (void)loop; (void)sock; (void)arc_owner; (void)buf_ptr; (void)len; (void)ip_net; (void)port; (void)cb; (void)ctx; return 0; }

