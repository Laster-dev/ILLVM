/*
 * 平台无关的零 CRT 异常传播槽实现（底层使用 PAL TLS，全程线程安全 + ARC 托管）。
 */
#include "illvm/exception.h"
#include "illvm/arc.h"
#include "illvm/pal.h"
#include "illvm/string.h"

#define ILLVM_TLS_UNINIT 0xFFFFFFFFu

static uint32_t g_eh_tls_key = ILLVM_TLS_UNINIT;

static uint32_t ensure_tls_key(void) {
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key != ILLVM_TLS_UNINIT) return key;

    uint32_t fresh = illvm_pal_tls_alloc();
    uint32_t expected = ILLVM_TLS_UNINIT;
    if (__atomic_compare_exchange_n(&g_eh_tls_key, &expected, fresh, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        return fresh;
    }
    return expected;
}

/** 抛出异常：接管 ex 的 +1 ARC 所有权并写入当前线程的异常槽 */
void illvm_eh_throw(void* ex) {
    uint32_t key = ensure_tls_key();
    void* prev = illvm_pal_tls_get(key);
    if (prev && prev != ex) {
        illvm_arc_release(prev);
    }
    illvm_pal_tls_set(key, ex);
}

/** 快速检查当前线程是否存在未处理异常（不改变引用计数） */
void* illvm_eh_peek(void) {
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key == ILLVM_TLS_UNINIT) return (void*)0;
    return illvm_pal_tls_get(key);
}

/** 捕获异常：清空异常槽并将 +1 ARC 所有权移交给 catch 块 */
void* illvm_eh_take(void) {
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key == ILLVM_TLS_UNINIT) return (void*)0;
    void* ex = illvm_pal_tls_get(key);
    illvm_pal_tls_set(key, (void*)0);
    return ex;
}

/** 进程顶层兜底：若存在未捕获异常，输出提示、释放异常对象并以退出码 1 终止 */
void illvm_eh_check_unhandled(void) {
    void* ex = illvm_eh_take();
    if (ex) {
        const char msg[] = "[ILLVM] Unhandled exception: ";
        illvm_pal_stream_write(ILLVM_STD_ERR, msg, (uint32_t)(sizeof(msg) - 1));
        IllvmString* ex_msg = *(IllvmString**)((uint8_t*)ex + sizeof(IllvmObjectHeader));
        if (ex_msg && ex_msg->length > 0) {
            int32_t utf8_len = 0;
            char* utf8 = illvm_string_alloc_utf8(ex_msg, &utf8_len);
            if (utf8) {
                if (utf8_len > 0) {
                    illvm_pal_stream_write(ILLVM_STD_ERR, utf8, (uint32_t)utf8_len);
                }
                illvm_pal_free(utf8);
            }
        }
        illvm_pal_stream_write(ILLVM_STD_ERR, "\r\n", 2);
        illvm_arc_release(ex);
        illvm_pal_exit(1);
    }
}
