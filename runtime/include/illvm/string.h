#ifndef ILLVM_STRING_H
#define ILLVM_STRING_H

#include "illvm/types.h"
#include "illvm/array.h"

#ifdef __cplusplus
extern "C" {
#endif

/**
 * ARC 托管字符串内存布局（.NET 标准 UTF-16LE 编码，末尾自带 L'\0'，可直接零拷贝传给 Win32 W API）。
 * Offset 0..15 : IllvmObjectHeader (16 bytes)
 * Offset 16..19: int32_t length (UTF-16 code unit count, excluding trailing L'\0')
 * Offset 20..  : uint16_t data[] (UTF-16LE code units, null-terminated with 0)
 */
typedef struct IllvmString {
    IllvmObjectHeader header;  /* 16 bytes (offset 0..15) */
    int32_t           length;  /* UTF-16 code unit count, excluding trailing L'\0' (offset 16..19) */
    uint16_t          data[];  /* UTF-16LE code units, null-terminated with 0 (offset 20) */
} IllvmString;

extern const IllvmVTable illvm_vtable_string;

IllvmString* illvm_string_alloc(int32_t length);
IllvmString* illvm_string_from_utf16(const uint16_t* utf16, int32_t char_len);
IllvmString* illvm_string_from_utf8(const char* utf8, int32_t byte_len);
int32_t      illvm_string_to_utf8_len(const IllvmString* s);
int32_t      illvm_string_to_utf8(const IllvmString* s, char* dst, int32_t dst_cap);
char*        illvm_string_alloc_utf8(const IllvmString* s, int32_t* out_len);

IllvmString* illvm_string_concat(IllvmString* a, IllvmString* b);
int32_t      illvm_string_length(IllvmString* s);
int32_t      illvm_string_equals(IllvmString* a, IllvmString* b);
int32_t      illvm_string_compare(IllvmString* a, IllvmString* b);
int32_t      illvm_string_hash(IllvmString* s);
int32_t      illvm_string_char_at(IllvmString* s, int32_t index);
IllvmString* illvm_string_substring(IllvmString* s, int32_t start, int32_t length);
int32_t      illvm_string_index_of(IllvmString* s, int32_t ch);
IllvmString* illvm_string_from_bytes(IllvmArray* bytes, int32_t length);
IllvmString* illvm_string_from_char_count(int32_t ch, int32_t count);
IllvmString* illvm_string_from_chars(IllvmArray* chars, int32_t start, int32_t length);
IllvmString* illvm_i32_to_string(int32_t value);
IllvmString* illvm_i64_to_string(int64_t value);
IllvmString* illvm_f64_to_string(double value);
IllvmString* illvm_f32_to_string(float value);
int32_t      illvm_parse_i32(IllvmString* s);
int64_t      illvm_parse_i64(IllvmString* s);

/* 内部整数格式化工具（供 console.c / entry.c 复用） */
int illvm_format_i64(int64_t value, char* buf);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_STRING_H */
