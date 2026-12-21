/*
 * Win32 平台抽象层 - RSA 非对称加密与数字签名（Win32 CNG bcrypt.dll 按需动态加载，零 CRT、零额外链接库）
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

#define STATUS_SUCCESS              ((NTSTATUS)0x00000000L)

#define BCRYPT_PAD_NONE             0x00000001UL
#define BCRYPT_PAD_PKCS1            0x00000002UL
#define BCRYPT_PAD_OAEP             0x00000004UL
#define BCRYPT_PAD_PSS              0x00000008UL

/* Padding mode constants matching RSA.cs */
#define ILLVM_RSA_ENC_PAD_PKCS1      0
#define ILLVM_RSA_ENC_PAD_OAEP_SHA1  1
#define ILLVM_RSA_ENC_PAD_OAEP_SHA256 2
#define ILLVM_RSA_ENC_PAD_OAEP_SHA384 3
#define ILLVM_RSA_ENC_PAD_OAEP_SHA512 4

#define ILLVM_RSA_SIG_PAD_PKCS1      0
#define ILLVM_RSA_SIG_PAD_PSS        1

#define ILLVM_RSA_HASH_MD5           0
#define ILLVM_RSA_HASH_SHA1          1
#define ILLVM_RSA_HASH_SHA256        2
#define ILLVM_RSA_HASH_SHA384        3
#define ILLVM_RSA_HASH_SHA512        4

#define ILLVM_RSA_BLOB_PUBLIC        0
#define ILLVM_RSA_BLOB_PRIVATE       1
#define ILLVM_RSA_BLOB_FULLPRIVATE   2

typedef struct _ILLVM_BCRYPT_PKCS1_PADDING_INFO {
    LPCWSTR pszAlgId;
} ILLVM_BCRYPT_PKCS1_PADDING_INFO;

typedef struct _ILLVM_BCRYPT_OAEP_PADDING_INFO {
    LPCWSTR  pszAlgId;
    uint8_t* pbLabel;
    ULONG    cbLabel;
} ILLVM_BCRYPT_OAEP_PADDING_INFO;

typedef struct _ILLVM_BCRYPT_PSS_PADDING_INFO {
    LPCWSTR pszAlgId;
    ULONG   cbSalt;
} ILLVM_BCRYPT_PSS_PADDING_INFO;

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

typedef NTSTATUS (__stdcall *PFN_BCryptEncrypt)(
    BCRYPT_KEY_HANDLE hKey,
    uint8_t* pbInput,
    ULONG cbInput,
    void* pPaddingInfo,
    uint8_t* pbIV,
    ULONG cbIV,
    uint8_t* pbOutput,
    ULONG cbOutput,
    ULONG* pcbResult,
    ULONG dwFlags);

typedef NTSTATUS (__stdcall *PFN_BCryptDecrypt)(
    BCRYPT_KEY_HANDLE hKey,
    uint8_t* pbInput,
    ULONG cbInput,
    void* pPaddingInfo,
    uint8_t* pbIV,
    ULONG cbIV,
    uint8_t* pbOutput,
    ULONG cbOutput,
    ULONG* pcbResult,
    ULONG dwFlags);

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

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

static PFN_BCryptOpenAlgorithmProvider  g_pBCryptOpenAlgorithmProvider  = (PFN_BCryptOpenAlgorithmProvider)0;
static PFN_BCryptCloseAlgorithmProvider g_pBCryptCloseAlgorithmProvider = (PFN_BCryptCloseAlgorithmProvider)0;
static PFN_BCryptGenerateKeyPair        g_pBCryptGenerateKeyPair        = (PFN_BCryptGenerateKeyPair)0;
static PFN_BCryptFinalizeKeyPair        g_pBCryptFinalizeKeyPair        = (PFN_BCryptFinalizeKeyPair)0;
static PFN_BCryptDestroyKey             g_pBCryptDestroyKey             = (PFN_BCryptDestroyKey)0;
static PFN_BCryptEncrypt                g_pBCryptEncrypt                = (PFN_BCryptEncrypt)0;
static PFN_BCryptDecrypt                g_pBCryptDecrypt                = (PFN_BCryptDecrypt)0;
static PFN_BCryptSignHash               g_pBCryptSignHash               = (PFN_BCryptSignHash)0;
static PFN_BCryptVerifySignature        g_pBCryptVerifySignature        = (PFN_BCryptVerifySignature)0;
static PFN_BCryptExportKey              g_pBCryptExportKey              = (PFN_BCryptExportKey)0;
static PFN_BCryptImportKeyPair          g_pBCryptImportKeyPair          = (PFN_BCryptImportKeyPair)0;

static BCRYPT_ALG_HANDLE                g_rsa_alg_handle                = (BCRYPT_ALG_HANDLE)0;
static volatile int32_t                 g_rsa_init_done                 = 0;

static int32_t rsa_ensure_init(void) {
    if (__atomic_load_n(&g_rsa_init_done, __ATOMIC_ACQUIRE) != 0) {
        return g_rsa_alg_handle != (BCRYPT_ALG_HANDLE)0 ? 1 : 0;
    }

    HMODULE mod = LoadLibraryA("bcrypt.dll");
    if (!mod) return 0;

    PFN_BCryptOpenAlgorithmProvider  pOpen   = (PFN_BCryptOpenAlgorithmProvider)GetProcAddress(mod, "BCryptOpenAlgorithmProvider");
    PFN_BCryptCloseAlgorithmProvider pClose  = (PFN_BCryptCloseAlgorithmProvider)GetProcAddress(mod, "BCryptCloseAlgorithmProvider");
    PFN_BCryptGenerateKeyPair        pGen    = (PFN_BCryptGenerateKeyPair)GetProcAddress(mod, "BCryptGenerateKeyPair");
    PFN_BCryptFinalizeKeyPair        pFin    = (PFN_BCryptFinalizeKeyPair)GetProcAddress(mod, "BCryptFinalizeKeyPair");
    PFN_BCryptDestroyKey             pDest   = (PFN_BCryptDestroyKey)GetProcAddress(mod, "BCryptDestroyKey");
    PFN_BCryptEncrypt                pEnc    = (PFN_BCryptEncrypt)GetProcAddress(mod, "BCryptEncrypt");
    PFN_BCryptDecrypt                pDec    = (PFN_BCryptDecrypt)GetProcAddress(mod, "BCryptDecrypt");
    PFN_BCryptSignHash               pSign   = (PFN_BCryptSignHash)GetProcAddress(mod, "BCryptSignHash");
    PFN_BCryptVerifySignature        pVerify = (PFN_BCryptVerifySignature)GetProcAddress(mod, "BCryptVerifySignature");
    PFN_BCryptExportKey              pExport = (PFN_BCryptExportKey)GetProcAddress(mod, "BCryptExportKey");
    PFN_BCryptImportKeyPair          pImport = (PFN_BCryptImportKeyPair)GetProcAddress(mod, "BCryptImportKeyPair");

    if (!pOpen || !pClose || !pGen || !pFin || !pDest ||
        !pEnc || !pDec || !pSign || !pVerify || !pExport || !pImport) {
        return 0;
    }

    g_pBCryptOpenAlgorithmProvider  = pOpen;
    g_pBCryptCloseAlgorithmProvider = pClose;
    g_pBCryptGenerateKeyPair        = pGen;
    g_pBCryptFinalizeKeyPair        = pFin;
    g_pBCryptDestroyKey             = pDest;
    g_pBCryptEncrypt                = pEnc;
    g_pBCryptDecrypt                = pDec;
    g_pBCryptSignHash               = pSign;
    g_pBCryptVerifySignature        = pVerify;
    g_pBCryptExportKey              = pExport;
    g_pBCryptImportKeyPair          = pImport;

    BCRYPT_ALG_HANDLE existing = __atomic_load_n(&g_rsa_alg_handle, __ATOMIC_ACQUIRE);
    if (!existing) {
        BCRYPT_ALG_HANDLE hAlg = (BCRYPT_ALG_HANDLE)0;
        NTSTATUS st = pOpen(&hAlg, L"RSA", (LPCWSTR)0, 0);
        if (st != STATUS_SUCCESS || !hAlg) return 0;

        BCRYPT_ALG_HANDLE expected = (BCRYPT_ALG_HANDLE)0;
        if (!__atomic_compare_exchange_n(&g_rsa_alg_handle, &expected, hAlg, 0, __ATOMIC_RELEASE, __ATOMIC_ACQUIRE)) {
            pClose(hAlg, 0);
        }
    }

    __atomic_store_n(&g_rsa_init_done, 1, __ATOMIC_RELEASE);
    return 1;
}

static LPCWSTR rsa_hash_alg_name(int32_t hash_alg_id) {
    switch (hash_alg_id) {
        case ILLVM_RSA_HASH_MD5:    return L"MD5";
        case ILLVM_RSA_HASH_SHA1:   return L"SHA1";
        case ILLVM_RSA_HASH_SHA256: return L"SHA256";
        case ILLVM_RSA_HASH_SHA384: return L"SHA384";
        case ILLVM_RSA_HASH_SHA512: return L"SHA512";
        default:                    return (LPCWSTR)0;
    }
}

static int32_t rsa_setup_enc_padding(
    int32_t padding_mode,
    ILLVM_BCRYPT_OAEP_PADDING_INFO* oaep_info,
    void** out_pad_info,
    ULONG* out_flags) {
    switch (padding_mode) {
        case ILLVM_RSA_ENC_PAD_PKCS1:
            *out_pad_info = (void*)0;
            *out_flags = BCRYPT_PAD_PKCS1;
            return 1;
        case ILLVM_RSA_ENC_PAD_OAEP_SHA1:
            oaep_info->pszAlgId = L"SHA1";
            oaep_info->pbLabel = (uint8_t*)0;
            oaep_info->cbLabel = 0;
            *out_pad_info = (void*)oaep_info;
            *out_flags = BCRYPT_PAD_OAEP;
            return 1;
        case ILLVM_RSA_ENC_PAD_OAEP_SHA256:
            oaep_info->pszAlgId = L"SHA256";
            oaep_info->pbLabel = (uint8_t*)0;
            oaep_info->cbLabel = 0;
            *out_pad_info = (void*)oaep_info;
            *out_flags = BCRYPT_PAD_OAEP;
            return 1;
        case ILLVM_RSA_ENC_PAD_OAEP_SHA384:
            oaep_info->pszAlgId = L"SHA384";
            oaep_info->pbLabel = (uint8_t*)0;
            oaep_info->cbLabel = 0;
            *out_pad_info = (void*)oaep_info;
            *out_flags = BCRYPT_PAD_OAEP;
            return 1;
        case ILLVM_RSA_ENC_PAD_OAEP_SHA512:
            oaep_info->pszAlgId = L"SHA512";
            oaep_info->pbLabel = (uint8_t*)0;
            oaep_info->cbLabel = 0;
            *out_pad_info = (void*)oaep_info;
            *out_flags = BCRYPT_PAD_OAEP;
            return 1;
        default:
            return 0;
    }
}

int64_t illvm_rsa_generate_key(int32_t key_size_bits) {
    if (key_size_bits < 512 || key_size_bits > 16384 || (key_size_bits % 64) != 0) {
        return 0;
    }
    if (!rsa_ensure_init()) return 0;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)0;
    NTSTATUS st = g_pBCryptGenerateKeyPair(g_rsa_alg_handle, &hKey, (ULONG)key_size_bits, 0);
    if (st != STATUS_SUCCESS || !hKey) return 0;

    st = g_pBCryptFinalizeKeyPair(hKey, 0);
    if (st != STATUS_SUCCESS) {
        g_pBCryptDestroyKey(hKey);
        return 0;
    }

    return (int64_t)(uintptr_t)hKey;
}

void illvm_rsa_destroy_key(int64_t key_handle) {
    if (key_handle == 0) return;
    PFN_BCryptDestroyKey pDest = g_pBCryptDestroyKey;
    if (pDest) {
        pDest((BCRYPT_KEY_HANDLE)(uintptr_t)key_handle);
    }
}

int32_t illvm_rsa_encrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) {
    if (key_handle == 0 || !data || data->length < 0) return -1;
    if (!rsa_ensure_init()) return -1;

    ILLVM_BCRYPT_OAEP_PADDING_INFO oaep_info;
    void* pad_info = (void*)0;
    ULONG flags = 0;
    if (!rsa_setup_enc_padding(padding_mode, &oaep_info, &pad_info, &flags)) return -1;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* in_ptr = (uint8_t*)(data + 1);
    ULONG in_len = (ULONG)data->length;
    uint8_t* out_ptr = out_buf ? (uint8_t*)(out_buf + 1) : (uint8_t*)0;
    ULONG out_cap = (out_buf && out_buf->length > 0) ? (ULONG)out_buf->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptEncrypt(
        hKey, in_ptr, in_len, pad_info,
        (uint8_t*)0, 0,
        out_ptr, out_cap, &result_len, flags);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int32_t illvm_rsa_decrypt(int64_t key_handle, IllvmArray* data, int32_t padding_mode, IllvmArray* out_buf) {
    if (key_handle == 0 || !data || data->length <= 0) return -1;
    if (!rsa_ensure_init()) return -1;

    ILLVM_BCRYPT_OAEP_PADDING_INFO oaep_info;
    void* pad_info = (void*)0;
    ULONG flags = 0;
    if (!rsa_setup_enc_padding(padding_mode, &oaep_info, &pad_info, &flags)) return -1;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* in_ptr = (uint8_t*)(data + 1);
    ULONG in_len = (ULONG)data->length;
    uint8_t* out_ptr = out_buf ? (uint8_t*)(out_buf + 1) : (uint8_t*)0;
    ULONG out_cap = (out_buf && out_buf->length > 0) ? (ULONG)out_buf->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptDecrypt(
        hKey, in_ptr, in_len, pad_info,
        (uint8_t*)0, 0,
        out_ptr, out_cap, &result_len, flags);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int32_t illvm_rsa_sign_hash(
    int64_t key_handle,
    IllvmArray* hash,
    int32_t hash_alg_id,
    int32_t padding_mode,
    IllvmArray* out_sig) {
    if (key_handle == 0 || !hash || hash->length <= 0) return -1;
    if (!rsa_ensure_init()) return -1;

    LPCWSTR alg_name = rsa_hash_alg_name(hash_alg_id);
    if (!alg_name) return -1;

    ILLVM_BCRYPT_PKCS1_PADDING_INFO pkcs1_info;
    ILLVM_BCRYPT_PSS_PADDING_INFO pss_info;
    void* pad_info = (void*)0;
    ULONG flags = 0;

    if (padding_mode == ILLVM_RSA_SIG_PAD_PKCS1) {
        pkcs1_info.pszAlgId = alg_name;
        pad_info = (void*)&pkcs1_info;
        flags = BCRYPT_PAD_PKCS1;
    } else if (padding_mode == ILLVM_RSA_SIG_PAD_PSS) {
        pss_info.pszAlgId = alg_name;
        pss_info.cbSalt = (ULONG)hash->length;
        pad_info = (void*)&pss_info;
        flags = BCRYPT_PAD_PSS;
    } else {
        return -1;
    }

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* hash_ptr = (uint8_t*)(hash + 1);
    ULONG hash_len = (ULONG)hash->length;
    uint8_t* sig_ptr = out_sig ? (uint8_t*)(out_sig + 1) : (uint8_t*)0;
    ULONG sig_cap = (out_sig && out_sig->length > 0) ? (ULONG)out_sig->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptSignHash(
        hKey, pad_info,
        hash_ptr, hash_len,
        sig_ptr, sig_cap,
        &result_len, flags);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int32_t illvm_rsa_verify_hash(
    int64_t key_handle,
    IllvmArray* hash,
    IllvmArray* signature,
    int32_t hash_alg_id,
    int32_t padding_mode) {
    if (key_handle == 0 || !hash || hash->length <= 0 || !signature || signature->length <= 0) {
        return 0;
    }
    if (!rsa_ensure_init()) return 0;

    LPCWSTR alg_name = rsa_hash_alg_name(hash_alg_id);
    if (!alg_name) return 0;

    ILLVM_BCRYPT_PKCS1_PADDING_INFO pkcs1_info;
    ILLVM_BCRYPT_PSS_PADDING_INFO pss_info;
    void* pad_info = (void*)0;
    ULONG flags = 0;

    if (padding_mode == ILLVM_RSA_SIG_PAD_PKCS1) {
        pkcs1_info.pszAlgId = alg_name;
        pad_info = (void*)&pkcs1_info;
        flags = BCRYPT_PAD_PKCS1;
    } else if (padding_mode == ILLVM_RSA_SIG_PAD_PSS) {
        pss_info.pszAlgId = alg_name;
        pss_info.cbSalt = (ULONG)hash->length;
        pad_info = (void*)&pss_info;
        flags = BCRYPT_PAD_PSS;
    } else {
        return 0;
    }

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    uint8_t* hash_ptr = (uint8_t*)(hash + 1);
    ULONG hash_len = (ULONG)hash->length;
    uint8_t* sig_ptr = (uint8_t*)(signature + 1);
    ULONG sig_len = (ULONG)signature->length;

    NTSTATUS st = g_pBCryptVerifySignature(
        hKey, pad_info,
        hash_ptr, hash_len,
        sig_ptr, sig_len,
        flags);
    return st == STATUS_SUCCESS ? 1 : 0;
}

int32_t illvm_rsa_export_blob(int64_t key_handle, int32_t include_private, IllvmArray* out_blob) {
    if (key_handle == 0) return -1;
    if (!rsa_ensure_init()) return -1;

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)(uintptr_t)key_handle;
    LPCWSTR blob_type = include_private ? L"RSAFULLPRIVATEBLOB" : L"RSAPUBLICBLOB";
    uint8_t* out_ptr = out_blob ? (uint8_t*)(out_blob + 1) : (uint8_t*)0;
    ULONG out_cap = (out_blob && out_blob->length > 0) ? (ULONG)out_blob->length : 0;
    ULONG result_len = 0;

    NTSTATUS st = g_pBCryptExportKey(
        hKey, (BCRYPT_KEY_HANDLE)0, blob_type,
        out_ptr, out_cap, &result_len, 0);
    if (st != STATUS_SUCCESS) return -1;
    return (int32_t)result_len;
}

int64_t illvm_rsa_import_blob(IllvmArray* blob, int32_t blob_type) {
    if (!blob || blob->length < 24) return 0;
    if (!rsa_ensure_init()) return 0;

    LPCWSTR ws_type;
    switch (blob_type) {
        case ILLVM_RSA_BLOB_PUBLIC:      ws_type = L"RSAPUBLICBLOB";      break;
        case ILLVM_RSA_BLOB_PRIVATE:     ws_type = L"RSAPRIVATEBLOB";     break;
        case ILLVM_RSA_BLOB_FULLPRIVATE: ws_type = L"RSAFULLPRIVATEBLOB"; break;
        default:                         return 0;
    }

    BCRYPT_KEY_HANDLE hKey = (BCRYPT_KEY_HANDLE)0;
    uint8_t* in_ptr = (uint8_t*)(blob + 1);
    ULONG in_len = (ULONG)blob->length;

    NTSTATUS st = g_pBCryptImportKeyPair(
        g_rsa_alg_handle, (BCRYPT_KEY_HANDLE)0, ws_type,
        &hKey, in_ptr, in_len, 0);
    if (st != STATUS_SUCCESS || !hKey) return 0;
    return (int64_t)(uintptr_t)hKey;
}
