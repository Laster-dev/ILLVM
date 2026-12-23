/*
 * Win32 平台抽象层 - 文件系统操作实现（kernel32.dll，全量 UTF-16 W-API）
 */
#include "illvm/pal.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;

#define INVALID_HANDLE_VALUE    ((HANDLE)(intptr_t)-1)
#define INVALID_FILE_ATTRIBUTES ((DWORD)0xFFFFFFFFu)
#define GENERIC_READ            0x80000000u
#define GENERIC_WRITE           0x40000000u
#define FILE_SHARE_READ         0x00000001u
#define FILE_SHARE_WRITE        0x00000002u
#define FILE_SHARE_DELETE       0x00000004u
#define CREATE_NEW              1u
#define CREATE_ALWAYS           2u
#define OPEN_EXISTING           3u
#define OPEN_ALWAYS             4u
#define TRUNCATE_EXISTING       5u
#define FILE_ATTRIBUTE_DIRECTORY 0x00000010u
#define FILE_ATTRIBUTE_NORMAL   0x00000080u

typedef struct {
    DWORD    dwFileAttributes;
    DWORD    ftCreationTimeLo;
    DWORD    ftCreationTimeHi;
    DWORD    ftLastAccessTimeLo;
    DWORD    ftLastAccessTimeHi;
    DWORD    ftLastWriteTimeLo;
    DWORD    ftLastWriteTimeHi;
    DWORD    nFileSizeHigh;
    DWORD    nFileSizeLow;
    DWORD    dwReserved0;
    DWORD    dwReserved1;
    uint16_t cFileName[260];
    uint16_t cAlternateFileName[14];
} WIN32_FIND_DATAW;

__declspec(dllimport) HANDLE __stdcall CreateFileW(
    const uint16_t* lpFileName, DWORD dwDesiredAccess, DWORD dwShareMode,
    void* lpSecurityAttributes, DWORD dwCreationDisposition,
    DWORD dwFlagsAndAttributes, HANDLE hTemplateFile);
__declspec(dllimport) DWORD  __stdcall GetFileSize(HANDLE hFile, DWORD* lpFileSizeHigh);
__declspec(dllimport) BOOL   __stdcall GetFileSizeEx(HANDLE hFile, int64_t* lpFileSize);
__declspec(dllimport) BOOL   __stdcall SetFilePointerEx(HANDLE hFile, int64_t liDistanceToMove, int64_t* lpNewFilePointer, DWORD dwMoveMethod);
__declspec(dllimport) BOOL   __stdcall SetEndOfFile(HANDLE hFile);
__declspec(dllimport) BOOL   __stdcall FlushFileBuffers(HANDLE hFile);
__declspec(dllimport) DWORD  __stdcall GetLastError(void);
__declspec(dllimport) BOOL   __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) DWORD  __stdcall GetFileAttributesW(const uint16_t* lpFileName);
__declspec(dllimport) BOOL   __stdcall SetFileAttributesW(const uint16_t* lpFileName, DWORD dwFileAttributes);
__declspec(dllimport) BOOL   __stdcall SetCurrentDirectoryW(const uint16_t* lpPathName);
__declspec(dllimport) HANDLE __stdcall FindFirstFileW(const uint16_t* lpFileName, WIN32_FIND_DATAW* lpFindFileData);
__declspec(dllimport) BOOL   __stdcall FindNextFileW(HANDLE hFindFile, WIN32_FIND_DATAW* lpFindFileData);
__declspec(dllimport) BOOL   __stdcall FindClose(HANDLE hFindFile);
__declspec(dllimport) BOOL   __stdcall DeleteFileW(const uint16_t* lpFileName);
__declspec(dllimport) BOOL   __stdcall CopyFileW(const uint16_t* lpExistingFileName, const uint16_t* lpNewFileName, BOOL bFailIfExists);
__declspec(dllimport) BOOL   __stdcall MoveFileW(const uint16_t* lpExistingFileName, const uint16_t* lpNewFileName);
__declspec(dllimport) BOOL   __stdcall CreateDirectoryW(const uint16_t* lpPathName, void* lpSecurityAttributes);
__declspec(dllimport) BOOL   __stdcall RemoveDirectoryW(const uint16_t* lpPathName);
__declspec(dllimport) BOOL   __stdcall ReadFile(
    HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead,
    DWORD* lpNumberOfBytesRead, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall WriteFile(
    HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite,
    DWORD* lpNumberOfBytesWritten, void* lpOverlapped);

int32_t illvm_pal_file_write_all(const uint16_t* path, const void* data, uint32_t length) {
    if (!path) return 0;
    HANDLE h = CreateFileW(path, GENERIC_WRITE, 0, (void*)0, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, (void*)0);
    if (h == INVALID_HANDLE_VALUE) return 0;
    BOOL ok = 1;
    if (data && length > 0) {
        DWORD written = 0;
        ok = WriteFile(h, data, length, &written, (void*)0);
    }
    CloseHandle(h);
    return ok ? 1 : 0;
}

void* illvm_pal_file_read_all(const uint16_t* path, uint32_t* out_length) {
    if (out_length) *out_length = 0;
    if (!path) return (void*)0;
    HANDLE h = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, (void*)0, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, (void*)0);
    if (h == INVALID_HANDLE_VALUE) return (void*)0;
    DWORD size = GetFileSize(h, (void*)0);
    if (size == 0 || size == INVALID_FILE_ATTRIBUTES) {
        CloseHandle(h);
        return (void*)0;
    }
    void* buf = illvm_pal_alloc(size);
    if (!buf) {
        CloseHandle(h);
        return (void*)0;
    }
    DWORD nread = 0;
    ReadFile(h, buf, size, &nread, (void*)0);
    CloseHandle(h);
    if (out_length) *out_length = nread;
    return buf;
}

int32_t illvm_pal_file_exists(const uint16_t* path) {
    if (!path) return 0;
    return (GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES) ? 1 : 0;
}

int32_t illvm_pal_file_delete(const uint16_t* path) {
    if (!path) return 0;
    return DeleteFileW(path) ? 1 : 0;
}

int32_t illvm_pal_file_copy(const uint16_t* src, const uint16_t* dst, int32_t overwrite) {
    if (!src || !dst) return 0;
    return CopyFileW(src, dst, overwrite ? 0 : 1) ? 1 : 0;
}

int32_t illvm_pal_file_move(const uint16_t* src, const uint16_t* dst) {
    if (!src || !dst) return 0;
    return MoveFileW(src, dst) ? 1 : 0;
}

int32_t illvm_pal_dir_exists(const uint16_t* path) {
    if (!path) return 0;
    DWORD attr = GetFileAttributesW(path);
    return (attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY) != 0) ? 1 : 0;
}

int32_t illvm_pal_dir_create(const uint16_t* path) {
    if (!path) return 0;
    return CreateDirectoryW(path, (void*)0) ? 1 : 0;
}

int32_t illvm_pal_dir_delete(const uint16_t* path) {
    if (!path) return 0;
    return RemoveDirectoryW(path) ? 1 : 0;
}

int32_t illvm_pal_set_current_dir(const uint16_t* path) {
    if (!path) return 0;
    return SetCurrentDirectoryW(path) ? 1 : 0;
}

int32_t illvm_pal_file_get_attributes(const uint16_t* path) {
    if (!path) return -1;
    DWORD attr = GetFileAttributesW(path);
    return (attr == INVALID_FILE_ATTRIBUTES) ? -1 : (int32_t)attr;
}

int32_t illvm_pal_file_set_attributes(const uint16_t* path, int32_t attrs) {
    if (!path) return 0;
    return SetFileAttributesW(path, (DWORD)attrs) ? 1 : 0;
}

void* illvm_pal_fs_open(const uint16_t* path, int32_t mode, int32_t access, int32_t share) {
    if (!path) return (void*)0;
    DWORD dwAccess = 0;
    if (access & 1) dwAccess |= GENERIC_READ;
    if (access & 2) dwAccess |= GENERIC_WRITE;

    DWORD dwShare = 0;
    if (share & 1) dwShare |= FILE_SHARE_READ;
    if (share & 2) dwShare |= FILE_SHARE_WRITE;
    if (share & 4) dwShare |= FILE_SHARE_DELETE;

    /* FileMode: 1=CreateNew, 2=Create, 3=Open, 4=OpenOrCreate, 5=Truncate, 6=Append */
    DWORD dwDisp = OPEN_EXISTING;
    if (mode == 1) dwDisp = CREATE_NEW;
    else if (mode == 2) dwDisp = CREATE_ALWAYS;
    else if (mode == 3) dwDisp = OPEN_EXISTING;
    else if (mode == 4) dwDisp = OPEN_ALWAYS;
    else if (mode == 5) dwDisp = TRUNCATE_EXISTING;
    else if (mode == 6) dwDisp = OPEN_ALWAYS;

    HANDLE h = CreateFileW(path, dwAccess, dwShare, (void*)0, dwDisp, FILE_ATTRIBUTE_NORMAL, (void*)0);
    if (h == INVALID_HANDLE_VALUE) return (void*)0;
    if (mode == 6) {
        int64_t newPos = 0;
        SetFilePointerEx(h, 0, &newPos, 2 /* FILE_END */);
    }
    return h;
}

int32_t illvm_pal_fs_read(void* handle, void* buf, int32_t count) {
    if (!handle || !buf || count <= 0) return 0;
    DWORD nread = 0;
    if (!ReadFile((HANDLE)handle, buf, (DWORD)count, &nread, (void*)0)) return 0;
    return (int32_t)nread;
}

int32_t illvm_pal_fs_write(void* handle, const void* buf, int32_t count) {
    if (!handle || !buf || count <= 0) return 0;
    DWORD written = 0;
    if (!WriteFile((HANDLE)handle, buf, (DWORD)count, &written, (void*)0)) return -1;
    return (int32_t)written;
}

typedef struct {
    uint64_t Internal;
    uint64_t InternalHigh;
    DWORD    Offset;
    DWORD    OffsetHigh;
    HANDLE   hEvent;
} ILLVM_OVERLAPPED;

int32_t illvm_pal_fs_read_at(void* handle, void* buf, int32_t count, int64_t offset) {
    if (!handle || !buf || count <= 0 || offset < 0) return count <= 0 ? 0 : -1;
    ILLVM_OVERLAPPED ov;
    ov.Internal = 0;
    ov.InternalHigh = 0;
    ov.Offset = (DWORD)((uint64_t)offset & 0xFFFFFFFFu);
    ov.OffsetHigh = (DWORD)((uint64_t)offset >> 32);
    ov.hEvent = (HANDLE)0;
    DWORD nread = 0;
    if (!ReadFile((HANDLE)handle, buf, (DWORD)count, &nread, &ov)) {
        if (GetLastError() == 38) return 0;
        return -1;
    }
    return (int32_t)nread;
}

int32_t illvm_pal_fs_write_at(void* handle, const void* buf, int32_t count, int64_t offset) {
    if (!handle || offset < 0) return -1;
    if (count <= 0) return 0;
    if (!buf) return -1;
    const uint8_t* src = (const uint8_t*)buf;
    int32_t total = 0;
    while (total < count) {
        ILLVM_OVERLAPPED ov;
        ov.Internal = 0;
        ov.InternalHigh = 0;
        uint64_t cur = (uint64_t)offset + (uint64_t)total;
        ov.Offset = (DWORD)(cur & 0xFFFFFFFFu);
        ov.OffsetHigh = (DWORD)(cur >> 32);
        ov.hEvent = (HANDLE)0;
        DWORD written = 0;
        if (!WriteFile((HANDLE)handle, src + total, (DWORD)(count - total), &written, &ov)) return -1;
        if (written == 0) return -1;
        total += (int32_t)written;
    }
    return total;
}

int64_t illvm_pal_fs_seek(void* handle, int64_t offset, int32_t origin) {
    if (!handle) return -1;
    int64_t newPos = 0;
    if (!SetFilePointerEx((HANDLE)handle, offset, &newPos, (DWORD)origin)) return -1;
    return newPos;
}

int64_t illvm_pal_fs_length(void* handle) {
    if (!handle) return 0;
    int64_t sz = 0;
    if (!GetFileSizeEx((HANDLE)handle, &sz)) return 0;
    return sz;
}

int32_t illvm_pal_fs_set_length(void* handle, int64_t value) {
    if (!handle || value < 0) return 0;
    int64_t cur = 0;
    SetFilePointerEx((HANDLE)handle, 0, &cur, 1 /* FILE_CURRENT */);
    int64_t tmp = 0;
    if (!SetFilePointerEx((HANDLE)handle, value, &tmp, 0 /* FILE_BEGIN */)) return 0;
    BOOL ok = SetEndOfFile((HANDLE)handle);
    SetFilePointerEx((HANDLE)handle, cur, &tmp, 0);
    return ok ? 1 : 0;
}

void illvm_pal_fs_flush(void* handle) {
    if (handle) FlushFileBuffers((HANDLE)handle);
}

void illvm_pal_fs_close(void* handle) {
    if (handle) CloseHandle((HANDLE)handle);
}

static void copy_wstr(const uint16_t* src, uint16_t* dst, uint32_t cap) {
    if (!dst || cap == 0) return;
    uint32_t i = 0;
    while (src[i] && i + 1 < cap) { dst[i] = src[i]; i++; }
    dst[i] = 0;
}

void* illvm_pal_dir_find_first(const uint16_t* pattern, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    if (!pattern) return (void*)0;
    WIN32_FIND_DATAW fd;
    HANDLE h = FindFirstFileW(pattern, &fd);
    if (h == INVALID_HANDLE_VALUE) return (void*)0;
    copy_wstr(fd.cFileName, name_buf, cap);
    if (is_dir) *is_dir = (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) ? 1 : 0;
    return h;
}

int32_t illvm_pal_dir_find_next(void* find_handle, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    if (!find_handle) return 0;
    WIN32_FIND_DATAW fd;
    if (!FindNextFileW((HANDLE)find_handle, &fd)) return 0;
    copy_wstr(fd.cFileName, name_buf, cap);
    if (is_dir) *is_dir = (fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) ? 1 : 0;
    return 1;
}

void illvm_pal_dir_find_close(void* find_handle) {
    if (find_handle) FindClose((HANDLE)find_handle);
}
