/*
 * 平台无关的命令行参数解析（底层通过 PAL 获取原始命令行，输出 ARC string[]）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"
#include "illvm/arc.h"

extern void* memcpy(void* dst, const void* src, size_t count);

static IllvmArray* illvm_parse_args_impl(int32_t skip_first) {
    const char* cmd = illvm_pal_get_command_line();
    if (!cmd) return illvm_array_alloc(0, (int32_t)sizeof(void*), 1);

    IllvmString* parsed[128];
    int32_t total = 0;
    const char* p = cmd;
    while (*p && total < 128) {
        while (*p == ' ' || *p == '\t') p++;
        if (!*p) break;

        const char* start;
        int32_t len = 0;
        if (*p == '"') {
            p++;
            start = p;
            while (*p && *p != '"') { p++; len++; }
            if (*p == '"') p++;
        } else {
            start = p;
            while (*p && *p != ' ' && *p != '\t') { p++; len++; }
        }

        IllvmString* s = illvm_string_alloc(len);
        if (len > 0) memcpy(s->data, start, (size_t)len);
        parsed[total++] = s;
    }

    int32_t offset = (skip_first && total > 0) ? 1 : 0;
    int32_t argCount = total > offset ? total - offset : 0;
    IllvmArray* arr = illvm_array_alloc(argCount, (int32_t)sizeof(void*), 1);
    void** elems = (void**)((uint8_t*)arr + sizeof(IllvmArray));
    if (offset > 0) {
        illvm_arc_release(parsed[0]);
    }
    for (int32_t i = 0; i < argCount; i++) {
        elems[i] = parsed[i + offset];
    }
    return arr;
}

IllvmArray* illvm_get_args(void) {
    return illvm_parse_args_impl(1);
}

IllvmArray* illvm_get_command_line_args(void) {
    return illvm_parse_args_impl(0);
}
