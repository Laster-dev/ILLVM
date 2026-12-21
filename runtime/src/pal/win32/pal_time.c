/*
 * Win32 平台抽象层 - 系统 UTC 时间与高精度计时器（kernel32.dll）
 */
#include "illvm/pal.h"

typedef uint32_t DWORD;
typedef int32_t BOOL;

typedef struct Win32FileTime {
    DWORD dwLowDateTime;
    DWORD dwHighDateTime;
} Win32FileTime;

__declspec(dllimport) void     __stdcall GetSystemTimeAsFileTime(Win32FileTime* lpSystemTimeAsFileTime);
__declspec(dllimport) uint64_t __stdcall GetTickCount64(void);
__declspec(dllimport) BOOL     __stdcall QueryPerformanceCounter(int64_t* lpPerformanceCount);
__declspec(dllimport) BOOL     __stdcall QueryPerformanceFrequency(int64_t* lpFrequency);

/* Win32 FILETIME 纪元为 1601-01-01，.NET DateTime 纪元为 0001-01-01，差值为 504911232000000000 ticks */
#define DOTNET_FILETIME_OFFSET 504911232000000000LL

int64_t illvm_pal_utc_ticks(void) {
    Win32FileTime ft;
    GetSystemTimeAsFileTime(&ft);
    int64_t ticks = ((int64_t)ft.dwHighDateTime << 32) | (int64_t)ft.dwLowDateTime;
    return ticks + DOTNET_FILETIME_OFFSET;
}

int64_t illvm_pal_tick_count64(void) {
    return (int64_t)GetTickCount64();
}

int64_t illvm_pal_qpc_ticks(void) {
    int64_t v = 0;
    QueryPerformanceCounter(&v);
    return v;
}

int64_t illvm_pal_qpc_freq(void) {
    int64_t f = 1;
    QueryPerformanceFrequency(&f);
    return f;
}
