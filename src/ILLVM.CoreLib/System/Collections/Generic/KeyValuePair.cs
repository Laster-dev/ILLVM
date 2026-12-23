using System.Runtime.CompilerServices;

namespace System.Collections.Generic
{
    public readonly struct KeyValuePair<TKey, TValue> : IEquatable<KeyValuePair<TKey, TValue>>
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

        public bool Equals(KeyValuePair<TKey, TValue> other)
            => CompilerIntrinsics.GenericEquals(Key, other.Key) && CompilerIntrinsics.GenericEquals(Value, other.Value);

        public override bool Equals(object obj)
            => obj is KeyValuePair<TKey, TValue> other && Equals(other);

        public override int GetHashCode()
            => HashCode.Combine(Key, Value);

        public override string ToString() => $"[{Key}, {Value}]";
    }
}
