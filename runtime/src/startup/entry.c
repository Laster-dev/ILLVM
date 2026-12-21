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

extern int32_t illvm_user_main(void);

void illvm_entry(void) {
    int32_t rc = illvm_user_main();
    illvm_eh_check_unhandled();
    illvm_async_shutdown();
#ifdef ILLVM_DEBUG_ARC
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
#endif
    illvm_pal_exit((uint32_t)rc);
}
