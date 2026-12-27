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
    IllvmString* result = illvm_string_from_utf16(wbuf, wlen);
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

/* ==================== Win32 X509Store & X509Chain (crypt32.dll) ==================== */

#define CERT_STORE_PROV_SYSTEM_W          ((const char*)(uintptr_t)10)
#define CERT_SYSTEM_STORE_CURRENT_USER    0x00010000u
#define CERT_SYSTEM_STORE_LOCAL_MACHINE   0x00020000u
#define CERT_STORE_READONLY_FLAG          0x00008000u
#define CERT_STORE_OPEN_EXISTING_FLAG     0x00004000u
#define CERT_STORE_MAXIMUM_ALLOWED_FLAG   0x00001000u
#define CERT_STORE_ADD_REPLACE_EXISTING   3u

#define HCCE_CURRENT_USER                 ((void*)(uintptr_t)0)
#define HCCE_LOCAL_MACHINE                ((void*)(uintptr_t)1)
#define CERT_CHAIN_REVOCATION_CHECK_END_CERT       0x10000000u
#define CERT_CHAIN_REVOCATION_CHECK_CHAIN          0x20000000u
#define CERT_CHAIN_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT 0x40000000u
#define CERT_CHAIN_REVOCATION_CHECK_CACHE_ONLY     0x80000000u

typedef struct _ILLVM_CERT_TRUST_STATUS {
    DWORD dwErrorStatus;
    DWORD dwInfoStatus;
} ILLVM_CERT_TRUST_STATUS;

typedef struct _ILLVM_CERT_CHAIN_ELEMENT {
    DWORD                   cbSize;
    PCCERT_CONTEXT          pCertContext;
    ILLVM_CERT_TRUST_STATUS TrustStatus;
    void*                   pRevocationInfo;
    void*                   pIssuanceUsage;
    void*                   pApplicationUsage;
    const WCHAR*            pwszExtendedErrorInfo;
} ILLVM_CERT_CHAIN_ELEMENT;

typedef struct _ILLVM_CERT_SIMPLE_CHAIN {
    DWORD                      cbSize;
    ILLVM_CERT_TRUST_STATUS    TrustStatus;
    DWORD                      cElement;
    ILLVM_CERT_CHAIN_ELEMENT** rgpElement;
    void*                      pTrustListInfo;
    BOOL                       fHasRevocationFreshnessTime;
    DWORD                      dwRevocationFreshnessTime;
} ILLVM_CERT_SIMPLE_CHAIN;

typedef struct _ILLVM_CERT_CHAIN_CONTEXT {
    DWORD                      cbSize;
    ILLVM_CERT_TRUST_STATUS    TrustStatus;
    DWORD                      cChain;
    ILLVM_CERT_SIMPLE_CHAIN**  rgpChain;
    DWORD                      cLowerQualityChainContext;
    void**                     rgpLowerQualityChainContext;
    BOOL                       fHasRevocationFreshnessTime;
    DWORD                      dwRevocationFreshnessTime;
} ILLVM_CERT_CHAIN_CONTEXT;

typedef struct _ILLVM_CTL_USAGE {
    DWORD  cUsageIdentifier;
    LPSTR* rgpszUsageIdentifier;
} ILLVM_CTL_USAGE;

typedef struct _ILLVM_CERT_USAGE_MATCH {
    DWORD           dwType;
    ILLVM_CTL_USAGE Usage;
} ILLVM_CERT_USAGE_MATCH;

typedef struct _ILLVM_CERT_CHAIN_PARA {
    DWORD                   cbSize;
    ILLVM_CERT_USAGE_MATCH  RequestedUsage;
} ILLVM_CERT_CHAIN_PARA;

typedef HCERTSTORE (__stdcall *PFN_CertOpenStore)(
    const char* lpszStoreProvider, DWORD dwEncodingType, uintptr_t hCryptProv, DWORD dwFlags, const void* pvPara);
typedef BOOL (__stdcall *PFN_CertCloseStore)(HCERTSTORE hCertStore, DWORD dwFlags);
typedef PCCERT_CONTEXT (__stdcall *PFN_CertEnumCertificatesInStore)(HCERTSTORE hCertStore, PCCERT_CONTEXT pPrevCertContext);
typedef BOOL (__stdcall *PFN_CertAddEncodedCertificateToStore)(
    HCERTSTORE hCertStore, DWORD dwCertEncodingType, const BYTE* pbCertEncoded, DWORD cbCertEncoded, DWORD dwAddDisposition, PCCERT_CONTEXT* ppCertContext);
typedef BOOL (__stdcall *PFN_CertDeleteCertificateFromStore)(PCCERT_CONTEXT pCertContext);
typedef BOOL (__stdcall *PFN_CertGetCertificateChain)(
    void* hChainEngine, PCCERT_CONTEXT pCertContext, ILLVM_FILETIME* pTime, HCERTSTORE hAdditionalStore,
    ILLVM_CERT_CHAIN_PARA* pChainPara, DWORD dwFlags, void* pvReserved, const ILLVM_CERT_CHAIN_CONTEXT** ppChainContext);
typedef void (__stdcall *PFN_CertFreeCertificateChain)(const ILLVM_CERT_CHAIN_CONTEXT* pChainContext);

static PFN_CertOpenStore                     g_pCertOpenStore = 0;
static PFN_CertCloseStore                    g_pCertCloseStore = 0;
static PFN_CertEnumCertificatesInStore       g_pCertEnumCertificatesInStore = 0;
static PFN_CertAddEncodedCertificateToStore  g_pCertAddEncodedCertificateToStore = 0;
static PFN_CertDeleteCertificateFromStore    g_pCertDeleteCertificateFromStore = 0;
static PFN_CertGetCertificateChain           g_pCertGetCertificateChain = 0;
static PFN_CertFreeCertificateChain          g_pCertFreeCertificateChain = 0;
static volatile int32_t                      g_x509_ext_init_done = 0;

static int32_t x509_ext_ensure_init(void) {
    if (!x509_ensure_init()) return 0;
    if (__atomic_load_n(&g_x509_ext_init_done, __ATOMIC_ACQUIRE) != 0)
        return g_pCertOpenStore != 0 ? 1 : 0;

    HMODULE mod = LoadLibraryA("crypt32.dll");
    if (!mod) return 0;

    g_pCertOpenStore = (PFN_CertOpenStore)GetProcAddress(mod, "CertOpenStore");
    g_pCertCloseStore = (PFN_CertCloseStore)GetProcAddress(mod, "CertCloseStore");
    g_pCertEnumCertificatesInStore = (PFN_CertEnumCertificatesInStore)GetProcAddress(mod, "CertEnumCertificatesInStore");
    g_pCertAddEncodedCertificateToStore = (PFN_CertAddEncodedCertificateToStore)GetProcAddress(mod, "CertAddEncodedCertificateToStore");
    g_pCertDeleteCertificateFromStore = (PFN_CertDeleteCertificateFromStore)GetProcAddress(mod, "CertDeleteCertificateFromStore");
    g_pCertGetCertificateChain = (PFN_CertGetCertificateChain)GetProcAddress(mod, "CertGetCertificateChain");
    g_pCertFreeCertificateChain = (PFN_CertFreeCertificateChain)GetProcAddress(mod, "CertFreeCertificateChain");

    __atomic_store_n(&g_x509_ext_init_done, 1, __ATOMIC_RELEASE);
    return g_pCertOpenStore != 0 ? 1 : 0;
}

int64_t illvm_x509_store_open(void* storeNameObj, int32_t location, int32_t openFlags) {
    if (!storeNameObj || !x509_ext_ensure_init() || !g_pCertOpenStore) return 0;
    IllvmString* s = (IllvmString*)storeNameObj;
    int32_t len = s->length;
    WCHAR* wname = (WCHAR*)illvm_pal_alloc((size_t)(len + 1) * sizeof(WCHAR));
    if (!wname) return 0;
    for (int32_t i = 0; i < len; i++) wname[i] = s->data[i];
    wname[len] = 0;

    DWORD dwFlags = (location == 2) ? CERT_SYSTEM_STORE_LOCAL_MACHINE : CERT_SYSTEM_STORE_CURRENT_USER;
    int32_t access = openFlags & 0x03;
    if (access == 0) dwFlags |= CERT_STORE_READONLY_FLAG;
    else if (access == 2) dwFlags |= CERT_STORE_MAXIMUM_ALLOWED_FLAG;
    if ((openFlags & 0x10) != 0) dwFlags |= CERT_STORE_OPEN_EXISTING_FLAG;

    HCERTSTORE h = g_pCertOpenStore(CERT_STORE_PROV_SYSTEM_W, 0u, 0, dwFlags, wname);
    illvm_pal_free(wname);
    return (int64_t)(uintptr_t)h;
}

void illvm_x509_store_close(int64_t hStore) {
    if (hStore == 0 || !g_pCertCloseStore) return;
    g_pCertCloseStore((HCERTSTORE)(uintptr_t)hStore, 0u);
}

int64_t illvm_x509_store_enum_next(int64_t hStore, int64_t prevCertCtx) {
    if (hStore == 0 || !g_pCertEnumCertificatesInStore) return 0;
    PCCERT_CONTEXT next = g_pCertEnumCertificatesInStore(
        (HCERTSTORE)(uintptr_t)hStore,
        (PCCERT_CONTEXT)(uintptr_t)prevCertCtx);
    return (int64_t)(uintptr_t)next;
}

void* illvm_x509_cert_get_raw_der(int64_t certCtx) {
    if (certCtx == 0) return illvm_array_alloc(0, 1, 0);
    PCCERT_CONTEXT pCtx = (PCCERT_CONTEXT)(uintptr_t)certCtx;
    if (!pCtx->pbCertEncoded || pCtx->cbCertEncoded == 0u) return illvm_array_alloc(0, 1, 0);
    IllvmArray* arr = illvm_array_alloc((int32_t)pCtx->cbCertEncoded, 1, 0);
    if (!arr) return (void*)0;
    BYTE* dst = (BYTE*)(arr + 1);
    for (DWORD i = 0; i < pCtx->cbCertEncoded; i++) dst[i] = pCtx->pbCertEncoded[i];
    return (void*)arr;
}

int32_t illvm_x509_store_add(int64_t hStore, void* derBytesObj) {
    if (hStore == 0 || !derBytesObj || !g_pCertAddEncodedCertificateToStore) return 0;
    IllvmArray* derBytes = (IllvmArray*)derBytesObj;
    if (derBytes->length <= 0) return 0;
    return g_pCertAddEncodedCertificateToStore(
        (HCERTSTORE)(uintptr_t)hStore,
        X509_ASN_ENCODING | PKCS_7_ASN_ENCODING,
        (const BYTE*)(derBytes + 1),
        (DWORD)derBytes->length,
        CERT_STORE_ADD_REPLACE_EXISTING,
        (PCCERT_CONTEXT*)0) ? 1 : 0;
}

int32_t illvm_x509_store_remove(int64_t hStore, void* derBytesObj) {
    if (hStore == 0 || !derBytesObj || !g_pCertEnumCertificatesInStore || !g_pCertDeleteCertificateFromStore) return 0;
    IllvmArray* derBytes = (IllvmArray*)derBytesObj;
    DWORD targetLen = (DWORD)derBytes->length;
    const BYTE* targetPtr = (const BYTE*)(derBytes + 1);
    PCCERT_CONTEXT cur = 0;
    while ((cur = g_pCertEnumCertificatesInStore((HCERTSTORE)(uintptr_t)hStore, cur)) != 0) {
        if (cur->cbCertEncoded == targetLen) {
            int32_t match = 1;
            for (DWORD i = 0; i < targetLen; i++) {
                if (cur->pbCertEncoded[i] != targetPtr[i]) { match = 0; break; }
            }
            if (match) {
                return g_pCertDeleteCertificateFromStore(cur) ? 1 : 0;
            }
        }
    }
    return 0;
}

int64_t illvm_x509_chain_build(
    void* leafDerObj,
    int32_t useMachine,
    int32_t revMode,
    int32_t revFlag,
    int64_t verifyTimeTicks,
    int32_t* outErrorStatus) {
    if (outErrorStatus) *outErrorStatus = 0;
    if (!leafDerObj || !x509_ext_ensure_init() || !g_pCertGetCertificateChain) return 0;
    IllvmArray* leafDer = (IllvmArray*)leafDerObj;
    if (leafDer->length <= 0) return 0;

    PCCERT_CONTEXT leafCtx = g_pCertCreateCertificateContext(
        X509_ASN_ENCODING | PKCS_7_ASN_ENCODING,
        (const BYTE*)(leafDer + 1),
        (DWORD)leafDer->length);
    if (!leafCtx) return 0;

    ILLVM_FILETIME ft;
    ILLVM_FILETIME* pFt = 0;
    if (verifyTimeTicks > DOTNET_FILETIME_OFFSET) {
        uint64_t raw = (uint64_t)(verifyTimeTicks - DOTNET_FILETIME_OFFSET);
        ft.dwLowDateTime = (DWORD)(raw & 0xFFFFFFFFu);
        ft.dwHighDateTime = (DWORD)(raw >> 32);
        pFt = &ft;
    }

    ILLVM_CERT_CHAIN_PARA para;
    para.cbSize = (DWORD)sizeof(ILLVM_CERT_CHAIN_PARA);
    para.RequestedUsage.dwType = 0u;
    para.RequestedUsage.Usage.cUsageIdentifier = 0u;
    para.RequestedUsage.Usage.rgpszUsageIdentifier = 0;

    DWORD flags = 0u;
    if (revMode != 0) {
        if (revFlag == 0) flags |= CERT_CHAIN_REVOCATION_CHECK_END_CERT;
        else if (revFlag == 1) flags |= CERT_CHAIN_REVOCATION_CHECK_CHAIN;
        else flags |= CERT_CHAIN_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT;
        if (revMode == 2) flags |= CERT_CHAIN_REVOCATION_CHECK_CACHE_ONLY;
    }

    const ILLVM_CERT_CHAIN_CONTEXT* pChain = 0;
    BOOL ok = g_pCertGetCertificateChain(
        useMachine ? HCCE_LOCAL_MACHINE : HCCE_CURRENT_USER,
        leafCtx,
        pFt,
        (HCERTSTORE)0,
        &para,
        flags,
        (void*)0,
        &pChain);

    g_pCertFreeCertificateContext(leafCtx);
    if (!ok || !pChain) return 0;

    if (outErrorStatus) *outErrorStatus = (int32_t)pChain->TrustStatus.dwErrorStatus;
    return (int64_t)(uintptr_t)pChain;
}

int32_t illvm_x509_chain_get_element_count(int64_t hChain) {
    if (hChain == 0) return 0;
    const ILLVM_CERT_CHAIN_CONTEXT* pChain = (const ILLVM_CERT_CHAIN_CONTEXT*)(uintptr_t)hChain;
    if (pChain->cChain == 0u || !pChain->rgpChain || !pChain->rgpChain[0]) return 0;
    return (int32_t)pChain->rgpChain[0]->cElement;
}

void* illvm_x509_chain_get_element_der(int64_t hChain, int32_t index, int32_t* outErrorStatus) {
    if (outErrorStatus) *outErrorStatus = 0;
    if (hChain == 0 || index < 0) return illvm_array_alloc(0, 1, 0);
    const ILLVM_CERT_CHAIN_CONTEXT* pChain = (const ILLVM_CERT_CHAIN_CONTEXT*)(uintptr_t)hChain;
    if (pChain->cChain == 0u || !pChain->rgpChain || !pChain->rgpChain[0]) return illvm_array_alloc(0, 1, 0);
    const ILLVM_CERT_SIMPLE_CHAIN* sc = pChain->rgpChain[0];
    if ((DWORD)index >= sc->cElement || !sc->rgpElement || !sc->rgpElement[index]) return illvm_array_alloc(0, 1, 0);
    const ILLVM_CERT_CHAIN_ELEMENT* elem = sc->rgpElement[index];
    if (outErrorStatus) *outErrorStatus = (int32_t)elem->TrustStatus.dwErrorStatus;
    return illvm_x509_cert_get_raw_der((int64_t)(uintptr_t)elem->pCertContext);
}

void illvm_x509_chain_free(int64_t hChain) {
    if (hChain == 0 || !g_pCertFreeCertificateChain) return;
    g_pCertFreeCertificateChain((const ILLVM_CERT_CHAIN_CONTEXT*)(uintptr_t)hChain);
}
