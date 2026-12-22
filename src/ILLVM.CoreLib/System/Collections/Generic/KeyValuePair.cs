namespace System.Collections.Generic
{
    /// <summary>表示不可变键值对（栈分配值类型，供 Dictionary foreach 使用）。</summary>
    public struct KeyValuePair<TKey, TValue>
    {
        public TKey Key { get; }
        public TValue Value { get; }

        public KeyValuePair(TKey key, TValue value)
        {
            Key = key;
            Value = value;
        }

        public void Deconstruct(out TKey key, out TValue value)
        {
            key = Key;
            value = Value;
        }

        public override string ToString() => $"[{Key}, {Value}]";
    }
}
