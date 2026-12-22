/*
 * Win32 平台抽象层 - Winsock2 套接字轮询与可用字节查询（绝对零 CRT）
 * 按需通过 LoadLibraryA / GetProcAddress 动态加载 ws2_32.dll，
 * 确保非网络可执行文件永不静态引入 ws2_32.dll 依赖。
 */
#include "illvm/pal.h"

typedef void*     HMODULE;
typedef uintptr_t SOCKET;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

#define ILLVM_FD_SETSIZE 64
#define ILLVM_FIONREAD   0x4004667Fu

typedef struct Win32FdSet {
    uint32_t fd_count;
    SOCKET   fd_array[ILLVM_FD_SETSIZE];
} Win32FdSet;

typedef struct Win32Timeval {
    int32_t tv_sec;
    int32_t tv_usec;
} Win32Timeval;

typedef int (__stdcall *PfnSelect)(
    int nfds,
    Win32FdSet* readfds,
    Win32FdSet* writefds,
    Win32FdSet* exceptfds,
    const Win32Timeval* timeout);

typedef int (__stdcall *PfnIoctlSocket)(
    SOCKET s,
    int32_t cmd,
    uint32_t* argp);

typedef int (__stdcall *PfnWSAGetLastError)(void);
typedef int (__stdcall *PfnGetSockOpt)(SOCKET s, int level, int optname, char* optval, int* optlen);

static int32_t            g_ws2_state = 0; /* 0 = unloaded, 1 = loading, 2 = ready */
static PfnSelect          g_pfn_select = (PfnSelect)0;
static PfnIoctlSocket     g_pfn_ioctlsocket = (PfnIoctlSocket)0;
static PfnWSAGetLastError g_pfn_wsa_get_last_error = (PfnWSAGetLastError)0;
static PfnGetSockOpt      g_pfn_getsockopt = (PfnGetSockOpt)0;

static int32_t ensure_ws2(void) {
    if (__atomic_load_n(&g_ws2_state, __ATOMIC_ACQUIRE) == 2) {
        return g_pfn_select != (PfnSelect)0;
    }

    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_ws2_state, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        HMODULE mod = LoadLibraryA("ws2_32.dll");
        if (mod != (HMODULE)0) {
            g_pfn_select = (PfnSelect)GetProcAddress(mod, "select");
            g_pfn_ioctlsocket = (PfnIoctlSocket)GetProcAddress(mod, "ioctlsocket");
            g_pfn_wsa_get_last_error = (PfnWSAGetLastError)GetProcAddress(mod, "WSAGetLastError");
            g_pfn_getsockopt = (PfnGetSockOpt)GetProcAddress(mod, "getsockopt");
        }
        __atomic_store_n(&g_ws2_state, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_ws2_state, __ATOMIC_ACQUIRE) != 2) {
            /* 等待初始化线程完成符号解析 */
        }
    }

    return g_pfn_select != (PfnSelect)0;
}

/*
 * 轮询单个套接字状态：
 *   mode: 0 = SelectRead, 1 = SelectWrite, 2 = SelectError
 *   microSeconds < 0 表示无限阻塞等待（NULL timeout）
 * 返回值：1 = 就绪，0 = 超时，-1 = 错误
 */
int32_t illvm_sock_poll(int64_t sockHandle, int32_t microSeconds, int32_t mode) {
    if (sockHandle < 0 || mode < 0 || mode > 2) return -1;
    if (!ensure_ws2() || g_pfn_select == (PfnSelect)0) return -1;

    Win32FdSet fds;
    fds.fd_count = 1;
    fds.fd_array[0] = (SOCKET)sockHandle;

    Win32Timeval tv;
    const Win32Timeval* tv_ptr = (const Win32Timeval*)0;
    if (microSeconds >= 0) {
        tv.tv_sec = microSeconds / 1000000;
        tv.tv_usec = microSeconds % 1000000;
        tv_ptr = &tv;
    }

    Win32FdSet* read_fds = (mode == 0) ? &fds : (Win32FdSet*)0;
    Win32FdSet* write_fds = (mode == 1) ? &fds : (Win32FdSet*)0;
    Win32FdSet* except_fds = (mode == 2) ? &fds : (Win32FdSet*)0;

    int rc = g_pfn_select(0, read_fds, write_fds, except_fds, tv_ptr);
    if (rc < 0) return -1;
    return rc > 0 ? 1 : 0;
}

/*
 * 查询套接字接收缓冲区中当前可读字节数（FIONREAD）。
 * 成功返回非负字节数，失败返回 -1。
 */
int32_t illvm_sock_available(int64_t sockHandle) {
    if (sockHandle < 0) return -1;
    if (!ensure_ws2() || g_pfn_ioctlsocket == (PfnIoctlSocket)0) return -1;

    uint32_t avail = 0;
    int rc = g_pfn_ioctlsocket((SOCKET)sockHandle, (int32_t)ILLVM_FIONREAD, &avail);
    if (rc != 0) return -1;
    if (avail > 0x7FFFFFFFu) return 0x7FFFFFFF;
    return (int32_t)avail;
}

/*
 * 获取当前线程最近一次 Winsock 错误码（WSAGetLastError）。
 */
int32_t illvm_sock_last_error(void) {
    if (!ensure_ws2() || g_pfn_wsa_get_last_error == (PfnWSAGetLastError)0) return 0;
    return (int32_t)g_pfn_wsa_get_last_error();
}

int32_t illvm_sock_get_opt_int(int64_t sockHandle, int32_t level, int32_t optname, int32_t* outVal) {
    if (outVal) *outVal = 0;
    if (sockHandle < 0 || !outVal) return 0;
    if (!ensure_ws2() || g_pfn_getsockopt == (PfnGetSockOpt)0) return 0;
    int32_t val = 0;
    int optlen = (int)sizeof(int32_t);
    int rc = g_pfn_getsockopt((SOCKET)sockHandle, level, optname, (char*)&val, &optlen);
    if (rc != 0) return 0;
    *outVal = val;
    return 1;
}

static int32_t fdset_contains(const Win32FdSet* set, SOCKET s) {
    if (!set) return 0;
    for (uint32_t i = 0; i < set->fd_count; i++) {
        if (set->fd_array[i] == s) return 1;
    }
    return 0;
}

#include "illvm/array.h"

int32_t illvm_sock_select_multi(
    IllvmArray* readHandlesArr,  int32_t readCount,  IllvmArray* readReadyArr,
    IllvmArray* writeHandlesArr, int32_t writeCount, IllvmArray* writeReadyArr,
    IllvmArray* errorHandlesArr, int32_t errorCount, IllvmArray* errorReadyArr,
    int32_t microSeconds)
{
    if (!ensure_ws2() || g_pfn_select == (PfnSelect)0) return -1;

    const int64_t* readHandles  = readHandlesArr  ? (const int64_t*)((uint8_t*)readHandlesArr  + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       readReady    = readReadyArr    ? (int32_t*)      ((uint8_t*)readReadyArr    + sizeof(IllvmArray)) : (int32_t*)0;
    const int64_t* writeHandles = writeHandlesArr ? (const int64_t*)((uint8_t*)writeHandlesArr + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       writeReady   = writeReadyArr   ? (int32_t*)      ((uint8_t*)writeReadyArr   + sizeof(IllvmArray)) : (int32_t*)0;
    const int64_t* errorHandles = errorHandlesArr ? (const int64_t*)((uint8_t*)errorHandlesArr + sizeof(IllvmArray)) : (const int64_t*)0;
    int32_t*       errorReady   = errorReadyArr   ? (int32_t*)      ((uint8_t*)errorReadyArr   + sizeof(IllvmArray)) : (int32_t*)0;

    Win32FdSet rset, wset, eset;
    rset.fd_count = 0;
    wset.fd_count = 0;
    eset.fd_count = 0;

    if (readHandles && readCount > 0) {
        if (readCount > ILLVM_FD_SETSIZE) readCount = ILLVM_FD_SETSIZE;
        for (int32_t i = 0; i < readCount; i++) {
            if (readHandles[i] >= 0) rset.fd_array[rset.fd_count++] = (SOCKET)readHandles[i];
        }
    }
    if (writeHandles && writeCount > 0) {
        if (writeCount > ILLVM_FD_SETSIZE) writeCount = ILLVM_FD_SETSIZE;
        for (int32_t i = 0; i < writeCount; i++) {
            if (writeHandles[i] >= 0) wset.fd_array[wset.fd_count++] = (SOCKET)writeHandles[i];
        }
    }
    if (errorHandles && errorCount > 0) {
        if (errorCount > ILLVM_FD_SETSIZE) errorCount = ILLVM_FD_SETSIZE;
        for (int32_t i = 0; i < errorCount; i++) {
            if (errorHandles[i] >= 0) eset.fd_array[eset.fd_count++] = (SOCKET)errorHandles[i];
        }
    }

    Win32Timeval tv;
    const Win32Timeval* tv_ptr = (const Win32Timeval*)0;
    if (microSeconds >= 0) {
        tv.tv_sec = microSeconds / 1000000;
        tv.tv_usec = microSeconds % 1000000;
        tv_ptr = &tv;
    }

    Win32FdSet* rp = rset.fd_count > 0 ? &rset : (Win32FdSet*)0;
    Win32FdSet* wp = wset.fd_count > 0 ? &wset : (Win32FdSet*)0;
    Win32FdSet* ep = eset.fd_count > 0 ? &eset : (Win32FdSet*)0;
    if (!rp && !wp && !ep) return 0;

    int rc = g_pfn_select(0, rp, wp, ep, tv_ptr);
    if (rc < 0) return -1;

    if (readHandles && readReady && readCount > 0) {
        for (int32_t i = 0; i < readCount; i++) {
            readReady[i] = (readHandles[i] >= 0 && fdset_contains(rp, (SOCKET)readHandles[i])) ? 1 : 0;
        }
    }
    if (writeHandles && writeReady && writeCount > 0) {
        for (int32_t i = 0; i < writeCount; i++) {
            writeReady[i] = (writeHandles[i] >= 0 && fdset_contains(wp, (SOCKET)writeHandles[i])) ? 1 : 0;
        }
    }
    if (errorHandles && errorReady && errorCount > 0) {
        for (int32_t i = 0; i < errorCount; i++) {
            errorReady[i] = (errorHandles[i] >= 0 && fdset_contains(ep, (SOCKET)errorHandles[i])) ? 1 : 0;
        }
    }
    return rc;
}

/*
 * 动态加载 dnsapi.dll 的 DnsQuery_W 实现 MX / TXT / SRV DNS 记录查询。
 * 输出格式（UTF-16 行分隔）：
 *   TXT (16): "<text>\n..."
 *   MX  (15): "<preference>\t<exchange>\n..."
 *   SRV (33): "<priority>\t<weight>\t<port>\t<target>\n..."
 */
#include "illvm/string.h"

typedef struct IllvmDnsRecordW {
    struct IllvmDnsRecordW* pNext;
    uint16_t* pName;
    uint16_t  wType;
    uint16_t  wDataLength;
    uint32_t  flags;
    uint32_t  dwTtl;
    uint32_t  dwReserved;
    union {
        struct { uint16_t* pNameExchange; uint16_t wPreference; uint16_t Pad; } MX;
        struct { uint32_t dwStringCount; uint16_t* pStringArray[1]; } TXT;
        struct { uint16_t* pNameTarget; uint16_t wPriority; uint16_t wWeight; uint16_t wPort; uint16_t Pad; } SRV;
        uint8_t raw[64];
    } Data;
} IllvmDnsRecordW;

typedef int32_t (__stdcall *PfnDnsQueryW)(const uint16_t* name, uint16_t wType, uint32_t options, void* pExtra, IllvmDnsRecordW** ppQueryResults, void** pReserved);
typedef void    (__stdcall *PfnDnsRecordListFree)(IllvmDnsRecordW* pRecordList, int32_t freeType);

static int32_t              g_dns_state = 0;
static PfnDnsQueryW         g_pfn_dns_query_w = (PfnDnsQueryW)0;
static PfnDnsRecordListFree g_pfn_dns_free = (PfnDnsRecordListFree)0;

static int32_t ensure_dnsapi(void) {
    if (__atomic_load_n(&g_dns_state, __ATOMIC_ACQUIRE) == 2) {
        return g_pfn_dns_query_w != (PfnDnsQueryW)0;
    }
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_dns_state, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        HMODULE mod = LoadLibraryA("dnsapi.dll");
        if (mod != (HMODULE)0) {
            g_pfn_dns_query_w = (PfnDnsQueryW)GetProcAddress(mod, "DnsQuery_W");
            g_pfn_dns_free = (PfnDnsRecordListFree)GetProcAddress(mod, "DnsRecordListFree");
        }
        __atomic_store_n(&g_dns_state, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_dns_state, __ATOMIC_ACQUIRE) != 2) { }
    }
    return g_pfn_dns_query_w != (PfnDnsQueryW)0;
}

static void dns_buf_append_w(uint16_t* buf, int32_t cap, int32_t* len, const uint16_t* s) {
    if (!s) return;
    while (*s && *len < cap - 1) {
        buf[(*len)++] = *s++;
    }
}

static void dns_buf_append_u16(uint16_t* buf, int32_t cap, int32_t* len, uint16_t v) {
    uint16_t tmp[8];
    int32_t n = 0;
    if (v == 0) { tmp[n++] = (uint16_t)'0'; }
    else {
        while (v > 0 && n < 7) { tmp[n++] = (uint16_t)('0' + (v % 10)); v /= 10; }
    }
    while (n > 0 && *len < cap - 1) {
        buf[(*len)++] = tmp[--n];
    }
}

IllvmString* illvm_dns_query_records(IllvmString* name, int32_t recordType) {
    if (!name || name->length <= 0) return illvm_string_alloc(0);
    if (!ensure_dnsapi() || !g_pfn_dns_query_w || !g_pfn_dns_free) return illvm_string_alloc(0);

    uint16_t qname[260];
    int32_t nlen = name->length < 259 ? name->length : 259;
    for (int32_t i = 0; i < nlen; i++) qname[i] = name->data[i];
    qname[nlen] = 0;

    IllvmDnsRecordW* rec = (IllvmDnsRecordW*)0;
    int32_t status = g_pfn_dns_query_w(qname, (uint16_t)recordType, 0, (void*)0, &rec, (void**)0);
    if (status != 0 || !rec) return illvm_string_alloc(0);

    uint16_t outBuf[4096];
    int32_t outLen = 0;
    for (IllvmDnsRecordW* cur = rec; cur != (IllvmDnsRecordW*)0; cur = cur->pNext) {
        if (cur->wType != (uint16_t)recordType) continue;
        if (recordType == 16) { /* TXT */
            for (uint32_t i = 0; i < cur->Data.TXT.dwStringCount; i++) {
                if (outLen > 0 && outLen < 4095) outBuf[outLen++] = (uint16_t)'\n';
                dns_buf_append_w(outBuf, 4096, &outLen, cur->Data.TXT.pStringArray[i]);
            }
        } else if (recordType == 15) { /* MX */
            if (outLen > 0 && outLen < 4095) outBuf[outLen++] = (uint16_t)'\n';
            dns_buf_append_u16(outBuf, 4096, &outLen, cur->Data.MX.wPreference);
            if (outLen < 4095) outBuf[outLen++] = (uint16_t)'\t';
            dns_buf_append_w(outBuf, 4096, &outLen, cur->Data.MX.pNameExchange);
        } else if (recordType == 33) { /* SRV */
            if (outLen > 0 && outLen < 4095) outBuf[outLen++] = (uint16_t)'\n';
            dns_buf_append_u16(outBuf, 4096, &outLen, cur->Data.SRV.wPriority);
            if (outLen < 4095) outBuf[outLen++] = (uint16_t)'\t';
            dns_buf_append_u16(outBuf, 4096, &outLen, cur->Data.SRV.wWeight);
            if (outLen < 4095) outBuf[outLen++] = (uint16_t)'\t';
            dns_buf_append_u16(outBuf, 4096, &outLen, cur->Data.SRV.wPort);
            if (outLen < 4095) outBuf[outLen++] = (uint16_t)'\t';
            dns_buf_append_w(outBuf, 4096, &outLen, cur->Data.SRV.pNameTarget);
        }
    }

    g_pfn_dns_free(rec, 1 /* DnsFreeRecordList */);
    return illvm_string_from_utf16(outBuf, outLen);
}
