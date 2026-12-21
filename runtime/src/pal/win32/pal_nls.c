/*
 * Win32 平台抽象层 - Unicode NLS 大小写转换与区域性/序数比较（kernel32.dll，零 CRT）
 * 对应原版 .NET Windows NLS 实现：LCMapStringEx / CompareStringEx / CompareStringOrdinal。
 */
#include <stdint.h>
#include <stddef.h>

typedef uint32_t DWORD;
typedef int32_t  BOOL;

#define LCMAP_LOWERCASE         0x00000100u
#define LCMAP_UPPERCASE         0x00000200u
#define LCMAP_LINGUISTIC_CASING 0x01000000u

__declspec(dllimport) int32_t __stdcall LCMapStringEx(
    const uint16_t* lpLocaleName,
    DWORD dwMapFlags,
    const uint16_t* lpSrcStr,
    int32_t cchSrc,
    uint16_t* lpDestStr,
    int32_t cchDest,
    void* lpVersionInformation,
    void* lpReserved,
    intptr_t sortHandle);

__declspec(dllimport) int32_t __stdcall CompareStringEx(
    const uint16_t* lpLocaleName,
    DWORD dwCmpFlags,
    const uint16_t* lpString1,
    int32_t cchCount1,
    const uint16_t* lpString2,
    int32_t cchCount2,
    void* lpVersionInformation,
    void* lpReserved,
    intptr_t lParam);

__declspec(dllimport) int32_t __stdcall CompareStringOrdinal(
    const uint16_t* lpString1,
    int32_t cchCount1,
    const uint16_t* lpString2,
    int32_t cchCount2,
    BOOL bIgnoreCase);

int32_t illvm_pal_nls_change_case(
    const uint16_t* locale,
    int32_t to_upper,
    int32_t linguistic,
    const uint16_t* src,
    int32_t src_len,
    uint16_t* dst,
    int32_t dst_cap)
{
    if (!src || src_len <= 0) return 0;
    static const uint16_t empty_locale[1] = { 0 };
    const uint16_t* loc = locale ? locale : empty_locale;
    DWORD flags = to_upper ? LCMAP_UPPERCASE : LCMAP_LOWERCASE;
    if (linguistic && loc[0] != 0) flags |= LCMAP_LINGUISTIC_CASING;
    return LCMapStringEx(loc, flags, src, src_len, dst, dst_cap, (void*)0, (void*)0, 0);
}

uint16_t illvm_pal_nls_change_case_char(uint16_t ch, int32_t to_upper, const uint16_t* locale)
{
    static const uint16_t empty_locale[1] = { 0 };
    const uint16_t* loc = locale ? locale : empty_locale;
    DWORD flags = to_upper ? LCMAP_UPPERCASE : LCMAP_LOWERCASE;
    if (loc[0] != 0) flags |= LCMAP_LINGUISTIC_CASING;
    uint16_t out = ch;
    int32_t n = LCMapStringEx(loc, flags, &ch, 1, &out, 1, (void*)0, (void*)0, 0);
    return (n == 1) ? out : ch;
}

int32_t illvm_pal_nls_compare_string(
    const uint16_t* locale,
    uint32_t cmp_flags,
    const uint16_t* s1,
    int32_t len1,
    const uint16_t* s2,
    int32_t len2)
{
    static const uint16_t empty_locale[1] = { 0 };
    const uint16_t* loc = locale ? locale : empty_locale;
    const uint16_t* p1 = s1 ? s1 : empty_locale;
    const uint16_t* p2 = s2 ? s2 : empty_locale;
    int32_t r = CompareStringEx(loc, cmp_flags, p1, len1, p2, len2, (void*)0, (void*)0, 0);
    if (r == 0) {
        /* 区域性名无效时回退 Invariant */
        r = CompareStringEx(empty_locale, cmp_flags, p1, len1, p2, len2, (void*)0, (void*)0, 0);
    }
    return r - 2;
}

int32_t illvm_pal_nls_compare_ordinal(
    const uint16_t* s1,
    int32_t len1,
    const uint16_t* s2,
    int32_t len2,
    int32_t ignore_case)
{
    static const uint16_t empty_w[1] = { 0 };
    const uint16_t* p1 = s1 ? s1 : empty_w;
    const uint16_t* p2 = s2 ? s2 : empty_w;
    int32_t r = CompareStringOrdinal(p1, len1, p2, len2, ignore_case ? 1 : 0);
    return r - 2;
}
