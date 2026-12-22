/*
 * 平台无关的零 CRT 异常传播槽实现（底层使用 PAL TLS，全程线程安全 + ARC 托管）。
 */
#include "illvm/exception.h"
#include "illvm/arc.h"
#include "illvm/pal.h"
#include "illvm/string.h"
#include "illvm/io.h"

#define ILLVM_TLS_UNINIT 0xFFFFFFFFu

static uint32_t g_eh_tls_key = ILLVM_TLS_UNINIT;
/** 全局在途异常计数（导出供编译器热路径 1 周期无寄存器破坏内联检查） */
int32_t illvm_eh_active = 0;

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
    if (!prev && ex) {
        __atomic_fetch_add(&illvm_eh_active, 1, __ATOMIC_RELEASE);
    } else if (prev && !ex) {
        __atomic_fetch_sub(&illvm_eh_active, 1, __ATOMIC_RELEASE);
    }
    illvm_pal_tls_set(key, ex);
}

/** 快速检查当前线程是否存在未处理异常（无在途异常时 1 周期零系统调用返回 NULL） */
ILLVM_PRESERVE_MOST void* illvm_eh_peek(void) {
    if (__builtin_expect(__atomic_load_n(&illvm_eh_active, __ATOMIC_ACQUIRE) == 0, 1))
        return (void*)0;
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key == ILLVM_TLS_UNINIT) return (void*)0;
    return illvm_pal_tls_get(key);
}

/** 极简布尔版异常轮询（返回 0/1，在调用点生成 2 字节 test al, al 而非 3 字节 test rax, rax） */
ILLVM_PRESERVE_MOST uint8_t illvm_eh_has(void) {
    if (__builtin_expect(__atomic_load_n(&illvm_eh_active, __ATOMIC_ACQUIRE) == 0, 1))
        return 0;
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key == ILLVM_TLS_UNINIT) return 0;
    return illvm_pal_tls_get(key) != (void*)0 ? 1 : 0;
}

/** 捕获异常：清空异常槽并将 +1 ARC 所有权移交给 catch 块 */
void* illvm_eh_take(void) {
    if (__builtin_expect(__atomic_load_n(&illvm_eh_active, __ATOMIC_ACQUIRE) == 0, 1))
        return (void*)0;
    uint32_t key = __atomic_load_n(&g_eh_tls_key, __ATOMIC_ACQUIRE);
    if (key == ILLVM_TLS_UNINIT) return (void*)0;
    void* ex = illvm_pal_tls_get(key);
    if (ex) {
        illvm_pal_tls_set(key, (void*)0);
        __atomic_fetch_sub(&illvm_eh_active, 1, __ATOMIC_RELEASE);
    }
    return ex;
}

/** 进程顶层兜底：若存在未捕获异常，输出提示、释放异常对象并以退出码 1 终止 */
void illvm_eh_report_unhandled(void* ex) {
    if (ex) {
        const char msg[] = "[ILLVM] Unhandled exception: ";
        illvm_pal_stream_write(ILLVM_STD_ERR, msg, (uint32_t)(sizeof(msg) - 1));
        IllvmString* ex_msg = *(IllvmString**)((uint8_t*)ex + sizeof(IllvmObjectHeader));
        if (ex_msg && ex_msg->length > 0) {
            illvm_console_write_stream((int32_t)ILLVM_STD_ERR, ex_msg);
        } else {
            IllvmObjectHeader* hdr = (IllvmObjectHeader*)ex;
            int32_t tid = hdr->vtable ? hdr->vtable->type_id : 0;
            char tid_buf[48];
            int p = 0;
            tid_buf[p++] = '('; tid_buf[p++] = 't'; tid_buf[p++] = 'i'; tid_buf[p++] = 'd'; tid_buf[p++] = '=';
            if (tid < 0) { tid_buf[p++] = '-'; tid = -tid; }
            char digits[12]; int dn = 0;
            do { digits[dn++] = (char)('0' + (tid % 10)); tid /= 10; } while (tid > 0);
            while (dn > 0) tid_buf[p++] = digits[--dn];
            tid_buf[p++] = ' '; tid_buf[p++] = 'm'; tid_buf[p++] = '=';
            tid_buf[p++] = ex_msg ? '1' : '0';
            tid_buf[p++] = ')';
            illvm_pal_stream_write(ILLVM_STD_ERR, tid_buf, (uint32_t)p);
            IllvmString* ex_param = *(IllvmString**)((uint8_t*)ex + sizeof(IllvmObjectHeader) + 16);
            if (ex_param && ex_param->length > 0 && ex_param->length < 256) {
                illvm_pal_stream_write(ILLVM_STD_ERR, " param=", 7);
                illvm_console_write_stream((int32_t)ILLVM_STD_ERR, ex_param);
            }
        }
        illvm_pal_stream_write(ILLVM_STD_ERR, "\r\n", 2);
        illvm_arc_release(ex);
        illvm_pal_exit(1);
    }
}

void illvm_eh_check_unhandled(void) {
    void* ex = illvm_eh_take();
    if (ex) illvm_eh_report_unhandled(ex);
}
