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
void    illvm_arc_thread_drain(void);

#ifdef _WIN32
/** Windows PE TLS 回调（在线程退出 DLL_THREAD_DETACH 时自动排空 TLS Slab 缓存） */
void __stdcall illvm_arc_tls_callback(void* dll_handle, uint32_t reason, void* reserved);
#endif

/** CWSO 第三层：静态 SCC 群组外部引用计数（SCC Group-RC，零追踪、零 STW） */
void*   illvm_cwso_alloc(size_t total_size, const IllvmVTable* vtable);
void    illvm_cwso_store_edge(void* owner, void** field_ptr, void* new_val);
int64_t illvm_cwso_group_count(void);
int64_t illvm_cwso_peak_group_size(void);
int32_t illvm_cwso_is_member(void* obj);

/** 委托统一分配：目标为 CWSO 群组成员时委托加入群组（打破闭包↔委托缓存环） */
void*   illvm_delegate_alloc(void* target, void* fn_ptr);

#ifdef __cplusplus
}
#endif

#endif /* ILLVM_ARC_H */
