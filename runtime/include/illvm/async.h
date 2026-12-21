#ifndef ILLVM_ASYNC_H
#define ILLVM_ASYNC_H

#include "illvm/types.h"
#include "illvm/array.h"
#include "illvm/string.h"

#ifdef __cplusplus
extern "C" {
#endif

/**
 * 平台无关的异步任务内核、对称转移 Trampoline、计时器调度与 Zero-Pin 异步 IO 桥接接口。
 */

/** 进程退出前由 entry.c 调用：优雅停止工作线程与 IOCP 循环，并归还所有内部缓存 */
void    illvm_async_shutdown(void);

/** 向全局/亲和异步工作池投递一个 Action 委托（自动 retain/release） */
void    illvm_async_post_work(void* action_delegate);

/** 延迟 delay_ms 毫秒后在工作池触发 Action 委托（不阻塞任何 OS 线程） */
void    illvm_async_schedule_timer(int32_t delay_ms, void* action_delegate);

/**
 * 对称转移（Symmetric Transfer）防爆栈 Trampoline：
 * 若当前线程尚未处于 trampoline 循环中，立即执行 action 并循环排空期间追加的所有延续；
 * 若已在 trampoline 循环中，直接追加到本线程局部链表 O(1) 返回，彻底杜绝深层同步 await 栈溢出。
 */
void    illvm_async_run_or_enqueue_inline(void* action_delegate);

/** 异步 Socket 读写（桥接 C# byte[] + Action<int, int> 到 Zero-Pin pal_async） */
int32_t illvm_async_sock_recv(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, void* on_complete);
int32_t illvm_async_sock_send(int64_t sock, IllvmArray* buffer, int32_t offset, int32_t count, void* on_complete);

/** 异步文件读写（桥接 C# UTF-16 path / byte[] + Action<int, int> 到 Zero-Pin pal_async） */
void*   illvm_async_file_open(IllvmString* path, int32_t mode, int32_t access, int32_t share);
int32_t illvm_async_file_read(void* handle, int64_t offset, IllvmArray* buffer, int32_t offset_in_buf, int32_t count, void* on_complete);
int32_t illvm_async_file_write(void* handle, int64_t offset, IllvmArray* buffer, int32_t offset_in_buf, int32_t count, void* on_complete);
void    illvm_async_file_close(void* handle);

/** Debug 模式异步未完成任务追踪（仅在 ILLVM_DEBUG_ARC 下生效） */
void    illvm_async_debug_register_task(void* task, const char* method_name);
void    illvm_async_debug_unregister_task(void* task);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_ASYNC_H */
