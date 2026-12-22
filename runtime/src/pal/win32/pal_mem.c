/*
 * Win32 平台抽象层 - 堆内存分配实现（kernel32.dll）
 */
#include "illvm/pal.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define HEAP_ZERO_MEMORY 0x00000008u

__declspec(dllimport) HANDLE __stdcall GetProcessHeap(void);
__declspec(dllimport) void*  __stdcall HeapAlloc(HANDLE hHeap, DWORD dwFlags, size_t dwBytes);
__declspec(dllimport) BOOL   __stdcall HeapFree(HANDLE hHeap, DWORD dwFlags, void* lpMem);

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
