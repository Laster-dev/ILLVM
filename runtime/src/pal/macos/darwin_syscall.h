/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 原生 XNU BSD 系统调用与公共工具
 * 约束：绝对零 CRT，仅使用 freestanding 编译器头文件，不依赖 libSystem / libc。
 */
#ifndef ILLVM_PAL_MACOS_DARWIN_SYSCALL_H
#define ILLVM_PAL_MACOS_DARWIN_SYSCALL_H

#include <stdint.h>
#include <stddef.h>

/* ==================== XNU BSD 系统调用号（arm64-apple-darwin） ==================== */
#define DARWIN_SYS_exit                1
#define DARWIN_SYS_fork                2
#define DARWIN_SYS_read                3
#define DARWIN_SYS_write               4
#define DARWIN_SYS_open                5
#define DARWIN_SYS_close               6
#define DARWIN_SYS_wait4               7
#define DARWIN_SYS_unlink              10
#define DARWIN_SYS_chdir               12
#define DARWIN_SYS_chmod               15
#define DARWIN_SYS_getpid              20
#define DARWIN_SYS_recvfrom            29
#define DARWIN_SYS_accept              30
#define DARWIN_SYS_kill                37
#define DARWIN_SYS_pipe                42
#define DARWIN_SYS_ioctl               54
#define DARWIN_SYS_symlink             57
#define DARWIN_SYS_readlink            58
#define DARWIN_SYS_execve              59
#define DARWIN_SYS_msync               65
#define DARWIN_SYS_munmap              73
#define DARWIN_SYS_dup2                90
#define DARWIN_SYS_fcntl               92
#define DARWIN_SYS_fsync               95
#define DARWIN_SYS_socket              97
#define DARWIN_SYS_connect             98
#define DARWIN_SYS_bind                104
#define DARWIN_SYS_setsockopt          105
#define DARWIN_SYS_listen              106
#define DARWIN_SYS_gettimeofday        116
#define DARWIN_SYS_getsockopt          118
#define DARWIN_SYS_rename              128
#define DARWIN_SYS_sendto              133
#define DARWIN_SYS_shutdown            134
#define DARWIN_SYS_mkdir               136
#define DARWIN_SYS_rmdir               137
#define DARWIN_SYS_utimes              138
#define DARWIN_SYS_futimes             139
#define DARWIN_SYS_pread               153
#define DARWIN_SYS_pwrite              154
#define DARWIN_SYS_mmap                197
#define DARWIN_SYS_lseek               199
#define DARWIN_SYS_ftruncate           201
#define DARWIN_SYS_sysctl              202
#define DARWIN_SYS_poll                230
#define DARWIN_SYS_stat64              338
#define DARWIN_SYS_fstat64             339
#define DARWIN_SYS_lstat64             340
#define DARWIN_SYS_getdirentries64     344
#define DARWIN_SYS_statfs64            345
#define DARWIN_SYS_bsdthread_create    360
#define DARWIN_SYS_bsdthread_terminate 361
#define DARWIN_SYS_kqueue              362
#define DARWIN_SYS_kevent              363
#define DARWIN_SYS_bsdthread_register  366
#define DARWIN_SYS_thread_selfid       372
#define DARWIN_SYS_getentropy          500
#define DARWIN_SYS_ulock_wait          515
#define DARWIN_SYS_ulock_wake          516

/* ==================== 常见 Darwin errno ==================== */
#define DARWIN_EPERM        1
#define DARWIN_ENOENT       2
#define DARWIN_EINTR        4
#define DARWIN_EIO          5
#define DARWIN_EBADF        9
#define DARWIN_EAGAIN       35
#define DARWIN_EWOULDBLOCK  35
#define DARWIN_EINPROGRESS  36
#define DARWIN_EEXIST       17
#define DARWIN_EINVAL       22
#define DARWIN_ETIMEDOUT    60
#define DARWIN_ECONNREFUSED 61

/* ==================== open / fcntl / lseek / mmap / ioctl 常量 ==================== */
#define DARWIN_O_RDONLY     0x0000
#define DARWIN_O_WRONLY     0x0001
#define DARWIN_O_RDWR       0x0002
#define DARWIN_O_NONBLOCK   0x0004
#define DARWIN_O_APPEND     0x0008
#define DARWIN_O_CREAT      0x0200
#define DARWIN_O_TRUNC      0x0400
#define DARWIN_O_EXCL       0x0800
#define DARWIN_O_EVTONLY    0x00008000
#define DARWIN_O_DIRECTORY  0x00100000
#define DARWIN_O_CLOEXEC    0x01000000

#define DARWIN_SEEK_SET     0
#define DARWIN_SEEK_CUR     1
#define DARWIN_SEEK_END     2

#define DARWIN_F_GETFL      3
#define DARWIN_F_SETFL      4
#define DARWIN_F_GETPATH    50

#define DARWIN_PROT_NONE    0x00
#define DARWIN_PROT_READ    0x01
#define DARWIN_PROT_WRITE   0x02
#define DARWIN_PROT_EXEC    0x04

#define DARWIN_MAP_SHARED   0x0001
#define DARWIN_MAP_PRIVATE  0x0002
#define DARWIN_MAP_ANON     0x1000
#define DARWIN_MS_SYNC      0x0010

#define DARWIN_TIOCGWINSZ   0x40087468UL
#define DARWIN_FIONREAD     0x4004667FUL

#define DARWIN_WNOHANG      1
#define DARWIN_SIGKILL      9
#define DARWIN_SIGTERM      15

/* ==================== sysctl MIB 常量 ==================== */
#define DARWIN_CTL_KERN        1
#define DARWIN_KERN_HOSTNAME   10
#define DARWIN_KERN_PROCARGS2  49
#define DARWIN_CTL_HW          6
#define DARWIN_HW_NCPU         3
#define DARWIN_HW_MEMSIZE      24

/* ==================== stat64 / dirent / statfs64 ==================== */
#define DARWIN_S_IFMT    0170000u
#define DARWIN_S_IFDIR   0040000u
#define DARWIN_S_IFREG   0100000u
#define DARWIN_S_IFLNK   0120000u
#define DARWIN_S_IWUSR   0000200u

#define DARWIN_DT_DIR    4
#define DARWIN_DT_REG    8
#define DARWIN_DT_LNK    10

#define DARWIN_MAXPATHLEN 1024

typedef struct DarwinTimeval {
    int64_t tv_sec;
    int32_t tv_usec;
    int32_t _pad;
} DarwinTimeval;

typedef struct DarwinTimespec {
    int64_t tv_sec;
    int64_t tv_nsec;
} DarwinTimespec;

/* Darwin arm64 struct stat64 (exact 144 bytes) */
typedef struct DarwinStat64 {
    int32_t        st_dev;
    uint16_t       st_mode;
    uint16_t       st_nlink;
    uint64_t       st_ino;
    uint32_t       st_uid;
    uint32_t       st_gid;
    int32_t        st_rdev;
    int32_t        _pad0;
    DarwinTimespec st_atimespec;
    DarwinTimespec st_mtimespec;
    DarwinTimespec st_ctimespec;
    DarwinTimespec st_birthtimespec;
    int64_t        st_size;
    int64_t        st_blocks;
    int32_t        st_blksize;
    uint32_t       st_flags;
    uint32_t       st_gen;
    int32_t        st_lspare;
    int64_t        st_qspare[2];
} DarwinStat64;

typedef struct DarwinDirent {
    uint64_t d_ino;
    uint64_t d_seekoff;
    uint16_t d_reclen;
    uint16_t d_namlen;
    uint8_t  d_type;
    char     d_name[1];
} DarwinDirent;

typedef struct DarwinStatfs64 {
    uint32_t f_bsize;
    int32_t  f_iosize;
    uint64_t f_blocks;
    uint64_t f_bfree;
    uint64_t f_bavail;
    uint64_t f_files;
    uint64_t f_ffree;
    int32_t  f_fsid[2];
    uint32_t f_owner;
    uint32_t f_type;
    uint32_t f_flags;
    uint32_t f_fssubtype;
    char     f_fstypename[16];
    char     f_mntonname[1024];
    char     f_mntfromname[1024];
    uint32_t f_flags_ext;
    uint32_t f_reserved[7];
} DarwinStatfs64;

typedef struct DarwinWinsize {
    uint16_t ws_row;
    uint16_t ws_col;
    uint16_t ws_xpixel;
    uint16_t ws_ypixel;
} DarwinWinsize;

/* ==================== kqueue / kevent ==================== */
#define DARWIN_EVFILT_READ    (-1)
#define DARWIN_EVFILT_WRITE   (-2)
#define DARWIN_EVFILT_VNODE   (-4)
#define DARWIN_EVFILT_USER    (-10)

#define DARWIN_EV_ADD         0x0001u
#define DARWIN_EV_DELETE      0x0002u
#define DARWIN_EV_ENABLE      0x0004u
#define DARWIN_EV_DISABLE     0x0008u
#define DARWIN_EV_ONESHOT     0x0010u
#define DARWIN_EV_CLEAR       0x0020u
#define DARWIN_EV_ERROR       0x4000u
#define DARWIN_EV_EOF         0x8000u

#define DARWIN_NOTE_DELETE    0x00000001u
#define DARWIN_NOTE_WRITE     0x00000002u
#define DARWIN_NOTE_EXTEND    0x00000004u
#define DARWIN_NOTE_ATTRIB    0x00000008u
#define DARWIN_NOTE_LINK      0x00000010u
#define DARWIN_NOTE_RENAME    0x00000020u
#define DARWIN_NOTE_REVOKE    0x00000040u
#define DARWIN_NOTE_TRIGGER   0x01000000u

typedef struct DarwinKevent {
    uint64_t ident;
    int16_t  filter;
    uint16_t flags;
    uint32_t fflags;
    int64_t  data;
    void*    udata;
} DarwinKevent;

/* ==================== Socket / Poll ==================== */
#define DARWIN_AF_INET        2
#define DARWIN_SOCK_STREAM    1
#define DARWIN_SOCK_DGRAM     2
#define DARWIN_IPPROTO_TCP    6
#define DARWIN_IPPROTO_UDP    17
#define DARWIN_SOL_SOCKET     0xFFFF
#define DARWIN_SO_REUSEADDR   0x0004
#define DARWIN_SO_ERROR       0x1007
#define DARWIN_SO_NOSIGPIPE   0x1022

#define DARWIN_POLLIN         0x0001
#define DARWIN_POLLPRI        0x0002
#define DARWIN_POLLOUT        0x0004
#define DARWIN_POLLERR        0x0008
#define DARWIN_POLLHUP        0x0010
#define DARWIN_POLLNVAL       0x0020

typedef struct DarwinSockAddrIn {
    uint8_t  sin_len;      /* Darwin 要求必须设为 sizeof(DarwinSockAddrIn) = 16 */
    uint8_t  sin_family;
    uint16_t sin_port;
    uint32_t sin_addr;
    uint8_t  sin_zero[8];
} DarwinSockAddrIn;

typedef struct DarwinPollfd {
    int32_t fd;
    int16_t events;
    int16_t revents;
} DarwinPollfd;

/* ==================== ulock / bsdthread ==================== */
#define DARWIN_UL_COMPARE_AND_WAIT 1u
#define DARWIN_ULF_WAKE_ALL        0x00000100u
#define DARWIN_ULF_NO_ERRNO        0x01000000u
#define DARWIN_PTHREAD_START_CUSTOM 0x01000000u

/* ==================== .NET DateTime 纪元常量 ==================== */
/* Unix 1970-01-01 对应 .NET 0001-01-01 的 ticks 偏移（100ns 单位） */
#define DARWIN_DOTNET_UNIX_EPOCH_TICKS 621355968000000000LL
#define DARWIN_TICKS_PER_SECOND        10000000LL

/* ==================== arm64-apple-darwin 内联汇编系统调用 ==================== */

static inline int64_t illvm_darwin_syscall0(int64_t num) {
    register int64_t x0 __asm__("x0") = 0;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall1(int64_t num, int64_t a0) {
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall2(int64_t num, int64_t a0, int64_t a1) {
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x1 __asm__("x1") = a1;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x1), "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall3(int64_t num, int64_t a0, int64_t a1, int64_t a2) {
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x1 __asm__("x1") = a1;
    register int64_t x2 __asm__("x2") = a2;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x1), "r"(x2), "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall4(
    int64_t num, int64_t a0, int64_t a1, int64_t a2, int64_t a3)
{
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x1 __asm__("x1") = a1;
    register int64_t x2 __asm__("x2") = a2;
    register int64_t x3 __asm__("x3") = a3;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x1), "r"(x2), "r"(x3), "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall5(
    int64_t num, int64_t a0, int64_t a1, int64_t a2, int64_t a3, int64_t a4)
{
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x1 __asm__("x1") = a1;
    register int64_t x2 __asm__("x2") = a2;
    register int64_t x3 __asm__("x3") = a3;
    register int64_t x4 __asm__("x4") = a4;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x1), "r"(x2), "r"(x3), "r"(x4), "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

static inline int64_t illvm_darwin_syscall6(
    int64_t num, int64_t a0, int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5)
{
    register int64_t x0 __asm__("x0") = a0;
    register int64_t x1 __asm__("x1") = a1;
    register int64_t x2 __asm__("x2") = a2;
    register int64_t x3 __asm__("x3") = a3;
    register int64_t x4 __asm__("x4") = a4;
    register int64_t x5 __asm__("x5") = a5;
    register int64_t x16 __asm__("x16") = num;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %1, cs\n\t"
        : "+r"(x0), "=r"(err)
        : "r"(x1), "r"(x2), "r"(x3), "r"(x4), "r"(x5), "r"(x16)
        : "memory", "cc"
    );
    return err ? -x0 : x0;
}

/* Darwin pipe(42) 在 x0 返回 read_fd，在 x1 返回 write_fd */
static inline int64_t illvm_darwin_pipe(int32_t out_fds[2]) {
    register int64_t x0 __asm__("x0") = 0;
    register int64_t x1 __asm__("x1") = 0;
    register int64_t x16 __asm__("x16") = DARWIN_SYS_pipe;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %2, cs\n\t"
        : "+r"(x0), "+r"(x1), "=r"(err)
        : "r"(x16)
        : "memory", "cc"
    );
    if (err) return -x0;
    out_fds[0] = (int32_t)x0;
    out_fds[1] = (int32_t)x1;
    return 0;
}

/* Darwin fork(2) 在子进程中返回 x1 != 0（此时 pid 应返回 0） */
static inline int64_t illvm_darwin_fork(void) {
    register int64_t x0 __asm__("x0") = 0;
    register int64_t x1 __asm__("x1") = 0;
    register int64_t x16 __asm__("x16") = DARWIN_SYS_fork;
    int64_t err = 0;
    __asm__ volatile(
        "svc #0x80\n\t"
        "cset %2, cs\n\t"
        : "+r"(x0), "+r"(x1), "=r"(err)
        : "r"(x16)
        : "memory", "cc"
    );
    if (err) return -x0;
    return x1 ? 0 : x0;
}

/* ==================== 零 CRT 内存与字符串辅助函数 ==================== */

static inline void darwin_memset(void* dst, uint8_t val, size_t n) {
    uint8_t* p = (uint8_t*)dst;
    for (size_t i = 0; i < n; i++) p[i] = val;
}

static inline void darwin_memcpy(void* dst, const void* src, size_t n) {
    uint8_t* d = (uint8_t*)dst;
    const uint8_t* s = (const uint8_t*)src;
    for (size_t i = 0; i < n; i++) d[i] = s[i];
}

static inline size_t darwin_strlen(const char* s) {
    if (!s) return 0;
    size_t n = 0;
    while (s[n]) n++;
    return n;
}

static inline size_t darwin_utf16_len(const uint16_t* s) {
    if (!s) return 0;
    size_t n = 0;
    while (s[n]) n++;
    return n;
}

static inline int32_t darwin_strcmp(const char* a, const char* b) {
    if (!a && !b) return 0;
    if (!a) return -1;
    if (!b) return 1;
    while (*a && *a == *b) { a++; b++; }
    return (int32_t)(uint8_t)*a - (int32_t)(uint8_t)*b;
}

/* UTF-16LE -> UTF-8 转换（返回写入字节数，不含末尾 '\0'；若 dst==NULL 则仅计算所需字节数） */
static inline int32_t darwin_utf16_to_utf8(
    const uint16_t* src, int32_t src_len, char* dst, int32_t dst_cap)
{
    if (!src) return 0;
    if (src_len < 0) src_len = (int32_t)darwin_utf16_len(src);
    int32_t out = 0;
    for (int32_t i = 0; i < src_len; i++) {
        uint32_t cp = src[i];
        if (cp >= 0xD800u && cp <= 0xDBFFu && i + 1 < src_len) {
            uint32_t lo = src[i + 1];
            if (lo >= 0xDC00u && lo <= 0xDFFFu) {
                cp = 0x10000u + (((cp - 0xD800u) << 10) | (lo - 0xDC00u));
                i++;
            }
        }
        if (cp < 0x80u) {
            if (dst && out < dst_cap) dst[out] = (char)cp;
            out += 1;
        } else if (cp < 0x800u) {
            if (dst && out + 1 < dst_cap) {
                dst[out]     = (char)(0xC0u | (cp >> 6));
                dst[out + 1] = (char)(0x80u | (cp & 0x3Fu));
            }
            out += 2;
        } else if (cp < 0x10000u) {
            if (dst && out + 2 < dst_cap) {
                dst[out]     = (char)(0xE0u | (cp >> 12));
                dst[out + 1] = (char)(0x80u | ((cp >> 6) & 0x3Fu));
                dst[out + 2] = (char)(0x80u | (cp & 0x3Fu));
            }
            out += 3;
        } else {
            if (dst && out + 3 < dst_cap) {
                dst[out]     = (char)(0xF0u | (cp >> 18));
                dst[out + 1] = (char)(0x80u | ((cp >> 12) & 0x3Fu));
                dst[out + 2] = (char)(0x80u | ((cp >> 6) & 0x3Fu));
                dst[out + 3] = (char)(0x80u | (cp & 0x3Fu));
            }
            out += 4;
        }
    }
    if (dst && dst_cap > 0) {
        int32_t term = (out < dst_cap) ? out : (dst_cap - 1);
        dst[term] = '\0';
    }
    return out;
}

/* UTF-8 -> UTF-16LE 转换（返回写入的 uint16_t 数量，不含末尾 0；若 dst==NULL 则仅计算长度） */
static inline int32_t darwin_utf8_to_utf16(
    const char* src, int32_t src_len, uint16_t* dst, int32_t dst_cap)
{
    if (!src) return 0;
    if (src_len < 0) src_len = (int32_t)darwin_strlen(src);
    int32_t out = 0;
    int32_t i = 0;
    while (i < src_len) {
        uint8_t c = (uint8_t)src[i];
        uint32_t cp;
        if (c < 0x80u) {
            cp = c;
            i += 1;
        } else if ((c & 0xE0u) == 0xC0u && i + 1 < src_len) {
            cp = ((uint32_t)(c & 0x1Fu) << 6) | ((uint32_t)src[i + 1] & 0x3Fu);
            i += 2;
        } else if ((c & 0xF0u) == 0xE0u && i + 2 < src_len) {
            cp = ((uint32_t)(c & 0x0Fu) << 12) |
                 (((uint32_t)src[i + 1] & 0x3Fu) << 6) |
                 ((uint32_t)src[i + 2] & 0x3Fu);
            i += 3;
        } else if ((c & 0xF8u) == 0xF0u && i + 3 < src_len) {
            cp = ((uint32_t)(c & 0x07u) << 18) |
                 (((uint32_t)src[i + 1] & 0x3Fu) << 12) |
                 (((uint32_t)src[i + 2] & 0x3Fu) << 6) |
                 ((uint32_t)src[i + 3] & 0x3Fu);
            i += 4;
        } else {
            cp = 0xFFFDu;
            i += 1;
        }
        if (cp <= 0xFFFFu) {
            if (dst && out < dst_cap) dst[out] = (uint16_t)cp;
            out += 1;
        } else {
            cp -= 0x10000u;
            if (dst && out + 1 < dst_cap) {
                dst[out]     = (uint16_t)(0xD800u + (cp >> 10));
                dst[out + 1] = (uint16_t)(0xDC00u + (cp & 0x3FFu));
            }
            out += 2;
        }
    }
    if (dst && dst_cap > 0) {
        int32_t term = (out < dst_cap) ? out : (dst_cap - 1);
        dst[term] = 0;
    }
    return out;
}

static inline uint16_t darwin_htons(uint16_t v) {
    return (uint16_t)((v >> 8) | (v << 8));
}

static inline uint16_t darwin_ntohs(uint16_t v) {
    return darwin_htons(v);
}

/* 跨平台辅助函数声明（供 pal_proc_env.c / pal_file.c 实现） */
void    illvm_pal_posix_init_args(int32_t argc, char** argv, char** envp);
int32_t illvm_pal_fs_get_unix_mode(const uint16_t* path);
int32_t illvm_pal_fs_set_unix_mode(const uint16_t* path, int32_t mode);
int32_t illvm_pal_unix_process_start(const uint16_t* file_name, const uint16_t* working_dir, int32_t* out_pid);

/* 内部共享：将 fd 编码为非空 void* 句柄（fd=0 编码为 (void*)1） */
static inline void* darwin_fd_to_handle(int32_t fd) {
    return (fd < 0) ? (void*)0 : (void*)(intptr_t)(fd + 1);
}

static inline int32_t darwin_handle_to_fd(void* handle) {
    intptr_t v = (intptr_t)handle;
    return (v <= 0) ? -1 : (int32_t)(v - 1);
}

#endif /* ILLVM_PAL_MACOS_DARWIN_SYSCALL_H */
