/*
 * 平台无关的 ARC 字符串实现（.NET 标准 UTF-16LE 布局，零 CRT）。
 */
#include "illvm/string.h"
#include "illvm/arc.h"
#include "illvm/pal.h"

extern void* memcpy(void* dst, const void* src, size_t count);

const IllvmVTable illvm_vtable_string = { (IllvmDtor)0, -10, 0 };

int illvm_format_i64(int64_t value, char* buf) {
    int pos = 0;
    uint64_t u;
    if (value < 0) {
        buf[pos++] = '-';
        u = (uint64_t)(-(value + 1)) + 1ULL;
    } else {
        u = (uint64_t)value;
    }
    if (u == 0) {
        buf[pos++] = '0';
    } else {
        char rev[32];
        int r = 0;
        while (u > 0) {
            rev[r++] = (char)('0' + (u % 10));
            u /= 10;
        }
        while (r > 0) {
            buf[pos++] = rev[--r];
        }
    }
    return pos;
}

IllvmString* illvm_string_alloc(int32_t length) {
    if (length < 0) length = 0;
    size_t total = sizeof(IllvmString) + ((size_t)length + 1) * sizeof(uint16_t);
    IllvmString* s = (IllvmString*)illvm_arc_alloc(total, &illvm_vtable_string);
    s->length = length;
    s->data[length] = 0;
    return s;
}

IllvmString* illvm_string_from_utf16(const uint16_t* utf16, int32_t char_len) {
    if (!utf16) return illvm_string_alloc(0);
    if (char_len < 0) {
        char_len = 0;
        while (utf16[char_len] != 0) char_len++;
    }
    if (char_len == 0) return illvm_string_alloc(0);
    IllvmString* s = illvm_string_alloc(char_len);
    memcpy(s->data, utf16, (size_t)char_len * sizeof(uint16_t));
    return s;
}

static int32_t decode_utf8_one(const uint8_t* p, int32_t rem, uint32_t* out_cp) {
    uint8_t b0 = p[0];
    if (b0 < 0x80) {
        *out_cp = b0;
        return 1;
    }
    if ((b0 & 0xE0) == 0xC0) {
        if (rem >= 2 && (p[1] & 0xC0) == 0x80) {
            uint32_t cp = ((uint32_t)(b0 & 0x1F) << 6) | (uint32_t)(p[1] & 0x3F);
            if (cp >= 0x80) {
                *out_cp = cp;
                return 2;
            }
        }
        *out_cp = 0xFFFD;
        return 1;
    }
    if ((b0 & 0xF0) == 0xE0) {
        if (rem >= 3 && (p[1] & 0xC0) == 0x80 && (p[2] & 0xC0) == 0x80) {
            uint32_t cp = ((uint32_t)(b0 & 0x0F) << 12)
                        | ((uint32_t)(p[1] & 0x3F) << 6)
                        | (uint32_t)(p[2] & 0x3F);
            if (cp >= 0x800 && (cp < 0xD800 || cp > 0xDFFF)) {
                *out_cp = cp;
                return 3;
            }
        }
        *out_cp = 0xFFFD;
        return 1;
    }
    if ((b0 & 0xF8) == 0xF0) {
        if (rem >= 4 && (p[1] & 0xC0) == 0x80 && (p[2] & 0xC0) == 0x80 && (p[3] & 0xC0) == 0x80) {
            uint32_t cp = ((uint32_t)(b0 & 0x07) << 18)
                        | ((uint32_t)(p[1] & 0x3F) << 12)
                        | ((uint32_t)(p[2] & 0x3F) << 6)
                        | (uint32_t)(p[3] & 0x3F);
            if (cp >= 0x10000 && cp <= 0x10FFFF) {
                *out_cp = cp;
                return 4;
            }
        }
        *out_cp = 0xFFFD;
        return 1;
    }
    *out_cp = 0xFFFD;
    return 1;
}

IllvmString* illvm_string_from_utf8(const char* utf8, int32_t byte_len) {
    if (!utf8) return illvm_string_alloc(0);
    if (byte_len < 0) {
        byte_len = 0;
        while (utf8[byte_len] != '\0') byte_len++;
    }
    if (byte_len == 0) return illvm_string_alloc(0);

    const uint8_t* src = (const uint8_t*)utf8;
    int32_t u16_len = 0;
    int32_t i = 0;
    while (i < byte_len) {
        uint32_t cp = 0;
        int32_t adv = decode_utf8_one(src + i, byte_len - i, &cp);
        u16_len += (cp > 0xFFFF) ? 2 : 1;
        i += adv;
    }

    IllvmString* res = illvm_string_alloc(u16_len);
    int32_t out = 0;
    i = 0;
    while (i < byte_len) {
        uint32_t cp = 0;
        int32_t adv = decode_utf8_one(src + i, byte_len - i, &cp);
        if (cp <= 0xFFFF) {
            res->data[out++] = (uint16_t)cp;
        } else {
            uint32_t adj = cp - 0x10000;
            res->data[out++] = (uint16_t)(0xD800 + (adj >> 10));
            res->data[out++] = (uint16_t)(0xDC00 + (adj & 0x3FF));
        }
        i += adv;
    }
    return res;
}

int32_t illvm_string_to_utf8_len(const IllvmString* s) {
    if (!s || s->length <= 0) return 0;
    int32_t bytes = 0;
    for (int32_t i = 0; i < s->length; i++) {
        uint16_t c = s->data[i];
        if (c < 0x80) {
            bytes += 1;
        } else if (c < 0x800) {
            bytes += 2;
        } else if (c >= 0xD800 && c <= 0xDBFF && i + 1 < s->length) {
            uint16_t lo = s->data[i + 1];
            if (lo >= 0xDC00 && lo <= 0xDFFF) {
                bytes += 4;
                i++;
            } else {
                bytes += 3;
            }
        } else {
            bytes += 3;
        }
    }
    return bytes;
}

int32_t illvm_string_to_utf8(const IllvmString* s, char* dst, int32_t dst_cap) {
    if (!dst || dst_cap <= 0) return 0;
    if (!s || s->length <= 0) {
        dst[0] = '\0';
        return 0;
    }
    int32_t pos = 0;
    int32_t limit = dst_cap - 1;
    for (int32_t i = 0; i < s->length; i++) {
        uint32_t cp = s->data[i];
        if (cp >= 0xD800 && cp <= 0xDBFF) {
            if (i + 1 < s->length && s->data[i + 1] >= 0xDC00 && s->data[i + 1] <= 0xDFFF) {
                cp = 0x10000 + (((cp - 0xD800) << 10) | (uint32_t)(s->data[i + 1] - 0xDC00));
                i++;
            } else {
                cp = 0xFFFD;
            }
        } else if (cp >= 0xDC00 && cp <= 0xDFFF) {
            cp = 0xFFFD;
        }

        if (cp < 0x80) {
            if (pos + 1 > limit) break;
            dst[pos++] = (char)cp;
        } else if (cp < 0x800) {
            if (pos + 2 > limit) break;
            dst[pos++] = (char)(0xC0 | (cp >> 6));
            dst[pos++] = (char)(0x80 | (cp & 0x3F));
        } else if (cp <= 0xFFFF) {
            if (pos + 3 > limit) break;
            dst[pos++] = (char)(0xE0 | (cp >> 12));
            dst[pos++] = (char)(0x80 | ((cp >> 6) & 0x3F));
            dst[pos++] = (char)(0x80 | (cp & 0x3F));
        } else {
            if (pos + 4 > limit) break;
            dst[pos++] = (char)(0xF0 | (cp >> 18));
            dst[pos++] = (char)(0x80 | ((cp >> 12) & 0x3F));
            dst[pos++] = (char)(0x80 | ((cp >> 6) & 0x3F));
            dst[pos++] = (char)(0x80 | (cp & 0x3F));
        }
    }
    dst[pos] = '\0';
    return pos;
}

char* illvm_string_alloc_utf8(const IllvmString* s, int32_t* out_len) {
    int32_t len = illvm_string_to_utf8_len(s);
    char* buf = (char*)illvm_pal_alloc((size_t)len + 1);
    if (!buf) {
        if (out_len) *out_len = 0;
        return (char*)0;
    }
    int32_t written = illvm_string_to_utf8(s, buf, len + 1);
    if (out_len) *out_len = written;
    return buf;
}

IllvmString* illvm_string_concat(IllvmString* a, IllvmString* b) {
    int32_t lenA = a ? a->length : 0;
    int32_t lenB = b ? b->length : 0;
    IllvmString* res = illvm_string_alloc(lenA + lenB);
    if (lenA > 0) memcpy(res->data, a->data, (size_t)lenA * sizeof(uint16_t));
    if (lenB > 0) memcpy(res->data + lenA, b->data, (size_t)lenB * sizeof(uint16_t));
    res->data[lenA + lenB] = 0;
    return res;
}

int32_t illvm_string_length(IllvmString* s) {
    return s ? s->length : 0;
}

int32_t illvm_string_equals(IllvmString* a, IllvmString* b) {
    if (a == b) return 1;
    if (!a || !b) return 0;
    if (a->length != b->length) return 0;
    for (int32_t i = 0; i < a->length; i++) {
        if (a->data[i] != b->data[i]) return 0;
    }
    return 1;
}

int32_t illvm_string_compare(IllvmString* a, IllvmString* b) {
    if (a == b) return 0;
    if (!a) return -1;
    if (!b) return 1;
    int32_t min_len = a->length < b->length ? a->length : b->length;
    for (int32_t i = 0; i < min_len; i++) {
        uint16_t ca = a->data[i];
        uint16_t cb = b->data[i];
        if (ca != cb) return ca < cb ? -1 : 1;
    }
    if (a->length == b->length) return 0;
    return a->length < b->length ? -1 : 1;
}

int32_t illvm_string_hash(IllvmString* s) {
    if (!s) return 0;
    uint32_t h = 2166136261u;
    for (int32_t i = 0; i < s->length; i++) {
        h ^= (uint32_t)s->data[i];
        h *= 16777619u;
    }
    return (int32_t)h;
}

int32_t illvm_string_char_at(IllvmString* s, int32_t index) {
    if (!s || index < 0 || index >= s->length) return 0;
    return (int32_t)s->data[index];
}

IllvmString* illvm_string_substring(IllvmString* s, int32_t start, int32_t length) {
    if (!s || start < 0 || length <= 0 || start >= s->length)
        return illvm_string_alloc(0);
    if (start + length > s->length)
        length = s->length - start;
    IllvmString* res = illvm_string_alloc(length);
    memcpy(res->data, s->data + start, (size_t)length * sizeof(uint16_t));
    return res;
}

int32_t illvm_string_index_of(IllvmString* s, int32_t ch) {
    if (!s) return -1;
    uint16_t target = (uint16_t)ch;
    for (int32_t i = 0; i < s->length; i++) {
        if (s->data[i] == target) return i;
    }
    return -1;
}

IllvmString* illvm_string_from_bytes(IllvmArray* bytes, int32_t length) {
    if (!bytes || length <= 0) return illvm_string_alloc(0);
    if (length > bytes->length) length = bytes->length;
    const char* src = (const char*)((const uint8_t*)bytes + sizeof(IllvmArray));
    return illvm_string_from_utf8(src, length);
}

IllvmString* illvm_string_from_char_count(int32_t ch, int32_t count) {
    if (count <= 0) return illvm_string_alloc(0);
    IllvmString* res = illvm_string_alloc(count);
    uint16_t u = (uint16_t)ch;
    for (int32_t i = 0; i < count; i++) res->data[i] = u;
    return res;
}

IllvmString* illvm_string_from_chars(IllvmArray* chars, int32_t start, int32_t length) {
    if (!chars || start < 0 || length <= 0 || start >= chars->length) return illvm_string_alloc(0);
    if (start + length > chars->length) length = chars->length - start;
    IllvmString* res = illvm_string_alloc(length);
    const uint16_t* src = (const uint16_t*)((const uint8_t*)chars + sizeof(IllvmArray));
    memcpy(res->data, src + start, (size_t)length * sizeof(uint16_t));
    return res;
}

static IllvmString* alloc_from_ascii(const char* buf, int len) {
    IllvmString* s = illvm_string_alloc(len);
    for (int i = 0; i < len; i++) {
        s->data[i] = (uint16_t)(uint8_t)buf[i];
    }
    return s;
}

IllvmString* illvm_i32_to_string(int32_t value) {
    char buf[32];
    int len = illvm_format_i64((int64_t)value, buf);
    return alloc_from_ascii(buf, len);
}

IllvmString* illvm_i64_to_string(int64_t value) {
    char buf[32];
    int len = illvm_format_i64(value, buf);
    return alloc_from_ascii(buf, len);
}

IllvmString* illvm_f64_to_string(double value) {
    if (value != value) {
        return alloc_from_ascii("NaN", 3);
    }
    char buf[64];
    int pos = 0;
    if (value < 0.0) {
        buf[pos++] = '-';
        value = -value;
    }
    int64_t int_part = (int64_t)value;
    pos += illvm_format_i64(int_part, buf + pos);

    double frac = value - (double)int_part;
    if (frac > 1e-9) {
        int64_t scaled = (int64_t)(frac * 1000000.0 + 0.5);
        if (scaled > 0) {
            char fbuf[8];
            int flen = 6;
            for (int i = 5; i >= 0; i--) {
                fbuf[i] = (char)('0' + (scaled % 10));
                scaled /= 10;
            }
            while (flen > 0 && fbuf[flen - 1] == '0') flen--;
            if (flen > 0) {
                buf[pos++] = '.';
                for (int i = 0; i < flen; i++) buf[pos++] = fbuf[i];
            }
        }
    }
    return alloc_from_ascii(buf, pos);
}

int32_t illvm_parse_i32(IllvmString* s) {
    return (int32_t)illvm_parse_i64(s);
}

int64_t illvm_parse_i64(IllvmString* s) {
    if (!s || s->length == 0) return 0;
    int32_t i = 0;
    while (i < s->length && (s->data[i] == ' ' || s->data[i] == '\t')) i++;
    int64_t sign = 1;
    if (i < s->length && s->data[i] == '-') { sign = -1; i++; }
    else if (i < s->length && s->data[i] == '+') { i++; }
    int64_t acc = 0;
    while (i < s->length && s->data[i] >= '0' && s->data[i] <= '9') {
        acc = acc * 10 + (int64_t)(s->data[i] - '0');
        i++;
    }
    return acc * sign;
}
