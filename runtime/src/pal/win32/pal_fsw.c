/*
 * Win32 平台抽象层 - FileSystemWatcher（纯 kernel32.dll ReadDirectoryChangesW，绝对零 CRT）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

extern uint16_t* illvm_marshal_string_to_utf16(IllvmString* s);
extern void      illvm_marshal_free(void* p);

typedef uint32_t DWORD;
typedef int32_t  BOOL;
typedef void*    HANDLE;

typedef struct _ILLVM_OVERLAPPED {
    uintptr_t Internal;
    uintptr_t InternalHigh;
    DWORD     Offset;
    DWORD     OffsetHigh;
    HANDLE    hEvent;
} ILLVM_OVERLAPPED;

typedef struct _IllvmFswContext {
    HANDLE hDir;
    HANDLE hIoEvent;
    HANDLE hStopEvent;
} IllvmFswContext;

#define INVALID_HANDLE_VALUE        ((HANDLE)(intptr_t)-1)
#define FILE_LIST_DIRECTORY         0x00000001U
#define FILE_SHARE_READ             0x00000001U
#define FILE_SHARE_WRITE            0x00000002U
#define FILE_SHARE_DELETE           0x00000004U
#define OPEN_EXISTING               3U
#define FILE_FLAG_BACKUP_SEMANTICS  0x02000000U
#define FILE_FLAG_OVERLAPPED        0x40000000U
#define CP_UTF8                     65001U

#define INFINITE                    0xFFFFFFFFU
#define WAIT_OBJECT_0               0x00000000U

#define ERROR_INVALID_HANDLE        6U
#define ERROR_OPERATION_ABORTED     995U
#define ERROR_NOTIFY_CLEANUP        996U
#define ERROR_IO_PENDING            997U
#define ERROR_NOTIFY_ENUM_DIR       1022U

__declspec(dllimport) HANDLE  __stdcall CreateFileW(
    const uint16_t* lpFileName,
    DWORD dwDesiredAccess,
    DWORD dwShareMode,
    void* lpSecurityAttributes,
    DWORD dwCreationDisposition,
    DWORD dwFlagsAndAttributes,
    HANDLE hTemplateFile);

__declspec(dllimport) BOOL    __stdcall ReadDirectoryChangesW(
    HANDLE hDirectory,
    void* lpBuffer,
    DWORD nBufferLength,
    BOOL bWatchSubtree,
    DWORD dwNotifyFilter,
    DWORD* lpBytesReturned,
    ILLVM_OVERLAPPED* lpOverlapped,
    void* lpCompletionRoutine);

__declspec(dllimport) BOOL    __stdcall GetOverlappedResult(
    HANDLE hFile,
    ILLVM_OVERLAPPED* lpOverlapped,
    DWORD* lpNumberOfBytesTransferred,
    BOOL bWait);

__declspec(dllimport) HANDLE  __stdcall CreateEventW(
    void* lpEventAttributes,
    BOOL bManualReset,
    BOOL bInitialState,
    const uint16_t* lpName);

__declspec(dllimport) BOOL    __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) BOOL    __stdcall ResetEvent(HANDLE hEvent);
__declspec(dllimport) DWORD   __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD   __stdcall WaitForMultipleObjects(DWORD nCount, const HANDLE* lpHandles, BOOL bWaitAll, DWORD dwMilliseconds);
__declspec(dllimport) BOOL    __stdcall CancelIoEx(HANDLE hFile, ILLVM_OVERLAPPED* lpOverlapped);
__declspec(dllimport) BOOL    __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD   __stdcall GetLastError(void);

__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage,
    DWORD dwFlags,
    const uint16_t* lpWideCharStr,
    int32_t cchWideChar,
    char* lpMultiByteStr,
    int32_t cbMultiByte,
    const char* lpDefaultChar,
    BOOL* lpUsedDefaultChar);

HANDLE illvm_fsw_open(IllvmString* dirPath) {
    if (!dirPath || dirPath->length <= 0) return (HANDLE)0;
    uint16_t* wPath = illvm_marshal_string_to_utf16(dirPath);
    if (!wPath) return (HANDLE)0;

    HANDLE hDir = CreateFileW(
        wPath,
        FILE_LIST_DIRECTORY,
        FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
        (void*)0,
        OPEN_EXISTING,
        FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OVERLAPPED,
        (HANDLE)0);
    illvm_marshal_free(wPath);

    if (hDir == INVALID_HANDLE_VALUE) return (HANDLE)0;

    HANDLE hIoEvent = CreateEventW((void*)0, 1, 0, (const uint16_t*)0);
    HANDLE hStopEvent = CreateEventW((void*)0, 1, 0, (const uint16_t*)0);
    if (!hIoEvent || !hStopEvent) {
        if (hIoEvent) CloseHandle(hIoEvent);
        if (hStopEvent) CloseHandle(hStopEvent);
        CloseHandle(hDir);
        return (HANDLE)0;
    }

    IllvmFswContext* ctx = (IllvmFswContext*)illvm_pal_alloc_zero(sizeof(IllvmFswContext));
    if (!ctx) {
        CloseHandle(hIoEvent);
        CloseHandle(hStopEvent);
        CloseHandle(hDir);
        return (HANDLE)0;
    }
    ctx->hDir = hDir;
    ctx->hIoEvent = hIoEvent;
    ctx->hStopEvent = hStopEvent;
    return (HANDLE)ctx;
}

/*
 * 阻塞等待目录变更记录（通过 OVERLAPPED + StopEvent 实现零竞态 CancelIoEx 安全退出）：
 *   > 0 : 写入 buffer 的有效字节数（FILE_NOTIFY_INFORMATION 链表）
 *     0 : 已被 illvm_fsw_cancel / CloseHandle 正常中止
 *    -2 : 内核通知缓冲区溢出（bytesReturned == 0 或 ERROR_NOTIFY_ENUM_DIR）
 *    -1 : 其他 Win32 错误
 */
int32_t illvm_fsw_read(HANDLE handle, IllvmArray* buffer, int32_t includeSubdirs, int32_t notifyFilter) {
    IllvmFswContext* ctx = (IllvmFswContext*)handle;
    if (!ctx || !ctx->hDir || !buffer || buffer->length < 16) {
        return -1;
    }

    if (WaitForSingleObject(ctx->hStopEvent, 0) == WAIT_OBJECT_0) {
        return 0;
    }

    ResetEvent(ctx->hIoEvent);
    ILLVM_OVERLAPPED ov;
    ov.Internal = 0;
    ov.InternalHigh = 0;
    ov.Offset = 0;
    ov.OffsetHigh = 0;
    ov.hEvent = ctx->hIoEvent;

    DWORD bytesReturned = 0;
    BOOL ok = ReadDirectoryChangesW(
        ctx->hDir,
        (void*)(buffer + 1),
        (DWORD)buffer->length,
        includeSubdirs ? 1 : 0,
        (DWORD)notifyFilter,
        &bytesReturned,
        &ov,
        (void*)0);

    if (!ok) {
        DWORD err = GetLastError();
        if (err != ERROR_IO_PENDING) {
            if (err == ERROR_OPERATION_ABORTED || err == ERROR_INVALID_HANDLE || err == ERROR_NOTIFY_CLEANUP) {
                return 0;
            }
            if (err == ERROR_NOTIFY_ENUM_DIR) {
                return -2;
            }
            return -1;
        }
    }

    HANDLE waitHandles[2];
    waitHandles[0] = ctx->hStopEvent;
    waitHandles[1] = ctx->hIoEvent;
    DWORD wr = WaitForMultipleObjects(2, waitHandles, 0, INFINITE);

    if (wr == WAIT_OBJECT_0) {
        CancelIoEx(ctx->hDir, &ov);
        GetOverlappedResult(ctx->hDir, &ov, &bytesReturned, 1);
        return 0;
    }

    if (wr == WAIT_OBJECT_0 + 1) {
        if (!GetOverlappedResult(ctx->hDir, &ov, &bytesReturned, 1)) {
            DWORD err = GetLastError();
            if (err == ERROR_OPERATION_ABORTED || err == ERROR_INVALID_HANDLE || err == ERROR_NOTIFY_CLEANUP) {
                return 0;
            }
            if (err == ERROR_NOTIFY_ENUM_DIR) {
                return -2;
            }
            return -1;
        }
        if (bytesReturned == 0) return -2;
        return (int32_t)bytesReturned;
    }

    CancelIoEx(ctx->hDir, &ov);
    GetOverlappedResult(ctx->hDir, &ov, &bytesReturned, 1);
    return -1;
}

void illvm_fsw_cancel(HANDLE handle) {
    IllvmFswContext* ctx = (IllvmFswContext*)handle;
    if (!ctx) return;
    if (ctx->hStopEvent) SetEvent(ctx->hStopEvent);
    if (ctx->hDir && ctx->hDir != INVALID_HANDLE_VALUE) {
        CancelIoEx(ctx->hDir, (ILLVM_OVERLAPPED*)0);
    }
}

void illvm_fsw_close(HANDLE handle) {
    IllvmFswContext* ctx = (IllvmFswContext*)handle;
    if (!ctx) return;
    if (ctx->hStopEvent) SetEvent(ctx->hStopEvent);
    if (ctx->hDir && ctx->hDir != INVALID_HANDLE_VALUE) {
        CancelIoEx(ctx->hDir, (ILLVM_OVERLAPPED*)0);
        CloseHandle(ctx->hDir);
    }
    if (ctx->hIoEvent) CloseHandle(ctx->hIoEvent);
    if (ctx->hStopEvent) CloseHandle(ctx->hStopEvent);
    illvm_pal_free(ctx);
}

IllvmString* illvm_fsw_decode_name(IllvmArray* buffer, int32_t byteOffset, int32_t byteLength) {
    if (!buffer || byteOffset < 0 || byteLength <= 0 || (byteLength & 1) != 0) {
        return illvm_string_alloc(0);
    }
    if (byteOffset > buffer->length || byteLength > buffer->length - byteOffset) {
        return illvm_string_alloc(0);
    }
    const uint16_t* w = (const uint16_t*)((const uint8_t*)(buffer + 1) + byteOffset);
    int32_t wlen = byteLength / 2;
    int32_t u8len = WideCharToMultiByte(CP_UTF8, 0, w, wlen, (char*)0, 0, (const char*)0, (BOOL*)0);
    if (u8len <= 0) return illvm_string_alloc(0);
    IllvmString* s = illvm_string_alloc(u8len);
    WideCharToMultiByte(CP_UTF8, 0, w, wlen, s->data, u8len, (const char*)0, (BOOL*)0);
    return s;
}
