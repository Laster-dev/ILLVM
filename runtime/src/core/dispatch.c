/*
 * 零 CRT 闭世界接口分发表二分查找辅助函数：
 * 取代大型接口分发桩内数百个 switch/call 分支，将大型接口桩体从 ~18 KB 压缩至 ~60 字节。
 */
#include "illvm/types.h"
#include "illvm/string.h"

void* illvm_iface_lookup(const int32_t* tids, void* const* fns, int32_t count, int32_t tid) {
    int32_t lo = 0;
    int32_t hi = count - 1;
    while (lo <= hi) {
        int32_t mid = lo + ((hi - lo) >> 1);
        int32_t cur = tids[mid];
        if (cur == tid) return fns[mid];
        if (cur < tid) lo = mid + 1;
        else hi = mid - 1;
    }
    return (void*)0;
}

/** 从紧凑 UTF-8 名称块 ("Name\0FullName\0") 按需构造 System.Type.Name UTF-16 字符串 */
void* illvm_type_get_name(const void* type_obj) {
    if (!type_obj) return illvm_string_from_utf8("", 0);
    const char* p = *(const char* const*)((const uint8_t*)type_obj + 32);
    if (!p) return illvm_string_from_utf8("", 0);
    int32_t len = 0;
    while (p[len] != '\0') len++;
    return illvm_string_from_utf8(p, len);
}

/** 从紧凑 UTF-8 名称块 ("Name\0FullName\0") 按需构造 System.Type.FullName UTF-16 字符串 */
void* illvm_type_get_fullname(const void* type_obj) {
    if (!type_obj) return illvm_string_from_utf8("", 0);
    const char* p = *(const char* const*)((const uint8_t*)type_obj + 32);
    if (!p) return illvm_string_from_utf8("", 0);
    while (*p != '\0') p++;
    p++;
    int32_t len = 0;
    while (p[len] != '\0') len++;
    return illvm_string_from_utf8(p, len);
}

/** 确定性非移动 ARC 对象身份哈希（O(1) 指针混合，替代返回 0 导致的字典退化） */
int32_t illvm_object_hash(const void* obj) {
    uint64_t x = (uint64_t)(uintptr_t)obj;
    if (x == 0) return 0;
    x ^= x >> 33;
    x *= 0xff51afd7ed558ccdULL;
    x ^= x >> 33;
    return (int32_t)x;
}
