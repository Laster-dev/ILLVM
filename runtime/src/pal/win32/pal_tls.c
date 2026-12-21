/*
 * Win32 平台抽象层 - 线程局部存储（kernel32.dll TlsAlloc / TlsGetValue / TlsSetValue）
 */
#include "illvm/pal.h"

typedef uint32_t DWORD;
typedef int32_t BOOL;

__declspec(dllimport) DWORD __stdcall TlsAlloc(void);
__declspec(dllimport) void* __stdcall TlsGetValue(DWORD dwTlsIndex);
__declspec(dllimport) BOOL  __stdcall TlsSetValue(DWORD dwTlsIndex, void* lpTlsValue);

uint32_t illvm_pal_tls_alloc(void) {
    return (uint32_t)TlsAlloc();
}

void* illvm_pal_tls_get(uint32_t key) {
    return TlsGetValue((DWORD)key);
}

void illvm_pal_tls_set(uint32_t key, void* value) {
    TlsSetValue((DWORD)key, value);
}
