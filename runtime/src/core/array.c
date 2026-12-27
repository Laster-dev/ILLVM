/*
 * 平台无关的 ARC 一维数组实现。
 */
#include "illvm/array.h"
#include "illvm/arc.h"

/** 引用类型一维数组析构函数：逐个 release 所有 ARC 元素 */
static void illvm_array_dtor_arc(void* obj) {
    IllvmArray* arr = (IllvmArray*)obj;
    void** elems = (void**)((uint8_t*)arr + sizeof(IllvmArray));
    for (int32_t i = 0; i < arr->length; i++) {
        illvm_arc_release(elems[i]);
    }
}

/** 含 ARC 引用字段的值类型元素数组析构函数：逐个 release 元素的 ARC 字段 */
static void illvm_array_dtor_struct(void* obj) {
    IllvmArray* arr = (IllvmArray*)obj;
    uint8_t* data = (uint8_t*)arr + sizeof(IllvmArray);
    for (int32_t i = 0; i < arr->length; i++) {
        if (arr->elem_release)
            arr->elem_release(data + (size_t)i * (size_t)arr->elem_size);
    }
}

const IllvmVTable illvm_vtable_array_val = { (IllvmDtor)0,         -11, 0 };
const IllvmVTable illvm_vtable_array_arc = { illvm_array_dtor_arc, -12, 0 };
const IllvmVTable illvm_vtable_array_struct = { illvm_array_dtor_struct, -11, 0 };

IllvmArray* illvm_array_alloc_ex(int32_t length, int32_t elem_size,
                                 void (*elem_retain)(void*), void (*elem_release)(void*)) {
    if (length < 0) length = 0;
    size_t total = sizeof(IllvmArray) + (size_t)length * (size_t)elem_size;
    const IllvmVTable* vt = elem_release ? &illvm_vtable_array_struct : &illvm_vtable_array_val;
    IllvmArray* arr = (IllvmArray*)illvm_arc_alloc(total, vt);
    arr->length = length;
    arr->elem_size = elem_size;
    arr->elem_retain = elem_retain;
    arr->elem_release = elem_release;
    return arr;
}

IllvmArray* illvm_array_alloc(int32_t length, int32_t elem_size, int32_t is_arc_elem) {
    if (length < 0) length = 0;
    size_t total = sizeof(IllvmArray) + (size_t)length * (size_t)elem_size;
    const IllvmVTable* vt = is_arc_elem ? &illvm_vtable_array_arc : &illvm_vtable_array_val;
    IllvmArray* arr = (IllvmArray*)illvm_arc_alloc(total, vt);
    arr->length = length;
    arr->elem_size = elem_size;
    arr->elem_retain = (void (*)(void*))0;
    arr->elem_release = (void (*)(void*))0;
    return arr;
}

IllvmArray* illvm_array_alloc_ref(int32_t length, int32_t elem_size, int32_t (*elem_check)(void* val)) {
    if (length < 0) length = 0;
    size_t total = sizeof(IllvmArray) + (size_t)length * (size_t)elem_size;
    IllvmArray* arr = (IllvmArray*)illvm_arc_alloc(total, &illvm_vtable_array_arc);
    arr->length = length;
    arr->elem_size = elem_size;
    arr->elem_retain = (void (*)(void*))(uintptr_t)elem_check;
    arr->elem_release = (void (*)(void*))0;
    return arr;
}

int32_t illvm_array_check_elem(IllvmArray* arr, void* val) {
    if (!arr || !val) return 1;
    if (arr->header.vtable != &illvm_vtable_array_arc) return 1;
    int32_t (*check)(void*) = (int32_t (*)(void*))(uintptr_t)arr->elem_retain;
    return check ? check(val) : 1;
}

int32_t illvm_array_length(IllvmArray* arr) {
    return arr ? arr->length : 0;
}

extern void* memmove(void* dst, const void* src, size_t count);

int32_t illvm_array_copy_to(IllvmArray* src, IllvmArray* dst, int32_t dst_index) {
    if (!src || !dst) return -1;
    if (dst_index < 0 || dst_index + src->length > dst->length) return -2;
    if (src->length == 0) return 0;
    if (src->elem_size != dst->elem_size) return -3;

    uint8_t* src_data = (uint8_t*)src + sizeof(IllvmArray);
    uint8_t* dst_data = (uint8_t*)dst + sizeof(IllvmArray);
    if (src->header.vtable == &illvm_vtable_array_arc) {
        void** s = (void**)src_data;
        void** d = (void**)dst_data + dst_index;
        if (src == dst && dst_index > 0) {
            for (int32_t i = src->length - 1; i >= 0; i--) {
                void* v = s[i];
                illvm_arc_retain(v);
                void* old = d[i];
                d[i] = v;
                illvm_arc_release(old);
            }
        } else {
            for (int32_t i = 0; i < src->length; i++) {
                void* v = s[i];
                illvm_arc_retain(v);
                void* old = d[i];
                d[i] = v;
                illvm_arc_release(old);
            }
        }
    } else if (src->elem_release || dst->elem_release) {
        size_t es = (size_t)src->elem_size;
        if (src == dst && dst_index > 0) {
            for (int32_t i = src->length - 1; i >= 0; i--) {
                uint8_t* s = src_data + (size_t)i * es;
                uint8_t* d = dst_data + (size_t)(dst_index + i) * es;
                if (src->elem_retain) src->elem_retain(s);
                if (dst->elem_release) dst->elem_release(d);
                memmove(d, s, es);
            }
        } else {
            for (int32_t i = 0; i < src->length; i++) {
                uint8_t* s = src_data + (size_t)i * es;
                uint8_t* d = dst_data + (size_t)(dst_index + i) * es;
                if (src->elem_retain) src->elem_retain(s);
                if (dst->elem_release) dst->elem_release(d);
                memmove(d, s, es);
            }
        }
    } else {
        memmove(dst_data + (size_t)dst_index * (size_t)src->elem_size,
                src_data,
                (size_t)src->length * (size_t)src->elem_size);
    }
    return 0;
}

IllvmArray* illvm_array_clone(IllvmArray* src) {
    if (!src) return (IllvmArray*)0;
    int32_t is_arc = (src->header.vtable == &illvm_vtable_array_arc) ? 1 : 0;
    IllvmArray* dst = (is_arc || !src->elem_release)
        ? illvm_array_alloc(src->length, src->elem_size, is_arc)
        : illvm_array_alloc_ex(src->length, src->elem_size, src->elem_retain, src->elem_release);
    if (src->length > 0) {
        illvm_array_copy_to(src, dst, 0);
    }
    return dst;
}
