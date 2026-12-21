/*
 * Win32 平台抽象层 - 进程、环境变量、当前目录与子进程启动（kernel32.dll）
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

typedef struct Win32StartupInfoA {
    DWORD  cb;
    char*  lpReserved;
    char*  lpDesktop;
    char*  lpTitle;
    DWORD  dwX, dwY, dwXSize, dwYSize;
    DWORD  dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
    uint16_t wShowWindow, cbReserved2;
    uint8_t* lpReserved2;
    HANDLE hStdInput, hStdOutput, hStdError;
} Win32StartupInfoA;

typedef struct Win32ProcessInfo {
    HANDLE hProcess;
    HANDLE hThread;
    DWORD  dwProcessId;
    DWORD  dwThreadId;
} Win32ProcessInfo;

extern void* memset(void* dst, int val, size_t count);
extern void* memcpy(void* dst, const void* src, size_t count);

__declspec(dllimport) const char* __stdcall GetCommandLineA(void);
__declspec(dllimport) __declspec(noreturn) void __stdcall ExitProcess(uint32_t uExitCode);
__declspec(dllimport) DWORD __stdcall GetEnvironmentVariableA(const char* lpName, char* lpBuffer, DWORD nSize);
__declspec(dllimport) BOOL  __stdcall SetEnvironmentVariableA(const char* lpName, const char* lpValue);
__declspec(dllimport) DWORD __stdcall ExpandEnvironmentStringsA(const char* lpSrc, char* lpDst, DWORD nSize);
__declspec(dllimport) DWORD __stdcall GetCurrentDirectoryA(DWORD nBufferLength, char* lpBuffer);
__declspec(dllimport) DWORD __stdcall GetModuleFileNameA(void* hModule, char* lpFilename, DWORD nSize);
__declspec(dllimport) BOOL  __stdcall GetComputerNameA(char* lpBuffer, DWORD* nSize);
__declspec(dllimport) DWORD __stdcall GetSystemDirectoryA(char* lpBuffer, DWORD uSize);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessId(void);
__declspec(dllimport) void  __stdcall GetSystemInfo(Win32SystemInfo* lpSystemInfo);
__declspec(dllimport) BOOL  __stdcall CreateProcessA(
    const char* lpApplicationName, char* lpCommandLine,
    void* lpProcessAttributes, void* lpThreadAttributes,
    BOOL bInheritHandles, DWORD dwCreationFlags, void* lpEnvironment,
    const char* lpCurrentDirectory, Win32StartupInfoA* lpStartupInfo,
    Win32ProcessInfo* lpProcessInformation);
__declspec(dllimport) DWORD __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) BOOL  __stdcall GetExitCodeProcess(HANDLE hProcess, DWORD* lpExitCode);
__declspec(dllimport) BOOL  __stdcall TerminateProcess(HANDLE hProcess, uint32_t uExitCode);
__declspec(dllimport) BOOL  __stdcall CloseHandle(HANDLE hObject);

void illvm_pal_exit(uint32_t exit_code) {
    ExitProcess(exit_code);
}

const char* illvm_pal_get_command_line(void) {
    return GetCommandLineA();
}

uint32_t illvm_pal_get_env(const char* name, char* buf, uint32_t cap) {
    if (!name || !buf || cap == 0) return 0;
    return (uint32_t)GetEnvironmentVariableA(name, buf, (DWORD)cap);
}

uint32_t illvm_pal_get_current_dir(char* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetCurrentDirectoryA((DWORD)cap, buf);
}

int32_t illvm_pal_processor_count(void) {
    Win32SystemInfo info;
    memset(&info, 0, sizeof(info));
    GetSystemInfo(&info);
    return info.numberOfProcessors > 0 ? (int32_t)info.numberOfProcessors : 1;
}

int32_t illvm_pal_run_process(const char* cmd_line, int32_t* out_exit_code) {
    if (out_exit_code) *out_exit_code = -1;
    if (!cmd_line) return 0;

    size_t len = 0;
    while (cmd_line[len] != '\0') len++;
    char* mutable_cmd = (char*)illvm_pal_alloc(len + 1);
    if (!mutable_cmd) return 0;
    memcpy(mutable_cmd, cmd_line, len + 1);

    Win32StartupInfoA si;
    Win32ProcessInfo pi;
    memset(&si, 0, sizeof(si));
    memset(&pi, 0, sizeof(pi));
    si.cb = (DWORD)sizeof(si);

    BOOL ok = CreateProcessA((void*)0, mutable_cmd, (void*)0, (void*)0, 0, 0, (void*)0, (void*)0, &si, &pi);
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

int32_t illvm_pal_set_env(const char* name, const char* value) {
    if (!name) return 0;
    return SetEnvironmentVariableA(name, value) ? 1 : 0;
}

uint32_t illvm_pal_expand_env(const char* src, char* dst, uint32_t cap) {
    if (!src || !dst || cap == 0) return 0;
    DWORD n = ExpandEnvironmentStringsA(src, dst, (DWORD)cap);
    return (n > 0 && n <= cap) ? (uint32_t)(n - 1) : 0;
}

uint32_t illvm_pal_get_module_path(char* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetModuleFileNameA((void*)0, buf, (DWORD)cap);
}

uint32_t illvm_pal_get_computer_name(char* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    DWORD n = (DWORD)cap;
    return GetComputerNameA(buf, &n) ? (uint32_t)n : 0;
}

uint32_t illvm_pal_get_system_dir(char* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return (uint32_t)GetSystemDirectoryA(buf, (DWORD)cap);
}

int32_t illvm_pal_get_process_id(void) {
    return (int32_t)GetCurrentProcessId();
}

void* illvm_pal_process_start(const char* cmd_line, const char* working_dir, int32_t* out_pid) {
    if (out_pid) *out_pid = 0;
    if (!cmd_line) return (void*)0;
    size_t len = 0;
    while (cmd_line[len] != '\0') len++;
    char* mutable_cmd = (char*)illvm_pal_alloc(len + 1);
    if (!mutable_cmd) return (void*)0;
    memcpy(mutable_cmd, cmd_line, len + 1);

    Win32StartupInfoA si;
    Win32ProcessInfo pi;
    memset(&si, 0, sizeof(si));
    memset(&pi, 0, sizeof(pi));
    si.cb = (DWORD)sizeof(si);

    const char* wd = (working_dir && working_dir[0]) ? working_dir : (const char*)0;
    BOOL ok = CreateProcessA((void*)0, mutable_cmd, (void*)0, (void*)0, 0, 0, (void*)0, wd, &si, &pi);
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

int32_t illvm_pal_process_kill(void* handle) {
    if (!handle) return 0;
    return TerminateProcess((HANDLE)handle, 1) ? 1 : 0;
}

void illvm_pal_process_close(void* handle) {
    if (handle) CloseHandle((HANDLE)handle);
}
