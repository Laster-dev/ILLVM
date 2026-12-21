/*
 * Win32 平台抽象层 - Winsock2 套接字轮询与可用字节查询（绝对零 CRT）
 * 按需通过 LoadLibraryA / GetProcAddress 动态加载 ws2_32.dll，
 * 确保非网络可执行文件永不静态引入 ws2_32.dll 依赖。
 */
#include "illvm/pal.h"

typedef void*     HMODULE;
typedef uintptr_t SOCKET;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

#define ILLVM_FD_SETSIZE 64
#define ILLVM_FIONREAD   0x4004667Fu

typedef struct Win32FdSet {
    uint32_t fd_count;
    SOCKET   fd_array[ILLVM_FD_SETSIZE];
} Win32FdSet;

typedef struct Win32Timeval {
    int32_t tv_sec;
    int32_t tv_usec;
} Win32Timeval;

typedef int (__stdcall *PfnSelect)(
    int nfds,
    Win32FdSet* readfds,
    Win32FdSet* writefds,
    Win32FdSet* exceptfds,
    const Win32Timeval* timeout);

typedef int (__stdcall *PfnIoctlSocket)(
    SOCKET s,
    int32_t cmd,
    uint32_t* argp);

typedef int (__stdcall *PfnWSAGetLastError)(void);

static int32_t            g_ws2_state = 0; /* 0 = unloaded, 1 = loading, 2 = ready */
static PfnSelect          g_pfn_select = (PfnSelect)0;
static PfnIoctlSocket     g_pfn_ioctlsocket = (PfnIoctlSocket)0;
static PfnWSAGetLastError g_pfn_wsa_get_last_error = (PfnWSAGetLastError)0;

static int32_t ensure_ws2(void) {
    if (__atomic_load_n(&g_ws2_state, __ATOMIC_ACQUIRE) == 2) {
        return g_pfn_select != (PfnSelect)0;
    }

    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_ws2_state, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        HMODULE mod = LoadLibraryA("ws2_32.dll");
        if (mod != (HMODULE)0) {
            g_pfn_select = (PfnSelect)GetProcAddress(mod, "select");
            g_pfn_ioctlsocket = (PfnIoctlSocket)GetProcAddress(mod, "ioctlsocket");
            g_pfn_wsa_get_last_error = (PfnWSAGetLastError)GetProcAddress(mod, "WSAGetLastError");
        }
        __atomic_store_n(&g_ws2_state, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_ws2_state, __ATOMIC_ACQUIRE) != 2) {
            /* 等待初始化线程完成符号解析 */
        }
    }

    return g_pfn_select != (PfnSelect)0;
}

/*
 * 轮询单个套接字状态：
 *   mode: 0 = SelectRead, 1 = SelectWrite, 2 = SelectError
 *   microSeconds < 0 表示无限阻塞等待（NULL timeout）
 * 返回值：1 = 就绪，0 = 超时，-1 = 错误
 */
int32_t illvm_sock_poll(int64_t sockHandle, int32_t microSeconds, int32_t mode) {
    if (sockHandle < 0 || mode < 0 || mode > 2) return -1;
    if (!ensure_ws2() || g_pfn_select == (PfnSelect)0) return -1;

    Win32FdSet fds;
    fds.fd_count = 1;
    fds.fd_array[0] = (SOCKET)sockHandle;

    Win32Timeval tv;
    const Win32Timeval* tv_ptr = (const Win32Timeval*)0;
    if (microSeconds >= 0) {
        tv.tv_sec = microSeconds / 1000000;
        tv.tv_usec = microSeconds % 1000000;
        tv_ptr = &tv;
    }

    Win32FdSet* read_fds = (mode == 0) ? &fds : (Win32FdSet*)0;
    Win32FdSet* write_fds = (mode == 1) ? &fds : (Win32FdSet*)0;
    Win32FdSet* except_fds = (mode == 2) ? &fds : (Win32FdSet*)0;

    int rc = g_pfn_select(0, read_fds, write_fds, except_fds, tv_ptr);
    if (rc < 0) return -1;
    return rc > 0 ? 1 : 0;
}

/*
 * 查询套接字接收缓冲区中当前可读字节数（FIONREAD）。
 * 成功返回非负字节数，失败返回 -1。
 */
int32_t illvm_sock_available(int64_t sockHandle) {
    if (sockHandle < 0) return -1;
    if (!ensure_ws2() || g_pfn_ioctlsocket == (PfnIoctlSocket)0) return -1;

    uint32_t avail = 0;
    int rc = g_pfn_ioctlsocket((SOCKET)sockHandle, (int32_t)ILLVM_FIONREAD, &avail);
    if (rc != 0) return -1;
    if (avail > 0x7FFFFFFFu) return 0x7FFFFFFF;
    return (int32_t)avail;
}

/*
 * 获取当前线程最近一次 Winsock 错误码（WSAGetLastError）。
 */
int32_t illvm_sock_last_error(void) {
    if (!ensure_ws2() || g_pfn_wsa_get_last_error == (PfnWSAGetLastError)0) return 0;
    return (int32_t)g_pfn_wsa_get_last_error();
}
