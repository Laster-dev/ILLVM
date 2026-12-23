/*
 * 平台无关的文件 IO 桥接层（路径零拷贝 UTF-16 直传 PAL，文本内容默认 UTF-8 与原版 .NET 一致）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"
#include "illvm/arc.h"

extern void* memcpy(void* dst, const void* src, size_t count);

int32_t illvm_file_write_all_text(IllvmString* path, IllvmString* content) {
    if (!path || path->length == 0) return 0;
    int32_t content_len = 0;
    char* content_u8 = (content && content->length > 0)
        ? illvm_string_alloc_utf8(content, &content_len)
        : (char*)0;
    int32_t ok = illvm_pal_file_write_all(path->data, content_u8, (uint32_t)content_len);
    if (content_u8) illvm_pal_free(content_u8);
    return ok;
}

IllvmString* illvm_file_read_all_text(IllvmString* path) {
    if (!path || path->length == 0) return illvm_string_alloc(0);
    uint32_t len = 0;
    void* raw = illvm_pal_file_read_all(path->data, &len);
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
    return illvm_pal_file_exists(path->data);
}

int32_t illvm_file_delete(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_file_delete(path->data);
}

int32_t illvm_file_write_all_bytes(IllvmString* path, IllvmArray* bytes) {
    if (!path || path->length == 0) return 0;
    const void* data = bytes ? (const void*)((const uint8_t*)bytes + sizeof(IllvmArray)) : (const void*)0;
    uint32_t len = bytes ? (uint32_t)bytes->length : 0;
    return illvm_pal_file_write_all(path->data, data, len);
}

IllvmArray* illvm_file_read_all_bytes(IllvmString* path) {
    if (!path || path->length == 0) return illvm_array_alloc(0, 1, 0);
    uint32_t len = 0;
    void* raw = illvm_pal_file_read_all(path->data, &len);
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
    return illvm_pal_file_copy(src->data, dst->data, overwrite);
}

int32_t illvm_file_move(IllvmString* src, IllvmString* dst) {
    if (!src || !dst || src->length == 0 || dst->length == 0) return 0;
    return illvm_pal_file_move(src->data, dst->data);
}

int32_t illvm_dir_exists(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_dir_exists(path->data);
}

int32_t illvm_dir_create(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_dir_create(path->data);
}

int32_t illvm_dir_delete(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_dir_delete(path->data);
}

int32_t illvm_dir_set_current(IllvmString* path) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_set_current_dir(path->data);
}

int32_t illvm_file_get_attributes(IllvmString* path) {
    if (!path || path->length == 0) return -1;
    return illvm_pal_file_get_attributes(path->data);
}

int32_t illvm_file_set_attributes(IllvmString* path, int32_t attrs) {
    if (!path || path->length == 0) return 0;
    return illvm_pal_file_set_attributes(path->data, attrs);
}

void* illvm_fs_open(IllvmString* path, int32_t mode, int32_t access, int32_t share) {
    if (!path || path->length == 0) return (void*)0;
    return illvm_pal_fs_open(path->data, mode, access, share);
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

int32_t illvm_fs_read_at(void* handle, IllvmArray* buffer, int32_t offset, int32_t count, int64_t file_offset) {
    if (!handle || !buffer || offset < 0 || count <= 0 || offset + count > buffer->length || file_offset < 0) return 0;
    uint8_t* dst = (uint8_t*)(buffer + 1) + offset;
    return illvm_pal_fs_read_at(handle, dst, count, file_offset);
}

int32_t illvm_fs_write_at(void* handle, IllvmArray* buffer, int32_t offset, int32_t count, int64_t file_offset) {
    if (!handle || !buffer || offset < 0 || count <= 0 || offset + count > buffer->length || file_offset < 0) return 0;
    const uint8_t* src = (const uint8_t*)(buffer + 1) + offset;
    return illvm_pal_fs_write_at(handle, src, count, file_offset);
}

void* illvm_dir_find_first(IllvmString* pattern, IllvmString** out_name, int32_t* out_is_dir) {
    if (!pattern || pattern->length == 0) return (void*)0;
    uint16_t buf[300];
    int32_t is_dir = 0;
    void* h = illvm_pal_dir_find_first(pattern->data, buf, 300, &is_dir);
    if (!h) return (void*)0;
    IllvmString* s = illvm_string_from_utf16(buf, -1);
    if (out_name) *out_name = s;
    if (out_is_dir) *out_is_dir = is_dir;
    return h;
}

int32_t illvm_dir_find_next(void* find_handle, IllvmString** out_name, int32_t* out_is_dir) {
    if (!find_handle) return 0;
    uint16_t buf[300];
    int32_t is_dir = 0;
    if (!illvm_pal_dir_find_next(find_handle, buf, 300, &is_dir)) return 0;
    IllvmString* s = illvm_string_from_utf16(buf, -1);
    if (out_name) {
        if (*out_name) illvm_arc_release(*out_name);
        *out_name = s;
    }
    if (out_is_dir) *out_is_dir = is_dir;
    return 1;
}
