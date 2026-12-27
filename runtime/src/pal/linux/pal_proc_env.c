/*
 * Linux 平台抽象层 - 进程、环境变量、命令行与管道重定向（零 CRT）
 */
#include "illvm/pal.h"
#include "illvm/string.h"
#include "illvm/array.h"
#include "linux_syscall.h"

#define ILLVM_PATH_MAX 4096
#define ILLVM_ENV_MAX  512

typedef struct IllvmEnvEntry {
    char* key;
    char* val;
} IllvmEnvEntry;

static uint16_t*      g_cmdline_utf16 = (uint16_t*)0;
static uint16_t       g_empty_utf16[1] = { 0 };
static IllvmEnvEntry  g_env_table[ILLVM_ENV_MAX];
static int32_t        g_env_count = 0;
static volatile int32_t g_env_lock = 0;

static void env_lock(void) {
    while (__atomic_exchange_n(&g_env_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        illvm_syscall0(LINUX_SYS_sched_yield);
    }
}

static void env_unlock(void) {
    __atomic_store_n(&g_env_lock, 0, __ATOMIC_RELEASE);
}

static int32_t cstr_eq(const char* a, const char* b) {
    if (!a || !b) return 0;
    while (*a && *b) {
        if (*a != *b) return 0;
        a++; b++;
    }
    return *a == *b;
}

static char* cstr_dup(const char* s, size_t len) {
    char* p = (char*)illvm_pal_alloc(len + 1);
    if (!p) return (char*)0;
    illvm_linux_memcpy(p, s, len);
    p[len] = '\0';
    return p;
}

int32_t illvm_pal_os_platform(void) {
    return 2; /* 1=Windows, 2=Linux, 3=macOS */
}

void illvm_pal_exit(uint32_t exit_code) {
    illvm_syscall1(LINUX_SYS_exit_group, (int64_t)exit_code);
    for (;;) {
        illvm_syscall1(LINUX_SYS_exit, (int64_t)exit_code);
    }
}

void illvm_pal_posix_init_args(int32_t argc, char** argv, char** envp) {
    /* 1. 拼接 UTF-16LE 命令行 */
    if (argc > 0 && argv) {
        size_t total_u8 = 0;
        for (int32_t i = 0; i < argc; i++) {
            if (!argv[i]) continue;
            total_u8 += illvm_linux_cstr_len(argv[i]) + 3;
        }
        char* joined = (char*)illvm_pal_alloc(total_u8 + 2);
        if (joined) {
            size_t pos = 0;
            for (int32_t i = 0; i < argc; i++) {
                if (!argv[i]) continue;
                if (i > 0) joined[pos++] = ' ';
                const char* a = argv[i];
                int32_t has_space = 0;
                for (size_t k = 0; a[k]; k++) {
                    if (a[k] == ' ' || a[k] == '\t') { has_space = 1; break; }
                }
                if (has_space) joined[pos++] = '"';
                size_t alen = illvm_linux_cstr_len(a);
                illvm_linux_memcpy(joined + pos, a, alen);
                pos += alen;
                if (has_space) joined[pos++] = '"';
            }
            joined[pos] = '\0';
            int32_t wlen = illvm_linux_utf8_to_utf16(joined, (int32_t)pos, (uint16_t*)0, 0);
            uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * sizeof(uint16_t));
            if (wbuf) {
                illvm_linux_utf8_to_utf16(joined, (int32_t)pos, wbuf, wlen + 1);
                wbuf[wlen] = 0;
                g_cmdline_utf16 = wbuf;
            }
            illvm_pal_free(joined);
        }
    }

    /* 2. 复制初始环境变量表 */
    if (envp) {
        env_lock();
        g_env_count = 0;
        for (int32_t i = 0; envp[i] && g_env_count < ILLVM_ENV_MAX; i++) {
            const char* e = envp[i];
            const char* eq = e;
            while (*eq && *eq != '=') eq++;
            if (*eq != '=') continue;
            size_t klen = (size_t)(eq - e);
            const char* v = eq + 1;
            size_t vlen = illvm_linux_cstr_len(v);
            char* kdup = cstr_dup(e, klen);
            char* vdup = cstr_dup(v, vlen);
            if (kdup && vdup) {
                g_env_table[g_env_count].key = kdup;
                g_env_table[g_env_count].val = vdup;
                g_env_count++;
            } else {
                if (kdup) illvm_pal_free(kdup);
                if (vdup) illvm_pal_free(vdup);
            }
        }
        env_unlock();
    }
}

const uint16_t* illvm_pal_get_command_line(void) {
    return g_cmdline_utf16 ? g_cmdline_utf16 : g_empty_utf16;
}

static const char* env_lookup_locked(const char* key) {
    for (int32_t i = 0; i < g_env_count; i++) {
        if (cstr_eq(g_env_table[i].key, key)) return g_env_table[i].val;
    }
    return (const char*)0;
}

uint32_t illvm_pal_get_env(const uint16_t* name, uint16_t* buf, uint32_t cap) {
    if (!name) return 0;
    char key[512];
    int32_t klen = illvm_linux_utf16_to_utf8(name, -1, key, (int32_t)sizeof(key));
    if (klen <= 0 || klen >= (int32_t)sizeof(key)) return 0;
    key[klen] = '\0';

    env_lock();
    const char* val = env_lookup_locked(key);
    uint32_t ret = 0;
    if (val) {
        int32_t wlen = illvm_linux_utf8_to_utf16(val, -1, buf, buf ? (int32_t)cap : 0);
        if (buf && cap > 0) {
            if (wlen >= (int32_t)cap) buf[cap - 1] = 0;
            else buf[wlen] = 0;
        }
        ret = (uint32_t)wlen;
    }
    env_unlock();
    return ret;
}

int32_t illvm_pal_set_env(const uint16_t* name, const uint16_t* value) {
    if (!name) return 0;
    char key[512];
    int32_t klen = illvm_linux_utf16_to_utf8(name, -1, key, (int32_t)sizeof(key));
    if (klen <= 0 || klen >= (int32_t)sizeof(key)) return 0;
    key[klen] = '\0';

    env_lock();
    int32_t found = -1;
    for (int32_t i = 0; i < g_env_count; i++) {
        if (cstr_eq(g_env_table[i].key, key)) { found = i; break; }
    }
    if (!value) {
        if (found >= 0) {
            illvm_pal_free(g_env_table[found].key);
            illvm_pal_free(g_env_table[found].val);
            g_env_table[found] = g_env_table[g_env_count - 1];
            g_env_count--;
        }
        env_unlock();
        return 1;
    }
    int32_t vlen = illvm_linux_utf16_to_utf8(value, -1, (char*)0, 0);
    char* vdup = (char*)illvm_pal_alloc((size_t)vlen + 1);
    if (!vdup) { env_unlock(); return 0; }
    illvm_linux_utf16_to_utf8(value, -1, vdup, vlen + 1);
    vdup[vlen] = '\0';

    if (found >= 0) {
        illvm_pal_free(g_env_table[found].val);
        g_env_table[found].val = vdup;
    } else if (g_env_count < ILLVM_ENV_MAX) {
        char* kdup = cstr_dup(key, (size_t)klen);
        if (!kdup) { illvm_pal_free(vdup); env_unlock(); return 0; }
        g_env_table[g_env_count].key = kdup;
        g_env_table[g_env_count].val = vdup;
        g_env_count++;
    } else {
        illvm_pal_free(vdup);
        env_unlock();
        return 0;
    }
    env_unlock();
    return 1;
}

uint32_t illvm_pal_expand_env(const uint16_t* src, uint16_t* dst, uint32_t cap) {
    if (!src) return 0;
    uint32_t out = 0;
    size_t i = 0;
    while (src[i]) {
        if (src[i] == '%') {
            size_t j = i + 1;
            while (src[j] && src[j] != '%') j++;
            if (src[j] == '%' && j > i + 1 && j - i - 1 < 256) {
                uint16_t var_name[256];
                size_t nlen = j - i - 1;
                for (size_t k = 0; k < nlen; k++) var_name[k] = src[i + 1 + k];
                var_name[nlen] = 0;
                uint16_t var_val[1024];
                uint32_t vlen = illvm_pal_get_env(var_name, var_val, 1024);
                if (vlen > 0) {
                    for (uint32_t k = 0; k < vlen; k++) {
                        if (dst && out + 1 < cap) dst[out] = var_val[k];
                        out++;
                    }
                    i = j + 1;
                    continue;
                }
            }
        }
        if (dst && out + 1 < cap) dst[out] = src[i];
        out++;
        i++;
    }
    if (dst && cap > 0) dst[out < cap ? out : cap - 1] = 0;
    return out;
}

uint32_t illvm_pal_get_current_dir(uint16_t* buf, uint32_t cap) {
    char u8[ILLVM_PATH_MAX];
    int64_t r = illvm_syscall2(LINUX_SYS_getcwd, (int64_t)(uintptr_t)u8, ILLVM_PATH_MAX);
    if (r <= 0) return 0;
    int32_t wlen = illvm_linux_utf8_to_utf16(u8, -1, buf, buf ? (int32_t)cap : 0);
    if (buf && cap > 0) buf[wlen < (int32_t)cap ? wlen : (int32_t)cap - 1] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_module_path(uint16_t* buf, uint32_t cap) {
    char u8[ILLVM_PATH_MAX];
    int64_t n = illvm_syscall4(LINUX_SYS_readlinkat, LINUX_AT_FDCWD,
                               (int64_t)(uintptr_t)"/proc/self/exe",
                               (int64_t)(uintptr_t)u8, ILLVM_PATH_MAX - 1);
    if (n <= 0) return 0;
    u8[n] = '\0';
    int32_t wlen = illvm_linux_utf8_to_utf16(u8, (int32_t)n, buf, buf ? (int32_t)cap : 0);
    if (buf && cap > 0) buf[wlen < (int32_t)cap ? wlen : (int32_t)cap - 1] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_computer_name(uint16_t* buf, uint32_t cap) {
    struct linux_utsname u;
    illvm_linux_memset(&u, 0, sizeof(u));
    if (illvm_syscall1(LINUX_SYS_uname, (int64_t)(uintptr_t)&u) < 0) return 0;
    int32_t wlen = illvm_linux_utf8_to_utf16(u.nodename, -1, buf, buf ? (int32_t)cap : 0);
    if (buf && cap > 0) buf[wlen < (int32_t)cap ? wlen : (int32_t)cap - 1] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_system_dir(uint16_t* buf, uint32_t cap) {
    const char* s = "/usr/bin";
    int32_t wlen = illvm_linux_utf8_to_utf16(s, -1, buf, buf ? (int32_t)cap : 0);
    if (buf && cap > 0) buf[wlen < (int32_t)cap ? wlen : (int32_t)cap - 1] = 0;
    return (uint32_t)wlen;
}

int32_t illvm_pal_get_process_id(void) {
    return (int32_t)illvm_syscall0(LINUX_SYS_getpid);
}

int32_t illvm_pal_processor_count(void) {
    uint64_t mask[16];
    illvm_linux_memset(mask, 0, sizeof(mask));
    int64_t r = illvm_syscall3(LINUX_SYS_sched_getaffinity, 0, (int64_t)sizeof(mask), (int64_t)(uintptr_t)mask);
    if (r <= 0) return 1;
    int32_t cnt = 0;
    for (int i = 0; i < 16; i++) {
        uint64_t v = mask[i];
        while (v) { v &= (v - 1); cnt++; }
    }
    return cnt > 0 ? cnt : 1;
}

static char** build_envp(void) {
    env_lock();
    int32_t n = g_env_count;
    char** envp = (char**)illvm_pal_alloc_zero((size_t)(n + 1) * sizeof(char*));
    if (envp) {
        for (int32_t i = 0; i < n; i++) {
            size_t kl = illvm_linux_cstr_len(g_env_table[i].key);
            size_t vl = illvm_linux_cstr_len(g_env_table[i].val);
            char* entry = (char*)illvm_pal_alloc(kl + 1 + vl + 1);
            if (entry) {
                illvm_linux_memcpy(entry, g_env_table[i].key, kl);
                entry[kl] = '=';
                illvm_linux_memcpy(entry + kl + 1, g_env_table[i].val, vl);
                entry[kl + 1 + vl] = '\0';
                envp[i] = entry;
            }
        }
    }
    env_unlock();
    return envp;
}

static int64_t linux_fork(void) {
    return illvm_syscall5(LINUX_SYS_clone, LINUX_SIGCHLD, 0, 0, 0, 0);
}

typedef struct IllvmLinuxProc {
    int32_t pid;
    int32_t exited;
    int32_t exit_code;
} IllvmLinuxProc;

void* illvm_pal_process_start(const uint16_t* cmd_line, const uint16_t* working_dir, int32_t* out_pid) {
    if (out_pid) *out_pid = 0;
    if (!cmd_line) return (void*)0;
    char cmd_u8[ILLVM_PATH_MAX];
    int32_t clen = illvm_linux_utf16_to_utf8(cmd_line, -1, cmd_u8, ILLVM_PATH_MAX);
    if (clen <= 0 || clen >= ILLVM_PATH_MAX) return (void*)0;
    cmd_u8[clen] = '\0';

    char wd_u8[ILLVM_PATH_MAX];
    int32_t has_wd = 0;
    if (working_dir && working_dir[0]) {
        if (illvm_linux_path_to_utf8(working_dir, wd_u8, ILLVM_PATH_MAX) > 0) has_wd = 1;
    }

    char** envp = build_envp();
    int64_t pid = linux_fork();
    if (pid < 0) return (void*)0;
    if (pid == 0) {
        if (has_wd) illvm_syscall1(LINUX_SYS_chdir, (int64_t)(uintptr_t)wd_u8);
        char* argv[4];
        argv[0] = (char*)"/bin/sh";
        argv[1] = (char*)"-c";
        argv[2] = cmd_u8;
        argv[3] = (char*)0;
        illvm_syscall3(LINUX_SYS_execve, (int64_t)(uintptr_t)"/bin/sh",
                       (int64_t)(uintptr_t)argv, (int64_t)(uintptr_t)envp);
        illvm_syscall1(LINUX_SYS_exit_group, 127);
    }

    IllvmLinuxProc* p = (IllvmLinuxProc*)illvm_pal_alloc_zero(sizeof(IllvmLinuxProc));
    if (!p) return (void*)0;
    p->pid = (int32_t)pid;
    if (out_pid) *out_pid = (int32_t)pid;
    return p;
}

int32_t illvm_pal_unix_process_start(const uint16_t* file_name, const uint16_t* working_dir, int32_t* out_pid) {
    if (out_pid) *out_pid = 0;
    if (!file_name || !file_name[0]) return -1;
    char exe_u8[ILLVM_PATH_MAX];
    if (illvm_linux_path_to_utf8(file_name, exe_u8, ILLVM_PATH_MAX) <= 0) return -1;
    char wd_u8[ILLVM_PATH_MAX];
    int32_t has_wd = 0;
    if (working_dir && working_dir[0]) {
        if (illvm_linux_path_to_utf8(working_dir, wd_u8, ILLVM_PATH_MAX) > 0) has_wd = 1;
    }
    char** envp = build_envp();
    int64_t pid = linux_fork();
    if (pid < 0) return -1;
    if (pid == 0) {
        if (has_wd) illvm_syscall1(LINUX_SYS_chdir, (int64_t)(uintptr_t)wd_u8);
        char* argv[2] = { exe_u8, (char*)0 };
        illvm_syscall3(LINUX_SYS_execve, (int64_t)(uintptr_t)exe_u8,
                       (int64_t)(uintptr_t)argv, (int64_t)(uintptr_t)envp);
        illvm_syscall1(LINUX_SYS_exit_group, 127);
    }
    if (out_pid) *out_pid = (int32_t)pid;
    return (int32_t)pid;
}

int32_t illvm_pal_process_wait(void* handle, int32_t timeout_ms, int32_t* out_exit_code) {
    IllvmLinuxProc* p = (IllvmLinuxProc*)handle;
    if (!p) return 0;
    if (p->exited) {
        if (out_exit_code) *out_exit_code = p->exit_code;
        return 1;
    }
    int32_t status = 0;
    if (timeout_ms < 0) {
        int64_t r;
        do {
            r = illvm_syscall4(LINUX_SYS_wait4, p->pid, (int64_t)(uintptr_t)&status, 0, 0);
        } while (r == -LINUX_EINTR);
        if (r <= 0) return 0;
        p->exited = 1;
        p->exit_code = (status & 0x7F) == 0 ? ((status >> 8) & 0xFF) : (128 + (status & 0x7F));
        if (out_exit_code) *out_exit_code = p->exit_code;
        return 1;
    }
    int64_t start = illvm_pal_tick_count64();
    for (;;) {
        int64_t r = illvm_syscall4(LINUX_SYS_wait4, p->pid, (int64_t)(uintptr_t)&status, LINUX_WNOHANG, 0);
        if (r == p->pid) {
            p->exited = 1;
            p->exit_code = (status & 0x7F) == 0 ? ((status >> 8) & 0xFF) : (128 + (status & 0x7F));
            if (out_exit_code) *out_exit_code = p->exit_code;
            return 1;
        }
        if (r < 0 && r != -LINUX_EINTR) return 0;
        if (illvm_pal_tick_count64() - start >= (int64_t)timeout_ms) return 0;
        struct linux_timespec ts = { 0, 5000000 }; /* 5ms */
        illvm_syscall2(LINUX_SYS_nanosleep, (int64_t)(uintptr_t)&ts, 0);
    }
}

int32_t illvm_pal_process_kill(void* handle) {
    IllvmLinuxProc* p = (IllvmLinuxProc*)handle;
    if (!p || p->pid <= 0) return 0;
    return illvm_syscall2(LINUX_SYS_kill, p->pid, LINUX_SIGKILL) == 0 ? 1 : 0;
}

void illvm_pal_process_close(void* handle) {
    if (handle) illvm_pal_free(handle);
}

int32_t illvm_pal_run_process(const uint16_t* cmd_line, int32_t* out_exit_code) {
    int32_t pid = 0;
    void* h = illvm_pal_process_start(cmd_line, (const uint16_t*)0, &pid);
    if (!h) return 0;
    int32_t ok = illvm_pal_process_wait(h, -1, out_exit_code);
    illvm_pal_process_close(h);
    return ok;
}

/* 进程标准流重定向 */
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

    char cmd_u8[ILLVM_PATH_MAX];
    int32_t clen = illvm_linux_utf16_to_utf8(cmdLine->data, cmdLine->length, cmd_u8, ILLVM_PATH_MAX);
    if (clen <= 0 || clen >= ILLVM_PATH_MAX) return (void*)0;
    cmd_u8[clen] = '\0';

    char wd_u8[ILLVM_PATH_MAX];
    int32_t has_wd = 0;
    if (workingDir && workingDir->length > 0) {
        if (illvm_linux_path_to_utf8(workingDir->data, wd_u8, ILLVM_PATH_MAX) > 0) has_wd = 1;
    }

    int32_t in_p[2]  = { -1, -1 };
    int32_t out_p[2] = { -1, -1 };
    int32_t err_p[2] = { -1, -1 };
    if (redirectIn  && illvm_syscall2(LINUX_SYS_pipe2, (int64_t)(uintptr_t)in_p,  LINUX_O_CLOEXEC) < 0) goto fail;
    if (redirectOut && illvm_syscall2(LINUX_SYS_pipe2, (int64_t)(uintptr_t)out_p, LINUX_O_CLOEXEC) < 0) goto fail;
    if (redirectErr && illvm_syscall2(LINUX_SYS_pipe2, (int64_t)(uintptr_t)err_p, LINUX_O_CLOEXEC) < 0) goto fail;

    char** envp = build_envp();
    int64_t pid = linux_fork();
    if (pid < 0) goto fail;
    if (pid == 0) {
        if (redirectIn)  illvm_syscall3(LINUX_SYS_dup3, in_p[0],  0, 0);
        if (redirectOut) illvm_syscall3(LINUX_SYS_dup3, out_p[1], 1, 0);
        if (redirectErr) illvm_syscall3(LINUX_SYS_dup3, err_p[1], 2, 0);
        if (has_wd) illvm_syscall1(LINUX_SYS_chdir, (int64_t)(uintptr_t)wd_u8);
        char* argv[4] = { (char*)"/bin/sh", (char*)"-c", cmd_u8, (char*)0 };
        illvm_syscall3(LINUX_SYS_execve, (int64_t)(uintptr_t)"/bin/sh",
                       (int64_t)(uintptr_t)argv, (int64_t)(uintptr_t)envp);
        illvm_syscall1(LINUX_SYS_exit_group, 127);
    }

    if (in_p[0]  >= 0) illvm_syscall1(LINUX_SYS_close, in_p[0]);
    if (out_p[1] >= 0) illvm_syscall1(LINUX_SYS_close, out_p[1]);
    if (err_p[1] >= 0) illvm_syscall1(LINUX_SYS_close, err_p[1]);

    if (outStdinWrite && in_p[1]  >= 0) *outStdinWrite = (void*)(intptr_t)(in_p[1]  + 1);
    if (outStdoutRead && out_p[0] >= 0) *outStdoutRead = (void*)(intptr_t)(out_p[0] + 1);
    if (outStderrRead && err_p[0] >= 0) *outStderrRead = (void*)(intptr_t)(err_p[0] + 1);

    IllvmLinuxProc* p = (IllvmLinuxProc*)illvm_pal_alloc_zero(sizeof(IllvmLinuxProc));
    if (!p) return (void*)0;
    p->pid = (int32_t)pid;
    if (outPid) *outPid = (int32_t)pid;
    return p;

fail:
    if (in_p[0]  >= 0) illvm_syscall1(LINUX_SYS_close, in_p[0]);
    if (in_p[1]  >= 0) illvm_syscall1(LINUX_SYS_close, in_p[1]);
    if (out_p[0] >= 0) illvm_syscall1(LINUX_SYS_close, out_p[0]);
    if (out_p[1] >= 0) illvm_syscall1(LINUX_SYS_close, out_p[1]);
    if (err_p[0] >= 0) illvm_syscall1(LINUX_SYS_close, err_p[0]);
    if (err_p[1] >= 0) illvm_syscall1(LINUX_SYS_close, err_p[1]);
    return (void*)0;
}

int32_t illvm_proc_pipe_read(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || !buf || offset < 0 || count <= 0 || offset + count > buf->length) return 0;
    int32_t fd = (int32_t)((intptr_t)handle - 1);
    uint8_t* dst = (uint8_t*)(buf + 1) + offset;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)dst, (int64_t)count);
        if (r == -LINUX_EINTR) continue;
        return r > 0 ? (int32_t)r : 0;
    }
}

int32_t illvm_proc_pipe_write(void* handle, IllvmArray* buf, int32_t offset, int32_t count) {
    if (!handle || !buf || offset < 0 || count <= 0 || offset + count > buf->length) return 0;
    int32_t fd = (int32_t)((intptr_t)handle - 1);
    const uint8_t* src = (const uint8_t*)(buf + 1) + offset;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_write, fd, (int64_t)(uintptr_t)src, (int64_t)count);
        if (r == -LINUX_EINTR) continue;
        return r > 0 ? (int32_t)r : -1;
    }
}

void illvm_proc_pipe_close(void* handle) {
    if (!handle) return;
    int32_t fd = (int32_t)((intptr_t)handle - 1);
    if (fd >= 0) illvm_syscall1(LINUX_SYS_close, fd);
}
