/*
 * Win32 平台抽象层 - 外部 P/Invoke 字符串封送（UTF-8 IllvmString <-> UTF-16 LPCWSTR / ANSI LPCSTR，绝对零 CRT）
 */
#include "illvm/string.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);

typedef uint32_t DWORD;

__declspec(dllimport) int32_t __stdcall MultiByteToWideChar(
    uint32_t CodePage, DWORD dwFlags, const char* lpMultiByteStr, int32_t cbMultiByte,
    uint16_t* lpWideCharStr, int32_t cchWideChar);

#define CP_UTF8 65001U

uint16_t* illvm_marshal_string_to_utf16(IllvmString* s) {
    if (!s) return (uint16_t*)0;
    if (s->length <= 0) {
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

char* illvm_marshal_string_to_ansi(IllvmString* s) {
    if (!s) return (char*)0;
    int32_t len = s->length > 0 ? s->length : 0;
    char* buf = (char*)illvm_pal_alloc((size_t)len + 1);
    if (!buf) return (char*)0;
    if (len > 0) memcpy(buf, s->data, (size_t)len);
    buf[len] = 0;
    return buf;
}

void illvm_marshal_free(void* p) {
    if (p) illvm_pal_free(p);
}
