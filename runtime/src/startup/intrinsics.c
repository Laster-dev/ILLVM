/*
 * 无 CRT 模式下 LLVM / Windows x64 链接器所需的最小基础符号。
 */
#include <stdint.h>
#include <stddef.h>

#ifdef _WIN32
/* Windows x64 ABI 规定：任何使用浮点指令的模块在无 CRT 时必须定义 _fltused */
int _fltused = 0;

/*
 * Windows x64 无 CRT 栈页探测实现 (__chkstk)：
 * 当单个函数栈帧超过 4 KB（一页）时，LLVM 会将待分配字节数放入 rax 并调用 __chkstk，
 * 必须按 4096 字节步长逐页触碰栈地址，触发 Windows 操作系统按需提交栈页，防止栈越界崩溃。
 */
#if defined(__x86_64__) || defined(_M_X64)
__attribute__((naked)) void __chkstk(void) {
    __asm__(
        "subq $0x10, %rsp\n\t"
        "movq %r10, (%rsp)\n\t"
        "movq %r11, 8(%rsp)\n\t"
        "xorq %r11, %r11\n\t"
        "leaq 24(%rsp), %r10\n\t"
        "subq %rax, %r10\n\t"
        "cmovbq %r11, %r10\n\t"
        "movq %gs:0x10, %r11\n\t"
        "cmpq %r11, %r10\n\t"
        "jnb 2f\n\t"
        "andq $-4096, %r10\n\t"
        "1:\n\t"
        "leaq -4096(%r11), %r11\n\t"
        "testb $0, (%r11)\n\t"
        "cmpq %r10, %r11\n\t"
        "jne 1b\n\t"
        "2:\n\t"
        "movq (%rsp), %r10\n\t"
        "movq 8(%rsp), %r11\n\t"
        "addq $0x10, %rsp\n\t"
        "ret\n\t"
    );
}
#endif
#endif

void* memset(void* dst, int val, size_t count) {
    uint8_t* p = (uint8_t*)dst;
    uint8_t b = (uint8_t)val;
    for (size_t i = 0; i < count; i++) {
        p[i] = b;
    }
    return dst;
}

void* memcpy(void* dst, const void* src, size_t count) {
    uint8_t* d = (uint8_t*)dst;
    const uint8_t* s = (const uint8_t*)src;
    for (size_t i = 0; i < count; i++) {
        d[i] = s[i];
    }
    return dst;
}

void* memmove(void* dst, const void* src, size_t count) {
    uint8_t* d = (uint8_t*)dst;
    const uint8_t* s = (const uint8_t*)src;
    if (d < s) {
        for (size_t i = 0; i < count; i++) d[i] = s[i];
    } else if (d > s) {
        for (size_t i = count; i > 0; i--) d[i - 1] = s[i - 1];
    }
    return dst;
}

/* LLVM frem double / float 降级所需的零 CRT fmod / fmodf 实现 */
double fmod(double x, double y) {
    if (y == 0.0 || x != x || y != y) {
        union { uint64_t u; double d; } nan = { 0x7FF8000000000000ULL };
        return nan.d;
    }
    double q = x / y;
    if (q >= 4503599627370496.0 || q <= -4503599627370496.0) return 0.0;
    return x - (double)(int64_t)q * y;
}

float fmodf(float x, float y) {
    return (float)fmod((double)x, (double)y);
}

int memcmp(const void* a, const void* b, size_t n) {
    const uint8_t* pa = (const uint8_t*)a;
    const uint8_t* pb = (const uint8_t*)b;
    for (size_t i = 0; i < n; i++) {
        if (pa[i] != pb[i]) return (int)pa[i] - (int)pb[i];
    }
    return 0;
}

int bcmp(const void* a, const void* b, size_t n) {
    return memcmp(a, b, n);
}
