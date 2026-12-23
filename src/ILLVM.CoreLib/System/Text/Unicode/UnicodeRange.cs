namespace System.Text.Unicode
{
    /// <summary>表示连续 Unicode 码位范围（对齐 System.Text.Unicode.UnicodeRange）。</summary>
    public sealed class UnicodeRange
    {
        public int FirstCodePoint { get; }
        public int Length { get; }

        public UnicodeRange(int firstCodePoint, int length)
        {
            if (firstCodePoint < 0 || firstCodePoint > 0x10FFFF)
                throw new ArgumentOutOfRangeException(nameof(firstCodePoint));
            if (length < 0 || (long)firstCodePoint + length > 0x110000)
                throw new ArgumentOutOfRangeException(nameof(length));
            FirstCodePoint = firstCodePoint;
            Length = length;
        }

        public static UnicodeRange Create(char firstCharacter, char lastCharacter)
        {
            if (lastCharacter < firstCharacter)
                throw new ArgumentOutOfRangeException(nameof(lastCharacter));
            return new UnicodeRange(firstCharacter, lastCharacter - firstCharacter + 1);
        }
    }

    public static class UnicodeRanges
    {
        public static UnicodeRange None { get; } = new UnicodeRange(0, 0);
        public static UnicodeRange All { get; } = new UnicodeRange(0, 0x110000);
        public static UnicodeRange BasicLatin { get; } = new UnicodeRange(0x0000, 0x0080);
    }
}
