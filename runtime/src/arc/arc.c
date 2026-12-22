/*
 * 平台无关的线程安全原子 ARC（自动引用计数）强/弱生命周期引擎。
 * 使用编译器标准无锁原子内建（__atomic_*，x86-64 下编译为 lock xadd / lock cmpxchg），
 * 零 CRT 依赖，且在多线程并发 retain / release / weak_load 下保证严格线性一致。
 */
#include "illvm/arc.h"
#include "illvm/pal.h"

/** 全局存活堆对象计数（不含常驻字面量） */
static int64_t g_live_objects = 0;

/** 多线程模式标志：首个子线程创建前为 0（纯非原子 1 周期递增/递减），创建任何线程前原子置 1 */
static int32_t g_arc_multithreaded = 0;

void illvm_arc_enter_multithreaded(void) {
    __atomic_store_n(&g_arc_multithreaded, 1, __ATOMIC_RELEASE);
}

void* illvm_arc_alloc(size_t total_size, const IllvmVTable* vtable) {
    if (total_size < sizeof(IllvmObjectHeader)) {
        total_size = sizeof(IllvmObjectHeader);
    }
    void* mem = illvm_pal_alloc_zero(total_size);
    if (!mem) {
        const char msg[] = "[ILLVM] Out of memory\r\n";
        illvm_pal_stream_write(ILLVM_STD_ERR, msg, (uint32_t)(sizeof(msg) - 1));
        illvm_pal_exit(137);
    }
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)mem;
    hdr->vtable = vtable;
    hdr->ref_count = 1;
    hdr->weak_count = 1;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        g_live_objects++;
    } else {
        __atomic_fetch_add(&g_live_objects, 1, __ATOMIC_RELAXED);
    }
    return mem;
}

void illvm_arc_retain(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        if (hdr->ref_count > 0) hdr->ref_count++;
        return;
    }
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) > 0) {
        __atomic_fetch_add(&hdr->ref_count, 1, __ATOMIC_RELAXED);
    }
}

void illvm_arc_weak_retain(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        if (hdr->ref_count != ILLVM_REFCOUNT_IMMORTAL) hdr->weak_count++;
        return;
    }
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) == ILLVM_REFCOUNT_IMMORTAL)
        return;
    __atomic_fetch_add(&hdr->weak_count, 1, __ATOMIC_RELAXED);
}

void* illvm_arc_weak_retain_ptr(void* obj) {
    illvm_arc_weak_retain(obj);
    return obj;
}

void illvm_arc_weak_release(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        if (hdr->ref_count == ILLVM_REFCOUNT_IMMORTAL) return;
        if (--hdr->weak_count == 0) illvm_pal_free(obj);
        return;
    }
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) == ILLVM_REFCOUNT_IMMORTAL)
        return;
    if (__atomic_fetch_sub(&hdr->weak_count, 1, __ATOMIC_ACQ_REL) == 1) {
        illvm_pal_free(obj);
    }
}

void* illvm_arc_weak_load(void* obj) {
    if (!obj) return (void*)0;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        if (hdr->ref_count == ILLVM_REFCOUNT_IMMORTAL) return obj;
        if (hdr->ref_count > 0) { hdr->ref_count++; return obj; }
        return (void*)0;
    }
    int32_t cur = __atomic_load_n(&hdr->ref_count, __ATOMIC_ACQUIRE);
    if (cur == ILLVM_REFCOUNT_IMMORTAL)
        return obj;
    while (cur > 0) {
        if (__atomic_compare_exchange_n(&hdr->ref_count, &cur, cur + 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE))
            return obj;
    }
    return (void*)0;
}

static __attribute__((noinline, cold)) void illvm_arc_destroy_st(IllvmObjectHeader* hdr, void* obj) {
    hdr->ref_count = ILLVM_REFCOUNT_DEINITING;
    if (hdr->vtable && hdr->vtable->dtor) {
        hdr->vtable->dtor(obj);
    }
    g_live_objects--;
    if (--hdr->weak_count == 0) {
        illvm_pal_free(obj);
    }
}

static __attribute__((noinline, cold)) void illvm_arc_destroy_mt(IllvmObjectHeader* hdr, void* obj) {
    __atomic_store_n(&hdr->ref_count, ILLVM_REFCOUNT_DEINITING, __ATOMIC_RELEASE);
    if (hdr->vtable && hdr->vtable->dtor) {
        hdr->vtable->dtor(obj);
    }
    __atomic_fetch_sub(&g_live_objects, 1, __ATOMIC_RELAXED);
    illvm_arc_weak_release(obj);
}

void illvm_arc_release(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        int32_t cur = hdr->ref_count;
        if (cur <= 0) return;
        if (__builtin_expect(cur == 1, 0)) {
            illvm_arc_destroy_st(hdr, obj);
        } else {
            hdr->ref_count = cur - 1;
        }
        return;
    }
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) <= 0) return;
    if (__builtin_expect(__atomic_fetch_sub(&hdr->ref_count, 1, __ATOMIC_ACQ_REL) == 1, 0)) {
        illvm_arc_destroy_mt(hdr, obj);
    }
}

int64_t illvm_arc_live_count(void) {
    return __atomic_load_n(&g_live_objects, __ATOMIC_RELAXED);
}

void* illvm_gchandle_alloc(void* obj) {
    illvm_arc_retain(obj);
    return obj;
}

void* illvm_gchandle_get(void* handle) {
    illvm_arc_retain(handle);
    return handle;
}

void illvm_gchandle_free(void* handle) {
    illvm_arc_release(handle);
}

void* illvm_gchandle_pin_addr(void* handle) {
    if (!handle) return (void*)0;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)handle;
    if (hdr->vtable) {
        if (hdr->vtable->type_id == -11 || hdr->vtable->type_id == -12)
            return (uint8_t*)handle + 24;
        if (hdr->vtable->type_id == -10)
            return (uint8_t*)handle + 20;
    }
    return handle;
}
