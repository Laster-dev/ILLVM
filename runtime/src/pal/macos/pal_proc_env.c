/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 进程、环境变量与系统信息（零 CRT）
 */
#include "illvm/pal.h"
#include "darwin_syscall.h"

/* 进程启动参数与环境变量表（由 illvm_pal_posix_init_args 初始化） */
static int32_t  g_argc = 0;
static char**   g_argv = (char**)0;
static char**   g_envp = (char**)0;
static uint16_t* g_cmdline_utf16 = (uint16_t*)0;

/* 动态环境变量覆盖表（支持 illvm_pal_set_env） */
#define DARWIN_MAX_CUSTOM_ENV 256
typedef struct DarwinEnvEntry {
    char* key;
    char* val;
    int32_t active;
} DarwinEnvEntry;

static DarwinEnvEntry g_custom_env[DARWIN_MAX_CUSTOM_ENV];
static int32_t g_env_lock = 0;

static void env_lock(void) {
    while (__atomic_exchange_n(&g_env_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        __asm__ volatile("yield");
    }
}

static void env_unlock(void) {
    __atomic_store_n(&g_env_lock, 0, __ATOMIC_RELEASE);
}

static char* darwin_strdup(const char* s) {
    size_t len = darwin_strlen(s);
    char* out = (char*)illvm_pal_alloc(len + 1);
    if (!out) return (char*)0;
    darwin_memcpy(out, s, len);
    out[len] = '\0';
    return out;
}

void illvm_pal_posix_init_args(int32_t argc, char** argv, char** envp) {
    g_argc = argc;
    g_argv = argv;
    g_envp = envp;

    /* 拼接 UTF-16 完整命令行供 illvm_pal_get_command_line 返回 */
    if (g_cmdline_utf16) {
        illvm_pal_free(g_cmdline_utf16);
        g_cmdline_utf16 = (uint16_t*)0;
    }
    if (argc <= 0 || !argv) return;

    int32_t total_u16 = 0;
    for (int32_t i = 0; i < argc; i++) {
        if (!argv[i]) continue;
        int32_t has_space = 0;
        for (const char* p = argv[i]; *p; p++) {
            if (*p == ' ' || *p == '\t') { has_space = 1; break; }
        }
        int32_t u16_len = darwin_utf8_to_utf16(argv[i], -1, (uint16_t*)0, 0);
        total_u16 += u16_len + (has_space ? 2 : 0) + (i > 0 ? 1 : 0);
    }

    g_cmdline_utf16 = (uint16_t*)illvm_pal_alloc((size_t)(total_u16 + 1) * sizeof(uint16_t));
    if (!g_cmdline_utf16) return;

    int32_t pos = 0;
    for (int32_t i = 0; i < argc; i++) {
        if (!argv[i]) continue;
        if (i > 0) g_cmdline_utf16[pos++] = (uint16_t)' ';
        int32_t has_space = 0;
        for (const char* p = argv[i]; *p; p++) {
            if (*p == ' ' || *p == '\t') { has_space = 1; break; }
        }
        if (has_space) g_cmdline_utf16[pos++] = (uint16_t)'"';
        pos += darwin_utf8_to_utf16(argv[i], -1, g_cmdline_utf16 + pos, total_u16 + 1 - pos);
        if (has_space) g_cmdline_utf16[pos++] = (uint16_t)'"';
    }
    g_cmdline_utf16[pos] = 0;
}

void illvm_pal_exit(uint32_t exit_code) {
    illvm_darwin_syscall1(DARWIN_SYS_exit, (int64_t)(exit_code & 0xFFu));
    for (;;) {
        __asm__ volatile("brk #0");
    }
}

const uint16_t* illvm_pal_get_command_line(void) {
    static const uint16_t empty_cmd[1] = { 0 };
    return g_cmdline_utf16 ? g_cmdline_utf16 : empty_cmd;
}

static const char* lookup_env_u8(const char* key) {
    if (!key || !key[0]) return (const char*)0;
    size_t klen = darwin_strlen(key);

    /* 优先查动态覆盖表 */
    env_lock();
    for (int32_t i = 0; i < DARWIN_MAX_CUSTOM_ENV; i++) {
        if (g_custom_env[i].key && darwin_strcmp(g_custom_env[i].key, key) == 0) {
            const char* res = g_custom_env[i].active ? g_custom_env[i].val : (const char*)0;
            env_unlock();
            return res;
        }
    }
    env_unlock();

    /* 再查进程初始 envp */
    if (!g_envp) return (const char*)0;
    for (int32_t i = 0; g_envp[i]; i++) {
        const char* e = g_envp[i];
        size_t j = 0;
        while (j < klen && e[j] == key[j]) j++;
        if (j == klen && e[klen] == '=') {
            return e + klen + 1;
        }
    }
    return (const char*)0;
}

uint32_t illvm_pal_get_env(const uint16_t* name, uint16_t* buf, uint32_t cap) {
    if (!name) return 0;
    char key[256];
    int32_t klen = darwin_utf16_to_utf8(name, -1, key, (int32_t)sizeof(key));
    if (klen <= 0 || klen >= (int32_t)sizeof(key)) return 0;

    const char* val = lookup_env_u8(key);
    if (!val) return 0;

    int32_t needed = darwin_utf8_to_utf16(val, -1, (uint16_t*)0, 0);
    if (!buf || cap == 0) return (uint32_t)needed;
    if ((uint32_t)needed >= cap) return (uint32_t)needed + 1u;
    int32_t written = darwin_utf8_to_utf16(val, -1, buf, (int32_t)cap);
    buf[written] = 0;
    return (uint32_t)written;
}

int32_t illvm_pal_set_env(const uint16_t* name, const uint16_t* value) {
    if (!name) return 0;
    char key[256];
    int32_t klen = darwin_utf16_to_utf8(name, -1, key, (int32_t)sizeof(key));
    if (klen <= 0 || klen >= (int32_t)sizeof(key)) return 0;

    char* val_u8 = (char*)0;
    if (value) {
        int32_t vlen = darwin_utf16_to_utf8(value, -1, (char*)0, 0);
        val_u8 = (char*)illvm_pal_alloc((size_t)vlen + 1);
        if (!val_u8) return 0;
        darwin_utf16_to_utf8(value, -1, val_u8, vlen + 1);
    }

    env_lock();
    int32_t free_slot = -1;
    for (int32_t i = 0; i < DARWIN_MAX_CUSTOM_ENV; i++) {
        if (g_custom_env[i].key && darwin_strcmp(g_custom_env[i].key, key) == 0) {
            if (g_custom_env[i].val) illvm_pal_free(g_custom_env[i].val);
            g_custom_env[i].val = val_u8;
            g_custom_env[i].active = (val_u8 != (char*)0) ? 1 : 0;
            env_unlock();
            return 1;
        }
        if (!g_custom_env[i].key && free_slot < 0) free_slot = i;
    }
    if (free_slot >= 0) {
        g_custom_env[free_slot].key = darwin_strdup(key);
        g_custom_env[free_slot].val = val_u8;
        g_custom_env[free_slot].active = (val_u8 != (char*)0) ? 1 : 0;
        env_unlock();
        return 1;
    }
    env_unlock();
    if (val_u8) illvm_pal_free(val_u8);
    return 0;
}

uint32_t illvm_pal_expand_env(const uint16_t* src, uint16_t* dst, uint32_t cap) {
    if (!src) return 0;
    uint32_t out = 0;
    for (size_t i = 0; src[i]; ) {
        if (src[i] == (uint16_t)'%') {
            size_t j = i + 1;
            while (src[j] && src[j] != (uint16_t)'%') j++;
            if (src[j] == (uint16_t)'%' && j > i + 1 && (j - i - 1) < 255) {
                uint16_t var_name[256];
                for (size_t k = 0; k < j - i - 1; k++) var_name[k] = src[i + 1 + k];
                var_name[j - i - 1] = 0;
                uint16_t var_val[512];
                uint32_t vlen = illvm_pal_get_env(var_name, var_val, 512);
                if (vlen > 0 && vlen < 512) {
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
    if (dst && cap > 0) {
        uint32_t term = (out < cap) ? out : (cap - 1);
        dst[term] = 0;
    }
    return out;
}

uint32_t illvm_pal_get_current_dir(uint16_t* buf, uint32_t cap) {
    int64_t fd = illvm_darwin_syscall3(
        DARWIN_SYS_open, (int64_t)(uintptr_t)".", DARWIN_O_RDONLY | DARWIN_O_DIRECTORY, 0);
    if (fd < 0) return 0;

    char path[DARWIN_MAXPATHLEN];
    darwin_memset(path, 0, sizeof(path));
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_fcntl, fd, DARWIN_F_GETPATH, (int64_t)(uintptr_t)path);
    illvm_darwin_syscall1(DARWIN_SYS_close, fd);
    if (r < 0) return 0;

    int32_t needed = darwin_utf8_to_utf16(path, -1, (uint16_t*)0, 0);
    if (!buf || cap == 0) return (uint32_t)needed;
    int32_t wlen = darwin_utf8_to_utf16(path, -1, buf, (int32_t)cap);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    buf[wlen] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_module_path(uint16_t* buf, uint32_t cap) {
    char path[DARWIN_MAXPATHLEN];
    darwin_memset(path, 0, sizeof(path));

    /* 优先使用 sysctl(CTL_KERN, KERN_PROCARGS2, pid) 获取精确可执行文件路径 */
    int32_t pid = illvm_pal_get_process_id();
    int32_t mib[3] = { DARWIN_CTL_KERN, DARWIN_KERN_PROCARGS2, pid };
    uint8_t procargs[2048];
    size_t len = sizeof(procargs);
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_sysctl,
        (int64_t)(uintptr_t)mib, 3,
        (int64_t)(uintptr_t)procargs, (int64_t)(uintptr_t)&len,
        0, 0);
    if (r == 0 && len > 4) {
        const char* exe = (const char*)(procargs + 4);
        size_t slen = darwin_strlen(exe);
        if (slen > 0 && slen < sizeof(path)) {
            darwin_memcpy(path, exe, slen + 1);
        }
    } else if (g_argc > 0 && g_argv && g_argv[0]) {
        size_t slen = darwin_strlen(g_argv[0]);
        if (slen >= sizeof(path)) slen = sizeof(path) - 1;
        darwin_memcpy(path, g_argv[0], slen);
        path[slen] = '\0';
    }

    int32_t needed = darwin_utf8_to_utf16(path, -1, (uint16_t*)0, 0);
    if (!buf || cap == 0) return (uint32_t)needed;
    int32_t wlen = darwin_utf8_to_utf16(path, -1, buf, (int32_t)cap);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    buf[wlen] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_computer_name(uint16_t* buf, uint32_t cap) {
    int32_t mib[2] = { DARWIN_CTL_KERN, DARWIN_KERN_HOSTNAME };
    char host[256];
    darwin_memset(host, 0, sizeof(host));
    size_t len = sizeof(host) - 1;
    if (illvm_darwin_syscall6(
            DARWIN_SYS_sysctl, (int64_t)(uintptr_t)mib, 2,
            (int64_t)(uintptr_t)host, (int64_t)(uintptr_t)&len, 0, 0) < 0)
    {
        host[0] = 'm'; host[1] = 'a'; host[2] = 'c'; host[3] = '\0';
    }
    int32_t needed = darwin_utf8_to_utf16(host, -1, (uint16_t*)0, 0);
    if (!buf || cap == 0) return (uint32_t)needed;
    int32_t wlen = darwin_utf8_to_utf16(host, -1, buf, (int32_t)cap);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    buf[wlen] = 0;
    return (uint32_t)wlen;
}

uint32_t illvm_pal_get_system_dir(uint16_t* buf, uint32_t cap) {
    static const char* sysdir = "/System/Library";
    int32_t needed = darwin_utf8_to_utf16(sysdir, -1, (uint16_t*)0, 0);
    if (!buf || cap == 0) return (uint32_t)needed;
    int32_t wlen = darwin_utf8_to_utf16(sysdir, -1, buf, (int32_t)cap);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    buf[wlen] = 0;
    return (uint32_t)wlen;
}

int32_t illvm_pal_get_process_id(void) {
    return (int32_t)illvm_darwin_syscall0(DARWIN_SYS_getpid);
}

int32_t illvm_pal_os_platform(void) {
    return 3; /* 1=Windows, 2=Linux, 3=macOS */
}

int32_t illvm_pal_processor_count(void) {
    int32_t mib[2] = { DARWIN_CTL_HW, DARWIN_HW_NCPU };
    int32_t ncpu = 1;
    size_t len = sizeof(ncpu);
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_sysctl, (int64_t)(uintptr_t)mib, 2,
        (int64_t)(uintptr_t)&ncpu, (int64_t)(uintptr_t)&len, 0, 0);
    return (r == 0 && ncpu > 0) ? ncpu : 1;
}

/* ==================== 子进程启动 / 等待 / 终止 ==================== */

typedef struct DarwinProcessHandle {
    int32_t pid;
    int32_t exited;
    int32_t exit_code;
} DarwinProcessHandle;

static void* spawn_shell_process(const uint16_t* cmd_line, const uint16_t* working_dir, int32_t* out_pid) {
    if (!cmd_line) return (void*)0;

    int32_t cmd_len = darwin_utf16_to_utf8(cmd_line, -1, (char*)0, 0);
    char* cmd_u8 = (char*)illvm_pal_alloc((size_t)cmd_len + 1);
    if (!cmd_u8) return (void*)0;
    darwin_utf16_to_utf8(cmd_line, -1, cmd_u8, cmd_len + 1);

    char wd_u8[DARWIN_MAXPATHLEN];
    int32_t has_wd = 0;
    if (working_dir && working_dir[0] != 0) {
        if (darwin_utf16_to_utf8(working_dir, -1, wd_u8, (int32_t)sizeof(wd_u8)) > 0) {
            has_wd = 1;
        }
    }

    int64_t pid = illvm_darwin_fork();
    if (pid < 0) {
        illvm_pal_free(cmd_u8);
        return (void*)0;
    }
    if (pid == 0) {
        if (has_wd) {
            illvm_darwin_syscall1(DARWIN_SYS_chdir, (int64_t)(uintptr_t)wd_u8);
        }
        char* argv[4];
        argv[0] = (char*)"/bin/sh";
        argv[1] = (char*)"-c";
        argv[2] = cmd_u8;
        argv[3] = (char*)0;
        char* empty_env[1] = { (char*)0 };
        char** envp = g_envp ? g_envp : empty_env;
        illvm_darwin_syscall3(
            DARWIN_SYS_execve,
            (int64_t)(uintptr_t)"/bin/sh",
            (int64_t)(uintptr_t)argv,
            (int64_t)(uintptr_t)envp);
        illvm_darwin_syscall1(DARWIN_SYS_exit, 127);
    }

    illvm_pal_free(cmd_u8);
    DarwinProcessHandle* h = (DarwinProcessHandle*)illvm_pal_alloc_zero(sizeof(DarwinProcessHandle));
    if (!h) return (void*)0;
    h->pid = (int32_t)pid;
    if (out_pid) *out_pid = (int32_t)pid;
    return h;
}

void* illvm_pal_process_start(const uint16_t* cmd_line, const uint16_t* working_dir, int32_t* out_pid) {
    return spawn_shell_process(cmd_line, working_dir, out_pid);
}

int32_t illvm_pal_unix_process_start(const uint16_t* file_name, const uint16_t* working_dir, int32_t* out_pid) {
    void* h = spawn_shell_process(file_name, working_dir, out_pid);
    if (!h) return 0;
    illvm_pal_free(h);
    return 1;
}

int32_t illvm_pal_process_wait(void* handle, int32_t timeout_ms, int32_t* out_exit_code) {
    if (!handle) return 0;
    DarwinProcessHandle* h = (DarwinProcessHandle*)handle;
    if (h->exited) {
        if (out_exit_code) *out_exit_code = h->exit_code;
        return 1;
    }

    int32_t status = 0;
    if (timeout_ms < 0) {
        for (;;) {
            int64_t r = illvm_darwin_syscall4(
                DARWIN_SYS_wait4, h->pid, (int64_t)(uintptr_t)&status, 0, 0);
            if (r == -DARWIN_EINTR) continue;
            if (r == h->pid) {
                h->exited = 1;
                h->exit_code = (status >> 8) & 0xFF;
                if (out_exit_code) *out_exit_code = h->exit_code;
                return 1;
            }
            return 0;
        }
    }

    int64_t deadline = illvm_pal_tick_count64() + (int64_t)timeout_ms;
    for (;;) {
        int64_t r = illvm_darwin_syscall4(
            DARWIN_SYS_wait4, h->pid, (int64_t)(uintptr_t)&status, DARWIN_WNOHANG, 0);
        if (r == h->pid) {
            h->exited = 1;
            h->exit_code = (status >> 8) & 0xFF;
            if (out_exit_code) *out_exit_code = h->exit_code;
            return 1;
        }
        if (r < 0 && r != -DARWIN_EINTR) return 0;
        if (illvm_pal_tick_count64() >= deadline) return 0;
        illvm_pal_thread_sleep(1);
    }
}

int32_t illvm_pal_process_kill(void* handle) {
    if (!handle) return 0;
    DarwinProcessHandle* h = (DarwinProcessHandle*)handle;
    if (h->pid <= 0) return 0;
    return (illvm_darwin_syscall2(DARWIN_SYS_kill, h->pid, DARWIN_SIGKILL) == 0) ? 1 : 0;
}

void illvm_pal_process_close(void* handle) {
    illvm_pal_free(handle);
}

int32_t illvm_pal_run_process(const uint16_t* cmd_line, int32_t* out_exit_code) {
    void* h = illvm_pal_process_start(cmd_line, (const uint16_t*)0, (int32_t*)0);
    if (!h) return 0;
    int32_t ok = illvm_pal_process_wait(h, -1, out_exit_code);
    illvm_pal_process_close(h);
    return ok;
}
