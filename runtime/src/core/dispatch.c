/*
 * 零 CRT 闭世界接口分发表二分查找辅助函数：
 * 取代大型接口分发桩内数百个 switch/call 分支，将大型接口桩体从 ~18 KB 压缩至 ~60 字节。
 */
#include "illvm/types.h"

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
