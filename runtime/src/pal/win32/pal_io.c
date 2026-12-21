/*
 * Win32 平台抽象层 - 标准输入/输出/错误流实现（kernel32.dll）
 */
#include "illvm/pal.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define STD_INPUT_HANDLE  ((DWORD)-10)
#define STD_OUTPUT_HANDLE ((DWORD)-11)
#define STD_ERROR_HANDLE  ((DWORD)-12)

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) BOOL   __stdcall ReadFile(
    HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead,
    DWORD* lpNumberOfBytesRead, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall WriteFile(
    HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite,
    DWORD* lpNumberOfBytesWritten, void* lpOverlapped);

static HANDLE resolve_std_handle(IllvmStdStream stream) {
    switch (stream) {
        case ILLVM_STD_IN:  return GetStdHandle(STD_INPUT_HANDLE);
        case ILLVM_STD_OUT: return GetStdHandle(STD_OUTPUT_HANDLE);
        case ILLVM_STD_ERR: return GetStdHandle(STD_ERROR_HANDLE);
        default:            return (HANDLE)0;
    }
}

int32_t illvm_pal_stream_write(IllvmStdStream stream, const void* data, uint32_t length) {
    HANDLE h = resolve_std_handle(stream);
    if (!h || length == 0) return 0;
    DWORD written = 0;
    if (!WriteFile(h, data, length, &written, (void*)0)) return -1;
    return (int32_t)written;
}

int32_t illvm_pal_stream_read_byte(IllvmStdStream stream, char* out_ch) {
    HANDLE h = resolve_std_handle(stream);
    if (!h || !out_ch) return 0;
    DWORD nread = 0;
    if (!ReadFile(h, out_ch, 1, &nread, (void*)0) || nread == 0) return 0;
    return 1;
}
