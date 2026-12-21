namespace System
{
    /// <summary>表示包含两个元素的值类型元组。</summary>
    public struct ValueTuple<T1, T2>
    {
        /// <summary>元组的第一个元素。</summary>
        public T1 Item1;

        /// <summary>元组的第二个元素。</summary>
        public T2 Item2;

        /// <summary>初始化 ValueTuple 的新实例。</summary>
        public ValueTuple(T1 item1, T2 item2)
        {
            Item1 = item1;
            Item2 = item2;
        }
    }

    /// <summary>表示包含三个元素的值类型元组。</summary>
    public struct ValueTuple<T1, T2, T3>
    {
        public T1 Item1;
        public T2 Item2;
        public T3 Item3;

        public ValueTuple(T1 item1, T2 item2, T3 item3)
        {
            Item1 = item1;
            Item2 = item2;
            Item3 = item3;
        }
    }
}

namespace System.Runtime.CompilerServices
{
    /// <summary>指示成员签名中值元组的具名元素名称（由 C# 编译器自动生成）。</summary>
    [AttributeUsage(AttributeTargets.All)]
    public sealed class TupleElementNamesAttribute : Attribute
    {
        private readonly string[] _transformNames;

        public TupleElementNamesAttribute(string[] transformNames)
        {
            _transformNames = transformNames;
        }

        public string[] TransformNames => _transformNames;
    }
}
