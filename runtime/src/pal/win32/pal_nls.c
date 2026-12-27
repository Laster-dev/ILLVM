/*
 * Win32 平台抽象层 - Unicode NLS 大小写转换与区域性/序数比较（kernel32.dll，零 CRT）
 * 对应原版 .NET Windows NLS 实现：LCMapStringEx / CompareStringEx / CompareStringOrdinal。
 */
#include "illvm/pal.h"

typedef void*    HMODULE;
typedef uint32_t DWORD;
typedef int32_t  BOOL;

#define LCMAP_LOWERCASE              0x00000100u
#define LCMAP_UPPERCASE              0x00000200u
#define LCMAP_LINGUISTIC_CASING      0x01000000u
#define ERROR_INSUFFICIENT_BUFFER    122u

__declspec(dllimport) HMODULE __stdcall GetModuleHandleA(const char* lpModuleName);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) DWORD   __stdcall GetLastError(void);
__declspec(dllimport) void    __stdcall SetLastError(DWORD dwErrCode);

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

typedef BOOL    (__stdcall *PFN_IsNormalizedString)(int32_t NormForm, const uint16_t* lpString, int32_t cwLength);
typedef int32_t (__stdcall *PFN_NormalizeString)(int32_t NormForm, const uint16_t* lpSrcString, int32_t cwSrcLength, uint16_t* lpDstString, int32_t cwDstLength);

static PFN_IsNormalizedString g_pfn_is_normalized = (PFN_IsNormalizedString)0;
static PFN_NormalizeString    g_pfn_normalize     = (PFN_NormalizeString)0;
static int32_t                g_norm_loaded       = 0;

static void ensure_norm_apis(void) {
    if (__atomic_load_n(&g_norm_loaded, __ATOMIC_ACQUIRE)) return;

    PFN_IsNormalizedString pIsNorm = (PFN_IsNormalizedString)0;
    PFN_NormalizeString    pNorm   = (PFN_NormalizeString)0;

    HMODULE k32 = GetModuleHandleA("kernel32.dll");
    if (k32) {
        pIsNorm = (PFN_IsNormalizedString)GetProcAddress(k32, "IsNormalizedString");
        pNorm   = (PFN_NormalizeString)GetProcAddress(k32, "NormalizeString");
    }
    if (!pIsNorm || !pNorm) {
        HMODULE normMod = LoadLibraryA("normaliz.dll");
        if (normMod) {
            if (!pIsNorm) pIsNorm = (PFN_IsNormalizedString)GetProcAddress(normMod, "IsNormalizedString");
            if (!pNorm)   pNorm   = (PFN_NormalizeString)GetProcAddress(normMod, "NormalizeString");
        }
    }

    __atomic_store_n(&g_pfn_is_normalized, pIsNorm, __ATOMIC_RELAXED);
    __atomic_store_n(&g_pfn_normalize, pNorm, __ATOMIC_RELAXED);
    __atomic_store_n(&g_norm_loaded, 1, __ATOMIC_RELEASE);
}

static int32_t is_valid_norm_form(int32_t form) {
    return (form == 1 || form == 2 || form == 5 || form == 6) ? 1 : 0;
}

/*
 * 返回值：
 *   1 : 已规范化
 *   0 : 有效 Unicode 但未规范化
 *  -1 : 非法规范化形式、非法 Unicode 码位（如孤立代理项）或 API 不可用
 */
int32_t illvm_pal_is_normalized_string(const uint16_t* src, int32_t src_len, int32_t form) {
    if (!is_valid_norm_form(form) || src_len < 0) return -1;
    if (src_len == 0) return 1;
    if (!src) return -1;

    ensure_norm_apis();
    PFN_IsNormalizedString fn = __atomic_load_n(&g_pfn_is_normalized, __ATOMIC_RELAXED);
    if (!fn) return -1;

    SetLastError(0);
    BOOL ok = fn(form, src, src_len);
    if (ok) return 1;
    DWORD err = GetLastError();
    return (err == 0) ? 0 : -1;
}

/*
 * 返回值：
 *  >= 0 : 成功；当 dst == NULL || dst_len == 0 时为估计长度，否则为实际写入字符数
 *   -1  : ERROR_INSUFFICIENT_BUFFER（目标缓冲区不足）
 *   -2  : 非法参数、非法 Unicode 码位（ERROR_NO_UNICODE_TRANSLATION）或 API 不可用
 */
int32_t illvm_pal_normalize_string(
    int32_t form,
    const uint16_t* src,
    int32_t src_len,
    uint16_t* dst,
    int32_t dst_len)
{
    if (!is_valid_norm_form(form) || src_len < 0 || dst_len < 0) return -2;
    if (src_len == 0) return 0;
    if (!src) return -2;

    ensure_norm_apis();
    PFN_NormalizeString fn = __atomic_load_n(&g_pfn_normalize, __ATOMIC_RELAXED);
    if (!fn) return -2;

    SetLastError(0);
    int32_t r = fn(form, src, src_len, dst, dst_len);
    if (r > 0) return r;

    DWORD err = GetLastError();
    if (err == ERROR_INSUFFICIENT_BUFFER) return -1;
    if (r == 0 && err == 0) return 0;
    return -2;
}
