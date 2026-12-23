namespace System.Globalization
{
    public static partial class CharUnicodeInfo
    {
        public static UnicodeCategory GetUnicodeCategory(char ch)
        {
            if (char.IsUpper(ch)) return UnicodeCategory.UppercaseLetter;
            if (char.IsLower(ch)) return UnicodeCategory.LowercaseLetter;
            if (char.IsLetter(ch)) return UnicodeCategory.OtherLetter;
            if (char.IsDigit(ch)) return UnicodeCategory.DecimalDigitNumber;
            if (ch == ' ' || ch == '\u00A0') return UnicodeCategory.SpaceSeparator;
            if (ch == '\u2028') return UnicodeCategory.LineSeparator;
            if (ch == '\u2029') return UnicodeCategory.ParagraphSeparator;
            if (char.IsControl(ch)) return UnicodeCategory.Control;
            if (char.IsSurrogate(ch)) return UnicodeCategory.Surrogate;
            if (ch == '_') return UnicodeCategory.ConnectorPunctuation;
            if (ch == '-') return UnicodeCategory.DashPunctuation;
            if (ch == '(' || ch == '[' || ch == '{') return UnicodeCategory.OpenPunctuation;
            if (ch == ')' || ch == ']' || ch == '}') return UnicodeCategory.ClosePunctuation;
            if (char.IsPunctuation(ch)) return UnicodeCategory.OtherPunctuation;
            if (ch == '$' || ch == '€' || ch == '£' || ch == '¥') return UnicodeCategory.CurrencySymbol;
            if (ch == '+' || ch == '=' || ch == '<' || ch == '>') return UnicodeCategory.MathSymbol;
            if (char.IsSymbol(ch)) return UnicodeCategory.OtherSymbol;
            return UnicodeCategory.OtherNotAssigned;
        }

        public static UnicodeCategory GetUnicodeCategory(int codePoint)
            => codePoint <= 0xFFFF ? GetUnicodeCategory((char)codePoint) : UnicodeCategory.OtherLetter;
    }
}
