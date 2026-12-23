using System;
using System.Text;

namespace System.Runtime.CompilerServices
{
    /// <summary>标记自定义插值字符串处理器特性（供 Roslyn 识别 $"" 零装箱插值）。</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    public sealed class InterpolatedStringHandlerAttribute : Attribute { }

    /// <summary>
    /// 标准 .NET 默认插值字符串处理器：
    /// 让 C# 的 $"Name={name}, Count={count}, Ok={flag}" 直接写入单个 StringBuilder，零装箱、零中间碎片字符串。
    /// </summary>
    [InterpolatedStringHandler]
    public partial struct DefaultInterpolatedStringHandler
    {
        private StringBuilder _builder;

        public DefaultInterpolatedStringHandler(int literalLength, int formattedCount)
        {
            _builder = new StringBuilder(literalLength + formattedCount * 8);
        }

        public DefaultInterpolatedStringHandler(int literalLength, int formattedCount, IFormatProvider provider)
            : this(literalLength, formattedCount) { }

        public DefaultInterpolatedStringHandler(int literalLength, int formattedCount, IFormatProvider provider, Span<char> initialBuffer)
            : this(literalLength, formattedCount) { }

        public void AppendLiteral(string value) => _builder.Append(value);
        public void AppendFormatted(string value) => _builder.Append(value);
        public void AppendFormatted(ReadOnlySpan<char> value) => _builder.Append(value);
        public void AppendFormatted(int value) => _builder.Append(value);
        public void AppendFormatted(int value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(uint value) => _builder.Append(value);
        public void AppendFormatted(uint value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(long value) => _builder.Append(value);
        public void AppendFormatted(long value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(ulong value) => _builder.Append(value);
        public void AppendFormatted(ulong value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(short value) => _builder.Append((int)value);
        public void AppendFormatted(ushort value) => _builder.Append((uint)value);
        public void AppendFormatted(sbyte value) => _builder.Append((int)value);
        public void AppendFormatted(byte value) => _builder.Append((int)value);
        public void AppendFormatted(byte value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(double value) => _builder.Append(value);
        public void AppendFormatted(double value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(float value) => _builder.Append((double)value);
        public void AppendFormatted(float value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(decimal value) => _builder.Append(value.ToString());
        public void AppendFormatted(bool value) => _builder.Append(value);
        public void AppendFormatted(char value) => _builder.Append(value);
        public void AppendFormatted(DateTime value) => _builder.Append(value.ToString());
        public void AppendFormatted(DateTime value, string format) => _builder.Append(value.ToString(format));
        public void AppendFormatted(TimeSpan value) => _builder.Append(value.ToString());
        public void AppendFormatted(Guid value) => _builder.Append(value.ToString());
        public void AppendFormatted(IntPtr value) => _builder.Append(value.ToString());

        public void AppendFormatted<T>(T value)
        {
            if (value != null) _builder.Append(value.ToString());
        }

        public void AppendFormatted<T>(T value, string format)
        {
            if (value != null) _builder.Append(value.ToString());
        }

        public void AppendFormatted<T>(T value, int alignment, string format = null)
            => AppendFormatted(value, format);

        public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string format = null)
            => _builder.Append(value);

        public string ToStringAndClear()
        {
            string res = _builder.ToString();
            _builder.Clear();
            return res;
        }
    }
}
