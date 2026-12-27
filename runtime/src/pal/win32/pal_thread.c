/*
 * Win32 平台抽象层 - 原生线程（CreateThread）与轻量读写锁（SRWLOCK）
 */
#include "illvm/pal.h"
#include "illvm/arc.h"

typedef void* HANDLE;
typedef uint32_t DWORD;
typedef int32_t BOOL;
typedef DWORD (__stdcall *Win32ThreadProc)(void* lpParameter);

#define INFINITE             0xFFFFFFFFu
#define WAIT_OBJECT_0        0x00000000u
#define WAIT_ABANDONED_0     0x00000080u
#define WAIT_TIMEOUT         0x00000102u
#define MAXIMUM_WAIT_OBJECTS 64

__declspec(dllimport) HANDLE __stdcall CreateThread(
    void* lpThreadAttributes, size_t dwStackSize, Win32ThreadProc lpStartAddress,
    void* lpParameter, DWORD dwCreationFlags, DWORD* lpThreadId);
__declspec(dllimport) DWORD  __stdcall WaitForSingleObject(HANDLE hHandle, DWORD dwMilliseconds);
__declspec(dllimport) DWORD  __stdcall WaitForMultipleObjects(DWORD nCount, const HANDLE* lpHandles, BOOL bWaitAll, DWORD dwMilliseconds);
__declspec(dllimport) DWORD  __stdcall SignalObjectAndWait(HANDLE hObjectToSignal, HANDLE hObjectToWaitOn, DWORD dwMilliseconds, BOOL bAlertable);
__declspec(dllimport) BOOL   __stdcall CloseHandle(HANDLE hObject);
__declspec(dllimport) void   __stdcall Sleep(DWORD dwMilliseconds);
__declspec(dllimport) BOOL   __stdcall SwitchToThread(void);
__declspec(dllimport) DWORD  __stdcall GetCurrentThreadId(void);
__declspec(dllimport) DWORD  __stdcall GetThreadId(HANDLE Thread);
__declspec(dllimport) void   __stdcall AcquireSRWLockExclusive(void* SRWLock);
__declspec(dllimport) uint8_t __stdcall TryAcquireSRWLockExclusive(void* SRWLock);
__declspec(dllimport) void   __stdcall ReleaseSRWLockExclusive(void* SRWLock);
__declspec(dllimport) BOOL   __stdcall SleepConditionVariableSRW(void* ConditionVariable, void* SRWLock, DWORD dwMilliseconds, uint32_t Flags);
__declspec(dllimport) void   __stdcall WakeConditionVariable(void* ConditionVariable);
__declspec(dllimport) void   __stdcall WakeAllConditionVariable(void* ConditionVariable);
__declspec(dllimport) HANDLE __stdcall CreateEventA(void* lpAttr, BOOL bManualReset, BOOL bInitialState, const char* lpName);
__declspec(dllimport) BOOL   __stdcall SetEvent(HANDLE hEvent);
__declspec(dllimport) BOOL   __stdcall ResetEvent(HANDLE hEvent);
__declspec(dllimport) HANDLE __stdcall CreateMutexA(void* lpAttr, BOOL bInitialOwner, const char* lpName);
__declspec(dllimport) BOOL   __stdcall ReleaseMutex(HANDLE hMutex);
__declspec(dllimport) HANDLE __stdcall CreateSemaphoreA(void* lpAttr, int32_t lInitialCount, int32_t lMaximumCount, const char* lpName);
__declspec(dllimport) BOOL   __stdcall ReleaseSemaphore(HANDLE hSemaphore, int32_t lReleaseCount, int32_t* lpPreviousCount);

typedef struct ThreadStartPack {
    IllvmThreadEntry entry;
    void*            arg;
} ThreadStartPack;

static DWORD __stdcall win32_thread_trampoline(void* param) {
    ThreadStartPack* pack = (ThreadStartPack*)param;
    IllvmThreadEntry entry = pack->entry;
    void* arg = pack->arg;
    illvm_pal_free(pack);
    entry(arg);
    return 0;
}

void* illvm_pal_thread_create(IllvmThreadEntry entry, void* arg) {
    if (!entry) return (void*)0;
    ThreadStartPack* pack = (ThreadStartPack*)illvm_pal_alloc(sizeof(ThreadStartPack));
    if (!pack) return (void*)0;
    pack->entry = entry;
    pack->arg = arg;
    illvm_arc_enter_multithreaded();
    HANDLE h = CreateThread((void*)0, 0, win32_thread_trampoline, pack, 0, (DWORD*)0);
    if (!h) {
        illvm_pal_free(pack);
        return (void*)0;
    }
    return h;
}

void illvm_pal_thread_join(void* handle) {
    if (!handle) return;
    WaitForSingleObject((HANDLE)handle, INFINITE);
    CloseHandle((HANDLE)handle);
}

void illvm_pal_thread_sleep(int32_t milliseconds) {
    if (milliseconds < 0) milliseconds = 0;
    Sleep((DWORD)milliseconds);
}

int32_t illvm_pal_thread_yield(void) {
    return SwitchToThread() ? 1 : 0;
}

int32_t illvm_pal_current_thread_id(void) {
    return (int32_t)GetCurrentThreadId();
}

int32_t illvm_pal_thread_get_id(void* handle) {
    if (!handle) return 0;
    return (int32_t)GetThreadId((HANDLE)handle);
}

typedef struct PalLock {
    void* srw;
    void* cond;
} PalLock;

void* illvm_pal_lock_create(void) {
    /* SRWLOCK 与 CONDITION_VARIABLE 在 Windows x64 上均为 8 字节指针大小，全零即初始化态 */
    return illvm_pal_alloc_zero(sizeof(PalLock));
}

void illvm_pal_lock_enter(void* lock_handle) {
    if (lock_handle) AcquireSRWLockExclusive(&((PalLock*)lock_handle)->srw);
}

int32_t illvm_pal_lock_try_enter(void* lock_handle) {
    if (!lock_handle) return 0;
    return TryAcquireSRWLockExclusive(&((PalLock*)lock_handle)->srw) ? 1 : 0;
}

void illvm_pal_lock_exit(void* lock_handle) {
    if (lock_handle) ReleaseSRWLockExclusive(&((PalLock*)lock_handle)->srw);
}

void illvm_pal_lock_destroy(void* lock_handle) {
    illvm_pal_free(lock_handle);
}

int32_t illvm_pal_lock_wait(void* lock_handle, int32_t timeout_ms) {
    if (!lock_handle) return 0;
    PalLock* lk = (PalLock*)lock_handle;
    DWORD ms = (timeout_ms < 0) ? INFINITE : (DWORD)timeout_ms;
    return SleepConditionVariableSRW(&lk->cond, &lk->srw, ms, 0) ? 1 : 0;
}

void illvm_pal_lock_pulse(void* lock_handle) {
    if (lock_handle) WakeConditionVariable(&((PalLock*)lock_handle)->cond);
}

void illvm_pal_lock_pulse_all(void* lock_handle) {
    if (lock_handle) WakeAllConditionVariable(&((PalLock*)lock_handle)->cond);
}

void* illvm_pal_event_create(int32_t manual_reset, int32_t initial_state) {
    return CreateEventA((void*)0, manual_reset ? 1 : 0, initial_state ? 1 : 0, (const char*)0);
}

int32_t illvm_pal_event_set(void* handle) {
    return handle && SetEvent((HANDLE)handle) ? 1 : 0;
}

int32_t illvm_pal_event_reset(void* handle) {
    return handle && ResetEvent((HANDLE)handle) ? 1 : 0;
}

int32_t illvm_pal_sync_wait(void* handle, int32_t timeout_ms) {
    if (!handle) return 0;
    DWORD ms = (timeout_ms < 0) ? INFINITE : (DWORD)timeout_ms;
    return WaitForSingleObject((HANDLE)handle, ms) == 0 ? 1 : 0;
}

void illvm_pal_sync_close(void* handle) {
    if (handle) CloseHandle((HANDLE)handle);
}

void* illvm_pal_mutex_create(int32_t initial_owner) {
    return CreateMutexA((void*)0, initial_owner ? 1 : 0, (const char*)0);
}

int32_t illvm_pal_mutex_release(void* handle) {
    return handle && ReleaseMutex((HANDLE)handle) ? 1 : 0;
}

void* illvm_pal_semaphore_create(int32_t initial_count, int32_t max_count) {
    return CreateSemaphoreA((void*)0, initial_count, max_count, (const char*)0);
}

int32_t illvm_pal_semaphore_release(void* handle, int32_t release_count) {
    if (!handle) return -1;
    int32_t prev = 0;
    if (!ReleaseSemaphore((HANDLE)handle, release_count, &prev)) return -1;
    return prev;
}

int32_t illvm_pal_sync_wait_multiple(void* const* handles, int32_t count, int32_t wait_all, int32_t timeout_ms) {
    if (!handles || count <= 0 || count > MAXIMUM_WAIT_OBJECTS) return -1;
    DWORD ms = (timeout_ms < 0) ? INFINITE : (DWORD)timeout_ms;
    DWORD r = WaitForMultipleObjects((DWORD)count, (const HANDLE*)handles, wait_all ? 1 : 0, ms);
    if (r >= WAIT_OBJECT_0 && r < WAIT_OBJECT_0 + (DWORD)count)
        return (int32_t)(r - WAIT_OBJECT_0);
    if (r >= WAIT_ABANDONED_0 && r < WAIT_ABANDONED_0 + (DWORD)count)
        return (int32_t)(0x80u + (r - WAIT_ABANDONED_0));
    if (r == WAIT_TIMEOUT)
        return (int32_t)WAIT_TIMEOUT;
    return -1;
}

int32_t illvm_pal_sync_signal_and_wait(void* to_signal, void* to_wait_on, int32_t timeout_ms) {
    if (!to_signal || !to_wait_on) return -1;
    DWORD ms = (timeout_ms < 0) ? INFINITE : (DWORD)timeout_ms;
    DWORD r = SignalObjectAndWait((HANDLE)to_signal, (HANDLE)to_wait_on, ms, 0);
    if (r == WAIT_OBJECT_0)    return 0;
    if (r == WAIT_ABANDONED_0) return 0x80;
    if (r == WAIT_TIMEOUT)     return (int32_t)WAIT_TIMEOUT;
    return -1;
}
