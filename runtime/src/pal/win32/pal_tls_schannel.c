/*
 * Win32 平台抽象层 - Schannel TLS 客户端（secur32.dll 按需动态加载，零 CRT、零额外链接库）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"
#include "illvm/string.h"

typedef uint32_t     DWORD;
typedef uint32_t     ULONG;
typedef int32_t      BOOL;
typedef int32_t      SECURITY_STATUS;
typedef uint8_t      BYTE;
typedef uint16_t     WCHAR;
typedef void*        HMODULE;

/* SSPI / Schannel 常量 */
#define SECPKG_CRED_INBOUND                     0x00000001u
#define SECPKG_CRED_OUTBOUND                    0x00000002u
#define SCHANNEL_CRED_VERSION                   0x00000004u
#define SCH_CRED_MANUAL_CRED_VALIDATION         0x00000008u
#define SCH_CRED_NO_DEFAULT_CREDS               0x00000010u
#define SCH_CRED_AUTO_CRED_VALIDATION           0x00000020u
#define SCH_USE_STRONG_CRYPTO                   0x00400000u
#define SCH_CRED_REVOCATION_CHECK_END_CERT      0x00000100u
#define SCH_CRED_REVOCATION_CHECK_CHAIN         0x00000200u
#define SP_PROT_SSL2_CLIENT                     0x00000008u
#define SP_PROT_SSL2_SERVER                     0x00000004u
#define SP_PROT_SSL3_CLIENT                     0x00000020u
#define SP_PROT_SSL3_SERVER                     0x00000010u
#define SP_PROT_TLS1_0_CLIENT                   0x00000080u
#define SP_PROT_TLS1_0_SERVER                   0x00000040u
#define SP_PROT_TLS1_1_CLIENT                   0x00000200u
#define SP_PROT_TLS1_1_SERVER                   0x00000100u
#define SP_PROT_TLS1_2_CLIENT                   0x00000800u
#define SP_PROT_TLS1_2_SERVER                   0x00000400u
#define SP_PROT_TLS1_3_CLIENT                   0x00002000u
#define SP_PROT_TLS1_3_SERVER                   0x00001000u
#define SECPKG_ATTR_REMOTE_CERT_CONTEXT         0x53u
#define SEC_E_NO_CREDENTIALS                    0x8009030Eu

#define ISC_REQ_REPLAY_DETECT                   0x00000004u
#define ISC_REQ_SEQUENCE_DETECT                 0x00000008u
#define ISC_REQ_CONFIDENTIALITY                 0x00000010u
#define ISC_REQ_ALLOCATE_MEMORY                 0x00000100u
#define ISC_REQ_STREAM                          0x00008000u
#define ISC_REQ_MANUAL_CRED_VALIDATION          0x00080000u

#define SECURITY_NATIVE_DREP                    0x00000010u

#define SECBUFFER_VERSION                       0u
#define SECBUFFER_EMPTY                         0u
#define SECBUFFER_DATA                          1u
#define SECBUFFER_TOKEN                         2u
#define SECBUFFER_EXTRA                         5u
#define SECBUFFER_STREAM_TRAILER                6u
#define SECBUFFER_STREAM_HEADER                 7u
#define SECBUFFER_APPLICATION_PROTOCOLS         18u

#define SECPKG_ATTR_STREAM_SIZES                4u
#define SECPKG_ATTR_APPLICATION_PROTOCOL        35u
#define SECPKG_ATTR_CONNECTION_INFO             0x5Au
#define SCHANNEL_SHUTDOWN                       1u
#define SEC_ALPN_EXT_ALPN                       2u
#define SEC_ALPN_STATUS_SUCCESS                 1u

#define SEC_E_OK                                ((SECURITY_STATUS)0x00000000)
#define SEC_I_CONTINUE_NEEDED                   ((SECURITY_STATUS)0x00090312)
#define SEC_I_COMPLETE_NEEDED                   ((SECURITY_STATUS)0x00090313)
#define SEC_I_COMPLETE_AND_CONTINUE             ((SECURITY_STATUS)0x00090314)
#define SEC_I_CONTEXT_EXPIRED                   ((SECURITY_STATUS)0x00090317)
#define SEC_I_RENEGOTIATE                       ((SECURITY_STATUS)0x00090321)
#define SEC_E_INCOMPLETE_MESSAGE                ((SECURITY_STATUS)0x80090318)

typedef struct _ILLVM_SEC_HANDLE {
    uintptr_t dwLower;
    uintptr_t dwUpper;
} ILLVM_SEC_HANDLE;

typedef struct _ILLVM_TIMESTAMP {
    uint32_t LowPart;
    int32_t  HighPart;
} ILLVM_TIMESTAMP;

typedef struct _ILLVM_SEC_BUFFER {
    ULONG cbBuffer;
    ULONG BufferType;
    void* pvBuffer;
} ILLVM_SEC_BUFFER;

typedef struct _ILLVM_SEC_BUFFER_DESC {
    ULONG             ulVersion;
    ULONG             cBuffers;
    ILLVM_SEC_BUFFER* pBuffers;
} ILLVM_SEC_BUFFER_DESC;

typedef struct _ILLVM_SCHANNEL_CRED {
    DWORD  dwVersion;
    DWORD  cCreds;
    void*  paCred;
    void*  hRootStore;
    DWORD  cMappers;
    void*  aphMappers;
    DWORD  cSupportedAlgs;
    DWORD* palgSupportedAlgs;
    DWORD  grbitEnabledProtocols;
    DWORD  dwMinimumCipherStrength;
    DWORD  dwMaximumCipherStrength;
    DWORD  dwSessionLifespan;
    DWORD  dwFlags;
    DWORD  dwCredFormat;
} ILLVM_SCHANNEL_CRED;

typedef struct _ILLVM_STREAM_SIZES {
    ULONG cbHeader;
    ULONG cbTrailer;
    ULONG cbMaximumMessage;
    ULONG cBuffers;
    ULONG cbBlockSize;
} ILLVM_STREAM_SIZES;

typedef struct _ILLVM_TLS_CERT_CONTEXT {
    DWORD dwCertEncodingType;
    BYTE* pbCertEncoded;
    DWORD cbCertEncoded;
    void* pCertInfo;
    void* hCertStore;
} ILLVM_TLS_CERT_CONTEXT;

typedef int32_t (__stdcall *PFN_CertFreeCertificateContext)(const ILLVM_TLS_CERT_CONTEXT* pCertContext);

typedef struct _ILLVM_CONNECTION_INFO {
    DWORD dwProtocol;
    DWORD aiCipher;
    DWORD dwCipherStrength;
    DWORD aiHash;
    DWORD dwHashStrength;
    DWORD aiExch;
    DWORD dwExchStrength;
} ILLVM_CONNECTION_INFO;

/* kernel32.dll 导入 */
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

/* secur32.dll 函数指针类型 */
typedef SECURITY_STATUS (__stdcall *PFN_AcquireCredentialsHandleW)(
    const WCHAR* pszPrincipal,
    const WCHAR* pszPackage,
    ULONG fCredentialUse,
    void* pvLogonId,
    void* pAuthData,
    void* pGetKeyFn,
    void* pvGetKeyArgument,
    ILLVM_SEC_HANDLE* phCredential,
    ILLVM_TIMESTAMP* ptsExpiry);

typedef SECURITY_STATUS (__stdcall *PFN_InitializeSecurityContextW)(
    ILLVM_SEC_HANDLE* phCredential,
    ILLVM_SEC_HANDLE* phContext,
    const WCHAR* pszTargetName,
    ULONG fContextReq,
    ULONG Reserved1,
    ULONG TargetDataRep,
    ILLVM_SEC_BUFFER_DESC* pInput,
    ULONG Reserved2,
    ILLVM_SEC_HANDLE* phNewContext,
    ILLVM_SEC_BUFFER_DESC* pOutput,
    ULONG* pfContextAttr,
    ILLVM_TIMESTAMP* ptsExpiry);

typedef SECURITY_STATUS (__stdcall *PFN_EncryptMessage)(
    ILLVM_SEC_HANDLE* phContext,
    ULONG fQOP,
    ILLVM_SEC_BUFFER_DESC* pMessage,
    ULONG MessageSeqNo);

typedef SECURITY_STATUS (__stdcall *PFN_DecryptMessage)(
    ILLVM_SEC_HANDLE* phContext,
    ILLVM_SEC_BUFFER_DESC* pMessage,
    ULONG MessageSeqNo,
    ULONG* pfQOP);

typedef SECURITY_STATUS (__stdcall *PFN_QueryContextAttributesW)(
    ILLVM_SEC_HANDLE* phContext,
    ULONG ulAttribute,
    void* pBuffer);

typedef SECURITY_STATUS (__stdcall *PFN_FreeContextBuffer)(
    void* pvContextBuffer);

typedef SECURITY_STATUS (__stdcall *PFN_DeleteSecurityContext)(
    ILLVM_SEC_HANDLE* phContext);

typedef SECURITY_STATUS (__stdcall *PFN_FreeCredentialsHandle)(
    ILLVM_SEC_HANDLE* phCredential);

typedef SECURITY_STATUS (__stdcall *PFN_ApplyControlToken)(
    ILLVM_SEC_HANDLE* phContext,
    ILLVM_SEC_BUFFER_DESC* pInput);

typedef SECURITY_STATUS (__stdcall *PFN_AcceptSecurityContext)(
    ILLVM_SEC_HANDLE* phCredential,
    ILLVM_SEC_HANDLE* phContext,
    ILLVM_SEC_BUFFER_DESC* pInput,
    ULONG fContextReq,
    ULONG TargetDataRep,
    ILLVM_SEC_HANDLE* phNewContext,
    ILLVM_SEC_BUFFER_DESC* pOutput,
    ULONG* pfContextAttr,
    ILLVM_TIMESTAMP* ptsExpiry);

typedef struct SecSchannelApi {
    PFN_AcquireCredentialsHandleW  AcquireCredentialsHandleW;
    PFN_InitializeSecurityContextW InitializeSecurityContextW;
    PFN_AcceptSecurityContext      AcceptSecurityContext;
    PFN_EncryptMessage             EncryptMessage;
    PFN_DecryptMessage             DecryptMessage;
    PFN_QueryContextAttributesW    QueryContextAttributesW;
    PFN_FreeContextBuffer          FreeContextBuffer;
    PFN_DeleteSecurityContext      DeleteSecurityContext;
    PFN_FreeCredentialsHandle      FreeCredentialsHandle;
    PFN_ApplyControlToken          ApplyControlToken;
} SecSchannelApi;

typedef struct IllvmTlsContext {
    ILLVM_SEC_HANDLE   hCred;
    ILLVM_SEC_HANDLE   hCtx;
    ILLVM_STREAM_SIZES streamSizes;
    int32_t            hasCred;
    int32_t            hasContext;
    int32_t            hasStreamSizes;
    int32_t            ignoreCertErrors;
    BYTE*              decryptScratch;
    size_t             decryptScratchCap;
    BYTE*              alpnBuf;
    uint32_t           alpnBufLen;
} IllvmTlsContext;

static SecSchannelApi   g_sec;
static volatile int32_t g_sec_init_done = 0;
static PFN_CertFreeCertificateContext g_pCertFree = (PFN_CertFreeCertificateContext)0;
static volatile int32_t g_crypt_init_done = 0;

static int32_t tls_ensure_crypt(void) {
    if (__atomic_load_n(&g_crypt_init_done, __ATOMIC_ACQUIRE) != 0) {
        return 1;
    }
    HMODULE mod = LoadLibraryA("crypt32.dll");
    if (mod) {
        g_pCertFree = (PFN_CertFreeCertificateContext)GetProcAddress(mod, "CertFreeCertificateContext");
    }
    __atomic_store_n(&g_crypt_init_done, 1, __ATOMIC_RELEASE);
    return 1;
}

static void tls_free_cert_context(const ILLVM_TLS_CERT_CONTEXT* cert) {
    if (!cert) return;
    tls_ensure_crypt();
    if (g_pCertFree) {
        g_pCertFree(cert);
    }
}

static uint32_t tls_map_protocols(uint32_t enabledProtocols, int32_t isServer) {
    uint32_t out = 0u;
    if (enabledProtocols == 0u) {
        return 0u;
    }
    if ((enabledProtocols & 0x0000000Cu) != 0u) out |= isServer ? SP_PROT_SSL2_SERVER : SP_PROT_SSL2_CLIENT;
    if ((enabledProtocols & 0x00000030u) != 0u) out |= isServer ? SP_PROT_SSL3_SERVER : SP_PROT_SSL3_CLIENT;
    if ((enabledProtocols & 0x000000C0u) != 0u) out |= isServer ? SP_PROT_TLS1_0_SERVER : SP_PROT_TLS1_0_CLIENT;
    if ((enabledProtocols & 0x00000300u) != 0u) out |= isServer ? SP_PROT_TLS1_1_SERVER : SP_PROT_TLS1_1_CLIENT;
    if ((enabledProtocols & 0x00000C00u) != 0u) out |= isServer ? SP_PROT_TLS1_2_SERVER : SP_PROT_TLS1_2_CLIENT;
    if ((enabledProtocols & 0x00003000u) != 0u) out |= isServer ? SP_PROT_TLS1_3_SERVER : SP_PROT_TLS1_3_CLIENT;
    return out;
}

/* 零 CRT 字节拷贝与清零（使用 volatile 防止编译器在 -O2 下改写为 CRT memcpy/memset） */
static void tls_zero_mem(void* dst, size_t n) {
    volatile BYTE* p = (volatile BYTE*)dst;
    for (size_t i = 0; i < n; i++) {
        p[i] = 0u;
    }
}

static void tls_copy_mem(void* dst, const void* src, size_t n) {
    volatile BYTE* d = (volatile BYTE*)dst;
    const BYTE* s = (const BYTE*)src;
    for (size_t i = 0; i < n; i++) {
        d[i] = s[i];
    }
}

static int32_t tls_ensure_init(void) {
    if (__atomic_load_n(&g_sec_init_done, __ATOMIC_ACQUIRE) != 0) {
        return g_sec.AcquireCredentialsHandleW != (PFN_AcquireCredentialsHandleW)0 ? 1 : 0;
    }

    HMODULE mod = LoadLibraryA("secur32.dll");
    if (!mod) return 0;

    PFN_AcquireCredentialsHandleW  pAcq   = (PFN_AcquireCredentialsHandleW)GetProcAddress(mod, "AcquireCredentialsHandleW");
    PFN_InitializeSecurityContextW pInit  = (PFN_InitializeSecurityContextW)GetProcAddress(mod, "InitializeSecurityContextW");
    PFN_AcceptSecurityContext      pAcc   = (PFN_AcceptSecurityContext)GetProcAddress(mod, "AcceptSecurityContext");
    PFN_EncryptMessage             pEnc   = (PFN_EncryptMessage)GetProcAddress(mod, "EncryptMessage");
    PFN_DecryptMessage             pDec   = (PFN_DecryptMessage)GetProcAddress(mod, "DecryptMessage");
    PFN_QueryContextAttributesW    pQuery = (PFN_QueryContextAttributesW)GetProcAddress(mod, "QueryContextAttributesW");
    PFN_FreeContextBuffer          pFreeB = (PFN_FreeContextBuffer)GetProcAddress(mod, "FreeContextBuffer");
    PFN_DeleteSecurityContext      pDelC  = (PFN_DeleteSecurityContext)GetProcAddress(mod, "DeleteSecurityContext");
    PFN_FreeCredentialsHandle      pFreeC = (PFN_FreeCredentialsHandle)GetProcAddress(mod, "FreeCredentialsHandle");
    PFN_ApplyControlToken          pCtrl  = (PFN_ApplyControlToken)GetProcAddress(mod, "ApplyControlToken");

    if (!pAcq || !pInit || !pEnc || !pDec || !pQuery || !pFreeB || !pDelC || !pFreeC || !pCtrl) {
        return 0;
    }

    g_sec.AcquireCredentialsHandleW  = pAcq;
    g_sec.InitializeSecurityContextW = pInit;
    g_sec.AcceptSecurityContext      = pAcc;
    g_sec.EncryptMessage             = pEnc;
    g_sec.DecryptMessage             = pDec;
    g_sec.QueryContextAttributesW    = pQuery;
    g_sec.FreeContextBuffer          = pFreeB;
    g_sec.DeleteSecurityContext      = pDelC;
    g_sec.FreeCredentialsHandle      = pFreeC;
    g_sec.ApplyControlToken          = pCtrl;

    __atomic_store_n(&g_sec_init_done, 1, __ATOMIC_RELEASE);
    return 1;
}

static int32_t tls_ensure_stream_sizes(IllvmTlsContext* c) {
    if (c->hasStreamSizes) return 1;
    if (!c->hasContext) return 0;

    ILLVM_STREAM_SIZES sizes;
    tls_zero_mem(&sizes, sizeof(sizes));
    SECURITY_STATUS st = g_sec.QueryContextAttributesW(&c->hCtx, SECPKG_ATTR_STREAM_SIZES, &sizes);
    if (st != SEC_E_OK) {
        return 0;
    }
    c->streamSizes = sizes;
    c->hasStreamSizes = 1;
    return 1;
}

static int64_t tls_client_create_impl(
    int32_t ignoreCertErrors,
    uint32_t enabledProtocols,
    int32_t checkRevocation,
    IllvmArray* clientCertHandles)
{
    if (!tls_ensure_init()) return 0;

    static const WCHAR kUnispNameW[] = {
        'M','i','c','r','o','s','o','f','t',' ',
        'U','n','i','f','i','e','d',' ',
        'S','e','c','u','r','i','t','y',' ',
        'P','r','o','t','o','c','o','l',' ',
        'P','r','o','v','i','d','e','r', 0
    };

    IllvmTlsContext* ctx = (IllvmTlsContext*)illvm_pal_alloc_zero(sizeof(IllvmTlsContext));
    if (!ctx) return 0;

    void** certPtrs = (void**)0;
    DWORD certCount = 0u;
    if (clientCertHandles && clientCertHandles->length > 0) {
        certCount = (DWORD)clientCertHandles->length;
        certPtrs = (void**)illvm_pal_alloc((size_t)certCount * sizeof(void*));
        if (!certPtrs) {
            illvm_pal_free(ctx);
            return 0;
        }
        const int64_t* handles = (const int64_t*)(clientCertHandles + 1);
        for (DWORD i = 0u; i < certCount; i++) {
            certPtrs[i] = (void*)(uintptr_t)handles[i];
        }
    }

    ILLVM_SCHANNEL_CRED cred;
    tls_zero_mem(&cred, sizeof(cred));
    cred.dwVersion = SCHANNEL_CRED_VERSION;
    cred.cCreds = certCount;
    cred.paCred = (certCount > 0u) ? (void*)certPtrs : (void*)0;
    cred.grbitEnabledProtocols = tls_map_protocols(enabledProtocols, 0);
    cred.dwFlags = SCH_CRED_NO_DEFAULT_CREDS | SCH_USE_STRONG_CRYPTO |
                   (ignoreCertErrors != 0 ? SCH_CRED_MANUAL_CRED_VALIDATION : SCH_CRED_AUTO_CRED_VALIDATION);
    if (checkRevocation != 0) {
        cred.dwFlags |= SCH_CRED_REVOCATION_CHECK_END_CERT | SCH_CRED_REVOCATION_CHECK_CHAIN;
    }

    ILLVM_TIMESTAMP expiry;
    tls_zero_mem(&expiry, sizeof(expiry));

    SECURITY_STATUS st = g_sec.AcquireCredentialsHandleW(
        (const WCHAR*)0,
        kUnispNameW,
        SECPKG_CRED_OUTBOUND,
        (void*)0,
        &cred,
        (void*)0,
        (void*)0,
        &ctx->hCred,
        &expiry);

    if (certPtrs) {
        illvm_pal_free(certPtrs);
    }

    if (st != SEC_E_OK) {
        illvm_pal_free(ctx);
        return 0;
    }

    ctx->hasCred = 1;
    ctx->ignoreCertErrors = (ignoreCertErrors != 0) ? 1 : 0;
    return (int64_t)(uintptr_t)ctx;
}

int64_t illvm_tls_client_create(int32_t ignoreCertErrors) {
    return tls_client_create_impl(ignoreCertErrors, 0u, 0, (IllvmArray*)0);
}

int64_t illvm_tls_client_create_ex(
    int32_t ignoreCertErrors,
    uint32_t enabledProtocols,
    int32_t checkRevocation,
    IllvmArray* clientCertHandles)
{
    return tls_client_create_impl(ignoreCertErrors, enabledProtocols, checkRevocation, clientCertHandles);
}

int32_t illvm_tls_client_handshake_step(
    int64_t ctx,
    IllvmString* targetHost,
    IllvmArray* inBuf,
    int32_t inOffset,
    int32_t inCount,
    IllvmArray* outBuf,
    int32_t* outCount,
    int32_t* outExtraCount)
{
    if (outCount)      *outCount = 0;
    if (outExtraCount) *outExtraCount = 0;
    if (ctx == 0 || !tls_ensure_init()) return -1;
    if (inOffset < 0 || inCount < 0) return -1;
    if (inCount > 0) {
        if (!inBuf || inOffset > inBuf->length || inCount > inBuf->length - inOffset) {
            return -1;
        }
    }

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasCred) return -1;

    ULONG reqFlags = ISC_REQ_SEQUENCE_DETECT |
                     ISC_REQ_REPLAY_DETECT |
                     ISC_REQ_CONFIDENTIALITY |
                     ISC_REQ_ALLOCATE_MEMORY |
                     ISC_REQ_STREAM;
    if (c->ignoreCertErrors) {
        reqFlags |= ISC_REQ_MANUAL_CRED_VALIDATION;
    }

    ILLVM_SEC_BUFFER inBuffers[2];
    ILLVM_SEC_BUFFER_DESC inDesc;
    ILLVM_SEC_BUFFER_DESC* pInDesc = (ILLVM_SEC_BUFFER_DESC*)0;

    if (c->hasContext) {
        inBuffers[0].cbBuffer   = (ULONG)inCount;
        inBuffers[0].BufferType = SECBUFFER_TOKEN;
        inBuffers[0].pvBuffer   = (inCount > 0) ? (void*)((BYTE*)(inBuf + 1) + inOffset) : (void*)0;
        inBuffers[1].cbBuffer   = 0u;
        inBuffers[1].BufferType = SECBUFFER_EMPTY;
        inBuffers[1].pvBuffer   = (void*)0;

        inDesc.ulVersion = SECBUFFER_VERSION;
        inDesc.cBuffers  = 2u;
        inDesc.pBuffers  = inBuffers;
        pInDesc = &inDesc;
    } else if (c->alpnBuf && c->alpnBufLen > 0u) {
        inBuffers[0].cbBuffer   = (ULONG)c->alpnBufLen;
        inBuffers[0].BufferType = SECBUFFER_APPLICATION_PROTOCOLS;
        inBuffers[0].pvBuffer   = (void*)c->alpnBuf;
        inDesc.ulVersion = SECBUFFER_VERSION;
        inDesc.cBuffers  = 1u;
        inDesc.pBuffers  = inBuffers;
        pInDesc = &inDesc;
    }

    ILLVM_SEC_BUFFER outBuffers[1];
    outBuffers[0].cbBuffer   = 0u;
    outBuffers[0].BufferType = SECBUFFER_TOKEN;
    outBuffers[0].pvBuffer   = (void*)0;

    ILLVM_SEC_BUFFER_DESC outDesc;
    outDesc.ulVersion = SECBUFFER_VERSION;
    outDesc.cBuffers  = 1u;
    outDesc.pBuffers  = outBuffers;

    const WCHAR* wHost = (targetHost && targetHost->length > 0)
        ? (const WCHAR*)targetHost->data
        : (const WCHAR*)0;
    ULONG outAttrs = 0u;
    ILLVM_TIMESTAMP expiry;
    tls_zero_mem(&expiry, sizeof(expiry));

    SECURITY_STATUS st = g_sec.InitializeSecurityContextW(
        &c->hCred,
        c->hasContext ? &c->hCtx : (ILLVM_SEC_HANDLE*)0,
        wHost,
        reqFlags,
        0u,
        SECURITY_NATIVE_DREP,
        pInDesc,
        0u,
        &c->hCtx,
        &outDesc,
        &outAttrs,
        &expiry);

    if (st == SEC_E_OK ||
        st == SEC_I_CONTINUE_NEEDED ||
        st == SEC_I_COMPLETE_NEEDED ||
        st == SEC_I_COMPLETE_AND_CONTINUE) {
        c->hasContext = 1;
    }

    int32_t outOverflow = 0;
    if (outBuffers[0].pvBuffer != (void*)0) {
        if (outBuffers[0].cbBuffer > 0u) {
            if (outBuf && (int32_t)outBuffers[0].cbBuffer <= outBuf->length) {
                tls_copy_mem((BYTE*)(outBuf + 1), outBuffers[0].pvBuffer, (size_t)outBuffers[0].cbBuffer);
                if (outCount) {
                    *outCount = (int32_t)outBuffers[0].cbBuffer;
                }
            } else {
                outOverflow = 1;
            }
        }
        g_sec.FreeContextBuffer(outBuffers[0].pvBuffer);
    }

    if (outOverflow) {
        return -2;
    }

    if (pInDesc != (ILLVM_SEC_BUFFER_DESC*)0 &&
        inBuffers[1].BufferType == SECBUFFER_EXTRA &&
        inBuffers[1].cbBuffer > 0u) {
        if (outExtraCount) {
            *outExtraCount = (int32_t)inBuffers[1].cbBuffer;
        }
    }

    if (st == SEC_E_OK) {
        tls_ensure_stream_sizes(c);
        return 0;
    }
    if (st == SEC_I_CONTINUE_NEEDED ||
        st == SEC_I_COMPLETE_NEEDED ||
        st == SEC_I_COMPLETE_AND_CONTINUE) {
        return 1;
    }
    if (st == SEC_E_INCOMPLETE_MESSAGE) {
        return 2;
    }
    return (st < 0) ? (int32_t)st : -1;
}

int32_t illvm_tls_encrypt(
    int64_t ctx,
    IllvmArray* plain,
    int32_t offset,
    int32_t count,
    IllvmArray* outRecord,
    int32_t* outCount)
{
    if (outCount) *outCount = 0;
    if (ctx == 0 || !tls_ensure_init()) return -1;
    if (offset < 0 || count < 0) return -1;
    if (!plain || offset > plain->length || count > plain->length - offset) return -1;
    if (!outRecord) return -1;

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext || !tls_ensure_stream_sizes(c)) return -1;

    if (count == 0) {
        return 0;
    }
    if ((ULONG)count > c->streamSizes.cbMaximumMessage) {
        return -3;
    }

    ULONG cbHeader  = c->streamSizes.cbHeader;
    ULONG cbTrailer = c->streamSizes.cbTrailer;
    ULONG needed    = cbHeader + (ULONG)count + cbTrailer;
    if ((ULONG)outRecord->length < needed) {
        return -2;
    }

    BYTE* dst = (BYTE*)(outRecord + 1);
    const BYTE* src = (const BYTE*)(plain + 1) + offset;
    tls_copy_mem(dst + cbHeader, src, (size_t)count);

    ILLVM_SEC_BUFFER bufs[4];
    bufs[0].cbBuffer   = cbHeader;
    bufs[0].BufferType = SECBUFFER_STREAM_HEADER;
    bufs[0].pvBuffer   = dst;

    bufs[1].cbBuffer   = (ULONG)count;
    bufs[1].BufferType = SECBUFFER_DATA;
    bufs[1].pvBuffer   = dst + cbHeader;

    bufs[2].cbBuffer   = cbTrailer;
    bufs[2].BufferType = SECBUFFER_STREAM_TRAILER;
    bufs[2].pvBuffer   = dst + cbHeader + (ULONG)count;

    bufs[3].cbBuffer   = 0u;
    bufs[3].BufferType = SECBUFFER_EMPTY;
    bufs[3].pvBuffer   = (void*)0;

    ILLVM_SEC_BUFFER_DESC desc;
    desc.ulVersion = SECBUFFER_VERSION;
    desc.cBuffers  = 4u;
    desc.pBuffers  = bufs;

    SECURITY_STATUS st = g_sec.EncryptMessage(&c->hCtx, 0u, &desc, 0u);
    if (st != SEC_E_OK) {
        return (st < 0) ? (int32_t)st : -1;
    }

    ULONG total = bufs[0].cbBuffer + bufs[1].cbBuffer + bufs[2].cbBuffer;
    if (outCount) {
        *outCount = (int32_t)total;
    }
    return 0;
}

int32_t illvm_tls_decrypt(
    int64_t ctx,
    IllvmArray* enc,
    int32_t offset,
    int32_t count,
    IllvmArray* outPlain,
    int32_t* outCount,
    int32_t* outConsumed)
{
    if (outCount)    *outCount = 0;
    if (outConsumed) *outConsumed = 0;
    if (ctx == 0 || !tls_ensure_init()) return -1;
    if (offset < 0 || count < 0) return -1;
    if (!enc || offset > enc->length || count > enc->length - offset) return -1;
    if (!outPlain) return -1;

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext) return -1;

    if (count == 0) {
        return 1;
    }

    /* 使用上下文内的临时缓冲区，避免 DecryptMessage 就地解密破坏调用方密文缓冲区 */
    size_t needCap = (size_t)count;
    if (c->decryptScratchCap < needCap) {
        BYTE* newBuf = (BYTE*)illvm_pal_alloc(needCap);
        if (!newBuf) return -4;
        if (c->decryptScratch) {
            illvm_pal_free(c->decryptScratch);
        }
        c->decryptScratch = newBuf;
        c->decryptScratchCap = needCap;
    }

    const BYTE* src = (const BYTE*)(enc + 1) + offset;
    tls_copy_mem(c->decryptScratch, src, needCap);

    ILLVM_SEC_BUFFER bufs[4];
    bufs[0].cbBuffer   = (ULONG)count;
    bufs[0].BufferType = SECBUFFER_DATA;
    bufs[0].pvBuffer   = c->decryptScratch;

    bufs[1].cbBuffer   = 0u;
    bufs[1].BufferType = SECBUFFER_EMPTY;
    bufs[1].pvBuffer   = (void*)0;

    bufs[2].cbBuffer   = 0u;
    bufs[2].BufferType = SECBUFFER_EMPTY;
    bufs[2].pvBuffer   = (void*)0;

    bufs[3].cbBuffer   = 0u;
    bufs[3].BufferType = SECBUFFER_EMPTY;
    bufs[3].pvBuffer   = (void*)0;

    ILLVM_SEC_BUFFER_DESC desc;
    desc.ulVersion = SECBUFFER_VERSION;
    desc.cBuffers  = 4u;
    desc.pBuffers  = bufs;

    SECURITY_STATUS st = g_sec.DecryptMessage(&c->hCtx, &desc, 0u, (ULONG*)0);
    if (st == SEC_E_INCOMPLETE_MESSAGE) {
        return 1;
    }

    ULONG extraLen = 0u;
    ILLVM_SEC_BUFFER* dataBuf = (ILLVM_SEC_BUFFER*)0;
    for (int i = 0; i < 4; i++) {
        if (bufs[i].BufferType == SECBUFFER_DATA && dataBuf == (ILLVM_SEC_BUFFER*)0) {
            dataBuf = &bufs[i];
        } else if (bufs[i].BufferType == SECBUFFER_EXTRA) {
            extraLen = bufs[i].cbBuffer;
        }
    }

    int32_t consumed = (extraLen <= (ULONG)count) ? (count - (int32_t)extraLen) : count;

    if (st == SEC_I_CONTEXT_EXPIRED) {
        if (outConsumed) *outConsumed = consumed;
        return 2;
    }

    if (st == SEC_E_OK || st == SEC_I_RENEGOTIATE) {
        if (dataBuf != (ILLVM_SEC_BUFFER*)0 && dataBuf->cbBuffer > 0u) {
            if ((int32_t)dataBuf->cbBuffer > outPlain->length) {
                return -2;
            }
            tls_copy_mem((BYTE*)(outPlain + 1), dataBuf->pvBuffer, (size_t)dataBuf->cbBuffer);
            if (outCount) {
                *outCount = (int32_t)dataBuf->cbBuffer;
            }
        }
        if (outConsumed) {
            *outConsumed = consumed;
        }
        return 0;
    }

    return (st < 0) ? (int32_t)st : -1;
}

int32_t illvm_tls_get_protocol(int64_t ctx) {
    if (ctx == 0 || !tls_ensure_init()) return 0;

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext) return 0;

    ILLVM_CONNECTION_INFO info;
    tls_zero_mem(&info, sizeof(info));
    SECURITY_STATUS st = g_sec.QueryContextAttributesW(&c->hCtx, SECPKG_ATTR_CONNECTION_INFO, &info);
    if (st != SEC_E_OK) {
        return 0;
    }
    return (int32_t)info.dwProtocol;
}

int32_t illvm_tls_remote_cert_size(int64_t ctx) {
    if (ctx == 0 || !tls_ensure_init()) return -1;
    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext) return -1;
    const ILLVM_TLS_CERT_CONTEXT* cert = (const ILLVM_TLS_CERT_CONTEXT*)0;
    SECURITY_STATUS st = g_sec.QueryContextAttributesW(&c->hCtx, SECPKG_ATTR_REMOTE_CERT_CONTEXT, &cert);
    if (st != SEC_E_OK || !cert) {
        return 0;
    }
    int32_t len = (int32_t)cert->cbCertEncoded;
    tls_free_cert_context(cert);
    return len;
}

int32_t illvm_tls_export_remote_cert(int64_t ctx, IllvmArray* outDer) {
    if (ctx == 0 || !tls_ensure_init()) return -1;
    if (!outDer) return -2;
    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext) return -1;
    const ILLVM_TLS_CERT_CONTEXT* cert = (const ILLVM_TLS_CERT_CONTEXT*)0;
    SECURITY_STATUS st = g_sec.QueryContextAttributesW(&c->hCtx, SECPKG_ATTR_REMOTE_CERT_CONTEXT, &cert);
    if (st != SEC_E_OK || !cert) {
        return 0;
    }
    int32_t len = (int32_t)cert->cbCertEncoded;
    if (len <= 0 || !cert->pbCertEncoded) {
        tls_free_cert_context(cert);
        return 0;
    }
    if (outDer->length < len) {
        tls_free_cert_context(cert);
        return -2;
    }
    tls_copy_mem((BYTE*)(outDer + 1), cert->pbCertEncoded, (size_t)len);
    tls_free_cert_context(cert);
    return len;
}

void illvm_tls_destroy(int64_t ctx) {
    if (ctx == 0) return;

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (c->hasContext) {
        if (g_sec.ApplyControlToken) {
            DWORD shutType = SCHANNEL_SHUTDOWN;
            ILLVM_SEC_BUFFER shutBuf;
            shutBuf.cbBuffer   = sizeof(shutType);
            shutBuf.BufferType = SECBUFFER_TOKEN;
            shutBuf.pvBuffer   = &shutType;

            ILLVM_SEC_BUFFER_DESC shutDesc;
            shutDesc.ulVersion = SECBUFFER_VERSION;
            shutDesc.cBuffers  = 1u;
            shutDesc.pBuffers  = &shutBuf;

            g_sec.ApplyControlToken(&c->hCtx, &shutDesc);
        }
        if (g_sec.DeleteSecurityContext) {
            g_sec.DeleteSecurityContext(&c->hCtx);
        }
        c->hasContext = 0;
    }
    if (c->hasCred) {
        if (g_sec.FreeCredentialsHandle) {
            g_sec.FreeCredentialsHandle(&c->hCred);
        }
        c->hasCred = 0;
    }
    if (c->decryptScratch) {
        illvm_pal_free(c->decryptScratch);
        c->decryptScratch = (BYTE*)0;
        c->decryptScratchCap = 0u;
    }
    if (c->alpnBuf) {
        illvm_pal_free(c->alpnBuf);
        c->alpnBuf = (BYTE*)0;
        c->alpnBufLen = 0u;
    }
    illvm_pal_free(c);
}

int32_t illvm_tls_set_alpn(int64_t ctx, IllvmArray* alpnWireList) {
    if (ctx == 0 || !alpnWireList || alpnWireList->length <= 0) return 0;
    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    uint32_t listLen = (uint32_t)alpnWireList->length;
    uint32_t entrySize = 4u + 2u + listLen;
    uint32_t totalSize = 4u + entrySize;
    BYTE* buf = (BYTE*)illvm_pal_alloc((size_t)totalSize);
    if (!buf) return 0;
    *(uint32_t*)(buf + 0) = entrySize;
    *(uint32_t*)(buf + 4) = SEC_ALPN_EXT_ALPN;
    *(uint16_t*)(buf + 8) = (uint16_t)listLen;
    tls_copy_mem(buf + 10, (const BYTE*)(alpnWireList + 1), (size_t)listLen);
    if (c->alpnBuf) illvm_pal_free(c->alpnBuf);
    c->alpnBuf = buf;
    c->alpnBufLen = totalSize;
    return 1;
}

IllvmString* illvm_tls_get_alpn(int64_t ctx) {
    if (ctx == 0 || !tls_ensure_init()) return illvm_string_alloc(0);
    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasContext) return illvm_string_alloc(0);
    typedef struct _ILLVM_SEC_ALPN_RESULT {
        uint32_t ProtoNegoStatus;
        uint32_t ProtoNegoExt;
        uint8_t  ProtocolIdSize;
        uint8_t  ProtocolId[255];
    } ILLVM_SEC_ALPN_RESULT;
    ILLVM_SEC_ALPN_RESULT res;
    tls_zero_mem(&res, sizeof(res));
    SECURITY_STATUS st = g_sec.QueryContextAttributesW(&c->hCtx, SECPKG_ATTR_APPLICATION_PROTOCOL, &res);
    if (st != SEC_E_OK || res.ProtoNegoStatus != SEC_ALPN_STATUS_SUCCESS || res.ProtocolIdSize == 0u) {
        return illvm_string_alloc(0);
    }
    WCHAR wbuf[256];
    for (uint32_t i = 0; i < res.ProtocolIdSize; i++) wbuf[i] = (WCHAR)res.ProtocolId[i];
    return illvm_string_from_utf16(wbuf, (int32_t)res.ProtocolIdSize);
}

#define ASC_REQ_SEQUENCE_DETECT   0x00000008u
#define ASC_REQ_REPLAY_DETECT     0x00000004u
#define ASC_REQ_CONFIDENTIALITY   0x00000010u
#define ASC_REQ_ALLOCATE_MEMORY   0x00000100u
#define ASC_REQ_STREAM            0x00010000u
#define ASC_REQ_MUTUAL_AUTH       0x00000002u

static int64_t tls_server_create_impl(int64_t certContextHandle, int32_t requireClientCert, uint32_t enabledProtocols, int32_t checkRevocation) {
    if (certContextHandle == 0 || !tls_ensure_init() || !g_sec.AcceptSecurityContext) return 0;

    static const WCHAR kUnispNameW[] = {
        'M','i','c','r','o','s','o','f','t',' ',
        'U','n','i','f','i','e','d',' ',
        'S','e','c','u','r','i','t','y',' ',
        'P','r','o','t','o','c','o','l',' ',
        'P','r','o','v','i','d','e','r', 0
    };

    IllvmTlsContext* ctx = (IllvmTlsContext*)illvm_pal_alloc_zero(sizeof(IllvmTlsContext));
    if (!ctx) return 0;

    void* certPtr = (void*)(uintptr_t)certContextHandle;
    ILLVM_SCHANNEL_CRED cred;
    tls_zero_mem(&cred, sizeof(cred));
    cred.dwVersion = SCHANNEL_CRED_VERSION;
    cred.cCreds = 1u;
    cred.paCred = &certPtr;
    cred.grbitEnabledProtocols = tls_map_protocols(enabledProtocols, 1);
    cred.dwFlags = SCH_USE_STRONG_CRYPTO | (requireClientCert != 0 ? 0u : SCH_CRED_NO_DEFAULT_CREDS);
    if (checkRevocation != 0) {
        cred.dwFlags |= SCH_CRED_REVOCATION_CHECK_END_CERT | SCH_CRED_REVOCATION_CHECK_CHAIN;
    }

    ILLVM_TIMESTAMP expiry;
    tls_zero_mem(&expiry, sizeof(expiry));

    SECURITY_STATUS st = g_sec.AcquireCredentialsHandleW(
        (const WCHAR*)0,
        kUnispNameW,
        SECPKG_CRED_INBOUND,
        (void*)0,
        &cred,
        (void*)0,
        (void*)0,
        &ctx->hCred,
        &expiry);

    if (st != SEC_E_OK) {
        illvm_pal_free(ctx);
        return 0;
    }

    ctx->hasCred = 1;
    return (int64_t)(uintptr_t)ctx;
}


int64_t illvm_tls_server_create(int64_t certContextHandle, int32_t requireClientCert) {
    return tls_server_create_impl(certContextHandle, requireClientCert, 0u, 0);
}

int64_t illvm_tls_server_create_ex(int64_t certContextHandle, int32_t requireClientCert, uint32_t enabledProtocols, int32_t checkRevocation) {
    return tls_server_create_impl(certContextHandle, requireClientCert, enabledProtocols, checkRevocation);
}

int32_t illvm_tls_server_handshake_step(
    int64_t ctx,
    int32_t requireClientCert,
    IllvmArray* inBufArr,
    int32_t inOffset,
    int32_t inCount,
    IllvmArray* outBufArr,
    int32_t* outCount,
    int32_t* outExtraCount)
{
    if (outCount) *outCount = 0;
    if (outExtraCount) *outExtraCount = 0;
    if (ctx == 0 || !tls_ensure_init() || !g_sec.AcceptSecurityContext) return -1;

    IllvmTlsContext* c = (IllvmTlsContext*)(uintptr_t)ctx;
    if (!c->hasCred) return -1;

    const BYTE* inBytes = (inBufArr && inCount > 0)
        ? ((const BYTE*)inBufArr + sizeof(IllvmArray) + inOffset)
        : (const BYTE*)0;

    ILLVM_SEC_BUFFER inBufs[2];
    inBufs[0].cbBuffer   = (inBytes && inCount > 0) ? (ULONG)inCount : 0u;
    inBufs[0].BufferType = SECBUFFER_TOKEN;
    inBufs[0].pvBuffer   = (void*)inBytes;
    inBufs[1].cbBuffer   = 0u;
    inBufs[1].BufferType = SECBUFFER_EMPTY;
    inBufs[1].pvBuffer   = (void*)0;

    ILLVM_SEC_BUFFER_DESC inDesc;
    inDesc.ulVersion = SECBUFFER_VERSION;
    inDesc.cBuffers  = 2u;
    inDesc.pBuffers  = inBufs;

    ILLVM_SEC_BUFFER outSecBuf;
    outSecBuf.cbBuffer   = 0u;
    outSecBuf.BufferType = SECBUFFER_TOKEN;
    outSecBuf.pvBuffer   = (void*)0;

    ILLVM_SEC_BUFFER_DESC outDesc;
    outDesc.ulVersion = SECBUFFER_VERSION;
    outDesc.cBuffers  = 1u;
    outDesc.pBuffers  = &outSecBuf;

    ULONG reqFlags = ASC_REQ_SEQUENCE_DETECT | ASC_REQ_REPLAY_DETECT |
                     ASC_REQ_CONFIDENTIALITY | ASC_REQ_ALLOCATE_MEMORY | ASC_REQ_STREAM;
    if (requireClientCert != 0) reqFlags |= ASC_REQ_MUTUAL_AUTH;

    ULONG sspiAttrs = 0u;
    ILLVM_TIMESTAMP expiry;
    tls_zero_mem(&expiry, sizeof(expiry));

    SECURITY_STATUS st = g_sec.AcceptSecurityContext(
        &c->hCred,
        c->hasContext ? &c->hCtx : (ILLVM_SEC_HANDLE*)0,
        &inDesc,
        reqFlags,
        SECURITY_NATIVE_DREP,
        &c->hCtx,
        &outDesc,
        &sspiAttrs,
        &expiry);

    if (st == SEC_E_INCOMPLETE_MESSAGE) {
        if (outSecBuf.pvBuffer && g_sec.FreeContextBuffer) {
            g_sec.FreeContextBuffer(outSecBuf.pvBuffer);
        }
        return 2; /* need more data */
    }

    if (st == SEC_E_OK || st == SEC_I_CONTINUE_NEEDED || st == SEC_I_COMPLETE_AND_CONTINUE || st == SEC_I_COMPLETE_NEEDED) {
        c->hasContext = 1;
        if (outSecBuf.pvBuffer && outSecBuf.cbBuffer > 0u) {
            if (outBufArr && outCount) {
                int32_t cap = outBufArr->length;
                int32_t n = (int32_t)outSecBuf.cbBuffer;
                if (n > cap) n = cap;
                tls_copy_mem((BYTE*)outBufArr + sizeof(IllvmArray), outSecBuf.pvBuffer, (size_t)n);
                *outCount = n;
            }
            if (g_sec.FreeContextBuffer) {
                g_sec.FreeContextBuffer(outSecBuf.pvBuffer);
            }
        }
        if (inBufs[1].BufferType == SECBUFFER_EXTRA && outExtraCount) {
            *outExtraCount = (int32_t)inBufs[1].cbBuffer;
        }
        if (st == SEC_E_OK || st == SEC_I_COMPLETE_NEEDED) {
            tls_ensure_stream_sizes(c);
            return 0; /* handshake complete */
        }
        return 1; /* continue */
    }

    if (outSecBuf.pvBuffer && g_sec.FreeContextBuffer) {
        g_sec.FreeContextBuffer(outSecBuf.pvBuffer);
    }
    return (st < 0) ? (int32_t)st : -1;
}
