/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 时间、线程、ulock 同步与零 CRT TLS
 */
#include "illvm/pal.h"
#include "illvm/arc.h"
#include "darwin_syscall.h"

/* ==================== 系统时间与高精度计时器 ==================== */

static inline uint64_t arm64_cntvct(void) {
    uint64_t v;
    __asm__ volatile("mrs %0, cntvct_el0" : "=r"(v));
    return v;
}

static inline uint64_t arm64_cntfrq(void) {
    uint64_t f;
    __asm__ volatile("mrs %0, cntfrq_el0" : "=r"(f));
    return f ? f : 24000000ULL;
}

int64_t illvm_pal_utc_ticks(void) {
    DarwinTimeval tv;
    darwin_memset(&tv, 0, sizeof(tv));
    illvm_darwin_syscall2(DARWIN_SYS_gettimeofday, (int64_t)(uintptr_t)&tv, 0);
    return DARWIN_DOTNET_UNIX_EPOCH_TICKS
        + tv.tv_sec * DARWIN_TICKS_PER_SECOND
        + (int64_t)tv.tv_usec * 10LL;
}

int64_t illvm_pal_tick_count64(void) {
    uint64_t ticks = arm64_cntvct();
    uint64_t freq = arm64_cntfrq();
    return (int64_t)((ticks / freq) * 1000ULL + ((ticks % freq) * 1000ULL) / freq);
}

int64_t illvm_pal_qpc_ticks(void) {
    return (int64_t)arm64_cntvct();
}

int64_t illvm_pal_qpc_freq(void) {
    return (int64_t)arm64_cntfrq();
}

/* ==================== ulock 原语 ==================== */

static int64_t darwin_ulock_wait(uint32_t* addr, uint32_t expected, uint32_t timeout_us) {
    return illvm_darwin_syscall4(
        DARWIN_SYS_ulock_wait,
        (int64_t)(DARWIN_UL_COMPARE_AND_WAIT | DARWIN_ULF_NO_ERRNO),
        (int64_t)(uintptr_t)addr,
        (int64_t)expected,
        (int64_t)timeout_us);
}

static void darwin_ulock_wake_one(uint32_t* addr) {
    illvm_darwin_syscall3(
        DARWIN_SYS_ulock_wake,
        (int64_t)(DARWIN_UL_COMPARE_AND_WAIT | DARWIN_ULF_NO_ERRNO),
        (int64_t)(uintptr_t)addr,
        0);
}

static void darwin_ulock_wake_all(uint32_t* addr) {
    illvm_darwin_syscall3(
        DARWIN_SYS_ulock_wake,
        (int64_t)(DARWIN_UL_COMPARE_AND_WAIT | DARWIN_ULF_WAKE_ALL | DARWIN_ULF_NO_ERRNO),
        (int64_t)(uintptr_t)addr,
        0);
}

/* ==================== 线程（bsdthread_register / bsdthread_create / bsdthread_terminate） ==================== */

#define DARWIN_THREAD_STACK_SIZE (1024UL * 1024UL) /* 1 MiB */

typedef struct DarwinThread {
    IllvmThreadEntry entry;
    void*            arg;
    void*            stack_base;
    size_t           stack_size;
    uint64_t         tid;
    uint32_t         done;
    uint32_t         started;
} DarwinThread;

static int32_t g_bsdthread_registered = 0;

/* bsdthread 内核启动跳板（XNU bsdthread_register 回调签名） */
static void darwin_bsdthread_start(
    void* pthread_ptr,
    uint32_t mach_port,
    void* (*func)(void*),
    void* func_arg,
    size_t stacksize,
    uint32_t flags)
{
    (void)pthread_ptr;
    (void)func;
    (void)stacksize;
    (void)flags;

    DarwinThread* t = (DarwinThread*)func_arg;
    if (t) {
        t->tid = (uint64_t)illvm_darwin_syscall0(DARWIN_SYS_thread_selfid);
        __atomic_store_n(&t->started, 1u, __ATOMIC_RELEASE);
        darwin_ulock_wake_all(&t->started);

        if (t->entry) {
            /* ILLVM AArch64 swifterror ABI uses x21 for exception propagation; clear before entry */
            __asm__ __volatile__("mov x21, #0" ::: "x21");
            t->entry(t->arg);
        }
        illvm_arc_thread_drain();

        __atomic_store_n(&t->done, 1u, __ATOMIC_RELEASE);
        darwin_ulock_wake_all(&t->done);

        illvm_darwin_syscall4(
            DARWIN_SYS_bsdthread_terminate,
            (int64_t)(uintptr_t)t->stack_base,
            (int64_t)t->stack_size,
            (int64_t)mach_port,
            0);
    } else {
        illvm_darwin_syscall4(DARWIN_SYS_bsdthread_terminate, 0, 0, (int64_t)mach_port, 0);
    }
    for (;;) {
        __asm__ volatile("brk #0");
    }
}

static void darwin_wqthread_stub(void* pthread_ptr, uint32_t mach_port, void* stackaddr, void* item, int32_t reuse, int32_t kevent_count) {
    (void)pthread_ptr; (void)stackaddr; (void)item; (void)reuse; (void)kevent_count;
    illvm_darwin_syscall4(DARWIN_SYS_bsdthread_terminate, 0, 0, (int64_t)mach_port, 0);
}

static void ensure_bsdthread_registered(void) {
    if (__atomic_load_n(&g_bsdthread_registered, __ATOMIC_ACQUIRE)) return;
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_bsdthread_registered, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        illvm_darwin_syscall6(
            DARWIN_SYS_bsdthread_register,
            (int64_t)(uintptr_t)darwin_bsdthread_start,
            (int64_t)(uintptr_t)darwin_wqthread_stub,
            0,
            0,
            0,
            0);
    }
}

void* illvm_pal_thread_create(IllvmThreadEntry entry, void* arg) {
    if (!entry) return (void*)0;
    ensure_bsdthread_registered();
    illvm_arc_enter_multithreaded();

    DarwinThread* t = (DarwinThread*)illvm_pal_alloc_zero(sizeof(DarwinThread));
    if (!t) return (void*)0;

    int64_t stack = illvm_darwin_syscall6(
        DARWIN_SYS_mmap,
        0,
        (int64_t)DARWIN_THREAD_STACK_SIZE,
        DARWIN_PROT_READ | DARWIN_PROT_WRITE,
        DARWIN_MAP_PRIVATE | DARWIN_MAP_ANON,
        -1,
        0);
    if (stack < 0) {
        illvm_pal_free(t);
        return (void*)0;
    }

    t->entry = entry;
    t->arg = arg;
    t->stack_base = (void*)(uintptr_t)stack;
    t->stack_size = DARWIN_THREAD_STACK_SIZE;

    void* stack_top = (void*)((uintptr_t)stack + DARWIN_THREAD_STACK_SIZE);
    int64_t r = illvm_darwin_syscall5(
        DARWIN_SYS_bsdthread_create,
        (int64_t)(uintptr_t)entry,
        (int64_t)(uintptr_t)t,
        (int64_t)(uintptr_t)stack_top,
        (int64_t)(uintptr_t)t,
        (int64_t)DARWIN_PTHREAD_START_CUSTOM);
    if (r < 0) {
        illvm_darwin_syscall2(DARWIN_SYS_munmap, stack, (int64_t)DARWIN_THREAD_STACK_SIZE);
        illvm_pal_free(t);
        return (void*)0;
    }

    while (__atomic_load_n(&t->started, __ATOMIC_ACQUIRE) == 0u) {
        darwin_ulock_wait(&t->started, 0u, 0u);
    }
    return t;
}

void illvm_pal_thread_join(void* handle) {
    if (!handle) return;
    DarwinThread* t = (DarwinThread*)handle;
    while (__atomic_load_n(&t->done, __ATOMIC_ACQUIRE) == 0u) {
        darwin_ulock_wait(&t->done, 0u, 0u);
    }
    illvm_pal_free(t);
}

void illvm_pal_thread_sleep(int32_t milliseconds) {
    if (milliseconds <= 0) {
        illvm_pal_thread_yield();
        return;
    }
    uint32_t dummy = 0;
    int64_t deadline = illvm_pal_tick_count64() + (int64_t)milliseconds;
    for (;;) {
        int64_t now = illvm_pal_tick_count64();
        if (now >= deadline) break;
        int64_t rem_ms = deadline - now;
        uint32_t wait_us = (rem_ms > 4000000LL) ? 4000000000u : (uint32_t)(rem_ms * 1000LL);
        if (wait_us == 0) wait_us = 1;
        darwin_ulock_wait(&dummy, 0u, wait_us);
    }
}

int32_t illvm_pal_thread_yield(void) {
    __asm__ volatile("yield");
    return 1;
}

int32_t illvm_pal_current_thread_id(void) {
    return (int32_t)(uint32_t)illvm_darwin_syscall0(DARWIN_SYS_thread_selfid);
}

int32_t illvm_pal_thread_get_id(void* handle) {
    if (!handle) return 0;
    return (int32_t)(uint32_t)((DarwinThread*)handle)->tid;
}

/* ==================== 轻量独占锁与条件变量（ulock） ==================== */

typedef struct DarwinLock {
    uint32_t state;      /* 0=unlocked, 1=locked(no waiters), 2=locked(with waiters) */
    uint32_t cond_seq;
} DarwinLock;

void* illvm_pal_lock_create(void) {
    return illvm_pal_alloc_zero(sizeof(DarwinLock));
}

void illvm_pal_lock_enter(void* lock_handle) {
    if (!lock_handle) return;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    uint32_t c = 0;
    if (__atomic_compare_exchange_n(&lk->state, &c, 1u, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) {
        return;
    }
    for (;;) {
        if (c == 2u || __atomic_compare_exchange_n(&lk->state, &c, 2u, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) {
            darwin_ulock_wait(&lk->state, 2u, 0u);
        }
        c = 0;
        if (__atomic_compare_exchange_n(&lk->state, &c, 2u, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED)) {
            return;
        }
    }
}

int32_t illvm_pal_lock_try_enter(void* lock_handle) {
    if (!lock_handle) return 0;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    uint32_t expected = 0;
    return __atomic_compare_exchange_n(&lk->state, &expected, 1u, 0, __ATOMIC_ACQUIRE, __ATOMIC_RELAXED) ? 1 : 0;
}

void illvm_pal_lock_exit(void* lock_handle) {
    if (!lock_handle) return;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    if (__atomic_sub_fetch(&lk->state, 1u, __ATOMIC_RELEASE) != 0u) {
        __atomic_store_n(&lk->state, 0u, __ATOMIC_RELEASE);
        darwin_ulock_wake_one(&lk->state);
    }
}

void illvm_pal_lock_destroy(void* lock_handle) {
    illvm_pal_free(lock_handle);
}

int32_t illvm_pal_lock_wait(void* lock_handle, int32_t timeout_ms) {
    if (!lock_handle) return 0;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    uint32_t seq = __atomic_load_n(&lk->cond_seq, __ATOMIC_ACQUIRE);
    illvm_pal_lock_exit(lock_handle);

    int32_t signaled = 0;
    if (timeout_ms < 0) {
        while (__atomic_load_n(&lk->cond_seq, __ATOMIC_ACQUIRE) == seq) {
            darwin_ulock_wait(&lk->cond_seq, seq, 0u);
        }
        signaled = 1;
    } else if (timeout_ms > 0) {
        int64_t deadline = illvm_pal_tick_count64() + (int64_t)timeout_ms;
        for (;;) {
            if (__atomic_load_n(&lk->cond_seq, __ATOMIC_ACQUIRE) != seq) {
                signaled = 1;
                break;
            }
            int64_t rem = deadline - illvm_pal_tick_count64();
            if (rem <= 0) break;
            uint32_t us = (rem > 4000000LL) ? 4000000000u : (uint32_t)(rem * 1000LL);
            darwin_ulock_wait(&lk->cond_seq, seq, us ? us : 1u);
        }
    }

    illvm_pal_lock_enter(lock_handle);
    return signaled;
}

void illvm_pal_lock_pulse(void* lock_handle) {
    if (!lock_handle) return;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    __atomic_add_fetch(&lk->cond_seq, 1u, __ATOMIC_RELEASE);
    darwin_ulock_wake_one(&lk->cond_seq);
}

void illvm_pal_lock_pulse_all(void* lock_handle) {
    if (!lock_handle) return;
    DarwinLock* lk = (DarwinLock*)lock_handle;
    __atomic_add_fetch(&lk->cond_seq, 1u, __ATOMIC_RELEASE);
    darwin_ulock_wake_all(&lk->cond_seq);
}

/* ==================== OS 同步对象（Event / Mutex / Semaphore） ==================== */

#define SYNC_KIND_EVENT     1
#define SYNC_KIND_MUTEX     2
#define SYNC_KIND_SEMAPHORE 3

typedef struct DarwinSyncObj {
    int32_t  kind;
    int32_t  manual_reset;
    uint32_t state;      /* Event: 0/1; Semaphore: count */
    int32_t  max_count;
    int32_t  owner_tid;  /* Mutex owner */
    int32_t  recursion;  /* Mutex recursion */
    uint32_t guard;      /* spinlock protecting fields */
    uint32_t notify_seq; /* ulock wait word */
} DarwinSyncObj;

static uint32_t g_global_sync_seq = 0;

static void sync_guard_lock(DarwinSyncObj* s) {
    while (__atomic_exchange_n(&s->guard, 1u, __ATOMIC_ACQUIRE) != 0u) {
        __asm__ volatile("yield");
    }
}

static void sync_guard_unlock(DarwinSyncObj* s) {
    __atomic_store_n(&s->guard, 0u, __ATOMIC_RELEASE);
}

static void sync_notify(DarwinSyncObj* s, int32_t wake_all) {
    __atomic_add_fetch(&s->notify_seq, 1u, __ATOMIC_RELEASE);
    if (wake_all) darwin_ulock_wake_all(&s->notify_seq);
    else          darwin_ulock_wake_one(&s->notify_seq);
    __atomic_add_fetch(&g_global_sync_seq, 1u, __ATOMIC_RELEASE);
    darwin_ulock_wake_all(&g_global_sync_seq);
}

static int32_t sync_try_acquire(DarwinSyncObj* s) {
    int32_t ok = 0;
    sync_guard_lock(s);
    if (s->kind == SYNC_KIND_EVENT) {
        if (s->state != 0u) {
            if (!s->manual_reset) s->state = 0u;
            ok = 1;
        }
    } else if (s->kind == SYNC_KIND_MUTEX) {
        int32_t tid = illvm_pal_current_thread_id();
        if (s->owner_tid == 0) {
            s->owner_tid = tid;
            s->recursion = 1;
            ok = 1;
        } else if (s->owner_tid == tid) {
            s->recursion++;
            ok = 1;
        }
    } else if (s->kind == SYNC_KIND_SEMAPHORE) {
        if (s->state > 0u) {
            s->state--;
            ok = 1;
        }
    }
    sync_guard_unlock(s);
    return ok;
}

static int32_t sync_is_signaled_peek(DarwinSyncObj* s) {
    int32_t ok = 0;
    sync_guard_lock(s);
    if (s->kind == SYNC_KIND_EVENT) {
        ok = (s->state != 0u) ? 1 : 0;
    } else if (s->kind == SYNC_KIND_MUTEX) {
        int32_t tid = illvm_pal_current_thread_id();
        ok = (s->owner_tid == 0 || s->owner_tid == tid) ? 1 : 0;
    } else if (s->kind == SYNC_KIND_SEMAPHORE) {
        ok = (s->state > 0u) ? 1 : 0;
    }
    sync_guard_unlock(s);
    return ok;
}

void* illvm_pal_event_create(int32_t manual_reset, int32_t initial_state) {
    DarwinSyncObj* s = (DarwinSyncObj*)illvm_pal_alloc_zero(sizeof(DarwinSyncObj));
    if (!s) return (void*)0;
    s->kind = SYNC_KIND_EVENT;
    s->manual_reset = manual_reset ? 1 : 0;
    s->state = initial_state ? 1u : 0u;
    return s;
}

int32_t illvm_pal_event_set(void* handle) {
    if (!handle) return 0;
    DarwinSyncObj* s = (DarwinSyncObj*)handle;
    if (s->kind != SYNC_KIND_EVENT) return 0;
    sync_guard_lock(s);
    s->state = 1u;
    int32_t wake_all = s->manual_reset;
    sync_guard_unlock(s);
    sync_notify(s, wake_all);
    return 1;
}

int32_t illvm_pal_event_reset(void* handle) {
    if (!handle) return 0;
    DarwinSyncObj* s = (DarwinSyncObj*)handle;
    if (s->kind != SYNC_KIND_EVENT) return 0;
    sync_guard_lock(s);
    s->state = 0u;
    sync_guard_unlock(s);
    return 1;
}

void* illvm_pal_mutex_create(int32_t initial_owner) {
    DarwinSyncObj* s = (DarwinSyncObj*)illvm_pal_alloc_zero(sizeof(DarwinSyncObj));
    if (!s) return (void*)0;
    s->kind = SYNC_KIND_MUTEX;
    if (initial_owner) {
        s->owner_tid = illvm_pal_current_thread_id();
        s->recursion = 1;
    }
    return s;
}

int32_t illvm_pal_mutex_release(void* handle) {
    if (!handle) return 0;
    DarwinSyncObj* s = (DarwinSyncObj*)handle;
    if (s->kind != SYNC_KIND_MUTEX) return 0;
    int32_t tid = illvm_pal_current_thread_id();
    int32_t wake = 0;
    sync_guard_lock(s);
    if (s->owner_tid != tid || s->recursion <= 0) {
        sync_guard_unlock(s);
        return 0;
    }
    s->recursion--;
    if (s->recursion == 0) {
        s->owner_tid = 0;
        wake = 1;
    }
    sync_guard_unlock(s);
    if (wake) sync_notify(s, 0);
    return 1;
}

void* illvm_pal_semaphore_create(int32_t initial_count, int32_t max_count) {
    if (initial_count < 0 || max_count <= 0 || initial_count > max_count) return (void*)0;
    DarwinSyncObj* s = (DarwinSyncObj*)illvm_pal_alloc_zero(sizeof(DarwinSyncObj));
    if (!s) return (void*)0;
    s->kind = SYNC_KIND_SEMAPHORE;
    s->state = (uint32_t)initial_count;
    s->max_count = max_count;
    return s;
}

int32_t illvm_pal_semaphore_release(void* handle, int32_t release_count) {
    if (!handle || release_count <= 0) return -1;
    DarwinSyncObj* s = (DarwinSyncObj*)handle;
    if (s->kind != SYNC_KIND_SEMAPHORE) return -1;
    sync_guard_lock(s);
    int32_t prev = (int32_t)s->state;
    if (prev + release_count > s->max_count) {
        sync_guard_unlock(s);
        return -1;
    }
    s->state = (uint32_t)(prev + release_count);
    sync_guard_unlock(s);
    sync_notify(s, release_count > 1);
    return prev;
}

int32_t illvm_pal_sync_wait(void* handle, int32_t timeout_ms) {
    if (!handle) return 0;
    DarwinSyncObj* s = (DarwinSyncObj*)handle;
    if (sync_try_acquire(s)) return 1;
    if (timeout_ms == 0) return 0;

    int64_t deadline = (timeout_ms > 0) ? (illvm_pal_tick_count64() + (int64_t)timeout_ms) : 0;
    for (;;) {
        uint32_t seq = __atomic_load_n(&s->notify_seq, __ATOMIC_ACQUIRE);
        if (sync_try_acquire(s)) return 1;
        if (timeout_ms < 0) {
            darwin_ulock_wait(&s->notify_seq, seq, 0u);
        } else {
            int64_t rem = deadline - illvm_pal_tick_count64();
            if (rem <= 0) return 0;
            uint32_t us = (rem > 4000000LL) ? 4000000000u : (uint32_t)(rem * 1000LL);
            darwin_ulock_wait(&s->notify_seq, seq, us ? us : 1u);
        }
    }
}

void illvm_pal_sync_close(void* handle) {
    illvm_pal_free(handle);
}

#define DARWIN_WAIT_TIMEOUT 0x00000102

int32_t illvm_pal_sync_wait_multiple(void* const* handles, int32_t count, int32_t wait_all, int32_t timeout_ms) {
    if (!handles || count <= 0 || count > 64) return -1;
    int64_t deadline = (timeout_ms > 0) ? (illvm_pal_tick_count64() + (int64_t)timeout_ms) : 0;

    for (;;) {
        uint32_t gseq = __atomic_load_n(&g_global_sync_seq, __ATOMIC_ACQUIRE);
        if (!wait_all) {
            for (int32_t i = 0; i < count; i++) {
                if (handles[i] && sync_try_acquire((DarwinSyncObj*)handles[i])) {
                    return i;
                }
            }
        } else {
            int32_t all_ready = 1;
            for (int32_t i = 0; i < count; i++) {
                if (!handles[i] || !sync_is_signaled_peek((DarwinSyncObj*)handles[i])) {
                    all_ready = 0;
                    break;
                }
            }
            if (all_ready) {
                int32_t acquired = 0;
                for (int32_t i = 0; i < count; i++) {
                    if (sync_try_acquire((DarwinSyncObj*)handles[i])) {
                        acquired++;
                    } else {
                        break;
                    }
                }
                if (acquired == count) return 0;
            }
        }

        if (timeout_ms == 0) return DARWIN_WAIT_TIMEOUT;
        if (timeout_ms < 0) {
            darwin_ulock_wait(&g_global_sync_seq, gseq, 0u);
        } else {
            int64_t rem = deadline - illvm_pal_tick_count64();
            if (rem <= 0) return DARWIN_WAIT_TIMEOUT;
            uint32_t us = (rem > 4000000LL) ? 4000000000u : (uint32_t)(rem * 1000LL);
            darwin_ulock_wait(&g_global_sync_seq, gseq, us ? us : 1u);
        }
    }
}

int32_t illvm_pal_sync_signal_and_wait(void* to_signal, void* to_wait_on, int32_t timeout_ms) {
    if (!to_signal || !to_wait_on) return -1;
    DarwinSyncObj* sig = (DarwinSyncObj*)to_signal;
    int32_t ok = 0;
    if (sig->kind == SYNC_KIND_EVENT)          ok = illvm_pal_event_set(to_signal);
    else if (sig->kind == SYNC_KIND_MUTEX)     ok = illvm_pal_mutex_release(to_signal);
    else if (sig->kind == SYNC_KIND_SEMAPHORE) ok = (illvm_pal_semaphore_release(to_signal, 1) >= 0) ? 1 : 0;
    if (!ok) return -1;
    return illvm_pal_sync_wait(to_wait_on, timeout_ms) ? 0 : DARWIN_WAIT_TIMEOUT;
}

/* ==================== 零 CRT 线程局部存储（TLS 表，按 thread_selfid 哈希） ==================== */

#define DARWIN_TLS_MAX_KEYS    64
#define DARWIN_TLS_MAX_THREADS 256

typedef struct DarwinTlsThreadSlot {
    uint64_t tid;
    void*    values[DARWIN_TLS_MAX_KEYS];
} DarwinTlsThreadSlot;

static uint32_t g_tls_next_key = 1;
static DarwinTlsThreadSlot g_tls_table[DARWIN_TLS_MAX_THREADS];
static uint32_t g_tls_lock = 0;

static void tls_lock(void) {
    while (__atomic_exchange_n(&g_tls_lock, 1u, __ATOMIC_ACQUIRE) != 0u) {
        __asm__ volatile("yield");
    }
}

static void tls_unlock(void) {
    __atomic_store_n(&g_tls_lock, 0u, __ATOMIC_RELEASE);
}

static DarwinTlsThreadSlot* tls_find_or_create_slot(uint64_t tid, int32_t create) {
    uint32_t start = (uint32_t)(tid % DARWIN_TLS_MAX_THREADS);
    for (uint32_t i = 0; i < DARWIN_TLS_MAX_THREADS; i++) {
        uint32_t idx = (start + i) % DARWIN_TLS_MAX_THREADS;
        if (g_tls_table[idx].tid == tid) return &g_tls_table[idx];
        if (g_tls_table[idx].tid == 0) {
            if (!create) return (DarwinTlsThreadSlot*)0;
            g_tls_table[idx].tid = tid;
            return &g_tls_table[idx];
        }
    }
    return (DarwinTlsThreadSlot*)0;
}

uint32_t illvm_pal_tls_alloc(void) {
    uint32_t key = __atomic_fetch_add(&g_tls_next_key, 1u, __ATOMIC_RELAXED);
    return (key < DARWIN_TLS_MAX_KEYS) ? key : 0u;
}

void* illvm_pal_tls_get(uint32_t key) {
    if (key == 0 || key >= DARWIN_TLS_MAX_KEYS) return (void*)0;
    uint64_t tid = (uint64_t)illvm_darwin_syscall0(DARWIN_SYS_thread_selfid);
    if (tid == 0) tid = 1;
    tls_lock();
    DarwinTlsThreadSlot* slot = tls_find_or_create_slot(tid, 0);
    void* val = slot ? slot->values[key] : (void*)0;
    tls_unlock();
    return val;
}

void illvm_pal_tls_set(uint32_t key, void* value) {
    if (key == 0 || key >= DARWIN_TLS_MAX_KEYS) return;
    uint64_t tid = (uint64_t)illvm_darwin_syscall0(DARWIN_SYS_thread_selfid);
    if (tid == 0) tid = 1;
    tls_lock();
    DarwinTlsThreadSlot* slot = tls_find_or_create_slot(tid, 1);
    if (slot) slot->values[key] = value;
    tls_unlock();
}
