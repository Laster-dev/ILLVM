namespace System.Text
{
    /// <summary>将一组字符转换为一个字节序列。</summary>
    public abstract partial class Encoder
    {
        public abstract int GetByteCount(char[] chars, int index, int count, bool flush);
        public abstract int GetBytes(char[] chars, int charIndex, int charCount, byte[] bytes, int byteIndex, bool flush);
        public virtual void Reset() { }
    }

    /// <summary>将编码字节序列转换为一组字符。</summary>
    public abstract partial class Decoder
    {
        public abstract int GetCharCount(byte[] bytes, int index, int count);
        public abstract int GetChars(byte[] bytes, int byteIndex, int byteCount, char[] chars, int charIndex);
        public virtual void Reset() { }
    }

    /// <summary>为编码器回退策略提供基类。</summary>
    public abstract partial class EncoderFallback
    {
        public static EncoderFallback ReplacementFallback => new DefaultEncoderFallback();
        public static EncoderFallback ExceptionFallback => new DefaultEncoderFallback();
        public abstract int MaxCharCount { get; }

        private sealed class DefaultEncoderFallback : EncoderFallback
        {
            public override int MaxCharCount => 1;
            public override EncoderFallbackBuffer CreateFallbackBuffer() => new EncoderReplacementFallback().CreateFallbackBuffer();
        }
    }

    /// <summary>为解码器回退策略提供基类。</summary>
    public abstract partial class DecoderFallback
    {
        public static DecoderFallback ReplacementFallback => new DefaultDecoderFallback();
        public static DecoderFallback ExceptionFallback => new DefaultDecoderFallback();
        public abstract int MaxCharCount { get; }

        private sealed class DefaultDecoderFallback : DecoderFallback
        {
            public override int MaxCharCount => 1;
            public override DecoderFallbackBuffer CreateFallbackBuffer() => new DecoderReplacementFallback().CreateFallbackBuffer();
        }
    }

    /// <summary>提供有关编码的基本信息。</summary>
    public sealed partial class EncodingInfo
    {
        private readonly int _codePage;
        private readonly string _name;
        private readonly string _displayName;

        internal EncodingInfo(int codePage, string name, string displayName)
        {
            _codePage = codePage;
            _name = name;
            _displayName = displayName;
        }

        public int CodePage => _codePage;
        public string Name => _name;
        public string DisplayName => _displayName;
        public Encoding GetEncoding() => Encoding.GetEncoding(_codePage);
    }

    /// <summary>为注册额外代码页编码的提供程序定义基类。</summary>
    public abstract partial class EncodingProvider
    {
        public abstract Encoding GetEncoding(int codepage);
        public abstract Encoding GetEncoding(string name);
    }
}
