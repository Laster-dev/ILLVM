namespace System
{
    /// <summary>定义由值类型或类实现的通用比较方法，旨在创建特定于类型的比较方法以进行排序。</summary>
    public interface IComparable<in T>
    {
        int CompareTo(T other);
    }

    /// <summary>定义由值类型或类实现的通用方法，旨在创建确定实例相等性的特定于类型的方法。</summary>
    public interface IEquatable<T>
    {
        bool Equals(T other);
    }

    /// <summary>表示将对象从一种类型转换为另一种类型的方法。</summary>
    public delegate TOutput Converter<in TInput, out TOutput>(TInput input);
}
