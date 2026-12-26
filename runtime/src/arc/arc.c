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

static __inline void cwso_lock_acquire(void) {
    if (__builtin_expect(g_arc_multithreaded != 0, 0)) {
        while (__atomic_exchange_n(&g_cwso_lock, 1, __ATOMIC_ACQUIRE) != 0) {
            __asm__ __volatile__("pause");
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
    return ((uint32_t)hdr->weak_count & ILLVM_FLAG_GROUP_MEMBER) != 0;
}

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
    if (__builtin_expect(((uint32_t)hdr->weak_count & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        cwso_lock_acquire();
        if (hdr->ref_count > 0) {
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
    if (__builtin_expect(((uint32_t)hdr->weak_count & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
        void* res = (void*)0;
        cwso_lock_acquire();
        IllvmOwnershipGroup* grp = cwso_slot(obj)->group;
        if (hdr->ref_count > 0 && grp && !grp->destroying) {
            grp->ext_rc++;
            res = obj;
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
        mhdr->ref_count = ILLVM_REFCOUNT_DEINITING;
        cur = cwso_slot(cur)->next_member;
    }
    cwso_lock_release();

    /* 阶段 1：逐个执行成员析构函数（此时组内所有成员均标记 DEINITING，组内相互 release 自动空操作） */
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
    if (hdr->ref_count <= 0) {
        cwso_lock_release();
        return;
    }
    IllvmOwnershipGroup* grp = cwso_slot(obj)->group;
    if (!grp || grp->destroying) {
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
    return obj;
}

void illvm_cwso_store_edge(void* owner, void** field_ptr, void* new_val) {
    void* old_val = *field_ptr;
    if (old_val == new_val) {
        illvm_arc_release(new_val);
        return;
    }

    if (!cwso_is_group_member(owner)) {
        *field_ptr = new_val;
        illvm_arc_release(old_val);
        return;
    }

    void* release_old = (void*)0;
    cwso_lock_acquire();
    IllvmOwnershipGroup* owner_grp = cwso_slot(owner)->group;
    if (!owner_grp || owner_grp->destroying) {
        *field_ptr = new_val;
        cwso_lock_release();
        return;
    }

    if (cwso_is_group_member(new_val)) {
        IllvmOwnershipGroup* new_grp = cwso_slot(new_val)->group;
        if (new_grp && !new_grp->destroying) {
            if (owner_grp == new_grp) {
                /* 同一群组内建边：调用方传入的 +1 引用转为内部边，直接扣减 ext_rc */
                owner_grp->ext_rc--;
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
                owner_grp = dst;
                if (__builtin_expect(g_arc_multithreaded == 0, 1)) {
                    g_cwso_group_count--;
                } else {
                    __atomic_fetch_sub(&g_cwso_group_count, 1, __ATOMIC_RELAXED);
                }
                illvm_pal_free(src);
            }
        }
    }

    *field_ptr = new_val;
    if (old_val) {
        if (!cwso_is_group_member(old_val) || cwso_slot(old_val)->group != owner_grp) {
            release_old = old_val;
        }
    }
    cwso_lock_release();

    if (release_old) {
        illvm_arc_release(release_old);
    }
}

int64_t illvm_cwso_group_count(void) {
    return __atomic_load_n(&g_cwso_group_count, __ATOMIC_RELAXED);
}

int32_t illvm_cwso_is_member(void* obj) {
    return cwso_is_group_member(obj);
}

ILLVM_PRESERVE_MOST void illvm_arc_release(void* obj) {
    if (!obj) return;
    IllvmObjectHeader* hdr = (IllvmObjectHeader*)obj;
    if (__builtin_expect(((uint32_t)hdr->weak_count & ILLVM_FLAG_GROUP_MEMBER) != 0, 0)) {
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
