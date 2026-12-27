/*
 * 零 CRT 闭世界接口分发表二分查找辅助函数：
 * 取代大型接口分发桩内数百个 switch/call 分支，将大型接口桩体从 ~18 KB 压缩至 ~60 字节。
 */
#include "illvm/types.h"
#include "illvm/string.h"
#include "illvm/arc.h"
#include "illvm/array.h"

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

typedef struct IllvmDelegate {
    IllvmObjectHeader header;
    void* target;
    void* fn_ptr;
    struct IllvmDelegate* next;
} IllvmDelegate;

static void illvm_delegate_destroy(void* obj) {
    IllvmDelegate* del = (IllvmDelegate*)obj;
    void* target = del->target;
    void* next = del->next;
    illvm_arc_release_2(target, next);
}

static const IllvmVTable illvm_vtable_delegate = { illvm_delegate_destroy, -20, 0 };

void* illvm_delegate_alloc(void* target, void* fn_ptr) {
    if (illvm_cwso_is_member(target)) {
        IllvmDelegate* del = (IllvmDelegate*)illvm_cwso_alloc((uint64_t)sizeof(IllvmDelegate), &illvm_vtable_delegate);
        if (!del) return (void*)0;
        del->fn_ptr = fn_ptr;
        del->next = (IllvmDelegate*)0;
        /* 调用方已持有 target 的一份 +1 所有权，作为群组内边转入 target 字段并合并群组 */
        illvm_cwso_store_edge(del, &del->target, target);
        return (void*)del;
    }
    IllvmDelegate* del = (IllvmDelegate*)illvm_arc_alloc((uint64_t)sizeof(IllvmDelegate), &illvm_vtable_delegate);
    del->target = target;
    del->fn_ptr = fn_ptr;
    del->next = (IllvmDelegate*)0;
    return (void*)del;
}

static IllvmDelegate* illvm_delegate_clone_chain(const IllvmDelegate* src, IllvmDelegate** out_tail) {
    IllvmDelegate* head = (IllvmDelegate*)0;
    IllvmDelegate* tail = (IllvmDelegate*)0;
    while (src) {
        IllvmDelegate* node = (IllvmDelegate*)illvm_arc_alloc((uint64_t)sizeof(IllvmDelegate), src->header.vtable);
        node->target = src->target;
        illvm_arc_retain(node->target);
        node->fn_ptr = src->fn_ptr;
        node->next = (IllvmDelegate*)0;
        if (!head) head = node;
        else tail->next = node;
        tail = node;
        src = src->next;
    }
    if (out_tail) *out_tail = tail;
    return head;
}

void* illvm_delegate_get_invocation_list(void* del_ptr) {
    const IllvmDelegate* del = (const IllvmDelegate*)del_ptr;
    int32_t count = 0;
    for (const IllvmDelegate* cur = del; cur != (const IllvmDelegate*)0; cur = cur->next)
        count++;
    IllvmArray* arr = illvm_array_alloc(count, (int32_t)sizeof(void*), 1);
    if (!arr || count == 0) return (void*)arr;
    void** slots = (void**)((uint8_t*)arr + sizeof(IllvmArray));
    if (count == 1) {
        illvm_arc_retain((void*)del);
        slots[0] = (void*)del;
        return (void*)arr;
    }
    int32_t idx = 0;
    for (const IllvmDelegate* cur = del; cur != (const IllvmDelegate*)0; cur = cur->next) {
        void* t = cur->target;
        illvm_arc_retain(t);
        slots[idx++] = illvm_delegate_alloc(t, cur->fn_ptr);
    }
    return (void*)arr;
}

void* illvm_delegate_get_target(void* d) {
    if (!d) return (void*)0;
    IllvmDelegate* del = (IllvmDelegate*)d;
    while (del->next) del = del->next;
    illvm_arc_retain(del->target);
    return del->target;
}

void* illvm_delegate_combine(void* a, void* b) {
    if (!a) { illvm_arc_retain(b); return b; }
    if (!b) { illvm_arc_retain(a); return a; }
    IllvmDelegate* tail = (IllvmDelegate*)0;
    IllvmDelegate* head = illvm_delegate_clone_chain((const IllvmDelegate*)a, &tail);
    IllvmDelegate* b_clone = illvm_delegate_clone_chain((const IllvmDelegate*)b, (IllvmDelegate**)0);
    if (tail) tail->next = b_clone;
    else head = b_clone;
    return (void*)head;
}

int32_t illvm_delegate_equals(void* a, void* b) {
    if (a == b) return 1;
    if (!a || !b) return 0;
    const IllvmDelegate* da = (const IllvmDelegate*)a;
    const IllvmDelegate* db = (const IllvmDelegate*)b;
    if (!da->header.vtable || da->header.vtable->type_id != -20) return 0;
    if (!db->header.vtable || db->header.vtable->type_id != -20) return 0;
    while (da && db) {
        if (da->target != db->target || da->fn_ptr != db->fn_ptr) return 0;
        da = da->next;
        db = db->next;
    }
    return (da == (const IllvmDelegate*)0 && db == (const IllvmDelegate*)0) ? 1 : 0;
}

int32_t illvm_delegate_hash(void* d) {
    if (!d) return 0;
    const IllvmDelegate* cur = (const IllvmDelegate*)d;
    uint64_t h = 2166136261u;
    while (cur) {
        uint64_t p1 = (uint64_t)(uintptr_t)cur->fn_ptr;
        uint64_t p2 = (uint64_t)(uintptr_t)cur->target;
        h = (h ^ (p1 ^ (p1 >> 32))) * 16777619u;
        h = (h ^ (p2 ^ (p2 >> 32))) * 16777619u;
        cur = cur->next;
    }
    return (int32_t)(h ^ (h >> 32));
}

void* illvm_delegate_remove(void* source, void* value) {
    if (!source) return (void*)0;
    if (!value) { illvm_arc_retain(source); return source; }

    /* 统计 source 与 value 链表长度（标准 .NET：移除最后一次完整匹配的子链） */
    int32_t slen = 0, vlen = 0;
    for (const IllvmDelegate* p = (const IllvmDelegate*)source; p; p = p->next) slen++;
    for (const IllvmDelegate* p = (const IllvmDelegate*)value; p; p = p->next) vlen++;
    if (vlen == 0 || vlen > slen) { illvm_arc_retain(source); return source; }

    int32_t match_pos = -1;
    const IllvmDelegate* cur = (const IllvmDelegate*)source;
    for (int32_t i = 0; i <= slen - vlen; i++, cur = cur->next) {
        const IllvmDelegate* s = cur;
        const IllvmDelegate* v = (const IllvmDelegate*)value;
        int32_t ok = 1;
        while (v) {
            if (s->target != v->target || s->fn_ptr != v->fn_ptr) { ok = 0; break; }
            s = s->next;
            v = v->next;
        }
        if (ok) match_pos = i;
    }

    if (match_pos < 0) { illvm_arc_retain(source); return source; }
    if (slen == vlen) return (void*)0;

    IllvmDelegate* head = (IllvmDelegate*)0;
    IllvmDelegate* tail = (IllvmDelegate*)0;
    cur = (const IllvmDelegate*)source;
    for (int32_t i = 0; i < slen; i++, cur = cur->next) {
        if (i >= match_pos && i < match_pos + vlen) continue;
        IllvmDelegate* node = (IllvmDelegate*)illvm_arc_alloc((uint64_t)sizeof(IllvmDelegate), cur->header.vtable);
        node->target = cur->target;
        illvm_arc_retain(node->target);
        node->fn_ptr = cur->fn_ptr;
        node->next = (IllvmDelegate*)0;
        if (!head) head = node;
        else tail->next = node;
        tail = node;
    }
    return (void*)head;
}

/* ═══ 编译期零反射 Enum.TryParse 支持 ═══ */

typedef struct {
    const IllvmString* name;
    int64_t value;
} IllvmEnumEntry;

static int32_t illvm_u16_eq_ascii(const uint16_t* a, int32_t alen, const uint16_t* b, int32_t blen, int32_t ignore_case) {
    if (alen != blen) return 0;
    for (int32_t i = 0; i < alen; i++) {
        uint16_t ca = a[i];
        uint16_t cb = b[i];
        if (ignore_case) {
            if (ca >= 'A' && ca <= 'Z') ca = (uint16_t)(ca + 32);
            if (cb >= 'A' && cb <= 'Z') cb = (uint16_t)(cb + 32);
        }
        if (ca != cb) return 0;
    }
    return 1;
}

int32_t illvm_enum_try_parse_utf16(
    const uint16_t* chars, int32_t len, int32_t ignore_case,
    const IllvmEnumEntry* entries, int32_t entry_count,
    int64_t* out_val)
{
    if (out_val) *out_val = 0;
    if (!chars || len <= 0) return 0;

    int32_t start = 0, end = len;
    while (start < end && chars[start] <= 32) start++;
    while (end > start && chars[end - 1] <= 32) end--;
    if (start >= end) return 0;

    uint16_t first = chars[start];
    if (first == '-' || first == '+' || (first >= '0' && first <= '9')) {
        int32_t neg = (first == '-');
        int32_t i = (first == '-' || first == '+') ? start + 1 : start;
        if (i >= end) return 0;
        uint64_t acc = 0;
        for (; i < end; i++) {
            uint16_t c = chars[i];
            if (c < '0' || c > '9') return 0;
            acc = acc * 10u + (uint64_t)(c - '0');
        }
        if (out_val) *out_val = neg ? -(int64_t)acc : (int64_t)acc;
        return 1;
    }

    uint64_t combined = 0;
    int32_t pos = start;
    while (pos < end) {
        int32_t comma = pos;
        while (comma < end && chars[comma] != ',') comma++;
        int32_t ts = pos, te = comma;
        while (ts < te && chars[ts] <= 32) ts++;
        while (te > ts && chars[te - 1] <= 32) te--;
        if (ts >= te) return 0;

        int32_t matched = 0;
        for (int32_t k = 0; k < entry_count; k++) {
            const IllvmString* ename = entries[k].name;
            if (ename && illvm_u16_eq_ascii(chars + ts, te - ts, ename->data, ename->length, ignore_case)) {
                combined |= (uint64_t)entries[k].value;
                matched = 1;
                break;
            }
        }
        if (!matched) return 0;
        pos = comma + 1;
    }

    if (out_val) *out_val = (int64_t)combined;
    return 1;
}
