/*
 * Win32 平台抽象层 - 全球区域文化（NLS）与系统时区表枚举（零 CRT，按需动态加载 advapi32.dll）
 */
#include "illvm/pal.h"
#include "illvm/string.h"

typedef void*    HANDLE;
typedef void*    HMODULE;
typedef void*    HKEY;
typedef uint32_t DWORD;
typedef int32_t  BOOL;
typedef int32_t  LSTATUS;
typedef uint16_t WCHAR;

#define HKEY_LOCAL_MACHINE_VAL ((HKEY)(uintptr_t)0x80000002u)
#define KEY_READ_VAL           0x20019u
#define RRF_RT_REG_SZ_VAL      0x00000002u
#define RRF_RT_REG_BINARY_VAL  0x00000008u

#define LOCALE_NEUTRAL         0x00000001u
#define LOCALE_SPECIFICDATA    0x00000002u
#define LOCALE_ALL             0x00000000u

typedef BOOL (__stdcall *LOCALE_ENUMPROCEX)(const WCHAR* lpLocaleString, DWORD dwFlags, intptr_t lParam);

__declspec(dllimport) BOOL    __stdcall EnumSystemLocalesEx(LOCALE_ENUMPROCEX lpLocaleEnumProcEx, DWORD dwFlags, intptr_t lParam, void* lpReserved);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

typedef struct LocaleBufState {
    uint16_t* buf;
    int32_t   len;
    int32_t   cap;
} LocaleBufState;

static void glob_append_w(LocaleBufState* st, const uint16_t* s) {
    if (!s) return;
    while (*s && st->len < st->cap - 1) st->buf[st->len++] = *s++;
}

static void glob_append_char(LocaleBufState* st, uint16_t c) {
    if (st->len < st->cap - 1) st->buf[st->len++] = c;
}

static void glob_append_i32(LocaleBufState* st, int32_t v) {
    if (v < 0) { glob_append_char(st, (uint16_t)'-'); v = -v; }
    uint16_t tmp[12];
    int32_t n = 0;
    if (v == 0) tmp[n++] = (uint16_t)'0';
    else while (v > 0 && n < 11) { tmp[n++] = (uint16_t)('0' + (v % 10)); v /= 10; }
    while (n > 0) glob_append_char(st, tmp[--n]);
}

static BOOL __stdcall enum_locales_cb(const WCHAR* name, DWORD flags, intptr_t lParam) {
    (void)flags;
    LocaleBufState* st = (LocaleBufState*)lParam;
    if (!name || name[0] == 0) return 1;
    if (st->len > 0) glob_append_char(st, (uint16_t)'\n');
    glob_append_w(st, name);
    return st->len < st->cap - 16 ? 1 : 0;
}

IllvmString* illvm_nls_enum_locales(int32_t flags) {
    const int32_t cap = 32768;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc((size_t)cap * sizeof(uint16_t));
    if (!buf) return illvm_string_alloc(0);

    LocaleBufState st;
    st.buf = buf;
    st.len = 0;
    st.cap = cap;

    DWORD winFlags = LOCALE_ALL;
    if (flags == 1) winFlags = LOCALE_NEUTRAL;
    else if (flags == 2) winFlags = LOCALE_SPECIFICDATA;

    EnumSystemLocalesEx(enum_locales_cb, winFlags, (intptr_t)&st, (void*)0);
    IllvmString* res = illvm_string_from_utf16(buf, st.len);
    illvm_pal_free(buf);
    return res;
}

/* ==== 注册表动态枚举 Windows 完整系统时区表 ==== */
typedef LSTATUS (__stdcall *PFN_RegOpenKeyExW)(HKEY hKey, const WCHAR* lpSubKey, DWORD ulOptions, DWORD samDesired, HKEY* phkResult);
typedef LSTATUS (__stdcall *PFN_RegCloseKey)(HKEY hKey);
typedef LSTATUS (__stdcall *PFN_RegEnumKeyExW)(HKEY hKey, DWORD dwIndex, WCHAR* lpName, DWORD* lpcchName, DWORD* lpReserved, WCHAR* lpClass, DWORD* lpcchClass, void* lpftLastWriteTime);
typedef LSTATUS (__stdcall *PFN_RegGetValueW)(HKEY hkey, const WCHAR* lpSubKey, const WCHAR* lpValue, DWORD dwFlags, DWORD* pdwType, void* pvData, DWORD* pcbData);

typedef struct TzRegTzi {
    int32_t Bias;
    int32_t StandardBias;
    int32_t DaylightBias;
    uint8_t StandardDate[16];
    uint8_t DaylightDate[16];
} TzRegTzi;

static volatile int32_t  g_tz_state = 0;
static PFN_RegOpenKeyExW g_reg_open = (PFN_RegOpenKeyExW)0;
static PFN_RegCloseKey   g_reg_close = (PFN_RegCloseKey)0;
static PFN_RegEnumKeyExW g_reg_enum = (PFN_RegEnumKeyExW)0;
static PFN_RegGetValueW  g_reg_getval = (PFN_RegGetValueW)0;

static int32_t ensure_advapi(void) {
    if (__atomic_load_n(&g_tz_state, __ATOMIC_ACQUIRE) == 2) {
        return g_reg_open != (PFN_RegOpenKeyExW)0;
    }
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_tz_state, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        HMODULE mod = LoadLibraryA("advapi32.dll");
        if (mod) {
            g_reg_open = (PFN_RegOpenKeyExW)GetProcAddress(mod, "RegOpenKeyExW");
            g_reg_close = (PFN_RegCloseKey)GetProcAddress(mod, "RegCloseKey");
            g_reg_enum = (PFN_RegEnumKeyExW)GetProcAddress(mod, "RegEnumKeyExW");
            g_reg_getval = (PFN_RegGetValueW)GetProcAddress(mod, "RegGetValueW");
        }
        __atomic_store_n(&g_tz_state, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_tz_state, __ATOMIC_ACQUIRE) != 2) { }
    }
    return g_reg_open != (PFN_RegOpenKeyExW)0;
}

/*
 * 返回行分隔的 Windows 系统时区表：
 *   "<Id>\t<OffsetMinutes>\t<DisplayName>\t<StandardName>\n..."
 */
IllvmString* illvm_tz_enum_system_timezones(void) {
    if (!ensure_advapi() || !g_reg_open || !g_reg_close || !g_reg_enum || !g_reg_getval)
        return illvm_string_alloc(0);

    static const WCHAR kTzRoot[] = {
        'S','O','F','T','W','A','R','E','\\','M','i','c','r','o','s','o','f','t','\\',
        'W','i','n','d','o','w','s',' ','N','T','\\','C','u','r','r','e','n','t','V','e','r','s','i','o','n','\\',
        'T','i','m','e',' ','Z','o','n','e','s', 0
    };
    static const WCHAR kDisplay[] = { 'D','i','s','p','l','a','y', 0 };
    static const WCHAR kStd[]     = { 'S','t','d', 0 };
    static const WCHAR kTzi[]     = { 'T','Z','I', 0 };

    HKEY hRoot = (HKEY)0;
    if (g_reg_open(HKEY_LOCAL_MACHINE_VAL, kTzRoot, 0, KEY_READ_VAL, &hRoot) != 0 || !hRoot)
        return illvm_string_alloc(0);

    const int32_t cap = 65536;
    uint16_t* buf = (uint16_t*)illvm_pal_alloc((size_t)cap * sizeof(uint16_t));
    if (!buf) { g_reg_close(hRoot); return illvm_string_alloc(0); }

    LocaleBufState st;
    st.buf = buf;
    st.len = 0;
    st.cap = cap;

    for (DWORD idx = 0; idx < 512; idx++) {
        WCHAR idBuf[128];
        DWORD idLen = 127;
        if (g_reg_enum(hRoot, idx, idBuf, &idLen, (DWORD*)0, (WCHAR*)0, (DWORD*)0, (void*)0) != 0)
            break;
        idBuf[idLen] = 0;

        TzRegTzi tzi;
        volatile uint8_t* zp = (volatile uint8_t*)&tzi;
        for (size_t k = 0; k < sizeof(tzi); k++) zp[k] = 0u;
        DWORD tziSz = (DWORD)sizeof(tzi);
        int32_t offsetMin = 0;
        if (g_reg_getval(hRoot, idBuf, kTzi, RRF_RT_REG_BINARY_VAL, (DWORD*)0, &tzi, &tziSz) == 0) {
            offsetMin = -(tzi.Bias + tzi.StandardBias);
        }

        WCHAR dispBuf[256];
        DWORD dispSz = (DWORD)sizeof(dispBuf);
        dispBuf[0] = 0;
        g_reg_getval(hRoot, idBuf, kDisplay, RRF_RT_REG_SZ_VAL, (DWORD*)0, dispBuf, &dispSz);

        WCHAR stdBuf[128];
        DWORD stdSz = (DWORD)sizeof(stdBuf);
        stdBuf[0] = 0;
        g_reg_getval(hRoot, idBuf, kStd, RRF_RT_REG_SZ_VAL, (DWORD*)0, stdBuf, &stdSz);

        if (st.len > 0) glob_append_char(&st, (uint16_t)'\n');
        glob_append_w(&st, idBuf);
        glob_append_char(&st, (uint16_t)'\t');
        glob_append_i32(&st, offsetMin);
        glob_append_char(&st, (uint16_t)'\t');
        glob_append_w(&st, dispBuf[0] ? dispBuf : idBuf);
        glob_append_char(&st, (uint16_t)'\t');
        glob_append_w(&st, stdBuf[0] ? stdBuf : idBuf);
        if (st.len >= st.cap - 512) break;
    }

    g_reg_close(hRoot);
    IllvmString* res = illvm_string_from_utf16(buf, st.len);
    illvm_pal_free(buf);
    return res;
}
