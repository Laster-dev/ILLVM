/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 内存管理（mmap / munmap / sysctl，零 CRT）
 */
#include "illvm/pal.h"
#include "darwin_syscall.h"

/* Apple Silicon 页大小为 16 KiB */
#define DARWIN_PAGE_SIZE 16384UL

typedef struct DarwinAllocHeader {
    size_t total_size;
    size_t magic;
} DarwinAllocHeader;

#define DARWIN_ALLOC_MAGIC ((size_t)0x494C4C564D4D454DULL) /* "ILLVMMEM" */

static size_t align_page(size_t n) {
    return (n + DARWIN_PAGE_SIZE - 1UL) & ~(DARWIN_PAGE_SIZE - 1UL);
}

static void* darwin_mmap_anon(size_t size, int32_t prot) {
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_mmap,
        0,
        (int64_t)size,
        (int64_t)prot,
        (int64_t)(DARWIN_MAP_PRIVATE | DARWIN_MAP_ANON),
        -1,
        0);
    if (r < 0 || r == -1) return (void*)0;
    return (void*)(uintptr_t)r;
}

void* illvm_pal_alloc_zero(size_t bytes) {
    if (bytes == 0) bytes = 1;
    size_t total = align_page(sizeof(DarwinAllocHeader) + bytes);
    void* base = darwin_mmap_anon(total, DARWIN_PROT_READ | DARWIN_PROT_WRITE);
    if (!base) return (void*)0;
    /* Darwin MAP_ANON 返回的新映射页已由内核保证清零 */
    DarwinAllocHeader* hdr = (DarwinAllocHeader*)base;
    hdr->total_size = total;
    hdr->magic = DARWIN_ALLOC_MAGIC;
    return (void*)(hdr + 1);
}

void* illvm_pal_alloc(size_t bytes) {
    return illvm_pal_alloc_zero(bytes);
}

void illvm_pal_free(void* ptr) {
    if (!ptr) return;
    DarwinAllocHeader* hdr = ((DarwinAllocHeader*)ptr) - 1;
    if (hdr->magic != DARWIN_ALLOC_MAGIC) return;
    size_t total = hdr->total_size;
    hdr->magic = 0;
    illvm_darwin_syscall2(DARWIN_SYS_munmap, (int64_t)(uintptr_t)hdr, (int64_t)total);
}

int32_t illvm_pal_mem_get_available(uint64_t* out_avail_pagefile, uint64_t* out_avail_virtual) {
    int32_t mib[2] = { DARWIN_CTL_HW, DARWIN_HW_MEMSIZE };
    uint64_t memsize = 0;
    size_t len = sizeof(memsize);
    int64_t r = illvm_darwin_syscall6(
        DARWIN_SYS_sysctl,
        (int64_t)(uintptr_t)mib,
        2,
        (int64_t)(uintptr_t)&memsize,
        (int64_t)(uintptr_t)&len,
        0,
        0);
    if (r < 0) memsize = 8ULL * 1024ULL * 1024ULL * 1024ULL;
    if (out_avail_pagefile) *out_avail_pagefile = memsize;
    if (out_avail_virtual)  *out_avail_virtual  = 1ULL << 47;
    return (r >= 0) ? 1 : 0;
}

/* 保留地址空间表（记录地址到大小映射以便 release 时 munmap） */
#define DARWIN_MAX_RESERVES 256
typedef struct DarwinReserveEntry {
    void*  addr;
    size_t size;
} DarwinReserveEntry;

static DarwinReserveEntry g_reserves[DARWIN_MAX_RESERVES];
static int32_t g_reserve_lock = 0;

static void reserve_lock(void) {
    while (__atomic_exchange_n(&g_reserve_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        __asm__ volatile("yield");
    }
}

static void reserve_unlock(void) {
    __atomic_store_n(&g_reserve_lock, 0, __ATOMIC_RELEASE);
}

void* illvm_pal_mem_reserve(size_t bytes) {
    if (bytes == 0) bytes = DARWIN_PAGE_SIZE;
    size_t total = align_page(bytes);
    void* addr = darwin_mmap_anon(total, DARWIN_PROT_NONE);
    if (!addr) return (void*)0;

    reserve_lock();
    for (int32_t i = 0; i < DARWIN_MAX_RESERVES; i++) {
        if (!g_reserves[i].addr) {
            g_reserves[i].addr = addr;
            g_reserves[i].size = total;
            break;
        }
    }
    reserve_unlock();
    return addr;
}

int32_t illvm_pal_mem_release(void* address) {
    if (!address) return 0;
    size_t size = 0;
    reserve_lock();
    for (int32_t i = 0; i < DARWIN_MAX_RESERVES; i++) {
        if (g_reserves[i].addr == address) {
            size = g_reserves[i].size;
            g_reserves[i].addr = (void*)0;
            g_reserves[i].size = 0;
            break;
        }
    }
    reserve_unlock();
    if (size == 0) return 0;
    int64_t r = illvm_darwin_syscall2(DARWIN_SYS_munmap, (int64_t)(uintptr_t)address, (int64_t)size);
    return (r == 0) ? 1 : 0;
}
