/*
 * 零 CRT 高精度 IEEE-754 数学库、浮点位转换与 Buffer 内存操作原语（平台无关）。
 * 不依赖 libm / MSVCRT，全部基于 IEEE-754 范围归约 + 泰勒/切比雪夫/牛顿迭代实现。
 */
#include "illvm/array.h"
#include <stdint.h>
#include <stddef.h>

extern void* memcpy(void* dst, const void* src, size_t count);

static const double PI      = 3.1415926535897932384626433832795;
static const double HALF_PI = 1.5707963267948966192313216916398;
static const double TWO_PI  = 6.2831853071795864769252867665590;
static const double LN2     = 0.6931471805599453094172321214582;

/* === 位转换 === */
int64_t illvm_f64_to_bits(double v) {
    union { double d; int64_t i; } u;
    u.d = v;
    return u.i;
}

double illvm_bits_to_f64(int64_t bits) {
    union { double d; int64_t i; } u;
    u.i = bits;
    return u.d;
}

int32_t illvm_f32_to_bits(float v) {
    union { float f; int32_t i; } u;
    u.f = v;
    return u.i;
}

float illvm_bits_to_f32(int32_t bits) {
    union { float f; int32_t i; } u;
    u.i = bits;
    return u.f;
}

static int is_nan_d(double x) { return x != x; }
static int is_inf_d(double x) {
    uint64_t b = (uint64_t)illvm_f64_to_bits(x);
    return (b & 0x7FFFFFFFFFFFFFFFULL) == 0x7FF0000000000000ULL;
}

/* === 取整系列 === */
double illvm_math_trunc(double x) {
    if (is_nan_d(x) || is_inf_d(x)) return x;
    if (x >= 4503599627370496.0 || x <= -4503599627370496.0) return x;
    return (double)(int64_t)x;
}

double illvm_math_floor(double x) {
    if (is_nan_d(x) || is_inf_d(x)) return x;
    double t = illvm_math_trunc(x);
    return (x < t) ? (t - 1.0) : t;
}

double illvm_math_ceil(double x) {
    if (is_nan_d(x) || is_inf_d(x)) return x;
    double t = illvm_math_trunc(x);
    return (x > t) ? (t + 1.0) : t;
}

/* === 平方根与立方根 === */
double illvm_math_sqrt(double x) {
    if (is_nan_d(x) || x < 0.0) return illvm_bits_to_f64(0x7FF8000000000000LL);
    if (x == 0.0 || is_inf_d(x)) return x;
    /* 初始猜测：指数减半（无符号加法避免 x < 1.0 时下溢） */
    uint64_t b = (uint64_t)illvm_f64_to_bits(x);
    uint64_t guess_bits = (b >> 1) + (0x3FF0000000000000ULL >> 1);
    double y = illvm_bits_to_f64((int64_t)guess_bits);
    for (int i = 0; i < 6; i++) {
        y = 0.5 * (y + x / y);
    }
    return y;
}

double illvm_math_cbrt(double x) {
    if (is_nan_d(x) || x == 0.0 || is_inf_d(x)) return x;
    double sign = (x < 0.0) ? -1.0 : 1.0;
    double ax = (x < 0.0) ? -x : x;
    uint64_t b = (uint64_t)illvm_f64_to_bits(ax);
    int64_t exp = (int64_t)((b >> 52) & 0x7FF) - 1023;
    int64_t exp3 = exp / 3;
    uint64_t guess_bits = ((uint64_t)(exp3 + 1023) << 52) | (b & 0x000FFFFFFFFFFFFFULL);
    double y = illvm_bits_to_f64((int64_t)guess_bits);
    for (int i = 0; i < 8; i++) {
        y = (2.0 * y + ax / (y * y)) / 3.0;
    }
    return sign * y;
}

/* === 三角函数 === */
static double reduce_trig(double x, int* quadrant) {
    double k_f = illvm_math_floor(x / HALF_PI + 0.5);
    int64_t k = (int64_t)k_f;
    *quadrant = (int)(k & 3);
    return x - k_f * HALF_PI;
}

static double sin_poly(double r) {
    double r2 = r * r;
    double term = r;
    double sum = r;
    for (int n = 1; n <= 9; n++) {
        term = -term * r2 / (double)((2 * n) * (2 * n + 1));
        sum += term;
    }
    return sum;
}

static double cos_poly(double r) {
    double r2 = r * r;
    double term = 1.0;
    double sum = 1.0;
    for (int n = 1; n <= 9; n++) {
        term = -term * r2 / (double)((2 * n - 1) * (2 * n));
        sum += term;
    }
    return sum;
}

double illvm_math_sin(double x) {
    if (is_nan_d(x) || is_inf_d(x)) return illvm_bits_to_f64(0x7FF8000000000000LL);
    int q = 0;
    double r = reduce_trig(x, &q);
    switch (q) {
        case 0: return  sin_poly(r);
        case 1: return  cos_poly(r);
        case 2: return -sin_poly(r);
        default: return -cos_poly(r);
    }
}

double illvm_math_cos(double x) {
    if (is_nan_d(x) || is_inf_d(x)) return illvm_bits_to_f64(0x7FF8000000000000LL);
    int q = 0;
    double r = reduce_trig(x, &q);
    switch (q) {
        case 0: return  cos_poly(r);
        case 1: return -sin_poly(r);
        case 2: return -cos_poly(r);
        default: return  sin_poly(r);
    }
}

double illvm_math_tan(double x) {
    return illvm_math_sin(x) / illvm_math_cos(x);
}

/* === 指数与对数 === */
double illvm_math_exp(double x) {
    if (is_nan_d(x)) return x;
    if (x > 709.782712893384) return illvm_bits_to_f64(0x7FF0000000000000LL);
    if (x < -745.1332191019412) return 0.0;
    double kf = illvm_math_floor(x / LN2 + 0.5);
    int64_t k = (int64_t)kf;
    double r = x - kf * LN2;
    double term = 1.0;
    double sum = 1.0;
    for (int n = 1; n <= 18; n++) {
        term = term * r / (double)n;
        sum += term;
    }
    /* 乘以 2^k */
    if (k >= -1022 && k <= 1023) {
        uint64_t pow2k = (uint64_t)(k + 1023) << 52;
        return sum * illvm_bits_to_f64((int64_t)pow2k);
    }
    double scale = 1.0;
    while (k > 0) { scale *= 2.0; k--; }
    while (k < 0) { scale *= 0.5; k++; }
    return sum * scale;
}

double illvm_math_log(double x) {
    if (is_nan_d(x) || x < 0.0) return illvm_bits_to_f64(0x7FF8000000000000LL);
    if (x == 0.0) return illvm_bits_to_f64((int64_t)0xFFF0000000000000ULL);
    if (is_inf_d(x)) return x;

    /* 归一化到 m in [sqrt(0.5), sqrt(2)]，使用 atanh 级数快速收敛 */
    uint64_t b = (uint64_t)illvm_f64_to_bits(x);
    int64_t exp = (int64_t)((b >> 52) & 0x7FF) - 1023;
    uint64_t m_bits = (b & 0x000FFFFFFFFFFFFFULL) | (1023ULL << 52);
    double m = illvm_bits_to_f64((int64_t)m_bits);
    if (m > 1.4142135623730951) {
        m *= 0.5;
        exp += 1;
    }
    double t = (m - 1.0) / (m + 1.0);
    double t2 = t * t;
    double term = t;
    double sum = t;
    for (int n = 3; n <= 29; n += 2) {
        term *= t2;
        sum += term / (double)n;
    }
    return 2.0 * sum + (double)exp * LN2;
}

double illvm_math_pow(double x, double y) {
    if (y == 0.0) return 1.0;
    if (x == 1.0) return 1.0;
    if (is_nan_d(x) || is_nan_d(y)) return illvm_bits_to_f64(0x7FF8000000000000LL);
    if (x == 0.0) return (y > 0.0) ? 0.0 : illvm_bits_to_f64(0x7FF0000000000000LL);
    if (x < 0.0) {
        double yi = illvm_math_trunc(y);
        if (yi != y) return illvm_bits_to_f64(0x7FF8000000000000LL);
        double res = illvm_math_exp(y * illvm_math_log(-x));
        return (((int64_t)yi) & 1) ? -res : res;
    }
    return illvm_math_exp(y * illvm_math_log(x));
}

/* === 反三角函数 === */
static double atan_unit(double x) {
    /* |x| <= 1，若 > 0.41421356 用 atan(x) = pi/4 + atan((x-1)/(x+1)) 加速收敛 */
    if (x > 0.41421356237309505) {
        double u = (x - 1.0) / (x + 1.0);
        return (HALF_PI * 0.5) + atan_unit(u);
    }
    if (x < -0.41421356237309505) {
        double u = (x + 1.0) / (1.0 - x);
        return -(HALF_PI * 0.5) + atan_unit(u);
    }
    double x2 = x * x;
    double term = x;
    double sum = x;
    for (int n = 3; n <= 25; n += 2) {
        term = -term * x2;
        sum += term / (double)n;
    }
    return sum;
}

double illvm_math_atan(double x) {
    if (is_nan_d(x)) return x;
    if (x > 1.0)  return  HALF_PI - atan_unit(1.0 / x);
    if (x < -1.0) return -HALF_PI - atan_unit(1.0 / x);
    return atan_unit(x);
}

double illvm_math_atan2(double y, double x) {
    if (is_nan_d(x) || is_nan_d(y)) return illvm_bits_to_f64(0x7FF8000000000000LL);
    if (x > 0.0) return illvm_math_atan(y / x);
    if (x < 0.0) return (y >= 0.0) ? (illvm_math_atan(y / x) + PI) : (illvm_math_atan(y / x) - PI);
    if (y > 0.0) return HALF_PI;
    if (y < 0.0) return -HALF_PI;
    return 0.0;
}

double illvm_math_asin(double x) {
    if (is_nan_d(x) || x < -1.0 || x > 1.0) return illvm_bits_to_f64(0x7FF8000000000000LL);
    return illvm_math_atan2(x, illvm_math_sqrt(1.0 - x * x));
}

double illvm_math_acos(double x) {
    if (is_nan_d(x) || x < -1.0 || x > 1.0) return illvm_bits_to_f64(0x7FF8000000000000LL);
    return HALF_PI - illvm_math_asin(x);
}

/* === System.Buffer 原语 === */
int32_t illvm_buffer_byte_length(IllvmArray* arr) {
    if (!arr) return 0;
    return arr->length * arr->elem_size;
}

uint8_t illvm_buffer_get_byte(IllvmArray* arr, int32_t index) {
    if (!arr || index < 0 || index >= arr->length * arr->elem_size) return 0;
    const uint8_t* data = (const uint8_t*)(arr + 1);
    return data[index];
}

void illvm_buffer_set_byte(IllvmArray* arr, int32_t index, uint8_t value) {
    if (!arr || index < 0 || index >= arr->length * arr->elem_size) return;
    uint8_t* data = (uint8_t*)(arr + 1);
    data[index] = value;
}

void illvm_buffer_block_copy(IllvmArray* src, int32_t srcOffset, IllvmArray* dst, int32_t dstOffset, int32_t count) {
    if (!src || !dst || count <= 0) return;
    const uint8_t* s = (const uint8_t*)(src + 1) + srcOffset;
    uint8_t* d = (uint8_t*)(dst + 1) + dstOffset;
    /* 处理同数组重叠区间（memmove 语义） */
    if (d < s || d >= s + count) {
        memcpy(d, s, (size_t)count);
    } else {
        for (int32_t i = count - 1; i >= 0; i--) d[i] = s[i];
    }
}

void illvm_buffer_mem_copy(const void* src, void* dst, uint64_t count) {
    if (!src || !dst || count == 0) return;
    const uint8_t* s = (const uint8_t*)src;
    uint8_t* d = (uint8_t*)dst;
    if (d < s || d >= s + count) {
        memcpy(d, s, (size_t)count);
    } else {
        for (uint64_t i = count; i > 0; i--) d[i - 1] = s[i - 1];
    }
}
