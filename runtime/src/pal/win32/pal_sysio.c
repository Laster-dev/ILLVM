/*
 * Win32 平台抽象层 - 高级系统 IO（MemoryMappedFile / NamedPipe / DriveInfo，纯 kernel32.dll，绝对零 CRT）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);
extern uint16_t* illvm_marshal_string_to_utf16(IllvmString* s);
extern void illvm_marshal_free(void* p);

typedef uint32_t DWORD;
typedef int32_t BOOL;
typedef void* HANDLE;

#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
#define PAGE_READONLY        0x02U
#define PAGE_READWRITE       0x04U
#define FILE_MAP_WRITE       0x0002U
#define FILE_MAP_READ        0x0004U
#define FILE_MAP_ALL_ACCESS  0x000F001FU

#define PIPE_ACCESS_INBOUND  0x00000001U
#define PIPE_ACCESS_OUTBOUND 0x00000002U
#define PIPE_ACCESS_DUPLEX   0x00000003U
#define PIPE_TYPE_BYTE       0x00000000U
#define PIPE_READMODE_BYTE   0x00000000U
#define PIPE_WAIT            0x00000000U

#define GENERIC_READ         0x80000000U
#define GENERIC_WRITE        0x40000000U
#define OPEN_EXISTING        3U
#define ERROR_PIPE_CONNECTED 535U

__declspec(dllimport) HANDLE __stdcall CreateFileMappingW(HANDLE hFile, void* lpAttr, DWORD flProtect, DWORD dwMaxSizeHigh, DWORD dwMaxSizeLow, const uint16_t* lpName);
__declspec(dllimport) HANDLE __stdcall OpenFileMappingW(DWORD dwDesiredAccess, BOOL bInheritHandle, const uint16_t* lpName);
__declspec(dllimport) void*  __stdcall MapViewOfFile(HANDLE hFileMappingObject, DWORD dwDesiredAccess, DWORD dwFileOffsetHigh, DWORD dwFileOffsetLow, size_t dwNumberOfBytesToMap);
__declspec(dllimport) BOOL   __stdcall UnmapViewOfFile(const void* lpBaseAddress);
__declspec(dllimport) BOOL   __stdcall FlushViewOfFile(const void* lpBaseAddress, size_t dwNumberOfBytesToFlush);
__declspec(dllimport) BOOL   __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD  __stdcall GetLastError(void);

__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(const uint16_t* lpName, DWORD dwOpenMode, DWORD dwPipeMode, DWORD nMaxInstances, DWORD nOutBufferSize, DWORD nInBufferSize, DWORD nDefaultTimeOut, void* lpSecurityAttributes);
__declspec(dllimport) BOOL   __stdcall ConnectNamedPipe(HANDLE hNamedPipe, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall DisconnectNamedPipe(HANDLE hNamedPipe);
__declspec(dllimport) BOOL   __stdcall WaitNamedPipeW(const uint16_t* lpNamedPipeName, DWORD nTimeOut);
__declspec(dllimport) HANDLE __stdcall CreateFileW(const uint16_t* lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode, void* lpSecurityAttributes, DWORD dwCreationDisposition, DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) BOOL   __stdcall ReadFile(HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead, DWORD* lpNumberOfBytesRead, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall WriteFile(HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite, DWORD* lpNumberOfBytesWritten, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall FlushFileBuffers(HANDLE hFile);

__declspec(dllimport) DWORD  __stdcall GetLogicalDrives(void);
__declspec(dllimport) DWORD  __stdcall GetDriveTypeW(const uint16_t* lpRootPathName);
__declspec(dllimport) BOOL   __stdcall GetDiskFreeSpaceExW(const uint16_t* lpDirectoryName, uint64_t* lpFreeBytesAvailableToCaller, uint64_t* lpTotalNumberOfBytes, uint64_t* lpTotalNumberOfFreeBytes);

/* === MemoryMappedFile === */
HANDLE illvm_mmf_create(HANDLE fileHandle, int64_t capacity, int32_t readOnly, IllvmString* mapName) {
    HANDLE hFile = fileHandle ? fileHandle : INVALID_HANDLE_VALUE;
    DWORD protect = readOnly ? PAGE_READONLY : PAGE_READWRITE;
    DWORD hi = (DWORD)((uint64_t)capacity >> 32);
    DWORD lo = (DWORD)((uint64_t)capacity & 0xFFFFFFFFULL);
    uint16_t* wName = (mapName && mapName->length > 0) ? illvm_marshal_string_to_utf16(mapName) : (uint16_t*)0;
    HANDLE h = CreateFileMappingW(hFile, (void*)0, protect, hi, lo, wName);
    if (wName) illvm_marshal_free(wName);
    return h;
}

HANDLE illvm_mmf_open(IllvmString* mapName, int32_t readOnly) {
    if (!mapName || mapName->length <= 0) return (HANDLE)0;
    uint16_t* wName = illvm_marshal_string_to_utf16(mapName);
    HANDLE h = OpenFileMappingW(readOnly ? FILE_MAP_READ : FILE_MAP_ALL_ACCESS, 0, wName);
    illvm_marshal_free(wName);
    return h;
}

void* illvm_mmf_map_view(HANDLE mapHandle, int64_t offset, int64_t size, int32_t readOnly) {
    if (!mapHandle) return (void*)0;
    DWORD access = readOnly ? FILE_MAP_READ : FILE_MAP_ALL_ACCESS;
    DWORD hi = (DWORD)((uint64_t)offset >> 32);
    DWORD lo = (DWORD)((uint64_t)offset & 0xFFFFFFFFULL);
    return MapViewOfFile(mapHandle, access, hi, lo, (size_t)size);
}

void illvm_mmf_unmap_view(void* viewPtr) {
    if (viewPtr) UnmapViewOfFile(viewPtr);
}

void illvm_mmf_flush_view(void* viewPtr, int64_t size) {
    if (viewPtr) FlushViewOfFile(viewPtr, (size_t)size);
}

void illvm_mmf_read_bytes(void* viewPtr, int64_t position, IllvmArray* dst, int32_t offset, int32_t count) {
    if (!viewPtr || !dst || count <= 0 || offset < 0 || offset + count > dst->length) return;
    memcpy((uint8_t*)(dst + 1) + offset, (const uint8_t*)viewPtr + position, (size_t)count);
}

void illvm_mmf_write_bytes(void* viewPtr, int64_t position, IllvmArray* src, int32_t offset, int32_t count) {
    if (!viewPtr || !src || count <= 0 || offset < 0 || offset + count > src->length) return;
    memcpy((uint8_t*)viewPtr + position, (const uint8_t*)(src + 1) + offset, (size_t)count);
}

void illvm_sysio_close_handle(HANDLE h) {
    if (h && h != INVALID_HANDLE_VALUE) CloseHandle(h);
}

/* === NamedPipe === */
HANDLE illvm_pipe_create_server(IllvmString* fullPipeName, int32_t direction, int32_t maxInstances, int32_t outBufSize, int32_t inBufSize) {
    if (!fullPipeName || fullPipeName->length <= 0) return (HANDLE)0;
    uint16_t* wName = illvm_marshal_string_to_utf16(fullPipeName);
    DWORD mode = PIPE_ACCESS_DUPLEX;
    if (direction == 1) mode = PIPE_ACCESS_INBOUND;
    else if (direction == 2) mode = PIPE_ACCESS_OUTBOUND;
    DWORD maxInst = (maxInstances <= 0 || maxInstances > 255) ? 255U : (DWORD)maxInstances;
    HANDLE h = CreateNamedPipeW(
        wName, mode, PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT,
        maxInst, (DWORD)(outBufSize > 0 ? outBufSize : 4096), (DWORD)(inBufSize > 0 ? inBufSize : 4096),
        0, (void*)0);
    illvm_marshal_free(wName);
    return (h == INVALID_HANDLE_VALUE) ? (HANDLE)0 : h;
}

int32_t illvm_pipe_wait_connection(HANDLE hPipe) {
    if (!hPipe || hPipe == INVALID_HANDLE_VALUE) return 0;
    BOOL ok = ConnectNamedPipe(hPipe, (void*)0);
    if (ok) return 1;
    return GetLastError() == ERROR_PIPE_CONNECTED ? 1 : 0;
}

void illvm_pipe_disconnect(HANDLE hPipe) {
    if (hPipe && hPipe != INVALID_HANDLE_VALUE) DisconnectNamedPipe(hPipe);
}

HANDLE illvm_pipe_connect_client(IllvmString* fullPipeName, int32_t direction, int32_t timeoutMs) {
    if (!fullPipeName || fullPipeName->length <= 0) return (HANDLE)0;
    uint16_t* wName = illvm_marshal_string_to_utf16(fullPipeName);
    DWORD access = GENERIC_READ | GENERIC_WRITE;
    if (direction == 1) access = GENERIC_READ;
    else if (direction == 2) access = GENERIC_WRITE;

    HANDLE h = CreateFileW(wName, access, 0, (void*)0, OPEN_EXISTING, 0, (HANDLE)0);
    if (h == INVALID_HANDLE_VALUE) {
        if (WaitNamedPipeW(wName, timeoutMs < 0 ? 0xFFFFFFFFU : (DWORD)timeoutMs)) {
            h = CreateFileW(wName, access, 0, (void*)0, OPEN_EXISTING, 0, (HANDLE)0);
        }
    }
    illvm_marshal_free(wName);
    return (h == INVALID_HANDLE_VALUE) ? (HANDLE)0 : h;
}

int32_t illvm_pipe_read(HANDLE hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!hPipe || hPipe == INVALID_HANDLE_VALUE || !buf || offset < 0 || count <= 0 || offset + count > buf->length) return 0;
    DWORD read = 0;
    if (!ReadFile(hPipe, (uint8_t*)(buf + 1) + offset, (DWORD)count, &read, (void*)0)) return 0;
    return (int32_t)read;
}

int32_t illvm_pipe_write(HANDLE hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!hPipe || hPipe == INVALID_HANDLE_VALUE || !buf || offset < 0 || count <= 0 || offset + count > buf->length) return 0;
    DWORD written = 0;
    if (!WriteFile(hPipe, (const uint8_t*)(buf + 1) + offset, (DWORD)count, &written, (void*)0)) return 0;
    return (int32_t)written;
}

void illvm_pipe_flush(HANDLE hPipe) {
    if (hPipe && hPipe != INVALID_HANDLE_VALUE) FlushFileBuffers(hPipe);
}

/* === DriveInfo === */
int32_t illvm_drive_get_mask(void) {
    return (int32_t)GetLogicalDrives();
}

int32_t illvm_drive_get_type(IllvmString* rootPath) {
    if (!rootPath || rootPath->length <= 0) return 0;
    uint16_t* wPath = illvm_marshal_string_to_utf16(rootPath);
    DWORD dt = GetDriveTypeW(wPath);
    illvm_marshal_free(wPath);
    return (int32_t)dt;
}

int32_t illvm_drive_get_space(IllvmString* rootPath, int64_t* outAvail, int64_t* outTotal, int64_t* outFree) {
    if (!rootPath || rootPath->length <= 0) return 0;
    uint16_t* wPath = illvm_marshal_string_to_utf16(rootPath);
    uint64_t a = 0, t = 0, f = 0;
    BOOL ok = GetDiskFreeSpaceExW(wPath, &a, &t, &f);
    illvm_marshal_free(wPath);
    if (!ok) return 0;
    if (outAvail) *outAvail = (int64_t)a;
    if (outTotal) *outTotal = (int64_t)t;
    if (outFree)  *outFree  = (int64_t)f;
    return 1;
}
