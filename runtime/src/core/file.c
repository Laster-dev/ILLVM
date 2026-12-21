/*
 * 平台无关的文件 IO 桥接层（底层走 PAL，UTF-16 IllvmString <-> UTF-8 PAL）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"
#include "illvm/arc.h"

extern void* memcpy(void* dst, const void* src, size_t count);

int32_t illvm_file_write_all_text(IllvmString* path, IllvmString* content) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t content_len = 0;
    char* content_u8 = (content && content->length > 0)
        ? illvm_string_alloc_utf8(content, &content_len)
        : (char*)0;
    int32_t ok = illvm_pal_file_write_all(path_u8, content_u8, (uint32_t)content_len);
    illvm_pal_free(path_u8);
    if (content_u8) illvm_pal_free(content_u8);
    return ok;
}

IllvmString* illvm_file_read_all_text(IllvmString* path) {
    if (!path || path->length == 0) return illvm_string_alloc(0);
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return illvm_string_alloc(0);
    uint32_t len = 0;
    void* raw = illvm_pal_file_read_all(path_u8, &len);
    illvm_pal_free(path_u8);
    if (!raw || len == 0) {
        if (raw) illvm_pal_free(raw);
        return illvm_string_alloc(0);
    }
    IllvmString* res = illvm_string_from_utf8((const char*)raw, (int32_t)len);
    illvm_pal_free(raw);
    return res;
}

int32_t illvm_file_exists(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_file_exists(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_file_delete(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_file_delete(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_file_write_all_bytes(IllvmString* path, IllvmArray* bytes) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    const void* data = bytes ? (const void*)((const uint8_t*)bytes + sizeof(IllvmArray)) : (const void*)0;
    uint32_t len = bytes ? (uint32_t)bytes->length : 0;
    int32_t res = illvm_pal_file_write_all(path_u8, data, len);
    illvm_pal_free(path_u8);
    return res;
}

IllvmArray* illvm_file_read_all_bytes(IllvmString* path) {
    if (!path || path->length == 0) return illvm_array_alloc(0, 1, 0);
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return illvm_array_alloc(0, 1, 0);
    uint32_t len = 0;
    void* raw = illvm_pal_file_read_all(path_u8, &len);
    illvm_pal_free(path_u8);
    if (!raw || len == 0) {
        if (raw) illvm_pal_free(raw);
        return illvm_array_alloc(0, 1, 0);
    }
    IllvmArray* arr = illvm_array_alloc((int32_t)len, 1, 0);
    memcpy((uint8_t*)arr + sizeof(IllvmArray), raw, len);
    illvm_pal_free(raw);
    return arr;
}

int32_t illvm_file_copy(IllvmString* src, IllvmString* dst, int32_t overwrite) {
    if (!src || !dst || src->length == 0 || dst->length == 0) return 0;
    char* src_u8 = illvm_string_alloc_utf8(src, (int32_t*)0);
    char* dst_u8 = illvm_string_alloc_utf8(dst, (int32_t*)0);
    int32_t res = (src_u8 && dst_u8) ? illvm_pal_file_copy(src_u8, dst_u8, overwrite) : 0;
    if (src_u8) illvm_pal_free(src_u8);
    if (dst_u8) illvm_pal_free(dst_u8);
    return res;
}

int32_t illvm_file_move(IllvmString* src, IllvmString* dst) {
    if (!src || !dst || src->length == 0 || dst->length == 0) return 0;
    char* src_u8 = illvm_string_alloc_utf8(src, (int32_t*)0);
    char* dst_u8 = illvm_string_alloc_utf8(dst, (int32_t*)0);
    int32_t res = (src_u8 && dst_u8) ? illvm_pal_file_move(src_u8, dst_u8) : 0;
    if (src_u8) illvm_pal_free(src_u8);
    if (dst_u8) illvm_pal_free(dst_u8);
    return res;
}

int32_t illvm_dir_exists(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_dir_exists(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_dir_create(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_dir_create(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_dir_delete(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_dir_delete(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_dir_set_current(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_set_current_dir(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_file_get_attributes(IllvmString* path) {
    if (!path || path->length == 0) return -1;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return -1;
    int32_t res = illvm_pal_file_get_attributes(path_u8);
    illvm_pal_free(path_u8);
    return res;
}

int32_t illvm_file_set_attributes(IllvmString* path, int32_t attrs) {
    if (!path || path->length == 0) return 0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return 0;
    int32_t res = illvm_pal_file_set_attributes(path_u8, attrs);
    illvm_pal_free(path_u8);
    return res;
}

void* illvm_fs_open(IllvmString* path, int32_t mode, int32_t access, int32_t share) {
    if (!path || path->length == 0) return (void*)0;
    char* path_u8 = illvm_string_alloc_utf8(path, (int32_t*)0);
    if (!path_u8) return (void*)0;
    void* h = illvm_pal_fs_open(path_u8, mode, access, share);
    illvm_pal_free(path_u8);
    return h;
}

int32_t illvm_fs_read(void* handle, IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!handle || !buffer || offset < 0 || count <= 0 || offset + count > buffer->length) return 0;
    uint8_t* dst = (uint8_t*)(buffer + 1) + offset;
    return illvm_pal_fs_read(handle, dst, count);
}

int32_t illvm_fs_write(void* handle, IllvmArray* buffer, int32_t offset, int32_t count) {
    if (!handle || !buffer || offset < 0 || count <= 0 || offset + count > buffer->length) return 0;
    const uint8_t* src = (const uint8_t*)(buffer + 1) + offset;
    return illvm_pal_fs_write(handle, src, count);
}

void* illvm_dir_find_first(IllvmString* pattern, IllvmString** out_name, int32_t* out_is_dir) {
    if (!pattern || pattern->length == 0) return (void*)0;
    char* pat_u8 = illvm_string_alloc_utf8(pattern, (int32_t*)0);
    if (!pat_u8) return (void*)0;
    char buf[300];
    int32_t is_dir = 0;
    void* h = illvm_pal_dir_find_first(pat_u8, buf, (uint32_t)sizeof(buf), &is_dir);
    illvm_pal_free(pat_u8);
    if (!h) return (void*)0;
    IllvmString* s = illvm_string_from_utf8(buf, -1);
    if (out_name) *out_name = s;
    if (out_is_dir) *out_is_dir = is_dir;
    return h;
}

int32_t illvm_dir_find_next(void* find_handle, IllvmString** out_name, int32_t* out_is_dir) {
    if (!find_handle) return 0;
    char buf[300];
    int32_t is_dir = 0;
    if (!illvm_pal_dir_find_next(find_handle, buf, (uint32_t)sizeof(buf), &is_dir)) return 0;
    IllvmString* s = illvm_string_from_utf8(buf, -1);
    if (out_name) {
        if (*out_name) illvm_arc_release(*out_name);
        *out_name = s;
    }
    if (out_is_dir) *out_is_dir = is_dir;
    return 1;
}
