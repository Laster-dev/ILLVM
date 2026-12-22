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

const IllvmVTable illvm_vtable_array_val = { (IllvmDtor)0,         -11, 0 };
const IllvmVTable illvm_vtable_array_arc = { illvm_array_dtor_arc, -12, 0 };

IllvmArray* illvm_array_alloc(int32_t length, int32_t elem_size, int32_t is_arc_elem) {
    if (length < 0) length = 0;
    size_t total = sizeof(IllvmArray) + (size_t)length * (size_t)elem_size;
    const IllvmVTable* vt = is_arc_elem ? &illvm_vtable_array_arc : &illvm_vtable_array_val;
    IllvmArray* arr = (IllvmArray*)illvm_arc_alloc(total, vt);
    arr->length = length;
    arr->elem_size = elem_size;
    return arr;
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
    IllvmArray* dst = illvm_array_alloc(src->length, src->elem_size, is_arc);
    if (src->length > 0) {
        illvm_array_copy_to(src, dst, 0);
    }
    return dst;
}
