/*
 * Win32 平台抽象层 - QUIC / HTTP/3 传输支持（msquic.dll 按需动态加载，零 CRT、零硬依赖）
 * 当系统未安装 msquic.dll 时优雅返回 0（IsSupported == false），绝不导致启动失败或链接依赖。
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"
#include "illvm/string.h"

typedef uint32_t DWORD;
typedef void*    HMODULE;
typedef uint32_t QUIC_STATUS;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

typedef QUIC_STATUS (__cdecl *PFN_MsQuicOpenVersion)(uint32_t Version, const void** QuicApi);
typedef void (__cdecl *PFN_MsQuicClose)(const void* QuicApi);

static HMODULE               g_msquic_mod = 0;
static PFN_MsQuicOpenVersion g_pMsQuicOpenVersion = 0;
static PFN_MsQuicClose       g_pMsQuicClose = 0;
static volatile int32_t      g_msquic_init_done = 0;
static int32_t               g_msquic_available = 0;

static int32_t quic_ensure_init(void) {
    if (__atomic_load_n(&g_msquic_init_done, __ATOMIC_ACQUIRE) != 0)
        return g_msquic_available;

    HMODULE mod = LoadLibraryA("msquic.dll");
    if (mod) {
        PFN_MsQuicOpenVersion pOpen = (PFN_MsQuicOpenVersion)GetProcAddress(mod, "MsQuicOpenVersion");
        PFN_MsQuicClose pClose = (PFN_MsQuicClose)GetProcAddress(mod, "MsQuicClose");
        if (pOpen && pClose) {
            const void* api = 0;
            if (pOpen(2u, &api) == 0u && api != 0) {
                pClose(api);
                g_msquic_mod = mod;
                g_pMsQuicOpenVersion = pOpen;
                g_pMsQuicClose = pClose;
                g_msquic_available = 1;
            }
        }
    }

    __atomic_store_n(&g_msquic_init_done, 1, __ATOMIC_RELEASE);
    return g_msquic_available;
}

int32_t illvm_quic_is_supported(void) {
    return quic_ensure_init();
}

int64_t illvm_quic_open_api(void) {
    if (!quic_ensure_init() || !g_pMsQuicOpenVersion) return 0;
    const void* api = 0;
    if (g_pMsQuicOpenVersion(2u, &api) != 0u) return 0;
    return (int64_t)(uintptr_t)api;
}

void illvm_quic_close_api(int64_t apiHandle) {
    if (apiHandle == 0 || !g_pMsQuicClose) return;
    g_pMsQuicClose((const void*)(uintptr_t)apiHandle);
}
