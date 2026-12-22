#ifndef ILLVM_ARC_H
#define ILLVM_ARC_H

#include "illvm/types.h"

#ifdef __cplusplus
extern "C" {
#endif

/** ARC 强/弱引用计数与对象生命周期核心接口（平台无关） */
void*   illvm_arc_alloc(size_t total_size, const IllvmVTable* vtable);
ILLVM_PRESERVE_MOST void illvm_arc_retain(void* obj);
ILLVM_PRESERVE_MOST void illvm_arc_release(void* obj);
ILLVM_PRESERVE_MOST void illvm_arc_release_2(void* a, void* b);
ILLVM_PRESERVE_MOST void illvm_arc_release_3(void* a, void* b, void* c);
ILLVM_PRESERVE_MOST void illvm_arc_release_4(void* a, void* b, void* c, void* d);
void    illvm_arc_weak_retain(void* obj);
void*   illvm_arc_weak_retain_ptr(void* obj);
void    illvm_arc_weak_release(void* obj);
void*   illvm_arc_weak_load(void* obj);
int64_t illvm_arc_live_count(void);
void    illvm_arc_enter_multithreaded(void);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_ARC_H */
