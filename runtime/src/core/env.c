/*
 * 平台无关的环境变量与子进程启动桥接层（全程原生 UTF-16 直传 PAL，零 UTF-8 临时转换）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"

IllvmString* illvm_env_get_var(IllvmString* name) {
    if (!name || name->length == 0) return (IllvmString*)0;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc(4096 * sizeof(uint16_t));
    if (!buf) return (IllvmString*)0;
    uint32_t len = illvm_pal_get_env(name->data, buf, 4096);
    if (len == 0 || len >= 4096) {
        illvm_pal_free(buf);
        return (IllvmString*)0;
    }
    IllvmString* res = illvm_string_from_utf16(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_current_dir(void) {
    uint16_t* buf = (uint16_t*)illvm_pal_alloc(4096 * sizeof(uint16_t));
    if (!buf) return illvm_string_alloc(0);
    uint32_t len = illvm_pal_get_current_dir(buf, 4096);
    IllvmString* res = illvm_string_from_utf16(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

int32_t illvm_process_run(IllvmString* cmd_line, int32_t* out_exit_code) {
    if (!cmd_line || cmd_line->length == 0) return 0;
    return illvm_pal_run_process(cmd_line->data, out_exit_code);
}

int32_t illvm_env_set_var(IllvmString* name, IllvmString* value) {
    if (!name || name->length == 0) return 0;
    const uint16_t* val_w = value ? value->data : (const uint16_t*)0;
    return illvm_pal_set_env(name->data, val_w);
}

IllvmString* illvm_env_expand(IllvmString* src) {
    if (!src || src->length == 0) return illvm_string_alloc(0);
    uint16_t* buf = (uint16_t*)illvm_pal_alloc(4096 * sizeof(uint16_t));
    if (!buf) return illvm_string_alloc(0);
    uint32_t len = illvm_pal_expand_env(src->data, buf, 4096);
    IllvmString* res = illvm_string_from_utf16(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_command_line(void) {
    const uint16_t* cmd = illvm_pal_get_command_line();
    if (!cmd) return illvm_string_alloc(0);
    return illvm_string_from_utf16(cmd, -1);
}

IllvmString* illvm_env_module_path(void) {
    uint16_t buf[1024];
    uint32_t len = illvm_pal_get_module_path(buf, 1024);
    return illvm_string_from_utf16(buf, (int32_t)len);
}

IllvmString* illvm_env_computer_name(void) {
    uint16_t buf[256];
    uint32_t len = illvm_pal_get_computer_name(buf, 256);
    return illvm_string_from_utf16(buf, (int32_t)len);
}

IllvmString* illvm_env_system_dir(void) {
    uint16_t buf[512];
    uint32_t len = illvm_pal_get_system_dir(buf, 512);
    return illvm_string_from_utf16(buf, (int32_t)len);
}

void* illvm_process_start(IllvmString* cmd_line, IllvmString* working_dir, int32_t* out_pid) {
    if (!cmd_line || cmd_line->length == 0) return (void*)0;
    const uint16_t* wd_w = (working_dir && working_dir->length > 0) ? working_dir->data : (const uint16_t*)0;
    return illvm_pal_process_start(cmd_line->data, wd_w, out_pid);
}
