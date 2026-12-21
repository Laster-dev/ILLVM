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
