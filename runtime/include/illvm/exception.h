#ifndef ILLVM_EXCEPTION_H
#define ILLVM_EXCEPTION_H

#include "illvm/types.h"

#ifdef __cplusplus
extern "C" {
#endif

/**
 * 零 CRT 线程局部异常传播运行时接口：
 * 异常对象本身是标准 ARC 堆对象（System.Exception 及其子类），
 * 跨栈帧传播与捕获全程保持引用计数守恒、零内存泄漏。
 */
void  illvm_eh_throw(void* ex);
ILLVM_PRESERVE_MOST void* illvm_eh_peek(void);
ILLVM_PRESERVE_MOST uint8_t illvm_eh_has(void);
void* illvm_eh_take(void);
void  illvm_eh_check_unhandled(void);
void  illvm_eh_report_unhandled(void* ex);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_EXCEPTION_H */
