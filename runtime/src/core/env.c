/*
 * 平台无关的环境变量与子进程启动桥接层（底层走 PAL）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);

IllvmString* illvm_env_get_var(IllvmString* name) {
    if (!name || name->length == 0) return (IllvmString*)0;
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) return (IllvmString*)0;
    uint32_t len = illvm_pal_get_env(name->data, buf, 4096);
    if (len == 0 || len >= 4096) {
        illvm_pal_free(buf);
        return (IllvmString*)0;
    }
    IllvmString* res = illvm_string_alloc((int32_t)len);
    memcpy(res->data, buf, len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_current_dir(void) {
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) return illvm_string_alloc(0);
    uint32_t len = illvm_pal_get_current_dir(buf, 4096);
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    illvm_pal_free(buf);
    return res;
}

int32_t illvm_process_run(IllvmString* cmd_line, int32_t* out_exit_code) {
    if (!cmd_line || cmd_line->length == 0) return 0;
    return illvm_pal_run_process(cmd_line->data, out_exit_code);
}

int32_t illvm_env_set_var(IllvmString* name, IllvmString* value) {
    if (!name || name->length == 0) return 0;
    return illvm_pal_set_env(name->data, value ? value->data : (const char*)0);
}

IllvmString* illvm_env_expand(IllvmString* src) {
    if (!src || src->length == 0) return illvm_string_alloc(0);
    char* buf = (char*)illvm_pal_alloc(4096);
    if (!buf) return illvm_string_alloc(0);
    uint32_t len = illvm_pal_expand_env(src->data, buf, 4096);
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    illvm_pal_free(buf);
    return res;
}

IllvmString* illvm_env_command_line(void) {
    const char* cmd = illvm_pal_get_command_line();
    if (!cmd) return illvm_string_alloc(0);
    int32_t len = 0;
    while (cmd[len]) len++;
    IllvmString* res = illvm_string_alloc(len);
    if (len > 0) memcpy(res->data, cmd, (size_t)len);
    return res;
}

IllvmString* illvm_env_module_path(void) {
    char buf[1024];
    uint32_t len = illvm_pal_get_module_path(buf, (uint32_t)sizeof(buf));
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    return res;
}

IllvmString* illvm_env_computer_name(void) {
    char buf[256];
    uint32_t len = illvm_pal_get_computer_name(buf, (uint32_t)sizeof(buf));
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    return res;
}

IllvmString* illvm_env_system_dir(void) {
    char buf[512];
    uint32_t len = illvm_pal_get_system_dir(buf, (uint32_t)sizeof(buf));
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    return res;
}

void* illvm_process_start(IllvmString* cmd_line, IllvmString* working_dir, int32_t* out_pid) {
    if (!cmd_line || cmd_line->length == 0) return (void*)0;
    return illvm_pal_process_start(cmd_line->data, working_dir ? working_dir->data : (const char*)0, out_pid);
}
