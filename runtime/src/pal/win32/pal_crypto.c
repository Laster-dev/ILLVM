/*
 * Win32 平台抽象层 - 加密安全伪随机数生成器（BCryptGenRandom，按需动态加载 bcrypt.dll，零 CRT、零额外链接库）
 */
#include "illvm/arc.h"
#include "illvm/array.h"

typedef int32_t NTSTATUS;
typedef uint32_t ULONG;
typedef void* HMODULE;
typedef NTSTATUS (__stdcall *PFN_BCryptGenRandom)(void* hAlgorithm, uint8_t* pbBuffer, ULONG cbBuffer, ULONG dwFlags);

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

#define BCRYPT_USE_SYSTEM_PREFERRED_RNG 0x00000002UL

static PFN_BCryptGenRandom g_bcrypt_gen_random = (PFN_BCryptGenRandom)0;

int32_t illvm_crypto_random_bytes(IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!buffer || offset < 0 || count < 0 || offset + count > buffer->length) return 0;
    if (count == 0) return 1;

    PFN_BCryptGenRandom fn = g_bcrypt_gen_random;
    if (!fn) {
        HMODULE mod = LoadLibraryA("bcrypt.dll");
        if (!mod) return 0;
        fn = (PFN_BCryptGenRandom)GetProcAddress(mod, "BCryptGenRandom");
        if (!fn) return 0;
        g_bcrypt_gen_random = fn;
    }

    uint8_t* dst = (uint8_t*)(buffer + 1) + offset;
    NTSTATUS status = fn((void*)0, dst, (ULONG)count, BCRYPT_USE_SYSTEM_PREFERRED_RNG);
    return status == 0 ? 1 : 0;
}
