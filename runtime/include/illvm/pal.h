#ifndef ILLVM_PAL_H
#define ILLVM_PAL_H

#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

/**
 * 平台抽象层（PAL - Platform Abstraction Layer）接口。
 * 约束：仅 runtime/src/pal/<platform>/ 允许直接调用操作系统 API，
 *       arc/ 与 core/ 模块只能通过本头文件与操作系统交互。
 */

typedef enum IllvmStdStream {
    ILLVM_STD_IN  = 0,
    ILLVM_STD_OUT = 1,
    ILLVM_STD_ERR = 2
} IllvmStdStream;

/* 内存管理 */
void*   illvm_pal_alloc_zero(size_t bytes);
void*   illvm_pal_alloc(size_t bytes);
void    illvm_pal_free(void* ptr);
int32_t illvm_pal_mem_get_available(uint64_t* out_avail_pagefile, uint64_t* out_avail_virtual);
void*   illvm_pal_mem_reserve(size_t bytes);
int32_t illvm_pal_mem_release(void* address);

/* 控制台标准流 */
int32_t illvm_pal_stream_write(IllvmStdStream stream, const void* data, uint32_t length);
int32_t illvm_pal_stream_read_byte(IllvmStdStream stream, char* out_ch);
int32_t illvm_pal_stream_read(int32_t stream, void* buf, uint32_t len);
int32_t illvm_pal_console_write_utf16(IllvmStdStream stream, const uint16_t* data, uint32_t char_len);
int32_t illvm_pal_console_read_line_utf16(uint16_t* buf, uint32_t cap, uint32_t* out_len);

/* 控制台完整能力（颜色/清屏/标题/光标/窗口/缓冲区/按键/代码页/Ctrl+C） */
typedef int32_t (*IllvmCtrlHandler)(int32_t ctrl_type);
void*    illvm_pal_console_get_std_handle(int32_t stream);
int32_t  illvm_pal_console_is_redirected(int32_t stream);
int32_t  illvm_pal_console_get_fg_color(void);
int32_t  illvm_pal_console_get_bg_color(void);
void     illvm_pal_console_set_fg_color(int32_t color);
void     illvm_pal_console_set_bg_color(int32_t color);
void     illvm_pal_console_reset_color(void);
void     illvm_pal_console_clear(void);
uint32_t illvm_pal_console_get_title(uint16_t* buf, uint32_t cap);
void     illvm_pal_console_set_title(const uint16_t* title);
int32_t  illvm_pal_console_get_cursor_left(void);
int32_t  illvm_pal_console_get_cursor_top(void);
void     illvm_pal_console_set_cursor_pos(int32_t left, int32_t top);
int32_t  illvm_pal_console_get_cursor_size(void);
void     illvm_pal_console_set_cursor_size(int32_t size);
int32_t  illvm_pal_console_get_cursor_visible(void);
void     illvm_pal_console_set_cursor_visible(int32_t visible);
int32_t  illvm_pal_console_get_window_left(void);
int32_t  illvm_pal_console_get_window_top(void);
int32_t  illvm_pal_console_get_window_width(void);
int32_t  illvm_pal_console_get_window_height(void);
void     illvm_pal_console_set_window_pos(int32_t left, int32_t top);
void     illvm_pal_console_set_window_size(int32_t width, int32_t height);
int32_t  illvm_pal_console_get_largest_window_width(void);
int32_t  illvm_pal_console_get_largest_window_height(void);
int32_t  illvm_pal_console_get_buffer_width(void);
int32_t  illvm_pal_console_get_buffer_height(void);
void     illvm_pal_console_set_buffer_size(int32_t width, int32_t height);
void     illvm_pal_console_move_buffer_area(int32_t srcLeft, int32_t srcTop, int32_t srcWidth, int32_t srcHeight, int32_t dstLeft, int32_t dstTop, uint16_t srcChar, int32_t fgColor, int32_t bgColor);
int32_t  illvm_pal_console_key_available(void);
int32_t  illvm_pal_console_read_key(int32_t intercept, uint16_t* out_char, int32_t* out_vk, int32_t* out_mods);
int32_t  illvm_pal_console_get_treat_ctrl_c(void);
void     illvm_pal_console_set_treat_ctrl_c(int32_t value);
void     illvm_pal_console_beep(int32_t freq, int32_t duration);
int32_t  illvm_pal_console_get_input_cp(void);
void     illvm_pal_console_set_input_cp(int32_t cp);
int32_t  illvm_pal_console_get_output_cp(void);
void     illvm_pal_console_set_output_cp(int32_t cp);
int32_t  illvm_pal_console_get_lock_state(int32_t is_num_lock);
void     illvm_pal_console_set_ctrl_handler(IllvmCtrlHandler handler);
int32_t  illvm_pal_cp_get_bytes(int32_t code_page, const uint16_t* chars, int32_t char_count, uint8_t* bytes, int32_t byte_cap);
int32_t  illvm_pal_cp_get_chars(int32_t code_page, const uint8_t* bytes, int32_t byte_count, uint16_t* chars, int32_t char_cap);

/* 文件系统（原生 UTF-16 路径，对齐 Windows W-API） */
int32_t illvm_pal_file_write_all(const uint16_t* path, const void* data, uint32_t length);
void*   illvm_pal_file_read_all(const uint16_t* path, uint32_t* out_length);
int32_t illvm_pal_file_exists(const uint16_t* path);
int32_t illvm_pal_file_delete(const uint16_t* path);
int32_t illvm_pal_file_copy(const uint16_t* src, const uint16_t* dst, int32_t overwrite);
int32_t illvm_pal_file_move(const uint16_t* src, const uint16_t* dst);
int32_t illvm_pal_dir_exists(const uint16_t* path);
int32_t illvm_pal_dir_create(const uint16_t* path);
int32_t illvm_pal_dir_delete(const uint16_t* path);
int32_t illvm_pal_set_current_dir(const uint16_t* path);
int32_t illvm_pal_file_get_attributes(const uint16_t* path);
int32_t illvm_pal_file_set_attributes(const uint16_t* path, int32_t attrs);
int32_t illvm_pal_fs_get_attributes_handle(void* handle);
int32_t illvm_pal_fs_get_times(const uint16_t* path, int64_t* out_creation_ticks, int64_t* out_access_ticks, int64_t* out_write_ticks);
int32_t illvm_pal_fs_set_times(const uint16_t* path, int64_t creation_ticks, int64_t access_ticks, int64_t write_ticks);
int32_t illvm_pal_fs_get_times_handle(void* handle, int64_t* out_creation_ticks, int64_t* out_access_ticks, int64_t* out_write_ticks);
int32_t illvm_pal_fs_set_times_handle(void* handle, int64_t creation_ticks, int64_t access_ticks, int64_t write_ticks);
int32_t illvm_pal_fs_create_symlink(const uint16_t* link_path, const uint16_t* target_path, int32_t is_dir);
int32_t illvm_pal_fs_read_symlink(const uint16_t* path, uint16_t** out_target, uint32_t* out_len);
int32_t illvm_pal_fs_resolve_final_target(const uint16_t* path, uint16_t** out_target, uint32_t* out_len, int32_t* out_is_dir);
int32_t illvm_pal_fs_create_anonymous_pipe(void** out_read_handle, void** out_write_handle, int32_t async_read, int32_t async_write);
int32_t illvm_pal_fs_get_unix_mode(const uint16_t* path);
int32_t illvm_pal_fs_set_unix_mode(const uint16_t* path, int32_t mode);

/* Unicode 规范化（Win32 NormalizeString / IsNormalizedString） */
int32_t illvm_pal_is_normalized_string(const uint16_t* src, int32_t src_len, int32_t form);
int32_t illvm_pal_normalize_string(int32_t form, const uint16_t* src, int32_t src_len, uint16_t* dst, int32_t dst_len);

/* 流式文件句柄（FileStream）与目录枚举 */
void*   illvm_pal_fs_open(const uint16_t* path, int32_t mode, int32_t access, int32_t share);
int32_t illvm_pal_fs_read(void* handle, void* buf, int32_t count);
int32_t illvm_pal_fs_write(void* handle, const void* buf, int32_t count);
int32_t illvm_pal_fs_read_at(void* handle, void* buf, int32_t count, int64_t offset);
int32_t illvm_pal_fs_write_at(void* handle, const void* buf, int32_t count, int64_t offset);
int64_t illvm_pal_fs_seek(void* handle, int64_t offset, int32_t origin);
int64_t illvm_pal_fs_length(void* handle);
int32_t illvm_pal_fs_set_length(void* handle, int64_t value);
void    illvm_pal_fs_flush(void* handle);
void    illvm_pal_fs_close(void* handle);
void*   illvm_pal_dir_find_first(const uint16_t* pattern, uint16_t* name_buf, uint32_t cap, int32_t* is_dir);
int32_t illvm_pal_dir_find_next(void* find_handle, uint16_t* name_buf, uint32_t cap, int32_t* is_dir);
void    illvm_pal_dir_find_close(void* find_handle);

/* 运行期 CPU 硬件指令集特性探测（位掩码，零 CRT） */
uint64_t illvm_pal_cpu_features(void);

/* 进程、环境与命令行（原生 UTF-16，对齐 Windows W-API） */
#ifndef _WIN32
void            illvm_pal_posix_init_args(int32_t argc, char** argv, char** envp);
#endif
void            illvm_pal_exit(uint32_t exit_code);
const uint16_t* illvm_pal_get_command_line(void);
uint32_t        illvm_pal_get_env(const uint16_t* name, uint16_t* buf, uint32_t cap);
int32_t         illvm_pal_set_env(const uint16_t* name, const uint16_t* value);
uint32_t        illvm_pal_expand_env(const uint16_t* src, uint16_t* dst, uint32_t cap);
uint32_t        illvm_pal_get_current_dir(uint16_t* buf, uint32_t cap);
uint32_t        illvm_pal_get_module_path(uint16_t* buf, uint32_t cap);
uint32_t        illvm_pal_get_computer_name(uint16_t* buf, uint32_t cap);
uint32_t        illvm_pal_get_system_dir(uint16_t* buf, uint32_t cap);
int32_t         illvm_pal_get_process_id(void);
int32_t         illvm_pal_processor_count(void);
int32_t         illvm_pal_run_process(const uint16_t* cmd_line, int32_t* out_exit_code);
void*           illvm_pal_process_start(const uint16_t* cmd_line, const uint16_t* working_dir, int32_t* out_pid);
int32_t     illvm_pal_process_wait(void* handle, int32_t timeout_ms, int32_t* out_exit_code);
int32_t     illvm_pal_process_kill(void* handle);
void        illvm_pal_process_close(void* handle);
int32_t     illvm_pal_unix_process_start(const uint16_t* file_name, const uint16_t* working_dir, int32_t* out_pid);
int32_t     illvm_pal_os_platform(void);

/* 线程局部存储（TLS，用于零 CRT 异常槽） */
uint32_t illvm_pal_tls_alloc(void);
void*    illvm_pal_tls_get(uint32_t key);
void     illvm_pal_tls_set(uint32_t key, void* value);

/* 系统时间与高精度计时器 */
int64_t  illvm_pal_utc_ticks(void);
int64_t  illvm_pal_tick_count64(void);
int64_t  illvm_pal_qpc_ticks(void);
int64_t  illvm_pal_qpc_freq(void);

/* 线程与轻量独占锁 */
typedef void (*IllvmThreadEntry)(void* arg);
void*    illvm_pal_thread_create(IllvmThreadEntry entry, void* arg);
void     illvm_pal_thread_join(void* handle);
void     illvm_pal_thread_sleep(int32_t milliseconds);
int32_t  illvm_pal_thread_yield(void);
int32_t  illvm_pal_current_thread_id(void);
int32_t  illvm_pal_thread_get_id(void* handle);
void*    illvm_pal_lock_create(void);
void     illvm_pal_lock_enter(void* lock_handle);
int32_t  illvm_pal_lock_try_enter(void* lock_handle);
void     illvm_pal_lock_exit(void* lock_handle);
void     illvm_pal_lock_destroy(void* lock_handle);
int32_t  illvm_pal_lock_wait(void* lock_handle, int32_t timeout_ms);
void     illvm_pal_lock_pulse(void* lock_handle);
void     illvm_pal_lock_pulse_all(void* lock_handle);

/* OS 同步对象（Event / Mutex / Semaphore） */
void*    illvm_pal_event_create(int32_t manual_reset, int32_t initial_state);
int32_t  illvm_pal_event_set(void* handle);
int32_t  illvm_pal_event_reset(void* handle);
int32_t  illvm_pal_sync_wait(void* handle, int32_t timeout_ms);
void     illvm_pal_sync_close(void* handle);
void*    illvm_pal_mutex_create(int32_t initial_owner);
int32_t  illvm_pal_mutex_release(void* handle);
void*    illvm_pal_semaphore_create(int32_t initial_count, int32_t max_count);
int32_t  illvm_pal_semaphore_release(void* handle, int32_t release_count);
int32_t  illvm_pal_sync_wait_multiple(void* const* handles, int32_t count, int32_t wait_all, int32_t timeout_ms);
int32_t  illvm_pal_sync_signal_and_wait(void* to_signal, void* to_wait_on, int32_t timeout_ms);

/* 网络套接字与 DNS（仅在引用网络模块时按需链接 ws2_32） */
int64_t  illvm_pal_tcp_listen(int32_t port);
int64_t  illvm_pal_tcp_accept(int64_t listen_sock);
int64_t  illvm_pal_tcp_connect(const char* ipv4, int32_t port);
int32_t  illvm_pal_tcp_send(int64_t sock, const void* data, int32_t length);
int32_t  illvm_pal_tcp_recv(int64_t sock, void* buffer, int32_t max_length);
void     illvm_pal_tcp_close(int64_t sock);

int64_t  illvm_pal_sock_create(int32_t af, int32_t type, int32_t protocol);
int32_t  illvm_pal_sock_bind_v4(int64_t sock, uint32_t ip_net, int32_t port);
int32_t  illvm_pal_sock_listen(int64_t sock, int32_t backlog);
int64_t  illvm_pal_sock_accept(int64_t sock, uint32_t* out_ip_net, int32_t* out_port);
int32_t  illvm_pal_sock_connect_v4(int64_t sock, uint32_t ip_net, int32_t port);
int32_t  illvm_pal_sock_sendto_v4(int64_t sock, const void* data, int32_t len, uint32_t ip_net, int32_t port);
int32_t  illvm_pal_sock_recvfrom_v4(int64_t sock, void* buf, int32_t max_len, uint32_t* out_ip_net, int32_t* out_port);
int32_t  illvm_pal_sock_shutdown(int64_t sock, int32_t how);
int32_t  illvm_pal_sock_set_opt_int(int64_t sock, int32_t level, int32_t optname, int32_t value);
int32_t  illvm_pal_sock_last_error(void);
int32_t  illvm_pal_dns_resolve_v4(const char* host, uint32_t* out_ip_net);
int32_t  illvm_pal_dns_get_hostname(char* buf, int32_t cap);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_PAL_H */
