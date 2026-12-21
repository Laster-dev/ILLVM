/*
 * Win32 平台抽象层 - 原生 HTTP / HTTPS (TLS) 客户端（按需动态加载 winhttp.dll，零 CRT、零额外链接库）
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);

typedef void* HMODULE;
typedef void* HINTERNET;
typedef uint32_t DWORD;
typedef uint16_t WORD;
typedef int32_t BOOL;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) int32_t __stdcall MultiByteToWideChar(uint32_t CodePage, DWORD dwFlags, const char* lpMultiByteStr, int32_t cbMultiByte, uint16_t* lpWideCharStr, int32_t cchWideChar);
__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(uint32_t CodePage, DWORD dwFlags, const uint16_t* lpWideCharStr, int32_t cchWideChar, char* lpMultiByteStr, int32_t cbMultiByte, const char* lpDefaultChar, BOOL* lpUsedDefaultChar);

#define CP_UTF8 65001U
#define WINHTTP_ACCESS_TYPE_NO_PROXY 1U
#define WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY 4U
#define WINHTTP_FLAG_SECURE 0x00800000U
#define WINHTTP_ADDREQ_FLAG_ADD 0x20000000U
#define WINHTTP_QUERY_STATUS_CODE 19U
#define WINHTTP_QUERY_RAW_HEADERS_CRLF 22U
#define WINHTTP_QUERY_FLAG_NUMBER 0x20000000U

typedef HINTERNET (__stdcall *PFN_WinHttpOpen)(const uint16_t*, DWORD, const uint16_t*, const uint16_t*, DWORD);
typedef HINTERNET (__stdcall *PFN_WinHttpConnect)(HINTERNET, const uint16_t*, WORD, DWORD);
typedef HINTERNET (__stdcall *PFN_WinHttpOpenRequest)(HINTERNET, const uint16_t*, const uint16_t*, const uint16_t*, const uint16_t*, const uint16_t**, DWORD);
typedef BOOL      (__stdcall *PFN_WinHttpSetTimeouts)(HINTERNET, int32_t, int32_t, int32_t, int32_t);
typedef BOOL      (__stdcall *PFN_WinHttpAddRequestHeaders)(HINTERNET, const uint16_t*, DWORD, DWORD);
typedef BOOL      (__stdcall *PFN_WinHttpSendRequest)(HINTERNET, const uint16_t*, DWORD, void*, DWORD, DWORD, uintptr_t);
typedef BOOL      (__stdcall *PFN_WinHttpReceiveResponse)(HINTERNET, void*);
typedef BOOL      (__stdcall *PFN_WinHttpQueryHeaders)(HINTERNET, DWORD, const uint16_t*, void*, DWORD*, DWORD*);
typedef BOOL      (__stdcall *PFN_WinHttpQueryDataAvailable)(HINTERNET, DWORD*);
typedef BOOL      (__stdcall *PFN_WinHttpReadData)(HINTERNET, void*, DWORD, DWORD*);
typedef BOOL      (__stdcall *PFN_WinHttpCloseHandle)(HINTERNET);

typedef struct WinHttpApi {
    int32_t loaded;
    PFN_WinHttpOpen Open;
    PFN_WinHttpConnect Connect;
    PFN_WinHttpOpenRequest OpenRequest;
    PFN_WinHttpSetTimeouts SetTimeouts;
    PFN_WinHttpAddRequestHeaders AddRequestHeaders;
    PFN_WinHttpSendRequest SendRequest;
    PFN_WinHttpReceiveResponse ReceiveResponse;
    PFN_WinHttpQueryHeaders QueryHeaders;
    PFN_WinHttpQueryDataAvailable QueryDataAvailable;
    PFN_WinHttpReadData ReadData;
    PFN_WinHttpCloseHandle CloseHandle;
} WinHttpApi;

static WinHttpApi g_winhttp = {0};

static int32_t ensure_winhttp_loaded(void) {
    if (g_winhttp.loaded) return 1;
    HMODULE mod = LoadLibraryA("winhttp.dll");
    if (!mod) return 0;
    g_winhttp.Open               = (PFN_WinHttpOpen)GetProcAddress(mod, "WinHttpOpen");
    g_winhttp.Connect            = (PFN_WinHttpConnect)GetProcAddress(mod, "WinHttpConnect");
    g_winhttp.OpenRequest        = (PFN_WinHttpOpenRequest)GetProcAddress(mod, "WinHttpOpenRequest");
    g_winhttp.SetTimeouts        = (PFN_WinHttpSetTimeouts)GetProcAddress(mod, "WinHttpSetTimeouts");
    g_winhttp.AddRequestHeaders  = (PFN_WinHttpAddRequestHeaders)GetProcAddress(mod, "WinHttpAddRequestHeaders");
    g_winhttp.SendRequest        = (PFN_WinHttpSendRequest)GetProcAddress(mod, "WinHttpSendRequest");
    g_winhttp.ReceiveResponse    = (PFN_WinHttpReceiveResponse)GetProcAddress(mod, "WinHttpReceiveResponse");
    g_winhttp.QueryHeaders       = (PFN_WinHttpQueryHeaders)GetProcAddress(mod, "WinHttpQueryHeaders");
    g_winhttp.QueryDataAvailable = (PFN_WinHttpQueryDataAvailable)GetProcAddress(mod, "WinHttpQueryDataAvailable");
    g_winhttp.ReadData           = (PFN_WinHttpReadData)GetProcAddress(mod, "WinHttpReadData");
    g_winhttp.CloseHandle        = (PFN_WinHttpCloseHandle)GetProcAddress(mod, "WinHttpCloseHandle");
    if (!g_winhttp.Open || !g_winhttp.Connect || !g_winhttp.OpenRequest ||
        !g_winhttp.SendRequest || !g_winhttp.ReceiveResponse || !g_winhttp.QueryHeaders ||
        !g_winhttp.QueryDataAvailable || !g_winhttp.ReadData || !g_winhttp.CloseHandle)
        return 0;
    g_winhttp.loaded = 1;
    return 1;
}

static uint16_t* utf8_to_wide(IllvmString* s) {
    if (!s || s->length <= 0) {
        uint16_t* empty = (uint16_t*)illvm_pal_alloc(2);
        empty[0] = 0;
        return empty;
    }
    int32_t wlen = MultiByteToWideChar(CP_UTF8, 0, s->data, s->length, (uint16_t*)0, 0);
    if (wlen <= 0) {
        uint16_t* empty = (uint16_t*)illvm_pal_alloc(2);
        empty[0] = 0;
        return empty;
    }
    uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * 2);
    MultiByteToWideChar(CP_UTF8, 0, s->data, s->length, wbuf, wlen);
    wbuf[wlen] = 0;
    return wbuf;
}

static IllvmString* wide_to_illvm_string(const uint16_t* w, int32_t wlen) {
    if (!w || wlen <= 0) return illvm_string_alloc(0);
    int32_t u8len = WideCharToMultiByte(CP_UTF8, 0, w, wlen, (char*)0, 0, (const char*)0, (BOOL*)0);
    if (u8len <= 0) return illvm_string_alloc(0);
    IllvmString* s = illvm_string_alloc(u8len);
    WideCharToMultiByte(CP_UTF8, 0, w, wlen, s->data, u8len, (const char*)0, (BOOL*)0);
    return s;
}

static int32_t is_loopback_host(IllvmString* host) {
    if (!host) return 0;
    if (host->length == 9 &&
        host->data[0]=='1' && host->data[1]=='2' && host->data[2]=='7' && host->data[3]=='.' &&
        host->data[4]=='0' && host->data[5]=='.' && host->data[6]=='0' && host->data[7]=='.' && host->data[8]=='1')
        return 1;
    if (host->length == 9 &&
        (host->data[0]=='l'||host->data[0]=='L') && (host->data[1]=='o'||host->data[1]=='O') &&
        (host->data[2]=='c'||host->data[2]=='C') && (host->data[3]=='a'||host->data[3]=='A') &&
        (host->data[4]=='l'||host->data[4]=='L') && (host->data[5]=='h'||host->data[5]=='H') &&
        (host->data[6]=='o'||host->data[6]=='O') && (host->data[7]=='s'||host->data[7]=='S') &&
        (host->data[8]=='t'||host->data[8]=='T'))
        return 1;
    if (host->length == 3 && host->data[0]==':' && host->data[1]==':' && host->data[2]=='1')
        return 1;
    return 0;
}

int32_t illvm_http_send(
    IllvmString* method,
    IllvmString* host,
    int32_t port,
    int32_t isHttps,
    IllvmString* pathAndQuery,
    IllvmString* reqHeaders,
    IllvmArray* reqBody,
    int32_t timeoutMs,
    int32_t* outStatusCode,
    IllvmString** outRespHeaders,
    IllvmArray** outRespBody)
{
    if (!ensure_winhttp_loaded()) return 0;
    if (!method || !host) return 0;

    static const uint16_t kAgent[] = { 'I','L','L','V','M','-','H','t','t','p','C','l','i','e','n','t','/','1','.','0', 0 };
    uint16_t* wMethod = utf8_to_wide(method);
    uint16_t* wHost   = utf8_to_wide(host);
    uint16_t* wPath   = utf8_to_wide(pathAndQuery);
    uint16_t* wHdrs   = (reqHeaders && reqHeaders->length > 0) ? utf8_to_wide(reqHeaders) : (uint16_t*)0;

    HINTERNET hSession = (HINTERNET)0;
    HINTERNET hConnect = (HINTERNET)0;
    HINTERNET hRequest = (HINTERNET)0;
    int32_t ok = 0;

    DWORD accessType = is_loopback_host(host) ? WINHTTP_ACCESS_TYPE_NO_PROXY : WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY;
    hSession = g_winhttp.Open(kAgent, accessType, (const uint16_t*)0, (const uint16_t*)0, 0);
    if (!hSession) goto cleanup;

    if (timeoutMs > 0 && g_winhttp.SetTimeouts) {
        g_winhttp.SetTimeouts(hSession, timeoutMs, timeoutMs, timeoutMs, timeoutMs);
    }

    hConnect = g_winhttp.Connect(hSession, wHost, (WORD)port, 0);
    if (!hConnect) goto cleanup;

    hRequest = g_winhttp.OpenRequest(hConnect, wMethod, wPath, (const uint16_t*)0, (const uint16_t*)0, (const uint16_t**)0, isHttps ? WINHTTP_FLAG_SECURE : 0);
    if (!hRequest) goto cleanup;

    if (wHdrs && g_winhttp.AddRequestHeaders) {
        g_winhttp.AddRequestHeaders(hRequest, wHdrs, (DWORD)-1, WINHTTP_ADDREQ_FLAG_ADD);
    }

    void* bodyPtr = (void*)0;
    DWORD bodyLen = 0;
    if (reqBody && reqBody->length > 0) {
        bodyPtr = (void*)(reqBody + 1);
        bodyLen = (DWORD)reqBody->length;
    }

    if (!g_winhttp.SendRequest(hRequest, (const uint16_t*)0, 0, bodyPtr, bodyLen, bodyLen, 0)) goto cleanup;
    if (!g_winhttp.ReceiveResponse(hRequest, (void*)0)) goto cleanup;

    DWORD statusCode = 0;
    DWORD statusSize = sizeof(statusCode);
    g_winhttp.QueryHeaders(hRequest, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER, (const uint16_t*)0, &statusCode, &statusSize, (DWORD*)0);
    if (outStatusCode) *outStatusCode = (int32_t)statusCode;

    // Query raw response headers
    DWORD hdrBytes = 0;
    g_winhttp.QueryHeaders(hRequest, WINHTTP_QUERY_RAW_HEADERS_CRLF, (const uint16_t*)0, (void*)0, &hdrBytes, (DWORD*)0);
    if (outRespHeaders) {
        IllvmString* hStr = illvm_string_alloc(0);
        if (hdrBytes > 0) {
            uint16_t* hBuf = (uint16_t*)illvm_pal_alloc(hdrBytes);
            if (g_winhttp.QueryHeaders(hRequest, WINHTTP_QUERY_RAW_HEADERS_CRLF, (const uint16_t*)0, hBuf, &hdrBytes, (DWORD*)0)) {
                illvm_arc_release(hStr);
                hStr = wide_to_illvm_string(hBuf, (int32_t)(hdrBytes / 2));
            }
            illvm_pal_free(hBuf);
        }
        if (*outRespHeaders) illvm_arc_release(*outRespHeaders);
        *outRespHeaders = hStr;
    }

    // Read response body dynamically
    size_t cap = 4096;
    size_t total = 0;
    uint8_t* acc = (uint8_t*)illvm_pal_alloc(cap);

    while (1) {
        DWORD avail = 0;
        if (!g_winhttp.QueryDataAvailable(hRequest, &avail)) break;
        if (avail == 0) break;
        if (total + avail > cap) {
            size_t newCap = cap * 2;
            while (newCap < total + avail) newCap *= 2;
            uint8_t* next = (uint8_t*)illvm_pal_alloc(newCap);
            if (total > 0) memcpy(next, acc, total);
            illvm_pal_free(acc);
            acc = next;
            cap = newCap;
        }
        DWORD read = 0;
        if (!g_winhttp.ReadData(hRequest, acc + total, avail, &read)) break;
        if (read == 0) break;
        total += read;
    }

    if (outRespBody) {
        IllvmArray* arr = illvm_array_alloc((int32_t)total, 1, 0);
        if (total > 0) memcpy((uint8_t*)(arr + 1), acc, total);
        if (*outRespBody) illvm_arc_release(*outRespBody);
        *outRespBody = arr;
    }
    illvm_pal_free(acc);
    ok = 1;

cleanup:
    if (hRequest) g_winhttp.CloseHandle(hRequest);
    if (hConnect) g_winhttp.CloseHandle(hConnect);
    if (hSession) g_winhttp.CloseHandle(hSession);
    if (wMethod) illvm_pal_free(wMethod);
    if (wHost)   illvm_pal_free(wHost);
    if (wPath)   illvm_pal_free(wPath);
    if (wHdrs)   illvm_pal_free(wHdrs);
    return ok;
}
