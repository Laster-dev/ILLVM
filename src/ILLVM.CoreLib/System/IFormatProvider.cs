namespace System
{
    /// <summary>提供一种机制，用于检索控制格式化的对象。</summary>
    public interface IFormatProvider
    {
        object GetFormat(Type formatType);
    }

    /// <summary>提供将对象的值格式化为字符串表示形式的功能。</summary>
    public interface IFormattable
    {
        string ToString(string format, IFormatProvider formatProvider);
    }

    /// <summary>提供将对象的值格式化到字符 Span 的零分配能力。</summary>
    public interface ISpanFormattable : IFormattable
    {
        bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider provider);
    }

    /// <summary>提供将对象的值格式化到 UTF-8 字节 Span 的零分配能力。</summary>
    public interface IUtf8SpanFormattable
    {
        bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider provider);
    }

    /// <summary>定义通用比较方法（非泛型基接口）。</summary>
    public interface IComparable
    {
        int CompareTo(object obj);
    }

    /// <summary>支持克隆，创建与当前实例相同的副本。</summary>
    public interface ICloneable
    {
        object Clone();
    }

    /// <summary>定义将字符串解析为值的静态抽象接口（C# 11 / .NET 7+）。</summary>
    public interface IParsable<TSelf> where TSelf : IParsable<TSelf>
    {
        static abstract TSelf Parse(string s, IFormatProvider provider);
        static abstract bool TryParse(string s, IFormatProvider provider, out TSelf result);
    }

    /// <summary>定义将字符 Span 解析为值的静态抽象接口（C# 11 / .NET 7+）。</summary>
    public interface ISpanParsable<TSelf> : IParsable<TSelf> where TSelf : ISpanParsable<TSelf>
    {
        static abstract TSelf Parse(ReadOnlySpan<char> s, IFormatProvider provider);
        static abstract bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out TSelf result);
    }

    /// <summary>定义将 UTF-8 字节 Span 解析为值的静态抽象接口（.NET 8+）。</summary>
    public interface IUtf8SpanParsable<TSelf> where TSelf : IUtf8SpanParsable<TSelf>
    {
        static abstract TSelf Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider);
        static abstract bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out TSelf result);
    }
}
