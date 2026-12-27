/*
 * Win32 平台抽象层 - 进程、环境变量、当前目录与子进程启动（kernel32.dll，全量 UTF-16 W-API）
 */
#include "illvm/pal.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define INFINITE 0xFFFFFFFFu

typedef struct Win32SystemInfo {
    uint32_t oemId;
    DWORD    pageSize;
    void*    minAppAddr;
    void*    maxAppAddr;
    size_t   activeProcessorMask;
    DWORD    numberOfProcessors;
    DWORD    processorType;
    DWORD    allocationGranularity;
    uint16_t processorLevel;
    uint16_t processorRevision;
} Win32SystemInfo;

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

extern void* memset(void* dst, int val, size_t count);
extern void* memcpy(void* dst, const void* src, size_t count);

__declspec(dllimport) const uint16_t* __stdcall GetCommandLineW(void);
__declspec(dllimport) __declspec(noreturn) void __stdcall ExitProcess(uint32_t uExitCode);
__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableW(const uint16_t* lpName, uint16_t* lpBuffer, DWORD nSize);
__declspec(dllimport) BOOL  __stdcall SetEnvironmentVariableW(const uint16_t* lpName, const uint16_t* lpValue);
__declspec(dllimport) DWORD __stdcall ExpandEnvironmentStringsW(const uint16_t* lpSrc, uint16_t* lpDst, DWORD nSize);
__declspec(dllimport) DWORD __stdcall GetCurrentDirectoryW(DWORD nBufferLength, uint16_t* lpBuffer);
__declspec(dllimport) DWORD __stdcall GetModuleFileNameW(void* hModule, uint16_t* lpFilename, DWORD nSize);
__declspec(dllimport) BOOL  __stdcall GetComputerNameW(uint16_t* lpBuffer, DWORD* nSize);
__declspec(dllimport) DWORD __stdcall GetSystemDirectoryW(uint16_t* lpBuffer, DWORD uSize);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessId(void);
__declspec(dllimport) void  __stdcall GetSystemInfo(Win32SystemInfo* lpSystemInfo);
__declspec(dllimport) BOOL  __stdcall CreateProcessW(
    const uint16_t* lpApplicationName, uint16_t* lpCommandLine,
    void* lpProcessAttributes, void* lpThreadAttributes,
    BOOL bInheritHandles, DWORD dwCreationFlags, void* lpEnvironment,
    const uint16_t* lpCurrentDirectory, Win32StartupInfoW* lpStartupInfo,
    Win32ProcessInfo* lpProcessInformation);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) BOOL  __stdcall GetExitCodeProcess(HANDLE hProcess, DWORD* lpExitCode);
__declspec(dllimport) BOOL  __stdcall TerminateProcess(HANDLE hProcess, uint32_t uExitCode);
__declspec(dllimport) BOOL  __stdcall CloseHandle(HANDLE hObject);

void illvm_pal_exit(uint32_t exit_code) {
    ExitProcess(exit_code);
}

const uint16_t* illvm_pal_get_command_line(void) {
    return GetCommandLineW();
}

uint32_t illvm_pal_get_env(const uint16_t* name, uint16_t* buf, uint32_t cap) {
    if (!name || !buf || cap == 0) return 0;
    return (uint32_t)GetEnvironmentVariableW(name, buf, (DWORD)cap);
}

uint32_t illvm_pal_get_current_dir(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetCurrentDirectoryW((DWORD)cap, buf);
}

int32_t illvm_pal_processor_count(void) {
    Win32SystemInfo info;
    memset(&info, 0, sizeof(info));
    GetSystemInfo(&info);
    return info.numberOfProcessors > 0 ? (int32_t)info.numberOfProcessors : 1;
}

int32_t illvm_pal_run_process(const uint16_t* cmd_line, int32_t* out_exit_code) {
    if (out_exit_code) *out_exit_code = -1;
    if (!cmd_line) return 0;

    size_t len = 0;
    while (cmd_line[len] != 0) len++;
    uint16_t* mutable_cmd = (uint16_t*)illvm_pal_alloc((len + 1) * sizeof(uint16_t));
    if (!mutable_cmd) return 0;
    memcpy(mutable_cmd, cmd_line, (len + 1) * sizeof(uint16_t));

    Win32StartupInfoW si;
    Win32ProcessInfo pi;
    memset(&si, 0, sizeof(si));
    memset(&pi, 0, sizeof(pi));
    si.cb = (DWORD)sizeof(si);

    BOOL ok = CreateProcessW((void*)0, mutable_cmd, (void*)0, (void*)0, 0, 0, (void*)0, (void*)0, &si, &pi);
    illvm_pal_free(mutable_cmd);
    if (!ok) return 0;

    WaitForSingleObject(pi.hProcess, INFINITE);
    DWORD code = 0;
    GetExitCodeProcess(pi.hProcess, &code);
    CloseHandle(pi.hThread);
    CloseHandle(pi.hProcess);
    if (out_exit_code) *out_exit_code = (int32_t)code;
    return 1;
}

int32_t illvm_pal_set_env(const uint16_t* name, const uint16_t* value) {
    if (!name) return 0;
    return SetEnvironmentVariableW(name, value) ? 1 : 0;
}

uint32_t illvm_pal_expand_env(const uint16_t* src, uint16_t* dst, uint32_t cap) {
    if (!src || !dst || cap == 0) return 0;
    DWORD n = ExpandEnvironmentStringsW(src, dst, (DWORD)cap);
    return (n > 0 && n <= cap) ? (uint32_t)(n - 1) : 0;
}

uint32_t illvm_pal_get_module_path(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetModuleFileNameW((void*)0, buf, (DWORD)cap);
}

uint32_t illvm_pal_get_computer_name(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    DWORD n = (DWORD)cap;
    return GetComputerNameW(buf, &n) ? (uint32_t)n : 0;
}

uint32_t illvm_pal_get_system_dir(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetSystemDirectoryW(buf, (DWORD)cap);
}

int32_t illvm_pal_get_process_id(void) {
    return (int32_t)GetCurrentProcessId();
}

void* illvm_pal_process_start(const uint16_t* cmd_line, const uint16_t* working_dir, int32_t* out_pid) {
    if (out_pid) *out_pid = 0;
    if (!cmd_line) return (void*)0;
    size_t len = 0;
    while (cmd_line[len] != 0) len++;
    uint16_t* mutable_cmd = (uint16_t*)illvm_pal_alloc((len + 1) * sizeof(uint16_t));
    if (!mutable_cmd) return (void*)0;
    memcpy(mutable_cmd, cmd_line, (len + 1) * sizeof(uint16_t));

    Win32StartupInfoW si;
    Win32ProcessInfo pi;
    memset(&si, 0, sizeof(si));
    memset(&pi, 0, sizeof(pi));
    si.cb = (DWORD)sizeof(si);

    const uint16_t* wd = (working_dir && working_dir[0]) ? working_dir : (const uint16_t*)0;
    BOOL ok = CreateProcessW((void*)0, mutable_cmd, (void*)0, (void*)0, 0, 0, (void*)0, wd, &si, &pi);
    illvm_pal_free(mutable_cmd);
    if (!ok) return (void*)0;
    CloseHandle(pi.hThread);
    if (out_pid) *out_pid = (int32_t)pi.dwProcessId;
    return pi.hProcess;
}

int32_t illvm_pal_process_wait(void* handle, int32_t timeout_ms, int32_t* out_exit_code) {
    if (!handle) return 0;
    DWORD ms = (timeout_ms < 0) ? INFINITE : (DWORD)timeout_ms;
    if (WaitForSingleObject((HANDLE)handle, ms) != 0) return 0;
    DWORD code = 0;
    GetExitCodeProcess((HANDLE)handle, &code);
    if (out_exit_code) *out_exit_code = (int32_t)code;
    return 1;
}

typedef void (__stdcall *ILLVM_WAITORTIMERCALLBACK)(void*, uint8_t);
__declspec(dllimport) int __stdcall RegisterWaitForSingleObject(
    void** phNewWaitObject, HANDLE hObject, ILLVM_WAITORTIMERCALLBACK Callback,
    void* Context, DWORD dwMilliseconds, DWORD dwFlags);
__declspec(dllimport) int __stdcall UnregisterWaitEx(HANDLE WaitHandle, HANDLE CompletionEvent);
extern void illvm_arc_retain(void* obj);
extern void illvm_arc_release(void* obj);
extern void illvm_async_post_work(void* action_delegate);

typedef struct IllvmProcWaitCtx {
    void*  action;
    HANDLE wait_handle;
} IllvmProcWaitCtx;

static void __stdcall proc_wait_callback(void* ctx_ptr, uint8_t timed_out) {
    (void)timed_out;
    IllvmProcWaitCtx* ctx = (IllvmProcWaitCtx*)ctx_ptr;
    if (!ctx) return;
    void* act = ctx->action;
    HANDLE wh = ctx->wait_handle;
    ctx->action = (void*)0;
    ctx->wait_handle = (HANDLE)0;
    if (act) {
        illvm_async_post_work(act);
        illvm_arc_release(act);
    }
    if (wh) {
        UnregisterWaitEx(wh, (HANDLE)0);
    }
    illvm_pal_free(ctx);
}

int32_t illvm_pal_process_wait_async(void* handle, void* on_exit_action) {
    if (!handle || !on_exit_action) return 0;
    IllvmProcWaitCtx* ctx = (IllvmProcWaitCtx*)illvm_pal_alloc_zero(sizeof(IllvmProcWaitCtx));
    if (!ctx) return 0;
    illvm_arc_retain(on_exit_action);
    ctx->action = on_exit_action;
    /* WT_EXECUTEONLYONCE (0x08) | WT_EXECUTEINWAITTHREAD (0x04) */
    if (!RegisterWaitForSingleObject(&ctx->wait_handle, (HANDLE)handle, proc_wait_callback, ctx, INFINITE, 0x0000000Cu)) {
        illvm_arc_release(on_exit_action);
        illvm_pal_free(ctx);
        return 0;
    }
    return 1;
}

int32_t illvm_pal_process_kill(void* handle) {
    if (!handle) return 0;
    return TerminateProcess((HANDLE)handle, 1) ? 1 : 0;
}

void illvm_pal_process_close(void* handle) {
    if (handle) CloseHandle((HANDLE)handle);
}

int32_t illvm_pal_unix_process_start(const uint16_t* file_name, const uint16_t* working_dir, int32_t* out_pid) {
    (void)file_name;
    (void)working_dir;
    if (out_pid) *out_pid = 0;
    return -1;
}

int32_t illvm_pal_os_platform(void) {
    return 1;
}
