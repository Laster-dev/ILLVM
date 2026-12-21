/*
 * Win32 平台抽象层 - 进程枚举与内存/CPU 统计（纯 kernel32.dll，按需回退 psapi.dll，绝对零 CRT）
 */
#include "illvm/arc.h"
#include "illvm/string.h"
#include "illvm/pal.h"

typedef void*    HANDLE;
typedef void*    HMODULE;
typedef uint32_t DWORD;
typedef int32_t  BOOL;

#define INVALID_HANDLE_VALUE              ((HANDLE)(intptr_t)-1)
#define TH32CS_SNAPPROCESS                0x00000002u
#define PROCESS_QUERY_LIMITED_INFORMATION 0x00001000u
#define MAX_PATH_LEN                      260
#define CP_UTF8                           65001u

/* Win32 FILETIME 纪元为 1601-01-01，.NET DateTime 纪元为 0001-01-01，差值为 504911232000000000 ticks */
#define DOTNET_FILETIME_OFFSET            504911232000000000LL

/* 精确对齐 Windows x64 SDK tlhelp32.h 中的 PROCESSENTRY32W 布局（sizeof == 568） */
typedef struct Win32ProcessEntry32W {
    DWORD     dwSize;
    DWORD     cntUsage;
    DWORD     th32ProcessID;
    uintptr_t th32DefaultHeapID;
    DWORD     th32ModuleID;
    DWORD     cntThreads;
    DWORD     th32ParentProcessID;
    int32_t   pcPriClassBase;
    DWORD     dwFlags;
    uint16_t  szExeFile[MAX_PATH_LEN];
} Win32ProcessEntry32W;

/* 精确对齐 Windows x64 SDK psapi.h 中的 PROCESS_MEMORY_COUNTERS_EX 布局（sizeof == 80） */
typedef struct Win32ProcessMemoryCountersEx {
    DWORD  cb;
    DWORD  PageFaultCount;
    size_t PeakWorkingSetSize;
    size_t WorkingSetSize;
    size_t QuotaPeakPagedPoolUsage;
    size_t QuotaPagedPoolUsage;
    size_t QuotaPeakNonPagedPoolUsage;
    size_t QuotaNonPagedPoolUsage;
    size_t PagefileUsage;
    size_t PeakPagefileUsage;
    size_t PrivateUsage;
} Win32ProcessMemoryCountersEx;

typedef struct Win32FileTime {
    DWORD dwLowDateTime;
    DWORD dwHighDateTime;
} Win32FileTime;

__declspec(dllimport) HANDLE  __stdcall CreateToolhelp32Snapshot(DWORD dwFlags, DWORD th32ProcessID);
__declspec(dllimport) BOOL    __stdcall Process32FirstW(HANDLE hSnapshot, Win32ProcessEntry32W* lppe);
__declspec(dllimport) BOOL    __stdcall Process32NextW(HANDLE hSnapshot, Win32ProcessEntry32W* lppe);
__declspec(dllimport) HANDLE  __stdcall OpenProcess(DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwProcessId);
__declspec(dllimport) HANDLE  __stdcall GetCurrentProcess(void);
__declspec(dllimport) DWORD   __stdcall GetCurrentProcessId(void);
__declspec(dllimport) BOOL    __stdcall GetProcessTimes(
    HANDLE hProcess,
    Win32FileTime* lpCreationTime,
    Win32FileTime* lpExitTime,
    Win32FileTime* lpKernelTime,
    Win32FileTime* lpUserTime);
__declspec(dllimport) BOOL    __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) HMODULE __stdcall GetModuleHandleA(const char* lpModuleName);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage,
    DWORD dwFlags,
    const uint16_t* lpWideCharStr,
    int32_t cchWideChar,
    char* lpMultiByteStr,
    int32_t cbMultiByte,
    const char* lpDefaultChar,
    BOOL* lpUsedDefaultChar);

typedef BOOL (__stdcall *PFN_GetProcessMemoryInfo)(
    HANDLE Process,
    Win32ProcessMemoryCountersEx* ppsmemCounters,
    DWORD cb);

static PFN_GetProcessMemoryInfo g_get_proc_mem_info = (PFN_GetProcessMemoryInfo)0;
static int32_t                  g_proc_mem_info_init = 0;

static PFN_GetProcessMemoryInfo resolve_get_proc_mem_info(void) {
    if (__atomic_load_n(&g_proc_mem_info_init, __ATOMIC_ACQUIRE)) {
        return g_get_proc_mem_info;
    }
    PFN_GetProcessMemoryInfo fn = (PFN_GetProcessMemoryInfo)0;
    HMODULE k32 = GetModuleHandleA("kernel32.dll");
    if (k32) {
        fn = (PFN_GetProcessMemoryInfo)GetProcAddress(k32, "K32GetProcessMemoryInfo");
    }
    if (!fn) {
        HMODULE psapi = LoadLibraryA("psapi.dll");
        if (psapi) {
            fn = (PFN_GetProcessMemoryInfo)GetProcAddress(psapi, "GetProcessMemoryInfo");
        }
    }
    g_get_proc_mem_info = fn;
    __atomic_store_n(&g_proc_mem_info_init, 1, __ATOMIC_RELEASE);
    return fn;
}

typedef struct IllvmProcEntry {
    int32_t pid;
    int32_t nameLen;
    char*   nameUtf8;
} IllvmProcEntry;

typedef struct IllvmProcEnumSnapshot {
    IllvmProcEntry* entries;
    int32_t         count;
    int32_t         capacity;
} IllvmProcEnumSnapshot;

static int32_t wide_len_strip_exe(const uint16_t* wstr) {
    int32_t len = 0;
    const volatile uint16_t* wp = wstr;
    while (len < MAX_PATH_LEN && wp[len] != 0) {
        len++;
    }
    if (len >= 4) {
        uint16_t c0 = wstr[len - 4];
        uint16_t c1 = wstr[len - 3];
        uint16_t c2 = wstr[len - 2];
        uint16_t c3 = wstr[len - 1];
        if (c0 == (uint16_t)'.' &&
            (c1 == (uint16_t)'e' || c1 == (uint16_t)'E') &&
            (c2 == (uint16_t)'x' || c2 == (uint16_t)'X') &&
            (c3 == (uint16_t)'e' || c3 == (uint16_t)'E')) {
            len -= 4;
        }
    }
    return len;
}

static int32_t snapshot_append(IllvmProcEnumSnapshot* snap, int32_t pid, const uint16_t* exeWide) {
    if (snap->count >= snap->capacity) {
        int32_t newCap = snap->capacity > 0 ? (snap->capacity * 2) : 128;
        IllvmProcEntry* newEntries = (IllvmProcEntry*)illvm_pal_alloc((size_t)newCap * sizeof(IllvmProcEntry));
        if (!newEntries) return 0;
        for (int32_t i = 0; i < snap->count; i++) {
            newEntries[i] = snap->entries[i];
        }
        if (snap->entries) {
            illvm_pal_free(snap->entries);
        }
        snap->entries = newEntries;
        snap->capacity = newCap;
    }

    int32_t wlen = wide_len_strip_exe(exeWide);
    char* utf8Buf = (char*)0;
    int32_t utf8Len = 0;
    if (wlen > 0) {
        utf8Len = WideCharToMultiByte(
            CP_UTF8, 0, exeWide, wlen, (char*)0, 0, (const char*)0, (BOOL*)0);
        if (utf8Len > 0) {
            utf8Buf = (char*)illvm_pal_alloc((size_t)utf8Len + 1);
            if (!utf8Buf) return 0;
            WideCharToMultiByte(
                CP_UTF8, 0, exeWide, wlen, utf8Buf, utf8Len, (const char*)0, (BOOL*)0);
            utf8Buf[utf8Len] = '\0';
        } else {
            utf8Len = 0;
        }
    }

    IllvmProcEntry* e = &snap->entries[snap->count++];
    e->pid = pid;
    e->nameLen = utf8Len;
    e->nameUtf8 = utf8Buf;
    return 1;
}

void illvm_proc_enum_free(int64_t snapHandle) {
    if (snapHandle == 0) return;
    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)(intptr_t)snapHandle;
    if (snap->entries) {
        for (int32_t i = 0; i < snap->count; i++) {
            if (snap->entries[i].nameUtf8) {
                illvm_pal_free(snap->entries[i].nameUtf8);
            }
        }
        illvm_pal_free(snap->entries);
    }
    illvm_pal_free(snap);
}

int64_t illvm_proc_enum_create(void) {
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (!hSnap || hSnap == INVALID_HANDLE_VALUE) {
        return 0;
    }

    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)illvm_pal_alloc_zero(sizeof(IllvmProcEnumSnapshot));
    if (!snap) {
        CloseHandle(hSnap);
        return 0;
    }

    Win32ProcessEntry32W pe;
    pe.dwSize = (DWORD)sizeof(Win32ProcessEntry32W);

    if (Process32FirstW(hSnap, &pe)) {
        do {
            if (!snapshot_append(snap, (int32_t)pe.th32ProcessID, pe.szExeFile)) {
                CloseHandle(hSnap);
                illvm_proc_enum_free((int64_t)(intptr_t)snap);
                return 0;
            }
            pe.dwSize = (DWORD)sizeof(Win32ProcessEntry32W);
        } while (Process32NextW(hSnap, &pe));
    }

    CloseHandle(hSnap);
    return (int64_t)(intptr_t)snap;
}

int32_t illvm_proc_enum_count(int64_t snapHandle) {
    if (snapHandle == 0) return 0;
    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)(intptr_t)snapHandle;
    return snap->count;
}

int32_t illvm_proc_enum_get_pid(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return 0;
    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)(intptr_t)snapHandle;
    if (idx >= snap->count) return 0;
    return snap->entries[idx].pid;
}

IllvmString* illvm_proc_enum_get_name(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return illvm_string_alloc(0);
    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)(intptr_t)snapHandle;
    if (idx >= snap->count) return illvm_string_alloc(0);

    const IllvmProcEntry* e = &snap->entries[idx];
    if (!e->nameUtf8 || e->nameLen <= 0) {
        return illvm_string_alloc(0);
    }

    IllvmString* s = illvm_string_alloc(e->nameLen);
    if (!s) return (IllvmString*)0;
    for (int32_t i = 0; i < e->nameLen; i++) {
        s->data[i] = e->nameUtf8[i];
    }
    s->data[e->nameLen] = '\0';
    return s;
}

int32_t illvm_proc_get_memory(
    int32_t pid,
    int64_t* outWorkingSet,
    int64_t* outPrivateBytes,
    int64_t* outPeakWorkingSet)
{
    if (outWorkingSet)     *outWorkingSet     = 0;
    if (outPrivateBytes)   *outPrivateBytes   = 0;
    if (outPeakWorkingSet) *outPeakWorkingSet = 0;
    if (pid < 0) return 0;

    PFN_GetProcessMemoryInfo fn = resolve_get_proc_mem_info();
    if (!fn) return 0;

    BOOL needClose = 0;
    HANDLE hProc = (HANDLE)0;
    if ((DWORD)pid == GetCurrentProcessId()) {
        hProc = GetCurrentProcess();
    } else {
        hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, (DWORD)pid);
        if (!hProc) return 0;
        needClose = 1;
    }

    Win32ProcessMemoryCountersEx pmc;
    pmc.cb                         = (DWORD)sizeof(Win32ProcessMemoryCountersEx);
    pmc.PageFaultCount             = 0;
    pmc.PeakWorkingSetSize         = 0;
    pmc.WorkingSetSize             = 0;
    pmc.QuotaPeakPagedPoolUsage    = 0;
    pmc.QuotaPagedPoolUsage        = 0;
    pmc.QuotaPeakNonPagedPoolUsage = 0;
    pmc.QuotaNonPagedPoolUsage     = 0;
    pmc.PagefileUsage              = 0;
    pmc.PeakPagefileUsage          = 0;
    pmc.PrivateUsage               = 0;

    BOOL ok = fn(hProc, &pmc, (DWORD)sizeof(Win32ProcessMemoryCountersEx));
    if (needClose) {
        CloseHandle(hProc);
    }
    if (!ok) return 0;

    if (outWorkingSet)     *outWorkingSet     = (int64_t)pmc.WorkingSetSize;
    if (outPrivateBytes)   *outPrivateBytes   = (int64_t)pmc.PrivateUsage;
    if (outPeakWorkingSet) *outPeakWorkingSet = (int64_t)pmc.PeakWorkingSetSize;
    return 1;
}

int32_t illvm_proc_get_times(
    int32_t pid,
    int64_t* outStartTicksUtc,
    int64_t* outTotalCpuTicks)
{
    if (outStartTicksUtc) *outStartTicksUtc = 0;
    if (outTotalCpuTicks) *outTotalCpuTicks = 0;
    if (pid < 0) return 0;

    BOOL needClose = 0;
    HANDLE hProc = (HANDLE)0;
    if ((DWORD)pid == GetCurrentProcessId()) {
        hProc = GetCurrentProcess();
    } else {
        hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, (DWORD)pid);
        if (!hProc) return 0;
        needClose = 1;
    }

    Win32FileTime createFt = { 0, 0 };
    Win32FileTime exitFt   = { 0, 0 };
    Win32FileTime kernelFt = { 0, 0 };
    Win32FileTime userFt   = { 0, 0 };

    BOOL ok = GetProcessTimes(hProc, &createFt, &exitFt, &kernelFt, &userFt);
    if (needClose) {
        CloseHandle(hProc);
    }
    if (!ok) return 0;

    uint64_t createVal = ((uint64_t)createFt.dwHighDateTime << 32) | (uint64_t)createFt.dwLowDateTime;
    uint64_t kernelVal = ((uint64_t)kernelFt.dwHighDateTime << 32) | (uint64_t)kernelFt.dwLowDateTime;
    uint64_t userVal   = ((uint64_t)userFt.dwHighDateTime << 32)   | (uint64_t)userFt.dwLowDateTime;

    if (outStartTicksUtc) {
        *outStartTicksUtc = (createVal > 0) ? ((int64_t)createVal + DOTNET_FILETIME_OFFSET) : 0;
    }
    if (outTotalCpuTicks) {
        *outTotalCpuTicks = (int64_t)(kernelVal + userVal);
    }
    return 1;
}
