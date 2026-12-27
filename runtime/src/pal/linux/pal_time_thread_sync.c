/*
 * Linux 平台抽象层 - 高精度时间、原生 clone 线程、Futex 同步原语与零 CRT TLS
 */
#include "illvm/pal.h"
#include "linux_syscall.h"

/* ======================== 系统时间与高精度计时器 ======================== */

int64_t illvm_pal_utc_ticks(void) {
    struct linux_timespec ts;
    illvm_syscall2(LINUX_SYS_clock_gettime, LINUX_CLOCK_REALTIME, (int64_t)(uintptr_t)&ts);
    return LINUX_DOTNET_UNIX_EPOCH_TICKS + ts.tv_sec * 10000000LL + (ts.tv_nsec / 100LL);
}

int64_t illvm_pal_tick_count64(void) {
    struct linux_timespec ts;
    illvm_syscall2(LINUX_SYS_clock_gettime, LINUX_CLOCK_MONOTONIC, (int64_t)(uintptr_t)&ts);
    return ts.tv_sec * 1000LL + (ts.tv_nsec / 1000000LL);
}

int64_t illvm_pal_qpc_ticks(void) {
    struct linux_timespec ts;
    illvm_syscall2(LINUX_SYS_clock_gettime, LINUX_CLOCK_MONOTONIC, (int64_t)(uintptr_t)&ts);
    return ts.tv_sec * 1000000000LL + ts.tv_nsec;
}

int64_t illvm_pal_qpc_freq(void) {
    return 1000000000LL;
}

/* ======================== Futex 辅助 ======================== */

static int64_t futex_wait(volatile int32_t* addr, int32_t expected, int32_t timeout_ms) {
    struct linux_timespec ts;
    struct linux_timespec* pts = (struct linux_timespec*)0;
    if (timeout_ms >= 0) {
        ts.tv_sec  = (int64_t)(timeout_ms / 1000);
        ts.tv_nsec = (int64_t)(timeout_ms % 1000) * 1000000LL;
        pts = &ts;
    }
    return illvm_syscall4(LINUX_SYS_futex, (int64_t)(uintptr_t)addr,
                          LINUX_FUTEX_WAIT_PRIVATE, expected, (int64_t)(uintptr_t)pts);
}

static void futex_wake(volatile int32_t* addr, int32_t count) {
    illvm_syscall3(LINUX_SYS_futex, (int64_t)(uintptr_t)addr, LINUX_FUTEX_WAKE_PRIVATE, count);
}

/* ======================== 原生 clone 线程 ======================== */

#define ILLVM_THREAD_STACK_SIZE (2u * 1024u * 1024u)

typedef struct IllvmLinuxThread {
    void*            stack_base;
    size_t           stack_size;
    volatile int32_t tid;       /* CLONE_CHILD_SETTID / CLONE_CHILD_CLEARTID 目标 */
    int32_t          saved_tid;
    IllvmThreadEntry entry;
    void*            arg;
} IllvmLinuxThread;

static void illvm_linux_thread_trampoline(IllvmLinuxThread* t) __attribute__((used));
static void illvm_linux_thread_trampoline(IllvmLinuxThread* t) {
    if (t && t->entry) {
        t->entry(t->arg);
    }
    illvm_syscall1(LINUX_SYS_exit, 0);
    __builtin_unreachable();
}

static int64_t linux_clone_thread(void* stack_top, IllvmLinuxThread* t) {
    uint64_t flags = (uint64_t)(
        LINUX_CLONE_VM | LINUX_CLONE_FS | LINUX_CLONE_FILES |
        LINUX_CLONE_SIGHAND | LINUX_CLONE_THREAD | LINUX_CLONE_SYSVSEM |
        LINUX_CLONE_CHILD_SETTID | LINUX_CLONE_CHILD_CLEARTID);

#if defined(__x86_64__)
    /* 在新栈顶部压入 trampoline 参数，clone 返回 0 时直接在子线程跳转执行 */
    uint64_t* sp = (uint64_t*)((uintptr_t)stack_top & ~(uintptr_t)15u);
    sp -= 2;
    sp[0] = (uint64_t)(uintptr_t)illvm_linux_thread_trampoline;
    sp[1] = (uint64_t)(uintptr_t)t;

    int64_t ret;
    register int64_t r10 __asm__("r10") = (int64_t)(uintptr_t)&t->tid;
    register int64_t r8  __asm__("r8")  = 0;
    __asm__ __volatile__(
        "syscall\n\t"
        "test %%rax, %%rax\n\t"
        "jnz 1f\n\t"
        "xor %%rbp, %%rbp\n\t"
        "xor %%r12, %%r12\n\t"
        "pop %%rax\n\t"
        "pop %%rdi\n\t"
        "call *%%rax\n\t"
        "mov $60, %%rax\n\t"
        "xor %%rdi, %%rdi\n\t"
        "syscall\n\t"
        "1:\n\t"
        : "=a"(ret)
        : "a"((int64_t)LINUX_SYS_clone),
          "D"(flags),
          "S"((int64_t)(uintptr_t)sp),
          "d"(0),
          "r"(r10),
          "r"(r8)
        : "rcx", "r11", "memory");
    return ret;
#elif defined(__aarch64__)
    uint64_t* sp = (uint64_t*)((uintptr_t)stack_top & ~(uintptr_t)15u);
    sp -= 2;
    sp[0] = (uint64_t)(uintptr_t)illvm_linux_thread_trampoline;
    sp[1] = (uint64_t)(uintptr_t)t;

    register int64_t x8 __asm__("x8") = LINUX_SYS_clone;
    register int64_t x0 __asm__("x0") = (int64_t)flags;
    register int64_t x1 __asm__("x1") = (int64_t)(uintptr_t)sp;
    register int64_t x2 __asm__("x2") = 0;
    register int64_t x3 __asm__("x3") = 0;
    register int64_t x4 __asm__("x4") = (int64_t)(uintptr_t)&t->tid;
    __asm__ __volatile__(
        "svc #0\n\t"
        "cbnz x0, 1f\n\t"
        "mov x29, #0\n\t"
        "mov x21, #0\n\t"
        "ldp x9, x0, [sp], #16\n\t"
        "blr x9\n\t"
        "mov x8, #93\n\t"
        "mov x0, #0\n\t"
        "svc #0\n\t"
        "1:\n\t"
        : "+r"(x0)
        : "r"(x8), "r"(x1), "r"(x2), "r"(x3), "r"(x4)
        : "x9", "x30", "memory");
    return x0;
#endif
}

void* illvm_pal_thread_create(IllvmThreadEntry entry, void* arg) {
    if (!entry) return (void*)0;
    int64_t r = illvm_syscall6(
        LINUX_SYS_mmap, 0, (int64_t)ILLVM_THREAD_STACK_SIZE,
        LINUX_PROT_READ | LINUX_PROT_WRITE,
        LINUX_MAP_PRIVATE | LINUX_MAP_ANONYMOUS, -1, 0);
    if (r < 0 && r >= -4095) return (void*)0;

    IllvmLinuxThread* t = (IllvmLinuxThread*)illvm_pal_alloc_zero(sizeof(IllvmLinuxThread));
    if (!t) {
        illvm_syscall2(LINUX_SYS_munmap, r, (int64_t)ILLVM_THREAD_STACK_SIZE);
        return (void*)0;
    }
    t->stack_base = (void*)(uintptr_t)r;
    t->stack_size = ILLVM_THREAD_STACK_SIZE;
    t->entry = entry;
    t->arg = arg;
    t->tid = 1; /* 防止 join 在 CLONE_CHILD_SETTID 写入前误判已退出 */

    int64_t tid = linux_clone_thread((uint8_t*)t->stack_base + t->stack_size, t);
    if (tid < 0) {
        illvm_syscall2(LINUX_SYS_munmap, r, (int64_t)ILLVM_THREAD_STACK_SIZE);
        illvm_pal_free(t);
        return (void*)0;
    }
    t->saved_tid = (int32_t)tid;
    return t;
}

void illvm_pal_thread_join(void* handle) {
    IllvmLinuxThread* t = (IllvmLinuxThread*)handle;
    if (!t) return;
    for (;;) {
        int32_t cur = __atomic_load_n(&t->tid, __ATOMIC_ACQUIRE);
        if (cur == 0) break;
        /* 内核 CLONE_CHILD_CLEARTID 使用非 PRIVATE 的 FUTEX_WAKE 唤醒 */
        illvm_syscall4(LINUX_SYS_futex, (int64_t)(uintptr_t)&t->tid, LINUX_FUTEX_WAIT, cur, 0);
    }
    illvm_syscall2(LINUX_SYS_munmap, (int64_t)(uintptr_t)t->stack_base, (int64_t)t->stack_size);
    illvm_pal_free(t);
}

void illvm_pal_thread_sleep(int32_t milliseconds) {
    if (milliseconds <= 0) {
        illvm_syscall0(LINUX_SYS_sched_yield);
        return;
    }
    struct linux_timespec req, rem;
    req.tv_sec  = (int64_t)(milliseconds / 1000);
    req.tv_nsec = (int64_t)(milliseconds % 1000) * 1000000LL;
    while (illvm_syscall2(LINUX_SYS_nanosleep, (int64_t)(uintptr_t)&req, (int64_t)(uintptr_t)&rem) == -LINUX_EINTR) {
        req = rem;
    }
}

int32_t illvm_pal_thread_yield(void) {
    return illvm_syscall0(LINUX_SYS_sched_yield) == 0 ? 1 : 0;
}

int32_t illvm_pal_current_thread_id(void) {
    return (int32_t)illvm_syscall0(LINUX_SYS_gettid);
}

int32_t illvm_pal_thread_get_id(void* handle) {
    IllvmLinuxThread* t = (IllvmLinuxThread*)handle;
    return t ? t->saved_tid : 0;
}

int32_t illvm_thread_set_priority(void* hThread, int32_t managedPriority) {
    (void)hThread; (void)managedPriority;
    return 1;
}

int32_t illvm_thread_get_current_processor_id(void) {
    uint32_t cpu = 0, node = 0;
    if (illvm_syscall3(LINUX_SYS_getcpu, (int64_t)(uintptr_t)&cpu, (int64_t)(uintptr_t)&node, 0) == 0) {
        return (int32_t)cpu;
    }
    return 0;
}

/* ======================== 可重入独占锁 + 条件变量（Futex） ======================== */

typedef struct IllvmLinuxLock {
    volatile int32_t state;     /* 0=unlocked, 1=locked(no waiters), 2=locked(waiters) */
    int32_t          owner_tid;
    int32_t          recursion;
    volatile int32_t cv_seq;
} IllvmLinuxLock;

static void raw_mutex_lock(volatile int32_t* st) {
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(st, &expected, 1, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) return;
    for (;;) {
        if (expected == 2 || __atomic_compare_exchange_n(st, &expected, 2, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) {
            futex_wait(st, 2, -1);
        }
        expected = 0;
        if (__atomic_compare_exchange_n(st, &expected, 2, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) return;
    }
}

static int32_t raw_mutex_trylock(volatile int32_t* st) {
    int32_t expected = 0;
    return __atomic_compare_exchange_n(st, &expected, 1, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED) ? 1 : 0;
}

static void raw_mutex_unlock(volatile int32_t* st) {
    if (__atomic_sub_fetch(st, 1, __ATOMIC_RELEASE) != 0) {
        __atomic_store_n(st, 0, __ATOMIC_RELEASE);
        futex_wake(st, 1);
    }
}

void* illvm_pal_lock_create(void) {
    return illvm_pal_alloc_zero(sizeof(IllvmLinuxLock));
}

void illvm_pal_lock_enter(void* lock_handle) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return;
    int32_t self = illvm_pal_current_thread_id();
    if (__atomic_load_n(&lk->owner_tid, __ATOMIC_RELAXED) == self) {
        lk->recursion++;
        return;
    }
    raw_mutex_lock(&lk->state);
    __atomic_store_n(&lk->owner_tid, self, __ATOMIC_RELAXED);
    lk->recursion = 1;
}

int32_t illvm_pal_lock_try_enter(void* lock_handle) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return 0;
    int32_t self = illvm_pal_current_thread_id();
    if (__atomic_load_n(&lk->owner_tid, __ATOMIC_RELAXED) == self) {
        lk->recursion++;
        return 1;
    }
    if (!raw_mutex_trylock(&lk->state)) return 0;
    __atomic_store_n(&lk->owner_tid, self, __ATOMIC_RELAXED);
    lk->recursion = 1;
    return 1;
}

void illvm_pal_lock_exit(void* lock_handle) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return;
    if (--lk->recursion > 0) return;
    __atomic_store_n(&lk->owner_tid, 0, __ATOMIC_RELAXED);
    raw_mutex_unlock(&lk->state);
}

void illvm_pal_lock_destroy(void* lock_handle) {
    if (lock_handle) illvm_pal_free(lock_handle);
}

int32_t illvm_pal_lock_wait(void* lock_handle, int32_t timeout_ms) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return 0;
    int32_t seq = __atomic_load_n(&lk->cv_seq, __ATOMIC_ACQUIRE);
    int32_t saved_rec = lk->recursion;
    int32_t self = illvm_pal_current_thread_id();
    lk->recursion = 0;
    __atomic_store_n(&lk->owner_tid, 0, __ATOMIC_RELAXED);
    raw_mutex_unlock(&lk->state);

    int64_t r = futex_wait(&lk->cv_seq, seq, timeout_ms);
    int32_t signaled = (r != -LINUX_ETIMEDOUT) ? 1 : 0;

    raw_mutex_lock(&lk->state);
    __atomic_store_n(&lk->owner_tid, self, __ATOMIC_RELAXED);
    lk->recursion = saved_rec;
    return signaled;
}

void illvm_pal_lock_pulse(void* lock_handle) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return;
    __atomic_add_fetch(&lk->cv_seq, 1, __ATOMIC_RELEASE);
    futex_wake(&lk->cv_seq, 1);
}

void illvm_pal_lock_pulse_all(void* lock_handle) {
    IllvmLinuxLock* lk = (IllvmLinuxLock*)lock_handle;
    if (!lk) return;
    __atomic_add_fetch(&lk->cv_seq, 1, __ATOMIC_RELEASE);
    futex_wake(&lk->cv_seq, 0x7FFFFFFF);
}

/* ======================== 统一 OS 同步对象（Event / Mutex / Semaphore） ======================== */

enum {
    SYNC_KIND_EVENT = 1,
    SYNC_KIND_MUTEX = 2,
    SYNC_KIND_SEMAPHORE = 3
};

typedef struct IllvmLinuxSyncObj {
    int32_t          kind;
    int32_t          manual_reset;
    volatile int32_t guard;
    volatile int32_t seq;
    int32_t          signaled;      /* Event */
    int32_t          owner_tid;     /* Mutex */
    int32_t          recursion;     /* Mutex */
    int32_t          count;         /* Semaphore */
    int32_t          max_count;     /* Semaphore */
} IllvmLinuxSyncObj;

static int32_t sync_try_acquire_locked(IllvmLinuxSyncObj* o, int32_t self) {
    if (o->kind == SYNC_KIND_EVENT) {
        if (!o->signaled) return 0;
        if (!o->manual_reset) o->signaled = 0;
        return 1;
    }
    if (o->kind == SYNC_KIND_MUTEX) {
        if (o->owner_tid == 0) {
            o->owner_tid = self;
            o->recursion = 1;
            return 1;
        }
        if (o->owner_tid == self) {
            o->recursion++;
            return 1;
        }
        return 0;
    }
    if (o->kind == SYNC_KIND_SEMAPHORE) {
        if (o->count > 0) {
            o->count--;
            return 1;
        }
        return 0;
    }
    return 0;
}

void* illvm_pal_event_create(int32_t manual_reset, int32_t initial_state) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)illvm_pal_alloc_zero(sizeof(IllvmLinuxSyncObj));
    if (!o) return (void*)0;
    o->kind = SYNC_KIND_EVENT;
    o->manual_reset = manual_reset ? 1 : 0;
    o->signaled = initial_state ? 1 : 0;
    return o;
}

int32_t illvm_pal_event_set(void* handle) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handle;
    if (!o || o->kind != SYNC_KIND_EVENT) return 0;
    raw_mutex_lock(&o->guard);
    o->signaled = 1;
    __atomic_add_fetch(&o->seq, 1, __ATOMIC_RELEASE);
    raw_mutex_unlock(&o->guard);
    futex_wake(&o->seq, o->manual_reset ? 0x7FFFFFFF : 1);
    return 1;
}

int32_t illvm_pal_event_reset(void* handle) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handle;
    if (!o || o->kind != SYNC_KIND_EVENT) return 0;
    raw_mutex_lock(&o->guard);
    o->signaled = 0;
    raw_mutex_unlock(&o->guard);
    return 1;
}

void* illvm_pal_mutex_create(int32_t initial_owner) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)illvm_pal_alloc_zero(sizeof(IllvmLinuxSyncObj));
    if (!o) return (void*)0;
    o->kind = SYNC_KIND_MUTEX;
    if (initial_owner) {
        o->owner_tid = illvm_pal_current_thread_id();
        o->recursion = 1;
    }
    return o;
}

int32_t illvm_pal_mutex_release(void* handle) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handle;
    if (!o || o->kind != SYNC_KIND_MUTEX) return 0;
    int32_t self = illvm_pal_current_thread_id();
    raw_mutex_lock(&o->guard);
    if (o->owner_tid != self) {
        raw_mutex_unlock(&o->guard);
        return 0;
    }
    int32_t wake = 0;
    if (--o->recursion <= 0) {
        o->owner_tid = 0;
        o->recursion = 0;
        __atomic_add_fetch(&o->seq, 1, __ATOMIC_RELEASE);
        wake = 1;
    }
    raw_mutex_unlock(&o->guard);
    if (wake) futex_wake(&o->seq, 1);
    return 1;
}

void* illvm_pal_semaphore_create(int32_t initial_count, int32_t max_count) {
    if (initial_count < 0 || max_count <= 0 || initial_count > max_count) return (void*)0;
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)illvm_pal_alloc_zero(sizeof(IllvmLinuxSyncObj));
    if (!o) return (void*)0;
    o->kind = SYNC_KIND_SEMAPHORE;
    o->count = initial_count;
    o->max_count = max_count;
    return o;
}

int32_t illvm_pal_semaphore_release(void* handle, int32_t release_count) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handle;
    if (!o || o->kind != SYNC_KIND_SEMAPHORE || release_count <= 0) return -1;
    raw_mutex_lock(&o->guard);
    int32_t prev = o->count;
    if (prev + release_count > o->max_count) {
        raw_mutex_unlock(&o->guard);
        return -1;
    }
    o->count += release_count;
    __atomic_add_fetch(&o->seq, 1, __ATOMIC_RELEASE);
    raw_mutex_unlock(&o->guard);
    futex_wake(&o->seq, release_count);
    return prev;
}

int32_t illvm_pal_sync_wait(void* handle, int32_t timeout_ms) {
    IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handle;
    if (!o) return 0;
    int32_t self = illvm_pal_current_thread_id();
    int64_t deadline = (timeout_ms >= 0) ? (illvm_pal_tick_count64() + (int64_t)timeout_ms) : -1;

    for (;;) {
        raw_mutex_lock(&o->guard);
        if (sync_try_acquire_locked(o, self)) {
            raw_mutex_unlock(&o->guard);
            return 1;
        }
        int32_t seq = __atomic_load_n(&o->seq, __ATOMIC_ACQUIRE);
        raw_mutex_unlock(&o->guard);

        int32_t wait_ms = -1;
        if (deadline >= 0) {
            int64_t rem = deadline - illvm_pal_tick_count64();
            if (rem <= 0) return 0;
            wait_ms = (rem > 0x7FFFFFFFLL) ? 0x7FFFFFFF : (int32_t)rem;
        }
        int64_t r = futex_wait(&o->seq, seq, wait_ms);
        if (r == -LINUX_ETIMEDOUT) return 0;
    }
}

void illvm_pal_sync_close(void* handle) {
    if (handle) illvm_pal_free(handle);
}

int32_t illvm_pal_sync_wait_multiple(void* const* handles, int32_t count, int32_t wait_all, int32_t timeout_ms) {
    if (!handles || count <= 0 || count > 64) return -1;
    int32_t self = illvm_pal_current_thread_id();
    int64_t deadline = (timeout_ms >= 0) ? (illvm_pal_tick_count64() + (int64_t)timeout_ms) : -1;

    if (!wait_all) {
        for (;;) {
            for (int32_t i = 0; i < count; i++) {
                IllvmLinuxSyncObj* o = (IllvmLinuxSyncObj*)handles[i];
                if (!o) return -1;
                raw_mutex_lock(&o->guard);
                int32_t got = sync_try_acquire_locked(o, self);
                raw_mutex_unlock(&o->guard);
                if (got) return i;
            }
            if (deadline >= 0 && illvm_pal_tick_count64() >= deadline) return 258; /* WAIT_TIMEOUT */
            struct linux_timespec ts = { 0, 1000000 }; /* 1ms */
            illvm_syscall2(LINUX_SYS_nanosleep, (int64_t)(uintptr_t)&ts, 0);
        }
    } else {
        for (int32_t i = 0; i < count; i++) {
            int32_t rem_ms = -1;
            if (deadline >= 0) {
                int64_t rem = deadline - illvm_pal_tick_count64();
                if (rem <= 0) return 258;
                rem_ms = (int32_t)rem;
            }
            if (!illvm_pal_sync_wait(handles[i], rem_ms)) return 258;
        }
        return 0;
    }
}

int32_t illvm_pal_sync_signal_and_wait(void* to_signal, void* to_wait_on, int32_t timeout_ms) {
    if (!to_signal || !to_wait_on) return -1;
    IllvmLinuxSyncObj* s = (IllvmLinuxSyncObj*)to_signal;
    if (s->kind == SYNC_KIND_EVENT)          illvm_pal_event_set(to_signal);
    else if (s->kind == SYNC_KIND_MUTEX)     illvm_pal_mutex_release(to_signal);
    else if (s->kind == SYNC_KIND_SEMAPHORE) illvm_pal_semaphore_release(to_signal, 1);
    else return -1;
    return illvm_pal_sync_wait(to_wait_on, timeout_ms) ? 0 : 258;
}

/* ======================== 零 CRT 线程局部存储（TLS） ======================== */

#define ILLVM_TLS_MAX_KEYS    64
#define ILLVM_TLS_MAX_THREADS 512

typedef struct IllvmTlsThreadSlot {
    int32_t tid;
    void*   values[ILLVM_TLS_MAX_KEYS];
} IllvmTlsThreadSlot;

static volatile int32_t   g_tls_next_key = 0;
static volatile int32_t   g_tls_lock = 0;
static IllvmTlsThreadSlot g_tls_table[ILLVM_TLS_MAX_THREADS];

static IllvmTlsThreadSlot* tls_find_or_create(int32_t tid) {
    uint32_t h = ((uint32_t)tid * 2654435761u) & (ILLVM_TLS_MAX_THREADS - 1u);
    for (uint32_t i = 0; i < ILLVM_TLS_MAX_THREADS; i++) {
        uint32_t idx = (h + i) & (ILLVM_TLS_MAX_THREADS - 1u);
        int32_t cur = __atomic_load_n(&g_tls_table[idx].tid, __ATOMIC_ACQUIRE);
        if (cur == tid) return &g_tls_table[idx];
        if (cur == 0) {
            raw_mutex_lock(&g_tls_lock);
            if (g_tls_table[idx].tid == 0) {
                g_tls_table[idx].tid = tid;
                raw_mutex_unlock(&g_tls_lock);
                return &g_tls_table[idx];
            }
            if (g_tls_table[idx].tid == tid) {
                raw_mutex_unlock(&g_tls_lock);
                return &g_tls_table[idx];
            }
            raw_mutex_unlock(&g_tls_lock);
        }
    }
    return (IllvmTlsThreadSlot*)0;
}

uint32_t illvm_pal_tls_alloc(void) {
    int32_t k = __atomic_fetch_add(&g_tls_next_key, 1, __ATOMIC_RELAXED);
    if (k < 0 || k >= ILLVM_TLS_MAX_KEYS) return 0xFFFFFFFFu;
    return (uint32_t)k;
}

void* illvm_pal_tls_get(uint32_t key) {
    if (key >= ILLVM_TLS_MAX_KEYS) return (void*)0;
    int32_t tid = illvm_pal_current_thread_id();
    IllvmTlsThreadSlot* slot = tls_find_or_create(tid);
    return slot ? slot->values[key] : (void*)0;
}

void illvm_pal_tls_set(uint32_t key, void* value) {
    if (key >= ILLVM_TLS_MAX_KEYS) return;
    int32_t tid = illvm_pal_current_thread_id();
    IllvmTlsThreadSlot* slot = tls_find_or_create(tid);
    if (slot) slot->values[key] = value;
}
