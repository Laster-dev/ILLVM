#ifndef ILLVM_STRING_H
#define ILLVM_STRING_H

#include "illvm/types.h"
#include "illvm/array.h"

#ifdef __cplusplus
extern "C" {
#endif

/**
 * ARC 托管字符串内存布局（UTF-8 编码，末尾自带 '\0' 方便直接传给底层 OS API）。
 */
typedef struct IllvmString {
    IllvmObjectHeader header;
    int32_t           length; /* 字节长度（不含末尾 '\0'） */
    char              data[]; /* 柔性数组：UTF-8 字节内容 */
} IllvmString;

extern const IllvmVTable illvm_vtable_string;

IllvmString* illvm_string_alloc(int32_t length);
IllvmString* illvm_string_concat(IllvmString* a, IllvmString* b);
int32_t      illvm_string_length(IllvmString* s);
int32_t      illvm_string_equals(IllvmString* a, IllvmString* b);
int32_t      illvm_string_hash(IllvmString* s);
int32_t      illvm_string_char_at(IllvmString* s, int32_t index);
IllvmString* illvm_string_substring(IllvmString* s, int32_t start, int32_t length);
int32_t      illvm_string_index_of(IllvmString* s, int32_t ch);
IllvmString* illvm_string_from_bytes(IllvmArray* bytes, int32_t length);
IllvmString* illvm_i32_to_string(int32_t value);
IllvmString* illvm_i64_to_string(int64_t value);
IllvmString* illvm_f64_to_string(double value);
int32_t      illvm_parse_i32(IllvmString* s);
int64_t      illvm_parse_i64(IllvmString* s);

/* 内部整数格式化工具（供 console.c / entry.c 复用） */
int illvm_format_i64(int64_t value, char* buf);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_STRING_H */
