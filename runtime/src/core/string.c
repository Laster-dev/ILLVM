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

#define ILLVM_BIGINT_MAX_BLOCKS 42

typedef struct {
    uint32_t len;
    uint32_t blocks[ILLVM_BIGINT_MAX_BLOCKS];
} IllvmBigInt;

static void bi_set_u64(IllvmBigInt* a, uint64_t v) {
    if (v == 0) {
        a->len = 0;
    } else if (v <= 0xFFFFFFFFULL) {
        a->blocks[0] = (uint32_t)v;
        a->len = 1;
    } else {
        a->blocks[0] = (uint32_t)(v & 0xFFFFFFFFULL);
        a->blocks[1] = (uint32_t)(v >> 32);
        a->len = 2;
    }
}

static void bi_copy(IllvmBigInt* dst, const IllvmBigInt* src) {
    dst->len = src->len;
    for (uint32_t i = 0; i < src->len; i++) {
        dst->blocks[i] = src->blocks[i];
    }
}

static int bi_cmp(const IllvmBigInt* a, const IllvmBigInt* b) {
    if (a->len != b->len) return a->len < b->len ? -1 : 1;
    for (uint32_t i = a->len; i > 0; i--) {
        uint32_t idx = i - 1;
        if (a->blocks[idx] != b->blocks[idx])
            return a->blocks[idx] < b->blocks[idx] ? -1 : 1;
    }
    return 0;
}

static void bi_add(IllvmBigInt* dst, const IllvmBigInt* a, const IllvmBigInt* b) {
    uint32_t max_len = a->len > b->len ? a->len : b->len;
    uint64_t carry = 0;
    for (uint32_t i = 0; i < max_len; i++) {
        uint64_t sum = carry;
        if (i < a->len) sum += a->blocks[i];
        if (i < b->len) sum += b->blocks[i];
        dst->blocks[i] = (uint32_t)sum;
        carry = sum >> 32;
    }
    if (carry && max_len < ILLVM_BIGINT_MAX_BLOCKS) {
        dst->blocks[max_len++] = (uint32_t)carry;
    }
    dst->len = max_len;
}

static void bi_sub_inplace(IllvmBigInt* a, const IllvmBigInt* b) {
    uint64_t borrow = 0;
    for (uint32_t i = 0; i < a->len; i++) {
        uint64_t av = a->blocks[i];
        uint64_t bv = (i < b->len ? (uint64_t)b->blocks[i] : 0ULL) + borrow;
        if (av >= bv) {
            a->blocks[i] = (uint32_t)(av - bv);
            borrow = 0;
        } else {
            a->blocks[i] = (uint32_t)((1ULL << 32) + av - bv);
            borrow = 1;
        }
    }
    while (a->len > 0 && a->blocks[a->len - 1] == 0) {
        a->len--;
    }
}

static void bi_shift_left(IllvmBigInt* a, uint32_t shift) {
    if (a->len == 0 || shift == 0) return;
    uint32_t word_shift = shift >> 5;
    uint32_t bit_shift = shift & 31U;
    if (word_shift >= ILLVM_BIGINT_MAX_BLOCKS) {
        a->len = 0;
        return;
    }
    if (bit_shift == 0) {
        uint32_t max_copy = ILLVM_BIGINT_MAX_BLOCKS - word_shift;
        uint32_t copy_len = a->len < max_copy ? a->len : max_copy;
        for (uint32_t i = copy_len; i > 0; i--) {
            a->blocks[i - 1 + word_shift] = a->blocks[i - 1];
        }
        for (uint32_t i = 0; i < word_shift; i++) {
            a->blocks[i] = 0;
        }
        a->len = copy_len + word_shift;
    } else {
        uint32_t rshift = 32U - bit_shift;
        uint32_t hi = a->blocks[a->len - 1] >> rshift;
        uint32_t new_len = a->len + word_shift + (hi ? 1U : 0U);
        if (new_len > ILLVM_BIGINT_MAX_BLOCKS) {
            new_len = ILLVM_BIGINT_MAX_BLOCKS;
        }
        if (hi && a->len + word_shift < ILLVM_BIGINT_MAX_BLOCKS) {
            a->blocks[a->len + word_shift] = hi;
        }
        uint32_t start = a->len - 1;
        if (start + word_shift >= ILLVM_BIGINT_MAX_BLOCKS) {
            start = ILLVM_BIGINT_MAX_BLOCKS - 1 - word_shift;
        }
        for (uint32_t i = start; i > 0; i--) {
            a->blocks[i + word_shift] = (a->blocks[i] << bit_shift) | (a->blocks[i - 1] >> rshift);
        }
        a->blocks[word_shift] = a->blocks[0] << bit_shift;
        for (uint32_t i = 0; i < word_shift; i++) {
            a->blocks[i] = 0;
        }
        a->len = new_len;
    }
    while (a->len > 0 && a->blocks[a->len - 1] == 0) {
        a->len--;
    }
}

static void bi_mul_u32(IllvmBigInt* a, uint32_t m) {
    if (a->len == 0 || m == 1U) return;
    if (m == 0U) { a->len = 0; return; }
    uint64_t carry = 0;
    for (uint32_t i = 0; i < a->len; i++) {
        uint64_t prod = (uint64_t)a->blocks[i] * (uint64_t)m + carry;
        a->blocks[i] = (uint32_t)prod;
        carry = prod >> 32;
    }
    if (carry && a->len < ILLVM_BIGINT_MAX_BLOCKS) {
        a->blocks[a->len++] = (uint32_t)carry;
    }
}

static void bi_mul_pow10(IllvmBigInt* a, uint32_t exp) {
    static const uint32_t pow10_small[10] = {
        1U, 10U, 100U, 1000U, 10000U, 100000U, 1000000U, 10000000U, 100000000U, 1000000000U
    };
    while (exp >= 9U) {
        bi_mul_u32(a, 1000000000U);
        exp -= 9U;
    }
    if (exp > 0U) {
        bi_mul_u32(a, pow10_small[exp]);
    }
}

static uint32_t u64_log2(uint64_t v) {
    uint32_t r = 0;
    if (v >> 32) { v >>= 32; r += 32; }
    if (v >> 16) { v >>= 16; r += 16; }
    if (v >> 8)  { v >>= 8;  r += 8;  }
    if (v >> 4)  { v >>= 4;  r += 4;  }
    if (v >> 2)  { v >>= 2;  r += 2;  }
    if (v >> 1)  { r += 1; }
    return r;
}

/*
 * 零 CRT 精确 Dragon4 最短往返浮点格式化器（对齐 .NET 11 General "G" 格式）：
 * 保证任意 IEEE-754 binary64/binary32 值输出最短且往返逐位无损的十进制表示。
 */
static IllvmString* illvm_dragon4_format(uint64_t mant, int exp, int unequal_margins, int is_neg, int max_fixed_digits) {
    int accept_bounds = ((mant & 1ULL) == 0ULL);

    IllvmBigInt scaled_value, scale, margin_low, margin_high;
    if (unequal_margins) {
        if (exp > 0) {
            bi_set_u64(&scaled_value, mant);
            bi_shift_left(&scaled_value, (uint32_t)(exp + 2));
            bi_set_u64(&scale, 4ULL);
            bi_set_u64(&margin_low, 1ULL);
            bi_shift_left(&margin_low, (uint32_t)exp);
            bi_set_u64(&margin_high, 1ULL);
            bi_shift_left(&margin_high, (uint32_t)(exp + 1));
        } else {
            bi_set_u64(&scaled_value, mant << 2);
            bi_set_u64(&scale, 1ULL);
            bi_shift_left(&scale, (uint32_t)(2 - exp));
            bi_set_u64(&margin_low, 1ULL);
            bi_set_u64(&margin_high, 2ULL);
        }
    } else {
        if (exp > 0) {
            bi_set_u64(&scaled_value, mant);
            bi_shift_left(&scaled_value, (uint32_t)(exp + 1));
            bi_set_u64(&scale, 2ULL);
            bi_set_u64(&margin_low, 1ULL);
            bi_shift_left(&margin_low, (uint32_t)exp);
            bi_copy(&margin_high, &margin_low);
        } else {
            bi_set_u64(&scaled_value, mant << 1);
            bi_set_u64(&scale, 1ULL);
            bi_shift_left(&scale, (uint32_t)(1 - exp));
            bi_set_u64(&margin_low, 1ULL);
            bi_set_u64(&margin_high, 1ULL);
        }
    }

    int hi_bit = (int)u64_log2(mant) + exp;
    int64_t est = (int64_t)hi_bit * 78913LL;
    int exp10 = (int)(est >= 0 ? (est >> 18) : -((-est + 262143LL) >> 18));

    if (exp10 > 0) {
        bi_mul_pow10(&scale, (uint32_t)exp10);
    } else if (exp10 < 0) {
        uint32_t p = (uint32_t)(-exp10);
        bi_mul_pow10(&scaled_value, p);
        bi_mul_pow10(&margin_low, p);
        if (unequal_margins) bi_mul_pow10(&margin_high, p);
        else bi_copy(&margin_high, &margin_low);
    }

    IllvmBigInt hi_bound, scale10;
    for (;;) {
        bi_add(&hi_bound, &scaled_value, &margin_high);
        bi_copy(&scale10, &scale);
        bi_mul_u32(&scale10, 10U);
        int c_hi = bi_cmp(&hi_bound, &scale10);
        if (accept_bounds ? (c_hi >= 0) : (c_hi > 0)) {
            bi_copy(&scale, &scale10);
            exp10++;
            continue;
        }
        int c_lo = bi_cmp(&hi_bound, &scale);
        if (accept_bounds ? (c_lo < 0) : (c_lo <= 0)) {
            bi_mul_u32(&scaled_value, 10U);
            bi_mul_u32(&margin_low, 10U);
            if (unequal_margins) bi_mul_u32(&margin_high, 10U);
            else bi_copy(&margin_high, &margin_low);
            exp10--;
            continue;
        }
        break;
    }

    int digits[24];
    int sig_len = 0;
    for (;;) {
        int q = 0;
        while (bi_cmp(&scaled_value, &scale) >= 0) {
            bi_sub_inplace(&scaled_value, &scale);
            q++;
        }

        int cmp_low = bi_cmp(&scaled_value, &margin_low);
        int low = accept_bounds ? (cmp_low <= 0) : (cmp_low < 0);

        bi_add(&hi_bound, &scaled_value, &margin_high);
        int cmp_high = bi_cmp(&hi_bound, &scale);
        int high = accept_bounds ? (cmp_high >= 0) : (cmp_high > 0);

        if (!low && !high) {
            digits[sig_len++] = q;
            bi_mul_u32(&scaled_value, 10U);
            bi_mul_u32(&margin_low, 10U);
            if (unequal_margins) bi_mul_u32(&margin_high, 10U);
            else bi_copy(&margin_high, &margin_low);
        } else {
            if (low && !high) {
                digits[sig_len++] = q;
            } else if (high && !low) {
                digits[sig_len++] = q + 1;
            } else {
                bi_shift_left(&scaled_value, 1U);
                int cmp_mid = bi_cmp(&scaled_value, &scale);
                if (cmp_mid < 0) {
                    digits[sig_len++] = q;
                } else if (cmp_mid > 0) {
                    digits[sig_len++] = q + 1;
                } else {
                    digits[sig_len++] = ((q & 1) == 0) ? q : (q + 1);
                }
            }
            break;
        }
    }

    while (sig_len > 1 && digits[sig_len - 1] == 0) {
        sig_len--;
    }

    char buf[64];
    int pos = 0;
    if (is_neg) {
        buf[pos++] = '-';
    }

    /* .NET 11 General ("G") 最短往返格式：-4 <= exp10 < max_fixed_digits 使用定点表示，否则科学计数法 */
    if (exp10 >= -4 && exp10 < max_fixed_digits) {
        if (exp10 >= 0) {
            int int_digits = exp10 + 1;
            for (int i = 0; i < int_digits; i++) {
                buf[pos++] = (char)('0' + (i < sig_len ? digits[i] : 0));
            }
            if (sig_len > int_digits) {
                buf[pos++] = '.';
                for (int i = int_digits; i < sig_len; i++) {
                    buf[pos++] = (char)('0' + digits[i]);
                }
            }
        } else {
            buf[pos++] = '0';
            buf[pos++] = '.';
            for (int i = 0; i < (-exp10 - 1); i++) {
                buf[pos++] = '0';
            }
            for (int i = 0; i < sig_len; i++) {
                buf[pos++] = (char)('0' + digits[i]);
            }
        }
    } else {
        buf[pos++] = (char)('0' + digits[0]);
        if (sig_len > 1) {
            buf[pos++] = '.';
            for (int i = 1; i < sig_len; i++) {
                buf[pos++] = (char)('0' + digits[i]);
            }
        }
        buf[pos++] = 'E';
        int ae = exp10;
        if (ae < 0) {
            buf[pos++] = '-';
            ae = -ae;
        } else {
            buf[pos++] = '+';
        }
        if (ae >= 100) {
            buf[pos++] = (char)('0' + (ae / 100));
            buf[pos++] = (char)('0' + ((ae / 10) % 10));
            buf[pos++] = (char)('0' + (ae % 10));
        } else {
            buf[pos++] = (char)('0' + (ae / 10));
            buf[pos++] = (char)('0' + (ae % 10));
        }
    }

    return alloc_from_ascii(buf, pos);
}

IllvmString* illvm_f64_to_string(double value) {
    uint64_t bits = 0;
    memcpy(&bits, &value, sizeof(bits));
    uint64_t exp_bits = (bits >> 52) & 0x7FFULL;
    uint64_t mant_bits = bits & 0x000FFFFFFFFFFFFFULL;
    int is_neg = (bits >> 63) != 0;

    if (exp_bits == 0x7FFULL) {
        if (mant_bits != 0) return alloc_from_ascii("NaN", 3);
        return is_neg ? alloc_from_ascii("-Infinity", 9) : alloc_from_ascii("Infinity", 8);
    }
    if ((bits & 0x7FFFFFFFFFFFFFFFULL) == 0ULL) {
        return is_neg ? alloc_from_ascii("-0", 2) : alloc_from_ascii("0", 1);
    }

    uint64_t mant;
    int exp;
    int unequal_margins;
    if (exp_bits != 0) {
        mant = (1ULL << 52) | mant_bits;
        exp = (int)exp_bits - 1023 - 52;
        unequal_margins = (mant_bits == 0 && exp_bits > 1);
    } else {
        mant = mant_bits;
        exp = 1 - 1023 - 52;
        unequal_margins = 0;
    }
    return illvm_dragon4_format(mant, exp, unequal_margins, is_neg, 17);
}

IllvmString* illvm_f32_to_string(float value) {
    uint32_t bits = 0;
    memcpy(&bits, &value, sizeof(bits));
    uint32_t exp_bits = (bits >> 23) & 0xFFU;
    uint32_t mant_bits = bits & 0x007FFFFFU;
    int is_neg = (bits >> 31) != 0;

    if (exp_bits == 0xFFU) {
        if (mant_bits != 0) return alloc_from_ascii("NaN", 3);
        return is_neg ? alloc_from_ascii("-Infinity", 9) : alloc_from_ascii("Infinity", 8);
    }
    if ((bits & 0x7FFFFFFFU) == 0U) {
        return is_neg ? alloc_from_ascii("-0", 2) : alloc_from_ascii("0", 1);
    }

    uint64_t mant;
    int exp;
    int unequal_margins;
    if (exp_bits != 0) {
        mant = (1ULL << 23) | (uint64_t)mant_bits;
        exp = (int)exp_bits - 127 - 23;
        unequal_margins = (mant_bits == 0 && exp_bits > 1);
    } else {
        mant = (uint64_t)mant_bits;
        exp = 1 - 127 - 23;
        unequal_margins = 0;
    }
    return illvm_dragon4_format(mant, exp, unequal_margins, is_neg, 9);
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
