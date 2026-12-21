/*
 * Win32 平台抽象层 - 原生 WebSocket (ws:// & wss:// TLS) 客户端
 * 按需动态加载 winhttp.dll，零 CRT、零额外链接库、回环地址自动绕过代理。
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/string.h"
#include "illvm/pal.h"

typedef void* HMODULE;
typedef void* HINTERNET;
typedef uint32_t DWORD;
typedef uint16_t WORD;
typedef int32_t BOOL;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) int32_t __stdcall MultiByteToWideChar(uint32_t CodePage, DWORD dwFlags, const char* lpMultiByteStr, int32_t cbMultiByte, uint16_t* lpWideCharStr, int32_t cchWideChar);

#define CP_UTF8 65001U
#define WINHTTP_ACCESS_TYPE_NO_PROXY 1U
#define WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY 4U
#define WINHTTP_FLAG_SECURE 0x00800000U
#define WINHTTP_ADDREQ_FLAG_ADD 0x20000000U
#define WINHTTP_OPTION_UPGRADE_TO_WEB_SOCKET 114U

#define WINHTTP_WEB_SOCKET_BINARY_MESSAGE_BUFFER_TYPE  0U
#define WINHTTP_WEB_SOCKET_BINARY_FRAGMENT_BUFFER_TYPE 1U
#define WINHTTP_WEB_SOCKET_UTF8_MESSAGE_BUFFER_TYPE    2U
#define WINHTTP_WEB_SOCKET_UTF8_FRAGMENT_BUFFER_TYPE   3U
#define WINHTTP_WEB_SOCKET_CLOSE_BUFFER_TYPE           4U

typedef HINTERNET (__stdcall *PFN_WinHttpOpen)(const uint16_t*, DWORD, const uint16_t*, const uint16_t*, DWORD);
typedef HINTERNET (__stdcall *PFN_WinHttpConnect)(HINTERNET, const uint16_t*, WORD, DWORD);
typedef HINTERNET (__stdcall *PFN_WinHttpOpenRequest)(HINTERNET, const uint16_t*, const uint16_t*, const uint16_t*, const uint16_t*, const uint16_t**, DWORD);
typedef BOOL      (__stdcall *PFN_WinHttpSetTimeouts)(HINTERNET, int32_t, int32_t, int32_t, int32_t);
typedef BOOL      (__stdcall *PFN_WinHttpAddRequestHeaders)(HINTERNET, const uint16_t*, DWORD, DWORD);
typedef BOOL      (__stdcall *PFN_WinHttpSetOption)(HINTERNET, DWORD, void*, DWORD);
typedef BOOL      (__stdcall *PFN_WinHttpSendRequest)(HINTERNET, const uint16_t*, DWORD, void*, DWORD, DWORD, uintptr_t);
typedef BOOL      (__stdcall *PFN_WinHttpReceiveResponse)(HINTERNET, void*);
typedef BOOL      (__stdcall *PFN_WinHttpCloseHandle)(HINTERNET);
typedef HINTERNET (__stdcall *PFN_WinHttpWebSocketCompleteUpgrade)(HINTERNET, uintptr_t);
typedef DWORD     (__stdcall *PFN_WinHttpWebSocketSend)(HINTERNET, uint32_t, void*, DWORD);
typedef DWORD     (__stdcall *PFN_WinHttpWebSocketReceive)(HINTERNET, void*, DWORD, DWORD*, uint32_t*);
typedef DWORD     (__stdcall *PFN_WinHttpWebSocketClose)(HINTERNET, uint16_t, void*, DWORD);
typedef DWORD     (__stdcall *PFN_WinHttpWebSocketQueryCloseStatus)(HINTERNET, uint16_t*, void*, DWORD, DWORD*);

typedef struct WinHttpWsApi {
    int32_t loaded;
    PFN_WinHttpOpen Open;
    PFN_WinHttpConnect Connect;
    PFN_WinHttpOpenRequest OpenRequest;
    PFN_WinHttpSetTimeouts SetTimeouts;
    PFN_WinHttpAddRequestHeaders AddRequestHeaders;
    PFN_WinHttpSetOption SetOption;
    PFN_WinHttpSendRequest SendRequest;
    PFN_WinHttpReceiveResponse ReceiveResponse;
    PFN_WinHttpCloseHandle CloseHandle;
    PFN_WinHttpWebSocketCompleteUpgrade CompleteUpgrade;
    PFN_WinHttpWebSocketSend Send;
    PFN_WinHttpWebSocketReceive Receive;
    PFN_WinHttpWebSocketClose Close;
    PFN_WinHttpWebSocketQueryCloseStatus QueryCloseStatus;
} WinHttpWsApi;

typedef struct IllvmWebSocketHandle {
    HINTERNET hSession;
    HINTERNET hConnect;
    HINTERNET hWebSocket;
} IllvmWebSocketHandle;

static WinHttpWsApi g_ws = {0};

static int32_t ensure_winhttp_ws_loaded(void) {
    if (g_ws.loaded) return 1;
    HMODULE mod = LoadLibraryA("winhttp.dll");
    if (!mod) return 0;

    g_ws.Open              = (PFN_WinHttpOpen)GetProcAddress(mod, "WinHttpOpen");
    g_ws.Connect           = (PFN_WinHttpConnect)GetProcAddress(mod, "WinHttpConnect");
    g_ws.OpenRequest       = (PFN_WinHttpOpenRequest)GetProcAddress(mod, "WinHttpOpenRequest");
    g_ws.SetTimeouts       = (PFN_WinHttpSetTimeouts)GetProcAddress(mod, "WinHttpSetTimeouts");
    g_ws.AddRequestHeaders = (PFN_WinHttpAddRequestHeaders)GetProcAddress(mod, "WinHttpAddRequestHeaders");
    g_ws.SetOption         = (PFN_WinHttpSetOption)GetProcAddress(mod, "WinHttpSetOption");
    g_ws.SendRequest       = (PFN_WinHttpSendRequest)GetProcAddress(mod, "WinHttpSendRequest");
    g_ws.ReceiveResponse   = (PFN_WinHttpReceiveResponse)GetProcAddress(mod, "WinHttpReceiveResponse");
    g_ws.CloseHandle       = (PFN_WinHttpCloseHandle)GetProcAddress(mod, "WinHttpCloseHandle");
    g_ws.CompleteUpgrade   = (PFN_WinHttpWebSocketCompleteUpgrade)GetProcAddress(mod, "WinHttpWebSocketCompleteUpgrade");
    g_ws.Send              = (PFN_WinHttpWebSocketSend)GetProcAddress(mod, "WinHttpWebSocketSend");
    g_ws.Receive           = (PFN_WinHttpWebSocketReceive)GetProcAddress(mod, "WinHttpWebSocketReceive");
    g_ws.Close             = (PFN_WinHttpWebSocketClose)GetProcAddress(mod, "WinHttpWebSocketClose");
    g_ws.QueryCloseStatus  = (PFN_WinHttpWebSocketQueryCloseStatus)GetProcAddress(mod, "WinHttpWebSocketQueryCloseStatus");

    if (!g_ws.Open || !g_ws.Connect || !g_ws.OpenRequest ||
        !g_ws.SetOption || !g_ws.SendRequest || !g_ws.ReceiveResponse ||
        !g_ws.CloseHandle || !g_ws.CompleteUpgrade ||
        !g_ws.Send || !g_ws.Receive || !g_ws.Close) {
        return 0;
    }

    g_ws.loaded = 1;
    return 1;
}

static uint16_t* ws_utf8_to_wide(IllvmString* s) {
    if (!s || s->length <= 0) {
        uint16_t* empty = (uint16_t*)illvm_pal_alloc(2);
        if (empty) empty[0] = 0;
        return empty;
    }
    int32_t wlen = MultiByteToWideChar(CP_UTF8, 0, s->data, s->length, (uint16_t*)0, 0);
    if (wlen <= 0) {
        uint16_t* empty = (uint16_t*)illvm_pal_alloc(2);
        if (empty) empty[0] = 0;
        return empty;
    }
    uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)(wlen + 1) * 2);
    if (!wbuf) return (uint16_t*)0;
    MultiByteToWideChar(CP_UTF8, 0, s->data, s->length, wbuf, wlen);
    wbuf[wlen] = 0;
    return wbuf;
}

static int32_t ws_is_loopback_host(IllvmString* host) {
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
    if (host->length == 5 &&
        host->data[0]=='[' && host->data[1]==':' && host->data[2]==':' && host->data[3]=='1' && host->data[4]==']')
        return 1;
    return 0;
}

void* illvm_ws_connect(
    IllvmString* host,
    int32_t port,
    int32_t isSecure,
    IllvmString* pathAndQuery,
    IllvmString* extraHeaders,
    int32_t timeoutMs)
{
    if (!ensure_winhttp_ws_loaded()) return (void*)0;
    if (!host || host->length <= 0 || port <= 0 || port > 65535) return (void*)0;

    static const uint16_t kAgent[] = { 'I','L','L','V','M','-','W','e','b','S','o','c','k','e','t','/','1','.','0', 0 };
    static const uint16_t kGet[]   = { 'G','E','T', 0 };

    uint16_t* wHost = ws_utf8_to_wide(host);
    uint16_t* wPath = ws_utf8_to_wide(pathAndQuery);
    uint16_t* wHdrs = (extraHeaders && extraHeaders->length > 0) ? ws_utf8_to_wide(extraHeaders) : (uint16_t*)0;

    HINTERNET hSession   = (HINTERNET)0;
    HINTERNET hConnect   = (HINTERNET)0;
    HINTERNET hRequest   = (HINTERNET)0;
    HINTERNET hWebSocket = (HINTERNET)0;
    IllvmWebSocketHandle* result = (IllvmWebSocketHandle*)0;

    if (!wHost || !wPath) goto cleanup;

    DWORD accessType = ws_is_loopback_host(host) ? WINHTTP_ACCESS_TYPE_NO_PROXY : WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY;
    hSession = g_ws.Open(kAgent, accessType, (const uint16_t*)0, (const uint16_t*)0, 0);
    if (!hSession) goto cleanup;

    if (timeoutMs > 0 && g_ws.SetTimeouts) {
        g_ws.SetTimeouts(hSession, timeoutMs, timeoutMs, timeoutMs, timeoutMs);
    }

    hConnect = g_ws.Connect(hSession, wHost, (WORD)port, 0);
    if (!hConnect) goto cleanup;

    hRequest = g_ws.OpenRequest(
        hConnect,
        kGet,
        wPath,
        (const uint16_t*)0,
        (const uint16_t*)0,
        (const uint16_t**)0,
        isSecure ? WINHTTP_FLAG_SECURE : 0U);
    if (!hRequest) goto cleanup;

    if (!g_ws.SetOption(hRequest, WINHTTP_OPTION_UPGRADE_TO_WEB_SOCKET, (void*)0, 0)) {
        goto cleanup;
    }

    if (wHdrs && g_ws.AddRequestHeaders) {
        g_ws.AddRequestHeaders(hRequest, wHdrs, (DWORD)-1, WINHTTP_ADDREQ_FLAG_ADD);
    }

    if (!g_ws.SendRequest(hRequest, (const uint16_t*)0, 0, (void*)0, 0, 0, 0)) {
        goto cleanup;
    }

    if (!g_ws.ReceiveResponse(hRequest, (void*)0)) {
        goto cleanup;
    }

    hWebSocket = g_ws.CompleteUpgrade(hRequest, 0);
    if (!hWebSocket) goto cleanup;

    g_ws.CloseHandle(hRequest);
    hRequest = (HINTERNET)0;

    result = (IllvmWebSocketHandle*)illvm_pal_alloc(sizeof(IllvmWebSocketHandle));
    if (!result) goto cleanup;

    result->hSession   = hSession;
    result->hConnect   = hConnect;
    result->hWebSocket = hWebSocket;
    hSession   = (HINTERNET)0;
    hConnect   = (HINTERNET)0;
    hWebSocket = (HINTERNET)0;

cleanup:
    if (hWebSocket) g_ws.CloseHandle(hWebSocket);
    if (hRequest)   g_ws.CloseHandle(hRequest);
    if (hConnect)   g_ws.CloseHandle(hConnect);
    if (hSession)   g_ws.CloseHandle(hSession);
    if (wHost) illvm_pal_free(wHost);
    if (wPath) illvm_pal_free(wPath);
    if (wHdrs) illvm_pal_free(wHdrs);
    return (void*)result;
}

int32_t illvm_ws_send(
    void* handle,
    IllvmArray* buf,
    int32_t offset,
    int32_t count,
    int32_t msgType,
    int32_t endOfMessage)
{
    if (!handle || !g_ws.loaded) return 0;
    if (offset < 0 || count < 0) return 0;

    void* dataPtr = (void*)0;
    if (count > 0) {
        if (!buf || offset > buf->length || count > buf->length - offset) return 0;
        dataPtr = (void*)((uint8_t*)(buf + 1) + offset);
    } else if (buf && offset > buf->length) {
        return 0;
    }

    uint32_t winBufType;
    if (msgType == 0) {
        winBufType = endOfMessage ? WINHTTP_WEB_SOCKET_UTF8_MESSAGE_BUFFER_TYPE
                                  : WINHTTP_WEB_SOCKET_UTF8_FRAGMENT_BUFFER_TYPE;
    } else if (msgType == 1) {
        winBufType = endOfMessage ? WINHTTP_WEB_SOCKET_BINARY_MESSAGE_BUFFER_TYPE
                                  : WINHTTP_WEB_SOCKET_BINARY_FRAGMENT_BUFFER_TYPE;
    } else {
        return 0;
    }

    IllvmWebSocketHandle* ws = (IllvmWebSocketHandle*)handle;
    DWORD err = g_ws.Send(ws->hWebSocket, winBufType, dataPtr, (DWORD)count);
    return (err == 0U) ? 1 : 0;
}

int32_t illvm_ws_receive(
    void* handle,
    IllvmArray* buf,
    int32_t offset,
    int32_t count,
    int32_t* outCount,
    int32_t* outMsgType,
    int32_t* outEndOfMessage)
{
    if (!handle || !g_ws.loaded) return 0;
    if (offset < 0 || count < 0) return 0;

    void* dataPtr = (void*)0;
    if (count > 0) {
        if (!buf || offset > buf->length || count > buf->length - offset) return 0;
        dataPtr = (void*)((uint8_t*)(buf + 1) + offset);
    } else if (buf && offset > buf->length) {
        return 0;
    }

    IllvmWebSocketHandle* ws = (IllvmWebSocketHandle*)handle;
    DWORD bytesRead = 0;
    uint32_t winBufType = 0;
    DWORD err = g_ws.Receive(ws->hWebSocket, dataPtr, (DWORD)count, &bytesRead, &winBufType);
    if (err != 0U) return 0;

    int32_t msgType = 1;
    int32_t eom = 1;
    switch (winBufType) {
        case WINHTTP_WEB_SOCKET_UTF8_MESSAGE_BUFFER_TYPE:
            msgType = 0; eom = 1; break;
        case WINHTTP_WEB_SOCKET_UTF8_FRAGMENT_BUFFER_TYPE:
            msgType = 0; eom = 0; break;
        case WINHTTP_WEB_SOCKET_BINARY_MESSAGE_BUFFER_TYPE:
            msgType = 1; eom = 1; break;
        case WINHTTP_WEB_SOCKET_BINARY_FRAGMENT_BUFFER_TYPE:
            msgType = 1; eom = 0; break;
        case WINHTTP_WEB_SOCKET_CLOSE_BUFFER_TYPE:
            msgType = 2; eom = 1; break;
        default:
            msgType = 1; eom = 1; break;
    }

    if (outCount)        *outCount = (int32_t)bytesRead;
    if (outMsgType)      *outMsgType = msgType;
    if (outEndOfMessage) *outEndOfMessage = eom;
    return 1;
}

int32_t illvm_ws_close(void* handle, int32_t closeStatus, IllvmString* reason)
{
    if (!handle || !g_ws.loaded) return 0;
    IllvmWebSocketHandle* ws = (IllvmWebSocketHandle*)handle;

    void* reasonPtr = (void*)0;
    DWORD reasonLen = 0;
    if (reason && reason->length > 0) {
        reasonPtr = (void*)reason->data;
        int32_t clamped = reason->length > 123 ? 123 : reason->length;
        reasonLen = (DWORD)clamped;
    }

    DWORD err = g_ws.Close(ws->hWebSocket, (uint16_t)closeStatus, reasonPtr, reasonLen);
    return (err == 0U) ? 1 : 0;
}

int32_t illvm_ws_query_close_status(void* handle, int32_t* outStatus, IllvmString** outReason)
{
    if (!handle || !g_ws.loaded || !g_ws.QueryCloseStatus) return 0;
    IllvmWebSocketHandle* ws = (IllvmWebSocketHandle*)handle;

    uint16_t status = 0;
    char reasonBuf[128];
    DWORD consumed = 0;
    DWORD err = g_ws.QueryCloseStatus(ws->hWebSocket, &status, reasonBuf, (DWORD)sizeof(reasonBuf), &consumed);
    if (err != 0U) return 0;

    if (outStatus) *outStatus = (int32_t)status;
    if (outReason) {
        IllvmString* s = illvm_string_alloc((int32_t)consumed);
        for (DWORD i = 0; i < consumed; i++) {
            s->data[i] = reasonBuf[i];
        }
        if (*outReason) illvm_arc_release(*outReason);
        *outReason = s;
    }
    return 1;
}

void illvm_ws_dispose(void* handle)
{
    if (!handle) return;
    IllvmWebSocketHandle* ws = (IllvmWebSocketHandle*)handle;
    if (g_ws.CloseHandle) {
        if (ws->hWebSocket) g_ws.CloseHandle(ws->hWebSocket);
        if (ws->hConnect)   g_ws.CloseHandle(ws->hConnect);
        if (ws->hSession)   g_ws.CloseHandle(ws->hSession);
    }
    illvm_pal_free(ws);
}
