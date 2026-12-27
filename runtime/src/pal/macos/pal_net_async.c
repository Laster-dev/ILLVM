/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - BSD Sockets、零 CRT DNS 与 kqueue 异步 IO 引擎
 */
#include "illvm/pal.h"
#include "illvm/pal_async.h"
#include "illvm/arc.h"
#include "darwin_syscall.h"

static int32_t g_last_sock_err = 0;

static void set_sock_err(int64_t sys_ret) {
    g_last_sock_err = (sys_ret < 0) ? (int32_t)(-sys_ret) : 0;
}

static int32_t parse_ipv4(const char* s, uint32_t* out_ip_net) {
    if (!s || !out_ip_net) return 0;
    uint32_t parts[4] = { 0, 0, 0, 0 };
    int32_t idx = 0;
    int32_t digits = 0;
    for (const char* p = s; ; p++) {
        char c = *p;
        if (c >= '0' && c <= '9') {
            parts[idx] = parts[idx] * 10u + (uint32_t)(c - '0');
            if (parts[idx] > 255u) return 0;
            digits++;
        } else if (c == '.' || c == '\0') {
            if (digits == 0) return 0;
            if (c == '\0') {
                if (idx != 3) return 0;
                *out_ip_net = parts[0] | (parts[1] << 8) | (parts[2] << 16) | (parts[3] << 24);
                return 1;
            }
            if (++idx > 3) return 0;
            digits = 0;
        } else {
            return 0;
        }
    }
}

static void init_sockaddr_in(DarwinSockAddrIn* addr, uint32_t ip_net, int32_t port) {
    darwin_memset(addr, 0, sizeof(*addr));
    addr->sin_len = (uint8_t)sizeof(DarwinSockAddrIn); /* Darwin 必须为 16 */
    addr->sin_family = DARWIN_AF_INET;
    addr->sin_port = darwin_htons((uint16_t)port);
    addr->sin_addr = ip_net;
}

/* ==================== TCP 便捷接口 ==================== */

int64_t illvm_pal_tcp_listen(int32_t port) {
    int64_t s = illvm_darwin_syscall3(
        DARWIN_SYS_socket, DARWIN_AF_INET, DARWIN_SOCK_STREAM, DARWIN_IPPROTO_TCP);
    if (s < 0) { set_sock_err(s); return -1; }

    int32_t one = 1;
    illvm_darwin_syscall5(
        DARWIN_SYS_setsockopt, s, DARWIN_SOL_SOCKET, DARWIN_SO_REUSEADDR,
        (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
    illvm_darwin_syscall5(
        DARWIN_SYS_setsockopt, s, DARWIN_SOL_SOCKET, DARWIN_SO_NOSIGPIPE,
        (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));

    uint32_t loopback = 127u | (0u << 8) | (0u << 16) | (1u << 24);
    DarwinSockAddrIn addr;
    init_sockaddr_in(&addr, loopback, port);

    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_bind, s, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    if (r < 0) {
        set_sock_err(r);
        illvm_darwin_syscall1(DARWIN_SYS_close, s);
        return -1;
    }
    r = illvm_darwin_syscall2(DARWIN_SYS_listen, s, 16);
    if (r < 0) {
        set_sock_err(r);
        illvm_darwin_syscall1(DARWIN_SYS_close, s);
        return -1;
    }
    return s;
}

int64_t illvm_pal_tcp_accept(int64_t listen_sock) {
    if (listen_sock < 0) return -1;
    for (;;) {
        int64_t c = illvm_darwin_syscall3(DARWIN_SYS_accept, listen_sock, 0, 0);
        if (c == -DARWIN_EINTR) continue;
        if (c < 0) { set_sock_err(c); return -1; }
        int32_t one = 1;
        illvm_darwin_syscall5(
            DARWIN_SYS_setsockopt, c, DARWIN_SOL_SOCKET, DARWIN_SO_NOSIGPIPE,
            (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
        return c;
    }
}

int64_t illvm_pal_tcp_connect(const char* ipv4, int32_t port) {
    uint32_t ip_net = 0;
    if (!parse_ipv4(ipv4, &ip_net)) return -1;

    int64_t s = illvm_darwin_syscall3(
        DARWIN_SYS_socket, DARWIN_AF_INET, DARWIN_SOCK_STREAM, DARWIN_IPPROTO_TCP);
    if (s < 0) { set_sock_err(s); return -1; }

    int32_t one = 1;
    illvm_darwin_syscall5(
        DARWIN_SYS_setsockopt, s, DARWIN_SOL_SOCKET, DARWIN_SO_NOSIGPIPE,
        (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));

    DarwinSockAddrIn addr;
    init_sockaddr_in(&addr, ip_net, port);
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_connect, s, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    if (r < 0) {
        set_sock_err(r);
        illvm_darwin_syscall1(DARWIN_SYS_close, s);
        return -1;
    }
    return s;
}

int32_t illvm_pal_tcp_send(int64_t sock, const void* data, int32_t length) {
    if (sock < 0 || !data || length <= 0) return 0;
    for (;;) {
        int64_t n = illvm_darwin_syscall6(
            DARWIN_SYS_sendto, sock, (int64_t)(uintptr_t)data, (int64_t)length, 0, 0, 0);
        if (n == -DARWIN_EINTR) continue;
        if (n < 0) { set_sock_err(n); return -1; }
        return (int32_t)n;
    }
}

int32_t illvm_pal_tcp_recv(int64_t sock, void* buffer, int32_t max_length) {
    if (sock < 0 || !buffer || max_length <= 0) return 0;
    for (;;) {
        int64_t n = illvm_darwin_syscall6(
            DARWIN_SYS_recvfrom, sock, (int64_t)(uintptr_t)buffer, (int64_t)max_length, 0, 0, 0);
        if (n == -DARWIN_EINTR) continue;
        if (n < 0) { set_sock_err(n); return -1; }
        return (int32_t)n;
    }
}

void illvm_pal_tcp_close(int64_t sock) {
    if (sock >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, sock);
}

/* ==================== 通用 Socket API ==================== */

int64_t illvm_pal_sock_create(int32_t af, int32_t type, int32_t protocol) {
    int64_t s = illvm_darwin_syscall3(DARWIN_SYS_socket, af, type, protocol);
    if (s < 0) { set_sock_err(s); return -1; }
    int32_t one = 1;
    illvm_darwin_syscall5(
        DARWIN_SYS_setsockopt, s, DARWIN_SOL_SOCKET, DARWIN_SO_NOSIGPIPE,
        (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
    return s;
}

int32_t illvm_pal_sock_bind_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return 0;
    DarwinSockAddrIn addr;
    init_sockaddr_in(&addr, ip_net, port);
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_bind, sock, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    set_sock_err(r);
    return (r == 0) ? 1 : 0;
}

int32_t illvm_pal_sock_listen(int64_t sock, int32_t backlog) {
    if (sock < 0) return 0;
    int64_t r = illvm_darwin_syscall2(DARWIN_SYS_listen, sock, backlog);
    set_sock_err(r);
    return (r == 0) ? 1 : 0;
}

int64_t illvm_pal_sock_accept(int64_t sock, uint32_t* out_ip_net, int32_t* out_port) {
    if (sock < 0) return -1;
    DarwinSockAddrIn addr;
    uint32_t len = (uint32_t)sizeof(addr);
    darwin_memset(&addr, 0, sizeof(addr));
    for (;;) {
        int64_t c = illvm_darwin_syscall3(
            DARWIN_SYS_accept, sock, (int64_t)(uintptr_t)&addr, (int64_t)(uintptr_t)&len);
        if (c == -DARWIN_EINTR) continue;
        if (c < 0) { set_sock_err(c); return -1; }
        int32_t one = 1;
        illvm_darwin_syscall5(
            DARWIN_SYS_setsockopt, c, DARWIN_SOL_SOCKET, DARWIN_SO_NOSIGPIPE,
            (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
        if (out_ip_net) *out_ip_net = addr.sin_addr;
        if (out_port)   *out_port   = (int32_t)darwin_ntohs(addr.sin_port);
        return c;
    }
}

int32_t illvm_pal_sock_connect_v4(int64_t sock, uint32_t ip_net, int32_t port) {
    if (sock < 0) return 0;
    DarwinSockAddrIn addr;
    init_sockaddr_in(&addr, ip_net, port);
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_connect, sock, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
    set_sock_err(r);
    return (r == 0) ? 1 : 0;
}

int32_t illvm_pal_sock_sendto_v4(int64_t sock, const void* data, int32_t len, uint32_t ip_net, int32_t port) {
    if (sock < 0 || !data || len <= 0) return 0;
    DarwinSockAddrIn addr;
    init_sockaddr_in(&addr, ip_net, port);
    for (;;) {
        int64_t n = illvm_darwin_syscall6(
            DARWIN_SYS_sendto, sock, (int64_t)(uintptr_t)data, (int64_t)len,
            0, (int64_t)(uintptr_t)&addr, (int64_t)sizeof(addr));
        if (n == -DARWIN_EINTR) continue;
        if (n < 0) { set_sock_err(n); return -1; }
        return (int32_t)n;
    }
}

int32_t illvm_pal_sock_recvfrom_v4(
    int64_t sock, void* buf, int32_t max_len, uint32_t* out_ip_net, int32_t* out_port)
{
    if (sock < 0 || !buf || max_len <= 0) return 0;
    DarwinSockAddrIn addr;
    uint32_t len = (uint32_t)sizeof(addr);
    darwin_memset(&addr, 0, sizeof(addr));
    for (;;) {
        int64_t n = illvm_darwin_syscall6(
            DARWIN_SYS_recvfrom, sock, (int64_t)(uintptr_t)buf, (int64_t)max_len,
            0, (int64_t)(uintptr_t)&addr, (int64_t)(uintptr_t)&len);
        if (n == -DARWIN_EINTR) continue;
        if (n < 0) { set_sock_err(n); return -1; }
        if (out_ip_net) *out_ip_net = addr.sin_addr;
        if (out_port)   *out_port   = (int32_t)darwin_ntohs(addr.sin_port);
        return (int32_t)n;
    }
}

int32_t illvm_pal_sock_shutdown(int64_t sock, int32_t how) {
    if (sock < 0) return 0;
    int64_t r = illvm_darwin_syscall2(DARWIN_SYS_shutdown, sock, how);
    set_sock_err(r);
    return (r == 0) ? 1 : 0;
}

int32_t illvm_pal_sock_set_opt_int(int64_t sock, int32_t level, int32_t optname, int32_t value) {
    if (sock < 0) return 0;
    int64_t r = illvm_darwin_syscall5(
        DARWIN_SYS_setsockopt, sock, level, optname,
        (int64_t)(uintptr_t)&value, (int64_t)sizeof(value));
    set_sock_err(r);
    return (r == 0) ? 1 : 0;
}

int32_t illvm_pal_sock_last_error(void) {
    return g_last_sock_err;
}

/* ==================== 零 CRT DNS 解析（/etc/hosts + UDP DNS 查询） ==================== */

static int32_t ascii_ieq(const char* a, const char* b, size_t len) {
    for (size_t i = 0; i < len; i++) {
        char ca = a[i];
        char cb = b[i];
        if (ca >= 'A' && ca <= 'Z') ca = (char)(ca - 'A' + 'a');
        if (cb >= 'A' && cb <= 'Z') cb = (char)(cb - 'A' + 'a');
        if (ca != cb) return 0;
    }
    return 1;
}

static int32_t lookup_etc_hosts(const char* host, uint32_t* out_ip_net) {
    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)"/etc/hosts", DARWIN_O_RDONLY, 0);
    if (fd < 0) return 0;

    char buf[4096];
    int64_t n = illvm_darwin_syscall3(DARWIN_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)(sizeof(buf) - 1));
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    if (n <= 0) return 0;
    buf[n] = '\0';

    size_t hlen = darwin_strlen(host);
    int64_t pos = 0;
    while (pos < n) {
        int64_t line_start = pos;
        while (pos < n && buf[pos] != '\n') pos++;
        int64_t line_end = pos;
        if (pos < n && buf[pos] == '\n') pos++;

        /* 跳过前导空白与注释 */
        int64_t p = line_start;
        while (p < line_end && (buf[p] == ' ' || buf[p] == '\t')) p++;
        if (p >= line_end || buf[p] == '#') continue;

        /* 读取 IP 字段 */
        int64_t ip_start = p;
        while (p < line_end && buf[p] != ' ' && buf[p] != '\t' && buf[p] != '\r') p++;
        int64_t ip_len = p - ip_start;
        if (ip_len <= 0 || ip_len >= 32) continue;
        char ip_str[32];
        darwin_memcpy(ip_str, buf + ip_start, (size_t)ip_len);
        ip_str[ip_len] = '\0';

        uint32_t ip_net = 0;
        if (!parse_ipv4(ip_str, &ip_net)) continue;

        /* 扫描该行所有主机名 */
        while (p < line_end) {
            while (p < line_end && (buf[p] == ' ' || buf[p] == '\t' || buf[p] == '\r')) p++;
            if (p >= line_end || buf[p] == '#') break;
            int64_t tok_start = p;
            while (p < line_end && buf[p] != ' ' && buf[p] != '\t' && buf[p] != '\r' && buf[p] != '#') p++;
            size_t tok_len = (size_t)(p - tok_start);
            if (tok_len == hlen && ascii_ieq(buf + tok_start, host, hlen)) {
                *out_ip_net = ip_net;
                return 1;
            }
        }
    }
    return 0;
}

static uint32_t read_nameserver_ipv4(void) {
    uint32_t fallback = 8u | (8u << 8) | (8u << 16) | (8u << 24); /* 8.8.8.8 */
    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)"/etc/resolv.conf", DARWIN_O_RDONLY, 0);
    if (fd < 0) return fallback;

    char buf[2048];
    int64_t n = illvm_darwin_syscall3(DARWIN_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)(sizeof(buf) - 1));
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    if (n <= 0) return fallback;
    buf[n] = '\0';

    int64_t pos = 0;
    while (pos < n) {
        int64_t start = pos;
        while (pos < n && buf[pos] != '\n') pos++;
        int64_t end = pos;
        if (pos < n) pos++;
        if (end - start > 11 && ascii_ieq(buf + start, "nameserver", 10)) {
            int64_t p = start + 10;
            while (p < end && (buf[p] == ' ' || buf[p] == '\t')) p++;
            int64_t ip_s = p;
            while (p < end && buf[p] != ' ' && buf[p] != '\t' && buf[p] != '\r') p++;
            int64_t ip_l = p - ip_s;
            if (ip_l > 0 && ip_l < 32) {
                char ip_str[32];
                darwin_memcpy(ip_str, buf + ip_s, (size_t)ip_l);
                ip_str[ip_l] = '\0';
                uint32_t ns = 0;
                if (parse_ipv4(ip_str, &ns)) return ns;
            }
        }
    }
    return fallback;
}

static int32_t query_udp_dns_a(const char* host, uint32_t* out_ip_net) {
    uint8_t pkt[512];
    darwin_memset(pkt, 0, sizeof(pkt));
    pkt[0] = 0x12; pkt[1] = 0x34; /* Transaction ID */
    pkt[2] = 0x01; pkt[3] = 0x00; /* RD = 1 */
    pkt[5] = 0x01;                /* QDCOUNT = 1 */

    int32_t pos = 12;
    const char* p = host;
    while (*p && pos < 250) {
        const char* dot = p;
        while (*dot && *dot != '.') dot++;
        int32_t llen = (int32_t)(dot - p);
        if (llen <= 0 || llen > 63 || pos + 1 + llen >= 256) return 0;
        pkt[pos++] = (uint8_t)llen;
        darwin_memcpy(pkt + pos, p, (size_t)llen);
        pos += llen;
        p = (*dot == '.') ? (dot + 1) : dot;
    }
    pkt[pos++] = 0;       /* root label */
    pkt[pos++] = 0; pkt[pos++] = 1; /* QTYPE = A */
    pkt[pos++] = 0; pkt[pos++] = 1; /* QCLASS = IN */

    int64_t s = illvm_darwin_syscall3(
        DARWIN_SYS_socket, DARWIN_AF_INET, DARWIN_SOCK_DGRAM, DARWIN_IPPROTO_UDP);
    if (s < 0) return 0;

    uint32_t ns = read_nameserver_ipv4();
    DarwinSockAddrIn dst;
    init_sockaddr_in(&dst, ns, 53);
    illvm_darwin_syscall6(
        DARWIN_SYS_sendto, s, (int64_t)(uintptr_t)pkt, pos, 0,
        (int64_t)(uintptr_t)&dst, (int64_t)sizeof(dst));

    DarwinPollfd pfd;
    pfd.fd = (int32_t)s;
    pfd.events = DARWIN_POLLIN;
    pfd.revents = 0;
    int64_t pr = illvm_darwin_syscall3(DARWIN_SYS_poll, (int64_t)(uintptr_t)&pfd, 1, 2000);
    if (pr <= 0 || !(pfd.revents & DARWIN_POLLIN)) {
        illvm_darwin_syscall1(DARWIN_SYS_close, s);
        return 0;
    }

    uint8_t resp[512];
    int64_t rn = illvm_darwin_syscall6(
        DARWIN_SYS_recvfrom, s, (int64_t)(uintptr_t)resp, (int64_t)sizeof(resp), 0, 0, 0);
    illvm_darwin_syscall1(DARWIN_SYS_close, s);
    if (rn < 12) return 0;

    uint16_t ancount = (uint16_t)((resp[6] << 8) | resp[7]);
    if (ancount == 0) return 0;

    /* 跳过 Question 段 */
    int32_t rpos = 12;
    while (rpos < rn && resp[rpos] != 0) {
        if ((resp[rpos] & 0xC0u) == 0xC0u) { rpos += 2; goto q_done; }
        rpos += 1 + resp[rpos];
    }
    rpos += 1;
q_done:
    rpos += 4; /* QTYPE + QCLASS */

    /* 解析 Answer 段寻找 A 记录（type=1, rdlen=4） */
    for (uint16_t i = 0; i < ancount && rpos + 12 <= rn; i++) {
        if ((resp[rpos] & 0xC0u) == 0xC0u) {
            rpos += 2;
        } else {
            while (rpos < rn && resp[rpos] != 0) rpos += 1 + resp[rpos];
            rpos += 1;
        }
        if (rpos + 10 > rn) break;
        uint16_t rtype = (uint16_t)((resp[rpos] << 8) | resp[rpos + 1]);
        uint16_t rdlen = (uint16_t)((resp[rpos + 8] << 8) | resp[rpos + 9]);
        rpos += 10;
        if (rpos + rdlen > rn) break;
        if (rtype == 1 && rdlen == 4) {
            *out_ip_net = (uint32_t)resp[rpos]
                        | ((uint32_t)resp[rpos + 1] << 8)
                        | ((uint32_t)resp[rpos + 2] << 16)
                        | ((uint32_t)resp[rpos + 3] << 24);
            return 1;
        }
        rpos += rdlen;
    }
    return 0;
}

int32_t illvm_pal_dns_resolve_v4(const char* host, uint32_t* out_ip_net) {
    if (!host || !out_ip_net) return 0;
    if (parse_ipv4(host, out_ip_net)) return 1;
    if (ascii_ieq(host, "localhost", 9) && host[9] == '\0') {
        *out_ip_net = 127u | (1u << 24);
        return 1;
    }
    if (lookup_etc_hosts(host, out_ip_net)) return 1;
    return query_udp_dns_a(host, out_ip_net);
}

int32_t illvm_pal_dns_get_hostname(char* buf, int32_t cap) {
    if (!buf || cap <= 0) return 0;
    int32_t mib[2] = { DARWIN_CTL_KERN, DARWIN_KERN_HOSTNAME };
    size_t len = (size_t)(cap - 1);
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_sysctl, (int64_t)(uintptr_t)mib, 2,
        (int64_t)(uintptr_t)buf, (int64_t)(uintptr_t)&len, 0, 0);
    if (r < 0) return 0;
    buf[len] = '\0';
    return 1;
}

/* ==================== Darwin kqueue 异步 IO 引擎（pal_async.h） ==================== */

#define DARWIN_ASYNC_WAKE_IDENT 0x494C4C564D57414BULL

typedef struct DarwinAsyncOp {
    int32_t              fd;
    int16_t              filter;     /* EVFILT_READ or EVFILT_WRITE */
    void*                arc_owner;  /* Zero-Pin: IO 期间保持 ARC 对象存活 */
    uint8_t*             buf;
    int32_t              len;
    IllvmAsyncIoCallback cb;
    void*                ctx;
} DarwinAsyncOp;

struct IllvmAsyncLoop {
    int32_t kq;
};

IllvmAsyncLoop* illvm_pal_async_loop_create(void) {
    int64_t kq = illvm_darwin_syscall0(DARWIN_SYS_kqueue);
    if (kq < 0) return (IllvmAsyncLoop*)0;

    IllvmAsyncLoop* loop = (IllvmAsyncLoop*)illvm_pal_alloc_zero(sizeof(IllvmAsyncLoop));
    if (!loop) {
        illvm_darwin_syscall1(DARWIN_SYS_close, kq);
        return (IllvmAsyncLoop*)0;
    }
    loop->kq = (int32_t)kq;

    /* 注册 EVFILT_USER 用于跨线程即时唤醒 */
    DarwinKevent ev;
    darwin_memset(&ev, 0, sizeof(ev));
    ev.ident = DARWIN_ASYNC_WAKE_IDENT;
    ev.filter = DARWIN_EVFILT_USER;
    ev.flags = DARWIN_EV_ADD | DARWIN_EV_CLEAR;
    illvm_darwin_syscall6(
        DARWIN_SYS_kevent, loop->kq, (int64_t)(uintptr_t)&ev, 1, 0, 0, 0);
    return loop;
}

void illvm_pal_async_loop_destroy(IllvmAsyncLoop* loop) {
    if (!loop) return;
    if (loop->kq >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, loop->kq);
    illvm_pal_free(loop);
}

void illvm_pal_async_loop_wake(IllvmAsyncLoop* loop) {
    if (!loop || loop->kq < 0) return;
    DarwinKevent ev;
    darwin_memset(&ev, 0, sizeof(ev));
    ev.ident = DARWIN_ASYNC_WAKE_IDENT;
    ev.filter = DARWIN_EVFILT_USER;
    ev.fflags = DARWIN_NOTE_TRIGGER;
    illvm_darwin_syscall6(
        DARWIN_SYS_kevent, loop->kq, (int64_t)(uintptr_t)&ev, 1, 0, 0, 0);
}

int32_t illvm_pal_async_loop_poll(IllvmAsyncLoop* loop, int32_t timeout_ms) {
    if (!loop || loop->kq < 0) return -1;

    DarwinTimespec ts;
    DarwinTimespec* ts_ptr = (DarwinTimespec*)0;
    if (timeout_ms >= 0) {
        ts.tv_sec = timeout_ms / 1000;
        ts.tv_nsec = (int64_t)(timeout_ms % 1000) * 1000000LL;
        ts_ptr = &ts;
    }

    DarwinKevent events[32];
    int64_t n = illvm_darwin_syscall6(
        DARWIN_SYS_kevent,
        loop->kq,
        0, 0,
        (int64_t)(uintptr_t)events, 32,
        (int64_t)(uintptr_t)ts_ptr);
    if (n <= 0) return 0;

    int32_t dispatched = 0;
    int32_t woke = 0;
    for (int64_t i = 0; i < n; i++) {
        if (events[i].filter == DARWIN_EVFILT_USER) {
            woke = 1;
            continue;
        }
        DarwinAsyncOp* op = (DarwinAsyncOp*)events[i].udata;
        if (!op) continue;

        int32_t nbytes = 0;
        int32_t err = 0;
        if (events[i].flags & DARWIN_EV_ERROR) {
            err = (int32_t)events[i].data;
        } else if (op->filter == DARWIN_EVFILT_READ) {
            int64_t r = illvm_darwin_syscall6(
                DARWIN_SYS_recvfrom, op->fd, (int64_t)(uintptr_t)op->buf, (int64_t)op->len, 0, 0, 0);
            if (r < 0) err = (int32_t)(-r);
            else       nbytes = (int32_t)r;
        } else if (op->filter == DARWIN_EVFILT_WRITE) {
            int64_t w = illvm_darwin_syscall6(
                DARWIN_SYS_sendto, op->fd, (int64_t)(uintptr_t)op->buf, (int64_t)op->len, 0, 0, 0);
            if (w < 0) err = (int32_t)(-w);
            else       nbytes = (int32_t)w;
        }

        void* arc_owner = op->arc_owner;
        IllvmAsyncIoCallback cb = op->cb;
        void* ctx = op->ctx;
        illvm_pal_free(op);

        if (cb) cb(ctx, nbytes, err);
        if (arc_owner) illvm_arc_release(arc_owner);
        dispatched++;
    }

    if (woke && dispatched == 0) return -1;
    return dispatched;
}

int32_t illvm_pal_async_bind_socket(IllvmAsyncLoop* loop, int64_t sock) {
    if (!loop || loop->kq < 0 || sock < 0) return 0;
    int64_t fl = illvm_darwin_syscall2(DARWIN_SYS_fcntl, sock, DARWIN_F_GETFL);
    if (fl >= 0) {
        illvm_darwin_syscall3(DARWIN_SYS_fcntl, sock, DARWIN_F_SETFL, fl | DARWIN_O_NONBLOCK);
    }
    return 1;
}

int32_t illvm_pal_async_sock_recv(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    if (!loop || loop->kq < 0 || sock < 0 || !buf_ptr || len < 0) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    /* 尝试非阻塞快速路径 */
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_recvfrom, sock, (int64_t)(uintptr_t)buf_ptr, (int64_t)len, 0, 0, 0);
    if (r >= 0) {
        if (cb) cb(ctx, (int32_t)r, 0);
        return 1;
    }
    if (r != -DARWIN_EAGAIN && r != -DARWIN_EWOULDBLOCK) {
        if (cb) cb(ctx, 0, (int32_t)(-r));
        return 1;
    }

    DarwinAsyncOp* op = (DarwinAsyncOp*)illvm_pal_alloc_zero(sizeof(DarwinAsyncOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->fd = (int32_t)sock;
    op->filter = DARWIN_EVFILT_READ;
    op->arc_owner = arc_owner;
    op->buf = buf_ptr;
    op->len = len;
    op->cb = cb;
    op->ctx = ctx;

    DarwinKevent ev;
    darwin_memset(&ev, 0, sizeof(ev));
    ev.ident = (uint64_t)sock;
    ev.filter = DARWIN_EVFILT_READ;
    ev.flags = DARWIN_EV_ADD | DARWIN_EV_ONESHOT;
    ev.udata = op;

    int64_t kr = illvm_darwin_syscall6(
        DARWIN_SYS_kevent, loop->kq, (int64_t)(uintptr_t)&ev, 1, 0, 0, 0);
    if (kr < 0) {
        if (arc_owner) illvm_arc_release(arc_owner);
        illvm_pal_free(op);
        if (cb) cb(ctx, 0, (int32_t)(-kr));
    }
    return 1;
}

int32_t illvm_pal_async_sock_send(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    if (!loop || loop->kq < 0 || sock < 0 || !buf_ptr || len < 0) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    int64_t w = illvm_darwin_syscall6(
        DARWIN_SYS_sendto, sock, (int64_t)(uintptr_t)buf_ptr, (int64_t)len, 0, 0, 0);
    if (w >= 0) {
        if (cb) cb(ctx, (int32_t)w, 0);
        return 1;
    }
    if (w != -DARWIN_EAGAIN && w != -DARWIN_EWOULDBLOCK) {
        if (cb) cb(ctx, 0, (int32_t)(-w));
        return 1;
    }

    DarwinAsyncOp* op = (DarwinAsyncOp*)illvm_pal_alloc_zero(sizeof(DarwinAsyncOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->fd = (int32_t)sock;
    op->filter = DARWIN_EVFILT_WRITE;
    op->arc_owner = arc_owner;
    op->buf = (uint8_t*)(uintptr_t)buf_ptr;
    op->len = len;
    op->cb = cb;
    op->ctx = ctx;

    DarwinKevent ev;
    darwin_memset(&ev, 0, sizeof(ev));
    ev.ident = (uint64_t)sock;
    ev.filter = DARWIN_EVFILT_WRITE;
    ev.flags = DARWIN_EV_ADD | DARWIN_EV_ONESHOT;
    ev.udata = op;

    int64_t kr = illvm_darwin_syscall6(
        DARWIN_SYS_kevent, loop->kq, (int64_t)(uintptr_t)&ev, 1, 0, 0, 0);
    if (kr < 0) {
        if (arc_owner) illvm_arc_release(arc_owner);
        illvm_pal_free(op);
        if (cb) cb(ctx, 0, (int32_t)(-kr));
    }
    return 1;
}

void* illvm_pal_async_file_open(
    IllvmAsyncLoop* loop,
    const uint16_t* path,
    int32_t mode,
    int32_t access,
    int32_t share)
{
    (void)loop;
    return illvm_pal_fs_open(path, mode, access, share);
}

int32_t illvm_pal_async_file_read(
    IllvmAsyncLoop* loop,
    void* file_handle,
    int64_t offset,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    (void)loop;
    (void)arc_owner;
    if (!file_handle || !buf_ptr || len < 0 || offset < 0) return 0;
    int32_t fd = darwin_handle_to_fd(file_handle);
    if (fd < 0) return 0;
    int64_t r = illvm_darwin_syscall4(DARWIN_SYS_pread, fd, (int64_t)(uintptr_t)buf_ptr, (int64_t)len, offset);
    if (cb) {
        if (r < 0) cb(ctx, 0, (int32_t)(-r));
        else       cb(ctx, (int32_t)r, 0);
    }
    return 1;
}

int32_t illvm_pal_async_file_write(
    IllvmAsyncLoop* loop,
    void* file_handle,
    int64_t offset,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    (void)loop;
    (void)arc_owner;
    if (!file_handle || !buf_ptr || len < 0 || offset < 0) return 0;
    int32_t fd = darwin_handle_to_fd(file_handle);
    if (fd < 0) return 0;
    int64_t w = illvm_darwin_syscall4(DARWIN_SYS_pwrite, fd, (int64_t)(uintptr_t)buf_ptr, (int64_t)len, offset);
    if (cb) {
        if (w < 0) cb(ctx, 0, (int32_t)(-w));
        else       cb(ctx, (int32_t)w, 0);
    }
    return 1;
}

void illvm_pal_async_file_close(void* file_handle) {
    illvm_pal_fs_close(file_handle);
}

int32_t illvm_pal_async_sock_accept(IllvmAsyncLoop* loop, int64_t listen_sock, IllvmAsyncAcceptCallback cb, void* ctx) { (void)loop; (void)listen_sock; (void)cb; (void)ctx; return 0; }
int32_t illvm_pal_async_sock_connect_v4(IllvmAsyncLoop* loop, int64_t sock, uint32_t ip_net, int32_t port, IllvmAsyncIoCallback cb, void* ctx) { (void)loop; (void)sock; (void)ip_net; (void)port; (void)cb; (void)ctx; return 0; }


int32_t illvm_pal_async_sock_recvfrom_v4(IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, uint8_t* buf_ptr, int32_t len, IllvmAsyncRecvFromCallback cb, void* ctx) { (void)loop; (void)sock; (void)arc_owner; (void)buf_ptr; (void)len; (void)cb; (void)ctx; return 0; }
int32_t illvm_pal_async_sock_sendto_v4(IllvmAsyncLoop* loop, int64_t sock, void* arc_owner, const uint8_t* buf_ptr, int32_t len, uint32_t ip_net, int32_t port, IllvmAsyncIoCallback cb, void* ctx) { (void)loop; (void)sock; (void)arc_owner; (void)buf_ptr; (void)len; (void)ip_net; (void)port; (void)cb; (void)ctx; return 0; }

