/*
 * Linux 平台抽象层 - 扩展系统能力（getrandom / MMF / statfs / inotify / /proc / Marshal / NLS / 兼容桩）
 */
#include "illvm/pal.h"
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "linux_syscall.h"

/* ======================== 加密安全随机数（getrandom） ======================== */

int32_t illvm_crypto_random_bytes(IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!buffer || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    if (count == 0) return 1;
    uint8_t* dst = (uint8_t*)(buffer + 1) + offset;
    int32_t done = 0;
    while (done < count) {
        int64_t r = illvm_syscall3(LINUX_SYS_getrandom, (int64_t)(uintptr_t)(dst + done), (int64_t)(count - done), 0);
        if (r == -LINUX_EINTR) continue;
        if (r <= 0) return 0;
        done += (int32_t)r;
    }
    return 1;
}

/* ======================== P/Invoke 字符串与 StringBuilder 封送 ======================== */

uint16_t* illvm_marshal_string_to_utf16(IllvmString* s) { return s ? s->data : (uint16_t*)0; }
uint16_t* illvm_marshal_str_to_utf16(IllvmString* s)    { return s ? s->data : (uint16_t*)0; }
void      illvm_marshal_free_utf16(void* p)             { (void)p; }

char* illvm_marshal_string_to_utf8(IllvmString* s) {
    if (!s) return (char*)0;
    return illvm_string_alloc_utf8(s, (int32_t*)0);
}

char* illvm_marshal_string_to_ansi(IllvmString* s) { return illvm_marshal_string_to_utf8(s); }
char* illvm_marshal_str_to_ansi(IllvmString* s)    { return illvm_marshal_string_to_utf8(s); }

IllvmString* illvm_marshal_utf16_to_str(const uint16_t* w) {
    return w ? illvm_string_from_utf16(w, -1) : (IllvmString*)0;
}

IllvmString* illvm_marshal_utf8_to_str(const char* u8) {
    return u8 ? illvm_string_from_utf8(u8, -1) : (IllvmString*)0;
}

IllvmString* illvm_marshal_ansi_to_str(const char* a) {
    return a ? illvm_string_from_utf8(a, -1) : (IllvmString*)0;
}

IllvmString* illvm_marshal_ansi_to_str_len(const char* a, int32_t byte_len) {
    if (!a || byte_len <= 0) return illvm_string_alloc(0);
    return illvm_string_from_utf8(a, byte_len);
}

uint16_t* illvm_marshal_sb_alloc_utf16(IllvmString* initial, int32_t cap) {
    int32_t init_len = initial ? initial->length : 0;
    int32_t total = cap > init_len ? cap : init_len;
    if (total < 1) total = 1;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc_zero((size_t)(total + 1) * sizeof(uint16_t));
    if (!buf) return (uint16_t*)0;
    if (initial && init_len > 0) illvm_linux_memcpy(buf, initial->data, (size_t)init_len * sizeof(uint16_t));
    buf[init_len] = 0;
    return buf;
}

char* illvm_marshal_sb_alloc_utf8(IllvmString* initial, int32_t cap) {
    int32_t init_bytes = initial ? illvm_linux_utf16_to_utf8(initial->data, initial->length, (char*)0, 0) : 0;
    int32_t cap_bytes = cap > 0 ? cap * 3 : 3;
    int32_t total = cap_bytes > init_bytes ? cap_bytes : init_bytes;
    char* buf = (char*)illvm_pal_alloc_zero((size_t)total + 1);
    if (!buf) return (char*)0;
    if (initial && init_bytes > 0) illvm_linux_utf16_to_utf8(initial->data, initial->length, buf, total + 1);
    return buf;
}

char* illvm_marshal_sb_alloc_ansi(IllvmString* initial, int32_t cap) {
    return illvm_marshal_sb_alloc_utf8(initial, cap);
}

void illvm_marshal_free(void* p) {
    if (p) illvm_pal_free(p);
}

/* ======================== NLS 大小写、比较与规范化 ======================== */

static uint16_t ascii_case_fold(uint16_t ch, int32_t to_upper) {
    if (to_upper) {
        if (ch >= 'a' && ch <= 'z') return (uint16_t)(ch - 32);
        if (ch >= 0x00E0u && ch <= 0x00FEu && ch != 0x00F7u) return (uint16_t)(ch - 32);
    } else {
        if (ch >= 'A' && ch <= 'Z') return (uint16_t)(ch + 32);
        if (ch >= 0x00C0u && ch <= 0x00DEu && ch != 0x00D7u) return (uint16_t)(ch + 32);
    }
    return ch;
}

int32_t illvm_pal_nls_change_case(
    const uint16_t* locale, int32_t to_upper, int32_t linguistic,
    const uint16_t* src, int32_t src_len, uint16_t* dst, int32_t dst_cap)
{
    (void)locale; (void)linguistic;
    if (!src || src_len <= 0) return 0;
    if (dst) {
        int32_t n = src_len < dst_cap ? src_len : dst_cap;
        for (int32_t i = 0; i < n; i++) dst[i] = ascii_case_fold(src[i], to_upper);
    }
    return src_len;
}

uint16_t illvm_pal_nls_change_case_char(uint16_t ch, int32_t to_upper, const uint16_t* locale) {
    (void)locale;
    return ascii_case_fold(ch, to_upper);
}

int32_t illvm_pal_nls_compare_ordinal(const uint16_t* s1, int32_t len1, const uint16_t* s2, int32_t len2, int32_t ignore_case) {
    int32_t min_len = len1 < len2 ? len1 : len2;
    for (int32_t i = 0; i < min_len; i++) {
        uint16_t a = s1[i], b = s2[i];
        if (ignore_case) {
            a = ascii_case_fold(a, 1);
            b = ascii_case_fold(b, 1);
        }
        if (a != b) return (int32_t)a - (int32_t)b;
    }
    return len1 - len2;
}

int32_t illvm_pal_nls_compare_string(
    const uint16_t* locale, uint32_t cmp_flags,
    const uint16_t* s1, int32_t len1, const uint16_t* s2, int32_t len2)
{
    (void)locale;
    return illvm_pal_nls_compare_ordinal(s1, len1, s2, len2, (cmp_flags & 1u) ? 1 : 0);
}

int32_t illvm_pal_is_normalized_string(const uint16_t* src, int32_t src_len, int32_t form) {
    (void)src; (void)src_len; (void)form;
    return 1;
}

int32_t illvm_pal_normalize_string(int32_t form, const uint16_t* src, int32_t src_len, uint16_t* dst, int32_t dst_len) {
    (void)form;
    if (!src || src_len <= 0) return 0;
    if (dst && dst_len >= src_len) {
        illvm_linux_memcpy(dst, src, (size_t)src_len * sizeof(uint16_t));
    }
    return src_len;
}

IllvmString* illvm_nls_enum_locales(int32_t flags) {
    (void)flags;
    return illvm_string_from_utf8("en-US\n", 6);
}

IllvmString* illvm_tz_enum_system_timezones(void) {
    return illvm_string_from_utf8("UTC\t0\tUTC\tCoordinated Universal Time\n", 37);
}

/* ======================== 内存映射文件（MMF: mmap / munmap / msync） ======================== */

typedef struct IllvmLinuxMmf {
    int32_t fd;
    int32_t owns_fd;
    int64_t capacity;
} IllvmLinuxMmf;

typedef struct IllvmLinuxMmfView {
    void*  addr;
    size_t size;
} IllvmLinuxMmfView;

#define ILLVM_MMF_VIEW_SLOTS 128
static IllvmLinuxMmfView g_mmf_views[ILLVM_MMF_VIEW_SLOTS];

void* illvm_mmf_create(void* fileHandle, int64_t capacity, int32_t readOnly, IllvmString* mapName) {
    (void)readOnly; (void)mapName;
    int32_t fd = -1;
    int32_t owns_fd = 0;
    if (fileHandle) {
        fd = (int32_t)((intptr_t)fileHandle - 1);
    } else {
        int64_t mfd = illvm_syscall2(LINUX_SYS_memfd_create, (int64_t)(uintptr_t)"illvm_mmf", 1 /* MFD_CLOEXEC */);
        if (mfd < 0) return (void*)0;
        fd = (int32_t)mfd;
        owns_fd = 1;
        if (capacity > 0) illvm_syscall2(LINUX_SYS_ftruncate, fd, capacity);
    }
    IllvmLinuxMmf* m = (IllvmLinuxMmf*)illvm_pal_alloc_zero(sizeof(IllvmLinuxMmf));
    if (!m) { if (owns_fd) illvm_syscall1(LINUX_SYS_close, fd); return (void*)0; }
    m->fd = fd;
    m->owns_fd = owns_fd;
    m->capacity = capacity;
    return m;
}

void* illvm_mmf_open(IllvmString* mapName, int32_t readOnly) {
    (void)mapName; (void)readOnly;
    return (void*)0;
}

void* illvm_mmf_map_view(void* mapHandle, int64_t offset, int64_t size, int32_t readOnly) {
    IllvmLinuxMmf* m = (IllvmLinuxMmf*)mapHandle;
    if (!m || m->fd < 0) return (void*)0;
    int64_t map_len = size > 0 ? size : m->capacity;
    if (map_len <= 0) {
        struct linux_stat st;
        if (illvm_syscall2(LINUX_SYS_fstat, m->fd, (int64_t)(uintptr_t)&st) == 0) map_len = st.st_size - offset;
    }
    if (map_len <= 0) return (void*)0;
    int32_t prot = readOnly ? LINUX_PROT_READ : (LINUX_PROT_READ | LINUX_PROT_WRITE);
    int64_t r = illvm_syscall6(LINUX_SYS_mmap, 0, map_len, prot, LINUX_MAP_SHARED, m->fd, offset);
    if (r < 0 && r >= -4095) return (void*)0;
    void* addr = (void*)(uintptr_t)r;
    for (int i = 0; i < ILLVM_MMF_VIEW_SLOTS; i++) {
        if (!g_mmf_views[i].addr) {
            g_mmf_views[i].addr = addr;
            g_mmf_views[i].size = (size_t)map_len;
            break;
        }
    }
    return addr;
}

void illvm_mmf_unmap_view(void* viewPtr) {
    if (!viewPtr) return;
    for (int i = 0; i < ILLVM_MMF_VIEW_SLOTS; i++) {
        if (g_mmf_views[i].addr == viewPtr) {
            illvm_syscall2(LINUX_SYS_munmap, (int64_t)(uintptr_t)viewPtr, (int64_t)g_mmf_views[i].size);
            g_mmf_views[i].addr = (void*)0;
            g_mmf_views[i].size = 0;
            return;
        }
    }
}

void illvm_mmf_flush_view(void* viewPtr, int64_t size) {
    if (!viewPtr || size <= 0) return;
    illvm_syscall3(LINUX_SYS_msync, (int64_t)(uintptr_t)viewPtr, size, LINUX_MS_SYNC);
}

void illvm_mmf_read_bytes(void* viewPtr, int64_t position, IllvmArray* dst, int32_t offset, int32_t count) {
    if (!viewPtr || !dst || position < 0 || offset < 0 || count <= 0 || offset + count > dst->length) return;
    illvm_linux_memcpy((uint8_t*)(dst + 1) + offset, (const uint8_t*)viewPtr + position, (size_t)count);
}

void illvm_mmf_write_bytes(void* viewPtr, int64_t position, IllvmArray* src, int32_t offset, int32_t count) {
    if (!viewPtr || !src || position < 0 || offset < 0 || count <= 0 || offset + count > src->length) return;
    illvm_linux_memcpy((uint8_t*)viewPtr + position, (const uint8_t*)(src + 1) + offset, (size_t)count);
}

void illvm_sysio_close_handle(void* h) {
    if (!h) return;
    IllvmLinuxMmf* m = (IllvmLinuxMmf*)h;
    if (m->owns_fd && m->fd >= 0) illvm_syscall1(LINUX_SYS_close, m->fd);
    illvm_pal_free(m);
}

/* ======================== 命名管道（NamedPipe） ======================== */

void* illvm_pipe_create_server(IllvmString* fullPipeName, int32_t direction, int32_t maxInstances, int32_t outBufSize, int32_t inBufSize) {
    (void)fullPipeName; (void)direction; (void)maxInstances; (void)outBufSize; (void)inBufSize;
    return (void*)0;
}
int32_t illvm_pipe_wait_connection(void* hPipe) { (void)hPipe; return 0; }
void    illvm_pipe_disconnect(void* hPipe) { (void)hPipe; }
void*   illvm_pipe_connect_client(IllvmString* fullPipeName, int32_t direction, int32_t timeoutMs) {
    (void)fullPipeName; (void)direction; (void)timeoutMs;
    return (void*)0;
}
extern int32_t illvm_proc_pipe_read(void* handle, IllvmArray* buf, int32_t offset, int32_t count);
extern int32_t illvm_proc_pipe_write(void* handle, IllvmArray* buf, int32_t offset, int32_t count);

int32_t illvm_pipe_read(void* hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    return illvm_proc_pipe_read(hPipe, buf, offset, count);
}
int32_t illvm_pipe_write(void* hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    return illvm_proc_pipe_write(hPipe, buf, offset, count);
}
void illvm_pipe_flush(void* hPipe) { (void)hPipe; }

/* ======================== 驱动器与磁盘空间（statfs） ======================== */

int32_t illvm_drive_get_mask(void) { return 0; }
int32_t illvm_drive_get_type(IllvmString* rootPath) { (void)rootPath; return 3; /* Fixed */ }

int32_t illvm_drive_get_space(IllvmString* rootPath, int64_t* outAvail, int64_t* outTotal, int64_t* outFree) {
    char u8[1024];
    if (!rootPath || illvm_linux_path_to_utf8(rootPath->data, u8, (int32_t)sizeof(u8)) <= 0) {
        u8[0] = '/'; u8[1] = '\0';
    }
    struct linux_statfs sf;
    illvm_linux_memset(&sf, 0, sizeof(sf));
    if (illvm_syscall2(LINUX_SYS_statfs, (int64_t)(uintptr_t)u8, (int64_t)(uintptr_t)&sf) < 0) return 0;
    int64_t bsz = sf.f_frsize > 0 ? sf.f_frsize : sf.f_bsize;
    if (outAvail) *outAvail = (int64_t)sf.f_bavail * bsz;
    if (outTotal) *outTotal = (int64_t)sf.f_blocks * bsz;
    if (outFree)  *outFree  = (int64_t)sf.f_bfree  * bsz;
    return 1;
}

/* ======================== FileSystemWatcher（inotify + eventfd） ======================== */

typedef struct IllvmLinuxFsw {
    int32_t inotify_fd;
    int32_t watch_wd;
    int32_t stop_efd;
    volatile int32_t stopped;
} IllvmLinuxFsw;

void* illvm_fsw_open(IllvmString* dirPath) {
    if (!dirPath || dirPath->length <= 0) return (void*)0;
    char u8[4096];
    if (illvm_linux_path_to_utf8(dirPath->data, u8, (int32_t)sizeof(u8)) <= 0) return (void*)0;
    int64_t ifd = illvm_syscall1(LINUX_SYS_inotify_init1, LINUX_O_NONBLOCK | LINUX_O_CLOEXEC);
    if (ifd < 0) return (void*)0;
    int64_t wd = illvm_syscall3(LINUX_SYS_inotify_add_watch, ifd, (int64_t)(uintptr_t)u8,
                                0x000003CCu /* MODIFY|ATTRIB|MOVED_FROM|MOVED_TO|CREATE|DELETE */);
    if (wd < 0) { illvm_syscall1(LINUX_SYS_close, ifd); return (void*)0; }
    int64_t efd = illvm_syscall2(LINUX_SYS_eventfd2, 0, LINUX_EFD_NONBLOCK | LINUX_EFD_CLOEXEC);
    if (efd < 0) { illvm_syscall1(LINUX_SYS_close, ifd); return (void*)0; }

    IllvmLinuxFsw* ctx = (IllvmLinuxFsw*)illvm_pal_alloc_zero(sizeof(IllvmLinuxFsw));
    if (!ctx) {
        illvm_syscall1(LINUX_SYS_close, efd);
        illvm_syscall1(LINUX_SYS_close, ifd);
        return (void*)0;
    }
    ctx->inotify_fd = (int32_t)ifd;
    ctx->watch_wd = (int32_t)wd;
    ctx->stop_efd = (int32_t)efd;
    return ctx;
}

int32_t illvm_fsw_read(void* handle, IllvmArray* buffer, int32_t includeSubdirs, int32_t notifyFilter) {
    (void)includeSubdirs; (void)notifyFilter;
    IllvmLinuxFsw* ctx = (IllvmLinuxFsw*)handle;
    if (!ctx || !buffer || buffer->length < 16) return -1;
    if (__atomic_load_n(&ctx->stopped, __ATOMIC_ACQUIRE)) return 0;

    struct linux_pollfd pfds[2];
    pfds[0].fd = ctx->stop_efd;   pfds[0].events = LINUX_POLLIN; pfds[0].revents = 0;
    pfds[1].fd = ctx->inotify_fd; pfds[1].events = LINUX_POLLIN; pfds[1].revents = 0;
    int64_t pr;
    do {
        pr = illvm_syscall5(LINUX_SYS_ppoll, (int64_t)(uintptr_t)pfds, 2, 0, 0, 8);
    } while (pr == -LINUX_EINTR);
    if (pr <= 0 || (pfds[0].revents & LINUX_POLLIN) || __atomic_load_n(&ctx->stopped, __ATOMIC_ACQUIRE)) return 0;

    uint8_t raw[4096];
    int64_t n = illvm_syscall3(LINUX_SYS_read, ctx->inotify_fd, (int64_t)(uintptr_t)raw, (int64_t)sizeof(raw));
    if (n <= 0) return 0;

    /* 编码为 Win32 FILE_NOTIFY_INFORMATION 格式：{ u32 NextEntryOffset; u32 Action; u32 FileNameLength; u16 FileName[]; } */
    uint8_t* out = (uint8_t*)(buffer + 1);
    int32_t out_cap = buffer->length;
    int32_t out_pos = 0;
    int32_t last_entry = -1;
    int64_t off = 0;
    while (off + (int64_t)sizeof(struct linux_inotify_event) <= n) {
        const struct linux_inotify_event* ev = (const struct linux_inotify_event*)(raw + off);
        int64_t step = (int64_t)sizeof(struct linux_inotify_event) + (int64_t)ev->len;
        if (ev->len > 0 && ev->name[0] != '\0') {
            uint32_t action = 3; /* Modified */
            if (ev->mask & 0x00000100u) action = 1;      /* IN_CREATE -> Added */
            else if (ev->mask & 0x00000200u) action = 2; /* IN_DELETE -> Removed */
            else if (ev->mask & 0x00000040u) action = 4; /* IN_MOVED_FROM -> RenamedOldName */
            else if (ev->mask & 0x00000080u) action = 5; /* IN_MOVED_TO -> RenamedNewName */

            int32_t wlen = illvm_linux_utf8_to_utf16(ev->name, -1, (uint16_t*)0, 0);
            int32_t rec_sz = (12 + wlen * 2 + 3) & ~3;
            if (out_pos + rec_sz <= out_cap) {
                if (last_entry >= 0) {
                    *(uint32_t*)(out + last_entry) = (uint32_t)(out_pos - last_entry);
                }
                *(uint32_t*)(out + out_pos + 0) = 0;
                *(uint32_t*)(out + out_pos + 4) = action;
                *(uint32_t*)(out + out_pos + 8) = (uint32_t)(wlen * 2);
                illvm_linux_utf8_to_utf16(ev->name, -1, (uint16_t*)(out + out_pos + 12), wlen + 1);
                last_entry = out_pos;
                out_pos += rec_sz;
            }
        }
        off += step;
    }
    return out_pos;
}

void illvm_fsw_cancel(void* handle) {
    IllvmLinuxFsw* ctx = (IllvmLinuxFsw*)handle;
    if (!ctx) return;
    __atomic_store_n(&ctx->stopped, 1, __ATOMIC_RELEASE);
    uint64_t one = 1;
    illvm_syscall3(LINUX_SYS_write, ctx->stop_efd, (int64_t)(uintptr_t)&one, (int64_t)sizeof(one));
}

void illvm_fsw_close(void* handle) {
    IllvmLinuxFsw* ctx = (IllvmLinuxFsw*)handle;
    if (!ctx) return;
    illvm_fsw_cancel(handle);
    if (ctx->inotify_fd >= 0) illvm_syscall1(LINUX_SYS_close, ctx->inotify_fd);
    if (ctx->stop_efd >= 0)   illvm_syscall1(LINUX_SYS_close, ctx->stop_efd);
    illvm_pal_free(ctx);
}

IllvmString* illvm_fsw_decode_name(IllvmArray* buffer, int32_t byteOffset, int32_t byteLength) {
    if (!buffer || byteOffset < 0 || byteLength <= 0 || (byteLength & 1) != 0) return illvm_string_alloc(0);
    if (byteOffset > buffer->length || byteLength > buffer->length - byteOffset) return illvm_string_alloc(0);
    const uint16_t* w = (const uint16_t*)((const uint8_t*)(buffer + 1) + byteOffset);
    return illvm_string_from_utf16(w, byteLength / 2);
}

/* ======================== /proc 进程枚举与资源查询 ======================== */

typedef struct IllvmProcSnap {
    int32_t count;
    int32_t pids[512];
    char    names[512][64];
} IllvmProcSnap;

static int32_t parse_decimal_i32(const char* s, int32_t* out_val) {
    if (!s || *s < '0' || *s > '9') return 0;
    int32_t v = 0;
    while (*s >= '0' && *s <= '9') { v = v * 10 + (*s - '0'); s++; }
    if (*s != '\0') return 0;
    *out_val = v;
    return 1;
}

int64_t illvm_proc_enum_create(void) {
    int64_t dfd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)"/proc",
                                 LINUX_O_RDONLY | LINUX_O_DIRECTORY | LINUX_O_CLOEXEC, 0);
    if (dfd < 0) return 0;
    IllvmProcSnap* snap = (IllvmProcSnap*)illvm_pal_alloc_zero(sizeof(IllvmProcSnap));
    if (!snap) { illvm_syscall1(LINUX_SYS_close, dfd); return 0; }

    uint8_t buf[4096];
    for (;;) {
        int64_t n = illvm_syscall3(LINUX_SYS_getdents64, dfd, (int64_t)(uintptr_t)buf, (int64_t)sizeof(buf));
        if (n <= 0) break;
        int64_t pos = 0;
        while (pos < n && snap->count < 512) {
            struct linux_dirent64* d = (struct linux_dirent64*)(buf + pos);
            pos += d->d_reclen;
            int32_t pid = 0;
            if (!parse_decimal_i32(d->d_name, &pid)) continue;
            int32_t idx = snap->count++;
            snap->pids[idx] = pid;
            char comm_path[64];
            size_t dl = illvm_linux_cstr_len(d->d_name);
            illvm_linux_memcpy(comm_path, "/proc/", 6);
            illvm_linux_memcpy(comm_path + 6, d->d_name, dl);
            illvm_linux_memcpy(comm_path + 6 + dl, "/comm", 6);
            int64_t cfd = illvm_syscall4(LINUX_SYS_openat, LINUX_AT_FDCWD, (int64_t)(uintptr_t)comm_path, LINUX_O_RDONLY | LINUX_O_CLOEXEC, 0);
            if (cfd >= 0) {
                int64_t cn = illvm_syscall3(LINUX_SYS_read, cfd, (int64_t)(uintptr_t)snap->names[idx], 63);
                illvm_syscall1(LINUX_SYS_close, cfd);
                if (cn > 0) {
                    while (cn > 0 && (snap->names[idx][cn - 1] == '\n' || snap->names[idx][cn - 1] == '\r')) cn--;
                    snap->names[idx][cn] = '\0';
                }
            }
        }
    }
    illvm_syscall1(LINUX_SYS_close, dfd);
    return (int64_t)(uintptr_t)snap;
}

void illvm_proc_enum_free(int64_t snapHandle) {
    if (snapHandle) illvm_pal_free((void*)(uintptr_t)snapHandle);
}

int32_t illvm_proc_enum_count(int64_t snapHandle) {
    IllvmProcSnap* s = (IllvmProcSnap*)(uintptr_t)snapHandle;
    return s ? s->count : 0;
}

int32_t illvm_proc_enum_get_pid(int64_t snapHandle, int32_t idx) {
    IllvmProcSnap* s = (IllvmProcSnap*)(uintptr_t)snapHandle;
    if (!s || idx < 0 || idx >= s->count) return 0;
    return s->pids[idx];
}

IllvmString* illvm_proc_enum_get_name(int64_t snapHandle, int32_t idx) {
    IllvmProcSnap* s = (IllvmProcSnap*)(uintptr_t)snapHandle;
    if (!s || idx < 0 || idx >= s->count) return illvm_string_alloc(0);
    return illvm_string_from_utf8(s->names[idx], -1);
}

int32_t illvm_proc_get_memory(int32_t pid, int64_t* outWorkingSet, int64_t* outPrivateBytes, int64_t* outPeakWorkingSet) {
    (void)pid;
    if (outWorkingSet) *outWorkingSet = 0;
    if (outPrivateBytes) *outPrivateBytes = 0;
    if (outPeakWorkingSet) *outPeakWorkingSet = 0;
    return 1;
}

int32_t illvm_proc_get_times(int32_t pid, int64_t* outStartTicksUtc, int64_t* outTotalCpuTicks) {
    (void)pid;
    if (outStartTicksUtc) *outStartTicksUtc = illvm_pal_utc_ticks();
    if (outTotalCpuTicks) *outTotalCpuTicks = 0;
    return 1;
}

void illvm_proc_threads_free(int64_t snapHandle) { (void)snapHandle; }
int64_t illvm_proc_threads_create(int32_t pid) { (void)pid; return 0; }
int32_t illvm_proc_threads_count(int64_t snapHandle) { (void)snapHandle; return 0; }
int32_t illvm_proc_threads_get_tid(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
int32_t illvm_proc_threads_get_priority(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }

void illvm_proc_modules_free(int64_t snapHandle) { (void)snapHandle; }
int64_t illvm_proc_modules_create(int32_t pid) { (void)pid; return 0; }
int32_t illvm_proc_modules_count(int64_t snapHandle) { (void)snapHandle; return 0; }
int64_t illvm_proc_modules_get_base(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
int32_t illvm_proc_modules_get_size(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
IllvmString* illvm_proc_modules_get_name(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return illvm_string_alloc(0); }
IllvmString* illvm_proc_modules_get_path(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return illvm_string_alloc(0); }

int32_t illvm_proc_get_priority_class(int32_t pid) {
    int64_t r = illvm_syscall2(LINUX_SYS_getpriority, 0 /* PRIO_PROCESS */, pid);
    return r < 0 ? 0x20 : (int32_t)(20 - r);
}

int32_t illvm_proc_set_priority_class(int32_t pid, int32_t priClass) {
    (void)priClass;
    return illvm_syscall3(LINUX_SYS_setpriority, 0 /* PRIO_PROCESS */, pid, 0) == 0 ? 1 : 0;
}

int64_t illvm_proc_get_affinity(int32_t pid) {
    uint64_t mask = 0;
    if (illvm_syscall3(LINUX_SYS_sched_getaffinity, pid, (int64_t)sizeof(mask), (int64_t)(uintptr_t)&mask) <= 0) return 1;
    return (int64_t)mask;
}

int32_t illvm_proc_set_affinity(int32_t pid, int64_t mask) {
    uint64_t m = (uint64_t)mask;
    return illvm_syscall3(LINUX_SYS_sched_setaffinity, pid, (int64_t)sizeof(m), (int64_t)(uintptr_t)&m) == 0 ? 1 : 0;
}

/* ======================== 网络接口快照（netinfo） ======================== */

void* illvm_netinfo_create_snapshot(void) { return (void*)0; }
void illvm_netinfo_free_snapshot(void* snapshot) { (void)snapshot; }
int32_t illvm_netinfo_get_count(void* snapshot) { (void)snapshot; return 0; }
IllvmString* illvm_netinfo_get_id(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
IllvmString* illvm_netinfo_get_name(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
IllvmString* illvm_netinfo_get_description(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
int32_t illvm_netinfo_get_oper_status(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
int32_t illvm_netinfo_get_if_type(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
int64_t illvm_netinfo_get_speed(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
IllvmArray* illvm_netinfo_get_mac(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_array_alloc(0, 1, 0); }
int32_t illvm_netinfo_get_ipv4_count(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
uint32_t illvm_netinfo_get_ipv4_at(void* snapshot, int32_t index, int32_t addrIndex) { (void)snapshot; (void)index; (void)addrIndex; return 0; }

/* ======================== 栈回溯 ======================== */

IllvmString* illvm_stacktrace_capture(int32_t skipFrames, int32_t maxFrames, int32_t needFileInfo) {
    (void)skipFrames; (void)maxFrames; (void)needFileInfo;
    return illvm_string_alloc(0);
}

int32_t illvm_pal_process_wait_async(void* handle, void* on_exit_action) {
    (void)handle; (void)on_exit_action;
    return 0;
}

int32_t illvm_pal_sock_get_local_v4(int64_t sock, uint32_t* out_ip_net, int32_t* out_port) {
    (void)sock; (void)out_ip_net; (void)out_port;
    return 0;
}

/* ======================== Windows 专有 CNG/Schannel/WinHTTP/crypt32 静态链接兼容桩 ======================== */

uint64_t illvm_pal_cpu_features(void) {
#if defined(__x86_64__)
    uint32_t max_leaf = 0, b = 0, c = 0, d = 0;
    __asm__ __volatile__("cpuid" : "=a"(max_leaf), "=b"(b), "=c"(c), "=d"(d) : "a"(0u), "c"(0u));
    uint64_t mask = 0;
    if (max_leaf >= 1u) {
        uint32_t a1 = 0, b1 = 0, c1 = 0, d1 = 0;
        __asm__ __volatile__("cpuid" : "=a"(a1), "=b"(b1), "=c"(c1), "=d"(d1) : "a"(1u), "c"(0u));
        if (d1 & (1u << 25)) mask |= (1ULL << 0);
        if (d1 & (1u << 26)) mask |= (1ULL << 1);
        if (c1 & (1u << 0))  mask |= (1ULL << 2);
        if (c1 & (1u << 1))  mask |= (1ULL << 13);
        if (c1 & (1u << 9))  mask |= (1ULL << 3);
        if (c1 & (1u << 19)) mask |= (1ULL << 4);
        if (c1 & (1u << 20)) mask |= (1ULL << 5);
        if (c1 & (1u << 23)) mask |= (1ULL << 6);
        if (c1 & (1u << 25)) mask |= (1ULL << 7);
        if (((c1 & (1u << 27)) != 0u) && ((c1 & (1u << 28)) != 0u)) {
            uint32_t xa = 0, xd = 0;
            __asm__ __volatile__("xgetbv" : "=a"(xa), "=d"(xd) : "c"(0u));
            if (((((uint64_t)xd << 32) | xa) & 0x6ULL) == 0x6ULL) {
                mask |= (1ULL << 8);
                if (c1 & (1u << 12)) mask |= (1ULL << 10);
            }
        }
    }
    if (max_leaf >= 7u) {
        uint32_t a7 = 0, b7 = 0, c7 = 0, d7 = 0;
        __asm__ __volatile__("cpuid" : "=a"(a7), "=b"(b7), "=c"(c7), "=d"(d7) : "a"(7u), "c"(0u));
        if ((mask & (1ULL << 8)) && (b7 & (1u << 5))) mask |= (1ULL << 9);
        if (b7 & (1u << 3)) mask |= (1ULL << 11);
        if (b7 & (1u << 8)) mask |= (1ULL << 12);
    }
    uint32_t max_ext = 0;
    __asm__ __volatile__("cpuid" : "=a"(max_ext), "=b"(b), "=c"(c), "=d"(d) : "a"(0x80000000u), "c"(0u));
    if (max_ext >= 0x80000001u) {
        uint32_t ae = 0, be = 0, ce = 0, de = 0;
        __asm__ __volatile__("cpuid" : "=a"(ae), "=b"(be), "=c"(ce), "=d"(de) : "a"(0x80000001u), "c"(0u));
        if (ce & (1u << 5)) mask |= (1ULL << 14);
    }
    return mask;
#else
    return 0ULL;
#endif
}

int64_t illvm_x509_create_context(IllvmArray* derBytes) { (void)derBytes; return 0; }
void    illvm_x509_free_context(int64_t ctx) { (void)ctx; }
IllvmString* illvm_x509_get_name(int64_t ctx, int32_t isIssuer) { (void)ctx; (void)isIssuer; return illvm_string_alloc(0); }
int32_t illvm_x509_get_info(int64_t ctx, int32_t* outVersion, int64_t* outNotBeforeTicks, int64_t* outNotAfterTicks) {
    (void)ctx;
    if (outVersion) *outVersion = 0;
    if (outNotBeforeTicks) *outNotBeforeTicks = 0;
    if (outNotAfterTicks) *outNotAfterTicks = 0;
    return 0;
}
IllvmArray* illvm_x509_get_serial(int64_t ctx) { (void)ctx; return illvm_array_alloc(0, 1, 0); }

int64_t illvm_rsa_generate_key(int32_t key_size_bits) { (void)key_size_bits; return 0; }
void    illvm_rsa_destroy_key(int64_t key_handle) { (void)key_handle; }
int32_t illvm_rsa_encrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) { (void)key_handle; (void)data; (void)padding_mode; (void)out_buf; return -1; }
int32_t illvm_rsa_decrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) { (void)key_handle; (void)data; (void)padding_mode; (void)out_buf; return -1; }
int32_t illvm_rsa_sign_hash(int64_t key_handle, IllvmArray* hash, int32_t hash_alg_id, int32_t padding_mode, IllvmArray* out_sig) { (void)key_handle; (void)hash; (void)hash_alg_id; (void)padding_mode; (void)out_sig; return -1; }
int32_t illvm_rsa_verify_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* signature, int32_t hash_alg_id, int32_t padding_mode) { (void)key_handle; (void)hash; (void)signature; (void)hash_alg_id; (void)padding_mode; return 0; }
int32_t illvm_rsa_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) { (void)key_handle; (void)include_private; (void)out_blob; return -1; }
int64_t illvm_rsa_import_blob(IllvmArray* blob, int32_t blob_type) { (void)blob; (void)blob_type; return 0; }

int64_t illvm_ecc_generate_key(int32_t kind, int32_t curve_id) { (void)kind; (void)curve_id; return 0; }
void    illvm_ecc_destroy_key(int64_t key_handle) { (void)key_handle; }
int32_t illvm_ecdsa_sign_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* out_sig) { (void)key_handle; (void)hash; (void)out_sig; return -1; }
int32_t illvm_ecdsa_verify_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* signature) { (void)key_handle; (void)hash; (void)signature; return 0; }
int32_t illvm_ecc_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) { (void)key_handle; (void)include_private; (void)out_blob; return -1; }
int64_t illvm_ecc_import_blob(int32_t kind, int32_t curve_id, IllvmArray* blob, int32_t is_private) { (void)kind; (void)curve_id; (void)blob; (void)is_private; return 0; }
int32_t illvm_ecdh_derive_key_from_hash(int64_t priv_key_handle, int64_t pub_key_handle, int32_t hash_alg_id, IllvmArray* secret_prepend, IllvmArray* secret_append, IllvmArray* out_key) {
    (void)priv_key_handle; (void)pub_key_handle; (void)hash_alg_id; (void)secret_prepend; (void)secret_append; (void)out_key;
    return -1;
}

int64_t illvm_tls_client_create(int32_t ignoreCertErrors) { (void)ignoreCertErrors; return 0; }
int64_t illvm_tls_client_create_ex(int32_t ignoreCertErrors, uint32_t enabledProtocols, int32_t checkRevocation, IllvmArray* clientCertHandles) {
    (void)ignoreCertErrors; (void)enabledProtocols; (void)checkRevocation; (void)clientCertHandles;
    return 0;
}
int32_t illvm_tls_client_handshake_step(int64_t ctx, IllvmString* targetHost, IllvmArray* inBuf, int32_t inOffset, int32_t inCount, IllvmArray* outBuf, int32_t* outCount, int32_t* outExtraCount) {
    (void)ctx; (void)targetHost; (void)inBuf; (void)inOffset; (void)inCount; (void)outBuf;
    if (outCount) *outCount = 0;
    if (outExtraCount) *outExtraCount = 0;
    return -1;
}
int32_t illvm_tls_encrypt(int64_t ctx, IllvmArray* plain, int32_t offset, int32_t count, IllvmArray* outRecord, int32_t* outCount) {
    (void)ctx; (void)plain; (void)offset; (void)count; (void)outRecord;
    if (outCount) *outCount = 0;
    return -1;
}
int32_t illvm_tls_decrypt(int64_t ctx, IllvmArray* enc, int32_t offset, int32_t count, IllvmArray* outPlain, int32_t* outCount, int32_t* outConsumed) {
    (void)ctx; (void)enc; (void)offset; (void)count; (void)outPlain;
    if (outCount) *outCount = 0;
    if (outConsumed) *outConsumed = 0;
    return -1;
}
int32_t illvm_tls_get_protocol(int64_t ctx) { (void)ctx; return 0; }
int32_t illvm_tls_remote_cert_size(int64_t ctx) { (void)ctx; return 0; }
int32_t illvm_tls_export_remote_cert(int64_t ctx, IllvmArray* outDer) { (void)ctx; (void)outDer; return 0; }
void    illvm_tls_destroy(int64_t ctx) { (void)ctx; }
int64_t illvm_tls_server_create(int64_t certContextHandle, int32_t requireClientCert) { (void)certContextHandle; (void)requireClientCert; return 0; }
int64_t illvm_tls_server_create_ex(int64_t certContextHandle, int32_t requireClientCert, uint32_t enabledProtocols, int32_t checkRevocation) {
    (void)certContextHandle; (void)requireClientCert; (void)enabledProtocols; (void)checkRevocation;
    return 0;
}
int32_t illvm_tls_server_handshake_step(int64_t ctx, int32_t requireClientCert, IllvmArray* inBufArr, int32_t inOffset, int32_t inCount, IllvmArray* outBufArr, int32_t* outCount, int32_t* outExtraCount) {
    (void)ctx; (void)requireClientCert; (void)inBufArr; (void)inOffset; (void)inCount; (void)outBufArr;
    if (outCount) *outCount = 0;
    if (outExtraCount) *outExtraCount = 0;
    return -1;
}

int32_t illvm_http_send(
    IllvmString* method, IllvmString* host, int32_t port, int32_t isHttps,
    IllvmString* pathAndQuery, IllvmString* reqHeaders, IllvmArray* reqBody,
    int32_t timeoutMs, int32_t* outStatusCode, IllvmString** outRespHeaders, IllvmArray** outRespBody)
{
    (void)method; (void)host; (void)port; (void)isHttps; (void)pathAndQuery;
    (void)reqHeaders; (void)reqBody; (void)timeoutMs;
    if (outStatusCode) *outStatusCode = 0;
    if (outRespHeaders) *outRespHeaders = (IllvmString*)0;
    if (outRespBody) *outRespBody = (IllvmArray*)0;
    return -1;
}

void* illvm_ws_connect(IllvmString* host, int32_t port, int32_t isSecure, IllvmString* pathAndQuery, IllvmString* extraHeaders, int32_t timeoutMs) {
    (void)host; (void)port; (void)isSecure; (void)pathAndQuery; (void)extraHeaders; (void)timeoutMs;
    return (void*)0;
}
int32_t illvm_ws_send(void* handle, IllvmArray* buf, int32_t offset, int32_t count, int32_t msgType, int32_t endOfMessage) {
    (void)handle; (void)buf; (void)offset; (void)count; (void)msgType; (void)endOfMessage;
    return -1;
}
int32_t illvm_ws_receive(void* handle, IllvmArray* buf, int32_t offset, int32_t count, int32_t* outCount, int32_t* outMsgType, int32_t* outEndOfMessage) {
    (void)handle; (void)buf; (void)offset; (void)count;
    if (outCount) *outCount = 0;
    if (outMsgType) *outMsgType = 0;
    if (outEndOfMessage) *outEndOfMessage = 0;
    return -1;
}
int32_t illvm_ws_close(void* handle, int32_t closeStatus, IllvmString* reason) {
    (void)handle; (void)closeStatus; (void)reason;
    return -1;
}
int32_t illvm_ws_query_close_status(void* handle, int32_t* outStatus, IllvmString** outReason) {
    (void)handle;
    if (outStatus) *outStatus = 0;
    if (outReason) *outReason = (IllvmString*)0;
    return 0;
}
void illvm_ws_dispose(void* handle) { (void)handle; }

/* Stage B cross-platform stubs (Win32 crypt32/ncrypt/schannel ALPN/msquic parity) */
int64_t illvm_x509_store_open(void* storeName, int32_t location, int32_t openFlags) { (void)storeName; (void)location; (void)openFlags; return 0; }
void illvm_x509_store_close(int64_t hStore) { (void)hStore; }
int64_t illvm_x509_store_enum_next(int64_t hStore, int64_t prevCertCtx) { (void)hStore; (void)prevCertCtx; return 0; }
void* illvm_x509_cert_get_raw_der(int64_t certCtx) { (void)certCtx; return illvm_array_alloc(0, 1, 0); }
int32_t illvm_x509_store_add(int64_t hStore, void* derBytes) { (void)hStore; (void)derBytes; return 0; }
int32_t illvm_x509_store_remove(int64_t hStore, void* derBytes) { (void)hStore; (void)derBytes; return 0; }
int64_t illvm_x509_chain_build(void* leafDer, int32_t useMachine, int32_t revMode, int32_t revFlag, int64_t verifyTimeTicks, int32_t* outErrorStatus) { (void)leafDer; (void)useMachine; (void)revMode; (void)revFlag; (void)verifyTimeTicks; if (outErrorStatus) *outErrorStatus = 0; return 0; }
int32_t illvm_x509_chain_get_element_count(int64_t hChain) { (void)hChain; return 0; }
void* illvm_x509_chain_get_element_der(int64_t hChain, int32_t index, int32_t* outErrorStatus) { (void)hChain; (void)index; if (outErrorStatus) *outErrorStatus = 0; return illvm_array_alloc(0, 1, 0); }
void illvm_x509_chain_free(int64_t hChain) { (void)hChain; }
int64_t illvm_ncrypt_open_provider(void* providerName) { (void)providerName; return 0; }
int64_t illvm_ncrypt_open_key(int64_t hProv, void* keyName, int32_t openFlags) { (void)hProv; (void)keyName; (void)openFlags; return 0; }
int64_t illvm_ncrypt_create_key(int64_t hProv, void* algName, void* keyName, int32_t flags) { (void)hProv; (void)algName; (void)keyName; (void)flags; return 0; }
int32_t illvm_ncrypt_finalize_key(int64_t hKey) { (void)hKey; return 0; }
void illvm_ncrypt_free_object(int64_t hObject) { (void)hObject; }
void* illvm_ncrypt_get_string_prop(int64_t hObj, void* propName) { (void)hObj; (void)propName; return illvm_string_alloc(0); }
void* illvm_ncrypt_export_key(int64_t hKey, void* blobType) { (void)hKey; (void)blobType; return illvm_array_alloc(0, 1, 0); }
int64_t illvm_ncrypt_secret_agreement(int64_t hPrivKey, int64_t hPubKey) { (void)hPrivKey; (void)hPubKey; return 0; }
int64_t illvm_csp_acquire_context(void* container, void* provider, int32_t provType, int32_t flags) { (void)container; (void)provider; (void)provType; (void)flags; return 0; }
void illvm_csp_release_context(int64_t hProv) { (void)hProv; }
int32_t illvm_tls_set_alpn(int64_t ctx, void* alpnWireList) { (void)ctx; (void)alpnWireList; return 0; }
void* illvm_tls_get_alpn(int64_t ctx) { (void)ctx; return illvm_string_alloc(0); }
int32_t illvm_quic_is_supported(void) { return 0; }
int64_t illvm_quic_open_api(void) { return 0; }
void illvm_quic_close_api(int64_t apiHandle) { (void)apiHandle; }
int64_t illvm_quic_connect(void* host, int32_t port, void* alpn, int32_t ignoreCert, int32_t timeoutMs) { (void)host; (void)port; (void)alpn; (void)ignoreCert; (void)timeoutMs; return 0; }
void illvm_quic_close_conn(int64_t hConn, int64_t errorCode) { (void)hConn; (void)errorCode; }
int64_t illvm_quic_stream_open(int64_t hConn, int32_t isUni) { (void)hConn; (void)isUni; return 0; }
int32_t illvm_quic_stream_send(int64_t hStream, void* data, int32_t off, int32_t cnt, int32_t fin) { (void)hStream; (void)data; (void)off; (void)cnt; (void)fin; return -1; }
int32_t illvm_quic_stream_recv(int64_t hStream, void* buf, int32_t off, int32_t cnt) { (void)hStream; (void)buf; (void)off; (void)cnt; return 0; }
void illvm_quic_stream_close(int64_t hStream) { (void)hStream; }
int32_t illvm_ncrypt_delete_key(int64_t hKey) { (void)hKey; return 0; }
void* illvm_ncrypt_sign_hash(int64_t hKey, void* hashArr, int32_t flags) { (void)hKey; (void)hashArr; (void)flags; return illvm_array_alloc(0, 1, 0); }
int32_t illvm_ncrypt_verify_signature(int64_t hKey, void* hashArr, void* sigArr, int32_t flags) { (void)hKey; (void)hashArr; (void)sigArr; (void)flags; return 0; }
void* illvm_ncrypt_encrypt(int64_t hKey, void* dataArr, int32_t flags) { (void)hKey; (void)dataArr; (void)flags; return illvm_array_alloc(0, 1, 0); }
void* illvm_ncrypt_decrypt(int64_t hKey, void* dataArr, int32_t flags) { (void)hKey; (void)dataArr; (void)flags; return illvm_array_alloc(0, 1, 0); }

/* COM / WinRT cross-platform stubs */
void illvm_pal_com_get_iunknown_impl(void** a, void** b, void** c) { if (a) *a = 0; if (b) *b = 0; if (c) *c = 0; }
void* illvm_pal_com_create_ccw(void* obj, const void* e, int32_t n) { (void)obj; (void)e; (void)n; return 0; }
void* illvm_pal_com_dispatch_get_instance(void* p) { (void)p; return 0; }
int32_t illvm_pal_com_query_interface(void* u, const void* i, void** o) { (void)u; (void)i; if (o) *o = 0; return (int32_t)0x80004002u; }
int32_t illvm_pal_com_add_ref(void* u) { (void)u; return 0; }
int32_t illvm_pal_com_release(void* u) { (void)u; return 0; }
int32_t illvm_pal_com_initialize(uint32_t c) { (void)c; return (int32_t)0x80004001u; }
void illvm_pal_com_uninitialize(void) {}
int32_t illvm_pal_com_create_instance(const void* clsid, uint32_t ctx, const void* iid, void** o) { (void)clsid; (void)ctx; (void)iid; if (o) *o = 0; return (int32_t)0x80004001u; }
void* illvm_pal_com_task_mem_alloc(size_t cb) { return illvm_pal_alloc(cb); }
void* illvm_pal_com_task_mem_realloc(void* pv, size_t cb) { return (void)pv; return illvm_pal_alloc(cb); }
void illvm_pal_com_task_mem_free(void* pv) { illvm_pal_free(pv); }
void* illvm_pal_com_bstr_alloc(const uint16_t* s, int32_t l) { (void)s; (void)l; return 0; }
void illvm_pal_com_bstr_free(void* b) { (void)b; }
int32_t illvm_pal_com_bstr_len(void* b) { (void)b; return 0; }
int32_t illvm_pal_winrt_init(int32_t t) { (void)t; return (int32_t)0x80004001u; }
void illvm_pal_winrt_uninit(void) {}
int32_t illvm_pal_winrt_hstring_create(const uint16_t* c, int32_t l, void** o) { (void)c; (void)l; if (o) *o = 0; return (int32_t)0x80004001u; }
int32_t illvm_pal_winrt_hstring_delete(void* h) { (void)h; return (int32_t)0x80004001u; }
const uint16_t* illvm_pal_winrt_hstring_buffer(void* h, int32_t* l) { (void)h; if (l) *l = 0; return 0; }
int32_t illvm_pal_winrt_get_activation_factory(void* h, const void* i, void** o) { (void)h; (void)i; if (o) *o = 0; return (int32_t)0x80004001u; }
int32_t illvm_pal_winrt_activate_instance(void* h, void** o) { (void)h; if (o) *o = 0; return (int32_t)0x80004001u; }
