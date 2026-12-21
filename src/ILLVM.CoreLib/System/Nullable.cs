namespace System
{
    /// <summary>
    /// 标准 .NET 可空值类型（对应 C# T? 语法，栈分配，零堆开销）。
    /// </summary>
    public struct Nullable<T> where T : struct
    {
        private bool _hasValue;
        private T _value;

        public Nullable(T value)
        {
            _value = value;
            _hasValue = true;
        }

        /// <summary>指示当前实例是否包含有效值。</summary>
        public bool HasValue => _hasValue;

        /// <summary>获取包含的值；若 HasValue 为 false 则抛出 InvalidOperationException。</summary>
        public T Value
        {
            get
            {
                if (!_hasValue)
                    throw new InvalidOperationException("Nullable object must have a value.");
                return _value;
            }
        }

        /// <summary>若存在值则返回该值，否则返回 default(T)。</summary>
        public T GetValueOrDefault() => _hasValue ? _value : default(T);

        /// <summary>若存在值则返回该值，否则返回指定的默认值。</summary>
        public T GetValueOrDefault(T defaultValue) => _hasValue ? _value : defaultValue;

        public static implicit operator Nullable<T>(T value) => new Nullable<T>(value);

        public static explicit operator T(Nullable<T> value) => value.Value;

        public override bool Equals(object other)
        {
            if (!_hasValue) return other == null;
            if (other == null) return false;
            return other is T t && Collections.Generic.EqualityComparer<T>.Default.Equals(_value, t);
        }

        public override int GetHashCode() => _hasValue ? Collections.Generic.EqualityComparer<T>.Default.GetHashCode(_value) : 0;

        public override string ToString() => _hasValue ? _value.ToString() : string.Empty;
    }
}
