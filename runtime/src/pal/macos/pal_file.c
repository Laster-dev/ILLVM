/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 文件系统与目录枚举（零 CRT）
 */
#include "illvm/pal.h"
#include "darwin_syscall.h"

#define FILE_ATTRIBUTE_READONLY      0x00000001
#define FILE_ATTRIBUTE_HIDDEN        0x00000002
#define FILE_ATTRIBUTE_DIRECTORY     0x00000010
#define FILE_ATTRIBUTE_NORMAL        0x00000080
#define FILE_ATTRIBUTE_REPARSE_POINT 0x00000400

static int32_t utf16_path_to_utf8(const uint16_t* path, char* buf, int32_t cap) {
    if (!path || !buf || cap <= 1) return 0;
    int32_t len = darwin_utf16_to_utf8(path, -1, buf, cap);
    if (len <= 0 || len >= cap) return 0;
    /* 将 Windows 风格反斜杠规范化为 POSIX 正斜杠 */
    for (int32_t i = 0; i < len; i++) {
        if (buf[i] == '\\') buf[i] = '/';
    }
    buf[len] = '\0';
    return len;
}

static int64_t timespec_to_dotnet_ticks(const DarwinTimespec* ts) {
    if (!ts) return DARWIN_DOTNET_UNIX_EPOCH_TICKS;
    return DARWIN_DOTNET_UNIX_EPOCH_TICKS
        + ts->tv_sec * DARWIN_TICKS_PER_SECOND
        + (ts->tv_nsec / 100LL);
}

static void dotnet_ticks_to_timeval(int64_t ticks, DarwinTimeval* tv) {
    int64_t rel = ticks - DARWIN_DOTNET_UNIX_EPOCH_TICKS;
    int64_t sec = rel / DARWIN_TICKS_PER_SECOND;
    int64_t rem = rel % DARWIN_TICKS_PER_SECOND;
    if (rem < 0) {
        sec -= 1;
        rem += DARWIN_TICKS_PER_SECOND;
    }
    tv->tv_sec = sec;
    tv->tv_usec = (int32_t)(rem / 10LL);
    tv->_pad = 0;
}

static int32_t stat_to_attributes(const DarwinStat64* st, const char* path_u8) {
    int32_t attrs = 0;
    uint32_t ft = (uint32_t)st->st_mode & DARWIN_S_IFMT;
    if (ft == DARWIN_S_IFDIR) attrs |= FILE_ATTRIBUTE_DIRECTORY;
    if (ft == DARWIN_S_IFLNK) attrs |= FILE_ATTRIBUTE_REPARSE_POINT;
    if ((st->st_mode & DARWIN_S_IWUSR) == 0) attrs |= FILE_ATTRIBUTE_READONLY;
    if (path_u8) {
        const char* base = path_u8;
        for (const char* p = path_u8; *p; p++) {
            if (*p == '/') base = p + 1;
        }
        if (base[0] == '.' && base[1] != '\0' && !(base[1] == '.' && base[2] == '\0')) {
            attrs |= FILE_ATTRIBUTE_HIDDEN;
        }
    }
    if (attrs == 0) attrs = FILE_ATTRIBUTE_NORMAL;
    return attrs;
}

/* ==================== 整体读写与基本文件操作 ==================== */

int32_t illvm_pal_file_write_all(const uint16_t* path, const void* data, uint32_t length) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open,
        (int64_t)(uintptr_t)p,
        DARWIN_O_WRONLY | DARWIN_O_CREAT | DARWIN_O_TRUNC,
        0666);
    if (fd < 0) return 0;

    int32_t ok = 1;
    if (data && length > 0) {
        const uint8_t* ptr = (const uint8_t*)data;
        uint32_t off = 0;
        while (off < length) {
            int64_t w = illvm_darwin_syscall3(
                DARWIN_SYS_write, fd, (int64_t)(uintptr_t)(ptr + off), (int64_t)(length - off));
            if (w == -DARWIN_EINTR) continue;
            if (w <= 0) { ok = 0; break; }
            off += (uint32_t)w;
        }
    }
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    return ok;
}

void* illvm_pal_file_read_all(const uint16_t* path, uint32_t* out_length) {
    if (out_length) *out_length = 0;
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return (void*)0;

    int64_t fd = illvm_darwin_syscall3(DARWIN_SYS_open, (int64_t)(uintptr_t)p, DARWIN_O_RDONLY, 0);
    if (fd < 0) return (void*)0;

    DarwinStat64 st;
    darwin_memset(&st, 0, sizeof(st));
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) < 0 || st.st_size <= 0) {
        illvm_darwin_syscall1(DARWIN_SYS_close, fd);
        return (void*)0;
    }

    uint32_t size = (uint32_t)st.st_size;
    void* buf = illvm_pal_alloc(size);
    if (!buf) {
        illvm_darwin_syscall1(DARWIN_SYS_close, fd);
        return (void*)0;
    }

    uint32_t off = 0;
    while (off < size) {
        int64_t r = illvm_darwin_syscall3(
            DARWIN_SYS_read, fd, (int64_t)(uintptr_t)((uint8_t*)buf + off), (int64_t)(size - off));
        if (r == -DARWIN_EINTR) continue;
        if (r <= 0) break;
        off += (uint32_t)r;
    }
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    if (out_length) *out_length = off;
    return buf;
}

int32_t illvm_pal_file_exists(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    DarwinStat64 st;
    int64_t r = illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st);
    return (r == 0) ? 1 : 0;
}

int32_t illvm_pal_file_delete(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    return (illvm_darwin_syscall1(DARWIN_SYS_unlink, (int64_t)(uintptr_t)p) == 0) ? 1 : 0;
}

int32_t illvm_pal_file_copy(const uint16_t* src, const uint16_t* dst, int32_t overwrite) {
    char sp[DARWIN_MAXPATHLEN];
    char dp[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(src, sp, (int32_t)sizeof(sp))) return 0;
    if (!utf16_path_to_utf8(dst, dp, (int32_t)sizeof(dp))) return 0;

    int64_t sfd = illvm_darwin_syscall3(DARWIN_SYS_open, (int64_t)(uintptr_t)sp, DARWIN_O_RDONLY, 0);
    if (sfd < 0) return 0;

    int32_t flags = DARWIN_O_WRONLY | DARWIN_O_CREAT | (overwrite ? DARWIN_O_TRUNC : DARWIN_O_EXCL);
    int64_t dfd = illvm_darwin_syscall3(DARWIN_SYS_open, (int64_t)(uintptr_t)dp, flags, 0666);
    if (dfd < 0) {
        illvm_darwin_syscall1(DARWIN_SYS_close, sfd);
        return 0;
    }

    uint8_t buf[8192];
    int32_t ok = 1;
    for (;;) {
        int64_t n = illvm_darwin_syscall3(DARWIN_SYS_read, sfd, (int64_t)(uintptr_t)buf, (int64_t)sizeof(buf));
        if (n == -DARWIN_EINTR) continue;
        if (n == 0) break;
        if (n < 0) { ok = 0; break; }
        int64_t off = 0;
        while (off < n) {
            int64_t w = illvm_darwin_syscall3(
                DARWIN_SYS_write, dfd, (int64_t)(uintptr_t)(buf + off), n - off);
            if (w == -DARWIN_EINTR) continue;
            if (w <= 0) { ok = 0; break; }
            off += w;
        }
        if (!ok) break;
    }

    illvm_darwin_syscall1(DARWIN_SYS_close, dfd);
    illvm_darwin_syscall1(DARWIN_SYS_close, sfd);
    return ok;
}

int32_t illvm_pal_file_move(const uint16_t* src, const uint16_t* dst) {
    char sp[DARWIN_MAXPATHLEN];
    char dp[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(src, sp, (int32_t)sizeof(sp))) return 0;
    if (!utf16_path_to_utf8(dst, dp, (int32_t)sizeof(dp))) return 0;
    return (illvm_darwin_syscall2(
        DARWIN_SYS_rename, (int64_t)(uintptr_t)sp, (int64_t)(uintptr_t)dp) == 0) ? 1 : 0;
}

int32_t illvm_pal_dir_exists(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return 0;
    }
    return (((uint32_t)st.st_mode & DARWIN_S_IFMT) == DARWIN_S_IFDIR) ? 1 : 0;
}

int32_t illvm_pal_dir_create(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    int64_t r = illvm_darwin_syscall2(DARWIN_SYS_mkdir, (int64_t)(uintptr_t)p, 0755);
    return (r == 0 || r == -DARWIN_EEXIST) ? 1 : 0;
}

int32_t illvm_pal_dir_delete(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    return (illvm_darwin_syscall1(DARWIN_SYS_rmdir, (int64_t)(uintptr_t)p) == 0) ? 1 : 0;
}

int32_t illvm_pal_set_current_dir(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    return (illvm_darwin_syscall1(DARWIN_SYS_chdir, (int64_t)(uintptr_t)p) == 0) ? 1 : 0;
}

/* ==================== 属性、时间戳、Unix Mode ==================== */

int32_t illvm_pal_file_get_attributes(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return -1;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_lstat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return -1;
    }
    return stat_to_attributes(&st, p);
}

int32_t illvm_pal_file_set_attributes(const uint16_t* path, int32_t attrs) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return 0;
    }
    uint32_t mode = (uint32_t)st.st_mode & 07777u;
    if (attrs & FILE_ATTRIBUTE_READONLY) {
        mode &= ~0222u;
    } else {
        mode |= 0200u;
    }
    return (illvm_darwin_syscall2(DARWIN_SYS_chmod, (int64_t)(uintptr_t)p, (int64_t)mode) == 0) ? 1 : 0;
}

int32_t illvm_pal_fs_get_attributes_handle(void* handle) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0) return -1;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) != 0) return -1;
    return stat_to_attributes(&st, (const char*)0);
}

int32_t illvm_pal_fs_get_unix_mode(const uint16_t* path) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return -1;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return -1;
    }
    return (int32_t)(st.st_mode & 07777u);
}

int32_t illvm_pal_fs_set_unix_mode(const uint16_t* path, int32_t mode) {
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return -1;
    return (illvm_darwin_syscall2(
        DARWIN_SYS_chmod, (int64_t)(uintptr_t)p, (int64_t)(mode & 07777)) == 0) ? 0 : -1;
}

int32_t illvm_pal_fs_get_times(
    const uint16_t* path,
    int64_t* out_creation_ticks,
    int64_t* out_access_ticks,
    int64_t* out_write_ticks)
{
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return 0;
    }
    if (out_creation_ticks) *out_creation_ticks = timespec_to_dotnet_ticks(&st.st_birthtimespec);
    if (out_access_ticks)   *out_access_ticks   = timespec_to_dotnet_ticks(&st.st_atimespec);
    if (out_write_ticks)    *out_write_ticks    = timespec_to_dotnet_ticks(&st.st_mtimespec);
    return 1;
}

int32_t illvm_pal_fs_set_times(
    const uint16_t* path,
    int64_t creation_ticks,
    int64_t access_ticks,
    int64_t write_ticks)
{
    (void)creation_ticks;
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&st) != 0) {
        return 0;
    }
    DarwinTimeval tv[2];
    if (access_ticks > 0) {
        dotnet_ticks_to_timeval(access_ticks, &tv[0]);
    } else {
        tv[0].tv_sec = st.st_atimespec.tv_sec;
        tv[0].tv_usec = (int32_t)(st.st_atimespec.tv_nsec / 1000LL);
        tv[0]._pad = 0;
    }
    if (write_ticks > 0) {
        dotnet_ticks_to_timeval(write_ticks, &tv[1]);
    } else {
        tv[1].tv_sec = st.st_mtimespec.tv_sec;
        tv[1].tv_usec = (int32_t)(st.st_mtimespec.tv_nsec / 1000LL);
        tv[1]._pad = 0;
    }
    return (illvm_darwin_syscall2(
        DARWIN_SYS_utimes, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)tv) == 0) ? 1 : 0;
}

int32_t illvm_pal_fs_get_times_handle(
    void* handle,
    int64_t* out_creation_ticks,
    int64_t* out_access_ticks,
    int64_t* out_write_ticks)
{
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) != 0) return 0;
    if (out_creation_ticks) *out_creation_ticks = timespec_to_dotnet_ticks(&st.st_birthtimespec);
    if (out_access_ticks)   *out_access_ticks   = timespec_to_dotnet_ticks(&st.st_atimespec);
    if (out_write_ticks)    *out_write_ticks    = timespec_to_dotnet_ticks(&st.st_mtimespec);
    return 1;
}

int32_t illvm_pal_fs_set_times_handle(
    void* handle,
    int64_t creation_ticks,
    int64_t access_ticks,
    int64_t write_ticks)
{
    (void)creation_ticks;
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0) return 0;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) != 0) return 0;
    DarwinTimeval tv[2];
    if (access_ticks > 0) {
        dotnet_ticks_to_timeval(access_ticks, &tv[0]);
    } else {
        tv[0].tv_sec = st.st_atimespec.tv_sec;
        tv[0].tv_usec = (int32_t)(st.st_atimespec.tv_nsec / 1000LL);
        tv[0]._pad = 0;
    }
    if (write_ticks > 0) {
        dotnet_ticks_to_timeval(write_ticks, &tv[1]);
    } else {
        tv[1].tv_sec = st.st_mtimespec.tv_sec;
        tv[1].tv_usec = (int32_t)(st.st_mtimespec.tv_nsec / 1000LL);
        tv[1]._pad = 0;
    }
    return (illvm_darwin_syscall2(DARWIN_SYS_futimes, fd, (int64_t)(uintptr_t)tv) == 0) ? 1 : 0;
}

/* ==================== 符号链接与匿名管道 ==================== */

int32_t illvm_pal_fs_create_symlink(const uint16_t* link_path, const uint16_t* target_path, int32_t is_dir) {
    (void)is_dir;
    char lp[DARWIN_MAXPATHLEN];
    char tp[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(link_path, lp, (int32_t)sizeof(lp))) return 0;
    if (!utf16_path_to_utf8(target_path, tp, (int32_t)sizeof(tp))) return 0;
    return (illvm_darwin_syscall2(
        DARWIN_SYS_symlink, (int64_t)(uintptr_t)tp, (int64_t)(uintptr_t)lp) == 0) ? 1 : 0;
}

int32_t illvm_pal_fs_read_symlink(const uint16_t* path, uint16_t** out_target, uint32_t* out_len) {
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;

    char buf[DARWIN_MAXPATHLEN];
    int64_t n = illvm_darwin_syscall3(
        DARWIN_SYS_readlink, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)buf, (int64_t)(sizeof(buf) - 1));
    if (n < 0) return 0;
    buf[n] = '\0';

    int32_t wlen = darwin_utf8_to_utf16(buf, (int32_t)n, (uint16_t*)0, 0);
    uint16_t* out = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
    if (!out) return 0;
    darwin_utf8_to_utf16(buf, (int32_t)n, out, wlen + 1);
    out[wlen] = 0;
    if (out_target) *out_target = out;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

int32_t illvm_pal_fs_resolve_final_target(
    const uint16_t* path, uint16_t** out_target, uint32_t* out_len, int32_t* out_is_dir)
{
    if (out_target) *out_target = (uint16_t*)0;
    if (out_len) *out_len = 0;
    if (out_is_dir) *out_is_dir = 0;

    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return 0;

    int64_t fd = illvm_darwin_syscall3(DARWIN_SYS_open, (int64_t)(uintptr_t)p, DARWIN_O_RDONLY, 0);
    if (fd < 0) return 0;

    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) == 0) {
        if (out_is_dir) {
            *out_is_dir = (((uint32_t)st.st_mode & DARWIN_S_IFMT) == DARWIN_S_IFDIR) ? 1 : 0;
        }
    }

    char resolved[DARWIN_MAXPATHLEN];
    darwin_memset(resolved, 0, sizeof(resolved));
    int64_t r = illvm_darwin_syscall3(
        DARWIN_SYS_fcntl, fd, DARWIN_F_GETPATH, (int64_t)(uintptr_t)resolved);
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    if (r < 0) return 0;

    int32_t slen = (int32_t)darwin_strlen(resolved);
    int32_t wlen = darwin_utf8_to_utf16(resolved, slen, (uint16_t*)0, 0);
    uint16_t* out = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
    if (!out) return 0;
    darwin_utf8_to_utf16(resolved, slen, out, wlen + 1);
    out[wlen] = 0;
    if (out_target) *out_target = out;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

int32_t illvm_pal_fs_create_anonymous_pipe(
    void** out_read_handle, void** out_write_handle, int32_t async_read, int32_t async_write)
{
    int32_t fds[2] = { -1, -1 };
    if (illvm_darwin_pipe(fds) < 0) return 0;
    if (async_read) {
        int64_t fl = illvm_darwin_syscall2(DARWIN_SYS_fcntl, fds[0], DARWIN_F_GETFL);
        if (fl >= 0) illvm_darwin_syscall3(DARWIN_SYS_fcntl, fds[0], DARWIN_F_SETFL, fl | DARWIN_O_NONBLOCK);
    }
    if (async_write) {
        int64_t fl = illvm_darwin_syscall2(DARWIN_SYS_fcntl, fds[1], DARWIN_F_GETFL);
        if (fl >= 0) illvm_darwin_syscall3(DARWIN_SYS_fcntl, fds[1], DARWIN_F_SETFL, fl | DARWIN_O_NONBLOCK);
    }
    if (out_read_handle)  *out_read_handle  = darwin_fd_to_handle(fds[0]);
    if (out_write_handle) *out_write_handle = darwin_fd_to_handle(fds[1]);
    return 1;
}

/* ==================== 流式文件句柄（FileStream） ==================== */

void* illvm_pal_fs_open(const uint16_t* path, int32_t mode, int32_t access, int32_t share) {
    (void)share;
    char p[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(path, p, (int32_t)sizeof(p))) return (void*)0;

    int32_t flags = 0;
    if ((access & 3) == 3)      flags = DARWIN_O_RDWR;
    else if (access & 2)        flags = DARWIN_O_WRONLY;
    else                        flags = DARWIN_O_RDONLY;

    /* FileMode: 1=CreateNew, 2=Create, 3=Open, 4=OpenOrCreate, 5=Truncate, 6=Append */
    switch (mode) {
        case 1: flags |= DARWIN_O_CREAT | DARWIN_O_EXCL; break;
        case 2: flags |= DARWIN_O_CREAT | DARWIN_O_TRUNC; break;
        case 3: break;
        case 4: flags |= DARWIN_O_CREAT; break;
        case 5: flags |= DARWIN_O_TRUNC; break;
        case 6: flags |= DARWIN_O_CREAT | DARWIN_O_APPEND; break;
        default: break;
    }

    int64_t fd = illvm_darwin_syscall3(DARWIN_SYS_open, (int64_t)(uintptr_t)p, flags, 0666);
    if (fd < 0) return (void*)0;
    return darwin_fd_to_handle((int32_t)fd);
}

int32_t illvm_pal_fs_read(void* handle, void* buf, int32_t count) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0) return 0;
    for (;;) {
        int64_t r = illvm_darwin_syscall3(DARWIN_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)count);
        if (r == -DARWIN_EINTR) continue;
        return (r < 0) ? -1 : (int32_t)r;
    }
}

int32_t illvm_pal_fs_write(void* handle, const void* buf, int32_t count) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0) return 0;
    for (;;) {
        int64_t w = illvm_darwin_syscall3(DARWIN_SYS_write, fd, (int64_t)(uintptr_t)buf, (int64_t)count);
        if (w == -DARWIN_EINTR) continue;
        return (w < 0) ? -1 : (int32_t)w;
    }
}

int32_t illvm_pal_fs_read_at(void* handle, void* buf, int32_t count, int64_t offset) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0 || offset < 0) return 0;
    for (;;) {
        int64_t r = illvm_darwin_syscall4(
            DARWIN_SYS_pread, fd, (int64_t)(uintptr_t)buf, (int64_t)count, offset);
        if (r == -DARWIN_EINTR) continue;
        return (r < 0) ? -1 : (int32_t)r;
    }
}

int32_t illvm_pal_fs_write_at(void* handle, const void* buf, int32_t count, int64_t offset) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0 || !buf || count <= 0 || offset < 0) return 0;
    for (;;) {
        int64_t w = illvm_darwin_syscall4(
            DARWIN_SYS_pwrite, fd, (int64_t)(uintptr_t)buf, (int64_t)count, offset);
        if (w == -DARWIN_EINTR) continue;
        return (w < 0) ? -1 : (int32_t)w;
    }
}

int64_t illvm_pal_fs_seek(void* handle, int64_t offset, int32_t origin) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0) return -1;
    int32_t whence = DARWIN_SEEK_SET;
    if (origin == 1) whence = DARWIN_SEEK_CUR;
    else if (origin == 2) whence = DARWIN_SEEK_END;
    int64_t pos = illvm_darwin_syscall3(DARWIN_SYS_lseek, fd, offset, whence);
    return (pos < 0) ? -1 : pos;
}

int64_t illvm_pal_fs_length(void* handle) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0) return -1;
    DarwinStat64 st;
    if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st) != 0) return -1;
    return st.st_size;
}

int32_t illvm_pal_fs_set_length(void* handle, int64_t value) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd < 0 || value < 0) return 0;
    return (illvm_darwin_syscall2(DARWIN_SYS_ftruncate, fd, value) == 0) ? 1 : 0;
}

void illvm_pal_fs_flush(void* handle) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd >= 0) illvm_darwin_syscall1(DARWIN_SYS_fsync, fd);
}

void illvm_pal_fs_close(void* handle) {
    int32_t fd = darwin_handle_to_fd(handle);
    if (fd >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, fd);
}

/* ==================== 目录枚举（getdirentries64） ==================== */

typedef struct DarwinDirFind {
    int32_t  fd;
    int64_t  position;
    int32_t  buf_pos;
    int32_t  buf_len;
    char     dir_path[DARWIN_MAXPATHLEN];
    char     wildcard[256];
    uint8_t  buf[8192];
} DarwinDirFind;

static int32_t wildcard_match(const char* pat, const char* str) {
    if (!pat || pat[0] == '\0' || (pat[0] == '*' && pat[1] == '\0')) return 1;
    while (*pat) {
        if (*pat == '*') {
            while (*pat == '*') pat++;
            if (*pat == '\0') return 1;
            while (*str) {
                if (wildcard_match(pat, str)) return 1;
                str++;
            }
            return 0;
        } else if (*pat == '?') {
            if (*str == '\0') return 0;
            pat++;
            str++;
        } else {
            if (*pat != *str) return 0;
            pat++;
            str++;
        }
    }
    return (*str == '\0') ? 1 : 0;
}

static int32_t dir_find_read_next(DarwinDirFind* f, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    for (;;) {
        if (f->buf_pos >= f->buf_len) {
            int64_t n = illvm_darwin_syscall4(
                DARWIN_SYS_getdirentries64,
                f->fd,
                (int64_t)(uintptr_t)f->buf,
                (int64_t)sizeof(f->buf),
                (int64_t)(uintptr_t)&f->position);
            if (n <= 0) return 0;
            f->buf_pos = 0;
            f->buf_len = (int32_t)n;
        }

        DarwinDirent* ent = (DarwinDirent*)(f->buf + f->buf_pos);
        if (ent->d_reclen == 0) return 0;
        f->buf_pos += ent->d_reclen;

        if (ent->d_ino == 0) continue;
        const char* name = ent->d_name;
        if (name[0] == '.' && (name[1] == '\0' || (name[1] == '.' && name[2] == '\0'))) {
            continue;
        }
        if (!wildcard_match(f->wildcard, name)) continue;

        int32_t dir_flag = (ent->d_type == DARWIN_DT_DIR) ? 1 : 0;
        if (ent->d_type == 0) {
            /* DT_UNKNOWN: 回退 stat64 */
            char full[DARWIN_MAXPATHLEN];
            size_t dlen = darwin_strlen(f->dir_path);
            size_t nlen = ent->d_namlen;
            if (dlen + 1 + nlen < sizeof(full)) {
                darwin_memcpy(full, f->dir_path, dlen);
                full[dlen] = '/';
                darwin_memcpy(full + dlen + 1, name, nlen);
                full[dlen + 1 + nlen] = '\0';
                DarwinStat64 st;
                if (illvm_darwin_syscall2(DARWIN_SYS_stat64, (int64_t)(uintptr_t)full, (int64_t)(uintptr_t)&st) == 0) {
                    dir_flag = (((uint32_t)st.st_mode & DARWIN_S_IFMT) == DARWIN_S_IFDIR) ? 1 : 0;
                }
            }
        }

        if (name_buf && cap > 0) {
            int32_t wlen = darwin_utf8_to_utf16(name, (int32_t)ent->d_namlen, name_buf, (int32_t)cap);
            if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
            name_buf[wlen] = 0;
        }
        if (is_dir) *is_dir = dir_flag;
        return 1;
    }
}

void* illvm_pal_dir_find_first(const uint16_t* pattern, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    char pat_u8[DARWIN_MAXPATHLEN];
    if (!utf16_path_to_utf8(pattern, pat_u8, (int32_t)sizeof(pat_u8))) return (void*)0;

    /* 分离目录路径与通配符（支持 "/dir/ *" 和 "/dir"） */
    int32_t last_slash = -1;
    for (int32_t i = 0; pat_u8[i]; i++) {
        if (pat_u8[i] == '/') last_slash = i;
    }

    DarwinDirFind* f = (DarwinDirFind*)illvm_pal_alloc_zero(sizeof(DarwinDirFind));
    if (!f) return (void*)0;

    if (last_slash >= 0) {
        if (last_slash == 0) {
            f->dir_path[0] = '/';
            f->dir_path[1] = '\0';
        } else {
            darwin_memcpy(f->dir_path, pat_u8, (size_t)last_slash);
            f->dir_path[last_slash] = '\0';
        }
        const char* wc = pat_u8 + last_slash + 1;
        size_t wclen = darwin_strlen(wc);
        if (wclen >= sizeof(f->wildcard)) wclen = sizeof(f->wildcard) - 1;
        darwin_memcpy(f->wildcard, wc, wclen);
        f->wildcard[wclen] = '\0';
    } else {
        f->dir_path[0] = '.';
        f->dir_path[1] = '\0';
        size_t wclen = darwin_strlen(pat_u8);
        if (wclen >= sizeof(f->wildcard)) wclen = sizeof(f->wildcard) - 1;
        darwin_memcpy(f->wildcard, pat_u8, wclen);
        f->wildcard[wclen] = '\0';
    }

    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)f->dir_path, DARWIN_O_RDONLY | DARWIN_O_DIRECTORY, 0);
    if (fd < 0) {
        illvm_pal_free(f);
        return (void*)0;
    }
    f->fd = (int32_t)fd;

    if (!dir_find_read_next(f, name_buf, cap, is_dir)) {
        illvm_darwin_syscall1(DARWIN_SYS_close, f->fd);
        illvm_pal_free(f);
        return (void*)0;
    }
    return f;
}

int32_t illvm_pal_dir_find_next(void* find_handle, uint16_t* name_buf, uint32_t cap, int32_t* is_dir) {
    if (!find_handle) return 0;
    return dir_find_read_next((DarwinDirFind*)find_handle, name_buf, cap, is_dir);
}

void illvm_pal_dir_find_close(void* find_handle) {
    if (!find_handle) return;
    DarwinDirFind* f = (DarwinDirFind*)find_handle;
    if (f->fd >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, f->fd);
    illvm_pal_free(f);
}
