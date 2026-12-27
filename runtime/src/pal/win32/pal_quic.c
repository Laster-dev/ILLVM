/*
 * Win32 平台抽象层 - QUIC / HTTP/3 原生数据面（msquic.dll v2 API 表按需动态加载，绝对零 CRT）
 * 绑定完整 QUIC_API_TABLE：Registration / Configuration / Connection / Stream 回调与零 CRT 事件同步。
 * 若系统未安装 msquic.dll，illvm_quic_is_supported() 优雅返回 0，不引入任何链接依赖。
 */
#include "illvm/arc.h"
#include "illvm/array.h"
#include "illvm/pal.h"
#include "illvm/string.h"

typedef uint32_t DWORD;
typedef int32_t  BOOL;
typedef void*    HMODULE;
typedef void*    HANDLE;
typedef void*    HQUIC;
typedef uint32_t QUIC_STATUS;

#define QUIC_STATUS_SUCCESS             0u
#define QUIC_CREDENTIAL_TYPE_NONE       0u
#define QUIC_CREDENTIAL_FLAG_CLIENT     0x00000001u
#define QUIC_CREDENTIAL_FLAG_NO_CERT_VALIDATION 0x00000004u

#define QUIC_CONNECTION_EVENT_CONNECTED                 0u
#define QUIC_CONNECTION_EVENT_SHUTDOWN_INITIATED_BY_TRANSPORT 1u
#define QUIC_CONNECTION_EVENT_SHUTDOWN_INITIATED_BY_PEER      2u
#define QUIC_CONNECTION_EVENT_SHUTDOWN_COMPLETE         3u

#define QUIC_STREAM_EVENT_START_COMPLETE                0u
#define QUIC_STREAM_EVENT_RECEIVE                       1u
#define QUIC_STREAM_EVENT_SEND_COMPLETE                 2u
#define QUIC_STREAM_EVENT_PEER_SEND_SHUTDOWN            3u
#define QUIC_STREAM_EVENT_PEER_SEND_ABORTED             4u
#define QUIC_STREAM_EVENT_SHUTDOWN_COMPLETE             6u

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);
__declspec(dllimport) HANDLE  __stdcall CreateEventW(void* lpEventAttributes, BOOL bManualReset, BOOL bInitialState, const uint16_t* lpName);
__declspec(dllimport) BOOL    __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) DWORD   __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) BOOL    __stdcall CloseHandle(HANDLE hObject);

typedef struct _ILLVM_QUIC_BUFFER {
    uint32_t Length;
    uint8_t* Buffer;
} ILLVM_QUIC_BUFFER;

typedef struct _ILLVM_QUIC_CREDENTIAL_CONFIG {
    uint32_t Type;
    uint32_t Flags;
    void*    Certificate;
    const char* Principal;
    void*    Reserved;
    void*    AsyncHandler;
    uint32_t AllowedCipherSuites;
    const char* CaCertificateFile;
} ILLVM_QUIC_CREDENTIAL_CONFIG;

typedef struct _ILLVM_QUIC_REGISTRATION_CONFIG {
    const char* AppName;
    uint32_t    ExecutionProfile;
} ILLVM_QUIC_REGISTRATION_CONFIG;

typedef struct _ILLVM_QUIC_CONNECTION_EVENT {
    uint32_t Type;
    uint8_t  Payload[64];
} ILLVM_QUIC_CONNECTION_EVENT;

typedef struct _ILLVM_QUIC_STREAM_RECEIVE_DATA {
    uint64_t                 AbsoluteOffset;
    uint64_t                 TotalBufferLength;
    const ILLVM_QUIC_BUFFER* Buffers;
    uint32_t                 BufferCount;
    uint32_t                 Flags;
} ILLVM_QUIC_STREAM_RECEIVE_DATA;

typedef struct _ILLVM_QUIC_STREAM_EVENT {
    uint32_t Type;
    union {
        ILLVM_QUIC_STREAM_RECEIVE_DATA RECEIVE;
        uint8_t Raw[64];
    };
} ILLVM_QUIC_STREAM_EVENT;

typedef QUIC_STATUS (__cdecl *PFN_QUIC_CONN_CB)(HQUIC Connection, void* Context, ILLVM_QUIC_CONNECTION_EVENT* Event);
typedef QUIC_STATUS (__cdecl *PFN_QUIC_STREAM_CB)(HQUIC Stream, void* Context, ILLVM_QUIC_STREAM_EVENT* Event);

/* Microsoft MsQuic v2 QUIC_API_TABLE 精确偏移布局 */
typedef struct _ILLVM_QUIC_API_TABLE {
    void* SetContext;
    void* GetContext;
    void* SetCallbackHandler;
    void* SetParam;
    void* GetParam;
    QUIC_STATUS (__cdecl *RegistrationOpen)(const ILLVM_QUIC_REGISTRATION_CONFIG* Config, HQUIC* Registration);
    void        (__cdecl *RegistrationClose)(HQUIC Registration);
    void        (__cdecl *RegistrationShutdown)(HQUIC Registration, uint32_t Flags, uint64_t ErrorCode);
    QUIC_STATUS (__cdecl *ConfigurationOpen)(HQUIC Registration, const ILLVM_QUIC_BUFFER* AlpnBuffers, uint32_t AlpnBufferCount, const void* Settings, uint32_t SettingsSize, void* Context, HQUIC* Configuration);
    void        (__cdecl *ConfigurationClose)(HQUIC Configuration);
    QUIC_STATUS (__cdecl *ConfigurationLoadCredential)(HQUIC Configuration, const ILLVM_QUIC_CREDENTIAL_CONFIG* CredConfig);
    void* ListenerOpen;
    void* ListenerClose;
    void* ListenerStart;
    void* ListenerStop;
    QUIC_STATUS (__cdecl *ConnectionOpen)(HQUIC Registration, PFN_QUIC_CONN_CB Handler, void* Context, HQUIC* Connection);
    void        (__cdecl *ConnectionClose)(HQUIC Connection);
    void        (__cdecl *ConnectionShutdown)(HQUIC Connection, uint32_t Flags, uint64_t ErrorCode);
    QUIC_STATUS (__cdecl *ConnectionStart)(HQUIC Connection, HQUIC Configuration, uint16_t Family, const char* ServerName, uint16_t ServerPort);
    void* ConnectionSetConfiguration;
    void* ConnectionSendResumptionTicket;
    QUIC_STATUS (__cdecl *StreamOpen)(HQUIC Connection, uint32_t Flags, PFN_QUIC_STREAM_CB Handler, void* Context, HQUIC* Stream);
    void        (__cdecl *StreamClose)(HQUIC Stream);
    QUIC_STATUS (__cdecl *StreamStart)(HQUIC Stream, uint32_t Flags);
    QUIC_STATUS (__cdecl *StreamShutdown)(HQUIC Stream, uint32_t Flags, uint64_t ErrorCode);
    QUIC_STATUS (__cdecl *StreamSend)(HQUIC Stream, const ILLVM_QUIC_BUFFER* Buffers, uint32_t BufferCount, uint32_t Flags, void* ClientSendContext);
    void        (__cdecl *StreamReceiveComplete)(HQUIC Stream, uint64_t BufferLength);
    void* StreamReceiveSetEnabled;
    void* DatagramSend;
} ILLVM_QUIC_API_TABLE;

typedef QUIC_STATUS (__cdecl *PFN_MsQuicOpenVersion)(uint32_t Version, const ILLVM_QUIC_API_TABLE** QuicApi);
typedef void        (__cdecl *PFN_MsQuicClose)(const ILLVM_QUIC_API_TABLE* QuicApi);

static PFN_MsQuicOpenVersion        g_pMsQuicOpenVersion = 0;
static PFN_MsQuicClose              g_pMsQuicClose = 0;
static const ILLVM_QUIC_API_TABLE*  g_quic_api = 0;
static HQUIC                        g_quic_reg = 0;
static volatile int32_t             g_msquic_init_done = 0;
static int32_t                      g_msquic_available = 0;

typedef struct IllvmQuicConnCtx {
    HQUIC   conn;
    HQUIC   config;
    HANDLE  connectEvent;
    int32_t connected;
    int32_t failed;
} IllvmQuicConnCtx;

typedef struct IllvmQuicStreamCtx {
    HQUIC    stream;
    HANDLE   recvEvent;
    uint8_t* recvBuf;
    uint32_t recvLen;
    uint32_t recvCap;
    uint32_t recvPos;
    int32_t  peerFin;
    volatile int32_t lock;
} IllvmQuicStreamCtx;

static void quic_spin_lock(volatile int32_t* l) {
    while (__atomic_exchange_n(l, 1, __ATOMIC_ACQUIRE) != 0) {}
}
static void quic_spin_unlock(volatile int32_t* l) {
    __atomic_store_n(l, 0, __ATOMIC_RELEASE);
}

static QUIC_STATUS __cdecl illvm_quic_conn_cb(HQUIC Connection, void* Context, ILLVM_QUIC_CONNECTION_EVENT* Event) {
    (void)Connection;
    IllvmQuicConnCtx* c = (IllvmQuicConnCtx*)Context;
    if (!c || !Event) return QUIC_STATUS_SUCCESS;
    if (Event->Type == QUIC_CONNECTION_EVENT_CONNECTED) {
        c->connected = 1;
        SetEvent(c->connectEvent);
    } else if (Event->Type == QUIC_CONNECTION_EVENT_SHUTDOWN_INITIATED_BY_TRANSPORT ||
               Event->Type == QUIC_CONNECTION_EVENT_SHUTDOWN_INITIATED_BY_PEER ||
               Event->Type == QUIC_CONNECTION_EVENT_SHUTDOWN_COMPLETE) {
        c->failed = 1;
        SetEvent(c->connectEvent);
    }
    return QUIC_STATUS_SUCCESS;
}

static QUIC_STATUS __cdecl illvm_quic_stream_cb(HQUIC Stream, void* Context, ILLVM_QUIC_STREAM_EVENT* Event) {
    (void)Stream;
    IllvmQuicStreamCtx* s = (IllvmQuicStreamCtx*)Context;
    if (!s || !Event) return QUIC_STATUS_SUCCESS;
    if (Event->Type == QUIC_STREAM_EVENT_RECEIVE) {
        quic_spin_lock(&s->lock);
        uint32_t total = (uint32_t)Event->RECEIVE.TotalBufferLength;
        if (total > 0u) {
            if (s->recvLen + total > s->recvCap) {
                uint32_t newCap = (s->recvLen + total) * 2u;
                if (newCap < 4096u) newCap = 4096u;
                uint8_t* nb = (uint8_t*)illvm_pal_alloc((size_t)newCap);
                if (nb) {
                    for (uint32_t i = 0; i < s->recvLen; i++) nb[i] = s->recvBuf[i];
                    if (s->recvBuf) illvm_pal_free(s->recvBuf);
                    s->recvBuf = nb;
                    s->recvCap = newCap;
                }
            }
            if (s->recvBuf && s->recvLen + total <= s->recvCap) {
                for (uint32_t b = 0; b < Event->RECEIVE.BufferCount; b++) {
                    const ILLVM_QUIC_BUFFER* qb = &Event->RECEIVE.Buffers[b];
                    for (uint32_t j = 0; j < qb->Length; j++) s->recvBuf[s->recvLen++] = qb->Buffer[j];
                }
            }
        }
        quic_spin_unlock(&s->lock);
        SetEvent(s->recvEvent);
    } else if (Event->Type == QUIC_STREAM_EVENT_PEER_SEND_SHUTDOWN ||
               Event->Type == QUIC_STREAM_EVENT_PEER_SEND_ABORTED ||
               Event->Type == QUIC_STREAM_EVENT_SHUTDOWN_COMPLETE) {
        s->peerFin = 1;
        SetEvent(s->recvEvent);
    }
    return QUIC_STATUS_SUCCESS;
}

static int32_t quic_ensure_init(void) {
    if (__atomic_load_n(&g_msquic_init_done, __ATOMIC_ACQUIRE) != 0)
        return g_msquic_available;

    HMODULE mod = LoadLibraryA("msquic.dll");
    if (mod) {
        PFN_MsQuicOpenVersion pOpen = (PFN_MsQuicOpenVersion)GetProcAddress(mod, "MsQuicOpenVersion");
        PFN_MsQuicClose pClose = (PFN_MsQuicClose)GetProcAddress(mod, "MsQuicClose");
        if (pOpen && pClose) {
            const ILLVM_QUIC_API_TABLE* api = 0;
            if (pOpen(2u, &api) == QUIC_STATUS_SUCCESS && api != 0) {
                ILLVM_QUIC_REGISTRATION_CONFIG regCfg;
                regCfg.AppName = "ILLVM";
                regCfg.ExecutionProfile = 0u;
                HQUIC reg = 0;
                if (api->RegistrationOpen(&regCfg, &reg) == QUIC_STATUS_SUCCESS && reg != 0) {
                    g_pMsQuicOpenVersion = pOpen;
                    g_pMsQuicClose = pClose;
                    g_quic_api = api;
                    g_quic_reg = reg;
                    g_msquic_available = 1;
                } else {
                    pClose(api);
                }
            }
        }
    }

    __atomic_store_n(&g_msquic_init_done, 1, __ATOMIC_RELEASE);
    return g_msquic_available;
}

int32_t illvm_quic_is_supported(void) {
    return quic_ensure_init();
}

int64_t illvm_quic_open_api(void) {
    return quic_ensure_init() ? (int64_t)(uintptr_t)g_quic_api : 0;
}

void illvm_quic_close_api(int64_t apiHandle) {
    (void)apiHandle;
}

int64_t illvm_quic_connect(void* hostStr, int32_t port, void* alpnStr, int32_t ignoreCertErrors, int32_t timeoutMs) {
    if (!quic_ensure_init() || !hostStr || !alpnStr) return 0;
    IllvmString* hs = (IllvmString*)hostStr;
    IllvmString* as = (IllvmString*)alpnStr;

    char hostUtf8[256];
    int32_t hlen = hs->length < 255 ? hs->length : 255;
    for (int32_t i = 0; i < hlen; i++) hostUtf8[i] = (char)(hs->data[i] & 0x7F);
    hostUtf8[hlen] = 0;

    uint8_t alpnBytes[64];
    int32_t alen = as->length < 64 ? as->length : 64;
    for (int32_t i = 0; i < alen; i++) alpnBytes[i] = (uint8_t)(as->data[i] & 0xFF);
    ILLVM_QUIC_BUFFER alpnBuf;
    alpnBuf.Length = (uint32_t)alen;
    alpnBuf.Buffer = alpnBytes;

    IllvmQuicConnCtx* ctx = (IllvmQuicConnCtx*)illvm_pal_alloc(sizeof(IllvmQuicConnCtx));
    if (!ctx) return 0;
    ctx->conn = 0; ctx->config = 0; ctx->connected = 0; ctx->failed = 0;
    ctx->connectEvent = CreateEventW(0, 1, 0, 0);

    if (g_quic_api->ConfigurationOpen(g_quic_reg, &alpnBuf, 1u, 0, 0u, 0, &ctx->config) != QUIC_STATUS_SUCCESS) {
        CloseHandle(ctx->connectEvent);
        illvm_pal_free(ctx);
        return 0;
    }

    ILLVM_QUIC_CREDENTIAL_CONFIG cred;
    cred.Type = QUIC_CREDENTIAL_TYPE_NONE;
    cred.Flags = QUIC_CREDENTIAL_FLAG_CLIENT | (ignoreCertErrors ? QUIC_CREDENTIAL_FLAG_NO_CERT_VALIDATION : 0u);
    cred.Certificate = 0; cred.Principal = 0; cred.Reserved = 0; cred.AsyncHandler = 0;
    cred.AllowedCipherSuites = 0; cred.CaCertificateFile = 0;
    if (g_quic_api->ConfigurationLoadCredential(ctx->config, &cred) != QUIC_STATUS_SUCCESS) {
        g_quic_api->ConfigurationClose(ctx->config);
        CloseHandle(ctx->connectEvent);
        illvm_pal_free(ctx);
        return 0;
    }

    if (g_quic_api->ConnectionOpen(g_quic_reg, illvm_quic_conn_cb, ctx, &ctx->conn) != QUIC_STATUS_SUCCESS ||
        g_quic_api->ConnectionStart(ctx->conn, ctx->config, 0u, hostUtf8, (uint16_t)port) != QUIC_STATUS_SUCCESS) {
        if (ctx->conn) g_quic_api->ConnectionClose(ctx->conn);
        g_quic_api->ConfigurationClose(ctx->config);
        CloseHandle(ctx->connectEvent);
        illvm_pal_free(ctx);
        return 0;
    }

    WaitForSingleObject(ctx->connectEvent, (DWORD)(timeoutMs > 0 ? timeoutMs : 10000));
    if (!ctx->connected) {
        g_quic_api->ConnectionShutdown(ctx->conn, 0u, 0u);
        g_quic_api->ConnectionClose(ctx->conn);
        g_quic_api->ConfigurationClose(ctx->config);
        CloseHandle(ctx->connectEvent);
        illvm_pal_free(ctx);
        return 0;
    }
    return (int64_t)(uintptr_t)ctx;
}

void illvm_quic_close_conn(int64_t hConn, int64_t errorCode) {
    if (hConn == 0 || !g_quic_api) return;
    IllvmQuicConnCtx* ctx = (IllvmQuicConnCtx*)(uintptr_t)hConn;
    if (ctx->conn) {
        g_quic_api->ConnectionShutdown(ctx->conn, 0u, (uint64_t)errorCode);
        g_quic_api->ConnectionClose(ctx->conn);
    }
    if (ctx->config) g_quic_api->ConfigurationClose(ctx->config);
    if (ctx->connectEvent) CloseHandle(ctx->connectEvent);
    illvm_pal_free(ctx);
}

int64_t illvm_quic_stream_open(int64_t hConn, int32_t isUnidirectional) {
    if (hConn == 0 || !g_quic_api) return 0;
    IllvmQuicConnCtx* c = (IllvmQuicConnCtx*)(uintptr_t)hConn;
    IllvmQuicStreamCtx* s = (IllvmQuicStreamCtx*)illvm_pal_alloc(sizeof(IllvmQuicStreamCtx));
    if (!s) return 0;
    s->stream = 0; s->recvBuf = 0; s->recvLen = 0; s->recvCap = 0; s->recvPos = 0; s->peerFin = 0; s->lock = 0;
    s->recvEvent = CreateEventW(0, 0, 0, 0);
    if (g_quic_api->StreamOpen(c->conn, isUnidirectional ? 1u : 0u, illvm_quic_stream_cb, s, &s->stream) != QUIC_STATUS_SUCCESS ||
        g_quic_api->StreamStart(s->stream, 0u) != QUIC_STATUS_SUCCESS) {
        if (s->stream) g_quic_api->StreamClose(s->stream);
        CloseHandle(s->recvEvent);
        illvm_pal_free(s);
        return 0;
    }
    return (int64_t)(uintptr_t)s;
}

int32_t illvm_quic_stream_send(int64_t hStream, void* dataArr, int32_t offset, int32_t count, int32_t fin) {
    if (hStream == 0 || !g_quic_api) return -1;
    IllvmQuicStreamCtx* s = (IllvmQuicStreamCtx*)(uintptr_t)hStream;
    uint8_t* copy = count > 0 ? (uint8_t*)illvm_pal_alloc((size_t)count) : 0;
    if (count > 0 && dataArr) {
        uint8_t* src = (uint8_t*)((IllvmArray*)dataArr + 1) + offset;
        for (int32_t i = 0; i < count; i++) copy[i] = src[i];
    }
    ILLVM_QUIC_BUFFER qb;
    qb.Length = (uint32_t)(count > 0 ? count : 0);
    qb.Buffer = copy;
    QUIC_STATUS st = g_quic_api->StreamSend(s->stream, &qb, count > 0 ? 1u : 0u, fin ? 0x0004u : 0u, copy);
    return (st == QUIC_STATUS_SUCCESS) ? count : -1;
}

int32_t illvm_quic_stream_recv(int64_t hStream, void* outArr, int32_t offset, int32_t count) {
    if (hStream == 0 || !outArr || count <= 0) return 0;
    IllvmQuicStreamCtx* s = (IllvmQuicStreamCtx*)(uintptr_t)hStream;
    while (1) {
        quic_spin_lock(&s->lock);
        uint32_t avail = s->recvLen - s->recvPos;
        if (avail > 0u) {
            uint32_t take = avail < (uint32_t)count ? avail : (uint32_t)count;
            uint8_t* dst = (uint8_t*)((IllvmArray*)outArr + 1) + offset;
            for (uint32_t i = 0; i < take; i++) dst[i] = s->recvBuf[s->recvPos + i];
            s->recvPos += take;
            if (s->recvPos == s->recvLen) { s->recvPos = 0; s->recvLen = 0; }
            quic_spin_unlock(&s->lock);
            return (int32_t)take;
        }
        int32_t fin = s->peerFin;
        quic_spin_unlock(&s->lock);
        if (fin) return 0;
        WaitForSingleObject(s->recvEvent, 5000u);
    }
}

void illvm_quic_stream_close(int64_t hStream) {
    if (hStream == 0 || !g_quic_api) return;
    IllvmQuicStreamCtx* s = (IllvmQuicStreamCtx*)(uintptr_t)hStream;
    if (s->stream) g_quic_api->StreamClose(s->stream);
    if (s->recvBuf) illvm_pal_free(s->recvBuf);
    if (s->recvEvent) CloseHandle(s->recvEvent);
    illvm_pal_free(s);
}
