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
#define ILLVM_WEAK_COUNT_MASK   0x07FFFFFFu
#define ILLVM_FLAG_GROUP_MEMBER 0x08000000u
#define ILLVM_SLAB_BUCKET_SHIFT 28u
#define ILLVM_SLAB_CHUNK_BYTES  65536u

/** CWSO Layer 3: 静态 SCC 群组控制块与侵入式成员槽（仅 Layer 3 类型在对象头前分配 16B） */
typedef struct IllvmOwnershipGroup {
    void*   member_head;   /* 群组成员侵入式链表头 */
    int32_t ext_rc;        /* 来自群组外部的总引用计数（== 0 时立即确定性整组销毁） */
    int32_t member_count;  /* 群组内当前成员对象数 */
    int32_t destroying;    /* 销毁重入保护标志 */
    int32_t reserved;
} IllvmOwnershipGroup;

typedef struct IllvmGroupSlot {
    IllvmOwnershipGroup* group;       /* 恒指向当前所属根群组（Union-by-Size 时即时重写） */
    void*                next_member; /* 群组内下一成员对象指针 */
} IllvmGroupSlot;

static int32_t g_cwso_lock = 0;
static int64_t g_cwso_group_count = 0;
static int64_t g_cwso_peak_group_size = 0;

static __inline void cwso_record_peak_size(int64_t size) {
    int64_t cur = __atomic_load_n(&g_cwso_peak_group_size, __ATOMIC_RELAXED);
    while (size > cur) {
        if (__atomic_compare_exchange_n(&g_cwso_peak_group_size, &cur, size, 0, __ATOMIC_RELAXED, __ATOMIC_RELAXED)) {
            break;
        }
    }
}

static __inline void illvm_cpu_pause(void) {
#if defined(__x86_64__) || defined(_M_X64) || defined(__i386__)
    __asm__ __volatile__("pause");
#elif defined(__aarch64__) || defined(_M_ARM64)
    __asm__ __volatile__("yield");
#else
    __asm__ __volatile__("" ::: "memory");
#endif
}

static __inline void cwso_lock_acquire(void) {
    if (__builtin_expect(g_arc_multithreaded != 0, 0)) {
        while (__atomic_exchange_n(&g_cwso_lock, 1, __ATOMIC_ACQUIRE) != 0) {
            illvm_cpu_pause();
        }
    }
}

static __inline void cwso_lock_release(void) {
    if (__builtin_expect(g_arc_multithreaded != 0, 0)) {
        __atomic_store_n(&g_cwso_lock, 0, __ATOMIC_RELEASE);
    }
}

static __inline IllvmGroupSlot* cwso_slot(void* obj) {
    return (IllvmGroupSlot*)((uint8_t*)obj - sizeof(IllvmGroupSlot));
}

static __inline int cwso_is_group_member(void* obj) {
    if (!obj) return 0;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    return ((uint32_t)__atomic_load_n(&hdr->weak_count, __ATOMIC_RELAXED) & ILLVM_FLAG_GROUP_MEMBER) != 0;
}

#ifdef _WIN32
/*
 * 线程局部双杂志 Slab 缓存（Zero-CRT PE TLS）：
 * - 多线程热路径 alloc/free 完全无锁，消除 g_slab_lock 争用；
 * - 每个档位维护 active + spare 两个 O(1) 链式杂志（每杂志 32 槽），避免水位线抖动；
 * - 线程退出时经由 PE TLS DLL_THREAD_DETACH 回调（以及 illvm_arc_thread_drain）
 *   将所有缓存槽位一次性 O(1) 归还全局链表，保证零 Slab 泄漏。
 */
#define ILLVM_SLAB_TLS_BATCH 32u

typedef struct SlabMagBucket {
    void*    active_head;
    void*    active_tail;
    void*    spare_head;
    void*    spare_tail;
    uint32_t active_count;
    uint32_t spare_count;
} SlabMagBucket;

typedef struct SlabTlsCache {
    SlabMagBucket buckets[4]; /* index = bucket - 1 (16B / 32B / 48B / 64B) */
    int32_t       detached;
    int32_t       reserved;
} SlabTlsCache;

static _Thread_local SlabTlsCache t_slab;
#endif

static void* g_slab_free[5] = { 0, 0, 0, 0, 0 };
static uint8_t* g_slab_bump[5] = { 0, 0, 0, 0, 0 };
static uint8_t* g_slab_end[5] = { 0, 0, 0, 0, 0 };
static int32_t g_slab_lock = 0;

static __inline void slab_lock_acquire(void) {
    while (__atomic_exchange_n(&g_slab_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        illvm_cpu_pause();
    }
}

static __inline void slab_lock_release(void) {
    __atomic_store_n(&g_slab_lock, 0, __ATOMIC_RELEASE);
}

static void* slab_build_chain(uint8_t* start, size_t slot_size, uint32_t count, void** out_tail) {
    uint8_t* cur = start;
    for (uint32_t i = 1; i < count; i++) {
        uint8_t* next = cur + slot_size;
        *(void**)cur = next;
        cur = next;
    }
    *(void**)cur = (void*)0;
    *out_tail = cur;
    return (void*)start;
}

static __attribute__((noinline, cold)) void* slab_refill_st(uint32_t bucket, size_t slot_size) {
    uint8_t* chunk = (uint8_t*)illvm_pal_alloc(ILLVM_SLAB_CHUNK_BYTES);
    if (!chunk) return (void*)0;
    g_slab_bump[bucket] = chunk + slot_size;
    g_slab_end[bucket] = chunk + ILLVM_SLAB_CHUNK_BYTES;
    return (void*)chunk;
}

static __inline void* slab_alloc_st(uint32_t bucket, size_t slot_size) {
    void* head = g_slab_free[bucket];
    if (head) {
        g_slab_free[bucket] = *(void**)head;
        return head;
    }
    uint8_t* p = g_slab_bump[bucket];
    if (__builtin_expect(p != (uint8_t*)0 && (size_t)(g_slab_end[bucket] - p) >= slot_size, 1)) {
        g_slab_bump[bucket] = p + slot_size;
        return (void*)p;
    }
    return slab_refill_st(bucket, slot_size);
}

/*
 * 从全局空闲链表 / bump 区间批量获取最多 max_take 个槽位（HeapAlloc 在锁外执行，
 * 绝不持有 g_slab_lock 调用 OS 堆，避免与 Windows Loader 锁形成潜在死锁）。
 */
static int slab_global_pop_batch(
    uint32_t bucket,
    size_t slot_size,
    uint32_t max_take,
    void** out_head,
    void** out_tail,
    uint32_t* out_count)
{
    slab_lock_acquire();
    void* first = g_slab_free[bucket];
    if (first) {
        void* cur = first;
        uint32_t taken = 1;
        while (taken < max_take) {
            void* next = *(void**)cur;
            if (!next) break;
            cur = next;
            taken++;
        }
        g_slab_free[bucket] = *(void**)cur;
        *(void**)cur = (void*)0;
        slab_lock_release();
        *out_head = first;
        *out_tail = cur;
        *out_count = taken;
        return 1;
    }

    uint8_t* p = g_slab_bump[bucket];
    uint8_t* e = g_slab_end[bucket];
    if (p != (uint8_t*)0 && (size_t)(e - p) >= slot_size) {
        size_t avail = (size_t)(e - p) / slot_size;
        uint32_t take = avail < (size_t)max_take ? (uint32_t)avail : max_take;
        g_slab_bump[bucket] = p + (size_t)take * slot_size;
        slab_lock_release();
        *out_head = slab_build_chain(p, slot_size, take, out_tail);
        *out_count = take;
        return 1;
    }
    slab_lock_release();

    uint8_t* chunk = (uint8_t*)illvm_pal_alloc(ILLVM_SLAB_CHUNK_BYTES);
    if (!chunk) return 0;

    size_t total_slots = ILLVM_SLAB_CHUNK_BYTES / slot_size;
    uint32_t take = total_slots < (size_t)max_take ? (uint32_t)total_slots : max_take;
    *out_head = slab_build_chain(chunk, slot_size, take, out_tail);
    *out_count = take;

    uint8_t* rem = chunk + (size_t)take * slot_size;
    uint8_t* rem_end = chunk + ILLVM_SLAB_CHUNK_BYTES;
    if ((size_t)(rem_end - rem) >= slot_size) {
        slab_lock_acquire();
        uint8_t* cur_bump = g_slab_bump[bucket];
        uint8_t* cur_end = g_slab_end[bucket];
        if (cur_bump == (uint8_t*)0 || (size_t)(cur_end - cur_bump) < slot_size) {
            g_slab_bump[bucket] = rem;
            g_slab_end[bucket] = rem_end;
            slab_lock_release();
        } else {
            slab_lock_release();
            /* 并发扩容竞争：将多余槽位完整挂回全局空闲链表，零字节浪费 */
            uint32_t rem_slots = (uint32_t)((size_t)(rem_end - rem) / slot_size);
            void* rtail = (void*)0;
            void* rhead = slab_build_chain(rem, slot_size, rem_slots, &rtail);
            slab_lock_acquire();
            *(void**)rtail = g_slab_free[bucket];
            g_slab_free[bucket] = rhead;
            slab_lock_release();
        }
    }
    return 1;
}

#ifdef _WIN32
static __attribute__((noinline, cold)) void* slab_tls_refill_and_pop(SlabMagBucket* mag, uint32_t bucket, size_t slot_size) {
    void* head = (void*)0;
    void* tail = (void*)0;
    uint32_t count = 0;
    if (!slab_global_pop_batch(bucket, slot_size, ILLVM_SLAB_TLS_BATCH, &head, &tail, &count)) {
        return (void*)0;
    }
    void* ret = head;
    mag->active_head = *(void**)head;
    mag->active_tail = (count > 1) ? tail : (void*)0;
    mag->active_count = count - 1;
    return ret;
}

static __attribute__((noinline, cold)) void slab_tls_spill_and_push(SlabMagBucket* mag, uint32_t bucket, void* obj) {
    if (mag->spare_count > 0) {
        slab_lock_acquire();
        *(void**)mag->spare_tail = g_slab_free[bucket];
        g_slab_free[bucket] = mag->spare_head;
        slab_lock_release();
    }
    mag->spare_head = mag->active_head;
    mag->spare_tail = mag->active_tail;
    mag->spare_count = mag->active_count;
    *(void**)obj = (void*)0;
    mag->active_head = obj;
    mag->active_tail = obj;
    mag->active_count = 1;
}

static __inline void* slab_alloc_mt(uint32_t bucket, size_t slot_size) {
    if (__builtin_expect(t_slab.detached != 0, 0)) {
        void* head = (void*)0;
        void* tail = (void*)0;
        uint32_t count = 0;
        if (!slab_global_pop_batch(bucket, slot_size, 1u, &head, &tail, &count)) {
            return (void*)0;
        }
        return head;
    }
    SlabMagBucket* mag = &t_slab.buckets[bucket - 1];
    if (__builtin_expect(mag->active_count > 0, 1)) {
        void* p = mag->active_head;
        mag->active_head = *(void**)p;
        mag->active_count--;
        return p;
    }
    if (mag->spare_count > 0) {
        mag->active_head = mag->spare_head;
        mag->active_tail = mag->spare_tail;
        mag->active_count = mag->spare_count;
        mag->spare_head = (void*)0;
        mag->spare_tail = (void*)0;
        mag->spare_count = 0;
        void* p = mag->active_head;
        mag->active_head = *(void**)p;
        mag->active_count--;
        return p;
    }
    return slab_tls_refill_and_pop(mag, bucket, slot_size);
}

static __inline void slab_free_obj(void* obj, uint32_t bucket) {
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        *(void**)obj = g_slab_free[bucket];
        g_slab_free[bucket] = obj;
        return;
    }
    if (__builtin_expect(t_slab.detached != 0, 0)) {
        slab_lock_acquire();
        *(void**)obj = g_slab_free[bucket];
        g_slab_free[bucket] = obj;
        slab_lock_release();
        return;
    }
    SlabMagBucket* mag = &t_slab.buckets[bucket - 1];
    if (__builtin_expect(mag->active_count < ILLVM_SLAB_TLS_BATCH, 1)) {
        *(void**)obj = mag->active_head;
        mag->active_head = obj;
        if (__builtin_expect(mag->active_count == 0, 0)) {
            mag->active_tail = obj;
        }
        mag->active_count++;
        return;
    }
    slab_tls_spill_and_push(mag, bucket, obj);
}

static void slab_tls_drain(int32_t mark_detached) {
    void* heads[4] = { 0, 0, 0, 0 };
    void* tails[4] = { 0, 0, 0, 0 };
    int any = 0;

    for (uint32_t i = 0; i < 4; i++) {
        SlabMagBucket* mag = &t_slab.buckets[i];
        void* h = (void*)0;
        void* t = (void*)0;
        if (mag->active_count > 0) {
            h = mag->active_head;
            t = mag->active_tail;
        }
        if (mag->spare_count > 0) {
            if (h) {
                *(void**)t = mag->spare_head;
                t = mag->spare_tail;
            } else {
                h = mag->spare_head;
                t = mag->spare_tail;
            }
        }
        mag->active_head = (void*)0;
        mag->active_tail = (void*)0;
        mag->active_count = 0;
        mag->spare_head = (void*)0;
        mag->spare_tail = (void*)0;
        mag->spare_count = 0;
        if (h) {
            heads[i] = h;
            tails[i] = t;
            any = 1;
        }
    }
    if (mark_detached) {
        t_slab.detached = 1;
    }
    if (any) {
        slab_lock_acquire();
        for (uint32_t i = 0; i < 4; i++) {
            if (heads[i]) {
                *(void**)tails[i] = g_slab_free[i + 1];
                g_slab_free[i + 1] = heads[i];
            }
        }
        slab_lock_release();
    }
}

void illvm_arc_thread_drain(void) {
    slab_tls_drain(0);
}

void __stdcall illvm_arc_tls_callback(void* dll_handle, uint32_t reason, void* reserved) {
    (void)dll_handle;
    (void)reserved;
    /* DLL_THREAD_DETACH == 3 */
    if (reason == 3u) {
        slab_tls_drain(1);
    }
}
#else
/*
 * POSIX 无 CRT 静态可执行文件未由 libc 初始化 %fs:0 / tpidr_el0 TCB，
 * 因此多线程 Slab 分配/释放直接使用受 g_slab_lock 保护的全局空闲链表，杜绝 TLS 访存崩溃。
 */
static __inline void* slab_alloc_mt(uint32_t bucket, size_t slot_size) {
    void* head = (void*)0;
    void* tail = (void*)0;
    uint32_t count = 0;
    if (!slab_global_pop_batch(bucket, slot_size, 1u, &head, &tail, &count)) {
        return (void*)0;
    }
    return head;
}

static __inline void slab_free_obj(void* obj, uint32_t bucket) {
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        *(void**)obj = g_slab_free[bucket];
        g_slab_free[bucket] = obj;
        return;
    }
    slab_lock_acquire();
    *(void**)obj = g_slab_free[bucket];
    g_slab_free[bucket] = obj;
    slab_lock_release();
}

void illvm_arc_thread_drain(void) {
}
#endif

static __inline void free_object_memory(void* obj, uint32_t weak_raw) {
    if (__builtin_expect((weak_raw & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        illvm_pal_free((uint8_t*)obj - sizeof(IllvmGroupSlot));
        return;
    }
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
            mem = slab_alloc_st(bucket, slot_size);
        } else {
            mem = slab_alloc_mt(bucket, slot_size);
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
    uint32_t weak_raw = (uint32_t)__atomic_load_n(&hdr->weak_count, __ATOMIC_RELAXED);
    if (__builtin_expect((weak_raw & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        cwso_lock_acquire();
        if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) > 0) {
            IllvmOwnershipGroup* grp = cwso_slot(obj)->group;
            if (grp && !grp->destroying) grp->ext_rc++;
        }
        cwso_lock_release();
        return;
    }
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
    uint32_t weak_raw = (uint32_t)__atomic_load_n(&hdr->weak_count, __ATOMIC_RELAXED);
    if (__builtin_expect((weak_raw & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        void* res = (void*)0;
        cwso_lock_acquire();
        if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) > 0) {
            IllvmOwnershipGroup* grp = cwso_slot(obj)->group;
            if (grp && !grp->destroying) {
                grp->ext_rc++;
                res = obj;
            }
        }
        cwso_lock_release();
        return res;
    }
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

static __attribute__((noinline, cold)) void cwso_destroy_group_locked(IllvmOwnershipGroup* grp) {
    grp->destroying = 1;
    void* cur = grp->member_head;
    while (cur) {
        IllvmObjectHeader* mhdr = (IllvmObjectHeader*)cur;
        __atomic_store_n(&mhdr->ref_count, ILLVM_REFCOUNT_DEINITING, __ATOMIC_RELEASE);
        /* 释放 cwso_lock 与回收 grp 前清空 slot->group，杜绝弱引用并发 weak_load 时的悬挂 grp UAF */
        cwso_slot(cur)->group = (IllvmOwnershipGroup*)0;
        cur = cwso_slot(cur)->next_member;
    }
    cwso_lock_release();

    /* 阶段 1：逐个执行成员析构函数（此时组内所有成员均标记 DEINITING 且已脱离 grp，重入操作安全空操作） */
    cur = grp->member_head;
    while (cur) {
        IllvmObjectHeader* mhdr = (IllvmObjectHeader*)cur;
        if (mhdr->vtable && mhdr->vtable->dtor) {
            mhdr->vtable->dtor(cur);
        }
        cur = cwso_slot(cur)->next_member;
    }

    /* 阶段 2：扣减存活对象数、释放对象自身 weak_count（归零时连同前置槽一并回收） */
    int32_t mc = grp->member_count;
    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        g_live_objects -= mc;
        g_cwso_group_count--;
    } else {
        __atomic_fetch_sub(&g_live_objects, mc, __ATOMIC_RELAXED);
        __atomic_fetch_sub(&g_cwso_group_count, 1, __ATOMIC_RELAXED);
    }

    cur = grp->member_head;
    while (cur) {
        void* next = cwso_slot(cur)->next_member;
        illvm_arc_weak_release(cur);
        cur = next;
    }

    illvm_pal_free(grp);
}

static __attribute__((noinline, cold)) void cwso_release(void* obj) {
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    cwso_lock_acquire();
    if (__atomic_load_n(&hdr->ref_count, __ATOMIC_RELAXED) <= 0) {
        cwso_lock_release();
        return;
    }
    IllvmOwnershipGroup* grp = cwso_slot(obj)->group;
    if (!grp || grp->destroying || grp->ext_rc <= 0) {
        cwso_lock_release();
        return;
    }
    int32_t next_ext = --grp->ext_rc;
    if (__builtin_expect(next_ext == 0, 0)) {
        /* cwso_destroy_group_locked 内部会释放 cwso_lock */
        cwso_destroy_group_locked(grp);
        return;
    }
    cwso_lock_release();
}

void* illvm_cwso_alloc(size_t total_size, const IllvmVTable* vtable) {
    if (total_size < sizeof(IllvmObjectHeader)) {
        total_size = sizeof(IllvmObjectHeader);
    }
    void* mem = illvm_pal_alloc_zero(sizeof(IllvmGroupSlot) + total_size);
    IllvmOwnershipGroup* grp = (IllvmOwnershipGroup*)illvm_pal_alloc_zero(sizeof(IllvmOwnershipGroup));
    if (!mem || !grp) {
        if (mem) illvm_pal_free(mem);
        if (grp) illvm_pal_free(grp);
        const char msg[] = "[ILLVM] Out of memory\r\n";
        illvm_pal_stream_write(ILLVM_STD_ERR, msg, (uint32_t)(sizeof(msg) - 1));
        illvm_pal_exit(137);
    }
    IllvmGroupSlot* slot = (IllvmGroupSlot*)mem;
    void* obj = (uint8_t*)mem + sizeof(IllvmGroupSlot);
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    hdr->vtable = vtable;
    hdr->ref_count = 1;
    hdr->weak_count = (int32_t)(ILLVM_FLAG_GROUP_MEMBER | 1u);
    slot->group = grp;
    slot->next_member = (void*)0;
    grp->member_head = obj;
    grp->ext_rc = 1;
    grp->member_count = 1;
    grp->destroying = 0;

    if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
        g_live_objects++;
        g_cwso_group_count++;
    } else {
        __atomic_fetch_add(&g_live_objects, 1, __ATOMIC_RELAXED);
        __atomic_fetch_add(&g_cwso_group_count, 1, __ATOMIC_RELAXED);
    }
    cwso_record_peak_size(1);
    return obj;
}

void illvm_cwso_store_edge(void* owner, void** field_ptr, void* new_val) {
    if (!cwso_is_group_member(owner)) {
        void* old_val;
        if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
            old_val = *field_ptr;
            *field_ptr = new_val;
        } else {
            old_val = __atomic_exchange_n(field_ptr, new_val, __ATOMIC_ACQ_REL);
        }
        if (old_val) illvm_arc_release(old_val);
        return;
    }

    void* release_old = (void*)0;
    cwso_lock_acquire();
    void* old_val = *field_ptr;
    IllvmOwnershipGroup* owner_grp = cwso_slot(owner)->group;
    if (!owner_grp || owner_grp->destroying) {
        /* 群组已开始析构：不建立新边也不泄漏调用方传入的 +1 引用 */
        cwso_lock_release();
        if (new_val) illvm_arc_release(new_val);
        return;
    }

    if (old_val == new_val) {
        cwso_lock_release();
        if (new_val) illvm_arc_release(new_val);
        return;
    }

    if (cwso_is_group_member(new_val)) {
        IllvmOwnershipGroup* new_grp = cwso_slot(new_val)->group;
        if (!new_grp || new_grp->destroying) {
            /* 防御性处理：拒绝指向正在销毁群组的悬挂边 */
            *field_ptr = (void*)0;
            if (old_val && (!cwso_is_group_member(old_val) || cwso_slot(old_val)->group != owner_grp)) {
                release_old = old_val;
            }
            cwso_lock_release();
            if (new_val) illvm_arc_release(new_val);
            if (release_old) illvm_arc_release(release_old);
            return;
        }
        if (owner_grp == new_grp) {
            /* 同一群组内建边：调用方传入的 +1 引用转为内部边，直接扣减 ext_rc */
            if (owner_grp->ext_rc > 0) {
                owner_grp->ext_rc--;
            }
        } else {
            /* Union-by-Size：将较小的群组合并进较大的群组并即时释放被吸收的群组控制块 */
            IllvmOwnershipGroup* dst = owner_grp;
            IllvmOwnershipGroup* src = new_grp;
            if (src->member_count > dst->member_count) {
                IllvmOwnershipGroup* tmp = dst; dst = src; src = tmp;
            }
            int32_t merged_ext = dst->ext_rc + src->ext_rc - 1;
            void* tail = src->member_head;
            void* last = tail;
            while (tail) {
                IllvmGroupSlot* ts = cwso_slot(tail);
                ts->group = dst;
                last = tail;
                tail = ts->next_member;
            }
            if (last) {
                cwso_slot(last)->next_member = dst->member_head;
                dst->member_head = src->member_head;
            }
            dst->ext_rc = merged_ext;
            dst->member_count += src->member_count;
            cwso_record_peak_size((int64_t)dst->member_count);
            owner_grp = dst;
            if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
                g_cwso_group_count--;
            } else {
                __atomic_fetch_sub(&g_cwso_group_count, 1, __ATOMIC_RELAXED);
            }
            illvm_pal_free(src);
        }
    }

    *field_ptr = new_val;
    if (old_val) {
        if (!cwso_is_group_member(old_val) || cwso_slot(old_val)->group != owner_grp) {
            release_old = old_val;
        }
    }
    if (__builtin_expect(owner_grp->ext_rc == 0, 0)) {
        /* cwso_destroy_group_locked 内部会释放 cwso_lock */
        cwso_destroy_group_locked(owner_grp);
        if (release_old) illvm_arc_release(release_old);
        return;
    }
    cwso_lock_release();

    if (release_old) {
        illvm_arc_release(release_old);
    }
}

int64_t illvm_cwso_group_count(void) {
    return __atomic_load_n(&g_cwso_group_count, __ATOMIC_RELAXED);
}

int64_t illvm_cwso_peak_group_size(void) {
    return __atomic_load_n(&g_cwso_peak_group_size, __ATOMIC_RELAXED);
}

int32_t illvm_cwso_is_member(void* obj) {
    return cwso_is_group_member(obj);
}

ILLVM_PRESERVE_MOST void illvm_arc_release(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    uint32_t weak_raw = (uint32_t)__atomic_load_n(&hdr->weak_count, __ATOMIC_RELAXED);
    if (__builtin_expect((weak_raw & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        cwso_release(obj);
        return;
    }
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

/* JsonNode 容器裸句柄辅助：容器只保存群组内部引用，不增加外部引用计数；读取时转为拥有 +1 引用。 */
void* illvm_node_handle_to_ptr(void* obj) {
    return obj;
}

void* illvm_node_handle_from_ptr(void* obj) {
    if (obj) illvm_arc_retain(obj);
    return obj;
}
