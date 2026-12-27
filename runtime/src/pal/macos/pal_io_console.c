/*
 * macOS Apple Silicon (arm64-apple-darwin) 平台抽象层 - 标准流、控制台与代码页（零 CRT）
 */
#include "illvm/pal.h"
#include "darwin_syscall.h"

static int32_t g_fg_color = 7;  /* Gray */
static int32_t g_bg_color = 0;  /* Black */
static int32_t g_cursor_size = 25;
static int32_t g_cursor_visible = 1;
static int32_t g_treat_ctrl_c = 0;
static int32_t g_input_cp = 65001;
static int32_t g_output_cp = 65001;
static IllvmCtrlHandler g_ctrl_handler = (IllvmCtrlHandler)0;
static uint16_t g_title_buf[256];
static uint32_t g_title_len = 0;

static int32_t stream_to_fd(int32_t stream) {
    if (stream == ILLVM_STD_IN)  return 0;
    if (stream == ILLVM_STD_OUT) return 1;
    if (stream == ILLVM_STD_ERR) return 2;
    return -1;
}

static void write_cstr_fd(int32_t fd, const char* s) {
    size_t len = darwin_strlen(s);
    if (len > 0) {
        illvm_darwin_syscall3(DARWIN_SYS_write, fd, (int64_t)(uintptr_t)s, (int64_t)len);
    }
}

static int32_t format_u32(uint32_t v, char* buf) {
    char tmp[16];
    int32_t n = 0;
    if (v == 0) {
        buf[0] = '0';
        return 1;
    }
    while (v > 0) {
        tmp[n++] = (char)('0' + (v % 10u));
        v /= 10u;
    }
    for (int32_t i = 0; i < n; i++) buf[i] = tmp[n - 1 - i];
    return n;
}

/* ==================== 标准流读写 ==================== */

int32_t illvm_pal_stream_write(IllvmStdStream stream, const void* data, uint32_t length) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !data) return -1;
    if (length == 0) return 0;
    const uint8_t* p = (const uint8_t*)data;
    uint32_t total = 0;
    while (total < length) {
        int64_t w = illvm_darwin_syscall3(
            DARWIN_SYS_write, fd, (int64_t)(uintptr_t)(p + total), (int64_t)(length - total));
        if (w == -DARWIN_EINTR) continue;
        if (w <= 0) break;
        total += (uint32_t)w;
    }
    return (int32_t)total;
}

int32_t illvm_pal_stream_read_byte(IllvmStdStream stream, char* out_ch) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !out_ch) return 0;
    for (;;) {
        int64_t r = illvm_darwin_syscall3(DARWIN_SYS_read, fd, (int64_t)(uintptr_t)out_ch, 1);
        if (r == -DARWIN_EINTR) continue;
        return (r == 1) ? 1 : 0;
    }
}

int32_t illvm_pal_stream_read(int32_t stream, void* buf, uint32_t len) {
    int32_t fd = stream_to_fd(stream);
    if (fd < 0 || !buf || len == 0) return 0;
    for (;;) {
        int64_t r = illvm_darwin_syscall3(DARWIN_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)len);
        if (r == -DARWIN_EINTR) continue;
        return (r > 0) ? (int32_t)r : 0;
    }
}

int32_t illvm_pal_console_write_utf16(IllvmStdStream stream, const uint16_t* data, uint32_t char_len) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !data || char_len == 0) return 0;

    int32_t needed = darwin_utf16_to_utf8(data, (int32_t)char_len, (char*)0, 0);
    if (needed <= 0) return 0;

    char stack_buf[512];
    char* out_buf = stack_buf;
    int32_t heap_alloc = 0;
    if (needed + 1 > (int32_t)sizeof(stack_buf)) {
        out_buf = (char*)illvm_pal_alloc((size_t)needed + 1);
        if (!out_buf) return -1;
        heap_alloc = 1;
    }

    int32_t u8_len = darwin_utf16_to_utf8(data, (int32_t)char_len, out_buf, needed + 1);
    int32_t written = illvm_pal_stream_write(stream, out_buf, (uint32_t)u8_len);
    if (heap_alloc) illvm_pal_free(out_buf);
    return (written >= 0) ? (int32_t)char_len : -1;
}

int32_t illvm_pal_console_read_line_utf16(uint16_t* buf, uint32_t cap, uint32_t* out_len) {
    if (out_len) *out_len = 0;
    if (!buf || cap == 0) return 0;

    uint32_t raw_cap = cap * 4u;
    if (raw_cap < 256u) raw_cap = 256u;
    char* raw = (char*)illvm_pal_alloc(raw_cap);
    if (!raw) return 0;

    uint32_t n = 0;
    int32_t got_any = 0;
    for (;;) {
        char ch = 0;
        int32_t ok = illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch);
        if (!ok) break;
        got_any = 1;
        if (ch == '\n') break;
        if (ch == '\r') continue;
        if (n + 1 < raw_cap) raw[n++] = ch;
    }

    if (!got_any && n == 0) {
        illvm_pal_free(raw);
        return 0;
    }

    int32_t wlen = darwin_utf8_to_utf16(raw, (int32_t)n, buf, (int32_t)cap);
    illvm_pal_free(raw);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    if (wlen < 0) wlen = 0;
    buf[wlen] = 0;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

/* ==================== 控制台属性与 ANSI 转义序列 ==================== */

void* illvm_pal_console_get_std_handle(int32_t stream) {
    int32_t fd = stream_to_fd(stream);
    return darwin_fd_to_handle(fd);
}

int32_t illvm_pal_console_is_redirected(int32_t stream) {
    int32_t fd = stream_to_fd(stream);
    if (fd < 0) return 1;
    DarwinWinsize ws;
    int64_t r = illvm_darwin_syscall3(
        DARWIN_SYS_ioctl, fd, (int64_t)DARWIN_TIOCGWINSZ, (int64_t)(uintptr_t)&ws);
    return (r < 0) ? 1 : 0;
}

static int32_t console_color_to_ansi(int32_t color, int32_t is_bg) {
    /* .NET ConsoleColor (0..15) -> ANSI SGR code */
    static const int32_t fg_table[16] = {
        30, 34, 32, 36, 31, 35, 33, 37,
        90, 94, 92, 96, 91, 95, 93, 97
    };
    int32_t idx = color & 15;
    int32_t code = fg_table[idx];
    return is_bg ? (code + 10) : code;
}

static void emit_sgr(int32_t code) {
    char buf[16];
    buf[0] = '\x1b';
    buf[1] = '[';
    int32_t n = format_u32((uint32_t)code, buf + 2);
    buf[2 + n] = 'm';
    illvm_darwin_syscall3(DARWIN_SYS_write, 1, (int64_t)(uintptr_t)buf, (int64_t)(3 + n));
}

int32_t illvm_pal_console_get_fg_color(void) { return g_fg_color; }
int32_t illvm_pal_console_get_bg_color(void) { return g_bg_color; }

void illvm_pal_console_set_fg_color(int32_t color) {
    g_fg_color = color & 15;
    emit_sgr(console_color_to_ansi(g_fg_color, 0));
}

void illvm_pal_console_set_bg_color(int32_t color) {
    g_bg_color = color & 15;
    emit_sgr(console_color_to_ansi(g_bg_color, 1));
}

void illvm_pal_console_reset_color(void) {
    g_fg_color = 7;
    g_bg_color = 0;
    write_cstr_fd(1, "\x1b[0m");
}

void illvm_pal_console_clear(void) {
    write_cstr_fd(1, "\x1b[2J\x1b[H");
}

uint32_t illvm_pal_console_get_title(uint16_t* buf, uint32_t cap) {
    if (!buf || cap == 0) return g_title_len;
    uint32_t n = (g_title_len < cap - 1) ? g_title_len : (cap - 1);
    for (uint32_t i = 0; i < n; i++) buf[i] = g_title_buf[i];
    buf[n] = 0;
    return n;
}

void illvm_pal_console_set_title(const uint16_t* title) {
    if (!title) return;
    size_t len = darwin_utf16_len(title);
    g_title_len = (len < 255) ? (uint32_t)len : 255u;
    for (uint32_t i = 0; i < g_title_len; i++) g_title_buf[i] = title[i];
    g_title_buf[g_title_len] = 0;

    char u8[512];
    int32_t u8_len = darwin_utf16_to_utf8(title, (int32_t)g_title_len, u8, (int32_t)sizeof(u8));
    write_cstr_fd(1, "\x1b]0;");
    if (u8_len > 0) {
        illvm_darwin_syscall3(DARWIN_SYS_write, 1, (int64_t)(uintptr_t)u8, (int64_t)u8_len);
    }
    write_cstr_fd(1, "\x07");
}

static void query_winsize(int32_t* out_cols, int32_t* out_rows) {
    DarwinWinsize ws;
    darwin_memset(&ws, 0, sizeof(ws));
    int64_t r = illvm_darwin_syscall3(
        DARWIN_SYS_ioctl, 1, (int64_t)DARWIN_TIOCGWINSZ, (int64_t)(uintptr_t)&ws);
    if (r >= 0 && ws.ws_col > 0 && ws.ws_row > 0) {
        if (out_cols) *out_cols = (int32_t)ws.ws_col;
        if (out_rows) *out_rows = (int32_t)ws.ws_row;
    } else {
        if (out_cols) *out_cols = 80;
        if (out_rows) *out_rows = 24;
    }
}

int32_t illvm_pal_console_get_cursor_left(void) { return 0; }
int32_t illvm_pal_console_get_cursor_top(void)  { return 0; }

void illvm_pal_console_set_cursor_pos(int32_t left, int32_t top) {
    if (left < 0) left = 0;
    if (top < 0) top = 0;
    char buf[32];
    int32_t pos = 0;
    buf[pos++] = '\x1b';
    buf[pos++] = '[';
    pos += format_u32((uint32_t)(top + 1), buf + pos);
    buf[pos++] = ';';
    pos += format_u32((uint32_t)(left + 1), buf + pos);
    buf[pos++] = 'H';
    illvm_darwin_syscall3(DARWIN_SYS_write, 1, (int64_t)(uintptr_t)buf, (int64_t)pos);
}

int32_t illvm_pal_console_get_cursor_size(void) { return g_cursor_size; }
void    illvm_pal_console_set_cursor_size(int32_t size) {
    if (size < 1) size = 1;
    if (size > 100) size = 100;
    g_cursor_size = size;
}

int32_t illvm_pal_console_get_cursor_visible(void) { return g_cursor_visible; }
void    illvm_pal_console_set_cursor_visible(int32_t visible) {
    g_cursor_visible = visible ? 1 : 0;
    write_cstr_fd(1, g_cursor_visible ? "\x1b[?25h" : "\x1b[?25l");
}

int32_t illvm_pal_console_get_window_left(void) { return 0; }
int32_t illvm_pal_console_get_window_top(void)  { return 0; }

int32_t illvm_pal_console_get_window_width(void) {
    int32_t cols = 80;
    query_winsize(&cols, (int32_t*)0);
    return cols;
}

int32_t illvm_pal_console_get_window_height(void) {
    int32_t rows = 24;
    query_winsize((int32_t*)0, &rows);
    return rows;
}

void illvm_pal_console_set_window_pos(int32_t left, int32_t top) {
    (void)left; (void)top;
}

void illvm_pal_console_set_window_size(int32_t width, int32_t height) {
    if (width <= 0 || height <= 0) return;
    char buf[32];
    int32_t pos = 0;
    buf[pos++] = '\x1b';
    buf[pos++] = '[';
    buf[pos++] = '8';
    buf[pos++] = ';';
    pos += format_u32((uint32_t)height, buf + pos);
    buf[pos++] = ';';
    pos += format_u32((uint32_t)width, buf + pos);
    buf[pos++] = 't';
    illvm_darwin_syscall3(DARWIN_SYS_write, 1, (int64_t)(uintptr_t)buf, (int64_t)pos);
}

int32_t illvm_pal_console_get_largest_window_width(void)  { return illvm_pal_console_get_window_width(); }
int32_t illvm_pal_console_get_largest_window_height(void) { return illvm_pal_console_get_window_height(); }
int32_t illvm_pal_console_get_buffer_width(void)          { return illvm_pal_console_get_window_width(); }
int32_t illvm_pal_console_get_buffer_height(void)         { return illvm_pal_console_get_window_height(); }
void    illvm_pal_console_set_buffer_size(int32_t width, int32_t height) { (void)width; (void)height; }

void illvm_pal_console_move_buffer_area(
    int32_t srcLeft, int32_t srcTop, int32_t srcWidth, int32_t srcHeight,
    int32_t dstLeft, int32_t dstTop, uint16_t srcChar, int32_t fgColor, int32_t bgColor)
{
    (void)srcLeft; (void)srcTop; (void)srcWidth; (void)srcHeight;
    (void)dstLeft; (void)dstTop; (void)srcChar; (void)fgColor; (void)bgColor;
}

int32_t illvm_pal_console_key_available(void) {
    DarwinPollfd pfd;
    pfd.fd = 0;
    pfd.events = DARWIN_POLLIN;
    pfd.revents = 0;
    int64_t r = illvm_darwin_syscall3(DARWIN_SYS_poll, (int64_t)(uintptr_t)&pfd, 1, 0);
    return (r > 0 && (pfd.revents & DARWIN_POLLIN)) ? 1 : 0;
}

int32_t illvm_pal_console_read_key(int32_t intercept, uint16_t* out_char, int32_t* out_vk, int32_t* out_mods) {
    char ch = 0;
    if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) return 0;
    if (!intercept) {
        illvm_darwin_syscall3(DARWIN_SYS_write, 1, (int64_t)(uintptr_t)&ch, 1);
    }
    if (out_char) *out_char = (uint16_t)(uint8_t)ch;
    if (out_vk) {
        uint8_t u = (uint8_t)ch;
        if (u >= 'a' && u <= 'z') *out_vk = (int32_t)(u - 'a' + 'A');
        else if (u == '\n' || u == '\r') *out_vk = 13;
        else if (u == 27) *out_vk = 27;
        else if (u == 127 || u == 8) *out_vk = 8;
        else *out_vk = (int32_t)u;
    }
    if (out_mods) *out_mods = 0;
    return 1;
}

int32_t illvm_pal_console_get_treat_ctrl_c(void) { return g_treat_ctrl_c; }
void    illvm_pal_console_set_treat_ctrl_c(int32_t value) { g_treat_ctrl_c = value ? 1 : 0; }

void illvm_pal_console_beep(int32_t freq, int32_t duration) {
    (void)freq; (void)duration;
    write_cstr_fd(1, "\x07");
}

int32_t illvm_pal_console_get_input_cp(void)  { return g_input_cp; }
void    illvm_pal_console_set_input_cp(int32_t cp) { g_input_cp = cp; }
int32_t illvm_pal_console_get_output_cp(void) { return g_output_cp; }
void    illvm_pal_console_set_output_cp(int32_t cp) { g_output_cp = cp; }
int32_t illvm_pal_console_get_lock_state(int32_t is_num_lock) { (void)is_num_lock; return 0; }

void illvm_pal_console_set_ctrl_handler(IllvmCtrlHandler handler) {
    g_ctrl_handler = handler;
}

/* ==================== 代码页转换（UTF-8 / Latin-1 / ASCII） ==================== */

int32_t illvm_pal_cp_get_bytes(
    int32_t code_page, const uint16_t* chars, int32_t char_count, uint8_t* bytes, int32_t byte_cap)
{
    if (!chars || char_count <= 0) return 0;
    if (code_page == 65001 || code_page == 0) {
        return darwin_utf16_to_utf8(chars, char_count, (char*)bytes, byte_cap);
    }
    /* ASCII (20127) / Latin-1 (28591, 1252) 退化为单字节映射 */
    if (!bytes) return char_count;
    int32_t n = (char_count < byte_cap) ? char_count : byte_cap;
    for (int32_t i = 0; i < n; i++) {
        uint16_t c = chars[i];
        if (code_page == 20127) {
            bytes[i] = (c < 0x80u) ? (uint8_t)c : (uint8_t)'?';
        } else {
            bytes[i] = (c <= 0xFFu) ? (uint8_t)c : (uint8_t)'?';
        }
    }
    return n;
}

int32_t illvm_pal_cp_get_chars(
    int32_t code_page, const uint8_t* bytes, int32_t byte_count, uint16_t* chars, int32_t char_cap)
{
    if (!bytes || byte_count <= 0) return 0;
    if (code_page == 65001 || code_page == 0) {
        return darwin_utf8_to_utf16((const char*)bytes, byte_count, chars, char_cap);
    }
    if (!chars) return byte_count;
    int32_t n = (byte_count < char_cap) ? byte_count : char_cap;
    for (int32_t i = 0; i < n; i++) {
        chars[i] = (code_page == 20127 && bytes[i] >= 0x80u) ? (uint16_t)'?' : (uint16_t)bytes[i];
    }
    return n;
}
