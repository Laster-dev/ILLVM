/*
 * Win32 平台抽象层 - COM / ComWrappers (IUnknown CCW/RCW) / WinRT (combase.dll)
 * 动态加载 ole32.dll / oleaut32.dll / combase.dll，绝对零 CRT。
 */
#include "illvm/pal.h"
#include "illvm/arc.h"

typedef void*    HMODULE;
typedef void*    HANDLE;
typedef uint32_t DWORD;
typedef int32_t  HRESULT;
typedef uint32_t ULONG;

#define S_OK_COM         ((HRESULT)0x00000000)
#define E_NOINTERFACE    ((HRESULT)0x80004002)
#define E_POINTER        ((HRESULT)0x80004003)
#define E_FAIL           ((HRESULT)0x80004005)
#define E_NOTIMPL        ((HRESULT)0x80004001)
#define COINIT_MULTITHREADED 0x0u

typedef struct IllvmGuid {
    uint32_t Data1;
    uint16_t Data2;
    uint16_t Data3;
    uint8_t  Data4[8];
} IllvmGuid;

typedef struct IllvmComInterfaceEntry {
    IllvmGuid iid;
    void*     vtable;
} IllvmComInterfaceEntry;

/* IUnknown vtable layout */
typedef struct IllvmIUnknownVtbl {
    HRESULT (__stdcall *QueryInterface)(void* self, const IllvmGuid* riid, void** ppvObject);
    ULONG   (__stdcall *AddRef)(void* self);
    ULONG   (__stdcall *Release)(void* self);
} IllvmIUnknownVtbl;

/* Per-interface dispatch header: MUST match ComInterfaceDispatch layout (field 0 = vtable) */
typedef struct IllvmComDispatchSlot {
    void*  vtable;
    void*  ccw_root; /* back-pointer to IllvmCcwHeader */
} IllvmComDispatchSlot;

typedef struct IllvmCcwHeader {
    IllvmComDispatchSlot  iunknown_slot; /* offset 0: IUnknown* */
    void*                 managed_obj;   /* ARC-retained while com_ref_count > 0 */
    volatile int32_t      com_ref_count;
    int32_t               entry_count;
    IllvmComInterfaceEntry* entries;
    IllvmComDispatchSlot*   slots;
} IllvmCcwHeader;

__declspec(dllimport) HMODULE __stdcall LoadLibraryA(const char* lpLibFileName);
__declspec(dllimport) void*   __stdcall GetProcAddress(HMODULE hModule, const char* lpProcName);

typedef HRESULT (__stdcall *PFN_CoInitializeEx)(void* pvReserved, DWORD dwCoInit);
typedef void    (__stdcall *PFN_CoUninitialize)(void);
typedef HRESULT (__stdcall *PFN_CoCreateInstance)(const IllvmGuid* rclsid, void* pUnkOuter, DWORD dwClsContext, const IllvmGuid* riid, void** ppv);
typedef void*   (__stdcall *PFN_CoTaskMemAlloc)(size_t cb);
typedef void*   (__stdcall *PFN_CoTaskMemRealloc)(void* pv, size_t cb);
typedef void    (__stdcall *PFN_CoTaskMemFree)(void* pv);

typedef uint16_t* (__stdcall *PFN_SysAllocStringLen)(const uint16_t* strIn, uint32_t ui);
typedef void      (__stdcall *PFN_SysFreeString)(uint16_t* bstrString);
typedef uint32_t  (__stdcall *PFN_SysStringLen)(uint16_t* pbstr);

typedef HRESULT (__stdcall *PFN_RoInitialize)(int32_t initType);
typedef void    (__stdcall *PFN_RoUninitialize)(void);
typedef HRESULT (__stdcall *PFN_RoGetActivationFactory)(void* activatableClassId, const IllvmGuid* iid, void** factory);
typedef HRESULT (__stdcall *PFN_RoActivateInstance)(void* activatableClassId, void** instance);
typedef HRESULT (__stdcall *PFN_WindowsCreateString)(const uint16_t* sourceString, uint32_t length, void** string);
typedef HRESULT (__stdcall *PFN_WindowsDeleteString)(void* string);
typedef const uint16_t* (__stdcall *PFN_WindowsGetStringRawBuffer)(void* string, uint32_t* length);

static PFN_CoInitializeEx            g_co_init = (PFN_CoInitializeEx)0;
static PFN_CoUninitialize            g_co_uninit = (PFN_CoUninitialize)0;
static PFN_CoCreateInstance          g_co_create = (PFN_CoCreateInstance)0;
static PFN_CoTaskMemAlloc            g_co_alloc = (PFN_CoTaskMemAlloc)0;
static PFN_CoTaskMemRealloc          g_co_realloc = (PFN_CoTaskMemRealloc)0;
static PFN_CoTaskMemFree             g_co_free = (PFN_CoTaskMemFree)0;
static PFN_SysAllocStringLen         g_sys_alloc_str = (PFN_SysAllocStringLen)0;
static PFN_SysFreeString             g_sys_free_str = (PFN_SysFreeString)0;
static PFN_SysStringLen              g_sys_str_len = (PFN_SysStringLen)0;
static PFN_RoInitialize              g_ro_init = (PFN_RoInitialize)0;
static PFN_RoUninitialize            g_ro_uninit = (PFN_RoUninitialize)0;
static PFN_RoGetActivationFactory    g_ro_get_factory = (PFN_RoGetActivationFactory)0;
static PFN_RoActivateInstance        g_ro_activate = (PFN_RoActivateInstance)0;
static PFN_WindowsCreateString       g_win_create_str = (PFN_WindowsCreateString)0;
static PFN_WindowsDeleteString       g_win_delete_str = (PFN_WindowsDeleteString)0;
static PFN_WindowsGetStringRawBuffer g_win_get_str_buf = (PFN_WindowsGetStringRawBuffer)0;
static volatile int32_t              g_com_loaded = 0;

static void ensure_com_loaded(void) {
    if (__atomic_load_n(&g_com_loaded, __ATOMIC_ACQUIRE)) return;
    HMODULE ole32 = LoadLibraryA("ole32.dll");
    if (ole32) {
        g_co_init    = (PFN_CoInitializeEx)GetProcAddress(ole32, "CoInitializeEx");
        g_co_uninit  = (PFN_CoUninitialize)GetProcAddress(ole32, "CoUninitialize");
        g_co_create  = (PFN_CoCreateInstance)GetProcAddress(ole32, "CoCreateInstance");
        g_co_alloc   = (PFN_CoTaskMemAlloc)GetProcAddress(ole32, "CoTaskMemAlloc");
        g_co_realloc = (PFN_CoTaskMemRealloc)GetProcAddress(ole32, "CoTaskMemRealloc");
        g_co_free    = (PFN_CoTaskMemFree)GetProcAddress(ole32, "CoTaskMemFree");
    }
    HMODULE oleaut32 = LoadLibraryA("oleaut32.dll");
    if (oleaut32) {
        g_sys_alloc_str = (PFN_SysAllocStringLen)GetProcAddress(oleaut32, "SysAllocStringLen");
        g_sys_free_str  = (PFN_SysFreeString)GetProcAddress(oleaut32, "SysFreeString");
        g_sys_str_len   = (PFN_SysStringLen)GetProcAddress(oleaut32, "SysStringLen");
    }
    HMODULE combase = LoadLibraryA("combase.dll");
    if (combase) {
        g_ro_init         = (PFN_RoInitialize)GetProcAddress(combase, "RoInitialize");
        g_ro_uninit       = (PFN_RoUninitialize)GetProcAddress(combase, "RoUninitialize");
        g_ro_get_factory  = (PFN_RoGetActivationFactory)GetProcAddress(combase, "RoGetActivationFactory");
        g_ro_activate     = (PFN_RoActivateInstance)GetProcAddress(combase, "RoActivateInstance");
        g_win_create_str  = (PFN_WindowsCreateString)GetProcAddress(combase, "WindowsCreateString");
        g_win_delete_str  = (PFN_WindowsDeleteString)GetProcAddress(combase, "WindowsDeleteString");
        g_win_get_str_buf = (PFN_WindowsGetStringRawBuffer)GetProcAddress(combase, "WindowsGetStringRawBuffer");
    }
    __atomic_store_n(&g_com_loaded, 1, __ATOMIC_RELEASE);
}

static int guid_equals(const IllvmGuid* a, const IllvmGuid* b) {
    if (!a || !b) return 0;
    if (a->Data1 != b->Data1 || a->Data2 != b->Data2 || a->Data3 != b->Data3) return 0;
    for (int i = 0; i < 8; i++) {
        if (a->Data4[i] != b->Data4[i]) return 0;
    }
    return 1;
}

static const IllvmGuid IID_IUNKNOWN_VAL = {
    0x00000000u, 0x0000u, 0x0000u,
    { 0xC0u, 0x00u, 0x00u, 0x00u, 0x00u, 0x00u, 0x00u, 0x46u }
};

/* === 原生 IUnknown CCW 虚表实现（支持 ComInterfaceDispatch） === */

static HRESULT __stdcall ccw_query_interface(void* self, const IllvmGuid* riid, void** ppvObject) {
    if (!ppvObject) return E_POINTER;
    *ppvObject = (void*)0;
    if (!self || !riid) return E_NOINTERFACE;

    IllvmComDispatchSlot* slot = (IllvmComDispatchSlot*)self;
    IllvmCcwHeader* ccw = (IllvmCcwHeader*)slot->ccw_root;
    if (!ccw) return E_NOINTERFACE;

    if (guid_equals(riid, &IID_IUNKNOWN_VAL)) {
        __atomic_add_fetch(&ccw->com_ref_count, 1, __ATOMIC_ACQ_REL);
        *ppvObject = &ccw->iunknown_slot;
        return S_OK_COM;
    }

    for (int32_t i = 0; i < ccw->entry_count; i++) {
        if (guid_equals(riid, &ccw->entries[i].iid)) {
            __atomic_add_fetch(&ccw->com_ref_count, 1, __ATOMIC_ACQ_REL);
            *ppvObject = &ccw->slots[i];
            return S_OK_COM;
        }
    }
    return E_NOINTERFACE;
}

static ULONG __stdcall ccw_add_ref(void* self) {
    if (!self) return 0;
    IllvmComDispatchSlot* slot = (IllvmComDispatchSlot*)self;
    IllvmCcwHeader* ccw = (IllvmCcwHeader*)slot->ccw_root;
    if (!ccw) return 0;
    return (ULONG)__atomic_add_fetch(&ccw->com_ref_count, 1, __ATOMIC_ACQ_REL);
}

static ULONG __stdcall ccw_release(void* self) {
    if (!self) return 0;
    IllvmComDispatchSlot* slot = (IllvmComDispatchSlot*)self;
    IllvmCcwHeader* ccw = (IllvmCcwHeader*)slot->ccw_root;
    if (!ccw) return 0;
    int32_t rc = __atomic_sub_fetch(&ccw->com_ref_count, 1, __ATOMIC_ACQ_REL);
    if (rc == 0) {
        void* obj = ccw->managed_obj;
        ccw->managed_obj = (void*)0;
        if (ccw->entries) illvm_pal_free(ccw->entries);
        if (ccw->slots)   illvm_pal_free(ccw->slots);
        illvm_pal_free(ccw);
        if (obj) illvm_arc_release(obj);
    }
    return (ULONG)(rc < 0 ? 0 : rc);
}

static IllvmIUnknownVtbl g_ccw_iunknown_vtbl = {
    ccw_query_interface,
    ccw_add_ref,
    ccw_release
};

void illvm_pal_com_get_iunknown_impl(void** out_qi, void** out_addref, void** out_release) {
    if (out_qi)      *out_qi      = (void*)ccw_query_interface;
    if (out_addref)  *out_addref  = (void*)ccw_add_ref;
    if (out_release) *out_release = (void*)ccw_release;
}

void* illvm_pal_com_create_ccw(void* managed_obj, const IllvmComInterfaceEntry* entries, int32_t count) {
    if (!managed_obj) return (void*)0;
    IllvmCcwHeader* ccw = (IllvmCcwHeader*)illvm_pal_alloc_zero(sizeof(IllvmCcwHeader));
    if (!ccw) return (void*)0;

    ccw->iunknown_slot.vtable = &g_ccw_iunknown_vtbl;
    ccw->iunknown_slot.ccw_root = ccw;
    ccw->managed_obj = managed_obj;
    ccw->com_ref_count = 1;
    ccw->entry_count = count > 0 ? count : 0;

    if (count > 0 && entries) {
        ccw->entries = (IllvmComInterfaceEntry*)illvm_pal_alloc((size_t)count * sizeof(IllvmComInterfaceEntry));
        ccw->slots   = (IllvmComDispatchSlot*)illvm_pal_alloc((size_t)count * sizeof(IllvmComDispatchSlot));
        if (!ccw->entries || !ccw->slots) {
            if (ccw->entries) illvm_pal_free(ccw->entries);
            if (ccw->slots)   illvm_pal_free(ccw->slots);
            illvm_pal_free(ccw);
            return (void*)0;
        }
        for (int32_t i = 0; i < count; i++) {
            ccw->entries[i] = entries[i];
            ccw->slots[i].vtable = entries[i].vtable;
            ccw->slots[i].ccw_root = ccw;
        }
    }

    illvm_arc_retain(managed_obj);
    return &ccw->iunknown_slot;
}

void* illvm_pal_com_dispatch_get_instance(void* dispatch_ptr) {
    if (!dispatch_ptr) return (void*)0;
    IllvmComDispatchSlot* slot = (IllvmComDispatchSlot*)dispatch_ptr;
    IllvmCcwHeader* ccw = (IllvmCcwHeader*)slot->ccw_root;
    if (!ccw || !ccw->managed_obj) return (void*)0;
    illvm_arc_retain(ccw->managed_obj);
    return ccw->managed_obj;
}

/* === 原生 COM IUnknown 调用（适用于任意 CCW 或 Win32/WinRT RCW） === */

int32_t illvm_pal_com_query_interface(void* unk, const IllvmGuid* iid, void** out_ppv) {
    if (!unk || !iid || !out_ppv) return E_POINTER;
    *out_ppv = (void*)0;
    IllvmIUnknownVtbl* vtbl = *(IllvmIUnknownVtbl**)unk;
    if (!vtbl || !vtbl->QueryInterface) return E_NOINTERFACE;
    return vtbl->QueryInterface(unk, iid, out_ppv);
}

int32_t illvm_pal_com_add_ref(void* unk) {
    if (!unk) return 0;
    IllvmIUnknownVtbl* vtbl = *(IllvmIUnknownVtbl**)unk;
    if (!vtbl || !vtbl->AddRef) return 0;
    return (int32_t)vtbl->AddRef(unk);
}

int32_t illvm_pal_com_release(void* unk) {
    if (!unk) return 0;
    IllvmIUnknownVtbl* vtbl = *(IllvmIUnknownVtbl**)unk;
    if (!vtbl || !vtbl->Release) return 0;
    return (int32_t)vtbl->Release(unk);
}

/* === ole32 / oleaut32 / combase 桥接 === */

int32_t illvm_pal_com_initialize(uint32_t coinit) {
    ensure_com_loaded();
    if (!g_co_init) return E_NOTIMPL;
    return g_co_init((void*)0, coinit);
}

void illvm_pal_com_uninitialize(void) {
    ensure_com_loaded();
    if (g_co_uninit) g_co_uninit();
}

int32_t illvm_pal_com_create_instance(const IllvmGuid* clsid, uint32_t clsctx, const IllvmGuid* iid, void** out_ppv) {
    ensure_com_loaded();
    if (!out_ppv) return E_POINTER;
    *out_ppv = (void*)0;
    if (!g_co_create || !clsid || !iid) return E_NOTIMPL;
    return g_co_create(clsid, (void*)0, clsctx, iid, out_ppv);
}

void* illvm_pal_com_task_mem_alloc(size_t cb) {
    ensure_com_loaded();
    if (g_co_alloc) return g_co_alloc(cb);
    return illvm_pal_alloc(cb);
}

void* illvm_pal_com_task_mem_realloc(void* pv, size_t cb) {
    ensure_com_loaded();
    if (g_co_realloc) return g_co_realloc(pv, cb);
    return illvm_pal_alloc(cb);
}

void illvm_pal_com_task_mem_free(void* pv) {
    if (!pv) return;
    ensure_com_loaded();
    if (g_co_free) g_co_free(pv);
    else illvm_pal_free(pv);
}

void* illvm_pal_com_bstr_alloc(const uint16_t* chars, int32_t len) {
    ensure_com_loaded();
    if (!g_sys_alloc_str) return (void*)0;
    return (void*)g_sys_alloc_str(chars, (uint32_t)(len < 0 ? 0 : len));
}

void illvm_pal_com_bstr_free(void* bstr) {
    if (!bstr) return;
    ensure_com_loaded();
    if (g_sys_free_str) g_sys_free_str((uint16_t*)bstr);
}

int32_t illvm_pal_com_bstr_len(void* bstr) {
    if (!bstr) return 0;
    ensure_com_loaded();
    if (!g_sys_str_len) return 0;
    return (int32_t)g_sys_str_len((uint16_t*)bstr);
}

int32_t illvm_pal_winrt_init(int32_t init_type) {
    ensure_com_loaded();
    if (!g_ro_init) return E_NOTIMPL;
    return g_ro_init(init_type);
}

void illvm_pal_winrt_uninit(void) {
    ensure_com_loaded();
    if (g_ro_uninit) g_ro_uninit();
}

int32_t illvm_pal_winrt_hstring_create(const uint16_t* chars, int32_t len, void** out_hstr) {
    ensure_com_loaded();
    if (!out_hstr) return E_POINTER;
    *out_hstr = (void*)0;
    if (!g_win_create_str) return E_NOTIMPL;
    return g_win_create_str(chars, (uint32_t)(len < 0 ? 0 : len), out_hstr);
}

int32_t illvm_pal_winrt_hstring_delete(void* hstr) {
    if (!hstr) return S_OK_COM;
    ensure_com_loaded();
    if (!g_win_delete_str) return E_NOTIMPL;
    return g_win_delete_str(hstr);
}

const uint16_t* illvm_pal_winrt_hstring_buffer(void* hstr, int32_t* out_len) {
    if (out_len) *out_len = 0;
    if (!hstr) return (const uint16_t*)0;
    ensure_com_loaded();
    if (!g_win_get_str_buf) return (const uint16_t*)0;
    uint32_t len = 0;
    const uint16_t* buf = g_win_get_str_buf(hstr, &len);
    if (out_len) *out_len = (int32_t)len;
    return buf;
}

int32_t illvm_pal_winrt_get_activation_factory(void* hstr_class_id, const IllvmGuid* iid, void** out_factory) {
    ensure_com_loaded();
    if (!out_factory) return E_POINTER;
    *out_factory = (void*)0;
    if (!g_ro_get_factory || !hstr_class_id || !iid) return E_NOTIMPL;
    return g_ro_get_factory(hstr_class_id, iid, out_factory);
}

int32_t illvm_pal_winrt_activate_instance(void* hstr_class_id, void** out_instance) {
    ensure_com_loaded();
    if (!out_instance) return E_POINTER;
    *out_instance = (void*)0;
    if (!g_ro_activate || !hstr_class_id) return E_NOTIMPL;
    return g_ro_activate(hstr_class_id, out_instance);
}
