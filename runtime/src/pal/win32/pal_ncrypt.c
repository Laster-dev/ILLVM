/*
 * Win32 平台抽象层 - CNG NCrypt (ncrypt.dll) 与 Legacy CryptoAPI CSP (advapi32.dll)
 * 按需动态加载，绝对零 CRT、零额外链接库。
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"
#include "illvm/string.h"

typedef uint32_t  DWORD;
typedef int32_t   BOOL;
typedef int32_t   SECURITY_STATUS;
typedef uint8_t   BYTE;
typedef uint16_t  WCHAR;
typedef void*     HMODULE;
typedef uintptr_t NCRYPT_HANDLE;
typedef uintptr_t NCRYPT_PROV_HANDLE;
typedef uintptr_t NCRYPT_KEY_HANDLE;
typedef uintptr_t NCRYPT_SECRET_HANDLE;
typedef uintptr_t HCRYPTPROV;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

/* ncrypt.dll 函数指针 */
typedef SECURITY_STATUS (__stdcall *PFN_NCryptOpenStorageProvider)(
    NCRYPT_PROV_HANDLE* phProvider, const WCHAR* pszProviderName, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptOpenKey)(
    NCRYPT_PROV_HANDLE hProvider, NCRYPT_KEY_HANDLE* phKey, const WCHAR* pszKeyName, DWORD dwLegacyKeySpec, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptCreatePersistedKey)(
    NCRYPT_PROV_HANDLE hProvider, NCRYPT_KEY_HANDLE* phKey, const WCHAR* pszAlgId, const WCHAR* pszKeyName, DWORD dwLegacyKeySpec, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptFinalizeKey)(
    NCRYPT_KEY_HANDLE hKey, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptFreeObject)(
    NCRYPT_HANDLE hObject);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptGetProperty)(
    NCRYPT_HANDLE hObject, const WCHAR* pszProperty, BYTE* pbOutput, DWORD cbOutput, DWORD* pcbResult, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptExportKey)(
    NCRYPT_KEY_HANDLE hKey, NCRYPT_KEY_HANDLE hExportKey, const WCHAR* pszBlobType, void* pParameterList, BYTE* pbOutput, DWORD cbOutput, DWORD* pcbResult, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptSecretAgreement)(
    NCRYPT_KEY_HANDLE hPrivKey, NCRYPT_KEY_HANDLE hPubKey, NCRYPT_SECRET_HANDLE* phAgreedSecret, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptDeleteKey)(
    NCRYPT_KEY_HANDLE hKey, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptEncrypt)(
    NCRYPT_KEY_HANDLE hKey, BYTE* pbInput, DWORD cbInput, void* pPaddingInfo, BYTE* pbOutput, DWORD cbOutput, DWORD* pcbResult, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptDecrypt)(
    NCRYPT_KEY_HANDLE hKey, BYTE* pbInput, DWORD cbInput, void* pPaddingInfo, BYTE* pbOutput, DWORD cbOutput, DWORD* pcbResult, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptSignHash)(
    NCRYPT_KEY_HANDLE hKey, void* pPaddingInfo, BYTE* pbHashValue, DWORD cbHashValue, BYTE* pbSignature, DWORD cbSignature, DWORD* pcbResult, DWORD dwFlags);
typedef SECURITY_STATUS (__stdcall *PFN_NCryptVerifySignature)(
    NCRYPT_KEY_HANDLE hKey, void* pPaddingInfo, BYTE* pbHashValue, DWORD cbHashValue, BYTE* pbSignature, DWORD cbSignature, DWORD dwFlags);

/* advapi32.dll CryptoAPI 函数指针 */
typedef BOOL (__stdcall *PFN_CryptAcquireContextW)(
    HCRYPTPROV* phProv, const WCHAR* szContainer, const WCHAR* szProvider, DWORD dwProvType, DWORD dwFlags);
typedef BOOL (__stdcall *PFN_CryptReleaseContext)(
    HCRYPTPROV hProv, DWORD dwFlags);

static PFN_NCryptOpenStorageProvider g_pNCryptOpenStorageProvider = 0;
static PFN_NCryptOpenKey             g_pNCryptOpenKey = 0;
static PFN_NCryptCreatePersistedKey  g_pNCryptCreatePersistedKey = 0;
static PFN_NCryptFinalizeKey         g_pNCryptFinalizeKey = 0;
static PFN_NCryptFreeObject          g_pNCryptFreeObject = 0;
static PFN_NCryptGetProperty         g_pNCryptGetProperty = 0;
static PFN_NCryptExportKey           g_pNCryptExportKey = 0;
static PFN_NCryptSecretAgreement     g_pNCryptSecretAgreement = 0;
static PFN_NCryptDeleteKey           g_pNCryptDeleteKey = 0;
static PFN_NCryptEncrypt             g_pNCryptEncrypt = 0;
static PFN_NCryptDecrypt             g_pNCryptDecrypt = 0;
static PFN_NCryptSignHash            g_pNCryptSignHash = 0;
static PFN_NCryptVerifySignature     g_pNCryptVerifySignature = 0;
static volatile int32_t              g_ncrypt_init_done = 0;

static PFN_CryptAcquireContextW      g_pCryptAcquireContextW = 0;
static PFN_CryptReleaseContext       g_pCryptReleaseContext = 0;
static volatile int32_t              g_csp_init_done = 0;

static int32_t ncrypt_ensure_init(void) {
    if (__atomic_load_n(&g_ncrypt_init_done, __ATOMIC_ACQUIRE) != 0)
        return g_pNCryptOpenStorageProvider != 0 ? 1 : 0;

    HMODULE mod = LoadLibraryA("ncrypt.dll");
    if (!mod) return 0;

    g_pNCryptOpenStorageProvider = (PFN_NCryptOpenStorageProvider)GetProcAddress(mod, "NCryptOpenStorageProvider");
    g_pNCryptOpenKey = (PFN_NCryptOpenKey)GetProcAddress(mod, "NCryptOpenKey");
    g_pNCryptCreatePersistedKey = (PFN_NCryptCreatePersistedKey)GetProcAddress(mod, "NCryptCreatePersistedKey");
    g_pNCryptFinalizeKey = (PFN_NCryptFinalizeKey)GetProcAddress(mod, "NCryptFinalizeKey");
    g_pNCryptFreeObject = (PFN_NCryptFreeObject)GetProcAddress(mod, "NCryptFreeObject");
    g_pNCryptGetProperty = (PFN_NCryptGetProperty)GetProcAddress(mod, "NCryptGetProperty");
    g_pNCryptExportKey = (PFN_NCryptExportKey)GetProcAddress(mod, "NCryptExportKey");
    g_pNCryptSecretAgreement = (PFN_NCryptSecretAgreement)GetProcAddress(mod, "NCryptSecretAgreement");
    g_pNCryptDeleteKey = (PFN_NCryptDeleteKey)GetProcAddress(mod, "NCryptDeleteKey");
    g_pNCryptEncrypt = (PFN_NCryptEncrypt)GetProcAddress(mod, "NCryptEncrypt");
    g_pNCryptDecrypt = (PFN_NCryptDecrypt)GetProcAddress(mod, "NCryptDecrypt");
    g_pNCryptSignHash = (PFN_NCryptSignHash)GetProcAddress(mod, "NCryptSignHash");
    g_pNCryptVerifySignature = (PFN_NCryptVerifySignature)GetProcAddress(mod, "NCryptVerifySignature");

    __atomic_store_n(&g_ncrypt_init_done, 1, __ATOMIC_RELEASE);
    return g_pNCryptOpenStorageProvider != 0 ? 1 : 0;
}

static int32_t csp_ensure_init(void) {
    if (__atomic_load_n(&g_csp_init_done, __ATOMIC_ACQUIRE) != 0)
        return g_pCryptAcquireContextW != 0 ? 1 : 0;

    HMODULE mod = LoadLibraryA("advapi32.dll");
    if (!mod) return 0;

    g_pCryptAcquireContextW = (PFN_CryptAcquireContextW)GetProcAddress(mod, "CryptAcquireContextW");
    g_pCryptReleaseContext = (PFN_CryptReleaseContext)GetProcAddress(mod, "CryptReleaseContext");

    __atomic_store_n(&g_csp_init_done, 1, __ATOMIC_RELEASE);
    return g_pCryptAcquireContextW != 0 ? 1 : 0;
}

static WCHAR* alloc_wstr_from_illvm(void* strObj) {
    if (!strObj) return 0;
    IllvmString* s = (IllvmString*)strObj;
    int32_t len = s->length;
    WCHAR* w = (WCHAR*)illvm_pal_alloc((size_t)(len + 1) * sizeof(WCHAR));
    if (!w) return 0;
    for (int32_t i = 0; i < len; i++) w[i] = s->data[i];
    w[len] = 0;
    return w;
}

int64_t illvm_ncrypt_open_provider(void* providerNameObj) {
    if (!ncrypt_ensure_init() || !g_pNCryptOpenStorageProvider) return 0;
    WCHAR* wprov = alloc_wstr_from_illvm(providerNameObj);
    NCRYPT_PROV_HANDLE hProv = 0;
    SECURITY_STATUS st = g_pNCryptOpenStorageProvider(&hProv, wprov, 0u);
    if (wprov) illvm_pal_free(wprov);
    return (st == 0) ? (int64_t)hProv : 0;
}

int64_t illvm_ncrypt_open_key(int64_t hProv, void* keyNameObj, int32_t openFlags) {
    if (hProv == 0 || !keyNameObj || !ncrypt_ensure_init() || !g_pNCryptOpenKey) return 0;
    WCHAR* wname = alloc_wstr_from_illvm(keyNameObj);
    if (!wname) return 0;
    NCRYPT_KEY_HANDLE hKey = 0;
    SECURITY_STATUS st = g_pNCryptOpenKey((NCRYPT_PROV_HANDLE)(uintptr_t)hProv, &hKey, wname, 0u, (DWORD)openFlags);
    illvm_pal_free(wname);
    return (st == 0) ? (int64_t)hKey : 0;
}

int64_t illvm_ncrypt_create_key(int64_t hProv, void* algNameObj, void* keyNameObj, int32_t flags) {
    if (hProv == 0 || !algNameObj || !ncrypt_ensure_init() || !g_pNCryptCreatePersistedKey) return 0;
    WCHAR* walg = alloc_wstr_from_illvm(algNameObj);
    WCHAR* wname = alloc_wstr_from_illvm(keyNameObj);
    if (!walg) { if (wname) illvm_pal_free(wname); return 0; }
    NCRYPT_KEY_HANDLE hKey = 0;
    SECURITY_STATUS st = g_pNCryptCreatePersistedKey((NCRYPT_PROV_HANDLE)(uintptr_t)hProv, &hKey, walg, wname, 0u, (DWORD)flags);
    illvm_pal_free(walg);
    if (wname) illvm_pal_free(wname);
    return (st == 0) ? (int64_t)hKey : 0;
}

int32_t illvm_ncrypt_finalize_key(int64_t hKey) {
    if (hKey == 0 || !ncrypt_ensure_init() || !g_pNCryptFinalizeKey) return 0;
    return g_pNCryptFinalizeKey((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0u) == 0 ? 1 : 0;
}

void illvm_ncrypt_free_object(int64_t hObject) {
    if (hObject == 0 || !g_pNCryptFreeObject) return;
    g_pNCryptFreeObject((NCRYPT_HANDLE)(uintptr_t)hObject);
}

void* illvm_ncrypt_get_string_prop(int64_t hObj, void* propNameObj) {
    if (hObj == 0 || !propNameObj || !ncrypt_ensure_init() || !g_pNCryptGetProperty) return illvm_string_alloc(0);
    WCHAR* wprop = alloc_wstr_from_illvm(propNameObj);
    if (!wprop) return illvm_string_alloc(0);
    DWORD cb = 0;
    SECURITY_STATUS st = g_pNCryptGetProperty((NCRYPT_HANDLE)(uintptr_t)hObj, wprop, 0, 0u, &cb, 0u);
    if (st != 0 || cb < sizeof(WCHAR)) {
        illvm_pal_free(wprop);
        return illvm_string_alloc(0);
    }
    BYTE* buf = (BYTE*)illvm_pal_alloc((size_t)cb);
    if (!buf) { illvm_pal_free(wprop); return illvm_string_alloc(0); }
    st = g_pNCryptGetProperty((NCRYPT_HANDLE)(uintptr_t)hObj, wprop, buf, cb, &cb, 0u);
    illvm_pal_free(wprop);
    if (st != 0) { illvm_pal_free(buf); return illvm_string_alloc(0); }
    int32_t wlen = (int32_t)(cb / sizeof(WCHAR));
    WCHAR* wbuf = (WCHAR*)buf;
    while (wlen > 0 && wbuf[wlen - 1] == 0) wlen--;
    IllvmString* res = illvm_string_from_utf16(wbuf, wlen);
    illvm_pal_free(buf);
    return (void*)res;
}

void* illvm_ncrypt_export_key(int64_t hKey, void* blobTypeObj) {
    if (hKey == 0 || !blobTypeObj || !ncrypt_ensure_init() || !g_pNCryptExportKey) return illvm_array_alloc(0, 1, 0);
    WCHAR* wblob = alloc_wstr_from_illvm(blobTypeObj);
    if (!wblob) return illvm_array_alloc(0, 1, 0);
    DWORD cb = 0;
    SECURITY_STATUS st = g_pNCryptExportKey((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0, wblob, 0, 0, 0u, &cb, 0u);
    if (st != 0 || cb == 0u) {
        illvm_pal_free(wblob);
        return illvm_array_alloc(0, 1, 0);
    }
    IllvmArray* arr = illvm_array_alloc((int32_t)cb, 1, 0);
    if (!arr) { illvm_pal_free(wblob); return 0; }
    st = g_pNCryptExportKey((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0, wblob, 0, (BYTE*)(arr + 1), cb, &cb, 0u);
    illvm_pal_free(wblob);
    return (st == 0) ? (void*)arr : (void*)illvm_array_alloc(0, 1, 0);
}

int64_t illvm_ncrypt_secret_agreement(int64_t hPrivKey, int64_t hPubKey) {
    if (hPrivKey == 0 || hPubKey == 0 || !ncrypt_ensure_init() || !g_pNCryptSecretAgreement) return 0;
    NCRYPT_SECRET_HANDLE hSec = 0;
    SECURITY_STATUS st = g_pNCryptSecretAgreement(
        (NCRYPT_KEY_HANDLE)(uintptr_t)hPrivKey,
        (NCRYPT_KEY_HANDLE)(uintptr_t)hPubKey,
        &hSec,
        0u);
    return (st == 0) ? (int64_t)hSec : 0;
}

int64_t illvm_csp_acquire_context(void* containerObj, void* providerObj, int32_t provType, int32_t flags) {
    if (!csp_ensure_init() || !g_pCryptAcquireContextW) return 0;
    WCHAR* wcont = alloc_wstr_from_illvm(containerObj);
    WCHAR* wprov = alloc_wstr_from_illvm(providerObj);
    HCRYPTPROV hProv = 0;
    BOOL ok = g_pCryptAcquireContextW(&hProv, wcont, wprov, (DWORD)provType, (DWORD)flags);
    if (wcont) illvm_pal_free(wcont);
    if (wprov) illvm_pal_free(wprov);
    return ok ? (int64_t)hProv : 0;
}

void illvm_csp_release_context(int64_t hProv) {
    if (hProv == 0 || !g_pCryptReleaseContext) return;
    g_pCryptReleaseContext((HCRYPTPROV)(uintptr_t)hProv, 0u);
}

int32_t illvm_ncrypt_delete_key(int64_t hKey) {
    if (hKey == 0 || !ncrypt_ensure_init() || !g_pNCryptDeleteKey) return 0;
    return g_pNCryptDeleteKey((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0u) == 0 ? 1 : 0;
}

void* illvm_ncrypt_sign_hash(int64_t hKey, void* hashArr, int32_t flags) {
    if (hKey == 0 || !hashArr || !ncrypt_ensure_init() || !g_pNCryptSignHash) return illvm_array_alloc(0, 1, 0);
    IllvmArray* ha = (IllvmArray*)hashArr;
    DWORD cbSig = 0;
    SECURITY_STATUS st = g_pNCryptSignHash((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0, (BYTE*)(ha + 1), (DWORD)ha->length, 0, 0u, &cbSig, (DWORD)flags);
    if (st != 0 || cbSig == 0u) return illvm_array_alloc(0, 1, 0);
    IllvmArray* out = illvm_array_alloc((int32_t)cbSig, 1, 0);
    if (!out) return 0;
    st = g_pNCryptSignHash((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0, (BYTE*)(ha + 1), (DWORD)ha->length, (BYTE*)(out + 1), cbSig, &cbSig, (DWORD)flags);
    return (st == 0) ? (void*)out : (void*)illvm_array_alloc(0, 1, 0);
}

int32_t illvm_ncrypt_verify_signature(int64_t hKey, void* hashArr, void* sigArr, int32_t flags) {
    if (hKey == 0 || !hashArr || !sigArr || !ncrypt_ensure_init() || !g_pNCryptVerifySignature) return 0;
    IllvmArray* ha = (IllvmArray*)hashArr;
    IllvmArray* sa = (IllvmArray*)sigArr;
    return g_pNCryptVerifySignature(
        (NCRYPT_KEY_HANDLE)(uintptr_t)hKey, 0,
        (BYTE*)(ha + 1), (DWORD)ha->length,
        (BYTE*)(sa + 1), (DWORD)sa->length,
        (DWORD)flags) == 0 ? 1 : 0;
}

void* illvm_ncrypt_encrypt(int64_t hKey, void* dataArr, int32_t flags) {
    if (hKey == 0 || !dataArr || !ncrypt_ensure_init() || !g_pNCryptEncrypt) return illvm_array_alloc(0, 1, 0);
    IllvmArray* da = (IllvmArray*)dataArr;
    DWORD cbOut = 0;
    SECURITY_STATUS st = g_pNCryptEncrypt((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, (BYTE*)(da + 1), (DWORD)da->length, 0, 0, 0u, &cbOut, (DWORD)flags);
    if (st != 0 || cbOut == 0u) return illvm_array_alloc(0, 1, 0);
    IllvmArray* out = illvm_array_alloc((int32_t)cbOut, 1, 0);
    if (!out) return 0;
    st = g_pNCryptEncrypt((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, (BYTE*)(da + 1), (DWORD)da->length, 0, (BYTE*)(out + 1), cbOut, &cbOut, (DWORD)flags);
    return (st == 0) ? (void*)out : (void*)illvm_array_alloc(0, 1, 0);
}

void* illvm_ncrypt_decrypt(int64_t hKey, void* dataArr, int32_t flags) {
    if (hKey == 0 || !dataArr || !ncrypt_ensure_init() || !g_pNCryptDecrypt) return illvm_array_alloc(0, 1, 0);
    IllvmArray* da = (IllvmArray*)dataArr;
    DWORD cbOut = 0;
    SECURITY_STATUS st = g_pNCryptDecrypt((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, (BYTE*)(da + 1), (DWORD)da->length, 0, 0, 0u, &cbOut, (DWORD)flags);
    if (st != 0 || cbOut == 0u) return illvm_array_alloc(0, 1, 0);
    IllvmArray* out = illvm_array_alloc((int32_t)cbOut, 1, 0);
    if (!out) return 0;
    st = g_pNCryptDecrypt((NCRYPT_KEY_HANDLE)(uintptr_t)hKey, (BYTE*)(da + 1), (DWORD)da->length, 0, (BYTE*)(out + 1), cbOut, &cbOut, (DWORD)flags);
    return (st == 0) ? (void*)out : (void*)illvm_array_alloc(0, 1, 0);
}
