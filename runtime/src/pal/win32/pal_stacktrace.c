/*
 * Win32 平台抽象层 - 原生调用栈回溯与符号解析（零 CRT，按需动态加载 dbghelp.dll）
 */
#include "illvm/pal.h"
#include "illvm/string.h"

typedef void*    HANDLE;
typedef void*    HMODULE;
typedef uint32_t DWORD;
typedef int32_t  BOOL;
typedef uint16_t WCHAR;

__declspec(dllimport) uint16_t __stdcall RtlCaptureStackBackTrace(
    DWORD FramesToSkip,
    DWORD FramesToCapture,
    void** BackTrace,
    DWORD* BackTraceHash);

__declspec(dllimport) HANDLE  __stdcall GetCurrentProcess(void);
__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

typedef struct IllvmSymbolInfoW {
    uint32_t SizeOfStruct;
    uint32_t TypeIndex;
    uint64_t Reserved[2];
    uint32_t Index;
    uint32_t Size;
    uint64_t ModBase;
    uint32_t Flags;
    uint64_t Value;
    uint64_t Address;
    uint32_t Register;
    uint32_t Scope;
    uint32_t Tag;
    uint32_t NameLen;
    uint32_t MaxNameLen;
    uint16_t Name[256];
} IllvmSymbolInfoW;

typedef struct IllvmImagehlpLineW64 {
    uint32_t SizeOfStruct;
    void*    Key;
    uint32_t LineNumber;
    uint16_t* FileName;
    uint64_t Address;
} IllvmImagehlpLineW64;

typedef BOOL (__stdcall *PFN_SymInitializeW)(HANDLE hProcess, const WCHAR* UserSearchPath, BOOL fInvadeProcess);
typedef BOOL (__stdcall *PFN_SymFromAddrW)(HANDLE hProcess, uint64_t Address, uint64_t* Displacement, IllvmSymbolInfoW* Symbol);
typedef BOOL (__stdcall *PFN_SymGetLineFromAddrW64)(HANDLE hProcess, uint64_t qwAddr, DWORD* pdwDisplacement, IllvmImagehlpLineW64* Line);

static volatile int32_t       g_dbg_state = 0; /* 0=unloaded, 1=loading, 2=ready */
static PFN_SymInitializeW     g_pfn_sym_init = (PFN_SymInitializeW)0;
static PFN_SymFromAddrW       g_pfn_sym_from_addr = (PFN_SymFromAddrW)0;
static PFN_SymGetLineFromAddrW64 g_pfn_sym_line = (PFN_SymGetLineFromAddrW64)0;

static int32_t ensure_dbghelp(void) {
    if (__atomic_load_n(&g_dbg_state, __ATOMIC_ACQUIRE) == 2) {
        return g_pfn_sym_from_addr != (PFN_SymFromAddrW)0;
    }
    int32_t expected = 0;
    if (__atomic_compare_exchange_n(&g_dbg_state, &expected, 1, 0, __ATOMIC_ACQ_REL, __ATOMIC_ACQUIRE)) {
        HMODULE mod = LoadLibraryA("dbghelp.dll");
        if (mod) {
            g_pfn_sym_init = (PFN_SymInitializeW)GetProcAddress(mod, "SymInitializeW");
            g_pfn_sym_from_addr = (PFN_SymFromAddrW)GetProcAddress(mod, "SymFromAddrW");
            g_pfn_sym_line = (PFN_SymGetLineFromAddrW64)GetProcAddress(mod, "SymGetLineFromAddrW64");
            if (g_pfn_sym_init) {
                g_pfn_sym_init(GetCurrentProcess(), (const WCHAR*)0, 1);
            }
        }
        __atomic_store_n(&g_dbg_state, 2, __ATOMIC_RELEASE);
    } else {
        while (__atomic_load_n(&g_dbg_state, __ATOMIC_ACQUIRE) != 2) { }
    }
    return g_pfn_sym_from_addr != (PFN_SymFromAddrW)0;
}

static void st_append_w(uint16_t* buf, int32_t cap, int32_t* len, const uint16_t* s) {
    if (!s) return;
    while (*s && *len < cap - 1) buf[(*len)++] = *s++;
}

static void st_append_ascii(uint16_t* buf, int32_t cap, int32_t* len, const char* s) {
    if (!s) return;
    while (*s && *len < cap - 1) buf[(*len)++] = (uint16_t)(uint8_t)(*s++);
}

static void st_append_hex64(uint16_t* buf, int32_t cap, int32_t* len, uint64_t val) {
    static const char hex[] = "0123456789ABCDEF";
    st_append_ascii(buf, cap, len, "0x");
    int started = 0;
    for (int shift = 60; shift >= 0; shift -= 4) {
        uint8_t d = (uint8_t)((val >> shift) & 0xFu);
        if (d != 0 || started || shift == 0) {
            started = 1;
            if (*len < cap - 1) buf[(*len)++] = (uint16_t)hex[d];
        }
    }
}

static void st_append_u32(uint16_t* buf, int32_t cap, int32_t* len, uint32_t v) {
    uint16_t tmp[12];
    int32_t n = 0;
    if (v == 0) tmp[n++] = (uint16_t)'0';
    else while (v > 0 && n < 11) { tmp[n++] = (uint16_t)('0' + (v % 10)); v /= 10; }
    while (n > 0 && *len < cap - 1) buf[(*len)++] = tmp[--n];
}

/*
 * 捕获原生调用栈并返回行分隔格式：
 *   "<methodOrHex>\t<fileName>\t<line>\t<nativeAddr>\n..."
 */
IllvmString* illvm_stacktrace_capture(int32_t skipFrames, int32_t maxFrames, int32_t needFileInfo) {
    if (skipFrames < 0) skipFrames = 0;
    if (maxFrames <= 0 || maxFrames > 64) maxFrames = 64;

    void* addrs[64];
    uint16_t count = RtlCaptureStackBackTrace((DWORD)skipFrames, (DWORD)maxFrames, addrs, (DWORD*)0);
    if (count == 0 && skipFrames > 0) {
        count = RtlCaptureStackBackTrace(0u, (DWORD)maxFrames, addrs, (DWORD*)0);
    }
    if (count == 0) return illvm_string_alloc(0);

    int32_t hasDbg = ensure_dbghelp();
    HANDLE hProc = GetCurrentProcess();

    uint16_t outBuf[8192];
    int32_t outLen = 0;

    for (uint16_t i = 0; i < count; i++) {
        uint64_t addr = (uint64_t)(uintptr_t)addrs[i];
        if (i > 0 && outLen < 8191) outBuf[outLen++] = (uint16_t)'\n';

        int32_t resolved = 0;
        if (hasDbg) {
            IllvmSymbolInfoW sym;
            volatile uint8_t* zp = (volatile uint8_t*)&sym;
            for (size_t k = 0; k < sizeof(sym); k++) zp[k] = 0u;
            sym.SizeOfStruct = 88u; /* offsetof(SYMBOL_INFOW, Name) on x64 */
            sym.MaxNameLen = 255u;

            uint64_t disp = 0;
            if (g_pfn_sym_from_addr(hProc, addr, &disp, &sym) && sym.Name[0] != 0) {
                st_append_w(outBuf, 8192, &outLen, sym.Name);
                resolved = 1;
            }
        }
        if (!resolved) {
            st_append_hex64(outBuf, 8192, &outLen, addr);
        }

        if (outLen < 8191) outBuf[outLen++] = (uint16_t)'\t';

        uint32_t lineNo = 0;
        if (hasDbg && needFileInfo && g_pfn_sym_line) {
            IllvmImagehlpLineW64 line;
            line.SizeOfStruct = (uint32_t)sizeof(IllvmImagehlpLineW64);
            line.Key = (void*)0;
            line.LineNumber = 0;
            line.FileName = (uint16_t*)0;
            line.Address = 0;
            DWORD ldisp = 0;
            if (g_pfn_sym_line(hProc, addr, &ldisp, &line)) {
                st_append_w(outBuf, 8192, &outLen, line.FileName);
                lineNo = line.LineNumber;
            }
        }

        if (outLen < 8191) outBuf[outLen++] = (uint16_t)'\t';
        st_append_u32(outBuf, 8192, &outLen, lineNo);
        if (outLen < 8191) outBuf[outLen++] = (uint16_t)'\t';
        st_append_hex64(outBuf, 8192, &outLen, addr);
    }

    return illvm_string_from_utf16(outBuf, outLen);
}
