/*
 * Linux 平台抽象层 - 标准流、控制台 ANSI 能力与代码页转换（零 CRT）
 */
#include "illvm/pal.h"
#include "linux_syscall.h"

static int32_t g_fg_color = 7; /* Gray */
static int32_t g_bg_color = 0; /* Black */
static int32_t g_cursor_size = 25;
static int32_t g_cursor_visible = 1;
static int32_t g_treat_ctrl_c = 0;
static int32_t g_input_cp = 65001;
static int32_t g_output_cp = 65001;
static uint16_t g_console_title[256];
static IllvmCtrlHandler g_ctrl_handler = (IllvmCtrlHandler)0;

static int32_t stream_to_fd(int32_t stream) {
    if (stream == ILLVM_STD_IN)  return 0;
    if (stream == ILLVM_STD_OUT) return 1;
    if (stream == ILLVM_STD_ERR) return 2;
    return -1;
}

static void write_all_fd(int32_t fd, const void* data, size_t len) {
    const uint8_t* p = (const uint8_t*)data;
    size_t sent = 0;
    while (sent < len) {
        int64_t r = illvm_syscall3(LINUX_SYS_write, fd, (int64_t)(uintptr_t)(p + sent), (int64_t)(len - sent));
        if (r == -LINUX_EINTR) continue;
        if (r <= 0) break;
        sent += (size_t)r;
    }
}

static void write_stdout_cstr(const char* s) {
    write_all_fd(1, s, illvm_linux_cstr_len(s));
}

static int32_t fmt_u32(uint32_t v, char* buf) {
    char tmp[16];
    int32_t n = 0;
    if (v == 0) { buf[0] = '0'; return 1; }
    while (v > 0) { tmp[n++] = (char)('0' + (v % 10u)); v /= 10u; }
    for (int32_t i = 0; i < n; i++) buf[i] = tmp[n - 1 - i];
    return n;
}

int32_t illvm_pal_stream_write(IllvmStdStream stream, const void* data, uint32_t length) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !data || length == 0) return 0;
    write_all_fd(fd, data, (size_t)length);
    return (int32_t)length;
}

int32_t illvm_pal_stream_read_byte(IllvmStdStream stream, char* out_ch) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !out_ch) return 0;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)out_ch, 1);
        if (r == -LINUX_EINTR) continue;
        return r == 1 ? 1 : 0;
    }
}

int32_t illvm_pal_stream_read(int32_t stream, void* buf, uint32_t len) {
    int32_t fd = stream_to_fd(stream);
    if (fd < 0 || !buf || len == 0) return 0;
    for (;;) {
        int64_t r = illvm_syscall3(LINUX_SYS_read, fd, (int64_t)(uintptr_t)buf, (int64_t)len);
        if (r == -LINUX_EINTR) continue;
        return r > 0 ? (int32_t)r : 0;
    }
}

int32_t illvm_pal_console_write_utf16(IllvmStdStream stream, const uint16_t* data, uint32_t char_len) {
    int32_t fd = stream_to_fd((int32_t)stream);
    if (fd < 0 || !data || char_len == 0) return 0;
    char stack_buf[1024];
    int32_t need = illvm_linux_utf16_to_utf8(data, (int32_t)char_len, (char*)0, 0);
    if (need <= 0) return 0;
    if (need < (int32_t)sizeof(stack_buf)) {
        illvm_linux_utf16_to_utf8(data, (int32_t)char_len, stack_buf, (int32_t)sizeof(stack_buf));
        write_all_fd(fd, stack_buf, (size_t)need);
    } else {
        char* heap_buf = (char*)illvm_pal_alloc((size_t)need + 1);
        if (!heap_buf) return 0;
        illvm_linux_utf16_to_utf8(data, (int32_t)char_len, heap_buf, need + 1);
        write_all_fd(fd, heap_buf, (size_t)need);
        illvm_pal_free(heap_buf);
    }
    return (int32_t)char_len;
}

int32_t illvm_pal_console_read_line_utf16(uint16_t* buf, uint32_t cap, uint32_t* out_len) {
    if (out_len) *out_len = 0;
    if (!buf || cap == 0) return 0;
    char line[4096];
    int32_t n = 0;
    int32_t got_any = 0;
    while (n < (int32_t)sizeof(line) - 1) {
        char ch = 0;
        int64_t r = illvm_syscall3(LINUX_SYS_read, 0, (int64_t)(uintptr_t)&ch, 1);
        if (r == -LINUX_EINTR) continue;
        if (r <= 0) break;
        got_any = 1;
        if (ch == '\n') break;
        line[n++] = ch;
    }
    if (!got_any) return 0;
    if (n > 0 && line[n - 1] == '\r') n--;
    line[n] = '\0';
    int32_t wlen = illvm_linux_utf8_to_utf16(line, n, buf, (int32_t)cap);
    if (wlen >= (int32_t)cap) wlen = (int32_t)cap - 1;
    buf[wlen] = 0;
    if (out_len) *out_len = (uint32_t)wlen;
    return 1;
}

void* illvm_pal_console_get_std_handle(int32_t stream) {
    int32_t fd = stream_to_fd(stream);
    if (fd < 0) return (void*)0;
    return (void*)(intptr_t)(fd + 1);
}

int32_t illvm_pal_console_is_redirected(int32_t stream) {
    int32_t fd = stream_to_fd(stream);
    if (fd < 0) return 1;
    struct linux_termios tio;
    int64_t r = illvm_syscall3(LINUX_SYS_ioctl, fd, LINUX_TCGETS, (int64_t)(uintptr_t)&tio);
    return r < 0 ? 1 : 0;
}

static int32_t console_color_to_ansi_fg(int32_t c) {
    static const int32_t map[16] = {
        30, 34, 32, 36, 31, 35, 33, 37,
        90, 94, 92, 96, 91, 95, 93, 97
    };
    return map[c & 15];
}

static int32_t console_color_to_ansi_bg(int32_t c) {
    static const int32_t map[16] = {
        40, 44, 42, 46, 41, 45, 43, 47,
        100, 104, 102, 106, 101, 105, 103, 107
    };
    return map[c & 15];
}

int32_t illvm_pal_console_get_fg_color(void) { return g_fg_color; }
int32_t illvm_pal_console_get_bg_color(void) { return g_bg_color; }

void illvm_pal_console_set_fg_color(int32_t color) {
    g_fg_color = color & 15;
    char seq[16];
    seq[0] = '\x1b'; seq[1] = '[';
    int32_t n = 2 + fmt_u32((uint32_t)console_color_to_ansi_fg(g_fg_color), seq + 2);
    seq[n++] = 'm';
    write_all_fd(1, seq, (size_t)n);
}

void illvm_pal_console_set_bg_color(int32_t color) {
    g_bg_color = color & 15;
    char seq[16];
    seq[0] = '\x1b'; seq[1] = '[';
    int32_t n = 2 + fmt_u32((uint32_t)console_color_to_ansi_bg(g_bg_color), seq + 2);
    seq[n++] = 'm';
    write_all_fd(1, seq, (size_t)n);
}

void illvm_pal_console_reset_color(void) {
    g_fg_color = 7;
    g_bg_color = 0;
    write_stdout_cstr("\x1b[0m");
}

void illvm_pal_console_clear(void) {
    write_stdout_cstr("\x1b[2J\x1b[H");
}

uint32_t illvm_pal_console_get_title(uint16_t* buf, uint32_t cap) {
    uint32_t len = (uint32_t)illvm_linux_utf16_len(g_console_title);
    if (!buf || cap == 0) return len;
    uint32_t copy = len < cap - 1 ? len : cap - 1;
    for (uint32_t i = 0; i < copy; i++) buf[i] = g_console_title[i];
    buf[copy] = 0;
    return copy;
}

void illvm_pal_console_set_title(const uint16_t* title) {
    if (!title) return;
    size_t wlen = illvm_linux_utf16_len(title);
    if (wlen >= 255) wlen = 255;
    for (size_t i = 0; i < wlen; i++) g_console_title[i] = title[i];
    g_console_title[wlen] = 0;
    char u8[768];
    int32_t n = illvm_linux_utf16_to_utf8(title, (int32_t)wlen, u8, (int32_t)sizeof(u8));
    write_stdout_cstr("\x1b]0;");
    write_all_fd(1, u8, (size_t)n);
    write_all_fd(1, "\x07", 1);
}

int32_t illvm_pal_console_get_cursor_left(void) { return 0; }
int32_t illvm_pal_console_get_cursor_top(void)  { return 0; }

void illvm_pal_console_set_cursor_pos(int32_t left, int32_t top) {
    if (left < 0) left = 0;
    if (top < 0) top = 0;
    char seq[32];
    int32_t n = 0;
    seq[n++] = '\x1b'; seq[n++] = '[';
    n += fmt_u32((uint32_t)(top + 1), seq + n);
    seq[n++] = ';';
    n += fmt_u32((uint32_t)(left + 1), seq + n);
    seq[n++] = 'H';
    write_all_fd(1, seq, (size_t)n);
}

int32_t illvm_pal_console_get_cursor_size(void) { return g_cursor_size; }
void illvm_pal_console_set_cursor_size(int32_t size) {
    if (size < 1) size = 1;
    if (size > 100) size = 100;
    g_cursor_size = size;
}

int32_t illvm_pal_console_get_cursor_visible(void) { return g_cursor_visible; }
void illvm_pal_console_set_cursor_visible(int32_t visible) {
    g_cursor_visible = visible ? 1 : 0;
    write_stdout_cstr(g_cursor_visible ? "\x1b[?25h" : "\x1b[?25l");
}

static void get_winsize(int32_t* out_cols, int32_t* out_rows) {
    struct linux_winsize ws;
    illvm_linux_memset(&ws, 0, sizeof(ws));
    if (illvm_syscall3(LINUX_SYS_ioctl, 1, LINUX_TIOCGWINSZ, (int64_t)(uintptr_t)&ws) == 0 &&
        ws.ws_col > 0 && ws.ws_row > 0) {
        *out_cols = (int32_t)ws.ws_col;
        *out_rows = (int32_t)ws.ws_row;
    } else {
        *out_cols = 80;
        *out_rows = 24;
    }
}

int32_t illvm_pal_console_get_window_left(void) { return 0; }
int32_t illvm_pal_console_get_window_top(void)  { return 0; }
int32_t illvm_pal_console_get_window_width(void)  { int32_t c, r; get_winsize(&c, &r); return c; }
int32_t illvm_pal_console_get_window_height(void) { int32_t c, r; get_winsize(&c, &r); return r; }
void illvm_pal_console_set_window_pos(int32_t left, int32_t top) { (void)left; (void)top; }
void illvm_pal_console_set_window_size(int32_t width, int32_t height) { (void)width; (void)height; }
int32_t illvm_pal_console_get_largest_window_width(void)  { return illvm_pal_console_get_window_width(); }
int32_t illvm_pal_console_get_largest_window_height(void) { return illvm_pal_console_get_window_height(); }
int32_t illvm_pal_console_get_buffer_width(void)  { return illvm_pal_console_get_window_width(); }
int32_t illvm_pal_console_get_buffer_height(void) { return illvm_pal_console_get_window_height(); }
void illvm_pal_console_set_buffer_size(int32_t width, int32_t height) { (void)width; (void)height; }

void illvm_pal_console_move_buffer_area(
    int32_t srcLeft, int32_t srcTop, int32_t srcWidth, int32_t srcHeight,
    int32_t dstLeft, int32_t dstTop, uint16_t srcChar, int32_t fgColor, int32_t bgColor) {
    (void)srcLeft; (void)srcTop; (void)srcWidth; (void)srcHeight;
    (void)dstLeft; (void)dstTop; (void)srcChar; (void)fgColor; (void)bgColor;
}

int32_t illvm_pal_console_key_available(void) {
    struct linux_pollfd pfd;
    pfd.fd = 0;
    pfd.events = LINUX_POLLIN;
    pfd.revents = 0;
    struct linux_timespec ts = { 0, 0 };
    int64_t r = illvm_syscall5(LINUX_SYS_ppoll, (int64_t)(uintptr_t)&pfd, 1, (int64_t)(uintptr_t)&ts, 0, 8);
    return (r > 0 && (pfd.revents & LINUX_POLLIN)) ? 1 : 0;
}

int32_t illvm_pal_console_read_key(int32_t intercept, uint16_t* out_char, int32_t* out_vk, int32_t* out_mods) {
    struct linux_termios old_tio, raw_tio;
    int32_t is_tty = (illvm_syscall3(LINUX_SYS_ioctl, 0, LINUX_TCGETS, (int64_t)(uintptr_t)&old_tio) == 0);
    if (is_tty) {
        raw_tio = old_tio;
        raw_tio.c_lflag &= ~(uint32_t)(0x0002u | 0x0008u); /* ~ICANON & ~ECHO */
        illvm_syscall3(LINUX_SYS_ioctl, 0, LINUX_TCSETS, (int64_t)(uintptr_t)&raw_tio);
    }
    uint8_t ch = 0;
    int64_t r = 0;
    do {
        r = illvm_syscall3(LINUX_SYS_read, 0, (int64_t)(uintptr_t)&ch, 1);
    } while (r == -LINUX_EINTR);
    if (is_tty) {
        illvm_syscall3(LINUX_SYS_ioctl, 0, LINUX_TCSETS, (int64_t)(uintptr_t)&old_tio);
    }
    if (r <= 0) return 0;
    if (!intercept && ch >= 0x20) write_all_fd(1, &ch, 1);
    if (out_char) *out_char = (uint16_t)ch;
    if (out_vk)   *out_vk   = (ch >= 'a' && ch <= 'z') ? (int32_t)(ch - 32) : (int32_t)ch;
    if (out_mods) *out_mods = 0;
    return 1;
}

int32_t illvm_pal_console_get_treat_ctrl_c(void) { return g_treat_ctrl_c; }
void illvm_pal_console_set_treat_ctrl_c(int32_t value) { g_treat_ctrl_c = value ? 1 : 0; }
void illvm_pal_console_beep(int32_t freq, int32_t duration) {
    (void)freq; (void)duration;
    write_all_fd(1, "\x07", 1);
}

int32_t illvm_pal_console_get_input_cp(void) { return g_input_cp; }
void illvm_pal_console_set_input_cp(int32_t cp) { g_input_cp = cp; }
int32_t illvm_pal_console_get_output_cp(void) { return g_output_cp; }
void illvm_pal_console_set_output_cp(int32_t cp) { g_output_cp = cp; }
int32_t illvm_pal_console_get_lock_state(int32_t is_num_lock) { (void)is_num_lock; return 0; }
void illvm_pal_console_set_ctrl_handler(IllvmCtrlHandler handler) { g_ctrl_handler = handler; }

int32_t illvm_pal_cp_get_bytes(int32_t code_page, const uint16_t* chars, int32_t char_count, uint8_t* bytes, int32_t byte_cap) {
    if (!chars || char_count <= 0) return 0;
    if (code_page == 65001 || code_page == 0) {
        return illvm_linux_utf16_to_utf8(chars, char_count, (char*)bytes, bytes ? byte_cap : 0);
    }
    if (code_page == 20127) { /* US-ASCII */
        if (bytes) {
            int32_t n = char_count < byte_cap ? char_count : byte_cap;
            for (int32_t i = 0; i < n; i++) bytes[i] = chars[i] < 0x80u ? (uint8_t)chars[i] : (uint8_t)'?';
        }
        return char_count;
    }
    if (code_page == 28591 || code_page == 1252) { /* ISO-8859-1 / Windows-1252 subset */
        if (bytes) {
            int32_t n = char_count < byte_cap ? char_count : byte_cap;
            for (int32_t i = 0; i < n; i++) bytes[i] = chars[i] <= 0xFFu ? (uint8_t)chars[i] : (uint8_t)'?';
        }
        return char_count;
    }
    return illvm_linux_utf16_to_utf8(chars, char_count, (char*)bytes, bytes ? byte_cap : 0);
}

int32_t illvm_pal_cp_get_chars(int32_t code_page, const uint8_t* bytes, int32_t byte_count, uint16_t* chars, int32_t char_cap) {
    if (!bytes || byte_count <= 0) return 0;
    if (code_page == 65001 || code_page == 0) {
        return illvm_linux_utf8_to_utf16((const char*)bytes, byte_count, chars, chars ? char_cap : 0);
    }
    if (code_page == 20127) {
        if (chars) {
            int32_t n = byte_count < char_cap ? byte_count : char_cap;
            for (int32_t i = 0; i < n; i++) chars[i] = bytes[i] < 0x80u ? (uint16_t)bytes[i] : (uint16_t)'?';
        }
        return byte_count;
    }
    if (code_page == 28591 || code_page == 1252) {
        if (chars) {
            int32_t n = byte_count < char_cap ? byte_count : char_cap;
            for (int32_t i = 0; i < n; i++) chars[i] = (uint16_t)bytes[i];
        }
        return byte_count;
    }
    return illvm_linux_utf8_to_utf16((const char*)bytes, byte_count, chars, chars ? char_cap : 0);
}
