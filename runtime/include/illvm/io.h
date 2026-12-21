#ifndef ILLVM_IO_H
#define ILLVM_IO_H

#include "illvm/string.h"
#include "illvm/array.h"

#ifdef __cplusplus
extern "C" {
#endif

/* 控制台 IO */
void         illvm_print_i32(int32_t value);
void         illvm_print_i64(int64_t value);
void         illvm_print_f64(double value);
void         illvm_print_bool(int32_t value);
void         illvm_print_string(IllvmString* str);
void         illvm_console_write_stream(int32_t stream, IllvmString* str);
void         illvm_print_newline(void);
IllvmString* illvm_read_line(void);

/* 文件与目录 IO */
int32_t      illvm_file_write_all_text(IllvmString* path, IllvmString* content);
IllvmString* illvm_file_read_all_text(IllvmString* path);
int32_t      illvm_file_write_all_bytes(IllvmString* path, IllvmArray* bytes);
IllvmArray*  illvm_file_read_all_bytes(IllvmString* path);
int32_t      illvm_file_exists(IllvmString* path);
int32_t      illvm_file_delete(IllvmString* path);
int32_t      illvm_file_copy(IllvmString* src, IllvmString* dst, int32_t overwrite);
int32_t      illvm_file_move(IllvmString* src, IllvmString* dst);
int32_t      illvm_dir_exists(IllvmString* path);
int32_t      illvm_dir_create(IllvmString* path);
int32_t      illvm_dir_delete(IllvmString* path);

/* 环境、进程与命令行参数 */
IllvmArray*  illvm_get_args(void);
IllvmString* illvm_env_get_var(IllvmString* name);
IllvmString* illvm_env_current_dir(void);
int32_t      illvm_process_run(IllvmString* cmd_line, int32_t* out_exit_code);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_IO_H */
