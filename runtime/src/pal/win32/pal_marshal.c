/*
 * Win32 平台抽象层 - 外部 P/Invoke 字符串封送（UTF-16 IllvmString <-> LPCWSTR 零拷贝 / ANSI LPCSTR，绝对零 CRT）
 */
#include "illvm/string.h"
#include "illvm/pal.h"

typedef uint32_t DWORD;

__declspec(dllimport) int32_t __stdcall MultiByteToWideChar(
    uint32_t CodePage, DWORD dwFlags, const char* lpMultiByteStr, int32_t cbMultiByte,
    uint16_t* lpWideCharStr, int32_t cchWideChar);

__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage, DWORD dwFlags, const uint16_t* lpWideCharStr, int32_t cchWideChar,
    char* lpMultiByteStr, int32_t cbMultiByte, const char* lpDefaultChar, int32_t* lpUsedDefaultChar);

#define CP_ACP 0U

/* UTF-16 IllvmString 的 data[] 本身即是以 L'\0' 结尾的 UTF-16LE，直接零拷贝返回！ */
uint16_t* illvm_marshal_string_to_utf16(IllvmString* s) {
    return s ? s->data : (uint16_t*)0;
}

uint16_t* illvm_marshal_str_to_utf16(IllvmString* s) {
    return s ? s->data : (uint16_t*)0;
}

void illvm_marshal_free_utf16(void* p) {
    (void)p;
}

char* illvm_marshal_string_to_ansi(IllvmString* s) {
    if (!s) return (char*)0;
    if (s->length <= 0) {
        char* empty = (char*)illvm_pal_alloc(1);
        if (empty) empty[0] = '\0';
        return empty;
    }
    int32_t alen = WideCharToMultiByte(CP_ACP, 0, s->data, s->length, (char*)0, 0, (const char*)0, (int32_t*)0);
    if (alen <= 0) {
        char* empty = (char*)illvm_pal_alloc(1);
        if (empty) empty[0] = '\0';
        return empty;
    }
    char* buf = (char*)illvm_pal_alloc((size_t)alen + 1);
    if (!buf) return (char*)0;
    WideCharToMultiByte(CP_ACP, 0, s->data, s->length, buf, alen, (const char*)0, (int32_t*)0);
    buf[alen] = '\0';
    return buf;
}

char* illvm_marshal_str_to_ansi(IllvmString* s) {
    return illvm_marshal_string_to_ansi(s);
}

IllvmString* illvm_marshal_utf16_to_str(const uint16_t* w) {
    if (!w) return (IllvmString*)0;
    return illvm_string_from_utf16(w, -1);
}

IllvmString* illvm_marshal_ansi_to_str(const char* a) {
    if (!a) return (IllvmString*)0;
    int32_t wlen = MultiByteToWideChar(CP_ACP, 0, a, -1, (uint16_t*)0, 0);
    if (wlen <= 1) return illvm_string_alloc(0);
    IllvmString* s = illvm_string_alloc(wlen - 1);
    MultiByteToWideChar(CP_ACP, 0, a, -1, s->data, wlen);
    s->data[wlen - 1] = 0;
    return s;
}

void illvm_marshal_free(void* p) {
    if (p) illvm_pal_free(p);
}
