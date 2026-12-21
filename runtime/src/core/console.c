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
    int32_t cp = illvm_pal_console_get_output_cp();
    if (cp == 0) cp = 65001;
    if (cp == 1200 && !illvm_pal_console_is_redirected((int32_t)stream)) {
        if (illvm_pal_console_write_utf16(stream, str->data, (uint32_t)str->length)) return;
    }
    if (cp == 65001) {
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
        return;
    }
    if (cp == 1200) {
        illvm_pal_stream_write(stream, str->data, (uint32_t)str->length * 2u);
        return;
    }
    int32_t req = illvm_pal_cp_get_bytes(cp, str->data, str->length, (uint8_t*)0, 0);
    if (req <= 0) return;
    if (req <= 512) {
        uint8_t stack_buf[512];
        int32_t written = illvm_pal_cp_get_bytes(cp, str->data, str->length, stack_buf, (int32_t)sizeof(stack_buf));
        if (written > 0) illvm_pal_stream_write(stream, stack_buf, (uint32_t)written);
    } else {
        uint8_t* heap_buf = (uint8_t*)illvm_pal_alloc((size_t)req);
        if (heap_buf) {
            int32_t written = illvm_pal_cp_get_bytes(cp, str->data, str->length, heap_buf, req);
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

static int32_t read_line_raw_bytes(char** out_buf, int32_t* out_len) {
    int32_t cap = 256;
    int32_t len = 0;
    int32_t got_any = 0;
    char* buf = (char*)illvm_pal_alloc((size_t)cap);
    if (!buf) {
        *out_buf = (char*)0;
        *out_len = 0;
        return 0;
    }
    for (;;) {
        char ch = 0;
        if (!illvm_pal_stream_read_byte(ILLVM_STD_IN, &ch)) break;
        got_any = 1;
        if (ch == '\n') break;
        if (ch == '\r') continue;
        if (len >= cap) {
            int32_t new_cap = cap * 2;
            char* nb = (char*)illvm_pal_alloc((size_t)new_cap);
            if (!nb) break;
            for (int32_t i = 0; i < len; i++) nb[i] = buf[i];
            illvm_pal_free(buf);
            buf = nb;
            cap = new_cap;
        }
        buf[len++] = ch;
    }
    if (!got_any && len == 0) {
        illvm_pal_free(buf);
        *out_buf = (char*)0;
        *out_len = 0;
        return 0;
    }
    *out_buf = buf;
    *out_len = len;
    return 1;
}

IllvmString* illvm_console_read_line_utf16(void) {
    uint16_t* wtmp = (uint16_t*)illvm_pal_alloc(4096 * sizeof(uint16_t));
    if (!wtmp) return (IllvmString*)0;
    uint32_t wlen = 0;
    int32_t ok = illvm_pal_console_read_line_utf16(wtmp, 4096, &wlen);
    if (!ok) {
        illvm_pal_free(wtmp);
        return (IllvmString*)0;
    }
    IllvmString* wres = illvm_string_from_utf16(wtmp, (int32_t)wlen);
    illvm_pal_free(wtmp);
    return wres;
}

IllvmArray* illvm_console_read_line_bytes(void) {
    char* buf = (char*)0;
    int32_t len = 0;
    if (!read_line_raw_bytes(&buf, &len)) return (IllvmArray*)0;
    IllvmArray* arr = illvm_array_alloc(len, 1, 0);
    if (arr && len > 0) {
        uint8_t* dst = (uint8_t*)(arr + 1);
        for (int32_t i = 0; i < len; i++) dst[i] = (uint8_t)buf[i];
    }
    illvm_pal_free(buf);
    return arr;
}

IllvmString* illvm_read_line(void) {
    int32_t cp = illvm_pal_console_get_input_cp();
    if (cp == 0) cp = 65001;
    if (cp == 1200 && !illvm_pal_console_is_redirected(ILLVM_STD_IN)) {
        IllvmString* wres = illvm_console_read_line_utf16();
        if (wres) return wres;
    }

    char* tmp = (char*)0;
    int32_t len = 0;
    if (!read_line_raw_bytes(&tmp, &len)) return (IllvmString*)0;
    if (len == 0) {
        illvm_pal_free(tmp);
        return illvm_string_alloc(0);
    }

    IllvmString* res = (IllvmString*)0;
    if (cp == 65001) {
        res = illvm_string_from_utf8(tmp, len);
    } else if (cp == 1200) {
        res = illvm_string_from_utf16((const uint16_t*)tmp, len / 2);
    } else {
        int32_t wreq = illvm_pal_cp_get_chars(cp, (const uint8_t*)tmp, len, (uint16_t*)0, 0);
        if (wreq > 0) {
            uint16_t* wbuf = (uint16_t*)illvm_pal_alloc((size_t)wreq * sizeof(uint16_t));
            if (wbuf) {
                int32_t wwritten = illvm_pal_cp_get_chars(cp, (const uint8_t*)tmp, len, wbuf, wreq);
                res = illvm_string_from_utf16(wbuf, wwritten > 0 ? wwritten : 0);
                illvm_pal_free(wbuf);
            }
        }
        if (!res) res = illvm_string_alloc(0);
    }
    illvm_pal_free(tmp);
    return res;
}

void illvm_console_write_utf16(int32_t stream, IllvmString* str) {
    if (!str || str->length <= 0) return;
    illvm_pal_console_write_utf16((IllvmStdStream)stream, str->data, (uint32_t)str->length);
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
