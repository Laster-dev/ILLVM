#ifndef ILLVM_TYPES_H
#define ILLVM_TYPES_H

#include <stdint.h>
#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

/** 热路径运行时辅助函数（ARC/EH）使用 preserve_most 调用约定，避免调用点溢出/恢复易失寄存器 */
#if defined(__clang__) && defined(__x86_64__)
#define ILLVM_PRESERVE_MOST __attribute__((preserve_most))
#else
#define ILLVM_PRESERVE_MOST
#endif

/** 不可变常驻对象的引用计数哨兵值（用于编译期字符串字面量，零堆分配） */
#define ILLVM_REFCOUNT_IMMORTAL  (-1)

/** 对象正在执行析构函数（防止 Dispose() 内部 retain/release 触发递归销毁） */
#define ILLVM_REFCOUNT_DEINITING (-2)

/** 对象引用计数归零时调用的析构函数签名（由编译器自动生成 __destroy_<Type>） */
typedef void (*IllvmDtor)(void* obj);

/**
 * 静态虚方法表头部结构。
 * 每个 class 对应一份全局只读 VTable，第 0 项固定为析构函数指针，
 * 后续紧跟编译器追加的虚方法函数指针槽位。
 */
typedef struct IllvmVTable {
    IllvmDtor dtor;      /* 对象销毁函数（先调 IDisposable.Dispose，再释放所有 ARC 字段） */
    int32_t   type_id;   /* 编译器分配的静态类型编号（用于闭世界接口分发） */
    int32_t   reserved;  /* 8 字节对齐保留位 */
} IllvmVTable;

/**
 * 所有 ARC 堆对象的统一内存头（固定 16 字节，紧接在对象实例字段之前）。
 * weak_count 初始为 1（存活对象自身持有 1 份弱引用）；强计数归零时销毁对象并减 1 弱计数，
 * 直到 weak_count 也归零时才归还堆内存。
 */
typedef struct IllvmObjectHeader {
    const IllvmVTable* vtable;     /* 指向所属类型的静态虚表 */
    int32_t            ref_count;  /* 强引用计数；-1 = 常驻，-2 = 正在析构 */
    int32_t            weak_count; /* 弱引用计数（存活对象初始为 1） */
} IllvmObjectHeader;

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_TYPES_H */
