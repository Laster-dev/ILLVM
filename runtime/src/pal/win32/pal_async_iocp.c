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
#define ERROR_INVALID_PARAM    87u
#define WAIT_TIMEOUT_ERR       258u
#define ILLVM_IOCP_WAKE_KEY    ((uintptr_t)0x1111ABCDULL)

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
    Win32Overlapped      ov;
    void*                arc_owner;   /* Zero-Pin: 持有 C# byte[] 引用直到 IO 完成 */
    IllvmAsyncIoCallback cb;
    void*                ctx;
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
typedef int (__stdcall *PFN_WSAGetLastError)(void);

static PFN_WSARecv         g_wsa_recv = (PFN_WSARecv)0;
static PFN_WSASend         g_wsa_send = (PFN_WSASend)0;
static PFN_WSAGetLastError g_wsa_last_err = (PFN_WSAGetLastError)0;
static int32_t             g_ws2_loaded = 0;

static void ensure_ws2_async(void) {
    if (__atomic_load_n(&g_ws2_loaded, __ATOMIC_ACQUIRE)) return;
    HMODULE mod = LoadLibraryA("ws2_32.dll");
    if (mod) {
        g_wsa_recv = (PFN_WSARecv)GetProcAddress(mod, "WSARecv");
        g_wsa_send = (PFN_WSASend)GetProcAddress(mod, "WSASend");
        g_wsa_last_err = (PFN_WSAGetLastError)GetProcAddress(mod, "WSAGetLastError");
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
        err = (le == ERROR_HANDLE_EOF) ? 0 : (int32_t)le;
    }

    IllvmIocpOp* op = (IllvmIocpOp*)ov;
    void* arc_owner = op->arc_owner;
    IllvmAsyncIoCallback cb = op->cb;
    void* ctx = op->ctx;
    illvm_pal_free(op);

    if (cb) cb(ctx, (int32_t)bytes, err);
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
    DWORD flags = 0;
    DWORD recvd = 0;

    int rc = g_wsa_recv((SOCKET)(uintptr_t)sock, &wbuf, 1, &recvd, &flags, &op->ov, (void*)0);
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
    if (cb) cb(ctx, 0, (le == ERROR_HANDLE_EOF) ? 0 : (int32_t)le);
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
