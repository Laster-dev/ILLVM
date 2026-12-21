/*
 * 平台无关的控制台读写与基础数值格式化实现（底层走 PAL）。
 */
#include "illvm/io.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);

static void write_i64_stdout(int64_t value) {
    char buf[32];
    int len = illvm_format_i64(value, buf);
    illvm_pal_stream_write(ILLVM_STD_OUT, buf, (uint32_t)len);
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
    if (str && str->length > 0) {
        illvm_pal_stream_write(ILLVM_STD_OUT, str->data, (uint32_t)str->length);
    }
}

void illvm_print_newline(void) {
    illvm_pal_stream_write(ILLVM_STD_OUT, "\r\n", 2);
}

IllvmString* illvm_read_line(void) {
    char* tmp = (char*)illvm_pal_alloc(4096);
    if (!tmp) return illvm_string_alloc(0);

    int32_t len = 0;
    while (len < 4095) {
        char ch = 0;
        if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) break;
        if (ch == '\n') break;
        if (ch != '\r') tmp[len++] = ch;
    }

    IllvmString* res = illvm_string_alloc(len);
    if (len > 0) memcpy(res->data, tmp, (size_t)len);
    illvm_pal_free(tmp);
    return res;
}

int32_t illvm_console_read_char(void) {
    char ch = 0;
    if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) return -1;
    return (int32_t)(uint8_t)ch;
}

void illvm_console_write_stream(int32_t stream, IllvmString* str) {
    if (str && str->length > 0) {
        illvm_pal_stream_write((IllvmStdStream)stream, str->data, (uint32_t)str->length);
    }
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
    IllvmString* res = illvm_string_alloc((int32_t)len);
    if (len > 0) memcpy(res->data, buf, len);
    return res;
}

void illvm_console_set_title(IllvmString* title) {
    if (!title) {
        illvm_pal_console_set_title("");
        return;
    }
    int32_t len = title->length;
    if (len > 1023) len = 1023;
    char buf[1024];
    if (len > 0) memcpy(buf, title->data, (size_t)len);
    buf[len] = '\0';
    illvm_pal_console_set_title(buf);
}
