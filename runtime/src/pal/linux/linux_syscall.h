#ifndef ILLVM_PAL_LINUX_SYSCALL_H
#define ILLVM_PAL_LINUX_SYSCALL_H

#include <stdint.h>
#include <stddef.h>

/*
 * Linux 零 CRT 原生系统调用层（支持 x86_64 与 aarch64，严禁包含任何 libc 头文件）
 */

#if defined(__x86_64__)

#define LINUX_SYS_read              0
#define LINUX_SYS_write             1
#define LINUX_SYS_close             3
#define LINUX_SYS_fstat             5
#define LINUX_SYS_lseek             8
#define LINUX_SYS_mmap              9
#define LINUX_SYS_mprotect          10
#define LINUX_SYS_munmap            11
#define LINUX_SYS_ioctl             16
#define LINUX_SYS_pread64           17
#define LINUX_SYS_pwrite64          18
#define LINUX_SYS_sched_yield       24
#define LINUX_SYS_msync             26
#define LINUX_SYS_nanosleep         35
#define LINUX_SYS_getpid            39
#define LINUX_SYS_socket            41
#define LINUX_SYS_connect           42
#define LINUX_SYS_sendto            44
#define LINUX_SYS_recvfrom          45
#define LINUX_SYS_shutdown          48
#define LINUX_SYS_bind              49
#define LINUX_SYS_listen            50
#define LINUX_SYS_setsockopt        54
#define LINUX_SYS_getsockopt        55
#define LINUX_SYS_clone             56
#define LINUX_SYS_execve            59
#define LINUX_SYS_exit              60
#define LINUX_SYS_wait4             61
#define LINUX_SYS_kill              62
#define LINUX_SYS_uname             63
#define LINUX_SYS_fcntl             72
#define LINUX_SYS_fsync             74
#define LINUX_SYS_ftruncate         77
#define LINUX_SYS_getcwd            79
#define LINUX_SYS_chdir             80
#define LINUX_SYS_sysinfo           99
#define LINUX_SYS_statfs            137
#define LINUX_SYS_getpriority       140
#define LINUX_SYS_setpriority       141
#define LINUX_SYS_gettid            186
#define LINUX_SYS_futex             202
#define LINUX_SYS_sched_setaffinity 203
#define LINUX_SYS_sched_getaffinity 204
#define LINUX_SYS_getdents64        217
#define LINUX_SYS_clock_gettime     228
#define LINUX_SYS_exit_group        231
#define LINUX_SYS_epoll_ctl         233
#define LINUX_SYS_inotify_add_watch 254
#define LINUX_SYS_inotify_rm_watch  255
#define LINUX_SYS_openat            257
#define LINUX_SYS_mkdirat           258
#define LINUX_SYS_newfstatat        262
#define LINUX_SYS_unlinkat          263
#define LINUX_SYS_renameat          264
#define LINUX_SYS_symlinkat         266
#define LINUX_SYS_readlinkat        267
#define LINUX_SYS_fchmodat          268
#define LINUX_SYS_ppoll             271
#define LINUX_SYS_utimensat         280
#define LINUX_SYS_epoll_pwait       281
#define LINUX_SYS_accept4           288
#define LINUX_SYS_eventfd2          290
#define LINUX_SYS_epoll_create1     291
#define LINUX_SYS_dup3              292
#define LINUX_SYS_pipe2             293
#define LINUX_SYS_inotify_init1     294
#define LINUX_SYS_getcpu            309
#define LINUX_SYS_getrandom         318
#define LINUX_SYS_memfd_create      319

static inline int64_t illvm_syscall0(int64_t nr) {
    int64_t ret;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall1(int64_t nr, int64_t a1) {
    int64_t ret;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall2(int64_t nr, int64_t a1, int64_t a2) {
    int64_t ret;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1), "S"(a2)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall3(int64_t nr, int64_t a1, int64_t a2, int64_t a3) {
    int64_t ret;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1), "S"(a2), "d"(a3)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall4(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4) {
    int64_t ret;
    register int64_t r10 __asm__("r10") = a4;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1), "S"(a2), "d"(a3), "r"(r10)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall5(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5) {
    int64_t ret;
    register int64_t r10 __asm__("r10") = a4;
    register int64_t r8  __asm__("r8")  = a5;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1), "S"(a2), "d"(a3), "r"(r10), "r"(r8)
        : "rcx", "r11", "memory");
    return ret;
}

static inline int64_t illvm_syscall6(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5, int64_t a6) {
    int64_t ret;
    register int64_t r10 __asm__("r10") = a4;
    register int64_t r8  __asm__("r8")  = a5;
    register int64_t r9  __asm__("r9")  = a6;
    __asm__ __volatile__("syscall"
        : "=a"(ret)
        : "a"(nr), "D"(a1), "S"(a2), "d"(a3), "r"(r10), "r"(r8), "r"(r9)
        : "rcx", "r11", "memory");
    return ret;
}

#elif defined(__aarch64__)

#define LINUX_SYS_getcwd            17
#define LINUX_SYS_eventfd2          19
#define LINUX_SYS_epoll_create1     20
#define LINUX_SYS_epoll_ctl         21
#define LINUX_SYS_epoll_pwait       22
#define LINUX_SYS_dup3              24
#define LINUX_SYS_fcntl             25
#define LINUX_SYS_inotify_init1     26
#define LINUX_SYS_inotify_add_watch 27
#define LINUX_SYS_inotify_rm_watch  28
#define LINUX_SYS_ioctl             29
#define LINUX_SYS_mkdirat           34
#define LINUX_SYS_unlinkat          35
#define LINUX_SYS_symlinkat         36
#define LINUX_SYS_renameat          38
#define LINUX_SYS_statfs            43
#define LINUX_SYS_ftruncate         46
#define LINUX_SYS_chdir             49
#define LINUX_SYS_fchmodat          53
#define LINUX_SYS_openat            56
#define LINUX_SYS_close             57
#define LINUX_SYS_pipe2             59
#define LINUX_SYS_getdents64        61
#define LINUX_SYS_lseek             62
#define LINUX_SYS_read              63
#define LINUX_SYS_write             64
#define LINUX_SYS_pread64           67
#define LINUX_SYS_pwrite64          68
#define LINUX_SYS_ppoll             73
#define LINUX_SYS_readlinkat        78
#define LINUX_SYS_newfstatat        79
#define LINUX_SYS_fstat             80
#define LINUX_SYS_fsync             82
#define LINUX_SYS_utimensat         88
#define LINUX_SYS_exit              93
#define LINUX_SYS_exit_group        94
#define LINUX_SYS_futex             98
#define LINUX_SYS_nanosleep         101
#define LINUX_SYS_clock_gettime     113
#define LINUX_SYS_sched_setaffinity 122
#define LINUX_SYS_sched_getaffinity 123
#define LINUX_SYS_sched_yield       124
#define LINUX_SYS_kill              129
#define LINUX_SYS_setpriority       140
#define LINUX_SYS_getpriority       141
#define LINUX_SYS_uname             160
#define LINUX_SYS_getcpu            168
#define LINUX_SYS_getpid            172
#define LINUX_SYS_gettid            178
#define LINUX_SYS_sysinfo           179
#define LINUX_SYS_socket            198
#define LINUX_SYS_bind              200
#define LINUX_SYS_listen            201
#define LINUX_SYS_connect           203
#define LINUX_SYS_sendto            206
#define LINUX_SYS_recvfrom          207
#define LINUX_SYS_setsockopt        208
#define LINUX_SYS_getsockopt        209
#define LINUX_SYS_shutdown          210
#define LINUX_SYS_munmap            215
#define LINUX_SYS_clone             220
#define LINUX_SYS_execve            221
#define LINUX_SYS_mmap              222
#define LINUX_SYS_mprotect          226
#define LINUX_SYS_msync             227
#define LINUX_SYS_accept4           242
#define LINUX_SYS_wait4             260
#define LINUX_SYS_getrandom         278
#define LINUX_SYS_memfd_create      279

static inline int64_t illvm_syscall0(int64_t nr) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0");
    __asm__ __volatile__("svc #0"
        : "=r"(x0)
        : "r"(x8)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall1(int64_t nr, int64_t a1) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall2(int64_t nr, int64_t a1, int64_t a2) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    register int64_t x1 __asm__("x1") = a2;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8), "r"(x1)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall3(int64_t nr, int64_t a1, int64_t a2, int64_t a3) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    register int64_t x1 __asm__("x1") = a2;
    register int64_t x2 __asm__("x2") = a3;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8), "r"(x1), "r"(x2)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall4(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    register int64_t x1 __asm__("x1") = a2;
    register int64_t x2 __asm__("x2") = a3;
    register int64_t x3 __asm__("x3") = a4;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8), "r"(x1), "r"(x2), "r"(x3)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall5(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    register int64_t x1 __asm__("x1") = a2;
    register int64_t x2 __asm__("x2") = a3;
    register int64_t x3 __asm__("x3") = a4;
    register int64_t x4 __asm__("x4") = a5;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8), "r"(x1), "r"(x2), "r"(x3), "r"(x4)
        : "memory");
    return x0;
}

static inline int64_t illvm_syscall6(int64_t nr, int64_t a1, int64_t a2, int64_t a3, int64_t a4, int64_t a5, int64_t a6) {
    register int64_t x8 __asm__("x8") = nr;
    register int64_t x0 __asm__("x0") = a1;
    register int64_t x1 __asm__("x1") = a2;
    register int64_t x2 __asm__("x2") = a3;
    register int64_t x3 __asm__("x3") = a4;
    register int64_t x4 __asm__("x4") = a5;
    register int64_t x5 __asm__("x5") = a6;
    __asm__ __volatile__("svc #0"
        : "+r"(x0)
        : "r"(x8), "r"(x1), "r"(x2), "r"(x3), "r"(x4), "r"(x5)
        : "memory");
    return x0;
}

#else
#error "Unsupported Linux architecture (only x86_64 and aarch64 are supported)"
#endif

/* 常用 Linux 常量 */
#define LINUX_AT_FDCWD           (-100)
#define LINUX_AT_SYMLINK_NOFOLLOW 0x100
#define LINUX_AT_REMOVEDIR       0x200

#define LINUX_O_RDONLY           0
#define LINUX_O_WRONLY           1
#define LINUX_O_RDWR             2
#define LINUX_O_CREAT            0100
#define LINUX_O_EXCL             0200
#define LINUX_O_TRUNC            01000
#define LINUX_O_APPEND           02000
#define LINUX_O_NONBLOCK         04000
#define LINUX_O_DIRECTORY        0200000
#define LINUX_O_CLOEXEC          02000000

#define LINUX_SEEK_SET           0
#define LINUX_SEEK_CUR           1
#define LINUX_SEEK_END           2

#define LINUX_PROT_NONE          0x0
#define LINUX_PROT_READ          0x1
#define LINUX_PROT_WRITE         0x2
#define LINUX_MAP_SHARED         0x01
#define LINUX_MAP_PRIVATE        0x02
#define LINUX_MAP_ANONYMOUS      0x20
#define LINUX_MS_SYNC            4

#define LINUX_S_IFMT             0170000u
#define LINUX_S_IFDIR            0040000u
#define LINUX_S_IFREG            0100000u
#define LINUX_S_IFLNK            0120000u

#define LINUX_EINTR              4
#define LINUX_EAGAIN             11
#define LINUX_EEXIST             17
#define LINUX_EINVAL             22
#define LINUX_ETIMEDOUT          110
#define LINUX_EINPROGRESS        115

#define LINUX_CLOCK_REALTIME     0
#define LINUX_CLOCK_MONOTONIC    1

#define LINUX_FUTEX_WAIT         0
#define LINUX_FUTEX_WAKE         1
#define LINUX_FUTEX_WAIT_PRIVATE 128
#define LINUX_FUTEX_WAKE_PRIVATE 129

#define LINUX_F_GETFL            3
#define LINUX_F_SETFL            4
#define LINUX_TIOCGWINSZ         0x5413
#define LINUX_TCGETS             0x5401
#define LINUX_TCSETS             0x5402
#define LINUX_FIONREAD           0x541B

#define LINUX_POLLIN             0x0001
#define LINUX_POLLPRI            0x0002
#define LINUX_POLLOUT            0x0004
#define LINUX_POLLERR            0x0008
#define LINUX_POLLHUP            0x0010
#define LINUX_POLLNVAL           0x0020

#define LINUX_EPOLLIN            0x00000001u
#define LINUX_EPOLLOUT           0x00000004u
#define LINUX_EPOLLERR           0x00000008u
#define LINUX_EPOLLHUP           0x00000010u
#define LINUX_EPOLLONESHOT       (1u << 30)
#define LINUX_EPOLL_CTL_ADD      1
#define LINUX_EPOLL_CTL_DEL      2
#define LINUX_EPOLL_CTL_MOD      3
#define LINUX_EPOLL_CLOEXEC      02000000
#define LINUX_EFD_NONBLOCK       04000
#define LINUX_EFD_CLOEXEC        02000000

#define LINUX_AF_INET            2
#define LINUX_SOCK_STREAM        1
#define LINUX_SOCK_DGRAM         2
#define LINUX_SOCK_NONBLOCK      04000
#define LINUX_SOCK_CLOEXEC       02000000
#define LINUX_IPPROTO_TCP        6
#define LINUX_IPPROTO_UDP        17
#define LINUX_SOL_SOCKET         1
#define LINUX_SO_REUSEADDR       2
#define LINUX_SO_ERROR           4
#define LINUX_SO_BROADCAST       6
#define LINUX_SO_SNDBUF          7
#define LINUX_SO_RCVBUF          8
#define LINUX_SO_KEEPALIVE       9
#define LINUX_SO_RCVTIMEO        20
#define LINUX_SO_SNDTIMEO        21
#define LINUX_TCP_NODELAY        1

#define LINUX_SIGKILL            9
#define LINUX_SIGCHLD            17
#define LINUX_WNOHANG            1
#define LINUX_CLONE_VM           0x00000100
#define LINUX_CLONE_FS           0x00000200
#define LINUX_CLONE_FILES        0x00000400
#define LINUX_CLONE_SIGHAND      0x00000800
#define LINUX_CLONE_THREAD       0x00010000
#define LINUX_CLONE_SYSVSEM      0x00040000
#define LINUX_CLONE_CHILD_CLEARTID 0x00200000
#define LINUX_CLONE_CHILD_SETTID 0x01000000

#define LINUX_UTIME_OMIT         ((1L << 30) - 2L)
#define LINUX_DOTNET_UNIX_EPOCH_TICKS 621355968000000000LL

/* 独立内核结构体定义 */
struct linux_timespec {
    int64_t tv_sec;
    int64_t tv_nsec;
};

struct linux_timeval {
    int64_t tv_sec;
    int64_t tv_usec;
};

#if defined(__x86_64__)
struct linux_stat {
    uint64_t st_dev;
    uint64_t st_ino;
    uint64_t st_nlink;
    uint32_t st_mode;
    uint32_t st_uid;
    uint32_t st_gid;
    uint32_t __pad0;
    uint64_t st_rdev;
    int64_t  st_size;
    int64_t  st_blksize;
    int64_t  st_blocks;
    int64_t  st_atime;
    int64_t  st_atime_nsec;
    int64_t  st_mtime;
    int64_t  st_mtime_nsec;
    int64_t  st_ctime;
    int64_t  st_ctime_nsec;
    int64_t  __unused[3];
};
#elif defined(__aarch64__)
struct linux_stat {
    uint64_t st_dev;
    uint64_t st_ino;
    uint32_t st_mode;
    uint32_t st_nlink;
    uint32_t st_uid;
    uint32_t st_gid;
    uint64_t st_rdev;
    uint64_t __pad1;
    int64_t  st_size;
    int32_t  st_blksize;
    int32_t  __pad2;
    int64_t  st_blocks;
    int64_t  st_atime;
    int64_t  st_atime_nsec;
    int64_t  st_mtime;
    int64_t  st_mtime_nsec;
    int64_t  st_ctime;
    int64_t  st_ctime_nsec;
    uint32_t __unused[2];
};
#endif

struct linux_dirent64 {
    uint64_t d_ino;
    int64_t  d_off;
    uint16_t d_reclen;
    uint8_t  d_type;
    char     d_name[];
};

struct linux_pollfd {
    int32_t fd;
    int16_t events;
    int16_t revents;
};

#if defined(__x86_64__)
struct linux_epoll_event {
    uint32_t events;
    uint64_t data;
} __attribute__((packed));
#else
struct linux_epoll_event {
    uint32_t events;
    uint32_t __pad;
    uint64_t data;
};
#endif

struct linux_sockaddr_in {
    uint16_t sin_family;
    uint16_t sin_port;
    uint32_t sin_addr;
    uint8_t  sin_zero[8];
};

struct linux_sysinfo {
    int64_t  uptime;
    uint64_t loads[3];
    uint64_t totalram;
    uint64_t freeram;
    uint64_t sharedram;
    uint64_t bufferram;
    uint64_t totalswap;
    uint64_t freeswap;
    uint16_t procs;
    uint16_t pad;
    uint64_t totalhigh;
    uint64_t freehigh;
    uint32_t mem_unit;
    char     _f[8];
};

struct linux_statfs {
    int64_t  f_type;
    int64_t  f_bsize;
    uint64_t f_blocks;
    uint64_t f_bfree;
    uint64_t f_bavail;
    uint64_t f_files;
    uint64_t f_ffree;
    int32_t  f_fsid[2];
    int64_t  f_namelen;
    int64_t  f_frsize;
    int64_t  f_flags;
    int64_t  f_spare[4];
};

struct linux_utsname {
    char sysname[65];
    char nodename[65];
    char release[65];
    char version[65];
    char machine[65];
    char domainname[65];
};

struct linux_winsize {
    uint16_t ws_row;
    uint16_t ws_col;
    uint16_t ws_xpixel;
    uint16_t ws_ypixel;
};

struct linux_termios {
    uint32_t c_iflag;
    uint32_t c_oflag;
    uint32_t c_cflag;
    uint32_t c_lflag;
    uint8_t  c_line;
    uint8_t  c_cc[32];
    uint32_t c_ispeed;
    uint32_t c_ospeed;
};

struct linux_inotify_event {
    int32_t  wd;
    uint32_t mask;
    uint32_t cookie;
    uint32_t len;
    char     name[];
};

/* 基础内存与字符串辅助（零 CRT 内联，避免依赖 libc） */
static inline void illvm_linux_memset(void* dst, uint8_t val, size_t n) {
    uint8_t* p = (uint8_t*)dst;
    for (size_t i = 0; i < n; i++) p[i] = val;
}

static inline void illvm_linux_memcpy(void* dst, const void* src, size_t n) {
    uint8_t* d = (uint8_t*)dst;
    const uint8_t* s = (const uint8_t*)src;
    for (size_t i = 0; i < n; i++) d[i] = s[i];
}

static inline size_t illvm_linux_cstr_len(const char* s) {
    if (!s) return 0;
    size_t n = 0;
    while (s[n]) n++;
    return n;
}

static inline size_t illvm_linux_utf16_len(const uint16_t* s) {
    if (!s) return 0;
    size_t n = 0;
    while (s[n]) n++;
    return n;
}

/* UTF-16LE -> UTF-8（支持代理对；dst 为空时仅计算所需字节数，不含末尾 NUL） */
static inline int32_t illvm_linux_utf16_to_utf8(const uint16_t* src, int32_t src_len, char* dst, int32_t dst_cap) {
    if (!src) return 0;
    if (src_len < 0) src_len = (int32_t)illvm_linux_utf16_len(src);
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
        dst[out < dst_cap ? out : dst_cap - 1] = '\0';
    }
    return out;
}

/* UTF-8 -> UTF-16LE（dst 为空时仅计算所需 UTF-16 码元数，不含末尾 NUL） */
static inline int32_t illvm_linux_utf8_to_utf16(const char* src, int32_t src_len, uint16_t* dst, int32_t dst_cap) {
    if (!src) return 0;
    if (src_len < 0) src_len = (int32_t)illvm_linux_cstr_len(src);
    int32_t out = 0;
    int32_t i = 0;
    while (i < src_len) {
        uint8_t c = (uint8_t)src[i];
        uint32_t cp = 0xFFFDu;
        if (c < 0x80u) {
            cp = c;
            i += 1;
        } else if ((c & 0xE0u) == 0xC0u && i + 1 < src_len) {
            cp = ((uint32_t)(c & 0x1Fu) << 6) | (uint32_t)((uint8_t)src[i + 1] & 0x3Fu);
            i += 2;
        } else if ((c & 0xF0u) == 0xE0u && i + 2 < src_len) {
            cp = ((uint32_t)(c & 0x0Fu) << 12) |
                 ((uint32_t)((uint8_t)src[i + 1] & 0x3Fu) << 6) |
                 (uint32_t)((uint8_t)src[i + 2] & 0x3Fu);
            i += 3;
        } else if ((c & 0xF8u) == 0xF0u && i + 3 < src_len) {
            cp = ((uint32_t)(c & 0x07u) << 18) |
                 ((uint32_t)((uint8_t)src[i + 1] & 0x3Fu) << 12) |
                 ((uint32_t)((uint8_t)src[i + 2] & 0x3Fu) << 6) |
                 (uint32_t)((uint8_t)src[i + 3] & 0x3Fu);
            i += 4;
        } else {
            i += 1;
        }
        if (cp <= 0xFFFFu) {
            if (dst && out < dst_cap) dst[out] = (uint16_t)cp;
            out += 1;
        } else {
            cp -= 0x10000u;
            if (dst && out + 1 < dst_cap) {
                dst[out]     = (uint16_t)(0xD800u | (cp >> 10));
                dst[out + 1] = (uint16_t)(0xDC00u | (cp & 0x3FFu));
            }
            out += 2;
        }
    }
    if (dst && dst_cap > 0) {
        dst[out < dst_cap ? out : dst_cap - 1] = 0;
    }
    return out;
}

/* 路径转换：将 UTF-16LE 路径转为 UTF-8 并将 '\' 归一化为 '/' */
static inline int32_t illvm_linux_path_to_utf8(const uint16_t* path, char* buf, int32_t cap) {
    if (!path || !buf || cap <= 1) return -1;
    int32_t n = illvm_linux_utf16_to_utf8(path, -1, buf, cap);
    if (n >= cap) return -1;
    buf[n] = '\0';
    for (int32_t i = 0; i < n; i++) {
        if (buf[i] == '\\') buf[i] = '/';
    }
    return n;
}

static inline uint16_t illvm_linux_htons(uint16_t v) {
    return (uint16_t)((v >> 8) | (v << 8));
}

static inline uint16_t illvm_linux_ntohs(uint16_t v) {
    return illvm_linux_htons(v);
}

#endif /* ILLVM_PAL_LINUX_SYSCALL_H */
