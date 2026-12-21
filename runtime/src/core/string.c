/*
 * 平台无关的 ARC 字符串实现。
 */
#include "illvm/string.h"
#include "illvm/arc.h"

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
    size_t total = sizeof(IllvmString) + (size_t)length + 1;
    IllvmString* s = (IllvmString*)illvm_arc_alloc(total, &illvm_vtable_string);
    s->length = length;
    s->data[length] = '\0';
    return s;
}

IllvmString* illvm_string_concat(IllvmString* a, IllvmString* b) {
    int32_t lenA = a ? a->length : 0;
    int32_t lenB = b ? b->length : 0;
    IllvmString* res = illvm_string_alloc(lenA + lenB);
    if (lenA > 0) memcpy(res->data, a->data, (size_t)lenA);
    if (lenB > 0) memcpy(res->data + lenA, b->data, (size_t)lenB);
    res->data[lenA + lenB] = '\0';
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
        uint8_t ca = (uint8_t)a->data[i];
        uint8_t cb = (uint8_t)b->data[i];
        if (ca != cb) return ca < cb ? -1 : 1;
    }
    if (a->length == b->length) return 0;
    return a->length < b->length ? -1 : 1;
}

int32_t illvm_string_hash(IllvmString* s) {
    if (!s) return 0;
    uint32_t h = 2166136261u;
    for (int32_t i = 0; i < s->length; i++) {
        h ^= (uint8_t)s->data[i];
        h *= 16777619u;
    }
    return (int32_t)h;
}

int32_t illvm_string_char_at(IllvmString* s, int32_t index) {
    if (!s || index < 0 || index >= s->length) return 0;
    return (uint8_t)s->data[index];
}

IllvmString* illvm_string_substring(IllvmString* s, int32_t start, int32_t length) {
    if (!s || start < 0 || length <= 0 || start >= s->length)
        return illvm_string_alloc(0);
    if (start + length > s->length)
        length = s->length - start;
    IllvmString* res = illvm_string_alloc(length);
    memcpy(res->data, s->data + start, (size_t)length);
    return res;
}

int32_t illvm_string_index_of(IllvmString* s, int32_t ch) {
    if (!s) return -1;
    for (int32_t i = 0; i < s->length; i++) {
        if ((uint8_t)s->data[i] == (uint8_t)ch) return i;
    }
    return -1;
}

IllvmString* illvm_string_from_bytes(IllvmArray* bytes, int32_t length) {
    if (!bytes || length <= 0) return illvm_string_alloc(0);
    if (length > bytes->length) length = bytes->length;
    IllvmString* res = illvm_string_alloc(length);
    const uint8_t* src = (const uint8_t*)bytes + sizeof(IllvmArray);
    memcpy(res->data, src, (size_t)length);
    return res;
}

IllvmString* illvm_string_from_char_count(int32_t ch, int32_t count) {
    if (count <= 0) return illvm_string_alloc(0);
    IllvmString* res = illvm_string_alloc(count);
    for (int32_t i = 0; i < count; i++) res->data[i] = (char)(uint8_t)ch;
    return res;
}

IllvmString* illvm_string_from_chars(IllvmArray* chars, int32_t start, int32_t length) {
    if (!chars || start < 0 || length <= 0 || start >= chars->length) return illvm_string_alloc(0);
    if (start + length > chars->length) length = chars->length - start;
    IllvmString* res = illvm_string_alloc(length);
    const uint16_t* src = (const uint16_t*)((const uint8_t*)chars + sizeof(IllvmArray));
    for (int32_t i = 0; i < length; i++) res->data[i] = (char)(uint8_t)src[start + i];
    return res;
}

IllvmString* illvm_i32_to_string(int32_t value) {
    char buf[32];
    int len = illvm_format_i64((int64_t)value, buf);
    IllvmString* s = illvm_string_alloc(len);
    memcpy(s->data, buf, (size_t)len);
    return s;
}

IllvmString* illvm_i64_to_string(int64_t value) {
    char buf[32];
    int len = illvm_format_i64(value, buf);
    IllvmString* s = illvm_string_alloc(len);
    memcpy(s->data, buf, (size_t)len);
    return s;
}

IllvmString* illvm_f64_to_string(double value) {
    if (value != value) {
        IllvmString* nan = illvm_string_alloc(3);
        memcpy(nan->data, "NaN", 3);
        return nan;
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
    IllvmString* s = illvm_string_alloc(pos);
    memcpy(s->data, buf, (size_t)pos);
    return s;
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
        acc = acc * 10 + (s->data[i] - '0');
        i++;
    }
    return acc * sign;
}
