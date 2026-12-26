/*
 * 零 CRT 进程入口模块：
 * 取代 MSVC CRT 的 mainCRTStartup，直接调用编译器生成的 @illvm_user_main，
 * 并在 Debug 模式下执行 ARC 泄漏统计后调用 PAL 退出进程。
 */
#include "illvm/arc.h"
#include "illvm/async.h"
#include "illvm/exception.h"
#include "illvm/pal.h"
#include "illvm/string.h"

#ifdef _WIN32
/*
 * 零 CRT Windows x64 原生 PE TLS 目录：
 * 使 LLVM `thread_local` 全局变量（对应 C# [ThreadStatic] 及 TLS Slab 缓存）无需链接 MSVC CRT
 * 即可由 Windows 加载器自动初始化并经由 gs:[0x58] 零开销访问，同时注册线程退出回调。
 */
#pragma section(".tls", read, write)
#pragma section(".tls$ZZZ", read, write)
#pragma section(".rdata$T", read)

__attribute__((used)) __declspec(allocate(".tls")) char _tls_start = 0;
__attribute__((used)) __declspec(allocate(".tls$ZZZ")) char _tls_end = 0;

__attribute__((used))
uint32_t _tls_index = 0;

typedef void (__stdcall *ILLVM_PIMAGE_TLS_CALLBACK)(void* dll_handle, uint32_t reason, void* reserved);

static ILLVM_PIMAGE_TLS_CALLBACK const g_illvm_tls_callbacks[] = {
    illvm_arc_tls_callback,
    (ILLVM_PIMAGE_TLS_CALLBACK)0
};

typedef struct {
    uint64_t StartAddressOfRawData;
    uint64_t EndAddressOfRawData;
    uint64_t AddressOfIndex;
    uint64_t AddressOfCallBacks;
    uint32_t SizeOfZeroFill;
    uint32_t Characteristics;
} ILLVM_IMAGE_TLS_DIRECTORY64;

__attribute__((used))
__declspec(allocate(".rdata$T"))
const ILLVM_IMAGE_TLS_DIRECTORY64 _tls_used = {
    (uint64_t)&_tls_start,
    (uint64_t)&_tls_end,
    (uint64_t)&_tls_index,
    (uint64_t)g_illvm_tls_callbacks,
    0u,
    0u
};
#endif

extern int32_t illvm_user_main(void);

void illvm_entry(void) {
    int32_t rc = illvm_user_main();
    illvm_eh_check_unhandled();
    illvm_async_shutdown();
#ifdef ILLVM_DEBUG_ARC
    illvm_arc_thread_drain();
    int64_t live = illvm_arc_live_count();
    if (live != 0) {
        const char pfx[] = "[ILLVM ARC] MEMORY LEAK DETECTED: ";
        const char sfx[] = " live object(s) remaining!\r\n";
        char num[32];
        int nlen = illvm_format_i64(live, num);
        illvm_pal_stream_write(ILLVM_STD_ERR, pfx, (uint32_t)(sizeof(pfx) - 1));
        illvm_pal_stream_write(ILLVM_STD_ERR, num, (uint32_t)nlen);
        illvm_pal_stream_write(ILLVM_STD_ERR, sfx, (uint32_t)(sizeof(sfx) - 1));
    }
    int64_t groups = illvm_cwso_group_count();
    if (groups != 0) {
        const char pfx[] = "[ILLVM CWSO] GROUP LEAK DETECTED: ";
        const char sfx[] = " active group(s) remaining!\r\n";
        char num[32];
        int nlen = illvm_format_i64(groups, num);
        illvm_pal_stream_write(ILLVM_STD_ERR, pfx, (uint32_t)(sizeof(pfx) - 1));
        illvm_pal_stream_write(ILLVM_STD_ERR, num, (uint32_t)nlen);
        illvm_pal_stream_write(ILLVM_STD_ERR, sfx, (uint32_t)(sizeof(sfx) - 1));
    }
#endif
    illvm_pal_exit((uint32_t)rc);
}
