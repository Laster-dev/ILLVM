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

/**
 * 小对象 Slab 空闲链表分配器（4 档：16B / 32B / 48B / 64B）：
 * - 利用 IllvmObjectHeader.weak_count 高 4 位（bits 28..31）编码档位编号（0 = Win32 Heap，1..4 = Slab），
 *   零额外对象头开销、零编译器改动，彻底绕过 ntdll RtlAllocateHeap 16 字节块头与堆锁。
 */
#define ILLVM_WEAK_COUNT_MASK 0x0FFFFFFFu
#define ILLVM_SLAB_BUCKET_SHIFT 28u
#define ILLVM_SLAB_CHUNK_BYTES 65536u

static void* g_slab_free[5] = { 0, 0, 0, 0, 0 };
static uint8_t* g_slab_bump[5] = { 0, 0, 0, 0, 0 };
static uint8_t* g_slab_end[5] = { 0, 0, 0, 0, 0 };
static int32_t g_slab_lock = 0;

static __inline void slab_lock_acquire(void) {
    while (__atomic_exchange_n(&g_slab_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        __asm__ __volatile__("pause");
    }
}

static __inline void slab_lock_release(void) {
    __atomic_store_n(&g_slab_lock, 0, __ATOMIC_RELEASE);
}

static __attribute__((noinline, cold)) void* slab_refill(uint32_t bucket, size_t slot_size) {
    uint8_t* chunk = (uint8_t*)illvm_pal_alloc(ILLVM_SLAB_CHUNK_BYTES);
    if (!chunk) return (void*)0;
    g_slab_bump[bucket] = chunk + slot_size;
    g_slab_end[bucket] = chunk + ILLVM_SLAB_CHUNK_BYTES;
    return (void*)chunk;
}

static __inline void* slab_alloc_locked(uint32_t bucket, size_t slot_size) {
    void* head = g_slab_free[bucket];
    if (head) {
        g_slab_free[bucket] = *(void**)head;
        return head;
    }
    uint8_t* p = g_slab_bump[bucket];
    if (__builtin_expect(p + slot_size <= g_slab_end[bucket], 1)) {
        g_slab_bump[bucket] = p + slot_size;
        return (void*)p;
    }
    return slab_refill(bucket, slot_size);
}

static __inline void slab_free_obj(void* obj, uint32_t bucket) {
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        *(void**)obj = g_slab_free[bucket];
        g_slab_free[bucket] = obj;
    } else {
        slab_lock_acquire();
        *(void**)obj = g_slab_free[bucket];
        g_slab_free[bucket] = obj;
        slab_lock_release();
    }
}

static __inline void free_object_memory(void* obj, uint32_t weak_raw) {
    uint32_t bucket = weak_raw >> ILLVM_SLAB_BUCKET_SHIFT;
    if (__builtin_expect(bucket != 0 && bucket <= 4, 1)) {
        slab_free_obj(obj, bucket);
    } else {
        illvm_pal_free(obj);
    }
}

void illvm_arc_enter_multithreaded(void) {
    __atomic_store_n(&g_arc_multithreaded, 1, __ATOMIC_RELEASE);
}

void* illvm_arc_alloc(size_t total_size, const IllvmVTable* vtable) {
    if (total_size < sizeof(IllvmObjectHeader)) {
        total_size = sizeof(IllvmObjectHeader);
    }
    void* mem = (void*)0;
    uint32_t bucket = 0;
    if (total_size <= 64) {
        size_t slot_size;
        if (total_size <= 16)      { bucket = 1; slot_size = 16; }
        else if (total_size <= 32) { bucket = 2; slot_size = 32; }
        else if (total_size <= 48) { bucket = 3; slot_size = 48; }
        else                       { bucket = 4; slot_size = 64; }

        if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
            mem = slab_alloc_locked(bucket, slot_size);
        } else {
            slab_lock_acquire();
            mem = slab_alloc_locked(bucket, slot_size);
            slab_lock_release();
        }
        if (mem) {
            uint64_t* q = (uint64_t*)mem;
            /* 仅清零对象头之后的用户字段区（对象头 16B 紧接着会被覆写） */
            for (size_t i = 2; i < (slot_size >> 3); i++) {
                q[i] = 0;
            }
        }
    } else {
        mem = illvm_pal_alloc_zero(total_size);
    }
    if (!mem) {
        const char msg[] = "[ILLVM] Out of memory\r\n";
        illvm_pal_stream_write(ILLVM_STD_ERR, msg, (uint32_t)(sizeof(msg) - 1));
        illvm_pal_exit(137);
    }
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)mem;
    hdr->vtable = vtable;
    hdr->ref_count = 1;
    hdr->weak_count = (int32_t)((bucket << ILLVM_SLAB_BUCKET_SHIFT) | 1u);
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        g_live_objects++;
    } else {
        __atomic_fetch_add(&g_live_objects, 1, __ATOMIC_RELAXED);
    }
    return mem;
}

ILLVM_PRESERVE_MOST void illvm_arc_retain(void* obj) {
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
        uint32_t next = (uint32_t)(--hdr->weak_count);
        if ((next & ILLVM_WEAK_COUNT_MASK) == 0) free_object_memory(obj, next);
        return;
    }
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) == ILLVM_REFCOUNT_IMMORTAL)
        return;
    uint32_t prev = (uint32_t)__atomic_fetch_sub(&hdr->weak_count, 1, __ATOMIC_ACQ_REL);
    if ((prev & ILLVM_WEAK_COUNT_MASK) == 1) {
        free_object_memory(obj, prev - 1u);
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
    uint32_t next = (uint32_t)(--hdr->weak_count);
    if ((next & ILLVM_WEAK_COUNT_MASK) == 0) {
        free_object_memory(obj, next);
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

ILLVM_PRESERVE_MOST void illvm_arc_release(void* obj) {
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

ILLVM_PRESERVE_MOST void illvm_arc_release_2(void* a, void* b) {
    illvm_arc_release(a);
    illvm_arc_release(b);
}

ILLVM_PRESERVE_MOST void illvm_arc_release_3(void* a, void* b, void* c) {
    illvm_arc_release(a);
    illvm_arc_release(b);
    illvm_arc_release(c);
}

ILLVM_PRESERVE_MOST void illvm_arc_release_4(void* a, void* b, void* c, void* d) {
    illvm_arc_release(a);
    illvm_arc_release(b);
    illvm_arc_release(c);
    illvm_arc_release(d);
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
