/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 扩展 PAL 符号
 * 包含：getentropy CSPRNG、mmap MMF、statfs64 Drive、kqueue EVFILT_VNODE FSW、
 *       Marshal、NLS/Unicode、Socket Poll、Process Pipe/Enum、NetInfo、StackTrace、Crypto/TLS/HTTP/WS 兼容桩。
 * 约束：绝对零 CRT。
 */
#include "illvm/pal.h"
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "darwin_syscall.h"

/* ==================== CSPRNG（Darwin getentropy = 500） ==================== */

int32_t illvm_crypto_random_bytes(IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!buffer || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    if (count == 0) return 1;
    uint8_t* dst = (uint8_t*)(buffer + 1) + offset;
    int32_t done = 0;
    while (done < count) {
        int32_t chunk = count - done;
        if (chunk > 256) chunk = 256; /* Darwin getentropy 单次最大 256 字节 */
        int64_t r = illvm_darwin_syscall2(
            DARWIN_SYS_getentropy, (int64_t)(uintptr_t)(dst + done), (int64_t)chunk);
        if (r < 0) return 0;
        done += chunk;
    }
    return 1;
}

/* ==================== MemoryMappedFile（mmap / munmap / msync） ==================== */

typedef struct DarwinMmfHandle {
    int32_t fd;
    int32_t owns_fd;
    int64_t capacity;
    int32_t read_only;
} DarwinMmfHandle;

typedef struct DarwinMmfView {
    void*  addr;
    size_t size;
} DarwinMmfView;

#define DARWIN_MAX_MMF_VIEWS 128
static DarwinMmfView g_mmf_views[DARWIN_MAX_MMF_VIEWS];

void* illvm_mmf_create(void* fileHandle, int64_t capacity, int32_t readOnly, IllvmString* mapName) {
    (void)mapName;
    DarwinMmfHandle* h = (DarwinMmfHandle*)illvm_pal_alloc_zero(sizeof(DarwinMmfHandle));
    if (!h) return (void*)0;
    h->fd = darwin_handle_to_fd(fileHandle);
    h->owns_fd = 0;
    h->capacity = capacity;
    h->read_only = readOnly ? 1 : 0;
    if (h->fd >= 0 && capacity > 0 && !readOnly) {
        DarwinStat64 st;
        if (illvm_darwin_syscall2(DARWIN_SYS_fstat64, h->fd, (int64_t)(uintptr_t)&st) == 0 && st.st_size < capacity) {
            illvm_darwin_syscall2(DARWIN_SYS_ftruncate, h->fd, capacity);
        }
    }
    return h;
}

void* illvm_mmf_open(IllvmString* mapName, int32_t readOnly) {
    if (!mapName || mapName->length <= 0) return (void*)0;
    char path[DARWIN_MAXPATHLEN];
    int32_t n = darwin_utf16_to_utf8(mapName->data, mapName->length, path, (int32_t)sizeof(path));
    if (n <= 0) return (void*)0;
    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)path, readOnly ? DARWIN_O_RDONLY : DARWIN_O_RDWR, 0);
    if (fd < 0) return (void*)0;
    DarwinStat64 st;
    darwin_memset(&st, 0, sizeof(st));
    illvm_darwin_syscall2(DARWIN_SYS_fstat64, fd, (int64_t)(uintptr_t)&st);
    DarwinMmfHandle* h = (DarwinMmfHandle*)illvm_pal_alloc_zero(sizeof(DarwinMmfHandle));
    if (!h) {
        illvm_darwin_syscall1(DARWIN_SYS_close, fd);
        return (void*)0;
    }
    h->fd = (int32_t)fd;
    h->owns_fd = 1;
    h->capacity = st.st_size;
    h->read_only = readOnly ? 1 : 0;
    return h;
}

void* illvm_mmf_map_view(void* mapHandle, int64_t offset, int64_t size, int32_t readOnly) {
    if (!mapHandle) return (void*)0;
    DarwinMmfHandle* h = (DarwinMmfHandle*)mapHandle;
    int64_t map_size = (size > 0) ? size : (h->capacity > 0 ? h->capacity : 16384);
    int32_t prot = (readOnly || h->read_only) ? DARWIN_PROT_READ : (DARWIN_PROT_READ | DARWIN_PROT_WRITE);
    int32_t flags = (h->fd >= 0) ? DARWIN_MAP_SHARED : (DARWIN_MAP_PRIVATE | DARWIN_MAP_ANON);
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_mmap, 0, map_size, prot, flags, h->fd, offset);
    if (r < 0) return (void*)0;
    void* ptr = (void*)(uintptr_t)r;
    for (int32_t i = 0; i < DARWIN_MAX_MMF_VIEWS; i++) {
        if (!g_mmf_views[i].addr) {
            g_mmf_views[i].addr = ptr;
            g_mmf_views[i].size = (size_t)map_size;
            break;
        }
    }
    return ptr;
}

void illvm_mmf_unmap_view(void* viewPtr) {
    if (!viewPtr) return;
    size_t sz = 0;
    for (int32_t i = 0; i < DARWIN_MAX_MMF_VIEWS; i++) {
        if (g_mmf_views[i].addr == viewPtr) {
            sz = g_mmf_views[i].size;
            g_mmf_views[i].addr = (void*)0;
            g_mmf_views[i].size = 0;
            break;
        }
    }
    if (sz > 0) illvm_darwin_syscall2(DARWIN_SYS_munmap, (int64_t)(uintptr_t)viewPtr, (int64_t)sz);
}

void illvm_mmf_flush_view(void* viewPtr, int64_t size) {
    if (!viewPtr || size <= 0) return;
    illvm_darwin_syscall3(DARWIN_SYS_msync, (int64_t)(uintptr_t)viewPtr, size, DARWIN_MS_SYNC);
}

void illvm_mmf_read_bytes(void* viewPtr, int64_t position, IllvmArray* dst, int32_t offset, int32_t count) {
    if (!viewPtr || !dst || count <= 0 || offset < 0 || offset + count > dst->length) return;
    darwin_memcpy((uint8_t*)(dst + 1) + offset, (const uint8_t*)viewPtr + position, (size_t)count);
}

void illvm_mmf_write_bytes(void* viewPtr, int64_t position, IllvmArray* src, int32_t offset, int32_t count) {
    if (!viewPtr || !src || count <= 0 || offset < 0 || offset + count > src->length) return;
    darwin_memcpy((uint8_t*)viewPtr + position, (const uint8_t*)(src + 1) + offset, (size_t)count);
}

void illvm_sysio_close_handle(void* h) {
    if (!h) return;
    DarwinMmfHandle* mmf = (DarwinMmfHandle*)h;
    if (mmf->owns_fd && mmf->fd >= 0) {
        illvm_darwin_syscall1(DARWIN_SYS_close, mmf->fd);
    }
    illvm_pal_free(mmf);
}

/* ==================== NamedPipe 兼容接口 ==================== */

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
int32_t illvm_pipe_read(void* hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!hPipe || !buf || count <= 0 || offset < 0 || offset + count > buf->length) return 0;
    return illvm_pal_fs_read(hPipe, (uint8_t*)(buf + 1) + offset, count);
}
int32_t illvm_pipe_write(void* hPipe, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!hPipe || !buf || count <= 0 || offset < 0 || offset + count > buf->length) return 0;
    return illvm_pal_fs_write(hPipe, (const uint8_t*)(buf + 1) + offset, count);
}
void illvm_pipe_flush(void* hPipe) {
    illvm_pal_fs_flush(hPipe);
}

/* ==================== DriveInfo（statfs64） ==================== */

int32_t illvm_drive_get_mask(void) {
    return 1; /* 根目录 "/" */
}

int32_t illvm_drive_get_type(IllvmString* rootPath) {
    (void)rootPath;
    return 3; /* DriveType.Fixed */
}

int32_t illvm_drive_get_space(IllvmString* rootPath, int64_t* outAvail, int64_t* outTotal, int64_t* outFree) {
    char p[DARWIN_MAXPATHLEN];
    if (rootPath && rootPath->length > 0) {
        darwin_utf16_to_utf8(rootPath->data, rootPath->length, p, (int32_t)sizeof(p));
    } else {
        p[0] = '/'; p[1] = '\0';
    }
    DarwinStatfs64 sfs;
    darwin_memset(&sfs, 0, sizeof(sfs));
    if (illvm_darwin_syscall2(DARWIN_SYS_statfs64, (int64_t)(uintptr_t)p, (int64_t)(uintptr_t)&sfs) < 0) {
        return 0;
    }
    uint64_t bsz = (uint64_t)sfs.f_bsize;
    if (outAvail) *outAvail = (int64_t)(sfs.f_bavail * bsz);
    if (outTotal) *outTotal = (int64_t)(sfs.f_blocks * bsz);
    if (outFree)  *outFree  = (int64_t)(sfs.f_bfree * bsz);
    return 1;
}

/* ==================== FileSystemWatcher（kqueue EVFILT_VNODE） ==================== */

#define DARWIN_FSW_CANCEL_IDENT 0x46535743414E43ULL

typedef struct DarwinFswContext {
    int32_t dir_fd;
    int32_t kq;
    int32_t cancelled;
} DarwinFswContext;

void* illvm_fsw_open(IllvmString* dirPath) {
    if (!dirPath || dirPath->length <= 0) return (void*)0;
    char p[DARWIN_MAXPATHLEN];
    if (darwin_utf16_to_utf8(dirPath->data, dirPath->length, p, (int32_t)sizeof(p)) <= 0) return (void*)0;

    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)p, DARWIN_O_EVTONLY, 0);
    if (fd < 0) {
        fd = illvm_darwin_syscall3(
            DARWIN_SYS_open, (int64_t)(uintptr_t)p, DARWIN_O_RDONLY | DARWIN_O_DIRECTORY, 0);
    }
    if (fd < 0) return (void*)0;

    int64_t kq = illvm_darwin_syscall0(DARWIN_SYS_kqueue);
    if (kq < 0) {
        illvm_darwin_syscall1(DARWIN_SYS_close, fd);
        return (void*)0;
    }

    DarwinFswContext* ctx = (DarwinFswContext*)illvm_pal_alloc_zero(sizeof(DarwinFswContext));
    if (!ctx) {
        illvm_darwin_syscall1(DARWIN_SYS_close, kq);
        illvm_darwin_syscall1(DARWIN_SYS_close, fd);
        return (void*)0;
    }
    ctx->dir_fd = (int32_t)fd;
    ctx->kq = (int32_t)kq;

    DarwinKevent ev[2];
    darwin_memset(ev, 0, sizeof(ev));
    ev[0].ident = (uint64_t)ctx->dir_fd;
    ev[0].filter = DARWIN_EVFILT_VNODE;
    ev[0].flags = DARWIN_EV_ADD | DARWIN_EV_CLEAR;
    ev[0].fflags = DARWIN_NOTE_WRITE | DARWIN_NOTE_DELETE | DARWIN_NOTE_EXTEND
                 | DARWIN_NOTE_ATTRIB | DARWIN_NOTE_RENAME | DARWIN_NOTE_LINK;

    ev[1].ident = DARWIN_FSW_CANCEL_IDENT;
    ev[1].filter = DARWIN_EVFILT_USER;
    ev[1].flags = DARWIN_EV_ADD | DARWIN_EV_CLEAR;

    illvm_darwin_syscall6(DARWIN_SYS_kevent, ctx->kq, (int64_t)(uintptr_t)ev, 2, 0, 0, 0);
    return ctx;
}

int32_t illvm_fsw_read(void* handle, IllvmArray* buffer, int32_t includeSubdirs, int32_t notifyFilter) {
    (void)includeSubdirs;
    (void)notifyFilter;
    if (!handle || !buffer || buffer->length < 16) return -1;
    DarwinFswContext* ctx = (DarwinFswContext*)handle;
    if (__atomic_load_n(&ctx->cancelled, __ATOMIC_ACQUIRE)) return 0;

    DarwinKevent out;
    darwin_memset(&out, 0, sizeof(out));
    int64_t n = illvm_darwin_syscall6(
        DARWIN_SYS_kevent, ctx->kq, 0, 0, (int64_t)(uintptr_t)&out, 1, 0);
    if (n <= 0) return -1;
    if (out.filter == DARWIN_EVFILT_USER || __atomic_load_n(&ctx->cancelled, __ATOMIC_ACQUIRE)) {
        return 0;
    }

    /* 写入与 FILE_NOTIFY_INFORMATION 兼容的最小事件记录（NextEntryOffset=0, Action=3 Modified, FileName="."） */
    uint8_t* dst = (uint8_t*)(buffer + 1);
    uint32_t next_off = 0;
    uint32_t action = 3u;
    if (out.fflags & DARWIN_NOTE_DELETE) action = 2u;
    else if (out.fflags & DARWIN_NOTE_RENAME) action = 5u;
    uint32_t name_bytes = 2u;
    uint16_t dot = (uint16_t)'.';
    darwin_memcpy(dst + 0, &next_off, 4);
    darwin_memcpy(dst + 4, &action, 4);
    darwin_memcpy(dst + 8, &name_bytes, 4);
    darwin_memcpy(dst + 12, &dot, 2);
    return 14;
}

void illvm_fsw_cancel(void* handle) {
    if (!handle) return;
    DarwinFswContext* ctx = (DarwinFswContext*)handle;
    __atomic_store_n(&ctx->cancelled, 1, __ATOMIC_RELEASE);
    DarwinKevent ev;
    darwin_memset(&ev, 0, sizeof(ev));
    ev.ident = DARWIN_FSW_CANCEL_IDENT;
    ev.filter = DARWIN_EVFILT_USER;
    ev.fflags = DARWIN_NOTE_TRIGGER;
    illvm_darwin_syscall6(DARWIN_SYS_kevent, ctx->kq, (int64_t)(uintptr_t)&ev, 1, 0, 0, 0);
}

void illvm_fsw_close(void* handle) {
    if (!handle) return;
    DarwinFswContext* ctx = (DarwinFswContext*)handle;
    if (ctx->kq >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, ctx->kq);
    if (ctx->dir_fd >= 0) illvm_darwin_syscall1(DARWIN_SYS_close, ctx->dir_fd);
    illvm_pal_free(ctx);
}

IllvmString* illvm_fsw_decode_name(IllvmArray* buffer, int32_t byteOffset, int32_t byteLength) {
    if (!buffer || byteOffset < 0 || byteLength <= 0 || byteOffset + byteLength > buffer->length) {
        return illvm_string_alloc(0);
    }
    const uint16_t* src = (const uint16_t*)((const uint8_t*)(buffer + 1) + byteOffset);
    return illvm_string_from_utf16(src, byteLength / 2);
}

/* ==================== Marshal 封送 ==================== */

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
    return illvm_marshal_utf8_to_str(a);
}

IllvmString* illvm_marshal_ansi_to_str_len(const char* a, int32_t byte_len) {
    if (!a || byte_len <= 0) return illvm_string_alloc(0);
    return illvm_string_from_utf8(a, byte_len);
}

uint16_t* illvm_marshal_sb_alloc_utf16(IllvmString* initial, int32_t cap) {
    int32_t init_len = initial ? initial->length : 0;
    int32_t total = (cap > init_len) ? cap : init_len;
    if (total < 1) total = 1;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc_zero((size_t)(total + 1) * sizeof(uint16_t));
    if (!buf) return (uint16_t*)0;
    if (initial && init_len > 0) {
        darwin_memcpy(buf, initial->data, (size_t)init_len * sizeof(uint16_t));
    }
    buf[init_len] = 0;
    return buf;
}

char* illvm_marshal_sb_alloc_utf8(IllvmString* initial, int32_t cap) {
    int32_t init_bytes = 0;
    if (initial && initial->length > 0) {
        init_bytes = darwin_utf16_to_utf8(initial->data, initial->length, (char*)0, 0);
    }
    int32_t cap_bytes = (cap > 0) ? (cap * 4) : 4;
    int32_t total = (cap_bytes > init_bytes) ? cap_bytes : init_bytes;
    char* buf = (char*)illvm_pal_alloc_zero((size_t)total + 1);
    if (!buf) return (char*)0;
    if (initial && initial->length > 0 && init_bytes > 0) {
        darwin_utf16_to_utf8(initial->data, initial->length, buf, total + 1);
    }
    return buf;
}

char* illvm_marshal_sb_alloc_ansi(IllvmString* initial, int32_t cap) {
    return illvm_marshal_sb_alloc_utf8(initial, cap);
}

void illvm_marshal_free(void* p) {
    illvm_pal_free(p);
}

/* ==================== NLS / Unicode 大小写与比较 ==================== */

static uint16_t simple_to_upper(uint16_t ch) {
    if (ch >= 'a' && ch <= 'z') return (uint16_t)(ch - 'a' + 'A');
    if (ch >= 0x00E0u && ch <= 0x00F6u) return (uint16_t)(ch - 32u);
    if (ch >= 0x00F8u && ch <= 0x00FEu) return (uint16_t)(ch - 32u);
    return ch;
}

static uint16_t simple_to_lower(uint16_t ch) {
    if (ch >= 'A' && ch <= 'Z') return (uint16_t)(ch - 'A' + 'a');
    if (ch >= 0x00C0u && ch <= 0x00D6u) return (uint16_t)(ch + 32u);
    if (ch >= 0x00D8u && ch <= 0x00DEu) return (uint16_t)(ch + 32u);
    return ch;
}

uint16_t illvm_pal_nls_change_case_char(uint16_t ch, int32_t to_upper, const uint16_t* locale) {
    (void)locale;
    return to_upper ? simple_to_upper(ch) : simple_to_lower(ch);
}

int32_t illvm_pal_nls_change_case(
    const uint16_t* locale, int32_t to_upper, int32_t linguistic,
    const uint16_t* src, int32_t src_len, uint16_t* dst, int32_t dst_cap)
{
    (void)locale; (void)linguistic;
    if (!src || src_len <= 0) return 0;
    if (!dst || dst_cap <= 0) return src_len;
    int32_t n = (src_len < dst_cap) ? src_len : dst_cap;
    for (int32_t i = 0; i < n; i++) {
        dst[i] = to_upper ? simple_to_upper(src[i]) : simple_to_lower(src[i]);
    }
    return n;
}

int32_t illvm_pal_nls_compare_ordinal(
    const uint16_t* s1, int32_t len1, const uint16_t* s2, int32_t len2, int32_t ignore_case)
{
    int32_t min_len = (len1 < len2) ? len1 : len2;
    for (int32_t i = 0; i < min_len; i++) {
        uint16_t c1 = s1 ? s1[i] : 0;
        uint16_t c2 = s2 ? s2[i] : 0;
        if (ignore_case) {
            c1 = simple_to_upper(c1);
            c2 = simple_to_upper(c2);
        }
        if (c1 != c2) return (int32_t)c1 - (int32_t)c2;
    }
    return len1 - len2;
}

int32_t illvm_pal_nls_compare_string(
    const uint16_t* locale, uint32_t cmp_flags,
    const uint16_t* s1, int32_t len1, const uint16_t* s2, int32_t len2)
{
    (void)locale;
    int32_t ignore_case = (cmp_flags & 1u) ? 1 : 0;
    return illvm_pal_nls_compare_ordinal(s1, len1, s2, len2, ignore_case);
}

int32_t illvm_pal_is_normalized_string(const uint16_t* src, int32_t src_len, int32_t form) {
    (void)src; (void)src_len; (void)form;
    return 1;
}

int32_t illvm_pal_normalize_string(
    int32_t form, const uint16_t* src, int32_t src_len, uint16_t* dst, int32_t dst_len)
{
    (void)form;
    if (!src || src_len <= 0) return 0;
    if (!dst || dst_len <= 0) return src_len;
    int32_t n = (src_len < dst_len) ? src_len : dst_len;
    darwin_memcpy(dst, src, (size_t)n * sizeof(uint16_t));
    return n;
}

IllvmString* illvm_nls_enum_locales(int32_t flags) {
    (void)flags;
    return illvm_string_from_utf8("en-US", 5);
}

IllvmString* illvm_tz_enum_system_timezones(void) {
    return illvm_string_from_utf8("UTC", 3);
}

/* ==================== Socket Poll / Select / Available ==================== */

int32_t illvm_sock_poll(int64_t sockHandle, int32_t microSeconds, int32_t mode) {
    if (sockHandle < 0) return 0;
    DarwinPollfd pfd;
    pfd.fd = (int32_t)sockHandle;
    pfd.events = (mode == 0) ? DARWIN_POLLIN : ((mode == 1) ? DARWIN_POLLOUT : DARWIN_POLLPRI);
    pfd.revents = 0;
    int32_t timeout_ms = (microSeconds < 0) ? -1 : (microSeconds / 1000);
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_poll, (int64_t)(uintptr_t)&pfd, 1, timeout_ms);
    if (r <= 0) return 0;
    if (mode == 2) return (pfd.revents & (DARWIN_POLLERR | DARWIN_POLLHUP | DARWIN_POLLNVAL)) ? 1 : 0;
    return (pfd.revents & pfd.events) ? 1 : 0;
}

int32_t illvm_sock_available(int64_t sockHandle) {
    if (sockHandle < 0) return 0;
    int32_t avail = 0;
    int64_t r = illvm_darwin_syscall3(
        DARWIN_SYS_ioctl, sockHandle, (int64_t)DARWIN_FIONREAD, (int64_t)(uintptr_t)&avail);
    return (r == 0 && avail > 0) ? avail : 0;
}

int32_t illvm_sock_last_error(void) {
    return illvm_pal_sock_last_error();
}

int32_t illvm_sock_get_opt_int(int64_t sockHandle, int32_t level, int32_t optname, int32_t* outVal) {
    if (sockHandle < 0 || !outVal) return 0;
    int32_t val = 0;
    uint32_t len = (uint32_t)sizeof(val);
    int64_t r = illvm_darwin_syscall5(
        DARWIN_SYS_getsockopt, sockHandle, level, optname,
        (int64_t)(uintptr_t)&val, (int64_t)(uintptr_t)&len);
    if (r < 0) return 0;
    *outVal = val;
    return 1;
}

int32_t illvm_sock_select_multi(
    IllvmArray* readHandlesArr, int32_t readCount, IllvmArray* readReadyArr,
    IllvmArray* writeHandlesArr, int32_t writeCount, IllvmArray* writeReadyArr,
    IllvmArray* errorHandlesArr, int32_t errorCount, IllvmArray* errorReadyArr,
    int32_t microSeconds)
{
    int32_t total = (readCount > 0 ? readCount : 0)
                  + (writeCount > 0 ? writeCount : 0)
                  + (errorCount > 0 ? errorCount : 0);
    if (total <= 0) return 0;
    DarwinPollfd* pfds = (DarwinPollfd*)illvm_pal_alloc_zero((size_t)total * sizeof(DarwinPollfd));
    if (!pfds) return -1;

    int32_t idx = 0;
    const int64_t* r_arr = readHandlesArr ? (const int64_t*)(readHandlesArr + 1) : (const int64_t*)0;
    const int64_t* w_arr = writeHandlesArr ? (const int64_t*)(writeHandlesArr + 1) : (const int64_t*)0;
    const int64_t* e_arr = errorHandlesArr ? (const int64_t*)(errorHandlesArr + 1) : (const int64_t*)0;

    for (int32_t i = 0; i < readCount && r_arr; i++) {
        pfds[idx].fd = (int32_t)r_arr[i];
        pfds[idx].events = DARWIN_POLLIN;
        idx++;
    }
    for (int32_t i = 0; i < writeCount && w_arr; i++) {
        pfds[idx].fd = (int32_t)w_arr[i];
        pfds[idx].events = DARWIN_POLLOUT;
        idx++;
    }
    for (int32_t i = 0; i < errorCount && e_arr; i++) {
        pfds[idx].fd = (int32_t)e_arr[i];
        pfds[idx].events = DARWIN_POLLPRI;
        idx++;
    }

    int32_t timeout_ms = (microSeconds < 0) ? -1 : (microSeconds / 1000);
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_poll, (int64_t)(uintptr_t)pfds, idx, timeout_ms);
    int32_t ready_total = 0;
    if (r > 0) {
        int32_t pos = 0;
        int32_t* rr = readReadyArr ? (int32_t*)(readReadyArr + 1) : (int32_t*)0;
        int32_t* wr = writeReadyArr ? (int32_t*)(writeReadyArr + 1) : (int32_t*)0;
        int32_t* er = errorReadyArr ? (int32_t*)(errorReadyArr + 1) : (int32_t*)0;
        for (int32_t i = 0; i < readCount; i++, pos++) {
            int32_t hit = (pfds[pos].revents & (DARWIN_POLLIN | DARWIN_POLLHUP)) ? 1 : 0;
            if (rr) rr[i] = hit;
            ready_total += hit;
        }
        for (int32_t i = 0; i < writeCount; i++, pos++) {
            int32_t hit = (pfds[pos].revents & DARWIN_POLLOUT) ? 1 : 0;
            if (wr) wr[i] = hit;
            ready_total += hit;
        }
        for (int32_t i = 0; i < errorCount; i++, pos++) {
            int32_t hit = (pfds[pos].revents & (DARWIN_POLLERR | DARWIN_POLLHUP | DARWIN_POLLNVAL)) ? 1 : 0;
            if (er) er[i] = hit;
            ready_total += hit;
        }
    }
    illvm_pal_free(pfds);
    return (r < 0) ? -1 : ready_total;
}

IllvmString* illvm_dns_query_records(IllvmString* name, int32_t recordType) {
    (void)name; (void)recordType;
    return illvm_string_alloc(0);
}

/* ==================== 重定向子进程管道（fork + pipe + dup2 + execve） ==================== */

void* illvm_process_start_redirected(
    IllvmString* cmdLine, IllvmString* workingDir,
    int32_t redirectIn, int32_t redirectOut, int32_t redirectErr,
    int32_t* outPid, void** outStdinWrite, void** outStdoutRead, void** outStderrRead)
{
    if (outPid) *outPid = 0;
    if (outStdinWrite) *outStdinWrite = (void*)0;
    if (outStdoutRead) *outStdoutRead = (void*)0;
    if (outStderrRead) *outStderrRead = (void*)0;
    if (!cmdLine || cmdLine->length <= 0) return (void*)0;

    int32_t in_p[2] = { -1, -1 };
    int32_t out_p[2] = { -1, -1 };
    int32_t err_p[2] = { -1, -1 };

    if (redirectIn && illvm_darwin_pipe(in_p) < 0) return (void*)0;
    if (redirectOut && illvm_darwin_pipe(out_p) < 0) {
        if (redirectIn) { illvm_darwin_syscall1(DARWIN_SYS_close, in_p[0]); illvm_darwin_syscall1(DARWIN_SYS_close, in_p[1]); }
        return (void*)0;
    }
    if (redirectErr && illvm_darwin_pipe(err_p) < 0) {
        if (redirectIn) { illvm_darwin_syscall1(DARWIN_SYS_close, in_p[0]); illvm_darwin_syscall1(DARWIN_SYS_close, in_p[1]); }
        if (redirectOut) { illvm_darwin_syscall1(DARWIN_SYS_close, out_p[0]); illvm_darwin_syscall1(DARWIN_SYS_close, out_p[1]); }
        return (void*)0;
    }

    int32_t clen = darwin_utf16_to_utf8(cmdLine->data, cmdLine->length, (char*)0, 0);
    char* cmd_u8 = (char*)illvm_pal_alloc((size_t)clen + 1);
    if (!cmd_u8) return (void*)0;
    darwin_utf16_to_utf8(cmdLine->data, cmdLine->length, cmd_u8, clen + 1);

    char wd_u8[DARWIN_MAXPATHLEN];
    int32_t has_wd = 0;
    if (workingDir && workingDir->length > 0) {
        if (darwin_utf16_to_utf8(workingDir->data, workingDir->length, wd_u8, (int32_t)sizeof(wd_u8)) > 0) {
            has_wd = 1;
        }
    }

    int64_t pid = illvm_darwin_fork();
    if (pid == 0) {
        if (redirectIn)  { illvm_darwin_syscall2(DARWIN_SYS_dup2, in_p[0], 0);  illvm_darwin_syscall1(DARWIN_SYS_close, in_p[0]);  illvm_darwin_syscall1(DARWIN_SYS_close, in_p[1]); }
        if (redirectOut) { illvm_darwin_syscall2(DARWIN_SYS_dup2, out_p[1], 1); illvm_darwin_syscall1(DARWIN_SYS_close, out_p[0]); illvm_darwin_syscall1(DARWIN_SYS_close, out_p[1]); }
        if (redirectErr) { illvm_darwin_syscall2(DARWIN_SYS_dup2, err_p[1], 2); illvm_darwin_syscall1(DARWIN_SYS_close, err_p[0]); illvm_darwin_syscall1(DARWIN_SYS_close, err_p[1]); }
        if (has_wd) illvm_darwin_syscall1(DARWIN_SYS_chdir, (int64_t)(uintptr_t)wd_u8);
        char* argv[4] = { (char*)"/bin/sh", (char*)"-c", cmd_u8, (char*)0 };
        char* envp[1] = { (char*)0 };
        illvm_darwin_syscall3(DARWIN_SYS_execve, (int64_t)(uintptr_t)"/bin/sh", (int64_t)(uintptr_t)argv, (int64_t)(uintptr_t)envp);
        illvm_darwin_syscall1(DARWIN_SYS_exit, 127);
    }

    illvm_pal_free(cmd_u8);
    if (pid < 0) return (void*)0;

    if (redirectIn)  { illvm_darwin_syscall1(DARWIN_SYS_close, in_p[0]);  if (outStdinWrite) *outStdinWrite = darwin_fd_to_handle(in_p[1]); }
    if (redirectOut) { illvm_darwin_syscall1(DARWIN_SYS_close, out_p[1]); if (outStdoutRead) *outStdoutRead = darwin_fd_to_handle(out_p[0]); }
    if (redirectErr) { illvm_darwin_syscall1(DARWIN_SYS_close, err_p[1]); if (outStderrRead) *outStderrRead = darwin_fd_to_handle(err_p[0]); }
    if (outPid) *outPid = (int32_t)pid;
    return (void*)(intptr_t)pid;
}

int32_t illvm_proc_pipe_read(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || !buf || count <= 0 || offset < 0 || offset + count > buf->length) return 0;
    return illvm_pal_fs_read(handle, (uint8_t*)(buf + 1) + offset, count);
}

int32_t illvm_proc_pipe_write(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || !buf || count <= 0 || offset < 0 || offset + count > buf->length) return 0;
    return illvm_pal_fs_write(handle, (const uint8_t*)(buf + 1) + offset, count);
}

void illvm_proc_pipe_close(void* handle) {
    illvm_pal_fs_close(handle);
}

/* ==================== 进程/线程/网络信息/栈追踪/高级加密与网络协议兼容实现 ==================== */

void         illvm_proc_enum_free(int64_t snapHandle) { (void)snapHandle; }
int64_t      illvm_proc_enum_create(void) { return 0; }
int32_t      illvm_proc_enum_count(int64_t snapHandle) { (void)snapHandle; return 0; }
int32_t      illvm_proc_enum_get_pid(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
IllvmString* illvm_proc_enum_get_name(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return illvm_string_alloc(0); }
int32_t      illvm_proc_get_memory(int32_t pid, int64_t* outWorkingSet, int64_t* outPrivateBytes, int64_t* outPeakWorkingSet) {
    (void)pid;
    if (outWorkingSet) *outWorkingSet = 0;
    if (outPrivateBytes) *outPrivateBytes = 0;
    if (outPeakWorkingSet) *outPeakWorkingSet = 0;
    return 0;
}
int32_t      illvm_proc_get_times(int32_t pid, int64_t* outStartTicksUtc, int64_t* outTotalCpuTicks) {
    (void)pid;
    if (outStartTicksUtc) *outStartTicksUtc = 0;
    if (outTotalCpuTicks) *outTotalCpuTicks = 0;
    return 0;
}
void         illvm_proc_threads_free(int64_t snapHandle) { (void)snapHandle; }
int64_t      illvm_proc_threads_create(int32_t pid) { (void)pid; return 0; }
int32_t      illvm_proc_threads_count(int64_t snapHandle) { (void)snapHandle; return 0; }
int32_t      illvm_proc_threads_get_tid(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
int32_t      illvm_proc_threads_get_priority(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
void         illvm_proc_modules_free(int64_t snapHandle) { (void)snapHandle; }
int64_t      illvm_proc_modules_create(int32_t pid) { (void)pid; return 0; }
int32_t      illvm_proc_modules_count(int64_t snapHandle) { (void)snapHandle; return 0; }
int64_t      illvm_proc_modules_get_base(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
int32_t      illvm_proc_modules_get_size(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return 0; }
IllvmString* illvm_proc_modules_get_name(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return illvm_string_alloc(0); }
IllvmString* illvm_proc_modules_get_path(int64_t snapHandle, int32_t idx) { (void)snapHandle; (void)idx; return illvm_string_alloc(0); }
int32_t      illvm_proc_get_priority_class(int32_t pid) { (void)pid; return 0x20; }
int32_t      illvm_proc_set_priority_class(int32_t pid, int32_t priClass) { (void)pid; (void)priClass; return 0; }
int64_t      illvm_proc_get_affinity(int32_t pid) { (void)pid; return 1; }
int32_t      illvm_proc_set_affinity(int32_t pid, int64_t mask) { (void)pid; (void)mask; return 0; }
int32_t      illvm_thread_set_priority(void* hThread, int32_t managedPriority) { (void)hThread; (void)managedPriority; return 1; }
int32_t      illvm_thread_get_current_processor_id(void) { return 0; }

void*        illvm_netinfo_create_snapshot(void) { return (void*)0; }
void         illvm_netinfo_free_snapshot(void* snapshot) { (void)snapshot; }
int32_t      illvm_netinfo_get_count(void* snapshot) { (void)snapshot; return 0; }
IllvmString* illvm_netinfo_get_id(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
IllvmString* illvm_netinfo_get_name(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
IllvmString* illvm_netinfo_get_description(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_string_alloc(0); }
int32_t      illvm_netinfo_get_oper_status(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
int32_t      illvm_netinfo_get_if_type(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
int64_t      illvm_netinfo_get_speed(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
IllvmArray*  illvm_netinfo_get_mac(void* snapshot, int32_t index) { (void)snapshot; (void)index; return illvm_array_alloc(0, 1, 0); }
int32_t      illvm_netinfo_get_ipv4_count(void* snapshot, int32_t index) { (void)snapshot; (void)index; return 0; }
uint32_t     illvm_netinfo_get_ipv4_at(void* snapshot, int32_t index, int32_t addrIndex) { (void)snapshot; (void)index; (void)addrIndex; return 0; }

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

int64_t illvm_rsa_generate_key(int32_t key_size_bits) { (void)key_size_bits; return 0; }
void    illvm_rsa_destroy_key(int64_t key_handle) { (void)key_handle; }
int32_t illvm_rsa_encrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) {
    (void)key_handle; (void)data; (void)padding_mode; (void)out_buf; return -1;
}
int32_t illvm_rsa_decrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) {
    (void)key_handle; (void)data; (void)padding_mode; (void)out_buf; return -1;
}
int32_t illvm_rsa_sign_hash(int64_t key_handle, IllvmArray* hash, int32_t hash_alg_id, int32_t padding_mode, IllvmArray* out_sig) {
    (void)key_handle; (void)hash; (void)hash_alg_id; (void)padding_mode; (void)out_sig; return -1;
}
int32_t illvm_rsa_verify_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* signature, int32_t hash_alg_id, int32_t padding_mode) {
    (void)key_handle; (void)hash; (void)signature; (void)hash_alg_id; (void)padding_mode; return 0;
}
int32_t illvm_rsa_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) {
    (void)key_handle; (void)include_private; (void)out_blob; return -1;
}
int64_t illvm_rsa_import_blob(IllvmArray* blob, int32_t blob_type) {
    (void)blob; (void)blob_type; return 0;
}

int64_t illvm_ecc_generate_key(int32_t kind, int32_t curve_id) { (void)kind; (void)curve_id; return 0; }
void    illvm_ecc_destroy_key(int64_t key_handle) { (void)key_handle; }
int32_t illvm_ecdsa_sign_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* out_sig) {
    (void)key_handle; (void)hash; (void)out_sig; return -1;
}
int32_t illvm_ecdsa_verify_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* signature) {
    (void)key_handle; (void)hash; (void)signature; return 0;
}
int32_t illvm_ecc_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) {
    (void)key_handle; (void)include_private; (void)out_blob; return -1;
}
int64_t illvm_ecc_import_blob(int32_t kind, int32_t curve_id, IllvmArray* blob, int32_t is_private) {
    (void)kind; (void)curve_id; (void)blob; (void)is_private; return 0;
}
int32_t illvm_ecdh_derive_key_from_hash(
    int64_t priv_key_handle, int64_t pub_key_handle, int32_t hash_alg_id,
    IllvmArray* secret_prepend, IllvmArray* secret_append, IllvmArray* out_key)
{
    (void)priv_key_handle; (void)pub_key_handle; (void)hash_alg_id;
    (void)secret_prepend; (void)secret_append; (void)out_key;
    return -1;
}

int64_t      illvm_x509_create_context(IllvmArray* derBytes) { (void)derBytes; return 0; }
void         illvm_x509_free_context(int64_t ctx) { (void)ctx; }
IllvmString* illvm_x509_get_name(int64_t ctx, int32_t isIssuer) { (void)ctx; (void)isIssuer; return illvm_string_alloc(0); }
int32_t      illvm_x509_get_info(int64_t ctx, int32_t* outVersion, int64_t* outNotBeforeTicks, int64_t* outNotAfterTicks) {
    (void)ctx; (void)outVersion; (void)outNotBeforeTicks; (void)outNotAfterTicks; return 0;
}
IllvmArray*  illvm_x509_get_serial(int64_t ctx) { (void)ctx; return illvm_array_alloc(0, 1, 0); }

int64_t illvm_tls_client_create(int32_t ignoreCertErrors) { (void)ignoreCertErrors; return 0; }
int64_t illvm_tls_client_create_ex(int32_t ignoreCertErrors, uint32_t enabledProtocols, int32_t checkRevocation, IllvmArray* clientCertHandles) {
    (void)ignoreCertErrors; (void)enabledProtocols; (void)checkRevocation; (void)clientCertHandles; return 0;
}
int32_t illvm_tls_client_handshake_step(
    int64_t ctx, IllvmString* targetHost, IllvmArray* inBuf, int32_t inOffset, int32_t inCount,
    IllvmArray* outBuf, int32_t* outCount, int32_t* outExtraCount)
{
    (void)ctx; (void)targetHost; (void)inBuf; (void)inOffset; (void)inCount;
    (void)outBuf; (void)outCount; (void)outExtraCount; return -1;
}
int32_t illvm_tls_encrypt(int64_t ctx, IllvmArray* plain, int32_t offset, int32_t count, IllvmArray* outRecord, int32_t* outCount) {
    (void)ctx; (void)plain; (void)offset; (void)count; (void)outRecord; (void)outCount; return -1;
}
int32_t illvm_tls_decrypt(int64_t ctx, IllvmArray* enc, int32_t offset, int32_t count, IllvmArray* outPlain, int32_t* outCount, int32_t* outConsumed) {
    (void)ctx; (void)enc; (void)offset; (void)count; (void)outPlain; (void)outCount; (void)outConsumed; return -1;
}
int32_t illvm_tls_get_protocol(int64_t ctx) { (void)ctx; return 0; }
int32_t illvm_tls_remote_cert_size(int64_t ctx) { (void)ctx; return 0; }
int32_t illvm_tls_export_remote_cert(int64_t ctx, IllvmArray* outDer) { (void)ctx; (void)outDer; return 0; }
void    illvm_tls_destroy(int64_t ctx) { (void)ctx; }
int64_t illvm_tls_server_create(int64_t certContextHandle, int32_t requireClientCert) {
    (void)certContextHandle; (void)requireClientCert; return 0;
}
int64_t illvm_tls_server_create_ex(int64_t certContextHandle, int32_t requireClientCert, uint32_t enabledProtocols, int32_t checkRevocation) {
    (void)certContextHandle; (void)requireClientCert; (void)enabledProtocols; (void)checkRevocation; return 0;
}
int32_t illvm_tls_server_handshake_step(
    int64_t ctx, int32_t requireClientCert, IllvmArray* inBufArr, int32_t inOffset, int32_t inCount,
    IllvmArray* outBufArr, int32_t* outCount, int32_t* outExtraCount)
{
    (void)ctx; (void)requireClientCert; (void)inBufArr; (void)inOffset; (void)inCount;
    (void)outBufArr; (void)outCount; (void)outExtraCount; return -1;
}

int32_t illvm_http_send(
    IllvmString* method, IllvmString* host, int32_t port, int32_t isHttps,
    IllvmString* pathAndQuery, IllvmString* reqHeaders, IllvmArray* reqBody, int32_t timeoutMs,
    int32_t* outStatusCode, IllvmString** outRespHeaders, IllvmArray** outRespBody)
{
    (void)method; (void)host; (void)port; (void)isHttps; (void)pathAndQuery;
    (void)reqHeaders; (void)reqBody; (void)timeoutMs;
    if (outStatusCode) *outStatusCode = 0;
    if (outRespHeaders) *outRespHeaders = illvm_string_alloc(0);
    if (outRespBody) *outRespBody = illvm_array_alloc(0, 1, 0);
    return -1;
}

void* illvm_ws_connect(IllvmString* host, int32_t port, int32_t isSecure, IllvmString* pathAndQuery, IllvmString* extraHeaders, int32_t timeoutMs) {
    (void)host; (void)port; (void)isSecure; (void)pathAndQuery; (void)extraHeaders; (void)timeoutMs;
    return (void*)0;
}
int32_t illvm_ws_send(void* handle, IllvmArray* buf, int32_t offset, int32_t count, int32_t msgType, int32_t endOfMessage) {
    (void)handle; (void)buf; (void)offset; (void)count; (void)msgType; (void)endOfMessage; return -1;
}
int32_t illvm_ws_receive(void* handle, IllvmArray* buf, int32_t offset, int32_t count, int32_t* outCount, int32_t* outMsgType, int32_t* outEndOfMessage) {
    (void)handle; (void)buf; (void)offset; (void)count; (void)outCount; (void)outMsgType; (void)outEndOfMessage; return -1;
}
int32_t illvm_ws_close(void* handle, int32_t closeStatus, IllvmString* reason) {
    (void)handle; (void)closeStatus; (void)reason; return 0;
}
int32_t illvm_ws_query_close_status(void* handle, int32_t* outStatus, IllvmString** outReason) {
    (void)handle;
    if (outStatus) *outStatus = 0;
    if (outReason) *outReason = illvm_string_alloc(0);
    return 0;
}
void illvm_ws_dispose(void* handle) { (void)handle; }
uint64_t illvm_pal_cpu_features(void) { return 0ULL; }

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
