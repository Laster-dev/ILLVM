/*
 * Linux 平台抽象层 - 文件系统、流式句柄、符号链接、匿名管道与目录枚举（零 CRT）
 */
#include "illvm/pal.h"
#include "linux_syscall.h"

#define ILLVM_PATH_MAX 4096

/* 将 fd 编码为非空 void* 句柄（fd + 1，避免 fd == 0 变成 NULL） */
static inline void* fd_to_handle(int32_t fd) {
    return fd < 0 ? (void*)0 : (void*)(intptr_t)(fd + 1);
}

static inline int32_t handle_to_fd(void* handle) {
    return !handle ? -1 : (int32_t)((intptr_t)handle - 1);
}

static int64_t timespec_to_dotnet_ticks(int64_t sec, int64_t nsec) {
    return LINUX_DOTNET_UNIX_EPOCH_TICKS + sec * 10000000LL + (nsec / 100LL);
}

static void dotnet_ticks_to_timespec(int64_t ticks, struct linux_timespec* out_ts) {
    if (ticks <= 0) {
        out_ts->tv_sec = 0;
        out_ts->tv_nsec = LINUX_UTIME_OMIT;
        return;
    }
    int64_t unix_ticks = ticks - LINUX_DOTNET_UNIX_EPOCH_TICKS;
    int64_t sec = unix_ticks / 10000000LL;
    int64_t rem = unix_ticks % 10000000LL;
    if (rem < 0) { sec -= 1; rem += 10000000LL; }
    out_ts->tv_sec = sec;
    out_ts->tv_nsec = rem * 100LL;
}

static int32_t stat_to_win32_attrs(const struct linux_stat* st) {
    int32_t attrs = 0;
    uint32_t ftype = st->st_mode & LINUX_S_IFMT;
    if (ftype == LINUX_S_IFDIR) attrs |= 0x10;   /* FILE_ATTRIBUTE_DIRECTORY */
    if (ftype == LINUX_S_IFLNK) attrs |= 0x400;  /* FILE_ATTRIBUTE_REPARSE_POINT */
    if ((st->st_mode & 0222u) == 0) attrs |= 0x1;/* FILE_ATTRIBUTE_READONLY */
    if (attrs == 0) attrs = 0x80;                /* FILE_ATTRIBUTE_NORMAL */
    return attrs;
}

int32_t illvm_pal_file_write_all(const uint16_t* path, const void* data, uint32_t length) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    int64_t fd = illvm_syscall4(
        LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8,
        LINUX_O_WRONLY | LINUX_O_CREAT | LINUX_O_TRUNC | LINUX_O_CLOEXEC, 0666);
    if (fd < 0) return 0;
    const uint8_t* p = (const uint8_t*)data;
    uint32_t written = 0;
    int32_t ok = 1;
    while (written < length) {
        int64_t r = illvm_syscall3(LINUX_SYS_write, fd, (int64_t)(uintptr_t)(p + written), (int64_t)(length - written));
        if (r == -LINUX_EINTR) continue;
        if (r <= 0) { ok = 0; break; }
        written += (uint32_t)r;
    }
    illvm_syscall1(LINUX_SYS_close, fd);
    return ok;
}

void* illvm_pal_file_read_all(const uint16_t* path, uint32_t* out_length) {
    if (out_length) *out_length = 0;
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return (void*)0;
    int64_t fd = illvm_syscall4(
        LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8,
        LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
    if (fd < 0) return (void*)0;
    struct linux_stat st;
    if (illvm_syscall2(LINUX_SYS_fstat, fd, (int64_t)(uintptr_t)&st) < 0 || st.st_size < 0) {
        illvm_syscall1(LINUX_SYS_close, fd);
        return (void*)0;
    }
    uint32_t sz = (uint32_t)st.st_size;
    uint8_t* buf = (uint8_t*)illvm_pal_alloc((size_t)sz + 1);
    if (!buf) {
        illvm_syscall1(LINUX_SYS_close, fd);
        return (void*)0;
    }
    uint32_t off = 0;
    while (off < sz) {
        int64_t r = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)(buf + off), (int64_t)(sz - off));
        if (r == -LINUX_EINTR) continue;
        if (r <= 0) break;
        off += (uint32_t)r;
    }
    buf[off] = 0;
    illvm_syscall1(LINUX_SYS_close, fd);
    if (out_length) *out_length = off;
    return buf;
}

int32_t illvm_pal_file_exists(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)&st, 0) < 0)
        return 0;
    return (st.st_mode & LINUX_S_IFMT) != LINUX_S_IFDIR ? 1 : 0;
}

int32_t illvm_pal_file_delete(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    return illvm_syscall3(LINUX_SYS_unlinkat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, 0) == 0 ? 1 : 0;
}

int32_t illvm_pal_file_copy(const uint16_t* src, const uint16_t* dst, int32_t overwrite) {
    char u8_src[ILLVM_PATH_MAX], u8_dst[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(src, u8_src, ILLVM_PATH_MAX) < 0) return 0;
    if (illvm_linux_path_to_utf8(dst, u8_dst, ILLVM_PATH_MAX) < 0) return 0;
    int64_t sfd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8_src, LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
    if (sfd < 0) return 0;
    int32_t dflags = LINUX_O_WRONLY | LINUX_O_CREAT | LINUX_O_CLOEXEC | (overwrite ? LINUX_O_TRUNC : LINUX_O_EXCL);
    int64_t dfd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8_dst, dflags, 0666);
    if (dfd < 0) { illvm_syscall1(LINUX_SYS_close, sfd); return 0; }
    uint8_t buf[8192];
    int32_t ok = 1;
    for (;;) {
        int64_t n = illvm_syscall3(LINUX_SYS_read, sfd, (int64_t)(uintptr_t)buf, (int64_t)sizeof(buf));
        if (n == -LINUX_EINTR) continue;
        if (n == 0) break;
        if (n < 0) { ok = 0; break; }
        int64_t woff = 0;
        while (woff < n) {
            int64_t w = illvm_syscall3(LINUX_SYS_write, dfd, (int64_t)(uintptr_t)(buf + woff), n - woff);
            if (w == -LINUX_EINTR) continue;
            if (w <= 0) { ok = 0; break; }
            woff += w;
        }
        if (!ok) break;
    }
    illvm_syscall1(LINUX_SYS_close, dfd);
    illvm_syscall1(LINUX_SYS_close, sfd);
    return ok;
}

int32_t illvm_pal_file_move(const uint16_t* src, const uint16_t* dst) {
    char u8_src[ILLVM_PATH_MAX], u8_dst[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(src, u8_src, ILLVM_PATH_MAX) < 0) return 0;
    if (illvm_linux_path_to_utf8(dst, u8_dst, ILLVM_PATH_MAX) < 0) return 0;
    return illvm_syscall4(LINUX_SYS_renameat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8_src,
                          LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8_dst) == 0 ? 1 : 0;
}

int32_t illvm_pal_dir_exists(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)&st, 0) < 0)
        return 0;
    return (st.st_mode & LINUX_S_IFMT) == LINUX_S_IFDIR ? 1 : 0;
}

int32_t illvm_pal_dir_create(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    int64_t r = illvm_syscall3(LINUX_SYS_mkdirat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, 0777);
    if (r == 0) return 1;
    if (r == -LINUX_EEXIST) return illvm_pal_dir_exists(path);
    return 0;
}

int32_t illvm_pal_dir_delete(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    return illvm_syscall3(LINUX_SYS_unlinkat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, LINUX_AT_REMOVEDIR) == 0 ? 1 : 0;
}

int32_t illvm_pal_set_current_dir(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    return illvm_syscall1(LINUX_SYS_chdir, (int64_t)(uintptr_t)u8) == 0 ? 1 : 0;
}

int32_t illvm_pal_file_get_attributes(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return -1;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8,
                       (int64_t)(uintptr_t)&st, LINUX_AT_SYMLINK_NOFOLLOW) < 0)
        return -1;
    return stat_to_win32_attrs(&st);
}

int32_t illvm_pal_file_set_attributes(const uint16_t* path, int32_t attrs) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)&st, 0) < 0)
        return 0;
    uint32_t mode = st.st_mode & 07777u;
    if (attrs & 0x1) mode &= ~0222u;
    else mode |= 0200u;
    return illvm_syscall4(LINUX_SYS_fchmodat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)mode, 0) == 0 ? 1 : 0;
}

int32_t illvm_pal_fs_get_attributes_handle(void* handle) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0) return -1;
    struct linux_stat st;
    if (illvm_syscall2(LINUX_SYS_fstat, fd, (int64_t)(uintptr_t)&st) < 0) return -1;
    return stat_to_win32_attrs(&st);
}

int32_t illvm_pal_fs_get_unix_mode(const uint16_t* path) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return -1;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8,
                       (int64_t)(uintptr_t)&st, LINUX_AT_SYMLINK_NOFOLLOW) < 0)
        return -1;
    return (int32_t)(st.st_mode & 07777u);
}

int32_t illvm_pal_fs_set_unix_mode(const uint16_t* path, int32_t mode) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return -1;
    int64_t r = illvm_syscall4(LINUX_SYS_fchmodat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(mode & 07777), 0);
    return r == 0 ? 0 : -1;
}

int32_t illvm_pal_fs_get_times(const uint16_t* path, int64_t* out_creation_ticks, int64_t* out_access_ticks, int64_t* out_write_ticks) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall4(LINUX_SYS_newfstatat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)&st, 0) < 0)
        return 0;
    if (out_creation_ticks) *out_creation_ticks = timespec_to_dotnet_ticks(st.st_ctime, st.st_ctime_nsec);
    if (out_access_ticks)   *out_access_ticks   = timespec_to_dotnet_ticks(st.st_atime, st.st_atime_nsec);
    if (out_write_ticks)    *out_write_ticks    = timespec_to_dotnet_ticks(st.st_mtime, st.st_mtime_nsec);
    return 1;
}

int32_t illvm_pal_fs_set_times(const uint16_t* path, int64_t creation_ticks, int64_t access_ticks, int64_t write_ticks) {
    (void)creation_ticks;
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    struct linux_timespec ts[2];
    dotnet_ticks_to_timespec(access_ticks, &ts[0]);
    dotnet_ticks_to_timespec(write_ticks, &ts[1]);
    return illvm_syscall4(LINUX_SYS_utimensat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)ts, 0) == 0 ? 1 : 0;
}

int32_t illvm_pal_fs_get_times_handle(void* handle, int64_t* out_creation_ticks, int64_t* out_access_ticks, int64_t* out_write_ticks) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall2(LINUX_SYS_fstat, fd, (int64_t)(uintptr_t)&st) < 0) return 0;
    if (out_creation_ticks) *out_creation_ticks = timespec_to_dotnet_ticks(st.st_ctime, st.st_ctime_nsec);
    if (out_access_ticks)   *out_access_ticks   = timespec_to_dotnet_ticks(st.st_atime, st.st_atime_nsec);
    if (out_write_ticks)    *out_write_ticks    = timespec_to_dotnet_ticks(st.st_mtime, st.st_mtime_nsec);
    return 1;
}

int32_t illvm_pal_fs_set_times_handle(void* handle, int64_t creation_ticks, int64_t access_ticks, int64_t write_ticks) {
    (void)creation_ticks;
    int32_t fd = handle_to_fd(handle);
    if (fd < 0) return 0;
    struct linux_timespec ts[2];
    dotnet_ticks_to_timespec(access_ticks, &ts[0]);
    dotnet_ticks_to_timespec(write_ticks, &ts[1]);
    return illvm_syscall4(LINUX_SYS_utimensat, fd, 0, (int64_t)(uintptr_t)ts, 0) == 0 ? 1 : 0;
}

int32_t illvm_pal_fs_create_symlink(const uint16_t* link_path, const uint16_t* target_path, int32_t is_dir) {
    (void)is_dir;
    char u8_link[ILLVM_PATH_MAX], u8_target[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(link_path, u8_link, ILLVM_PATH_MAX) < 0) return 0;
    if (illvm_linux_path_to_utf8(target_path, u8_target, ILLVM_PATH_MAX) < 0) return 0;
    return illvm_syscall3(LINUX_SYS_symlinkat, (int64_t)(uintptr_t)u8_target, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8_link) == 0 ? 1 : 0;
}

int32_t illvm_pal_fs_read_symlink(const uint16_t* path, uint16_t** out_target, uint32_t* out_len) {
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    char u8[ILLVM_PATH_MAX], target_u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    int64_t n = illvm_syscall4(LINUX_SYS_readlinkat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8,
                               (int64_t)(uintptr_t)target_u8, ILLVM_PATH_MAX - 1);
    if (n < 0) return 0;
    target_u8[n] = '\0';
    int32_t wlen = illvm_linux_utf8_to_utf16(target_u8, (int32_t)n, (uint16_t*)0, 0);
    uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
    if (!wbuf) return 0;
    illvm_linux_utf8_to_utf16(target_u8, (int32_t)n, wbuf, wlen + 1);
    wbuf[wlen] = 0;
    if (out_target) *out_target = wbuf;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

int32_t illvm_pal_fs_resolve_final_target(const uint16_t* path, uint16_t** out_target, uint32_t* out_len, int32_t* out_is_dir) {
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    if (out_is_dir) *out_is_dir = 0;
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return 0;
    int64_t fd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
    if (fd < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall2(LINUX_SYS_fstat, fd, (int64_t)(uintptr_t)&st) == 0 && out_is_dir) {
        *out_is_dir = ((st.st_mode & LINUX_S_IFMT) == LINUX_S_IFDIR) ? 1 : 0;
    }
    char proc_fd[64];
    const char* prefix = "/proc/self/fd/";
    int32_t p = 0;
    while (prefix[p]) { proc_fd[p] = prefix[p]; p++; }
    int64_t v = fd;
    char digits[24];
    int32_t dn = 0;
    if (v == 0) digits[dn++] = '0';
    else while (v > 0) { digits[dn++] = (char)('0' + (v % 10)); v /= 10; }
    for (int32_t i = 0; i < dn; i++) proc_fd[p++] = digits[dn - 1 - i];
    proc_fd[p] = '\0';

    char resolved[ILLVM_PATH_MAX];
    int64_t n = illvm_syscall4(LINUX_SYS_readlinkat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)proc_fd,
                               (int64_t)(uintptr_t)resolved, ILLVM_PATH_MAX - 1);
    illvm_syscall1(LINUX_SYS_close, fd);
    if (n < 0) return 0;
    resolved[n] = '\0';
    int32_t wlen = illvm_linux_utf8_to_utf16(resolved, (int32_t)n, (uint16_t*)0, 0);
    uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
    if (!wbuf) return 0;
    illvm_linux_utf8_to_utf16(resolved, (int32_t)n, wbuf, wlen + 1);
    wbuf[wlen] = 0;
    if (out_target) *out_target = wbuf;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

int32_t illvm_pal_fs_create_anonymous_pipe(void** out_read_handle, void** out_write_handle, int32_t async_read, int32_t async_write) {
    (void)async_read; (void)async_write;
    int32_t fds[2] = { -1, -1 };
    if (illvm_syscall2(LINUX_SYS_pipe2, (int64_t)(uintptr_t)fds, LINUX_O_CLOEXEC) < 0) return 0;
    if (out_read_handle)  *out_read_handle  = fd_to_handle(fds[0]);
    if (out_write_handle) *out_write_handle = fd_to_handle(fds[1]);
    return 1;
}

void* illvm_pal_fs_open(const uint16_t* path, int32_t mode, int32_t access, int32_t share) {
    (void)share;
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(path, u8, ILLVM_PATH_MAX) < 0) return (void*)0;
    int32_t flags = LINUX_O_CLOEXEC;
    if ((access & 3) == 3)      flags |= LINUX_O_RDWR;
    else if (access & 2)        flags |= LINUX_O_WRONLY;
    else                        flags |= LINUX_O_RDONLY;

    /* FileMode: 1=CreateNew, 2=Create, 3=Open, 4=OpenOrCreate, 5=Truncate, 6=Append */
    if (mode == 1)      flags |= LINUX_O_CREAT | LINUX_O_EXCL;
    else if (mode == 2) flags |= LINUX_O_CREAT | LINUX_O_TRUNC;
    else if (mode == 4) flags |= LINUX_O_CREAT;
    else if (mode == 5) flags |= LINUX_O_TRUNC;
    else if (mode == 6) flags |= LINUX_O_CREAT | LINUX_O_APPEND;

    int64_t fd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)u8, flags, 0666);
    if (fd < 0) return (void*)0;
    if (mode == 6) {
        illvm_syscall3(LINUX_SYS_lseek, fd, 0, LINUX_SEEK_END);
    }
    return fd_to_handle((int32_t)fd);
}

int32_t illvm_pal_fs_read(void* handle, void* buf, int32_t count) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0) return 0;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)count);
        if (r == -LINUX_EINTR) continue;
        return r > 0 ? (int32_t)r : 0;
    }
}

int32_t illvm_pal_fs_write(void* handle, const void* buf, int32_t count) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0) return 0;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_write, fd, (int64_t)(uintptr_t)buf, (int64_t)count);
        if (r == -LINUX_EINTR) continue;
        return r < 0 ? -1 : (int32_t)r;
    }
}

int32_t illvm_pal_fs_read_at(void* handle, void* buf, int32_t count, int64_t offset) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0 || offset < 0) return count <= 0 ? 0 : -1;
    for (;;) {
        int64_t r = illvm_syscall4(LINUX_SYS_pread64, fd, (int64_t)(uintptr_t)buf, (int64_t)count, offset);
        if (r == -LINUX_EINTR) continue;
        return r < 0 ? -1 : (int32_t)r;
    }
}

int32_t illvm_pal_fs_write_at(void* handle, const void* buf, int32_t count, int64_t offset) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0 || offset < 0) return count <= 0 ? 0 : -1;
    for (;;) {
        int64_t r = illvm_syscall4(LINUX_SYS_pwrite64, fd, (int64_t)(uintptr_t)buf, (int64_t)count, offset);
        if (r == -LINUX_EINTR) continue;
        return r < 0 ? -1 : (int32_t)r;
    }
}

int64_t illvm_pal_fs_seek(void* handle, int64_t offset, int32_t origin) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0) return -1;
    int32_t whence = (origin == 1) ? LINUX_SEEK_CUR : (origin == 2 ? LINUX_SEEK_END : LINUX_SEEK_SET);
    int64_t r = illvm_syscall3(LINUX_SYS_lseek, fd, offset, whence);
    return r < 0 ? -1 : r;
}

int64_t illvm_pal_fs_length(void* handle) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0) return 0;
    struct linux_stat st;
    if (illvm_syscall2(LINUX_SYS_fstat, fd, (int64_t)(uintptr_t)&st) < 0) return 0;
    return st.st_size;
}

int32_t illvm_pal_fs_set_length(void* handle, int64_t value) {
    int32_t fd = handle_to_fd(handle);
    if (fd < 0 || value < 0) return 0;
    return illvm_syscall2(LINUX_SYS_ftruncate, fd, value) == 0 ? 1 : 0;
}

void illvm_pal_fs_flush(void* handle) {
    int32_t fd = handle_to_fd(handle);
    if (fd >= 0) illvm_syscall1(LINUX_SYS_fsync, fd);
}

void illvm_pal_fs_close(void* handle) {
    int32_t fd = handle_to_fd(handle);
    if (fd >= 0) illvm_syscall1(LINUX_SYS_close, fd);
}

/* 目录枚举（getdents64 + 通配符匹配） */
typedef struct IllvmLinuxDirEnum {
    int32_t fd;
    int32_t buf_pos;
    int32_t buf_len;
    char    pattern[256];
    uint8_t buf[4096];
} IllvmLinuxDirEnum;

static int32_t wildcard_match(const char* pat, const char* str) {
    if (!pat || !pat[0] || (pat[0] == '*' && pat[1] == '\0')) return 1;
    const char* star = (const char*)0;
    const char* ss = str;
    while (*str) {
        if (*pat == '?' || *pat == *str) { pat++; str++; }
        else if (*pat == '*') { star = pat++; ss = str; }
        else if (star) { pat = star + 1; str = ++ss; }
        else return 0;
    }
    while (*pat == '*') pat++;
    return *pat == '\0' ? 1 : 0;
}

static int32_t dir_enum_next_entry(IllvmLinuxDirEnum* e, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    for (;;) {
        if (e->buf_pos >= e->buf_len) {
            int64_t n = illvm_syscall3(LINUX_SYS_getdents64, e->fd, (int64_t)(uintptr_t)e->buf, (int64_t)sizeof(e->buf));
            if (n <= 0) return 0;
            e->buf_pos = 0;
            e->buf_len = (int32_t)n;
        }
        struct linux_dirent64* d = (struct linux_dirent64*)(e->buf + e->buf_pos);
        e->buf_pos += (int32_t)d->d_reclen;
        if (d->d_name[0] == '.' && (d->d_name[1] == '\0' || (d->d_name[1] == '.' && d->d_name[2] == '\0')))
            continue;
        if (!wildcard_match(e->pattern, d->d_name)) continue;
        if (name_buf && cap > 0) {
            int32_t wlen = illvm_linux_utf8_to_utf16(d->d_name, -1, name_buf, (int32_t)cap);
            if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
            name_buf[wlen] = 0;
        }
        if (is_dir) {
            if (d->d_type == 4 /* DT_DIR */) {
                *is_dir = 1;
            } else if (d->d_type == 0 /* DT_UNKNOWN */) {
                struct linux_stat st;
                if (illvm_syscall4(LINUX_SYS_newfstatat, e->fd, (int64_t)(uintptr_t)d->d_name, (int64_t)(uintptr_t)&st, 0) == 0)
                    *is_dir = ((st.st_mode & LINUX_S_IFMT) == LINUX_S_IFDIR) ? 1 : 0;
                else
                    *is_dir = 0;
            } else {
                *is_dir = 0;
            }
        }
        return 1;
    }
}

void* illvm_pal_dir_find_first(const uint16_t* pattern, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    char u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(pattern, u8, ILLVM_PATH_MAX) < 0) return (void*)0;

    /* 拆分为目录路径 + 文件名通配符（例如 dir="/tmp", pat="*"） */
    int32_t last_slash = -1;
    for (int32_t i = 0; u8[i]; i++) {
        if (u8[i] == '/') last_slash = i;
    }
    const char* dir_path = ".";
    const char* pat = u8;
    char dir_buf[ILLVM_PATH_MAX];
    if (last_slash >= 0) {
        if (last_slash == 0) {
            dir_buf[0] = '/'; dir_buf[1] = '\0';
        } else {
            illvm_linux_memcpy(dir_buf, u8, (size_t)last_slash);
            dir_buf[last_slash] = '\0';
        }
        dir_path = dir_buf;
        pat = u8 + last_slash + 1;
    }

    int64_t fd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)dir_path,
                                LINUX_O_RDONLY | LINUX_O_DIRECTORY | LINUX_O_CLOEXEC, 0);
    if (fd < 0) return (void*)0;

    IllvmLinuxDirEnum* e = (IllvmLinuxDirEnum*)illvm_pal_alloc_zero(sizeof(IllvmLinuxDirEnum));
    if (!e) { illvm_syscall1(LINUX_SYS_close, fd); return (void*)0; }
    e->fd = (int32_t)fd;
    size_t plen = illvm_linux_cstr_len(pat);
    if (plen >= sizeof(e->pattern)) plen = sizeof(e->pattern) - 1;
    illvm_linux_memcpy(e->pattern, pat, plen);
    e->pattern[plen] = '\0';

    if (!dir_enum_next_entry(e, name_buf, cap, is_dir)) {
        illvm_syscall1(LINUX_SYS_close, e->fd);
        illvm_pal_free(e);
        return (void*)0;
    }
    return e;
}

int32_t illvm_pal_dir_find_next(void* find_handle, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    if (!find_handle) return 0;
    return dir_enum_next_entry((IllvmLinuxDirEnum*)find_handle, name_buf, cap, is_dir);
}

void illvm_pal_dir_find_close(void* find_handle) {
    if (!find_handle) return;
    IllvmLinuxDirEnum* e = (IllvmLinuxDirEnum*)find_handle;
    if (e->fd >= 0) illvm_syscall1(LINUX_SYS_close, e->fd);
    illvm_pal_free(e);
}
