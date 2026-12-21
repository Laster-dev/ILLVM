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
    public struct DefaultInterpolatedStringHandler
    {
        private StringBuilder _builder;

        public DefaultInterpolatedStringHandler(int literalLength, int formattedCount)
        {
            _builder = new StringBuilder(literalLength + formattedCount * 8);
        }

        public void AppendLiteral(string value) => _builder.Append(value);
        public void AppendFormatted(string value) => _builder.Append(value);
        public void AppendFormatted(int value) => _builder.Append(value);
        public void AppendFormatted(long value) => _builder.Append(value);
        public void AppendFormatted(double value) => _builder.Append(value);
        public void AppendFormatted(float value) => _builder.Append((double)value);
        public void AppendFormatted(bool value) => _builder.Append(value);
        public void AppendFormatted(byte value) => _builder.Append((int)value);
        public void AppendFormatted(char value) => _builder.Append(value.ToString());

        public string ToStringAndClear()
        {
            string res = _builder.ToString();
            _builder.Clear();
            return res;
        }
    }
}
