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
    int32_t   pid;
    int32_t   nameLen;
    uint16_t* nameUtf16;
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
    uint16_t* nameBuf = (uint16_t*)0;
    if (wlen > 0) {
        nameBuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
        if (!nameBuf) return 0;
        for (int32_t i = 0; i < wlen; i++) {
            nameBuf[i] = exeWide[i];
        }
        nameBuf[wlen] = 0;
    }

    IllvmProcEntry* e = &snap->entries[snap->count++];
    e->pid = pid;
    e->nameLen = wlen;
    e->nameUtf16 = nameBuf;
    return 1;
}

void illvm_proc_enum_free(int64_t snapHandle) {
    if (snapHandle == 0) return;
    IllvmProcEnumSnapshot* snap = (IllvmProcEnumSnapshot*)(intptr_t)snapHandle;
    if (snap->entries) {
        for (int32_t i = 0; i < snap->count; i++) {
            if (snap->entries[i].nameUtf16) {
                illvm_pal_free(snap->entries[i].nameUtf16);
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
    if (!e->nameUtf16 || e->nameLen <= 0) {
        return illvm_string_alloc(0);
    }
    return illvm_string_from_utf16(e->nameUtf16, e->nameLen);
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

/* ==== 进程线程与模块枚举（Toolhelp32）及调度属性 ==== */
#define TH32CS_SNAPTHREAD   0x00000004u
#define TH32CS_SNAPMODULE   0x00000008u
#define TH32CS_SNAPMODULE32 0x00000010u
#define MAX_MODULE_NAME32   255

typedef struct Win32ThreadEntry32 {
    DWORD   dwSize;
    DWORD   cntUsage;
    DWORD   th32ThreadID;
    DWORD   th32OwnerProcessID;
    int32_t tpBasePri;
    int32_t tpDeltaPri;
    DWORD   dwFlags;
} Win32ThreadEntry32;

typedef struct Win32ModuleEntry32W {
    DWORD    dwSize;
    DWORD    th32ModuleID;
    DWORD    th32ProcessID;
    DWORD    GlblcntUsage;
    DWORD    ProccntUsage;
    uint8_t* modBaseAddr;
    DWORD    modBaseSize;
    HMODULE  hModule;
    uint16_t szModule[MAX_MODULE_NAME32 + 1];
    uint16_t szExePath[MAX_PATH_LEN];
} Win32ModuleEntry32W;

__declspec(dllimport) BOOL  __stdcall Thread32First(HANDLE hSnapshot, Win32ThreadEntry32* lpte);
__declspec(dllimport) BOOL  __stdcall Thread32Next(HANDLE hSnapshot, Win32ThreadEntry32* lpte);
__declspec(dllimport) BOOL  __stdcall Module32FirstW(HANDLE hSnapshot, Win32ModuleEntry32W* lpme);
__declspec(dllimport) BOOL  __stdcall Module32NextW(HANDLE hSnapshot, Win32ModuleEntry32W* lpme);
__declspec(dllimport) DWORD __stdcall GetPriorityClass(HANDLE hProcess);
__declspec(dllimport) BOOL  __stdcall SetPriorityClass(HANDLE hProcess, DWORD dwPriorityClass);
__declspec(dllimport) BOOL  __stdcall GetProcessAffinityMask(HANDLE hProcess, uintptr_t* lpProcessAffinityMask, uintptr_t* lpSystemAffinityMask);
__declspec(dllimport) BOOL  __stdcall SetProcessAffinityMask(HANDLE hProcess, uintptr_t dwProcessAffinityMask);
__declspec(dllimport) BOOL  __stdcall SetThreadPriority(HANDLE hThread, int32_t nPriority);
__declspec(dllimport) DWORD __stdcall GetCurrentProcessorNumber(void);

typedef struct IllvmThreadItem {
    int32_t tid;
    int32_t basePriority;
} IllvmThreadItem;

typedef struct IllvmThreadSnapshot {
    IllvmThreadItem* items;
    int32_t          count;
    int32_t          capacity;
} IllvmThreadSnapshot;

void illvm_proc_threads_free(int64_t snapHandle) {
    if (snapHandle == 0) return;
    IllvmThreadSnapshot* s = (IllvmThreadSnapshot*)(intptr_t)snapHandle;
    if (s->items) illvm_pal_free(s->items);
    illvm_pal_free(s);
}

int64_t illvm_proc_threads_create(int32_t pid) {
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (!hSnap || hSnap == INVALID_HANDLE_VALUE) return 0;

    IllvmThreadSnapshot* s = (IllvmThreadSnapshot*)illvm_pal_alloc_zero(sizeof(IllvmThreadSnapshot));
    if (!s) { CloseHandle(hSnap); return 0; }

    Win32ThreadEntry32 te;
    te.dwSize = (DWORD)sizeof(Win32ThreadEntry32);
    if (Thread32First(hSnap, &te)) {
        do {
            if ((int32_t)te.th32OwnerProcessID == pid) {
                if (s->count >= s->capacity) {
                    int32_t newCap = s->capacity > 0 ? s->capacity * 2 : 32;
                    IllvmThreadItem* ni = (IllvmThreadItem*)illvm_pal_alloc((size_t)newCap * sizeof(IllvmThreadItem));
                    if (!ni) break;
                    for (int32_t i = 0; i < s->count; i++) ni[i] = s->items[i];
                    if (s->items) illvm_pal_free(s->items);
                    s->items = ni;
                    s->capacity = newCap;
                }
                s->items[s->count].tid = (int32_t)te.th32ThreadID;
                s->items[s->count].basePriority = te.tpBasePri;
                s->count++;
            }
            te.dwSize = (DWORD)sizeof(Win32ThreadEntry32);
        } while (Thread32Next(hSnap, &te));
    }
    CloseHandle(hSnap);
    return (int64_t)(intptr_t)s;
}

int32_t illvm_proc_threads_count(int64_t snapHandle) {
    if (snapHandle == 0) return 0;
    return ((IllvmThreadSnapshot*)(intptr_t)snapHandle)->count;
}

int32_t illvm_proc_threads_get_tid(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return 0;
    IllvmThreadSnapshot* s = (IllvmThreadSnapshot*)(intptr_t)snapHandle;
    return idx < s->count ? s->items[idx].tid : 0;
}

int32_t illvm_proc_threads_get_priority(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return 0;
    IllvmThreadSnapshot* s = (IllvmThreadSnapshot*)(intptr_t)snapHandle;
    return idx < s->count ? s->items[idx].basePriority : 0;
}

typedef struct IllvmModuleItem {
    int64_t   baseAddr;
    int32_t   size;
    int32_t   nameLen;
    int32_t   pathLen;
    uint16_t* name;
    uint16_t* path;
} IllvmModuleItem;

typedef struct IllvmModuleSnapshot {
    IllvmModuleItem* items;
    int32_t          count;
    int32_t          capacity;
} IllvmModuleSnapshot;

static int32_t wide_len_bounded(const uint16_t* s, int32_t maxLen) {
    int32_t n = 0;
    const volatile uint16_t* p = s;
    while (n < maxLen && p[n] != 0) n++;
    return n;
}

static uint16_t* wide_dup(const uint16_t* s, int32_t len) {
    if (len <= 0) return (uint16_t*)0;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc((size_t)(len + 1) * sizeof(uint16_t));
    if (!buf) return (uint16_t*)0;
    for (int32_t i = 0; i < len; i++) buf[i] = s[i];
    buf[len] = 0;
    return buf;
}

void illvm_proc_modules_free(int64_t snapHandle) {
    if (snapHandle == 0) return;
    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)(intptr_t)snapHandle;
    if (s->items) {
        for (int32_t i = 0; i < s->count; i++) {
            if (s->items[i].name) illvm_pal_free(s->items[i].name);
            if (s->items[i].path) illvm_pal_free(s->items[i].path);
        }
        illvm_pal_free(s->items);
    }
    illvm_pal_free(s);
}

int64_t illvm_proc_modules_create(int32_t pid) {
    HANDLE hSnap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, (DWORD)pid);
    if (!hSnap || hSnap == INVALID_HANDLE_VALUE) return 0;

    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)illvm_pal_alloc_zero(sizeof(IllvmModuleSnapshot));
    if (!s) { CloseHandle(hSnap); return 0; }

    Win32ModuleEntry32W me;
    me.dwSize = (DWORD)sizeof(Win32ModuleEntry32W);
    if (Module32FirstW(hSnap, &me)) {
        do {
            if (s->count >= s->capacity) {
                int32_t newCap = s->capacity > 0 ? s->capacity * 2 : 64;
                IllvmModuleItem* ni = (IllvmModuleItem*)illvm_pal_alloc((size_t)newCap * sizeof(IllvmModuleItem));
                if (!ni) break;
                for (int32_t i = 0; i < s->count; i++) ni[i] = s->items[i];
                if (s->items) illvm_pal_free(s->items);
                s->items = ni;
                s->capacity = newCap;
            }
            int32_t nlen = wide_len_bounded(me.szModule, MAX_MODULE_NAME32);
            int32_t plen = wide_len_bounded(me.szExePath, MAX_PATH_LEN);
            IllvmModuleItem* it = &s->items[s->count++];
            it->baseAddr = (int64_t)(intptr_t)me.modBaseAddr;
            it->size = (int32_t)me.modBaseSize;
            it->nameLen = nlen;
            it->pathLen = plen;
            it->name = wide_dup(me.szModule, nlen);
            it->path = wide_dup(me.szExePath, plen);
            me.dwSize = (DWORD)sizeof(Win32ModuleEntry32W);
        } while (Module32NextW(hSnap, &me));
    }
    CloseHandle(hSnap);
    return (int64_t)(intptr_t)s;
}

int32_t illvm_proc_modules_count(int64_t snapHandle) {
    if (snapHandle == 0) return 0;
    return ((IllvmModuleSnapshot*)(intptr_t)snapHandle)->count;
}

int64_t illvm_proc_modules_get_base(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return 0;
    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)(intptr_t)snapHandle;
    return idx < s->count ? s->items[idx].baseAddr : 0;
}

int32_t illvm_proc_modules_get_size(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return 0;
    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)(intptr_t)snapHandle;
    return idx < s->count ? s->items[idx].size : 0;
}

IllvmString* illvm_proc_modules_get_name(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return illvm_string_alloc(0);
    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)(intptr_t)snapHandle;
    if (idx >= s->count || !s->items[idx].name || s->items[idx].nameLen <= 0) return illvm_string_alloc(0);
    return illvm_string_from_utf16(s->items[idx].name, s->items[idx].nameLen);
}

IllvmString* illvm_proc_modules_get_path(int64_t snapHandle, int32_t idx) {
    if (snapHandle == 0 || idx < 0) return illvm_string_alloc(0);
    IllvmModuleSnapshot* s = (IllvmModuleSnapshot*)(intptr_t)snapHandle;
    if (idx >= s->count || !s->items[idx].path || s->items[idx].pathLen <= 0) return illvm_string_alloc(0);
    return illvm_string_from_utf16(s->items[idx].path, s->items[idx].pathLen);
}

int32_t illvm_proc_get_priority_class(int32_t pid) {
    BOOL needClose = 0;
    HANDLE hProc = ((DWORD)pid == GetCurrentProcessId()) ? GetCurrentProcess() : OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, (DWORD)pid);
    if (!hProc) return 0x20;
    if ((DWORD)pid != GetCurrentProcessId()) needClose = 1;
    DWORD pc = GetPriorityClass(hProc);
    if (needClose) CloseHandle(hProc);
    return (int32_t)(pc ? pc : 0x20);
}

int32_t illvm_proc_set_priority_class(int32_t pid, int32_t priClass) {
    BOOL needClose = 0;
    HANDLE hProc = ((DWORD)pid == GetCurrentProcessId()) ? GetCurrentProcess() : OpenProcess(0x0200u /* PROCESS_SET_INFORMATION */, 0, (DWORD)pid);
    if (!hProc) return 0;
    if ((DWORD)pid != GetCurrentProcessId()) needClose = 1;
    BOOL ok = SetPriorityClass(hProc, (DWORD)priClass);
    if (needClose) CloseHandle(hProc);
    return ok ? 1 : 0;
}

int64_t illvm_proc_get_affinity(int32_t pid) {
    BOOL needClose = 0;
    HANDLE hProc = ((DWORD)pid == GetCurrentProcessId()) ? GetCurrentProcess() : OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, 0, (DWORD)pid);
    if (!hProc) return 0;
    if ((DWORD)pid != GetCurrentProcessId()) needClose = 1;
    uintptr_t procMask = 0, sysMask = 0;
    BOOL ok = GetProcessAffinityMask(hProc, &procMask, &sysMask);
    if (needClose) CloseHandle(hProc);
    return ok ? (int64_t)procMask : 0;
}

int32_t illvm_proc_set_affinity(int32_t pid, int64_t mask) {
    BOOL needClose = 0;
    HANDLE hProc = ((DWORD)pid == GetCurrentProcessId()) ? GetCurrentProcess() : OpenProcess(0x0200u /* PROCESS_SET_INFORMATION */, 0, (DWORD)pid);
    if (!hProc) return 0;
    if ((DWORD)pid != GetCurrentProcessId()) needClose = 1;
    BOOL ok = SetProcessAffinityMask(hProc, (uintptr_t)mask);
    if (needClose) CloseHandle(hProc);
    return ok ? 1 : 0;
}

int32_t illvm_thread_set_priority(HANDLE hThread, int32_t managedPriority) {
    if (!hThread) return 0;
    int32_t winPri = 0;
    switch (managedPriority) {
        case 0: winPri = -2; break; /* Lowest */
        case 1: winPri = -1; break; /* BelowNormal */
        case 2: winPri =  0; break; /* Normal */
        case 3: winPri =  1; break; /* AboveNormal */
        case 4: winPri =  2; break; /* Highest */
        default: return 0;
    }
    return SetThreadPriority(hThread, winPri) ? 1 : 0;
}

int32_t illvm_thread_get_current_processor_id(void) {
    return (int32_t)GetCurrentProcessorNumber();
}
