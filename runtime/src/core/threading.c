/*
 * 平台无关的并发原语（Interlocked 原子操作 + 线程安全 ARC 委托启动器）。
 */
#include "illvm/arc.h"
#include "illvm/pal.h"
#include "illvm/exception.h"

typedef struct IllvmDelegateLayout {
    IllvmObjectHeader header;
    void*             target;
    void*             fn_ptr;
} IllvmDelegateLayout;

typedef void (*ActionStaticFn)(void);
typedef void (*ActionInstanceFn)(void* target);

static void thread_delegate_runner(void* arg) {
    IllvmDelegateLayout* dlg = (IllvmDelegateLayout*)arg;
    if (dlg && dlg->fn_ptr) {
        if (dlg->target)
            ((ActionInstanceFn)dlg->fn_ptr)(dlg->target);
        else
            ((ActionStaticFn)dlg->fn_ptr)();
    }
    /* 清理该工作线程可能残留的未捕获异常，并释放线程持有的委托引用 */
    void* ex = illvm_eh_take();
    if (ex) illvm_arc_release(ex);
    illvm_arc_release(dlg);
    /* 线程退出前主动排空 TLS Slab 空闲缓存至全局链表，确保零 Slab 泄漏 */
    illvm_arc_thread_drain();
}

/** 启动新线程执行 ARC Action 委托（自动 retain 委托，线程退出时自动 release） */
void* illvm_thread_start_action(void* action_delegate) {
    if (!action_delegate) return (void*)0;
    illvm_arc_retain(action_delegate);
    void* h = illvm_pal_thread_create(thread_delegate_runner, action_delegate);
    if (!h) {
        illvm_arc_release(action_delegate);
        return (void*)0;
    }
    return h;
}

int32_t illvm_interlocked_increment(int32_t* location) {
    return __atomic_add_fetch(location, 1, __ATOMIC_SEQ_CST);
}

int32_t illvm_interlocked_decrement(int32_t* location) {
    return __atomic_sub_fetch(location, 1, __ATOMIC_SEQ_CST);
}

int32_t illvm_interlocked_add(int32_t* location, int32_t value) {
    return __atomic_add_fetch(location, value, __ATOMIC_SEQ_CST);
}

int32_t illvm_interlocked_exchange(int32_t* location, int32_t value) {
    return __atomic_exchange_n(location, value, __ATOMIC_SEQ_CST);
}

int32_t illvm_interlocked_cas(int32_t* location, int32_t value, int32_t comparand) {
    int32_t expected = comparand;
    __atomic_compare_exchange_n(location, &expected, value, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST);
    return expected;
}

int64_t illvm_interlocked_increment_i64(int64_t* location) {
    return __atomic_add_fetch(location, 1, __ATOMIC_SEQ_CST);
}

int64_t illvm_interlocked_decrement_i64(int64_t* location) {
    return __atomic_sub_fetch(location, 1, __ATOMIC_SEQ_CST);
}

int64_t illvm_interlocked_add_i64(int64_t* location, int64_t value) {
    return __atomic_add_fetch(location, value, __ATOMIC_SEQ_CST);
}

int64_t illvm_interlocked_exchange_i64(int64_t* location, int64_t value) {
    return __atomic_exchange_n(location, value, __ATOMIC_SEQ_CST);
}

int64_t illvm_interlocked_cas_i64(int64_t* location, int64_t value, int64_t comparand) {
    int64_t expected = comparand;
    __atomic_compare_exchange_n(location, &expected, value, 0, __ATOMIC_SEQ_CST, __ATOMIC_SEQ_CST);
    return expected;
}

int64_t illvm_interlocked_read_i64(const int64_t* location) {
    return __atomic_load_n(location, __ATOMIC_SEQ_CST);
}

void illvm_memory_barrier(void) {
    __atomic_thread_fence(__ATOMIC_SEQ_CST);
}

int32_t illvm_volatile_read_i32(const int32_t* location) {
    return __atomic_load_n(location, __ATOMIC_ACQUIRE);
}

void illvm_volatile_write_i32(int32_t* location, int32_t value) {
    __atomic_store_n(location, value, __ATOMIC_RELEASE);
}

int64_t illvm_volatile_read_i64(const int64_t* location) {
    return __atomic_load_n(location, __ATOMIC_ACQUIRE);
}

void illvm_volatile_write_i64(int64_t* location, int64_t value) {
    __atomic_store_n(location, value, __ATOMIC_RELEASE);
}

int32_t illvm_volatile_read_bool(const int8_t* location) {
    return __atomic_load_n(location, __ATOMIC_ACQUIRE) ? 1 : 0;
}

void illvm_volatile_write_bool(int8_t* location, int32_t value) {
    __atomic_store_n(location, value ? 1 : 0, __ATOMIC_RELEASE);
}

int32_t illvm_sync_wait_multiple(void* const* handles, int32_t count, int32_t wait_all, int32_t timeout_ms) {
    return illvm_pal_sync_wait_multiple(handles, count, wait_all, timeout_ms);
}

int32_t illvm_sync_signal_and_wait(void* to_signal, void* to_wait_on, int32_t timeout_ms) {
    return illvm_pal_sync_signal_and_wait(to_signal, to_wait_on, timeout_ms);
}
