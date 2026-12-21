/*
 * Win32 平台抽象层 - X.509 证书解析（Win32 crypt32.dll 按需动态加载，零 CRT、零额外链接库）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"
#include "illvm/string.h"

typedef uint32_t     DWORD;
typedef int32_t      BOOL;
typedef uint8_t      BYTE;
typedef uint16_t     WCHAR;
typedef char*        LPSTR;
typedef WCHAR*       LPWSTR;
typedef void*        HMODULE;
typedef void*        HCERTSTORE;

#define CP_UTF8               65001u
#define X509_ASN_ENCODING     0x00000001u
#define PKCS_7_ASN_ENCODING   0x00010000u
#define CERT_NAME_RDN_TYPE    2u
#define CERT_NAME_ISSUER_FLAG 0x00000001u
#define CERT_X500_NAME_STR    3u

/* Win32 FILETIME 纪元 (1601-01-01) 到 .NET DateTime 纪元 (0001-01-01) 的 ticks 差值 */
#define DOTNET_FILETIME_OFFSET 504911232000000000LL

typedef struct _ILLVM_FILETIME {
    DWORD dwLowDateTime;
    DWORD dwHighDateTime;
} ILLVM_FILETIME;

typedef struct _ILLVM_CRYPTOAPI_BLOB {
    DWORD cbData;
    BYTE* pbData;
} ILLVM_CRYPTOAPI_BLOB;

typedef struct _ILLVM_CRYPT_BIT_BLOB {
    DWORD cbData;
    BYTE* pbData;
    DWORD cUnusedBits;
} ILLVM_CRYPT_BIT_BLOB;

typedef struct _ILLVM_CRYPT_ALGORITHM_IDENTIFIER {
    LPSTR                pszObjId;
    ILLVM_CRYPTOAPI_BLOB Parameters;
} ILLVM_CRYPT_ALGORITHM_IDENTIFIER;

typedef struct _ILLVM_CERT_PUBLIC_KEY_INFO {
    ILLVM_CRYPT_ALGORITHM_IDENTIFIER Algorithm;
    ILLVM_CRYPT_BIT_BLOB             PublicKey;
} ILLVM_CERT_PUBLIC_KEY_INFO;

typedef struct _ILLVM_CERT_EXTENSION {
    LPSTR                pszObjId;
    BOOL                 fCritical;
    ILLVM_CRYPTOAPI_BLOB Value;
} ILLVM_CERT_EXTENSION;

typedef struct _ILLVM_CERT_INFO {
    DWORD                            dwVersion;
    ILLVM_CRYPTOAPI_BLOB             SerialNumber;
    ILLVM_CRYPT_ALGORITHM_IDENTIFIER SignatureAlgorithm;
    ILLVM_CRYPTOAPI_BLOB             Issuer;
    ILLVM_FILETIME                   NotBefore;
    ILLVM_FILETIME                   NotAfter;
    ILLVM_CRYPTOAPI_BLOB             Subject;
    ILLVM_CERT_PUBLIC_KEY_INFO       SubjectPublicKeyInfo;
    ILLVM_CRYPT_BIT_BLOB             IssuerUniqueId;
    ILLVM_CRYPT_BIT_BLOB             SubjectUniqueId;
    DWORD                            cExtension;
    ILLVM_CERT_EXTENSION*            rgExtension;
} ILLVM_CERT_INFO;

typedef struct _ILLVM_CERT_CONTEXT {
    DWORD            dwCertEncodingType;
    BYTE*            pbCertEncoded;
    DWORD            cbCertEncoded;
    ILLVM_CERT_INFO* pCertInfo;
    HCERTSTORE       hCertStore;
} ILLVM_CERT_CONTEXT;

typedef const ILLVM_CERT_CONTEXT* PCCERT_CONTEXT;

typedef PCCERT_CONTEXT (__stdcall *PFN_CertCreateCertificateContext)(
    DWORD dwCertEncodingType,
    const BYTE* pbCertEncoded,
    DWORD cbCertEncoded);

typedef BOOL (__stdcall *PFN_CertFreeCertificateContext)(
    PCCERT_CONTEXT pCertContext);

typedef DWORD (__stdcall *PFN_CertGetNameStringW)(
    PCCERT_CONTEXT pCertContext,
    DWORD dwType,
    DWORD dwFlags,
    void* pvTypePara,
    LPWSTR pszNameString,
    DWORD cchNameString);

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage,
    DWORD dwFlags,
    const WCHAR* lpWideCharStr,
    int32_t cchWideChar,
    char* lpMultiByteStr,
    int32_t cbMultiByte,
    const char* lpDefaultChar,
    BOOL* lpUsedDefaultChar);

static PFN_CertCreateCertificateContext g_pCertCreateCertificateContext = (PFN_CertCreateCertificateContext)0;
static PFN_CertFreeCertificateContext   g_pCertFreeCertificateContext   = (PFN_CertFreeCertificateContext)0;
static PFN_CertGetNameStringW           g_pCertGetNameStringW           = (PFN_CertGetNameStringW)0;
static volatile int32_t                 g_x509_init_done                = 0;

static int32_t x509_ensure_init(void) {
    if (__atomic_load_n(&g_x509_init_done, __ATOMIC_ACQUIRE) != 0) {
        return g_pCertCreateCertificateContext != (PFN_CertCreateCertificateContext)0 ? 1 : 0;
    }

    HMODULE mod = LoadLibraryA("crypt32.dll");
    if (!mod) return 0;

    PFN_CertCreateCertificateContext pCreate =
        (PFN_CertCreateCertificateContext)GetProcAddress(mod, "CertCreateCertificateContext");
    PFN_CertFreeCertificateContext pFree =
        (PFN_CertFreeCertificateContext)GetProcAddress(mod, "CertFreeCertificateContext");
    PFN_CertGetNameStringW pGetName =
        (PFN_CertGetNameStringW)GetProcAddress(mod, "CertGetNameStringW");

    if (!pCreate || !pFree || !pGetName) {
        return 0;
    }

    g_pCertCreateCertificateContext = pCreate;
    g_pCertFreeCertificateContext   = pFree;
    g_pCertGetNameStringW           = pGetName;

    __atomic_store_n(&g_x509_init_done, 1, __ATOMIC_RELEASE);
    return 1;
}

int64_t illvm_x509_create_context(IllvmArray* derBytes) {
    if (!derBytes || derBytes->length <= 0) return 0;
    if (!x509_ensure_init()) return 0;

    const BYTE* ptr = (const BYTE*)(derBytes + 1);
    DWORD len = (DWORD)derBytes->length;

    PCCERT_CONTEXT ctx = g_pCertCreateCertificateContext(
        X509_ASN_ENCODING | PKCS_7_ASN_ENCODING,
        ptr,
        len);
    if (!ctx) return 0;
    return (int64_t)(uintptr_t)ctx;
}

void illvm_x509_free_context(int64_t ctx) {
    if (ctx == 0) return;
    PFN_CertFreeCertificateContext pFree = g_pCertFreeCertificateContext;
    if (pFree) {
        pFree((PCCERT_CONTEXT)(uintptr_t)ctx);
    }
}

IllvmString* illvm_x509_get_name(int64_t ctx, int32_t isIssuer) {
    if (ctx == 0) return illvm_string_alloc(0);
    if (!x509_ensure_init()) return illvm_string_alloc(0);

    PCCERT_CONTEXT pCtx = (PCCERT_CONTEXT)(uintptr_t)ctx;
    DWORD flags = isIssuer ? CERT_NAME_ISSUER_FLAG : 0u;
    DWORD strType = CERT_X500_NAME_STR;

    DWORD cch = g_pCertGetNameStringW(
        pCtx,
        CERT_NAME_RDN_TYPE,
        flags,
        &strType,
        (LPWSTR)0,
        0u);
    if (cch <= 1u) {
        return illvm_string_alloc(0);
    }

    WCHAR* wbuf = (WCHAR*)illvm_pal_alloc((size_t)cch * sizeof(WCHAR));
    if (!wbuf) {
        return illvm_string_alloc(0);
    }

    DWORD written = g_pCertGetNameStringW(
        pCtx,
        CERT_NAME_RDN_TYPE,
        flags,
        &strType,
        wbuf,
        cch);
    if (written <= 1u) {
        illvm_pal_free(wbuf);
        return illvm_string_alloc(0);
    }

    int32_t wlen = (int32_t)(written - 1u);
    int32_t u8len = WideCharToMultiByte(
        CP_UTF8, 0u, wbuf, wlen, (char*)0, 0, (const char*)0, (BOOL*)0);
    if (u8len <= 0) {
        illvm_pal_free(wbuf);
        return illvm_string_alloc(0);
    }

    IllvmString* result = illvm_string_alloc(u8len);
    if (!result) {
        illvm_pal_free(wbuf);
        return (IllvmString*)0;
    }

    WideCharToMultiByte(
        CP_UTF8, 0u, wbuf, wlen, result->data, u8len, (const char*)0, (BOOL*)0);
    illvm_pal_free(wbuf);
    return result;
}

int32_t illvm_x509_get_info(
    int64_t ctx,
    int32_t* outVersion,
    int64_t* outNotBeforeTicks,
    int64_t* outNotAfterTicks) {
    if (ctx == 0) return 0;

    PCCERT_CONTEXT pCtx = (PCCERT_CONTEXT)(uintptr_t)ctx;
    if (!pCtx->pCertInfo) return 0;

    const ILLVM_CERT_INFO* info = pCtx->pCertInfo;
    if (outVersion) {
        *outVersion = (int32_t)(info->dwVersion + 1u);
    }

    int64_t nb = (((int64_t)info->NotBefore.dwHighDateTime << 32) |
                  (int64_t)info->NotBefore.dwLowDateTime) + DOTNET_FILETIME_OFFSET;
    int64_t na = (((int64_t)info->NotAfter.dwHighDateTime << 32) |
                  (int64_t)info->NotAfter.dwLowDateTime) + DOTNET_FILETIME_OFFSET;

    if (outNotBeforeTicks) *outNotBeforeTicks = nb;
    if (outNotAfterTicks)  *outNotAfterTicks  = na;
    return 1;
}

IllvmArray* illvm_x509_get_serial(int64_t ctx) {
    if (ctx == 0) return illvm_array_alloc(0, 1, 0);

    PCCERT_CONTEXT pCtx = (PCCERT_CONTEXT)(uintptr_t)ctx;
    if (!pCtx->pCertInfo ||
        !pCtx->pCertInfo->SerialNumber.pbData ||
        pCtx->pCertInfo->SerialNumber.cbData == 0u) {
        return illvm_array_alloc(0, 1, 0);
    }

    uint32_t len = pCtx->pCertInfo->SerialNumber.cbData;
    const BYTE* src = pCtx->pCertInfo->SerialNumber.pbData;

    IllvmArray* arr = illvm_array_alloc((int32_t)len, 1, 0);
    if (!arr) return (IllvmArray*)0;

    BYTE* dst = (BYTE*)(arr + 1);
    for (uint32_t i = 0; i < len; i++) {
        dst[i] = src[len - 1u - i];
    }
    return arr;
}
