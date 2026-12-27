#nullable enable

namespace System.Globalization
{
    /// <summary>
    /// Standard Unicode BMP numeric, decimal digit, and digit value tables (Unicode 15/16).
    /// </summary>
    internal static class UnicodeNumericData
    {
        // (startCodePoint, endCodePoint) inclusive ranges for Unicode Nd blocks of exactly 10 digits (0..9).
        private static readonly int[] s_decimalDigitRanges =
        {
            0x0030, 0x0039, // ASCII digits
            0x0660, 0x0669, // Arabic-Indic
            0x06F0, 0x06F9, // Extended Arabic-Indic
            0x07C0, 0x07C9, // NKo
            0x0966, 0x096F, // Devanagari
            0x09E6, 0x09EF, // Bengali
            0x0A66, 0x0A6F, // Gurmukhi
            0x0AE6, 0x0AEF, // Gujarati
            0x0B66, 0x0B6F, // Oriya
            0x0BE6, 0x0BEF, // Tamil
            0x0C66, 0x0C6F, // Telugu
            0x0CE6, 0x0CEF, // Kannada
            0x0D66, 0x0D6F, // Malayalam
            0x0DE6, 0x0DEF, // Sinhala Lith
            0x0E50, 0x0E59, // Thai
            0x0ED0, 0x0ED9, // Lao
            0x0F20, 0x0F29, // Tibetan
            0x1040, 0x1049, // Myanmar
            0x1090, 0x1099, // Myanmar Shan
            0x17E0, 0x17E9, // Khmer
            0x1810, 0x1819, // Mongolian
            0x1946, 0x194F, // Limbu
            0x19D0, 0x19D9, // New Tai Lue
            0x1A80, 0x1A89, // Tai Tham Hora
            0x1A90, 0x1A99, // Tai Tham Tham
            0x1B50, 0x1B59, // Balinese
            0x1BB0, 0x1BB9, // Sundanese
            0x1C40, 0x1C49, // Lepcha
            0x1C50, 0x1C59, // Ol Chiki
            0xA620, 0xA629, // Vai
            0xA8D0, 0xA8D9, // Saurashtra
            0xA900, 0xA909, // Kayah Li
            0xA9D0, 0xA9D9, // Javanese
            0xA9F0, 0xA9F9, // Myanmar Tai Laing
            0xAA50, 0xAA59, // Cham
            0xABF0, 0xABF9, // Meetei Mayek
            0xFF10, 0xFF19, // Fullwidth
        };

        internal static int GetDecimalDigitValue(char ch)
        {
            if (ch is >= '0' and <= '9')
                return ch - '0';

            if (ch < 0x0660)
                return -1;

            int[] ranges = s_decimalDigitRanges;
            for (int i = 2; i < ranges.Length; i += 2)
            {
                int start = ranges[i];
                if (ch < start)
                    return -1;
                if (ch <= ranges[i + 1])
                    return ch - start;
            }

            return -1;
        }

        internal static int GetDigitValue(char ch)
        {
            int dec = GetDecimalDigitValue(ch);
            if (dec >= 0)
                return dec;

            // Superscripts and subscripts
            switch (ch)
            {
                case '\u00B2': return 2; // ²
                case '\u00B3': return 3; // ³
                case '\u00B9': return 1; // ¹
                case '\u2070': return 0; // ⁰
                case '\u2074': return 4; // ⁴
                case '\u2075': return 5; // ⁵
                case '\u2076': return 6; // ⁶
                case '\u2077': return 7; // ⁷
                case '\u2078': return 8; // ⁸
                case '\u2079': return 9; // ⁹
                case '\u2080': return 0; // ₀
                case '\u2081': return 1; // ₁
                case '\u2082': return 2; // ₂
                case '\u2083': return 3; // ₃
                case '\u2084': return 4; // ₄
                case '\u2085': return 5; // ₅
                case '\u2086': return 6; // ₆
                case '\u2087': return 7; // ₇
                case '\u2088': return 8; // ₈
                case '\u2089': return 9; // ₉
                case '\u24EA': return 0; // ⓪
                case '\u24FF': return 0; // ⓿
            }

            // Ethiopic digits 1..9
            if (ch is >= '\u1369' and <= '\u1371')
                return ch - '\u1369' + 1;

            // Circled digits 1..9 (①..⑨)
            if (ch is >= '\u2460' and <= '\u2468')
                return ch - '\u2460' + 1;

            // Parenthesized digits 1..9 (⑴..⑼)
            if (ch is >= '\u2474' and <= '\u247C')
                return ch - '\u2474' + 1;

            // Digit full stop 1..9 (⒈..⒐)
            if (ch is >= '\u2488' and <= '\u2490')
                return ch - '\u2488' + 1;

            // Double circled digits 1..9 (⓵..⓽)
            if (ch is >= '\u24F5' and <= '\u24FD')
                return ch - '\u24F5' + 1;

            // Dingbat negative circled 1..9 (❶..❾)
            if (ch is >= '\u2776' and <= '\u277E')
                return ch - '\u2776' + 1;

            // Dingbat sans-serif circled 1..9 (➀..➈)
            if (ch is >= '\u2780' and <= '\u2788')
                return ch - '\u2780' + 1;

            // Dingbat negative sans-serif circled 1..9 (➊..➒)
            if (ch is >= '\u278A' and <= '\u2792')
                return ch - '\u278A' + 1;

            return -1;
        }

        internal static double GetNumericValue(char ch)
        {
            int digit = GetDigitValue(ch);
            if (digit >= 0)
                return digit;

            // Vulgar fractions
            switch (ch)
            {
                case '\u00BC': return 0.25;          // ¼
                case '\u00BD': return 0.5;           // ½
                case '\u00BE': return 0.75;          // ¾
                case '\u2150': return 1.0 / 7.0;     // ⅐
                case '\u2151': return 1.0 / 9.0;     // ⅑
                case '\u2152': return 0.1;           // ⅒
                case '\u2153': return 1.0 / 3.0;     // ⅓
                case '\u2154': return 2.0 / 3.0;     // ⅔
                case '\u2155': return 0.2;           // ⅕
                case '\u2156': return 0.4;           // ⅖
                case '\u2157': return 0.6;           // ⅗
                case '\u2158': return 0.8;           // ⅘
                case '\u2159': return 1.0 / 6.0;     // ⅙
                case '\u215A': return 5.0 / 6.0;     // ⅚
                case '\u215B': return 0.125;         // ⅛
                case '\u215C': return 0.375;         // ⅜
                case '\u215D': return 0.625;         // ⅝
                case '\u215E': return 0.875;         // ⅞
                case '\u2189': return 0.0;           // ↉
            }

            // Tibetan half digits 0F2A..0F33 (0.5, 1.5, ..., 8.5, -0.5)
            if (ch is >= '\u0F2A' and <= '\u0F32')
                return (ch - '\u0F2A') + 0.5;
            if (ch == '\u0F33')
                return -0.5;

            // Tamil numbers
            switch (ch)
            {
                case '\u0BF0': return 10.0;
                case '\u0BF1': return 100.0;
                case '\u0BF2': return 1000.0;
            }

            // Ethiopic tens and powers
            if (ch is >= '\u1372' and <= '\u137A')
                return (ch - '\u1372' + 1) * 10.0;
            if (ch == '\u137B') return 100.0;
            if (ch == '\u137C') return 10000.0;

            // Circled 10..20 (⑩..⑳)
            if (ch is >= '\u2469' and <= '\u2473')
                return (ch - '\u2469') + 10.0;

            // Parenthesized 10..20 (⑽..⒇)
            if (ch is >= '\u247D' and <= '\u2487')
                return (ch - '\u247D') + 10.0;

            // Full stop 10..20 (⒑..⒛)
            if (ch is >= '\u2491' and <= '\u249B')
                return (ch - '\u2491') + 10.0;

            // Double circled 10 (⓾) and negative circled 10 (❿, ➓)
            if (ch is '\u24FE' or '\u277F' or '\u2793')
                return 10.0;
            if (ch == '\u24EB') return 11.0;
            if (ch is >= '\u24EB' and <= '\u24F4')
                return (ch - '\u24EB') + 11.0;

            // Circled 21..35 (㉑..㉟)
            if (ch is >= '\u3251' and <= '\u325F')
                return (ch - '\u3251') + 21.0;

            // Circled 36..50 (㊱..㊿)
            if (ch is >= '\u32B1' and <= '\u32BF')
                return (ch - '\u32B1') + 36.0;

            // Roman numerals
            if (ch is >= '\u2160' and <= '\u216B')
                return (ch - '\u2160') + 1.0;
            if (ch is >= '\u2170' and <= '\u217B')
                return (ch - '\u2170') + 1.0;
            switch (ch)
            {
                case '\u216C':
                case '\u217C': return 50.0;
                case '\u216D':
                case '\u217D': return 100.0;
                case '\u216E':
                case '\u217E': return 500.0;
                case '\u216F':
                case '\u217F': return 1000.0;
                case '\u2180': return 1000.0;
                case '\u2181': return 5000.0;
                case '\u2182': return 10000.0;
                case '\u2185': return 6.0;
                case '\u2186': return 50.0;
                case '\u2187': return 50000.0;
                case '\u2188': return 100000.0;
            }

            // Common CJK numeric characters
            switch (ch)
            {
                case '\u3007': return 0.0;    // 〇
                case '\u4E00': return 1.0;    // 一
                case '\u4E8C': return 2.0;    // 二
                case '\u4E09': return 3.0;    // 三
                case '\u56DB': return 4.0;    // 四
                case '\u4E94': return 5.0;    // 五
                case '\u516D': return 6.0;    // 六
                case '\u4E03': return 7.0;    // 七
                case '\u516B': return 8.0;    // 八
                case '\u4E5D': return 9.0;    // 九
                case '\u5341': return 10.0;   // 十
                case '\u767E': return 100.0;  // 百
                case '\u5343': return 1000.0; // 千
                case '\u4E07':
                case '\u842C': return 10000.0; // 万/萬
                case '\u4EBF':
                case '\u5104': return 100000000.0; // 亿/億
            }

            // Suzhou numerals 〡..〩 (1..9), 〸/〹/〺 (10/20/30)
            if (ch is >= '\u3021' and <= '\u3029')
                return (ch - '\u3021') + 1.0;
            switch (ch)
            {
                case '\u3038': return 10.0;
                case '\u3039': return 20.0;
                case '\u303A': return 30.0;
            }

            // Malayalam numeric values
            switch (ch)
            {
                case '\u0D70': return 10.0;
                case '\u0D71': return 100.0;
                case '\u0D72': return 1000.0;
                case '\u0D73': return 0.25;
                case '\u0D74': return 0.5;
                case '\u0D75': return 0.75;
            }

            return -1.0;
        }
    }
}
