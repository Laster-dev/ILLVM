/*
 * Win32 平台抽象层 - 子进程标准流重定向管道（纯 kernel32.dll，绝对零 CRT）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

extern void* memset(void* dst, int val, size_t count);

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
#define HANDLE_FLAG_INHERIT  0x00000001u
#define STARTF_USESTDHANDLES 0x00000100u
#define STD_INPUT_HANDLE     ((DWORD)-10)
#define STD_OUTPUT_HANDLE    ((DWORD)-11)
#define STD_ERROR_HANDLE     ((DWORD)-12)
#define ERROR_HANDLE_EOF     38u
#define ERROR_BROKEN_PIPE    109u
#define ERROR_IO_PENDING     997u
#define PIPE_ACCESS_INBOUND  0x00000001u
#define FILE_FLAG_OVERLAPPED 0x40000000u
#define GENERIC_WRITE        0x40000000u
#define OPEN_EXISTING        3u

typedef struct Win32ProcOverlapped {
    uintptr_t Internal;
    uintptr_t InternalHigh;
    DWORD     Offset;
    DWORD     OffsetHigh;
    HANDLE    hEvent;
} Win32ProcOverlapped;

typedef struct Win32SecurityAttributes {
    DWORD nLength;
    void* lpSecurityDescriptor;
    BOOL  bInheritHandle;
} Win32SecurityAttributes;

typedef struct Win32StartupInfoW {
    DWORD     cb;
    uint16_t* lpReserved;
    uint16_t* lpDesktop;
    uint16_t* lpTitle;
    DWORD     dwX, dwY, dwXSize, dwYSize;
    DWORD     dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
    uint16_t  wShowWindow, cbReserved2;
    uint8_t*  lpReserved2;
    HANDLE    hStdInput, hStdOutput, hStdError;
} Win32StartupInfoW;

typedef struct Win32ProcessInfo {
    HANDLE hProcess;
    HANDLE hThread;
    DWORD  dwProcessId;
    DWORD  dwThreadId;
} Win32ProcessInfo;

__declspec(dllimport) BOOL   __stdcall CreatePipe(
    HANDLE* hReadPipe, HANDLE* hWritePipe,
    Win32SecurityAttributes* lpPipeAttributes, DWORD nSize);
__declspec(dllimport) BOOL   __stdcall SetHandleInformation(
    HANDLE hObject, DWORD dwMask, DWORD dwFlags);
__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL   __stdcall CreateProcessW(
    const uint16_t* lpApplicationName, uint16_t* lpCommandLine,
    void* lpProcessAttributes, void* lpThreadAttributes,
    BOOL bInheritHandles, DWORD dwCreationFlags, void* lpEnvironment,
    const uint16_t* lpCurrentDirectory, Win32StartupInfoW* lpStartupInfo,
    Win32ProcessInfo* lpProcessInformation);
__declspec(dllimport) BOOL   __stdcall ReadFile(
    HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead,
    DWORD* lpNumberOfBytesRead, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall WriteFile(
    HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite,
    DWORD* lpNumberOfBytesWritten, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD  __stdcall GetLastError(void);
__declspec(dllimport) DWORD  __stdcall GetCurrentProcessId(void);
__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(
    const uint16_t* lpName, DWORD dwOpenMode, DWORD dwPipeMode,
    DWORD nMaxInstances, DWORD nOutBufferSize, DWORD nInBufferSize,
    DWORD nDefaultTimeOut, void* lpSecurityAttributes);
__declspec(dllimport) HANDLE __stdcall CreateFileW(
    const uint16_t* lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode,
    Win32SecurityAttributes* lpSecurityAttributes, DWORD dwCreationDisposition,
    DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) HANDLE __stdcall CreateEventW(
    void* lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const uint16_t* lpName);
__declspec(dllimport) BOOL   __stdcall GetOverlappedResult(
    HANDLE hFile, Win32ProcOverlapped* lpOverlapped, DWORD* lpNumberOfBytesTransferred, BOOL bWait);

static volatile uint32_t g_proc_pipe_seq = 0;

static void append_u32_utf16(uint16_t* dst, int* pos, uint32_t v) {
    uint16_t tmp[12];
    int n = 0;
    do {
        tmp[n++] = (uint16_t)('0' + (v % 10u));
        v /= 10u;
    } while (v != 0u);
    while (n > 0) dst[(*pos)++] = tmp[--n];
}

static int create_overlapped_read_pipe(HANDLE* outRead, HANDLE* outWrite, Win32SecurityAttributes* childSa) {
    static const char prefix[] = "\\\\.\\pipe\\illvm_p_";
    uint16_t name[64];
    int p = 0;
    for (int i = 0; prefix[i]; i++) name[p++] = (uint16_t)prefix[i];
    append_u32_utf16(name, &p, GetCurrentProcessId());
    name[p++] = (uint16_t)'_';
    uint32_t seq = __atomic_add_fetch(&g_proc_pipe_seq, 1u, __ATOMIC_RELAXED);
    append_u32_utf16(name, &p, seq);
    name[p] = 0;

    HANDLE hRead = CreateNamedPipeW(
        name,
        PIPE_ACCESS_INBOUND | FILE_FLAG_OVERLAPPED,
        0 /* PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT */,
        1, 65536, 65536, 0, (void*)0);
    if (hRead == INVALID_HANDLE_VALUE || !hRead) return 0;

    HANDLE hWrite = CreateFileW(name, GENERIC_WRITE, 0, childSa, OPEN_EXISTING, 0, (HANDLE)0);
    if (hWrite == INVALID_HANDLE_VALUE || !hWrite) {
        CloseHandle(hRead);
        return 0;
    }

    *outRead = hRead;
    *outWrite = hWrite;
    return 1;
}

static void close_if_valid(HANDLE* h) {
    if (*h && *h != INVALID_HANDLE_VALUE) {
        CloseHandle(*h);
    }
    *h = (HANDLE)0;
}

void* illvm_process_start_redirected(
    IllvmString* cmdLine,
    IllvmString* workingDir,
    int32_t redirectIn,
    int32_t redirectOut,
    int32_t redirectErr,
    int32_t* outPid,
    void** outStdinWrite,
    void** outStdoutRead,
    void** outStderrRead)
{
    if (outPid)        *outPid        = 0;
    if (outStdinWrite) *outStdinWrite = (void*)0;
    if (outStdoutRead) *outStdoutRead = (void*)0;
    if (outStderrRead) *outStderrRead = (void*)0;

    if (!cmdLine || cmdLine->length <= 0) return (void*)0;

    HANDLE inRead   = (HANDLE)0, inWrite  = (HANDLE)0;
    HANDLE outRead  = (HANDLE)0, outWrite = (HANDLE)0;
    HANDLE errRead  = (HANDLE)0, errWrite = (HANDLE)0;

    Win32SecurityAttributes sa;
    sa.nLength = (DWORD)sizeof(sa);
    sa.lpSecurityDescriptor = (void*)0;
    sa.bInheritHandle = 1;

    if (redirectIn) {
        if (!CreatePipe(&inRead, &inWrite, &sa, 0) ||
            !SetHandleInformation(inWrite, HANDLE_FLAG_INHERIT, 0)) {
            goto fail;
        }
    }
    if (redirectOut) {
        if (!create_overlapped_read_pipe(&outRead, &outWrite, &sa)) {
            goto fail;
        }
    }
    if (redirectErr) {
        if (!create_overlapped_read_pipe(&errRead, &errWrite, &sa)) {
            goto fail;
        }
    }

    /* CreateProcessW 可能就地修改 lpCommandLine，必须拷贝为可写 UTF-16 缓冲区 */
    size_t cmdChars = (size_t)cmdLine->length;
    uint16_t* wCmd = (uint16_t*)illvm_pal_alloc((cmdChars + 1) * sizeof(uint16_t));
    if (!wCmd) goto fail;
    for (size_t i = 0; i < cmdChars; i++) {
        wCmd[i] = cmdLine->data[i];
    }
    wCmd[cmdChars] = 0;

    const uint16_t* wWorkDir = (workingDir && workingDir->length > 0)
        ? workingDir->data
        : (const uint16_t*)0;

    Win32StartupInfoW si;
    Win32ProcessInfo pi;
    memset(&si, 0, sizeof(si));
    memset(&pi, 0, sizeof(pi));
    si.cb = (DWORD)sizeof(si);

    BOOL inherit = 0;
    if (redirectIn || redirectOut || redirectErr) {
        si.dwFlags |= STARTF_USESTDHANDLES;
        si.hStdInput  = redirectIn  ? inRead   : GetStdHandle(STD_INPUT_HANDLE);
        si.hStdOutput = redirectOut ? outWrite : GetStdHandle(STD_OUTPUT_HANDLE);
        si.hStdError  = redirectErr ? errWrite : GetStdHandle(STD_ERROR_HANDLE);
        inherit = 1;
    }

    BOOL ok = CreateProcessW(
        (const uint16_t*)0, wCmd,
        (void*)0, (void*)0,
        inherit, 0, (void*)0,
        wWorkDir, &si, &pi);

    illvm_pal_free(wCmd);

    /* 立即关闭父进程持有的子进程侧管道端，确保子进程退出时读端正常收到 EOF */
    close_if_valid(&inRead);
    close_if_valid(&outWrite);
    close_if_valid(&errWrite);

    if (!ok) {
        close_if_valid(&inWrite);
        close_if_valid(&outRead);
        close_if_valid(&errRead);
        return (void*)0;
    }

    CloseHandle(pi.hThread);
    if (outPid) *outPid = (int32_t)pi.dwProcessId;

    if (outStdinWrite) *outStdinWrite = inWrite;
    else close_if_valid(&inWrite);

    if (outStdoutRead) *outStdoutRead = outRead;
    else close_if_valid(&outRead);

    if (outStderrRead) *outStderrRead = errRead;
    else close_if_valid(&errRead);

    return pi.hProcess;

fail:
    close_if_valid(&inRead);
    close_if_valid(&inWrite);
    close_if_valid(&outRead);
    close_if_valid(&outWrite);
    close_if_valid(&errRead);
    close_if_valid(&errWrite);
    return (void*)0;
}

int32_t illvm_proc_pipe_read(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || handle == INVALID_HANDLE_VALUE || !buf) return -1;
    if (offset < 0 || count < 0 || offset > buf->length || count > buf->length - offset) return -1;
    if (count == 0) return 0;

    HANDLE ev = CreateEventW((void*)0, 1, 0, (const uint16_t*)0);
    if (!ev) return -1;

    Win32ProcOverlapped ov;
    memset(&ov, 0, sizeof(ov));
    /* Bit 0 = 1 suppresses IOCP completion packet for this synchronous read */
    ov.hEvent = (HANDLE)((uintptr_t)ev | (uintptr_t)1);

    DWORD nread = 0;
    BOOL ok = ReadFile((HANDLE)handle, (uint8_t*)(buf + 1) + offset, (DWORD)count, &nread, &ov);
    if (!ok) {
        DWORD le = GetLastError();
        if (le == ERROR_IO_PENDING) {
            ok = GetOverlappedResult((HANDLE)handle, &ov, &nread, 1);
            if (!ok) {
                le = GetLastError();
                CloseHandle(ev);
                if (le == ERROR_BROKEN_PIPE || le == ERROR_HANDLE_EOF) return 0;
                return -1;
            }
        } else {
            CloseHandle(ev);
            if (le == ERROR_BROKEN_PIPE || le == ERROR_HANDLE_EOF) return 0;
            return -1;
        }
    }
    CloseHandle(ev);
    return (int32_t)nread;
}

int32_t illvm_proc_pipe_write(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || handle == INVALID_HANDLE_VALUE || !buf) return -1;
    if (offset < 0 || count < 0 || offset > buf->length || count > buf->length - offset) return -1;
    if (count == 0) return 0;

    const uint8_t* ptr = (const uint8_t*)(buf + 1) + offset;
    int32_t total = 0;
    while (total < count) {
        DWORD written = 0;
        if (!WriteFile((HANDLE)handle, ptr + total, (DWORD)(count - total), &written, (void*)0)) {
            return -1;
        }
        if (written == 0) break;
        total += (int32_t)written;
    }
    return total;
}

void illvm_proc_pipe_close(void* handle) {
    if (handle && handle != INVALID_HANDLE_VALUE) {
        CloseHandle((HANDLE)handle);
    }
}
