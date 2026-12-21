/*
 * Win32 平台抽象层 - ECDSA 数字签名与 ECDH 密钥协商（Win32 CNG bcrypt.dll 按需动态加载，零 CRT、零额外链接库）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"

typedef int32_t       NTSTATUS;
typedef uint32_t      ULONG;
typedef wchar_t       WCHAR;
typedef const WCHAR*  LPCWSTR;
typedef void*         HMODULE;
typedef void*         BCRYPT_ALG_HANDLE;
typedef void*         BCRYPT_KEY_HANDLE;
typedef void*         BCRYPT_SECRET_HANDLE;

#define STATUS_SUCCESS              ((NTSTATUS)0x00000000L)

#define BCRYPTBUFFER_VERSION        0UL
#define KDF_HASH_ALGORITHM          0x0UL
#define KDF_SECRET_PREPEND          0x1UL
#define KDF_SECRET_APPEND           0x2UL

/* ECC algorithm kind constants matching ECDsa.cs */
#define ILLVM_ECC_KIND_ECDSA        0
#define ILLVM_ECC_KIND_ECDH         1

/* ECC curve IDs matching ECDsa.cs */
#define ILLVM_ECC_CURVE_P256        0
#define ILLVM_ECC_CURVE_P384        1
#define ILLVM_ECC_CURVE_P521        2

/* Hash algorithm IDs matching ECDsa.cs */
#define ILLVM_ECC_HASH_MD5          0
#define ILLVM_ECC_HASH_SHA1         1
#define ILLVM_ECC_HASH_SHA256       2
#define ILLVM_ECC_HASH_SHA384       3
#define ILLVM_ECC_HASH_SHA512       4

typedef struct _ILLVM_BCryptBuffer {
    ULONG cbBuffer;
    ULONG BufferType;
    void* pvBuffer;
} ILLVM_BCryptBuffer;

typedef struct _ILLVM_BCryptBufferDesc {
    ULONG               ulVersion;
    ULONG               cBuffers;
    ILLVM_BCryptBuffer* pBuffers;
} ILLVM_BCryptBufferDesc;

typedef NTSTATUS (__stdcall *PFN_BCryptOpenAlgorithmProvider)(
    BCRYPT_ALG_HANDLE* phAlgorithm,
    LPCWSTR pszAlgId,
    LPCWSTR pszImplementation,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptCloseAlgorithmProvider)(
    BCRYPT_ALG_HANDLE hAlgorithm,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptGenerateKeyPair)(
    BCRYPT_ALG_HANDLE hAlgorithm,
    BCRYPT_KEY_HANDLE* phKey,
    ULONG dwLength,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptFinalizeKeyPair)(
    BCRYPT_KEY_HANDLE hKey,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptDestroyKey)(
    BCRYPT_KEY_HANDLE hKey);

typedef NTSTATUS (__stdcall *PFN_BCryptSignHash)(
    BCRYPT_KEY_HANDLE hKey,
    void* pPaddingInfo,
    uint8_t* pbInput,
    ULONG cbInput,
    uint8_t* pbOutput,
    ULONG cbOutput,
    ULONG* pcbResult,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptVerifySignature)(
    BCRYPT_KEY_HANDLE hKey,
    void* pPaddingInfo,
    uint8_t* pbHash,
    ULONG cbHash,
    uint8_t* pbSignature,
    ULONG cbSignature,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptExportKey)(
    BCRYPT_KEY_HANDLE hKey,
    BCRYPT_KEY_HANDLE hExportKey,
    LPCWSTR pszBlobType,
    uint8_t* pbOutput,
    ULONG cbOutput,
    ULONG* pcbResult,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptImportKeyPair)(
    BCRYPT_ALG_HANDLE hAlgorithm,
    BCRYPT_KEY_HANDLE hImportKey,
    LPCWSTR pszBlobType,
    BCRYPT_KEY_HANDLE* phKey,
    uint8_t* pbInput,
    ULONG cbInput,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptSecretAgreement)(
    BCRYPT_KEY_HANDLE hPrivKey,
    BCRYPT_KEY_HANDLE hPubKey,
    BCRYPT_SECRET_HANDLE* phAgreedSecret,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptDeriveKey)(
    BCRYPT_SECRET_HANDLE hSharedSecret,
    LPCWSTR pwszKDF,
    ILLVM_BCryptBufferDesc* pParameterList,
    uint8_t* pbDerivedKey,
    ULONG cbDerivedKey,
    ULONG* pcbResult,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptDestroySecret)(
    BCRYPT_SECRET_HANDLE hSecret);

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

static PFN_BCryptOpenAlgorithmProvider  g_pBCryptOpenAlgorithmProvider  = (PFN_BCryptOpenAlgorithmProvider)0;
static PFN_BCryptCloseAlgorithmProvider g_pBCryptCloseAlgorithmProvider = (PFN_BCryptCloseAlgorithmProvider)0;
static PFN_BCryptGenerateKeyPair        g_pBCryptGenerateKeyPair        = (PFN_BCryptGenerateKeyPair)0;
static PFN_BCryptFinalizeKeyPair        g_pBCryptFinalizeKeyPair        = (PFN_BCryptFinalizeKeyPair)0;
static PFN_BCryptDestroyKey             g_pBCryptDestroyKey             = (PFN_BCryptDestroyKey)0;
static PFN_BCryptSignHash               g_pBCryptSignHash               = (PFN_BCryptSignHash)0;
static PFN_BCryptVerifySignature        g_pBCryptVerifySignature        = (PFN_BCryptVerifySignature)0;
static PFN_BCryptExportKey              g_pBCryptExportKey              = (PFN_BCryptExportKey)0;
static PFN_BCryptImportKeyPair          g_pBCryptImportKeyPair          = (PFN_BCryptImportKeyPair)0;
static PFN_BCryptSecretAgreement        g_pBCryptSecretAgreement        = (PFN_BCryptSecretAgreement)0;
static PFN_BCryptDeriveKey              g_pBCryptDeriveKey              = (PFN_BCryptDeriveKey)0;
static PFN_BCryptDestroySecret          g_pBCryptDestroySecret          = (PFN_BCryptDestroySecret)0;

static BCRYPT_ALG_HANDLE                g_ecc_alg_handles[2][3]         = {
    { (BCRYPT_ALG_HANDLE)0, (BCRYPT_ALG_HANDLE)0, (BCRYPT_ALG_HANDLE)0 },
    { (BCRYPT_ALG_HANDLE)0, (BCRYPT_ALG_HANDLE)0, (BCRYPT_ALG_HANDLE)0 }
};
static volatile int32_t                 g_ecc_procs_loaded              = 0;

static int32_t ecc_ensure_procs(void) {
    if (__atomic_load_n(&g_ecc_procs_loaded, __ATOMIC_ACQUIRE) != 0) {
        return 1;
    }

    HMODULE mod = LoadLibraryA("bcrypt.dll");
    if (!mod) return 0;

    PFN_BCryptOpenAlgorithmProvider  pOpen    = (PFN_BCryptOpenAlgorithmProvider)GetProcAddress(mod, "BCryptOpenAlgorithmProvider");
    PFN_BCryptCloseAlgorithmProvider pClose   = (PFN_BCryptCloseAlgorithmProvider)GetProcAddress(mod, "BCryptCloseAlgorithmProvider");
    PFN_BCryptGenerateKeyPair        pGen     = (PFN_BCryptGenerateKeyPair)GetProcAddress(mod, "BCryptGenerateKeyPair");
    PFN_BCryptFinalizeKeyPair        pFin     = (PFN_BCryptFinalizeKeyPair)GetProcAddress(mod, "BCryptFinalizeKeyPair");
    PFN_BCryptDestroyKey             pDest    = (PFN_BCryptDestroyKey)GetProcAddress(mod, "BCryptDestroyKey");
    PFN_BCryptSignHash               pSign    = (PFN_BCryptSignHash)GetProcAddress(mod, "BCryptSignHash");
    PFN_BCryptVerifySignature        pVerify  = (PFN_BCryptVerifySignature)GetProcAddress(mod, "BCryptVerifySignature");
    PFN_BCryptExportKey              pExport  = (PFN_BCryptExportKey)GetProcAddress(mod, "BCryptExportKey");
    PFN_BCryptImportKeyPair          pImport  = (PFN_BCryptImportKeyPair)GetProcAddress(mod, "BCryptImportKeyPair");
    PFN_BCryptSecretAgreement        pAgree   = (PFN_BCryptSecretAgreement)GetProcAddress(mod, "BCryptSecretAgreement");
    PFN_BCryptDeriveKey              pDerive  = (PFN_BCryptDeriveKey)GetProcAddress(mod, "BCryptDeriveKey");
    PFN_BCryptDestroySecret          pDestSec = (PFN_BCryptDestroySecret)GetProcAddress(mod, "BCryptDestroySecret");

    if (!pOpen || !pClose || !pGen || !pFin || !pDest ||
        !pSign || !pVerify || !pExport || !pImport ||
        !pAgree || !pDerive || !pDestSec) {
        return 0;
    }

    g_pBCryptOpenAlgorithmProvider  = pOpen;
    g_pBCryptCloseAlgorithmProvider = pClose;
    g_pBCryptGenerateKeyPair        = pGen;
    g_pBCryptFinalizeKeyPair        = pFin;
    g_pBCryptDestroyKey             = pDest;
    g_pBCryptSignHash               = pSign;
    g_pBCryptVerifySignature        = pVerify;
    g_pBCryptExportKey              = pExport;
    g_pBCryptImportKeyPair          = pImport;
    g_pBCryptSecretAgreement        = pAgree;
    g_pBCryptDeriveKey              = pDerive;
    g_pBCryptDestroySecret          = pDestSec;

    __atomic_store_n(&g_ecc_procs_loaded, 1, __ATOMIC_RELEASE);
    return 1;
}

static LPCWSTR ecc_alg_name(int32_t kind, int32_t curve_id) {
    if (kind == ILLVM_ECC_KIND_ECDSA) {
        switch (curve_id) {
            case ILLVM_ECC_CURVE_P256: return L"ECDSA_P256";
            case ILLVM_ECC_CURVE_P384: return L"ECDSA_P384";
            case ILLVM_ECC_CURVE_P521: return L"ECDSA_P521";
            default:                   return (LPCWSTR)0;
        }
    }
    if (kind == ILLVM_ECC_KIND_ECDH) {
        switch (curve_id) {
            case ILLVM_ECC_CURVE_P256: return L"ECDH_P256";
            case ILLVM_ECC_CURVE_P384: return L"ECDH_P384";
            case ILLVM_ECC_CURVE_P521: return L"ECDH_P521";
            default:                   return (LPCWSTR)0;
        }
    }
    return (LPCWSTR)0;
}

static ULONG ecc_curve_bit_length(int32_t curve_id) {
    switch (curve_id) {
        case ILLVM_ECC_CURVE_P256: return 256UL;
        case ILLVM_ECC_CURVE_P384: return 384UL;
        case ILLVM_ECC_CURVE_P521: return 521UL;
        default:                   return 0UL;
    }
}

static BCRYPT_ALG_HANDLE ecc_get_alg_handle(int32_t kind, int32_t curve_id) {
    if ((kind != ILLVM_ECC_KIND_ECDSA && kind != ILLVM_ECC_KIND_ECDH) ||
        curve_id < ILLVM_ECC_CURVE_P256 || curve_id > ILLVM_ECC_CURVE_P521) {
        return (BCRYPT_ALG_HANDLE)0;
    }
    if (!ecc_ensure_procs()) return (BCRYPT_ALG_HANDLE)0;

    BCRYPT_ALG_HANDLE existing = __atomic_load_n(&g_ecc_alg_handles[kind][curve_id], __ATOMIC_ACQUIRE);
    if (existing) return existing;

    LPCWSTR alg_name = ecc_alg_name(kind, curve_id);
    if (!alg_name) return (BCRYPT_ALG_HANDLE)0;

    BCRYPT_ALG_HANDLE hAlg = (BCRYPT_ALG_HANDLE)0;
    NTSTATUS st = g_pBCryptOpenAlgorithmProvider(&hAlg, alg_name, (LPCWSTR)0, 0);
    if (st != STATUS_SUCCESS || !hAlg) return (BCRYPT_ALG_HANDLE)0;

    BCRYPT_ALG_HANDLE expected = (BCRYPT_ALG_HANDLE)0;
    if (!__atomic_compare_exchange_n(&g_ecc_alg_handles[kind][curve_id], &expected, hAlg, 0, __ATOMIC_RELEASE, __ATOMIC_ACQUIRE)) {
        g_pBCryptCloseAlgorithmProvider(hAlg, 0);
        return expected;
    }
    return hAlg;
}

static int32_t ecc_hash_alg_info(int32_t hash_alg_id, LPCWSTR* out_name, ULONG* out_byte_len) {
    switch (hash_alg_id) {
        case ILLVM_ECC_HASH_MD5:
            *out_name = L"MD5";
            *out_byte_len = (ULONG)(4 * sizeof(WCHAR));
            return 1;
        case ILLVM_ECC_HASH_SHA1:
            *out_name = L"SHA1";
            *out_byte_len = (ULONG)(5 * sizeof(WCHAR));
            return 1;
        case ILLVM_ECC_HASH_SHA256:
            *out_name = L"SHA256";
            *out_byte_len = (ULONG)(7 * sizeof(WCHAR));
            return 1;
        case ILLVM_ECC_HASH_SHA384:
            *out_name = L"SHA384";
            *out_byte_len = (ULONG)(7 * sizeof(WCHAR));
            return 1;
        case ILLVM_ECC_HASH_SHA512:
            *out_name = L"SHA512";
            *out_byte_len = (ULONG)(7 * sizeof(WCHAR));
            return 1;
        default:
            return 0;
    }
}

int64_t illvm_ecc_generate_key(int32_t kind, int32_t curve_id) {
    ULONG bit_len = ecc_curve_bit_length(curve_id);
    if (bit_len == 0UL) return 0;

    BCRYPT_ALG_HANDLE hAlg = ecc_get_alg_handle(kind, curve_id);
    if (!hAlg) return 0;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)0;
    NTSTATUS st = g_pBCryptGenerateKeyPair(hAlg, &hKey, bit_len, 0);
    if (st != STATUS_SUCCESS || !hKey) return 0;

    st = g_pBCryptFinalizeKeyPair(hKey, 0);
    if (st != STATUS_SUCCESS) {
        g_pBCryptDestroyKey(hKey);
        return 0;
    }

    return (int64_t)(uintptr_t)hKey;
}

void illvm_ecc_destroy_key(int64_t key_handle) {
    if (key_handle == 0) return;
    PFN_BCryptDestroyKey pDest = g_pBCryptDestroyKey;
    if (pDest) {
        pDest((BCRYPT_KEY_HANDLE)(uintptr_t)key_handle);
    }
}

int32_t illvm_ecdsa_sign_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* out_sig) {
    if (key_handle == 0 || !hash || hash->length <= 0) return -1;
    if (!ecc_ensure_procs()) return -1;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* hash_ptr = (uint8_t*)(hash + 1);
    ULONG hash_len = (ULONG)hash->length;
    uint8_t* sig_ptr = out_sig ? (uint8_t*)(out_sig + 1) : (uint8_t*)0;
    ULONG sig_cap = (out_sig && out_sig->length > 0) ? (ULONG)out_sig->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptSignHash(
        hKey, (void*)0,
        hash_ptr, hash_len,
        sig_ptr, sig_cap,
        &result_len, 0);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int32_t illvm_ecdsa_verify_hash(int64_t key_handle, IllvmArray* hash, IllvmArray* signature) {
    if (key_handle == 0 || !hash || hash->length <= 0 || !signature || signature->length <= 0) {
        return 0;
    }
    if (!ecc_ensure_procs()) return 0;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* hash_ptr = (uint8_t*)(hash + 1);
    ULONG hash_len = (ULONG)hash->length;
    uint8_t* sig_ptr = (uint8_t*)(signature + 1);
    ULONG sig_len = (ULONG)signature->length;

    NTSTATUS st = g_pBCryptVerifySignature(
        hKey, (void*)0,
        hash_ptr, hash_len,
        sig_ptr, sig_len,
        0);
    return st == STATUS_SUCCESS ? 1 : 0;
}

int32_t illvm_ecc_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) {
    if (key_handle == 0) return -1;
    if (!ecc_ensure_procs()) return -1;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    LPCWSTR blob_type = include_private ? L"ECCPRIVATEBLOB" : L"ECCPUBLICBLOB";
    uint8_t* out_ptr = out_blob ? (uint8_t*)(out_blob + 1) : (uint8_t*)0;
    ULONG out_cap = (out_blob && out_blob->length > 0) ? (ULONG)out_blob->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptExportKey(
        hKey, (BCRYPT_KEY_HANDLE)0, blob_type,
        out_ptr, out_cap, &result_len, 0);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int64_t illvm_ecc_import_blob(int32_t kind, int32_t curve_id, IllvmArray* blob, int32_t is_private) {
    if (!blob || blob->length < 8) return 0;

    BCRYPT_ALG_HANDLE hAlg = ecc_get_alg_handle(kind, curve_id);
    if (!hAlg) return 0;

    LPCWSTR blob_type = is_private ? L"ECCPRIVATEBLOB" : L"ECCPUBLICBLOB";
    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)0;
    uint8_t* in_ptr = (uint8_t*)(blob + 1);
    ULONG in_len = (ULONG)blob->length;

    NTSTATUS st = g_pBCryptImportKeyPair(
        hAlg, (BCRYPT_KEY_HANDLE)0, blob_type,
        &hKey, in_ptr, in_len, 0);
    if (st != STATUS_SUCCESS || !hKey) return 0;
    return (int64_t)(uintptr_t)hKey;
}

int32_t illvm_ecdh_derive_key_from_hash(
    int64_t priv_key_handle,
    int64_t pub_key_handle,
    int32_t hash_alg_id,
    IllvmArray* secret_prepend,
    IllvmArray* secret_append,
    IllvmArray* out_key) {
    if (priv_key_handle == 0 || pub_key_handle == 0) return -1;
    if (!ecc_ensure_procs()) return -1;

    LPCWSTR alg_name = (LPCWSTR)0;
    ULONG alg_name_bytes = 0;
    if (!ecc_hash_alg_info(hash_alg_id, &alg_name, &alg_name_bytes)) return -1;

    BCRYPT_KEY_HANDLE hPriv = (BCRYPT_KEY_HANDLE)(uintptr_t)priv_key_handle;
    BCRYPT_KEY_HANDLE hPub  = (BCRYPT_KEY_HANDLE)(uintptr_t)pub_key_handle;
    BCRYPT_SECRET_HANDLE hSecret = (BCRYPT_SECRET_HANDLE)0;

    NTSTATUS st = g_pBCryptSecretAgreement(hPriv, hPub, &hSecret, 0);
    if (st != STATUS_SUCCESS || !hSecret) return -1;

    ILLVM_BCryptBuffer buffers[3];
    ULONG count = 0;

    buffers[count].cbBuffer = alg_name_bytes;
    buffers[count].BufferType = KDF_HASH_ALGORITHM;
    buffers[count].pvBuffer = (void*)(uintptr_t)alg_name;
    count++;

    if (secret_prepend && secret_prepend->length > 0) {
        buffers[count].cbBuffer = (ULONG)secret_prepend->length;
        buffers[count].BufferType = KDF_SECRET_PREPEND;
        buffers[count].pvBuffer = (void*)(secret_prepend + 1);
        count++;
    }

    if (secret_append && secret_append->length > 0) {
        buffers[count].cbBuffer = (ULONG)secret_append->length;
        buffers[count].BufferType = KDF_SECRET_APPEND;
        buffers[count].pvBuffer = (void*)(secret_append + 1);
        count++;
    }

    ILLVM_BCryptBufferDesc desc;
    desc.ulVersion = BCRYPTBUFFER_VERSION;
    desc.cBuffers = count;
    desc.pBuffers = buffers;

    uint8_t* out_ptr = out_key ? (uint8_t*)(out_key + 1) : (uint8_t*)0;
    ULONG out_cap = (out_key && out_key->length > 0) ? (ULONG)out_key->length : 0;
    ULONG result_len = 0;

    st = g_pBCryptDeriveKey(hSecret, L"HASH", &desc, out_ptr, out_cap, &result_len, 0);
    g_pBCryptDestroySecret(hSecret);

    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}
