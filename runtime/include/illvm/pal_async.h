#ifndef ILLVM_PAL_ASYNC_H
#define ILLVM_PAL_ASYNC_H

#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

/**
 * 跨平台统一异步 IO（Proactor 模型）平台抽象层。
 * - Windows: pal/win32/pal_async_iocp.c (Win32 IOCP + OVERLAPPED + WSARecv/WSASend, 零 CRT, Zero-Pin)
 * - 未来 Linux: pal/posix/pal_async_iouring.c / pal_async_epoll.c
 * - 未来 macOS: pal/posix/pal_async_kqueue.c
 *
 * 约束：本头文件严禁暴露任何 OS 专有结构体（如 OVERLAPPED / HANDLE / epoll_event）。
 */

typedef struct IllvmAsyncLoop IllvmAsyncLoop;

/** IO 完成回调签名：nbytes >= 0 表示传输字节数，err == 0 表示成功 */
typedef void (*IllvmAsyncIoCallback)(void* ctx, int32_t nbytes, int32_t err);

/** 异步 Accept 完成回调签名：accepted_sock >= 0 表示新连接句柄，err == 0 表示成功 */
typedef void (*IllvmAsyncAcceptCallback)(void* ctx, int64_t accepted_sock, int32_t err);

/** 异步 UDP RecvFrom 完成回调签名 */
typedef void (*IllvmAsyncRecvFromCallback)(void* ctx, int32_t nbytes, uint32_t ip_net, int32_t port, int32_t err);

IllvmAsyncLoop* illvm_pal_async_loop_create(void);
void            illvm_pal_async_loop_destroy(IllvmAsyncLoop* loop);
void            illvm_pal_async_loop_wake(IllvmAsyncLoop* loop);

/**
 * 轮询并派发已完成 IO 事件（最多阻塞 timeout_ms 毫秒；-1 表示无限等待）。
 * 返回派发的完成事件数量（< 0 表示收到退出唤醒信号）。
 */
int32_t illvm_pal_async_loop_poll(IllvmAsyncLoop* loop, int32_t timeout_ms);

/** 绑定已有套接字到异步事件循环（幂等） */
int32_t illvm_pal_async_bind_socket(IllvmAsyncLoop* loop, int64_t sock);

/** 提交 Zero-Pin 异步套接字接收（arc_owner 将在 IO 期间由运行时自动 retain/release） */
int32_t illvm_pal_async_sock_recv(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx);

/** 提交 Zero-Pin 异步套接字发送 */
int32_t illvm_pal_async_sock_send(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx);

/** 提交异步套接字 Accept（Windows 走 IOCP AcceptEx） */
int32_t illvm_pal_async_sock_accept(
    IllvmAsyncLoop* loop,
    int64_t listen_sock,
    IllvmAsyncAcceptCallback cb,
    void* ctx);

/** 提交异步 IPv4 套接字 Connect（Windows 走 IOCP ConnectEx） */
int32_t illvm_pal_async_sock_connect_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    uint32_t ip_net,
    int32_t port,
    IllvmAsyncIoCallback cb,
    void* ctx);

/** 提交 Zero-Pin 异步 IPv4 UDP RecvFrom（Windows 走 IOCP WSARecvFrom） */
int32_t illvm_pal_async_sock_recvfrom_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncRecvFromCallback cb,
    void* ctx);

/** 提交 Zero-Pin 异步 IPv4 UDP SendTo（Windows 走 IOCP WSASendTo） */
int32_t illvm_pal_async_sock_sendto_v4(
    IllvmAsyncLoop* loop,
    int64_t sock,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    uint32_t ip_net,
    int32_t port,
    IllvmAsyncIoCallback cb,
    void* ctx);

/** 以异步模式（FILE_FLAG_OVERLAPPED）打开文件并绑定到事件循环 */
void*   illvm_pal_async_file_open(
    IllvmAsyncLoop* loop,
    const uint16_t* path,
    int32_t mode,
    int32_t access,
    int32_t share);

/** 提交 Zero-Pin 异步文件读取（指定偏移量） */
int32_t illvm_pal_async_file_read(
    IllvmAsyncLoop* loop,
    void* file_handle,
    int64_t offset,
    void* arc_owner,
    uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx);

/** 提交 Zero-Pin 异步文件写入（指定偏移量） */
int32_t illvm_pal_async_file_write(
    IllvmAsyncLoop* loop,
    void* file_handle,
    int64_t offset,
    void* arc_owner,
    const uint8_t* buf_ptr,
    int32_t len,
    IllvmAsyncIoCallback cb,
    void* ctx);

void    illvm_pal_async_file_close(void* file_handle);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_PAL_ASYNC_H */
