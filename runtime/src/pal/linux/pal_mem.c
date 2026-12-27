/*
 * Linux 平台抽象层 - 零 CRT 内存分配器（mmap / munmap + sysinfo）
 */
#include "illvm/pal.h"
#include "linux_syscall.h"

#define ILLVM_LINUX_PAGE_SIZE 4096u
#define ILLVM_LINUX_ALLOC_HDR 16u

typedef struct IllvmLinuxMemHdr {
    size_t mapped_size;
    size_t magic;
} IllvmLinuxMemHdr;

#define ILLVM_LINUX_MEM_MAGIC ((size_t)0x494C4C564D4D454DULL)

static size_t align_page_up(size_t n) {
    return (n + (ILLVM_LINUX_PAGE_SIZE - 1u)) & ~(size_t)(ILLVM_LINUX_PAGE_SIZE - 1u);
}

void* illvm_pal_alloc_zero(size_t bytes) {
    if (bytes == 0) bytes = 1;
    size_t total = align_page_up(bytes + sizeof(IllvmLinuxMemHdr));
    int64_t r = illvm_syscall6(
        LINUX_SYS_mmap,
        0,
        (int64_t)total,
        LINUX_PROT_READ | LINUX_PROT_WRITE,
        LINUX_MAP_PRIVATE | LINUX_MAP_ANONYMOUS,
        -1,
        0);
    if (r < 0 && r >= -4095) return (void*)0;
    IllvmLinuxMemHdr* hdr = (IllvmLinuxMemHdr*)(uintptr_t)r;
    hdr->mapped_size = total;
    hdr->magic = ILLVM_LINUX_MEM_MAGIC;
    return (void*)(hdr + 1);
}

void* illvm_pal_alloc(size_t bytes) {
    return illvm_pal_alloc_zero(bytes);
}

void illvm_pal_free(void* ptr) {
    if (!ptr) return;
    IllvmLinuxMemHdr* hdr = ((IllvmLinuxMemHdr*)ptr) - 1;
    if (hdr->magic != ILLVM_LINUX_MEM_MAGIC || hdr->mapped_size == 0) return;
    size_t sz = hdr->mapped_size;
    hdr->magic = 0;
    illvm_syscall2(LINUX_SYS_munmap, (int64_t)(uintptr_t)hdr, (int64_t)sz);
}

int32_t illvm_pal_mem_get_available(uint64_t* out_avail_pagefile, uint64_t* out_avail_virtual) {
    struct linux_sysinfo si;
    illvm_linux_memset(&si, 0, sizeof(si));
    if (illvm_syscall1(LINUX_SYS_sysinfo, (int64_t)(uintptr_t)&si) < 0) {
        return 0;
    }
    uint64_t unit = si.mem_unit ? (uint64_t)si.mem_unit : 1ULL;
    uint64_t avail_ram = (si.freeram + si.bufferram) * unit;
    uint64_t avail_swap = si.freeswap * unit;
    if (out_avail_pagefile) *out_avail_pagefile = avail_ram + avail_swap;
    if (out_avail_virtual)  *out_avail_virtual  = avail_ram;
    return 1;
}

typedef struct IllvmLinuxReserveEntry {
    void*  addr;
    size_t size;
} IllvmLinuxReserveEntry;

#define ILLVM_RESERVE_SLOTS 256
static IllvmLinuxReserveEntry g_reserve_table[ILLVM_RESERVE_SLOTS];
static volatile int32_t       g_reserve_lock = 0;

static void reserve_lock(void) {
    while (__atomic_exchange_n(&g_reserve_lock, 1, __ATOMIC_ACQUIRE) != 0) {
        illvm_syscall0(LINUX_SYS_sched_yield);
    }
}

static void reserve_unlock(void) {
    __atomic_store_n(&g_reserve_lock, 0, __ATOMIC_RELEASE);
}

void* illvm_pal_mem_reserve(size_t bytes) {
    if (bytes == 0) return (void*)0;
    size_t total = align_page_up(bytes);
    int64_t r = illvm_syscall6(
        LINUX_SYS_mmap,
        0,
        (int64_t)total,
        LINUX_PROT_NONE,
        LINUX_MAP_PRIVATE | LINUX_MAP_ANONYMOUS,
        -1,
        0);
    if (r < 0 && r >= -4095) return (void*)0;
    void* addr = (void*)(uintptr_t)r;

    reserve_lock();
    for (int i = 0; i < ILLVM_RESERVE_SLOTS; i++) {
        if (!g_reserve_table[i].addr) {
            g_reserve_table[i].addr = addr;
            g_reserve_table[i].size = total;
            break;
        }
    }
    reserve_unlock();
    return addr;
}

int32_t illvm_pal_mem_release(void* address) {
    if (!address) return 0;
    size_t sz = 0;
    reserve_lock();
    for (int i = 0; i < ILLVM_RESERVE_SLOTS; i++) {
        if (g_reserve_table[i].addr == address) {
            sz = g_reserve_table[i].size;
            g_reserve_table[i].addr = (void*)0;
            g_reserve_table[i].size = 0;
            break;
        }
    }
    reserve_unlock();
    if (sz == 0) return 0;
    return illvm_syscall2(LINUX_SYS_munmap, (int64_t)(uintptr_t)address, (int64_t)sz) == 0 ? 1 : 0;
}
