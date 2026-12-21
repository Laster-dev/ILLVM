/*
 * 平台无关的环境变量与子进程启动桥接层（底层走 PAL，UTF-16 IllvmString <-> UTF-8 PAL）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"

IllvmString* illvm_env_get_var(IllvmString* name) {
    if (!name || name->length == 0) return (IllvmString*)0;
    char* name_u8 = illvm_string_alloc_utf8(name, (int32_t*)0);
    if (!name_u8) return (IllvmString*)0;
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) {
        illvm_pal_free(name_u8);
        return (IllvmString*)0;
    }
    uint32_t len = illvm_pal_get_env(name_u8, buf, 4096);
    illvm_pal_free(name_u8);
    if (len == 0 || len >= 4096) {
        illvm_pal_free(buf);
        return (IllvmString*)0;
    }
    IllvmString* res = illvm_string_from_utf8(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_current_dir(void) {
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) return illvm_string_alloc(0);
    uint32_t len = illvm_pal_get_current_dir(buf, 4096);
    IllvmString* res = illvm_string_from_utf8(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

int32_t illvm_process_run(IllvmString* cmd_line, int32_t* out_exit_code) {
    if (!cmd_line || cmd_line->length == 0) return 0;
    char* cmd_u8 = illvm_string_alloc_utf8(cmd_line, (int32_t*)0);
    if (!cmd_u8) return 0;
    int32_t ok = illvm_pal_run_process(cmd_u8, out_exit_code);
    illvm_pal_free(cmd_u8);
    return ok;
}

int32_t illvm_env_set_var(IllvmString* name, IllvmString* value) {
    if (!name || name->length == 0) return 0;
    char* name_u8 = illvm_string_alloc_utf8(name, (int32_t*)0);
    if (!name_u8) return 0;
    char* val_u8 = value ? illvm_string_alloc_utf8(value, (int32_t*)0) : (char*)0;
    int32_t ok = illvm_pal_set_env(name_u8, val_u8);
    illvm_pal_free(name_u8);
    if (val_u8) illvm_pal_free(val_u8);
    return ok;
}

IllvmString* illvm_env_expand(IllvmString* src) {
    if (!src || src->length == 0) return illvm_string_alloc(0);
    char* src_u8 = illvm_string_alloc_utf8(src, (int32_t*)0);
    if (!src_u8) return illvm_string_alloc(0);
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) {
        illvm_pal_free(src_u8);
        return illvm_string_alloc(0);
    }
    uint32_t len = illvm_pal_expand_env(src_u8, buf, 4096);
    illvm_pal_free(src_u8);
    IllvmString* res = illvm_string_from_utf8(buf, (int32_t)len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_command_line(void) {
    const char* cmd = illvm_pal_get_command_line();
    if (!cmd) return illvm_string_alloc(0);
    return illvm_string_from_utf8(cmd, -1);
}

IllvmString* illvm_env_module_path(void) {
    char buf[1024];
    uint32_t len = illvm_pal_get_module_path(buf, (uint32_t)sizeof(buf));
    return illvm_string_from_utf8(buf, (int32_t)len);
}

IllvmString* illvm_env_computer_name(void) {
    char buf[256];
    uint32_t len = illvm_pal_get_computer_name(buf, (uint32_t)sizeof(buf));
    return illvm_string_from_utf8(buf, (int32_t)len);
}

IllvmString* illvm_env_system_dir(void) {
    char buf[512];
    uint32_t len = illvm_pal_get_system_dir(buf, (uint32_t)sizeof(buf));
    return illvm_string_from_utf8(buf, (int32_t)len);
}

void* illvm_process_start(IllvmString* cmd_line, IllvmString* working_dir, int32_t* out_pid) {
    if (!cmd_line || cmd_line->length == 0) return (void*)0;
    char* cmd_u8 = illvm_string_alloc_utf8(cmd_line, (int32_t*)0);
    if (!cmd_u8) return (void*)0;
    char* wd_u8 = working_dir ? illvm_string_alloc_utf8(working_dir, (int32_t*)0) : (char*)0;
    void* h = illvm_pal_process_start(cmd_u8, wd_u8, out_pid);
    illvm_pal_free(cmd_u8);
    if (wd_u8) illvm_pal_free(wd_u8);
    return h;
}
