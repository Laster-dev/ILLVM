/*
 * 平台无关的异步任务调度内核：
 * - 工作线程池（按需惰性启动，进程退出前优雅关闭，0 ARC 泄漏）
 * - 精准计时器最小堆（支撑 Task.Delay，0 阻塞工作线程）
 * - 对称转移（Symmetric Transfer）Trampoline（O(1) 栈深度，彻底防止深层同步 await 爆栈）
 * - Zero-Pin 异步 IO 桥接（直连 pal_async Proactor 事件循环）
 */
#include "illvm/async.h"
#include "illvm/pal_async.h"
#include "illvm/pal.h"
#include "illvm/arc.h"
#include "illvm/exception.h"

extern void* illvm_rt_invoke_action(void* dlg_ptr);
extern void* illvm_rt_invoke_action_i32_i32(void* dlg_ptr, int32_t a, int32_t b);
extern void* illvm_rt_invoke_action_i64_i32(void* dlg_ptr, int64_t a, int32_t b);
extern void* illvm_rt_invoke_action_i32_u32_i32_i32(void* dlg_ptr, int32_t a, uint32_t b, int32_t c, int32_t d);

static void invoke_action(void* dlg_ptr) {
    void* sw_ex = illvm_rt_invoke_action(dlg_ptr);
    if (sw_ex) illvm_arc_release(sw_ex);
    void* ex = illvm_eh_take();
    if (ex) illvm_arc_release(ex);
}

static void invoke_action_i32_i32(void* dlg_ptr, int32_t a, int32_t b) {
    void* sw_ex = illvm_rt_invoke_action_i32_i32(dlg_ptr, a, b);
    if (sw_ex) illvm_arc_release(sw_ex);
    void* ex = illvm_eh_take();
    if (ex) illvm_arc_release(ex);
}

/* === 1. 对称转移（Symmetric Transfer）线程局部 Trampoline === */
typedef struct InlineNode {
    void*              action;
    struct InlineNode* next;
} InlineNode;

typedef struct InlineQueue {
    int32_t     active;
    InlineNode* head;
    InlineNode* tail;
} InlineQueue;

static uint32_t g_inline_tls = 0xFFFFFFFFu;
static uint32_t g_pool_tls = 0xFFFFFFFFu;

int32_t illvm_async_is_pool_thread(void) {
    uint32_t key = __atomic_load_n(&g_pool_tls, __ATOMIC_ACQUIRE);
    if (key == 0xFFFFFFFFu) return 0;
    return illvm_pal_tls_get(key) != (void*)0 ? 1 : 0;
}

static InlineQueue* get_inline_queue(void) {
    uint32_t key = __atomic_load_n(&g_inline_tls, __ATOMIC_ACQUIRE);
    if (key == 0xFFFFFFFFu) {
        uint32_t fresh = illvm_pal_tls_alloc();
        uint32_t expected = 0xFFFFFFFFu;
        if (__atomic_compare_exchange_n(&g_inline_tls, &expected, fresh, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE))
            key = fresh;
        else
            key = expected;
    }
    InlineQueue* q = (InlineQueue*)illvm_pal_tls_get(key);
    if (!q) {
        q = (InlineQueue*)illvm_pal_alloc_zero(sizeof(InlineQueue));
        illvm_pal_tls_set(key, q);
    }
    return q;
}

void illvm_async_run_or_enqueue_inline(void* action_delegate) {
    if (!action_delegate) return;
    InlineQueue* q = get_inline_queue();
    if (!q) {
        invoke_action(action_delegate);
        return;
    }
    if (q->active) {
        InlineNode* node = (InlineNode*)illvm_pal_alloc(sizeof(InlineNode));
        if (!node) {
            invoke_action(action_delegate);
            return;
        }
        illvm_arc_retain(action_delegate);
        node->action = action_delegate;
        node->next = (InlineNode*)0;
        if (q->tail) q->tail->next = node;
        else q->head = node;
        q->tail = node;
        return;
    }
    q->active = 1;
    illvm_arc_retain(action_delegate);
    invoke_action(action_delegate);
    illvm_arc_release(action_delegate);

    while (q->head) {
        InlineNode* node = q->head;
        q->head = node->next;
        if (!q->head) q->tail = (InlineNode*)0;
        void* act = node->action;
        illvm_pal_free(node);
        invoke_action(act);
        illvm_arc_release(act);
    }
    q->active = 0;
}

/* === 2. 工作线程池 + 计时器最小堆 + IOCP 事件循环 === */
typedef struct WorkNode {
    void*            action;
    struct WorkNode* next;
} WorkNode;

typedef struct TimerEntry {
    int64_t due_ms;
    void*   action;
} TimerEntry;

#define ILLVM_MAX_WORKERS 64
#define ILLVM_INIT_WORKERS_CAP 16

static int32_t         g_pool_inited = 0;
static int32_t         g_pool_shutdown = 0;
static void*           g_work_lock = (void*)0;
static void*           g_work_sem = (void*)0;
/* 后进先出（LIFO）工作栈：对齐 .NET ThreadPool 的线程本地队列语义，
 * 使递归 QueueUserWorkItem 深度优先执行，避免全局 FIFO 广度优先导致队列指数膨胀。 */
static WorkNode*       g_work_head = (WorkNode*)0;
static void*           g_workers[ILLVM_MAX_WORKERS];
static int32_t         g_worker_count = 0;
static int32_t         g_active_workers = 0;
static int32_t         g_pending_work = 0;

static void*           g_timer_lock = (void*)0;
static void*           g_timer_event = (void*)0;
static void*           g_timer_thread = (void*)0;
static TimerEntry*     g_timer_heap = (TimerEntry*)0;
static int32_t         g_timer_count = 0;
static int32_t         g_timer_cap = 0;

static IllvmAsyncLoop* g_io_loop = (IllvmAsyncLoop*)0;
static void*           g_io_thread = (void*)0;
static int32_t         g_io_inited = 0;

static void worker_loop(void* arg) {
    (void)arg;
    illvm_pal_tls_set(g_pool_tls, (void*)1);
    while (1) {
        illvm_pal_sync_wait(g_work_sem, -1);
        illvm_pal_lock_enter(g_work_lock);
        WorkNode* node = g_work_head;
        if (node) {
            g_work_head = node->next;
            if (g_pending_work > 0) g_pending_work--;
        }
        int32_t stop = __atomic_load_n(&g_pool_shutdown, __ATOMIC_ACQUIRE);
        illvm_pal_lock_exit(g_work_lock);

        if (node) {
            __atomic_fetch_add(&g_active_workers, 1, __ATOMIC_ACQ_REL);
            void* act = node->action;
            illvm_pal_free(node);
            invoke_action(act);
            illvm_arc_release(act);
            __atomic_fetch_sub(&g_active_workers, 1, __ATOMIC_ACQ_REL);
        } else if (stop) {
            break;
        }
    }
}

static void timer_heap_push_locked(int64_t due_ms, void* action) {
    if (g_timer_count >= g_timer_cap) {
        int32_t new_cap = g_timer_cap > 0 ? g_timer_cap * 2 : 32;
        TimerEntry* next = (TimerEntry*)illvm_pal_alloc((size_t)new_cap * sizeof(TimerEntry));
        if (!next) return;
        for (int32_t i = 0; i < g_timer_count; i++) next[i] = g_timer_heap[i];
        if (g_timer_heap) illvm_pal_free(g_timer_heap);
        g_timer_heap = next;
        g_timer_cap = new_cap;
    }
    int32_t idx = g_timer_count++;
    g_timer_heap[idx].due_ms = due_ms;
    g_timer_heap[idx].action = action;
    while (idx > 0) {
        int32_t p = (idx - 1) / 2;
        if (g_timer_heap[p].due_ms <= g_timer_heap[idx].due_ms) break;
        TimerEntry tmp = g_timer_heap[p];
        g_timer_heap[p] = g_timer_heap[idx];
        g_timer_heap[idx] = tmp;
        idx = p;
    }
}

static TimerEntry timer_heap_pop_locked(void) {
    TimerEntry top = g_timer_heap[0];
    g_timer_count--;
    if (g_timer_count > 0) {
        g_timer_heap[0] = g_timer_heap[g_timer_count];
        int32_t idx = 0;
        while (1) {
            int32_t l = idx * 2 + 1;
            int32_t r = idx * 2 + 2;
            int32_t s = idx;
            if (l < g_timer_count && g_timer_heap[l].due_ms < g_timer_heap[s].due_ms) s = l;
            if (r < g_timer_count && g_timer_heap[r].due_ms < g_timer_heap[s].due_ms) s = r;
            if (s == idx) break;
            TimerEntry tmp = g_timer_heap[idx];
            g_timer_heap[idx] = g_timer_heap[s];
            g_timer_heap[s] = tmp;
            idx = s;
        }
    }
    return top;
}

static void timer_loop(void* arg) {
    (void)arg;
    while (1) {
        int32_t wait_ms = -1;
        void* ready_action = (void*)0;

        illvm_pal_lock_enter(g_timer_lock);
        if (__atomic_load_n(&g_pool_shutdown, __ATOMIC_ACQUIRE)) {
            illvm_pal_lock_exit(g_timer_lock);
            break;
        }
        if (g_timer_count > 0) {
            int64_t now = illvm_pal_tick_count64();
            if (g_timer_heap[0].due_ms <= now) {
                TimerEntry top = timer_heap_pop_locked();
                ready_action = top.action;
            } else {
                int64_t diff = g_timer_heap[0].due_ms - now;
                wait_ms = (diff > 60000) ? 60000 : (int32_t)diff;
                if (wait_ms < 1) wait_ms = 1;
            }
        }
        illvm_pal_lock_exit(g_timer_lock);

        if (ready_action) {
            illvm_async_post_work(ready_action);
            illvm_arc_release(ready_action);
            continue;
        }
        illvm_pal_sync_wait(g_timer_event, wait_ms);
    }
}

static void ensure_pool(void) {
    if (__atomic_load_n(&g_pool_inited, __ATOMIC_ACQUIRE) == 2) return;
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_pool_inited, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        g_work_lock = illvm_pal_lock_create();
        g_work_sem = illvm_pal_semaphore_create(0, 0x7FFFFFFF);
        g_timer_lock = illvm_pal_lock_create();
        g_timer_event = illvm_pal_event_create(0 /* auto-reset */, 0);
        g_pool_tls = illvm_pal_tls_alloc();

        int32_t cpus = illvm_pal_processor_count();
        if (cpus < 2) cpus = 2;
        if (cpus > ILLVM_INIT_WORKERS_CAP) cpus = ILLVM_INIT_WORKERS_CAP;
        g_worker_count = cpus;
        for (int32_t i = 0; i < g_worker_count; i++) {
            g_workers[i] = illvm_pal_thread_create(worker_loop, (void*)0);
        }
        g_timer_thread = illvm_pal_thread_create(timer_loop, (void*)0);
        __atomic_store_n(&g_pool_inited, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_pool_inited, __ATOMIC_ACQUIRE) != 2) {
            illvm_pal_thread_yield();
        }
    }
}

void illvm_async_post_work(void* action_delegate) {
    if (!action_delegate) return;
    ensure_pool();
    WorkNode* node = (WorkNode*)illvm_pal_alloc(sizeof(WorkNode));
    if (!node) return;
    illvm_arc_retain(action_delegate);
    node->action = action_delegate;
    node->next = (WorkNode*)0;

    illvm_pal_lock_enter(g_work_lock);
    node->next = g_work_head;
    g_work_head = node;
    g_pending_work++;
    int32_t active = __atomic_load_n(&g_active_workers, __ATOMIC_ACQUIRE);
    if (!__atomic_load_n(&g_pool_shutdown, __ATOMIC_ACQUIRE) &&
        g_worker_count < ILLVM_MAX_WORKERS &&
        (active + g_pending_work) > g_worker_count) {
        void* extra = illvm_pal_thread_create(worker_loop, (void*)0);
        if (extra) {
            g_workers[g_worker_count++] = extra;
        }
    }
    illvm_pal_lock_exit(g_work_lock);

    illvm_pal_semaphore_release(g_work_sem, 1);
}

void illvm_async_schedule_timer(int32_t delay_ms, void* action_delegate) {
    if (!action_delegate) return;
    if (delay_ms <= 0) {
        illvm_async_post_work(action_delegate);
        return;
    }
    ensure_pool();
    illvm_arc_retain(action_delegate);
    int64_t due = illvm_pal_tick_count64() + (int64_t)delay_ms;
    illvm_pal_lock_enter(g_timer_lock);
    timer_heap_push_locked(due, action_delegate);
    illvm_pal_lock_exit(g_timer_lock);
    illvm_pal_event_set(g_timer_event);
}

/* === 3. Zero-Pin 异步 IO 事件循环 === */
static void io_loop_thread(void* arg) {
    (void)arg;
    while (!__atomic_load_n(&g_pool_shutdown, __ATOMIC_ACQUIRE)) {
        int32_t rc = illvm_pal_async_loop_poll(g_io_loop, 200);
        if (rc < 0) break;
    }
}

static IllvmAsyncLoop* ensure_io_loop(void) {
    if (__atomic_load_n(&g_io_inited, __ATOMIC_ACQUIRE) == 2) return g_io_loop;
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_io_inited, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        g_io_loop = illvm_pal_async_loop_create();
        if (g_io_loop) {
            g_io_thread = illvm_pal_thread_create(io_loop_thread, (void*)0);
        }
        __atomic_store_n(&g_io_inited, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_io_inited, __ATOMIC_ACQUIRE) != 2) {
            illvm_pal_thread_yield();
        }
    }
    return g_io_loop;
}

static void on_io_complete_trampoline(void* ctx, int32_t nbytes, int32_t err) {
    if (!ctx) return;
    invoke_action_i32_i32(ctx, nbytes, err);
    illvm_arc_release(ctx);
}

static void invoke_action_i64_i32(void* dlg_ptr, int64_t a, int32_t b) {
    void* sw_ex = illvm_rt_invoke_action_i64_i32(dlg_ptr, a, b);
    if (sw_ex) illvm_arc_release(sw_ex);
    void* ex = illvm_eh_take();
    if (ex) illvm_arc_release(ex);
}

static void on_accept_complete_trampoline(void* ctx, int64_t accepted_sock, int32_t err) {
    if (!ctx) return;
    invoke_action_i64_i32(ctx, accepted_sock, err);
    illvm_arc_release(ctx);
}

static void on_recvfrom_complete_trampoline(void* ctx, int32_t nbytes, uint32_t ip_net, int32_t port, int32_t err) {
    if (!ctx) return;
    void* sw_ex = illvm_rt_invoke_action_i32_u32_i32_i32(ctx, nbytes, ip_net, port, err);
    if (sw_ex) illvm_arc_release(sw_ex);
    void* ex = illvm_eh_take();
    if (ex) illvm_arc_release(ex);
    illvm_arc_release(ctx);
}

int32_t illvm_async_sock_recv(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, void* on_complete) {
    if (!buffer || !on_complete || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    uint8_t* ptr = (uint8_t*)(buffer + 1) + offset;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_recv(loop, sock, buffer, ptr, count, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_sock_send(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, void* on_complete) {
    if (!buffer || !on_complete || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    const uint8_t* ptr = (const uint8_t*)(buffer + 1) + offset;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_send(loop, sock, buffer, ptr, count, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_sock_accept(int64_t listen_sock, void* on_complete) {
    if (listen_sock < 0 || !on_complete) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_accept(loop, listen_sock, on_accept_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_sock_connect_v4(int64_t sock, uint32_t ip_net, int32_t port, void* on_complete) {
    if (sock < 0 || !on_complete) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_connect_v4(loop, sock, ip_net, port, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_sock_recvfrom_v4(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, void* on_complete) {
    if (!buffer || !on_complete || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    uint8_t* ptr = (uint8_t*)(buffer + 1) + offset;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_recvfrom_v4(loop, sock, buffer, ptr, count, on_recvfrom_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_sock_sendto_v4(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, uint32_t ip_net, int32_t port, void* on_complete) {
    if (!buffer || !on_complete || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    const uint8_t* ptr = (const uint8_t*)(buffer + 1) + offset;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_sock_sendto_v4(loop, sock, buffer, ptr, count, ip_net, port, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

void* illvm_async_file_open(IllvmString* path, int32_t mode, int32_t access, int32_t share) {
    if (!path || path->length == 0) return (void*)0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return (void*)0;
    return illvm_pal_async_file_open(loop, path->data, mode, access, share);
}

int32_t illvm_async_file_read(void* handle, int64_t offset, IllvmArray* buffer, int32_t offset_in_buf, int32_t count, void* on_complete) {
    if (!handle || !buffer || !on_complete || offset_in_buf < 0 || count < 0 || offset_in_buf + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    uint8_t* ptr = (uint8_t*)(buffer + 1) + offset_in_buf;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_file_read(loop, handle, offset, buffer, ptr, count, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

int32_t illvm_async_file_write(void* handle, int64_t offset, IllvmArray* buffer, int32_t offset_in_buf, int32_t count, void* on_complete) {
    if (!handle || !buffer || !on_complete || offset_in_buf < 0 || count < 0 || offset_in_buf + count > buffer->length) return 0;
    IllvmAsyncLoop* loop = ensure_io_loop();
    if (!loop) return 0;
    const uint8_t* ptr = (const uint8_t*)(buffer + 1) + offset_in_buf;
    illvm_arc_retain(on_complete);
    int32_t ok = illvm_pal_async_file_write(loop, handle, offset, buffer, ptr, count, on_io_complete_trampoline, on_complete);
    if (!ok) illvm_arc_release(on_complete);
    return ok;
}

void illvm_async_file_close(void* handle) {
    illvm_pal_async_file_close(handle);
}

void illvm_async_debug_register_task(void* task, const char* method_name) {
    (void)task; (void)method_name;
}

void illvm_async_debug_unregister_task(void* task) {
    (void)task;
}

void illvm_async_shutdown(void) {
    int32_t pool_ready = __atomic_load_n(&g_pool_inited, __ATOMIC_ACQUIRE) == 2;
    int32_t io_ready = __atomic_load_n(&g_io_inited, __ATOMIC_ACQUIRE) == 2;
    if (!pool_ready && !io_ready) return;

    __atomic_store_n(&g_pool_shutdown, 1, __ATOMIC_RELEASE);

    if (io_ready && g_io_loop) {
        illvm_pal_async_loop_wake(g_io_loop);
        if (g_io_thread) {
            illvm_pal_thread_join(g_io_thread);
            g_io_thread = (void*)0;
        }
        illvm_pal_async_loop_destroy(g_io_loop);
        g_io_loop = (IllvmAsyncLoop*)0;
    }

    if (pool_ready) {
        illvm_pal_event_set(g_timer_event);
        if (g_timer_thread) {
            illvm_pal_thread_join(g_timer_thread);
            g_timer_thread = (void*)0;
        }
        illvm_pal_lock_enter(g_work_lock);
        int32_t total_workers = g_worker_count;
        illvm_pal_lock_exit(g_work_lock);
        if (total_workers > 0) {
            illvm_pal_semaphore_release(g_work_sem, total_workers);
            for (int32_t i = 0; i < total_workers; i++) {
                if (g_workers[i]) {
                    illvm_pal_thread_join(g_workers[i]);
                    g_workers[i] = (void*)0;
                }
            }
            g_worker_count = 0;
        }
        /* 释放队列中未执行的残留委托，确保 0 ARC 泄漏 */
        while (g_work_head) {
            WorkNode* n = g_work_head;
            g_work_head = n->next;
            if (n->action) illvm_arc_release(n->action);
            illvm_pal_free(n);
        }
        for (int32_t i = 0; i < g_timer_count; i++) {
            if (g_timer_heap[i].action) illvm_arc_release(g_timer_heap[i].action);
        }
        if (g_timer_heap) {
            illvm_pal_free(g_timer_heap);
            g_timer_heap = (TimerEntry*)0;
        }
        g_timer_count = 0;
        g_timer_cap = 0;

        illvm_pal_sync_close(g_timer_event);
        illvm_pal_lock_destroy(g_timer_lock);
        illvm_pal_sync_close(g_work_sem);
        illvm_pal_lock_destroy(g_work_lock);
    }
}
