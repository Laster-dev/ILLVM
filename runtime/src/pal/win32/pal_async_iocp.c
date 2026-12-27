/*
 * Win32 平台抽象层 - Zero-Pin IOCP 异步 IO 引擎（kernel32.dll + 动态加载 ws2_32.dll，绝对零 CRT）
 */
#include "illvm/pal_async.h"
#include "illvm/pal.h"
#include "illvm/arc.h"

typedef void*     HANDLE;
typedef void*     HMODULE;
typedef uintptr_t SOCKET;
typedef uint32_t  DWORD;
typedef int32_t   BOOL;

#define INVALID_HANDLE_VALUE   ((HANDLE)(intptr_t)-1)
#define GENERIC_READ           0x80000000u
#define GENERIC_WRITE          0x40000000u
#define FILE_SHARE_READ        0x00000001u
#define FILE_SHARE_WRITE       0x00000002u
#define FILE_SHARE_DELETE      0x00000004u
#define CREATE_NEW             1u
#define CREATE_ALWAYS          2u
#define OPEN_EXISTING          3u
#define OPEN_ALWAYS            4u
#define TRUNCATE_EXISTING      5u
#define FILE_FLAG_OVERLAPPED   0x40000000u
#define ERROR_IO_PENDING       997u
#define WSA_IO_PENDING         997
#define ERROR_HANDLE_EOF       38u
#define ERROR_BROKEN_PIPE      109u
#define ERROR_INVALID_PARAM    87u
#define WAIT_TIMEOUT_ERR       258u
#define ILLVM_IOCP_WAKE_KEY    ((uintptr_t)0x1111ABCDULL)
#define AF_INET_W32            2
#define SOCK_STREAM_W32        1
#define IPPROTO_TCP_W32        6
#define WSA_FLAG_OVERLAPPED    0x01u
#define SOL_SOCKET_W32         0xFFFF
#define SO_UPDATE_ACCEPT_CTX   0x700B
#define SO_UPDATE_CONNECT_CTX  0x7010
#define SIO_GET_EXT_FN_PTR     0xC8000006u

typedef struct Win32Guid {
    uint32_t Data1;
    uint16_t Data2;
    uint16_t Data3;
    uint8_t  Data4[8];
} Win32Guid;

typedef struct Win32SockAddrIn {
    int16_t  sin_family;
    uint16_t sin_port;
    uint32_t sin_addr;
    uint8_t  sin_zero[8];
} Win32SockAddrIn;

typedef struct Win32Overlapped {
    uintptr_t Internal;
    uintptr_t InternalHigh;
    DWORD     Offset;
    DWORD     OffsetHigh;
    HANDLE    hEvent;
} Win32Overlapped;

typedef struct Win32WsaBuf {
    uint32_t len;
    char*    buf;
} Win32WsaBuf;

typedef struct IllvmIocpOp {
    Win32Overlapped            ov;
    void*                      arc_owner;   /* Zero-Pin: 持有 C# byte[] 引用直到 IO 完成 */
    IllvmAsyncIoCallback       cb;
    IllvmAsyncAcceptCallback   accept_cb;
    IllvmAsyncRecvFromCallback recvfrom_cb;
    void*                      ctx;
    int32_t                    op_kind;     /* 0=rw/sendto, 1=accept, 2=connect, 3=recvfrom */
    int64_t                    aux_sock;
    int64_t                    listen_sock;
    Win32SockAddrIn            from_addr;
    int32_t                    from_len;
    DWORD                      wsa_flags;
    uint8_t                    accept_buf[64];
} IllvmIocpOp;

struct IllvmAsyncLoop {
    HANDLE iocp;
};

extern void* memset(void* dst, int val, size_t count);

__declspec(dllimport) HANDLE  __stdcall CreateIoCompletionPort(HANDLE FileHandle, HANDLE ExistingCompletionPort, uintptr_t CompletionKey, DWORD NumberOfConcurrentThreads);
__declspec(dllimport) BOOL    __stdcall GetQueuedCompletionStatus(HANDLE CompletionPort, DWORD* lpNumberOfBytesTransferred, uintptr_t* lpCompletionKey, Win32Overlapped** lpOverlapped, DWORD dwMilliseconds);
__declspec(dllimport) BOOL    __stdcall PostQueuedCompletionStatus(HANDLE CompletionPort, DWORD dwNumberOfBytesTransferred, uintptr_t dwCompletionKey, Win32Overlapped* lpOverlapped);
__declspec(dllimport) HANDLE  __stdcall CreateFileW(const uint16_t* lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void* lpSecurityAttributes, DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) BOOL    __stdcall ReadFile(HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead, DWORD* lpNumberOfBytesRead, Win32Overlapped* lpOverlapped);
__declspec(dllimport) BOOL    __stdcall WriteFile(HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite, DWORD* lpNumberOfBytesWritten, Win32Overlapped* lpOverlapped);
__declspec(dllimport) BOOL    __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD   __stdcall GetLastError(void);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

typedef int (__stdcall *PFN_WSARecv)(SOCKET s, Win32WsaBuf* lpBuffers, DWORD dwBufferCount, DWORD* lpNumberOfBytesRecvd, DWORD* lpFlags, Win32Overlapped* lpOverlapped, void* lpCompletionRoutine);
typedef int (__stdcall *PFN_WSASend)(SOCKET s, Win32WsaBuf* lpBuffers, DWORD dwBufferCount, DWORD* lpNumberOfBytesSent, DWORD dwFlags, Win32Overlapped* lpOverlapped, void* lpCompletionRoutine);
typedef int (__stdcall *PFN_WSARecvFrom)(SOCKET s, Win32WsaBuf* lpBuffers, DWORD dwBufferCount, DWORD* lpNumberOfBytesRecvd, DWORD* lpFlags, void* lpFrom, int* lpFromlen, Win32Overlapped* lpOverlapped, void* lpCompletionRoutine);
typedef int (__stdcall *PFN_WSASendTo)(SOCKET s, Win32WsaBuf* lpBuffers, DWORD dwBufferCount, DWORD* lpNumberOfBytesSent, DWORD dwFlags, const void* lpTo, int iTolen, Win32Overlapped* lpOverlapped, void* lpCompletionRoutine);
typedef int (__stdcall *PFN_WSAGetLastError)(void);
typedef int (__stdcall *PFN_WSAIoctl)(SOCKET s, DWORD dwIoControlCode, void* lpvInBuffer, DWORD cbInBuffer, void* lpvOutBuffer, DWORD cbOutBuffer, DWORD* lpcbBytesReturned, Win32Overlapped* lpOverlapped, void* lpCompletionRoutine);
typedef SOCKET (__stdcall *PFN_WSASocketW)(int af, int type, int protocol, void* lpProtocolInfo, uint32_t g, DWORD dwFlags);
typedef int (__stdcall *PFN_bind)(SOCKET s, const void* name, int namelen);
typedef int (__stdcall *PFN_setsockopt)(SOCKET s, int level, int optname, const char* optval, int optlen);
typedef int (__stdcall *PFN_closesocket)(SOCKET s);
typedef BOOL (__stdcall *PFN_AcceptEx)(SOCKET sListenSocket, SOCKET sAcceptSocket, void* lpOutputBuffer, DWORD dwReceiveDataLength, DWORD dwLocalAddressLength, DWORD dwRemoteAddressLength, DWORD* lpdwBytesReceived, Win32Overlapped* lpOverlapped);
typedef BOOL (__stdcall *PFN_ConnectEx)(SOCKET s, const void* name, int namelen, void* lpSendBuffer, DWORD dwSendDataLength, DWORD* lpdwBytesSent, Win32Overlapped* lpOverlapped);

static PFN_WSARecv         g_wsa_recv = (PFN_WSARecv)0;
static PFN_WSASend         g_wsa_send = (PFN_WSASend)0;
static PFN_WSARecvFrom     g_wsa_recvfrom = (PFN_WSARecvFrom)0;
static PFN_WSASendTo       g_wsa_sendto = (PFN_WSASendTo)0;
static PFN_WSAGetLastError g_wsa_last_err = (PFN_WSAGetLastError)0;
static PFN_WSAIoctl        g_wsa_ioctl = (PFN_WSAIoctl)0;
static PFN_WSASocketW      g_wsa_socket = (PFN_WSASocketW)0;
static PFN_bind            g_wsa_bind = (PFN_bind)0;
static PFN_setsockopt      g_wsa_setsockopt = (PFN_setsockopt)0;
static PFN_closesocket     g_wsa_closesocket = (PFN_closesocket)0;
static int32_t             g_ws2_loaded = 0;

static void ensure_ws2_async(void) {
    if (__atomic_load_n(&g_ws2_loaded, __ATOMIC_ACQUIRE)) return;
    HMODULE mod = LoadLibraryA("ws2_32.dll");
    if (mod) {
        g_wsa_recv = (PFN_WSARecv)GetProcAddress(mod, "WSARecv");
        g_wsa_send = (PFN_WSASend)GetProcAddress(mod, "WSASend");
        g_wsa_recvfrom = (PFN_WSARecvFrom)GetProcAddress(mod, "WSARecvFrom");
        g_wsa_sendto = (PFN_WSASendTo)GetProcAddress(mod, "WSASendTo");
        g_wsa_last_err = (PFN_WSAGetLastError)GetProcAddress(mod, "WSAGetLastError");
        g_wsa_ioctl = (PFN_WSAIoctl)GetProcAddress(mod, "WSAIoctl");
        g_wsa_socket = (PFN_WSASocketW)GetProcAddress(mod, "WSASocketW");
        g_wsa_bind = (PFN_bind)GetProcAddress(mod, "bind");
        g_wsa_setsockopt = (PFN_setsockopt)GetProcAddress(mod, "setsockopt");
        g_wsa_closesocket = (PFN_closesocket)GetProcAddress(mod, "closesocket");
    }
    __atomic_store_n(&g_ws2_loaded, 1, __ATOMIC_RELEASE);
}

IllvmAsyncLoop* illvm_pal_async_loop_create(void) {
    HANDLE iocp = CreateIoCompletionPort(INVALID_HANDLE_VALUE, (HANDLE)0, 0, 0);
    if (!iocp) return (IllvmAsyncLoop*)0;
    IllvmAsyncLoop* loop = (IllvmAsyncLoop*)illvm_pal_alloc_zero(sizeof(IllvmAsyncLoop));
    if (!loop) {
        CloseHandle(iocp);
        return (IllvmAsyncLoop*)0;
    }
    loop->iocp = iocp;
    return loop;
}

void illvm_pal_async_loop_destroy(IllvmAsyncLoop* loop) {
    if (!loop) return;
    if (loop->iocp) CloseHandle(loop->iocp);
    illvm_pal_free(loop);
}

void illvm_pal_async_loop_wake(IllvmAsyncLoop* loop) {
    if (!loop || !loop->iocp) return;
    PostQueuedCompletionStatus(loop->iocp, 0, ILLVM_IOCP_WAKE_KEY, (Win32Overlapped*)0);
}

int32_t illvm_pal_async_loop_poll(IllvmAsyncLoop* loop, int32_t timeout_ms) {
    if (!loop || !loop->iocp) return -1;
    DWORD bytes = 0;
    uintptr_t key = 0;
    Win32Overlapped* ov = (Win32Overlapped*)0;
    DWORD ms = (timeout_ms < 0) ? 0xFFFFFFFFu : (DWORD)timeout_ms;

    BOOL ok = GetQueuedCompletionStatus(loop->iocp, &bytes, &key, &ov, ms);
    if (!ov) {
        if (ok && key == ILLVM_IOCP_WAKE_KEY) return -1;
        return 0; /* timeout */
    }

    int32_t err = 0;
    if (!ok) {
        DWORD le = GetLastError();
        err = (le == ERROR_HANDLE_EOF || le == ERROR_BROKEN_PIPE) ? 0 : (int32_t)le;
    }

    IllvmIocpOp* op = (IllvmIocpOp*)ov;
    void* arc_owner = op->arc_owner;
    IllvmAsyncIoCallback cb = op->cb;
    IllvmAsyncAcceptCallback accept_cb = op->accept_cb;
    IllvmAsyncRecvFromCallback recvfrom_cb = op->recvfrom_cb;
    void* ctx = op->ctx;
    int32_t op_kind = op->op_kind;
    int64_t aux_sock = op->aux_sock;
    int64_t listen_sock = op->listen_sock;
    uint32_t from_ip = op->from_addr.sin_addr;
    uint16_t from_port_net = op->from_addr.sin_port;
    illvm_pal_free(op);

    if (op_kind == 1) {
        if (err == 0) {
            if (g_wsa_setsockopt) {
                SOCKET ls = (SOCKET)(uintptr_t)listen_sock;
                g_wsa_setsockopt((SOCKET)(uintptr_t)aux_sock, SOL_SOCKET_W32, SO_UPDATE_ACCEPT_CTX, (const char*)&ls, (int)sizeof(ls));
            }
            if (accept_cb) accept_cb(ctx, aux_sock, 0);
        } else {
            if (aux_sock >= 0 && g_wsa_closesocket) g_wsa_closesocket((SOCKET)(uintptr_t)aux_sock);
            if (accept_cb) accept_cb(ctx, -1, err);
        }
    } else if (op_kind == 2) {
        if (err == 0 && g_wsa_setsockopt) {
            g_wsa_setsockopt((SOCKET)(uintptr_t)aux_sock, SOL_SOCKET_W32, SO_UPDATE_CONNECT_CTX, (const char*)0, 0);
        }
        if (cb) cb(ctx, 0, err);
    } else if (op_kind == 3) {
        int32_t port = (int32_t)(((from_port_net & 0xFFu) << 8) | ((from_port_net >> 8) & 0xFFu));
        if (recvfrom_cb) recvfrom_cb(ctx, (int32_t)bytes, from_ip, port, err);
    } else {
        if (cb) cb(ctx, (int32_t)bytes, err);
    }
    if (arc_owner) illvm_arc_release(arc_owner);
    return 1;
}

int32_t illvm_pal_async_bind_socket(IllvmAsyncLoop* loop, int64_t sock) {
    if (!loop || !loop->iocp || sock < 0) return 0;
    HANDLE h = CreateIoCompletionPort((HANDLE)(uintptr_t)sock, loop->iocp, 1, 0);
    if (h != (HANDLE)0) return 1;
    /* 若该 socket 已经绑定过此 IOCP，Win32 返回 ERROR_INVALID_PARAMETER(87)，视为成功 */
    return (GetLastError() == ERROR_INVALID_PARAM) ? 1 : 0;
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
    if (!loop || sock < 0 || !buf_ptr || len < 0) return 0;
    ensure_ws2_async();
    if (!g_wsa_recv) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->cb = cb;
    op->ctx = ctx;

    Win32WsaBuf wbuf;
    wbuf.len = (uint32_t)len;
    wbuf.buf = (char*)buf_ptr;
    op->wsa_flags = 0;
    DWORD recvd = 0;

    int rc = g_wsa_recv((SOCKET)(uintptr_t)sock, &wbuf, 1, &recvd, &op->wsa_flags, &op->ov, (void*)0);
    if (rc == 0) {
        /* 已同步完成，但 Win32 IOCP 默认仍会向完成端口投递完成包，由 loop_poll 统一释放与回调 */
        return 1;
    }
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) {
        return 1;
    }
    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    if (cb) cb(ctx, 0, werr);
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
    if (!loop || sock < 0 || !buf_ptr || len < 0) return 0;
    ensure_ws2_async();
    if (!g_wsa_send) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->cb = cb;
    op->ctx = ctx;

    Win32WsaBuf wbuf;
    wbuf.len = (uint32_t)len;
    wbuf.buf = (char*)buf_ptr;
    DWORD sent = 0;

    int rc = g_wsa_send((SOCKET)(uintptr_t)sock, &wbuf, 1, &sent, 0, &op->ov, (void*)0);
    if (rc == 0) return 1;
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) return 1;

    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    if (cb) cb(ctx, 0, werr);
    return 1;
}

int32_t illvm_pal_async_sock_accept(
    IllvmAsyncLoop* loop,
    int64_t listen_sock,
    IllvmAsyncAcceptCallback cb,
    void* ctx)
{
    if (!loop || listen_sock < 0 || !cb) return 0;
    ensure_ws2_async();
    if (!g_wsa_ioctl || !g_wsa_socket || !g_wsa_closesocket) return 0;
    illvm_pal_async_bind_socket(loop, listen_sock);

    Win32Guid guid_acceptex = { 0xb5367df1u, 0xcbacu, 0x11cfu, { 0x95, 0xca, 0x00, 0x80, 0x5f, 0x48, 0xa1, 0x92 } };
    PFN_AcceptEx pfn_acceptex = (PFN_AcceptEx)0;
    DWORD bytes_ret = 0;
    if (g_wsa_ioctl((SOCKET)(uintptr_t)listen_sock, SIO_GET_EXT_FN_PTR,
                    &guid_acceptex, (DWORD)sizeof(guid_acceptex),
                    &pfn_acceptex, (DWORD)sizeof(pfn_acceptex),
                    &bytes_ret, (Win32Overlapped*)0, (void*)0) != 0 || !pfn_acceptex) {
        return 0;
    }

    SOCKET accept_sock = g_wsa_socket(AF_INET_W32, SOCK_STREAM_W32, IPPROTO_TCP_W32, (void*)0, 0, WSA_FLAG_OVERLAPPED);
    if (accept_sock == (SOCKET)(intptr_t)-1) return 0;

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) {
        g_wsa_closesocket(accept_sock);
        return 0;
    }
    op->accept_cb = cb;
    op->ctx = ctx;
    op->op_kind = 1;
    op->aux_sock = (int64_t)(uintptr_t)accept_sock;
    op->listen_sock = listen_sock;

    DWORD recvd = 0;
    BOOL ok = pfn_acceptex((SOCKET)(uintptr_t)listen_sock, accept_sock, op->accept_buf, 0, 32, 32, &recvd, &op->ov);
    if (ok) return 1;
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) return 1;

    g_wsa_closesocket(accept_sock);
    illvm_pal_free(op);
    cb(ctx, -1, werr);
    return 1;
}

int32_t illvm_pal_async_sock_connect_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    uint32_t ip_net,
    int32_t port,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    if (!loop || sock < 0 || !cb) return 0;
    ensure_ws2_async();
    if (!g_wsa_ioctl || !g_wsa_bind) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    /* ConnectEx requires the socket to be bound to a local address first */
    Win32SockAddrIn local_sa;
    memset(&local_sa, 0, sizeof(local_sa));
    local_sa.sin_family = AF_INET_W32;
    g_wsa_bind((SOCKET)(uintptr_t)sock, &local_sa, (int)sizeof(local_sa));

    Win32Guid guid_connectex = { 0x25a207b9u, 0xddf3u, 0x4660u, { 0x8e, 0xe9, 0x76, 0xe5, 0x8c, 0x74, 0x06, 0x3e } };
    PFN_ConnectEx pfn_connectex = (PFN_ConnectEx)0;
    DWORD bytes_ret = 0;
    if (g_wsa_ioctl((SOCKET)(uintptr_t)sock, SIO_GET_EXT_FN_PTR,
                    &guid_connectex, (DWORD)sizeof(guid_connectex),
                    &pfn_connectex, (DWORD)sizeof(pfn_connectex),
                    &bytes_ret, (Win32Overlapped*)0, (void*)0) != 0 || !pfn_connectex) {
        return 0;
    }

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    op->cb = cb;
    op->ctx = ctx;
    op->op_kind = 2;
    op->aux_sock = sock;

    Win32SockAddrIn remote_sa;
    memset(&remote_sa, 0, sizeof(remote_sa));
    remote_sa.sin_family = AF_INET_W32;
    remote_sa.sin_port = (uint16_t)(((uint16_t)(port & 0xFF) << 8) | (uint16_t)((port >> 8) & 0xFF));
    remote_sa.sin_addr = ip_net;

    DWORD sent = 0;
    BOOL ok = pfn_connectex((SOCKET)(uintptr_t)sock, &remote_sa, (int)sizeof(remote_sa), (void*)0, 0, &sent, &op->ov);
    if (ok) return 1;
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) return 1;

    illvm_pal_free(op);
    cb(ctx, 0, werr);
    return 1;
}

int32_t illvm_pal_async_sock_recvfrom_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncRecvFromCallback cb,
    void* ctx)
{
    if (!loop || sock < 0 || !buf_ptr || len < 0 || !cb) return 0;
    ensure_ws2_async();
    if (!g_wsa_recvfrom) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->recvfrom_cb = cb;
    op->ctx = ctx;
    op->op_kind = 3;
    op->from_len = (int32_t)sizeof(Win32SockAddrIn);

    Win32WsaBuf wbuf;
    wbuf.len = (uint32_t)len;
    wbuf.buf = (char*)buf_ptr;
    op->wsa_flags = 0;
    DWORD recvd = 0;

    int rc = g_wsa_recvfrom((SOCKET)(uintptr_t)sock, &wbuf, 1, &recvd, &op->wsa_flags, &op->from_addr, &op->from_len, &op->ov, (void*)0);
    if (rc == 0) return 1;
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) return 1;

    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    cb(ctx, 0, 0, 0, werr);
    return 1;
}

int32_t illvm_pal_async_sock_sendto_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    uint32_t ip_net,
    int32_t port,
    IllvmAsyncIoCallback cb,
    void* ctx)
{
    if (!loop || sock < 0 || !buf_ptr || len < 0 || !cb) return 0;
    ensure_ws2_async();
    if (!g_wsa_sendto) return 0;
    illvm_pal_async_bind_socket(loop, sock);

    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->cb = cb;
    op->ctx = ctx;
    op->op_kind = 0;

    Win32SockAddrIn remote_sa;
    memset(&remote_sa, 0, sizeof(remote_sa));
    remote_sa.sin_family = AF_INET_W32;
    remote_sa.sin_port = (uint16_t)(((uint16_t)(port & 0xFF) << 8) | (uint16_t)((port >> 8) & 0xFF));
    remote_sa.sin_addr = ip_net;

    Win32WsaBuf wbuf;
    wbuf.len = (uint32_t)len;
    wbuf.buf = (char*)buf_ptr;
    DWORD sent = 0;

    int rc = g_wsa_sendto((SOCKET)(uintptr_t)sock, &wbuf, 1, &sent, 0, &remote_sa, (int)sizeof(remote_sa), &op->ov, (void*)0);
    if (rc == 0) return 1;
    int werr = g_wsa_last_err ? g_wsa_last_err() : (int)GetLastError();
    if (werr == WSA_IO_PENDING) return 1;

    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    cb(ctx, 0, werr);
    return 1;
}

void* illvm_pal_async_file_open(
    IllvmAsyncLoop* loop,
    const uint16_t* path,
    int32_t mode,
    int32_t access,
    int32_t share)
{
    if (!loop || !loop->iocp || !path) return (void*)0;
    DWORD dwAccess = 0;
    if (access & 1) dwAccess |= GENERIC_READ;
    if (access & 2) dwAccess |= GENERIC_WRITE;

    DWORD dwShare = 0;
    if (share & 1) dwShare |= FILE_SHARE_READ;
    if (share & 2) dwShare |= FILE_SHARE_WRITE;
    if (share & 4) dwShare |= FILE_SHARE_DELETE;

    DWORD dwDisp = OPEN_EXISTING;
    if (mode == 1) dwDisp = CREATE_NEW;
    else if (mode == 2) dwDisp = CREATE_ALWAYS;
    else if (mode == 3) dwDisp = OPEN_EXISTING;
    else if (mode == 4) dwDisp = OPEN_ALWAYS;
    else if (mode == 5) dwDisp = TRUNCATE_EXISTING;
    else if (mode == 6) dwDisp = OPEN_ALWAYS;

    HANDLE h = CreateFileW(path, dwAccess, dwShare, (void*)0, dwDisp, FILE_FLAG_OVERLAPPED, (void*)0);
    if (h == INVALID_HANDLE_VALUE) return (void*)0;
    CreateIoCompletionPort(h, loop->iocp, 2, 0);
    return h;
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
    if (!loop || !file_handle || !buf_ptr || len < 0) return 0;
    CreateIoCompletionPort((HANDLE)file_handle, loop->iocp, 2, 0);
    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->cb = cb;
    op->ctx = ctx;
    op->ov.Offset = (DWORD)((uint64_t)offset & 0xFFFFFFFFULL);
    op->ov.OffsetHigh = (DWORD)(((uint64_t)offset >> 32) & 0xFFFFFFFFULL);

    DWORD nread = 0;
    BOOL ok = ReadFile((HANDLE)file_handle, buf_ptr, (DWORD)len, &nread, &op->ov);
    if (ok) return 1;
    DWORD le = GetLastError();
    if (le == ERROR_IO_PENDING) return 1;

    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    if (cb) cb(ctx, 0, (le == ERROR_HANDLE_EOF || le == ERROR_BROKEN_PIPE) ? 0 : (int32_t)le);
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
    if (!loop || !file_handle || !buf_ptr || len < 0) return 0;
    CreateIoCompletionPort((HANDLE)file_handle, loop->iocp, 2, 0);
    IllvmIocpOp* op = (IllvmIocpOp*)illvm_pal_alloc_zero(sizeof(IllvmIocpOp));
    if (!op) return 0;
    if (arc_owner) illvm_arc_retain(arc_owner);
    op->arc_owner = arc_owner;
    op->cb = cb;
    op->ctx = ctx;
    op->ov.Offset = (DWORD)((uint64_t)offset & 0xFFFFFFFFULL);
    op->ov.OffsetHigh = (DWORD)(((uint64_t)offset >> 32) & 0xFFFFFFFFULL);

    DWORD written = 0;
    BOOL ok = WriteFile((HANDLE)file_handle, buf_ptr, (DWORD)len, &written, &op->ov);
    if (ok) return 1;
    DWORD le = GetLastError();
    if (le == ERROR_IO_PENDING) return 1;

    if (arc_owner) illvm_arc_release(arc_owner);
    illvm_pal_free(op);
    if (cb) cb(ctx, 0, (int32_t)le);
    return 1;
}

void illvm_pal_async_file_close(void* file_handle) {
    if (file_handle) CloseHandle((HANDLE)file_handle);
}
