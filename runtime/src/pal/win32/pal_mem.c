/*
 * Win32 平台抽象层 - 堆内存分配实现（kernel32.dll）
 */
#include "illvm/pal.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define HEAP_ZERO_MEMORY 0x00000008u
#define MEM_RESERVE      0x00002000u
#define MEM_RELEASE      0x00008000u
#define PAGE_READWRITE   0x04u

typedef struct {
    DWORD    dwLength;
    DWORD    dwMemoryLoad;
    uint64_t ullTotalPhys;
    uint64_t ullAvailPhys;
    uint64_t ullTotalPageFile;
    uint64_t ullAvailPageFile;
    uint64_t ullTotalVirtual;
    uint64_t ullAvailVirtual;
    uint64_t ullAvailExtendedVirtual;
} WIN32_MEMORYSTATUSEX;

__declspec(dllimport) HANDLE __stdcall GetProcessHeap(void);
__declspec(dllimport) void*  __stdcall HeapAlloc(HANDLE hHeap, DWORD dwFlags, size_t dwBytes);
__declspec(dllimport) BOOL   __stdcall HeapFree(HANDLE hHeap, DWORD dwFlags, void* lpMem);
__declspec(dllimport) BOOL   __stdcall GlobalMemoryStatusEx(WIN32_MEMORYSTATUSEX* lpBuffer);
__declspec(dllimport) void*  __stdcall VirtualAlloc(void* lpAddress, size_t dwSize, DWORD flAllocationType, DWORD flProtect);
__declspec(dllimport) BOOL   __stdcall VirtualFree(void* lpAddress, size_t dwSize, DWORD dwFreeType);

static HANDLE g_process_heap = (HANDLE)0;

static __inline HANDLE get_cached_heap(void) {
    HANDLE h = g_process_heap;
    if (__builtin_expect(!h, 0)) {
        h = GetProcessHeap();
        g_process_heap = h;
    }
    return h;
}

void* illvm_pal_alloc_zero(size_t bytes) {
    return HeapAlloc(get_cached_heap(), HEAP_ZERO_MEMORY, bytes);
}

void* illvm_pal_alloc(size_t bytes) {
    return HeapAlloc(get_cached_heap(), 0, bytes);
}

void illvm_pal_free(void* ptr) {
    if (ptr) {
        HeapFree(get_cached_heap(), 0, ptr);
    }
}

int32_t illvm_pal_mem_get_available(uint64_t* out_avail_pagefile, uint64_t* out_avail_virtual) {
    WIN32_MEMORYSTATUSEX st;
    st.dwLength = (DWORD)sizeof(WIN32_MEMORYSTATUSEX);
    st.dwMemoryLoad = 0;
    st.ullTotalPhys = 0;
    st.ullAvailPhys = 0;
    st.ullTotalPageFile = 0;
    st.ullAvailPageFile = 0;
    st.ullTotalVirtual = 0;
    st.ullAvailVirtual = 0;
    st.ullAvailExtendedVirtual = 0;
    if (!GlobalMemoryStatusEx(&st)) return 0;
    if (out_avail_pagefile) *out_avail_pagefile = st.ullAvailPageFile;
    if (out_avail_virtual)  *out_avail_virtual  = st.ullAvailVirtual;
    return 1;
}

void* illvm_pal_mem_reserve(size_t bytes) {
    if (bytes == 0) return (void*)0;
    return VirtualAlloc((void*)0, bytes, MEM_RESERVE, PAGE_READWRITE);
}

int32_t illvm_pal_mem_release(void* address) {
    if (!address) return 0;
    return VirtualFree(address, 0, MEM_RELEASE) ? 1 : 0;
}
