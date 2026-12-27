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
#define FILE_ATTRIBUTE_DIRECTORY             0x00000010u
#define FILE_ATTRIBUTE_NORMAL                0x00000080u
#define FILE_ATTRIBUTE_REPARSE_POINT         0x00000400u
#define FILE_WRITE_ATTRIBUTES                0x00000100u
#define FILE_FLAG_OPEN_REPARSE_POINT         0x00200000u
#define FILE_FLAG_BACKUP_SEMANTICS           0x02000000u
#define FILE_FLAG_FIRST_PIPE_INSTANCE        0x00080000u
#define FILE_FLAG_OVERLAPPED                 0x40000000u
#define PIPE_ACCESS_INBOUND                  0x00000001u
#define PIPE_TYPE_BYTE                       0x00000000u
#define PIPE_READMODE_BYTE                   0x00000000u
#define PIPE_WAIT                            0x00000000u
#define SYMBOLIC_LINK_FLAG_DIRECTORY         0x00000001u
#define SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE 0x00000002u
#define FSCTL_GET_REPARSE_POINT              0x000900A8u
#define IO_REPARSE_TAG_SYMLINK               0xA000000Cu
#define IO_REPARSE_TAG_MOUNT_POINT           0xA0000003u
#define MAXIMUM_REPARSE_DATA_BUFFER_SIZE     16384u
#define ERROR_INVALID_PARAMETER              87u
#define DOTNET_FILETIME_OFFSET               504911232000000000LL

typedef struct {
    DWORD dwLowDateTime;
    DWORD dwHighDateTime;
} WIN32_FILETIME;

typedef struct {
    DWORD          dwFileAttributes;
    WIN32_FILETIME ftCreationTime;
    WIN32_FILETIME ftLastAccessTime;
    WIN32_FILETIME ftLastWriteTime;
    DWORD          nFileSizeHigh;
    DWORD          nFileSizeLow;
} WIN32_FILE_ATTRIBUTE_DATA;

typedef struct {
    DWORD          dwFileAttributes;
    WIN32_FILETIME ftCreationTime;
    WIN32_FILETIME ftLastAccessTime;
    WIN32_FILETIME ftLastWriteTime;
    DWORD          dwVolumeSerialNumber;
    DWORD          nFileSizeHigh;
    DWORD          nFileSizeLow;
    DWORD          nNumberOfLinks;
    DWORD          nFileIndexHigh;
    DWORD          nFileIndexLow;
} BY_HANDLE_FILE_INFORMATION;

typedef struct {
    uint32_t ReparseTag;
    uint16_t ReparseDataLength;
    uint16_t Reserved;
    uint16_t SubstituteNameOffset;
    uint16_t SubstituteNameLength;
    uint16_t PrintNameOffset;
    uint16_t PrintNameLength;
    uint32_t Flags;
} REPARSE_SYMLINK_HEADER;

typedef struct {
    uint32_t ReparseTag;
    uint16_t ReparseDataLength;
    uint16_t Reserved;
    uint16_t SubstituteNameOffset;
    uint16_t SubstituteNameLength;
    uint16_t PrintNameOffset;
    uint16_t PrintNameLength;
} REPARSE_MOUNT_HEADER;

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
__declspec(dllimport) BOOL   __stdcall GetFileAttributesExW(
    const uint16_t* lpFileName, DWORD fInfoLevelId, void* lpFileInformation);
__declspec(dllimport) BOOL   __stdcall GetFileTime(
    HANDLE hFile, WIN32_FILETIME* lpCreationTime,
    WIN32_FILETIME* lpLastAccessTime, WIN32_FILETIME* lpLastWriteTime);
__declspec(dllimport) BOOL   __stdcall SetFileTime(
    HANDLE hFile, const WIN32_FILETIME* lpCreationTime,
    const WIN32_FILETIME* lpLastAccessTime, const WIN32_FILETIME* lpLastWriteTime);
__declspec(dllimport) BOOL   __stdcall GetFileInformationByHandle(
    HANDLE hFile, BY_HANDLE_FILE_INFORMATION* lpFileInformation);
__declspec(dllimport) uint8_t __stdcall CreateSymbolicLinkW(
    const uint16_t* lpSymlinkFileName, const uint16_t* lpTargetFileName, DWORD dwFlags);
__declspec(dllimport) BOOL   __stdcall DeviceIoControl(
    HANDLE hDevice, DWORD dwIoControlCode,
    void* lpInBuffer, DWORD nInBufferSize,
    void* lpOutBuffer, DWORD nOutBufferSize,
    DWORD* lpBytesReturned, void* lpOverlapped);
__declspec(dllimport) DWORD  __stdcall GetFinalPathNameByHandleW(
    HANDLE hFile, uint16_t* lpszFilePath, DWORD cchFilePath, DWORD dwFlags);
__declspec(dllimport) BOOL   __stdcall CreatePipe(
    HANDLE* hReadPipe, HANDLE* hWritePipe, void* lpPipeAttributes, DWORD nSize);
__declspec(dllimport) HANDLE __stdcall CreateNamedPipeW(
    const uint16_t* lpName, DWORD dwOpenMode, DWORD dwPipeMode,
    DWORD nMaxInstances, DWORD nOutBufferSize, DWORD nInBufferSize,
    DWORD nDefaultTimeOut, void* lpSecurityAttributes);
__declspec(dllimport) DWORD  __stdcall GetCurrentProcessId(void);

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

static int64_t filetime_to_dotnet_ticks(WIN32_FILETIME ft) {
    uint64_t raw = ((uint64_t)ft.dwHighDateTime << 32) | (uint64_t)ft.dwLowDateTime;
    return (int64_t)raw + DOTNET_FILETIME_OFFSET;
}

static int32_t dotnet_ticks_to_filetime(int64_t ticks, WIN32_FILETIME* out_ft) {
    if (ticks < DOTNET_FILETIME_OFFSET) return 0;
    uint64_t raw = (uint64_t)(ticks - DOTNET_FILETIME_OFFSET);
    out_ft->dwLowDateTime  = (DWORD)(raw & 0xFFFFFFFFu);
    out_ft->dwHighDateTime = (DWORD)(raw >> 32);
    return 1;
}

int32_t illvm_pal_fs_get_attributes_handle(void* handle) {
    if (!handle || handle == INVALID_HANDLE_VALUE) return -1;
    BY_HANDLE_FILE_INFORMATION info;
    if (!GetFileInformationByHandle((HANDLE)handle, &info)) return -1;
    return (int32_t)info.dwFileAttributes;
}

int32_t illvm_pal_fs_get_times(
    const uint16_t* path,
    int64_t* out_creation_ticks,
    int64_t* out_access_ticks,
    int64_t* out_write_ticks)
{
    if (!path) return 0;
    WIN32_FILE_ATTRIBUTE_DATA data;
    if (!GetFileAttributesExW(path, 0 /* GetFileExInfoStandard */, &data)) return 0;
    if (out_creation_ticks) *out_creation_ticks = filetime_to_dotnet_ticks(data.ftCreationTime);
    if (out_access_ticks)   *out_access_ticks   = filetime_to_dotnet_ticks(data.ftLastAccessTime);
    if (out_write_ticks)    *out_write_ticks    = filetime_to_dotnet_ticks(data.ftLastWriteTime);
    return 1;
}

int32_t illvm_pal_fs_set_times(
    const uint16_t* path,
    int64_t creation_ticks,
    int64_t access_ticks,
    int64_t write_ticks)
{
    if (!path) return 0;
    WIN32_FILETIME ftC, ftA, ftW;
    const WIN32_FILETIME* pC = (const WIN32_FILETIME*)0;
    const WIN32_FILETIME* pA = (const WIN32_FILETIME*)0;
    const WIN32_FILETIME* pW = (const WIN32_FILETIME*)0;
    if (creation_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(creation_ticks, &ftC)) return 0;
        pC = &ftC;
    }
    if (access_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(access_ticks, &ftA)) return 0;
        pA = &ftA;
    }
    if (write_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(write_ticks, &ftW)) return 0;
        pW = &ftW;
    }
    HANDLE h = CreateFileW(
        path,
        FILE_WRITE_ATTRIBUTES,
        FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
        (void*)0,
        OPEN_EXISTING,
        FILE_FLAG_BACKUP_SEMANTICS,
        (void*)0);
    if (h == INVALID_HANDLE_VALUE) return 0;
    BOOL ok = SetFileTime(h, pC, pA, pW);
    CloseHandle(h);
    return ok ? 1 : 0;
}

int32_t illvm_pal_fs_get_times_handle(
    void* handle,
    int64_t* out_creation_ticks,
    int64_t* out_access_ticks,
    int64_t* out_write_ticks)
{
    if (!handle || handle == INVALID_HANDLE_VALUE) return 0;
    WIN32_FILETIME ftC, ftA, ftW;
    if (!GetFileTime((HANDLE)handle, &ftC, &ftA, &ftW)) return 0;
    if (out_creation_ticks) *out_creation_ticks = filetime_to_dotnet_ticks(ftC);
    if (out_access_ticks)   *out_access_ticks   = filetime_to_dotnet_ticks(ftA);
    if (out_write_ticks)    *out_write_ticks    = filetime_to_dotnet_ticks(ftW);
    return 1;
}

int32_t illvm_pal_fs_set_times_handle(
    void* handle,
    int64_t creation_ticks,
    int64_t access_ticks,
    int64_t write_ticks)
{
    if (!handle || handle == INVALID_HANDLE_VALUE) return 0;
    WIN32_FILETIME ftC, ftA, ftW;
    const WIN32_FILETIME* pC = (const WIN32_FILETIME*)0;
    const WIN32_FILETIME* pA = (const WIN32_FILETIME*)0;
    const WIN32_FILETIME* pW = (const WIN32_FILETIME*)0;
    if (creation_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(creation_ticks, &ftC)) return 0;
        pC = &ftC;
    }
    if (access_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(access_ticks, &ftA)) return 0;
        pA = &ftA;
    }
    if (write_ticks >= 0) {
        if (!dotnet_ticks_to_filetime(write_ticks, &ftW)) return 0;
        pW = &ftW;
    }
    return SetFileTime((HANDLE)handle, pC, pA, pW) ? 1 : 0;
}

int32_t illvm_pal_fs_create_symlink(const uint16_t* link_path, const uint16_t* target_path, int32_t is_dir) {
    if (!link_path || !target_path) return 0;
    DWORD flags = is_dir ? SYMBOLIC_LINK_FLAG_DIRECTORY : 0u;
    if (CreateSymbolicLinkW(link_path, target_path, flags | SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE))
        return 1;
    if (GetLastError() == ERROR_INVALID_PARAMETER) {
        return CreateSymbolicLinkW(link_path, target_path, flags) ? 1 : 0;
    }
    return 0;
}

int32_t illvm_pal_fs_read_symlink(const uint16_t* path, uint16_t** out_target, uint32_t* out_len) {
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    if (!path) return -1;

    DWORD attr = GetFileAttributesW(path);
    if (attr == INVALID_FILE_ATTRIBUTES) return -1;
    if ((attr & FILE_ATTRIBUTE_REPARSE_POINT) == 0) return 0;

    HANDLE h = CreateFileW(
        path,
        0,
        FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
        (void*)0,
        OPEN_EXISTING,
        FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT,
        (void*)0);
    if (h == INVALID_HANDLE_VALUE) return -1;

    uint8_t* rdb = (uint8_t*)illvm_pal_alloc(MAXIMUM_REPARSE_DATA_BUFFER_SIZE);
    if (!rdb) {
        CloseHandle(h);
        return -1;
    }

    DWORD bytes_returned = 0;
    BOOL ok = DeviceIoControl(
        h,
        FSCTL_GET_REPARSE_POINT,
        (void*)0, 0,
        rdb, MAXIMUM_REPARSE_DATA_BUFFER_SIZE,
        &bytes_returned,
        (void*)0);
    CloseHandle(h);

    if (!ok || bytes_returned < sizeof(REPARSE_MOUNT_HEADER)) {
        illvm_pal_free(rdb);
        return -1;
    }

    uint32_t tag = ((const REPARSE_MOUNT_HEADER*)rdb)->ReparseTag;
    const uint8_t* path_buf = (const uint8_t*)0;
    uint32_t header_size = 0;
    uint16_t sub_off = 0, sub_len = 0, prt_off = 0, prt_len = 0;

    if (tag == IO_REPARSE_TAG_SYMLINK) {
        if (bytes_returned < sizeof(REPARSE_SYMLINK_HEADER)) {
            illvm_pal_free(rdb);
            return -1;
        }
        const REPARSE_SYMLINK_HEADER* hdr = (const REPARSE_SYMLINK_HEADER*)rdb;
        sub_off = hdr->SubstituteNameOffset;
        sub_len = hdr->SubstituteNameLength;
        prt_off = hdr->PrintNameOffset;
        prt_len = hdr->PrintNameLength;
        header_size = (uint32_t)sizeof(REPARSE_SYMLINK_HEADER);
        path_buf = rdb + header_size;
    } else if (tag == IO_REPARSE_TAG_MOUNT_POINT) {
        const REPARSE_MOUNT_HEADER* hdr = (const REPARSE_MOUNT_HEADER*)rdb;
        sub_off = hdr->SubstituteNameOffset;
        sub_len = hdr->SubstituteNameLength;
        prt_off = hdr->PrintNameOffset;
        prt_len = hdr->PrintNameLength;
        header_size = (uint32_t)sizeof(REPARSE_MOUNT_HEADER);
        path_buf = rdb + header_size;
    } else {
        illvm_pal_free(rdb);
        return 0;
    }

    uint32_t use_off = (prt_len > 0) ? prt_off : sub_off;
    uint32_t use_len = (prt_len > 0) ? prt_len : sub_len;
    int32_t  used_sub = (prt_len == 0) ? 1 : 0;

    if ((use_off & 1u) != 0 || (use_len & 1u) != 0 || use_off + use_len > bytes_returned - header_size) {
        illvm_pal_free(rdb);
        return -1;
    }

    const uint16_t* src = (const uint16_t*)(path_buf + use_off);
    uint32_t chars = use_len / 2u;

    /* 若回退到 SubstituteName 且含 \??\ 前缀（如 \??\C:\...），剥离内核对象前缀 */
    if (used_sub && chars >= 6 &&
        src[0] == '\\' && src[1] == '?' && src[2] == '?' && src[3] == '\\' && src[5] == ':') {
        src += 4;
        chars -= 4;
    }

    uint16_t* dst = (uint16_t*)illvm_pal_alloc((size_t)(chars + 1u) * sizeof(uint16_t));
    if (!dst) {
        illvm_pal_free(rdb);
        return -1;
    }
    for (uint32_t i = 0; i < chars; i++) dst[i] = src[i];
    dst[chars] = 0;

    illvm_pal_free(rdb);
    if (out_target) *out_target = dst;
    else illvm_pal_free(dst);
    if (out_len) *out_len = chars;
    return 1;
}

int32_t illvm_pal_fs_resolve_final_target(
    const uint16_t* path,
    uint16_t** out_target,
    uint32_t* out_len,
    int32_t* out_is_dir)
{
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    if (out_is_dir) *out_is_dir = 0;
    if (!path) return -1;

    DWORD attr = GetFileAttributesW(path);
    if (attr == INVALID_FILE_ATTRIBUTES) return -1;
    if ((attr & FILE_ATTRIBUTE_REPARSE_POINT) == 0) return 0;

    HANDLE h = CreateFileW(
        path,
        0,
        FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
        (void*)0,
        OPEN_EXISTING,
        FILE_FLAG_BACKUP_SEMANTICS,
        (void*)0);
    if (h == INVALID_HANDLE_VALUE) return -1;

    BY_HANDLE_FILE_INFORMATION info;
    int32_t is_dir = 0;
    if (GetFileInformationByHandle(h, &info)) {
        is_dir = (info.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) ? 1 : 0;
    }

    DWORD needed = GetFinalPathNameByHandleW(h, (uint16_t*)0, 0, 0 /* FILE_NAME_NORMALIZED | VOLUME_NAME_DOS */);
    if (needed == 0) {
        CloseHandle(h);
        return -1;
    }

    uint16_t* buf = (uint16_t*)illvm_pal_alloc((size_t)(needed + 1u) * sizeof(uint16_t));
    if (!buf) {
        CloseHandle(h);
        return -1;
    }

    DWORD len = GetFinalPathNameByHandleW(h, buf, needed + 1u, 0);
    CloseHandle(h);
    if (len == 0 || len > needed) {
        illvm_pal_free(buf);
        return -1;
    }

    const uint16_t* start = buf;
    uint32_t out_chars = (uint32_t)len;
    if (out_chars >= 8 &&
        buf[0] == '\\' && buf[1] == '\\' && buf[2] == '?' && buf[3] == '\\' &&
        buf[4] == 'U'  && buf[5] == 'N'  && buf[6] == 'C' && buf[7] == '\\') {
        /* \\?\UNC\server\share -> \\server\share */
        buf[6] = '\\';
        start = buf + 6;
        out_chars -= 6;
    } else if (out_chars >= 4 &&
               buf[0] == '\\' && buf[1] == '\\' && buf[2] == '?' && buf[3] == '\\') {
        /* \\?\C:\path -> C:\path */
        start = buf + 4;
        out_chars -= 4;
    }

    if (start != buf) {
        for (uint32_t i = 0; i < out_chars; i++) buf[i] = start[i];
        buf[out_chars] = 0;
    }

    if (out_target) *out_target = buf;
    else illvm_pal_free(buf);
    if (out_len) *out_len = out_chars;
    if (out_is_dir) *out_is_dir = is_dir;
    return 1;
}

static uint64_t g_anon_pipe_seq = 0;

static void append_hex_u64(uint16_t* dst, uint32_t* pos, uint64_t val) {
    static const uint16_t hex[16] = {
        '0','1','2','3','4','5','6','7','8','9','a','b','c','d','e','f'
    };
    for (int i = 15; i >= 0; i--) {
        dst[(*pos)++] = hex[(val >> (i * 4)) & 0xFu];
    }
}

int32_t illvm_pal_fs_create_anonymous_pipe(
    void** out_read_handle,
    void** out_write_handle,
    int32_t async_read,
    int32_t async_write)
{
    if (!out_read_handle || !out_write_handle) return 0;
    *out_read_handle = (void*)0;
    *out_write_handle = (void*)0;

    if (!async_read && !async_write) {
        HANDLE hRead = (HANDLE)0;
        HANDLE hWrite = (HANDLE)0;
        if (!CreatePipe(&hRead, &hWrite, (void*)0, 0)) return 0;
        *out_read_handle = hRead;
        *out_write_handle = hWrite;
        return 1;
    }

    /* Windows CreatePipe 不支持 OVERLAPPED，异步管道通过唯一命名管道创建（对齐 .NET 11） */
    static const uint16_t prefix[] = {
        '\\','\\','.','\\','p','i','p','e','\\','i','l','l','v','m','.','a','n','o','n','.'
    };
    uint16_t name[96];
    uint32_t pos = 0;
    for (uint32_t i = 0; i < (uint32_t)(sizeof(prefix) / sizeof(prefix[0])); i++) {
        name[pos++] = prefix[i];
    }
    uint64_t pid = (uint64_t)GetCurrentProcessId();
    uint64_t seq = __atomic_add_fetch(&g_anon_pipe_seq, 1ULL, __ATOMIC_RELAXED);
    append_hex_u64(name, &pos, pid);
    name[pos++] = '.';
    append_hex_u64(name, &pos, seq);
    name[pos] = 0;

    DWORD openMode = PIPE_ACCESS_INBOUND | FILE_FLAG_FIRST_PIPE_INSTANCE;
    if (async_read) openMode |= FILE_FLAG_OVERLAPPED;

    HANDLE hRead = CreateNamedPipeW(
        name,
        openMode,
        PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT,
        1,
        4096,
        4096,
        0,
        (void*)0);
    if (hRead == INVALID_HANDLE_VALUE) return 0;

    DWORD writeFlags = async_write ? FILE_FLAG_OVERLAPPED : FILE_ATTRIBUTE_NORMAL;
    HANDLE hWrite = CreateFileW(
        name,
        GENERIC_WRITE,
        0,
        (void*)0,
        OPEN_EXISTING,
        writeFlags,
        (void*)0);
    if (hWrite == INVALID_HANDLE_VALUE) {
        CloseHandle(hRead);
        return 0;
    }

    *out_read_handle = hRead;
    *out_write_handle = hWrite;
    return 1;
}

int32_t illvm_pal_fs_get_unix_mode(const uint16_t* path) {
    (void)path;
    return -1;
}

int32_t illvm_pal_fs_set_unix_mode(const uint16_t* path, int32_t mode) {
    (void)path;
    (void)mode;
    return -1;
}
