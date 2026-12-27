/*
 * Win32 平台抽象层 - x86_64 零 CRT CPUID / XGETBV 硬件指令集特性探测
 * 返回位掩码供 System.Runtime.Intrinsics.X86.*.IsSupported 运行期分支使用。
 */
#include "illvm/pal.h"

#define ILLVM_CPU_SSE       (1ULL << 0)
#define ILLVM_CPU_SSE2      (1ULL << 1)
#define ILLVM_CPU_SSE3      (1ULL << 2)
#define ILLVM_CPU_SSSE3     (1ULL << 3)
#define ILLVM_CPU_SSE41     (1ULL << 4)
#define ILLVM_CPU_SSE42     (1ULL << 5)
#define ILLVM_CPU_POPCNT    (1ULL << 6)
#define ILLVM_CPU_AES       (1ULL << 7)
#define ILLVM_CPU_AVX       (1ULL << 8)
#define ILLVM_CPU_AVX2      (1ULL << 9)
#define ILLVM_CPU_FMA       (1ULL << 10)
#define ILLVM_CPU_BMI1      (1ULL << 11)
#define ILLVM_CPU_BMI2      (1ULL << 12)
#define ILLVM_CPU_PCLMULQDQ (1ULL << 13)
#define ILLVM_CPU_LZCNT     (1ULL << 14)
#define ILLVM_CPU_AVX512F   (1ULL << 15)
#define ILLVM_CPU_AVX512BW  (1ULL << 16)
#define ILLVM_CPU_AVX512CD  (1ULL << 17)
#define ILLVM_CPU_AVX512DQ  (1ULL << 18)
#define ILLVM_CPU_AVX512VBMI (1ULL << 19)

static volatile int32_t  g_cpu_init = 0;
static uint64_t          g_cpu_mask = 0;

#if defined(__x86_64__) || defined(_M_X64)
static void illvm_cpuid(uint32_t leaf, uint32_t subleaf, uint32_t* eax, uint32_t* ebx, uint32_t* ecx, uint32_t* edx) {
    uint32_t a, b, c, d;
    __asm__ __volatile__(
        "cpuid"
        : "=a"(a), "=b"(b), "=c"(c), "=d"(d)
        : "a"(leaf), "c"(subleaf)
    );
    *eax = a;
    *ebx = b;
    *ecx = c;
    *edx = d;
}

static uint64_t illvm_xgetbv0(void) {
    uint32_t a, d;
    __asm__ __volatile__(
        "xgetbv"
        : "=a"(a), "=d"(d)
        : "c"(0u)
    );
    return ((uint64_t)d << 32) | (uint64_t)a;
}
#endif

uint64_t illvm_pal_cpu_features(void) {
    if (__atomic_load_n(&g_cpu_init, __ATOMIC_ACQUIRE) != 0) {
        return g_cpu_mask;
    }

    uint64_t mask = 0;
#if defined(__x86_64__) || defined(_M_X64)
    uint32_t max_leaf = 0, b = 0, c = 0, d = 0;
    illvm_cpuid(0u, 0u, &max_leaf, &b, &c, &d);

    uint64_t xcr0 = 0;
    if (max_leaf >= 1u) {
        uint32_t a1 = 0, b1 = 0, c1 = 0, d1 = 0;
        illvm_cpuid(1u, 0u, &a1, &b1, &c1, &d1);
        if (d1 & (1u << 25)) mask |= ILLVM_CPU_SSE;
        if (d1 & (1u << 26)) mask |= ILLVM_CPU_SSE2;
        if (c1 & (1u << 0))  mask |= ILLVM_CPU_SSE3;
        if (c1 & (1u << 1))  mask |= ILLVM_CPU_PCLMULQDQ;
        if (c1 & (1u << 9))  mask |= ILLVM_CPU_SSSE3;
        if (c1 & (1u << 19)) mask |= ILLVM_CPU_SSE41;
        if (c1 & (1u << 20)) mask |= ILLVM_CPU_SSE42;
        if (c1 & (1u << 23)) mask |= ILLVM_CPU_POPCNT;
        if (c1 & (1u << 25)) mask |= ILLVM_CPU_AES;

        /* OSXSAVE (bit 27) + AVX (bit 28) + XCR0[1:2] (XMM + YMM) */
        int os_avx = ((c1 & (1u << 27)) != 0u) && ((c1 & (1u << 28)) != 0u);
        if (os_avx) {
            xcr0 = illvm_xgetbv0();
            if ((xcr0 & 0x6ULL) == 0x6ULL) {
                mask |= ILLVM_CPU_AVX;
                if (c1 & (1u << 12)) mask |= ILLVM_CPU_FMA;
            }
        }
    }

    if (max_leaf >= 7u) {
        uint32_t a7 = 0, b7 = 0, c7 = 0, d7 = 0;
        illvm_cpuid(7u, 0u, &a7, &b7, &c7, &d7);
        if ((mask & ILLVM_CPU_AVX) != 0ULL && (b7 & (1u << 5))) mask |= ILLVM_CPU_AVX2;
        if (b7 & (1u << 3)) mask |= ILLVM_CPU_BMI1;
        if (b7 & (1u << 8)) mask |= ILLVM_CPU_BMI2;
        /* AVX-512 OS state: XCR0 bits 1,2,5,6,7 == 0xE6 */
        if ((xcr0 & 0xE6ULL) == 0xE6ULL && (b7 & (1u << 16))) {
            mask |= ILLVM_CPU_AVX512F;
            if (b7 & (1u << 30)) mask |= ILLVM_CPU_AVX512BW;
            if (b7 & (1u << 28)) mask |= ILLVM_CPU_AVX512CD;
            if (b7 & (1u << 17)) mask |= ILLVM_CPU_AVX512DQ;
            if (c7 & (1u << 1))  mask |= ILLVM_CPU_AVX512VBMI;
        }
    }

    uint32_t max_ext = 0;
    illvm_cpuid(0x80000000u, 0u, &max_ext, &b, &c, &d);
    if (max_ext >= 0x80000001u) {
        uint32_t ae = 0, be = 0, ce = 0, de = 0;
        illvm_cpuid(0x80000001u, 0u, &ae, &be, &ce, &de);
        if (ce & (1u << 5)) mask |= ILLVM_CPU_LZCNT;
    }
#endif

    g_cpu_mask = mask;
    __atomic_store_n(&g_cpu_init, 1, __ATOMIC_RELEASE);
    return mask;
}
