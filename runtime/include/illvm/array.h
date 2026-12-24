#ifndef ILLVM_ARRAY_H
#define ILLVM_ARRAY_H

#include "illvm/types.h"

#ifdef __cplusplus
extern "C" {
#endif

/**
 * ARC 一维数组内存布局（头部固定 24 字节，8 字节对齐）。
 * 元素数据紧跟在偏移 24 字节之后：element[i] = (uint8_t*)arr + 24 + i * elem_size。
 */
typedef struct IllvmArray {
    IllvmObjectHeader header;
    int32_t           length;       /* 数组元素个数 */
    int32_t           elem_size;    /* 单个元素的字节大小 */
    void            (*elem_retain)(void* elem);  /* 值类型元素内含 ARC 字段时的 retain 回调，可为空 */
    void            (*elem_release)(void* elem); /* 值类型元素内含 ARC 字段时的 release 回调，可为空 */
} IllvmArray;

extern const IllvmVTable illvm_vtable_array_val;
extern const IllvmVTable illvm_vtable_array_arc;

IllvmArray* illvm_array_alloc(int32_t length, int32_t elem_size, int32_t is_arc_elem);
IllvmArray* illvm_array_alloc_ex(int32_t length, int32_t elem_size,
                                 void (*elem_retain)(void*), void (*elem_release)(void*));
/** ARC 引用数组分配：复用 elem_retain 槽位保存元素协变类型检查回调（可为空）。 */
IllvmArray* illvm_array_alloc_ref(int32_t length, int32_t elem_size, int32_t (*elem_check)(void* val));
int32_t     illvm_array_check_elem(IllvmArray* arr, void* val);
int32_t     illvm_array_length(IllvmArray* arr);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_ARRAY_H */
