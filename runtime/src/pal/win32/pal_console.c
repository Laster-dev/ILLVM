/*
 * Win32 平台抽象层 - 完整控制台子系统（纯 kernel32.dll，绝对零 CRT）
 * 覆盖颜色、清屏、标题、光标、窗口/缓冲区、键盘输入、代码页、蜂鸣与 Ctrl+C 信号处理。
 */
#include "illvm/pal.h"

typedef void*    HANDLE;
typedef uint32_t DWORD;
typedef uint16_t WORD;
typedef int16_t  SHORT;
typedef int32_t  BOOL;
typedef uint16_t WCHAR;

#define STD_INPUT_HANDLE       ((DWORD)-10)
#define STD_OUTPUT_HANDLE      ((DWORD)-11)
#define STD_ERROR_HANDLE       ((DWORD)-12)
#define FILE_TYPE_CHAR         0x0002
#define ENABLE_PROCESSED_INPUT 0x0001
#define KEY_EVENT              0x0001

#define RIGHT_ALT_PRESSED      0x0001
#define LEFT_ALT_PRESSED       0x0002
#define RIGHT_CTRL_PRESSED     0x0004
#define LEFT_CTRL_PRESSED      0x0008
#define SHIFT_PRESSED          0x0010
#define NUMLOCK_ON             0x0020
#define CAPSLOCK_ON            0x0080

#define VK_SHIFT   0x10
#define VK_CONTROL 0x11
#define VK_MENU    0x12
#define VK_CAPITAL 0x14
#define VK_NUMLOCK 0x90
#define VK_SCROLL  0x91

typedef struct { SHORT X; SHORT Y; } COORD;
typedef struct { SHORT Left; SHORT Top; SHORT Right; SHORT Bottom; } SMALL_RECT;

typedef struct {
    COORD      dwSize;
    COORD      dwCursorPosition;
    WORD       wAttributes;
    SMALL_RECT srWindow;
    COORD      dwMaximumWindowSize;
} CONSOLE_SCREEN_BUFFER_INFO;

typedef struct {
    DWORD dwSize;
    BOOL  bVisible;
} CONSOLE_CURSOR_INFO;

typedef struct {
    union { WCHAR UnicodeChar; char AsciiChar; } Char;
    WORD Attributes;
} CHAR_INFO;

typedef struct {
    BOOL  bKeyDown;
    WORD  wRepeatCount;
    WORD  wVirtualKeyCode;
    WORD  wVirtualScanCode;
    union { WCHAR UnicodeChar; char AsciiChar; } uChar;
    DWORD dwControlKeyState;
} KEY_EVENT_RECORD;

typedef struct {
    WORD EventType;
    WORD _pad;
    union {
        KEY_EVENT_RECORD KeyEvent;
        uint32_t         Raw[4];
    } Event;
} INPUT_RECORD;

typedef BOOL (__stdcall *PHANDLER_ROUTINE)(DWORD dwCtrlType);

__declspec(dllimport) HANDLE __stdcall GetStdHandle(DWORD nStdHandle);
__declspec(dllimport) DWORD  __stdcall GetFileType(HANDLE hFile);
__declspec(dllimport) BOOL   __stdcall GetConsoleMode(HANDLE hConsoleHandle, DWORD* lpMode);
__declspec(dllimport) BOOL   __stdcall SetConsoleMode(HANDLE hConsoleHandle, DWORD dwMode);
__declspec(dllimport) BOOL   __stdcall GetConsoleScreenBufferInfo(HANDLE hConsoleOutput, CONSOLE_SCREEN_BUFFER_INFO* lpConsoleScreenBufferInfo);
__declspec(dllimport) BOOL   __stdcall SetConsoleTextAttribute(HANDLE hConsoleOutput, WORD wAttributes);
__declspec(dllimport) BOOL   __stdcall SetConsoleCursorPosition(HANDLE hConsoleOutput, COORD dwCursorPosition);
__declspec(dllimport) BOOL   __stdcall GetConsoleCursorInfo(HANDLE hConsoleOutput, CONSOLE_CURSOR_INFO* lpConsoleCursorInfo);
__declspec(dllimport) BOOL   __stdcall SetConsoleCursorInfo(HANDLE hConsoleOutput, const CONSOLE_CURSOR_INFO* lpConsoleCursorInfo);
__declspec(dllimport) BOOL   __stdcall FillConsoleOutputCharacterW(HANDLE hConsoleOutput, WCHAR cCharacter, DWORD nLength, COORD dwWriteCoord, DWORD* lpNumberOfCharsWritten);
__declspec(dllimport) BOOL   __stdcall FillConsoleOutputAttribute(HANDLE hConsoleOutput, WORD wAttribute, DWORD nLength, COORD dwWriteCoord, DWORD* lpNumberOfAttrsWritten);
__declspec(dllimport) BOOL   __stdcall SetConsoleWindowInfo(HANDLE hConsoleOutput, BOOL bAbsolute, const SMALL_RECT* lpConsoleWindow);
__declspec(dllimport) BOOL   __stdcall SetConsoleScreenBufferSize(HANDLE hConsoleOutput, COORD dwSize);
__declspec(dllimport) COORD  __stdcall GetLargestConsoleWindowSize(HANDLE hConsoleOutput);
__declspec(dllimport) BOOL   __stdcall ScrollConsoleScreenBufferW(HANDLE hConsoleOutput, const SMALL_RECT* lpScrollRectangle, const SMALL_RECT* lpClipRectangle, COORD dwDestinationOrigin, const CHAR_INFO* lpFill);
__declspec(dllimport) DWORD  __stdcall GetConsoleTitleW(uint16_t* lpConsoleTitle, DWORD nSize);
__declspec(dllimport) BOOL   __stdcall SetConsoleTitleW(const uint16_t* lpConsoleTitle);
__declspec(dllimport) BOOL   __stdcall PeekConsoleInputW(HANDLE hConsoleInput, INPUT_RECORD* lpBuffer, DWORD nLength, DWORD* lpNumberOfEventsRead);
__declspec(dllimport) BOOL   __stdcall ReadConsoleInputW(HANDLE hConsoleInput, INPUT_RECORD* lpBuffer, DWORD nLength, DWORD* lpNumberOfEventsRead);
__declspec(dllimport) BOOL   __stdcall WriteFile(HANDLE hFile, const void* lpBuffer, DWORD nNumberOfBytesToWrite, DWORD* lpNumberOfBytesWritten, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall ReadFile(HANDLE hFile, void* lpBuffer, DWORD nNumberOfBytesToRead, DWORD* lpNumberOfBytesRead, void* lpOverlapped);
__declspec(dllimport) BOOL   __stdcall WriteConsoleW(HANDLE hConsoleOutput, const void* lpBuffer, DWORD nNumberOfCharsToWrite, DWORD* lpNumberOfCharsWritten, void* lpReserved);
__declspec(dllimport) BOOL   __stdcall ReadConsoleW(HANDLE hConsoleInput, void* lpBuffer, DWORD nNumberOfCharsToRead, DWORD* lpNumberOfCharsRead, void* pInputControl);
__declspec(dllimport) BOOL   __stdcall Beep(DWORD dwFreq, DWORD dwDuration);
__declspec(dllimport) uint32_t __stdcall GetConsoleCP(void);
__declspec(dllimport) BOOL   __stdcall SetConsoleCP(uint32_t wCodePageID);
__declspec(dllimport) uint32_t __stdcall GetConsoleOutputCP(void);
__declspec(dllimport) BOOL   __stdcall SetConsoleOutputCP(uint32_t wCodePageID);
__declspec(dllimport) BOOL   __stdcall SetConsoleCtrlHandler(PHANDLER_ROUTINE HandlerRoutine, BOOL Add);
__declspec(dllimport) int32_t __stdcall WideCharToMultiByte(
    uint32_t CodePage, DWORD dwFlags,
    const WCHAR* lpWideCharStr, int32_t cchWideChar,
    char* lpMultiByteStr, int32_t cbMultiByte,
    const char* lpDefaultChar, BOOL* lpUsedDefaultChar);
__declspec(dllimport) int32_t __stdcall MultiByteToWideChar(
    uint32_t CodePage, DWORD dwFlags,
    const char* lpMultiByteStr, int32_t cbMultiByte,
    WCHAR* lpWideCharStr, int32_t cchWideChar);

static WORD g_default_attrs = 0x07;
static int32_t g_default_attrs_init = 0;
static IllvmCtrlHandler g_ctrl_handler = (IllvmCtrlHandler)0;
static int32_t g_ctrl_handler_installed = 0;

static HANDLE get_std_handle(int32_t stream) {
    if (stream == ILLVM_STD_IN)  return GetStdHandle(STD_INPUT_HANDLE);
    if (stream == ILLVM_STD_OUT) return GetStdHandle(STD_OUTPUT_HANDLE);
    if (stream == ILLVM_STD_ERR) return GetStdHandle(STD_ERROR_HANDLE);
    return (HANDLE)0;
}

static void ensure_default_attrs(HANDLE hOut) {
    if (!g_default_attrs_init && hOut) {
        CONSOLE_SCREEN_BUFFER_INFO csbi;
        if (GetConsoleScreenBufferInfo(hOut, &csbi)) {
            g_default_attrs = csbi.wAttributes;
            g_default_attrs_init = 1;
        }
    }
}

static int32_t is_modifier_vk(WORD vk) {
    return vk == VK_SHIFT || vk == VK_CONTROL || vk == VK_MENU ||
           vk == VK_CAPITAL || vk == VK_NUMLOCK || vk == VK_SCROLL;
}

void* illvm_pal_console_get_std_handle(int32_t stream) {
    return get_std_handle(stream);
}

int32_t illvm_pal_console_is_redirected(int32_t stream) {
    HANDLE h = get_std_handle(stream);
    if (!h || h == (HANDLE)(intptr_t)-1) return 1;
    if (GetFileType(h) != FILE_TYPE_CHAR) return 1;
    DWORD mode = 0;
    if (!GetConsoleMode(h, &mode)) return 1;
    return 0;
}

int32_t illvm_pal_stream_read(int32_t stream, void* buf, uint32_t len) {
    HANDLE h = get_std_handle(stream);
    if (!h || !buf || len == 0) return 0;
    DWORD nread = 0;
    if (!ReadFile(h, buf, len, &nread, (void*)0)) return 0;
    return (int32_t)nread;
}

int32_t illvm_pal_console_write_utf16(IllvmStdStream stream, const uint16_t* data, uint32_t char_len) {
    if (illvm_pal_console_is_redirected((int32_t)stream)) return 0;
    HANDLE h = get_std_handle((int32_t)stream);
    if (!h || !data || char_len == 0) return 1;
    uint32_t offset = 0;
    while (offset < char_len) {
        DWORD chunk = char_len - offset;
        if (chunk > 16384u) chunk = 16384u;
        DWORD written = 0;
        if (!WriteConsoleW(h, data + offset, chunk, &written, (void*)0)) {
            return offset > 0 ? 1 : 0;
        }
        if (written == 0) break;
        offset += (uint32_t)written;
    }
    return 1;
}

int32_t illvm_pal_console_read_line_utf16(uint16_t* buf, uint32_t cap, uint32_t* out_len) {
    if (out_len) *out_len = 0;
    if (illvm_pal_console_is_redirected(ILLVM_STD_IN)) return 0;
    HANDLE h = get_std_handle(ILLVM_STD_IN);
    if (!h || !buf || cap == 0) return 1;
    DWORD nread = 0;
    if (!ReadConsoleW(h, buf, cap, &nread, (void*)0)) return 0;
    while (nread > 0 && (buf[nread - 1] == (uint16_t)'\n' || buf[nread - 1] == (uint16_t)'\r')) {
        nread--;
    }
    if (out_len) *out_len = (uint32_t)nread;
    return 1;
}

int32_t illvm_pal_console_get_fg_color(void) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    ensure_default_attrs(h);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return 7;
    return (int32_t)(csbi.wAttributes & 0x0F);
}

int32_t illvm_pal_console_get_bg_color(void) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    ensure_default_attrs(h);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return 0;
    return (int32_t)((csbi.wAttributes >> 4) & 0x0F);
}

void illvm_pal_console_set_fg_color(int32_t color) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    ensure_default_attrs(h);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return;
    WORD attrs = (WORD)((csbi.wAttributes & 0xFFF0) | (color & 0x0F));
    SetConsoleTextAttribute(h, attrs);
}

void illvm_pal_console_set_bg_color(int32_t color) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    ensure_default_attrs(h);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return;
    WORD attrs = (WORD)((csbi.wAttributes & 0xFF0F) | ((color & 0x0F) << 4));
    SetConsoleTextAttribute(h, attrs);
}

void illvm_pal_console_reset_color(void) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    ensure_default_attrs(h);
    SetConsoleTextAttribute(h, g_default_attrs);
}

void illvm_pal_console_clear(void) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return;
    DWORD cells = (DWORD)csbi.dwSize.X * (DWORD)csbi.dwSize.Y;
    COORD home = { 0, 0 };
    DWORD written = 0;
    FillConsoleOutputCharacterW(h, (WCHAR)' ', cells, home, &written);
    FillConsoleOutputAttribute(h, csbi.wAttributes, cells, home, &written);
    SetConsoleCursorPosition(h, home);
}

uint32_t illvm_pal_console_get_title(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return 0;
    return GetConsoleTitleW(buf, cap);
}

void illvm_pal_console_set_title(const uint16_t* title) {
    if (title) SetConsoleTitleW(title);
}

int32_t illvm_pal_console_get_cursor_left(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 0;
    return (int32_t)csbi.dwCursorPosition.X;
}

int32_t illvm_pal_console_get_cursor_top(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 0;
    return (int32_t)csbi.dwCursorPosition.Y;
}

void illvm_pal_console_set_cursor_pos(int32_t left, int32_t top) {
    COORD pos = { (SHORT)left, (SHORT)top };
    SetConsoleCursorPosition(get_std_handle(ILLVM_STD_OUT), pos);
}

int32_t illvm_pal_console_get_cursor_size(void) {
    CONSOLE_CURSOR_INFO info;
    if (!GetConsoleCursorInfo(get_std_handle(ILLVM_STD_OUT), &info)) return 25;
    return (int32_t)info.dwSize;
}

void illvm_pal_console_set_cursor_size(int32_t size) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    CONSOLE_CURSOR_INFO info;
    if (!GetConsoleCursorInfo(h, &info)) return;
    info.dwSize = (DWORD)size;
    SetConsoleCursorInfo(h, &info);
}

int32_t illvm_pal_console_get_cursor_visible(void) {
    CONSOLE_CURSOR_INFO info;
    if (!GetConsoleCursorInfo(get_std_handle(ILLVM_STD_OUT), &info)) return 1;
    return info.bVisible ? 1 : 0;
}

void illvm_pal_console_set_cursor_visible(int32_t visible) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    CONSOLE_CURSOR_INFO info;
    if (!GetConsoleCursorInfo(h, &info)) return;
    info.bVisible = visible ? 1 : 0;
    SetConsoleCursorInfo(h, &info);
}

int32_t illvm_pal_console_get_window_left(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 0;
    return (int32_t)csbi.srWindow.Left;
}

int32_t illvm_pal_console_get_window_top(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 0;
    return (int32_t)csbi.srWindow.Top;
}

int32_t illvm_pal_console_get_window_width(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 80;
    return (int32_t)(csbi.srWindow.Right - csbi.srWindow.Left + 1);
}

int32_t illvm_pal_console_get_window_height(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 25;
    return (int32_t)(csbi.srWindow.Bottom - csbi.srWindow.Top + 1);
}

void illvm_pal_console_set_window_pos(int32_t left, int32_t top) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return;
    SHORT w = csbi.srWindow.Right - csbi.srWindow.Left;
    SHORT ht = csbi.srWindow.Bottom - csbi.srWindow.Top;
    SMALL_RECT rect = { (SHORT)left, (SHORT)top, (SHORT)(left + w), (SHORT)(top + ht) };
    SetConsoleWindowInfo(h, 1, &rect);
}

void illvm_pal_console_set_window_size(int32_t width, int32_t height) {
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(h, &csbi)) return;
    SMALL_RECT rect = {
        csbi.srWindow.Left,
        csbi.srWindow.Top,
        (SHORT)(csbi.srWindow.Left + width - 1),
        (SHORT)(csbi.srWindow.Top + height - 1)
    };
    SetConsoleWindowInfo(h, 1, &rect);
}

int32_t illvm_pal_console_get_largest_window_width(void) {
    COORD c = GetLargestConsoleWindowSize(get_std_handle(ILLVM_STD_OUT));
    return (int32_t)c.X;
}

int32_t illvm_pal_console_get_largest_window_height(void) {
    COORD c = GetLargestConsoleWindowSize(get_std_handle(ILLVM_STD_OUT));
    return (int32_t)c.Y;
}

int32_t illvm_pal_console_get_buffer_width(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 80;
    return (int32_t)csbi.dwSize.X;
}

int32_t illvm_pal_console_get_buffer_height(void) {
    CONSOLE_SCREEN_BUFFER_INFO csbi;
    if (!GetConsoleScreenBufferInfo(get_std_handle(ILLVM_STD_OUT), &csbi)) return 25;
    return (int32_t)csbi.dwSize.Y;
}

void illvm_pal_console_set_buffer_size(int32_t width, int32_t height) {
    COORD sz = { (SHORT)width, (SHORT)height };
    SetConsoleScreenBufferSize(get_std_handle(ILLVM_STD_OUT), sz);
}

void illvm_pal_console_move_buffer_area(
    int32_t srcLeft, int32_t srcTop, int32_t srcWidth, int32_t srcHeight,
    int32_t dstLeft, int32_t dstTop, uint16_t srcChar, int32_t fgColor, int32_t bgColor)
{
    if (srcWidth <= 0 || srcHeight <= 0) return;
    HANDLE h = get_std_handle(ILLVM_STD_OUT);
    SMALL_RECT src = {
        (SHORT)srcLeft, (SHORT)srcTop,
        (SHORT)(srcLeft + srcWidth - 1), (SHORT)(srcTop + srcHeight - 1)
    };
    COORD dst = { (SHORT)dstLeft, (SHORT)dstTop };
    CHAR_INFO fill;
    fill.Char.UnicodeChar = (WCHAR)srcChar;
    fill.Attributes = (WORD)((fgColor & 0x0F) | ((bgColor & 0x0F) << 4));
    ScrollConsoleScreenBufferW(h, &src, (const SMALL_RECT*)0, dst, &fill);
}

int32_t illvm_pal_console_key_available(void) {
    HANDLE hIn = get_std_handle(ILLVM_STD_IN);
    INPUT_RECORD recs[16];
    DWORD count = 0;
    if (!PeekConsoleInputW(hIn, recs, 16, &count) || count == 0) return 0;
    for (DWORD i = 0; i < count; i++) {
        if (recs[i].EventType == KEY_EVENT &&
            recs[i].Event.KeyEvent.bKeyDown &&
            !is_modifier_vk(recs[i].Event.KeyEvent.wVirtualKeyCode)) {
            return 1;
        }
    }
    return 0;
}

int32_t illvm_pal_console_read_key(int32_t intercept, uint16_t* out_char, int32_t* out_vk, int32_t* out_mods) {
    HANDLE hIn = get_std_handle(ILLVM_STD_IN);
    INPUT_RECORD rec;
    DWORD readCount = 0;
    while (ReadConsoleInputW(hIn, &rec, 1, &readCount) && readCount > 0) {
        if (rec.EventType != KEY_EVENT) continue;
        KEY_EVENT_RECORD* ke = &rec.Event.KeyEvent;
        if (!ke->bKeyDown) continue;
        if (is_modifier_vk(ke->wVirtualKeyCode)) continue;

        uint16_t ch = (uint16_t)ke->uChar.UnicodeChar;
        int32_t mods = 0;
        if (ke->dwControlKeyState & (LEFT_ALT_PRESSED | RIGHT_ALT_PRESSED)) mods |= 1;
        if (ke->dwControlKeyState & SHIFT_PRESSED) mods |= 2;
        if (ke->dwControlKeyState & (LEFT_CTRL_PRESSED | RIGHT_CTRL_PRESSED)) mods |= 4;

        if (!intercept && ch >= 32 && ch < 127) {
            char ascii = (char)ch;
            DWORD written = 0;
            WriteFile(get_std_handle(ILLVM_STD_OUT), &ascii, 1, &written, (void*)0);
        }
        if (out_char) *out_char = ch;
        if (out_vk)   *out_vk = (int32_t)ke->wVirtualKeyCode;
        if (out_mods) *out_mods = mods;
        return 1;
    }
    return 0;
}

int32_t illvm_pal_console_get_treat_ctrl_c(void) {
    DWORD mode = 0;
    if (!GetConsoleMode(get_std_handle(ILLVM_STD_IN), &mode)) return 0;
    return (mode & ENABLE_PROCESSED_INPUT) == 0 ? 1 : 0;
}

void illvm_pal_console_set_treat_ctrl_c(int32_t value) {
    HANDLE hIn = get_std_handle(ILLVM_STD_IN);
    DWORD mode = 0;
    if (!GetConsoleMode(hIn, &mode)) return;
    if (value) mode &= ~ENABLE_PROCESSED_INPUT;
    else       mode |= ENABLE_PROCESSED_INPUT;
    SetConsoleMode(hIn, mode);
}

void illvm_pal_console_beep(int32_t freq, int32_t duration) {
    Beep((DWORD)freq, (DWORD)duration);
}

int32_t illvm_pal_console_get_input_cp(void) {
    return (int32_t)GetConsoleCP();
}

void illvm_pal_console_set_input_cp(int32_t cp) {
    SetConsoleCP((uint32_t)cp);
}

int32_t illvm_pal_console_get_output_cp(void) {
    return (int32_t)GetConsoleOutputCP();
}

void illvm_pal_console_set_output_cp(int32_t cp) {
    SetConsoleOutputCP((uint32_t)cp);
}

int32_t illvm_pal_console_get_lock_state(int32_t is_num_lock) {
    HANDLE hIn = get_std_handle(ILLVM_STD_IN);
    INPUT_RECORD recs[4];
    DWORD count = 0;
    if (PeekConsoleInputW(hIn, recs, 4, &count)) {
        for (DWORD i = 0; i < count; i++) {
            if (recs[i].EventType == KEY_EVENT) {
                DWORD st = recs[i].Event.KeyEvent.dwControlKeyState;
                return is_num_lock ? ((st & NUMLOCK_ON) != 0) : ((st & CAPSLOCK_ON) != 0);
            }
        }
    }
    return 0;
}

static BOOL __stdcall win32_ctrl_handler(DWORD ctrl_type) {
    if (g_ctrl_handler && (ctrl_type == 0 || ctrl_type == 1)) {
        return g_ctrl_handler((int32_t)ctrl_type) ? 1 : 0;
    }
    return 0;
}

void illvm_pal_console_set_ctrl_handler(IllvmCtrlHandler handler) {
    g_ctrl_handler = handler;
    if (handler && !g_ctrl_handler_installed) {
        SetConsoleCtrlHandler(win32_ctrl_handler, 1);
        g_ctrl_handler_installed = 1;
    } else if (!handler && g_ctrl_handler_installed) {
        SetConsoleCtrlHandler(win32_ctrl_handler, 0);
        g_ctrl_handler_installed = 0;
    }
}

int32_t illvm_pal_cp_get_bytes(int32_t code_page, const uint16_t* chars, int32_t char_count, uint8_t* bytes, int32_t byte_cap) {
    if (!chars || char_count <= 0) return 0;
    char* dst = (bytes && byte_cap > 0) ? (char*)bytes : (char*)0;
    int32_t cap = (bytes && byte_cap > 0) ? byte_cap : 0;
    return WideCharToMultiByte((uint32_t)code_page, 0, (const WCHAR*)chars, char_count, dst, cap, (const char*)0, (BOOL*)0);
}

int32_t illvm_pal_cp_get_chars(int32_t code_page, const uint8_t* bytes, int32_t byte_count, uint16_t* chars, int32_t char_cap) {
    if (!bytes || byte_count <= 0) return 0;
    WCHAR* dst = (chars && char_cap > 0) ? (WCHAR*)chars : (WCHAR*)0;
    int32_t cap = (chars && char_cap > 0) ? char_cap : 0;
    return MultiByteToWideChar((uint32_t)code_page, 0, (const char*)bytes, byte_count, dst, cap);
}
