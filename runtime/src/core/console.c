/*
 * 平台无关的控制台读写与基础数值格式化实现（底层走 PAL，UTF-16 IllvmString <-> UTF-8 控制台流）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"

static void write_i64_stdout(int64_t value) {
    char buf[32];
    int len = illvm_format_i64(value, buf);
    illvm_pal_stream_write(ILLVM_STD_OUT, buf, (uint32_t)len);
}

static void write_string_stream(IllvmStdStream stream, IllvmString* str) {
    if (!str || str->length <= 0) return;
    /* 真实控制台句柄直接走 WriteConsoleW（零拷贝 UTF-16，不受 GBK/UTF-8 代码页影响） */
    if (illvm_pal_console_write_utf16(stream, str->data, (uint32_t)str->length)) return;
    /* 重定向到管道/文件时回退为 UTF-8 字节流 */
    int32_t utf8_len = illvm_string_to_utf8_len(str);
    if (utf8_len <= 0) return;
    if (utf8_len < 512) {
        char stack_buf[512];
        int32_t written = illvm_string_to_utf8(str, stack_buf, (int32_t)sizeof(stack_buf));
        if (written > 0) illvm_pal_stream_write(stream, stack_buf, (uint32_t)written);
    } else {
        int32_t written = 0;
        char* heap_buf = illvm_string_alloc_utf8(str, &written);
        if (heap_buf) {
            if (written > 0) illvm_pal_stream_write(stream, heap_buf, (uint32_t)written);
            illvm_pal_free(heap_buf);
        }
    }
}

void illvm_print_i32(int32_t value) {
    write_i64_stdout((int64_t)value);
}

void illvm_print_i64(int64_t value) {
    write_i64_stdout(value);
}

void illvm_print_f64(double value) {
    if (value != value) {
        illvm_pal_stream_write(ILLVM_STD_OUT, "NaN", 3);
        return;
    }
    if (value < 0.0) {
        illvm_pal_stream_write(ILLVM_STD_OUT, "-", 1);
        value = -value;
    }
    int64_t int_part = (int64_t)value;
    write_i64_stdout(int_part);

    double frac = value - (double)int_part;
    if (frac > 1e-9) {
        int64_t scaled = (int64_t)(frac * 1000000.0 + 0.5);
        if (scaled > 0) {
            char fbuf[8];
            int len = 6;
            for (int i = 5; i >= 0; i--) {
                fbuf[i] = (char)('0' + (scaled % 10));
                scaled /= 10;
            }
            while (len > 0 && fbuf[len - 1] == '0') len--;
            if (len > 0) {
                illvm_pal_stream_write(ILLVM_STD_OUT, ".", 1);
                illvm_pal_stream_write(ILLVM_STD_OUT, fbuf, (uint32_t)len);
            }
        }
    }
}

void illvm_print_bool(int32_t value) {
    if (value)
        illvm_pal_stream_write(ILLVM_STD_OUT, "True", 4);
    else
        illvm_pal_stream_write(ILLVM_STD_OUT, "False", 5);
}

void illvm_print_string(IllvmString* str) {
    write_string_stream(ILLVM_STD_OUT, str);
}

void illvm_print_newline(void) {
    illvm_pal_stream_write(ILLVM_STD_OUT, "\r\n", 2);
}

IllvmString* illvm_read_line(void) {
    /* 真实控制台句柄直接走 ReadConsoleW（原生读取中文/Unicode 输入） */
    uint16_t* wtmp = (uint16_t*)illvm_pal_alloc(4096 * sizeof(uint16_t));
    if (wtmp) {
        uint32_t wlen = 0;
        int32_t ok = illvm_pal_console_read_line_utf16(wtmp, 4096, &wlen);
        if (ok) {
            IllvmString* wres = illvm_string_from_utf16(wtmp, (int32_t)wlen);
            illvm_pal_free(wtmp);
            return wres;
        }
        illvm_pal_free(wtmp);
    }

    char* tmp = (char*)illvm_pal_alloc(4096);
    if (!tmp) return illvm_string_alloc(0);

    int32_t len = 0;
    while (len < 4095) {
        char ch = 0;
        if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) break;
        if (ch == '\n') break;
        if (ch != '\r') tmp[len++] = ch;
    }

    IllvmString* res = illvm_string_from_utf8(tmp, len);
    illvm_pal_free(tmp);
    return res;
}

int32_t illvm_console_read_char(void) {
    char ch = 0;
    if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) return -1;
    return (int32_t)(uint8_t)ch;
}

void illvm_console_write_stream(int32_t stream, IllvmString* str) {
    write_string_stream((IllvmStdStream)stream, str);
}

int32_t illvm_console_write_bytes(int32_t stream, IllvmArray* bytes, int32_t offset, int32_t count) {
    if (!bytes || offset < 0 || count <= 0 || offset + count > bytes->length) return 0;
    const uint8_t* data = (const uint8_t*)(bytes + 1);
    return illvm_pal_stream_write((IllvmStdStream)stream, data + offset, (uint32_t)count);
}

int32_t illvm_console_read_bytes(int32_t stream, IllvmArray* bytes, int32_t offset, int32_t count) {
    if (!bytes || offset < 0 || count <= 0 || offset + count > bytes->length) return 0;
    uint8_t* data = (uint8_t*)(bytes + 1);
    return illvm_pal_stream_read(stream, data + offset, (uint32_t)count);
}

IllvmString* illvm_console_get_title(void) {
    char buf[1024];
    uint32_t len = illvm_pal_console_get_title(buf, (uint32_t)sizeof(buf));
    if (len >= sizeof(buf)) len = (uint32_t)(sizeof(buf) - 1);
    return illvm_string_from_utf8(buf, (int32_t)len);
}

void illvm_console_set_title(IllvmString* title) {
    if (!title || title->length <= 0) {
        illvm_pal_console_set_title("");
        return;
    }
    char buf[1024];
    illvm_string_to_utf8(title, buf, (int32_t)sizeof(buf));
    illvm_pal_console_set_title(buf);
}
