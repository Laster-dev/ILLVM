// TagList.cs
#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Diagnostics
{
    /// <summary>
    /// A list of string/object key/value tags (aligned with .NET 11 System.Diagnostics.TagList).
    /// </summary>
    public struct TagList : IList<KeyValuePair<string, object>>, IReadOnlyList<KeyValuePair<string, object>>
    {
        private KeyValuePair<string, object>[]? _tags;
        private int _count;

        public TagList(ReadOnlySpan<KeyValuePair<string, object>> tagList)
        {
            if (tagList.Length == 0)
            {
                _tags = null;
                _count = 0;
            }
            else
            {
                _tags = tagList.ToArray();
                _count = _tags.Length;
            }
        }

        public int Count => _count;

        public bool IsReadOnly => false;

        public KeyValuePair<string, object> this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
                return _tags![index];
            }
            set
            {
                if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
                _tags![index] = value;
            }
        }

        public void Add(string key, object value)
        {
            Add(new KeyValuePair<string, object>(key, value));
        }

        public void Add(KeyValuePair<string, object> tag)
        {
            EnsureCapacity(_count + 1);
            _tags![_count] = tag;
            _count++;
        }

        public void CopyTo(Span<KeyValuePair<string, object>> tags)
        {
            if (tags.Length < _count) throw new ArgumentException("Destination span is too short.", "tags");
            if (_count > 0)
                new ReadOnlySpan<KeyValuePair<string, object>>(_tags!, 0, _count).CopyTo(tags);
        }

        public void CopyTo(KeyValuePair<string, object>[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (arrayIndex < 0) throw new ArgumentOutOfRangeException("arrayIndex");
            if (array.Length - arrayIndex < _count) throw new ArgumentException("Destination array is too short.", "array");
            for (int i = 0; i < _count; i++) array[arrayIndex + i] = _tags![i];
        }

        public void Insert(int index, KeyValuePair<string, object> item)
        {
            if ((uint)index > (uint)_count) throw new ArgumentOutOfRangeException("index");
            EnsureCapacity(_count + 1);
            for (int i = _count; i > index; i--) _tags![i] = _tags![i - 1];
            _tags![index] = item;
            _count++;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)_count) throw new ArgumentOutOfRangeException("index");
            for (int i = index; i < _count - 1; i++) _tags![i] = _tags![i + 1];
            _count--;
            _tags![_count] = default;
        }

        public void Clear()
        {
            if (_tags != null)
            {
                for (int i = 0; i < _count; i++) _tags[i] = default;
            }
            _count = 0;
        }

        public bool Contains(KeyValuePair<string, object> item) => IndexOf(item) >= 0;

        public bool Remove(KeyValuePair<string, object> item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            RemoveAt(index);
            return true;
        }

        public int IndexOf(KeyValuePair<string, object> item)
        {
            for (int i = 0; i < _count; i++)
            {
                KeyValuePair<string, object> current = _tags![i];
                if (CompilerIntrinsics.GenericEquals(current.Key, item.Key) &&
                    CompilerIntrinsics.GenericEquals(current.Value, item.Value))
                {
                    return i;
                }
            }
            return -1;
        }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
        {
            return new TagListEnumerator(_tags, _count);
        }

        private void EnsureCapacity(int required)
        {
            if (_tags == null)
            {
                _tags = new KeyValuePair<string, object>[required < 4 ? 4 : required];
                return;
            }
            if (_tags.Length >= required) return;
            int newSize = _tags.Length * 2;
            while (newSize < required) newSize *= 2;
            KeyValuePair<string, object>[] next = new KeyValuePair<string, object>[newSize];
            for (int i = 0; i < _count; i++) next[i] = _tags[i];
            _tags = next;
        }

        internal static KeyValuePair<string, object>[] ToArray(ref TagList tagList)
        {
            int count = tagList._count;
            if (count == 0) return Array.Empty<KeyValuePair<string, object>>();
            KeyValuePair<string, object>[] result = new KeyValuePair<string, object>[count];
            KeyValuePair<string, object>[]? source = tagList._tags;
            for (int i = 0; i < count; i++)
            {
                KeyValuePair<string, object> pair = source![i];
                result[i] = new KeyValuePair<string, object>(pair.Key, pair.Value);
            }
            return result;
        }

        private sealed class TagListEnumerator : IEnumerator<KeyValuePair<string, object>>
        {
            private readonly KeyValuePair<string, object>[]? _tags;
            private readonly int _count;
            private int _index;

            public TagListEnumerator(KeyValuePair<string, object>[]? tags, int count)
            {
                _tags = tags;
                _count = count;
                _index = -1;
            }

            public KeyValuePair<string, object> Current
            {
                get
                {
                    if (_index < 0 || _index >= _count) throw new InvalidOperationException();
                    return _tags![_index];
                }
            }

            object System.Collections.IEnumerator.Current => Current;

            public bool MoveNext()
            {
                int next = _index + 1;
                if (next < _count)
                {
                    _index = next;
                    return true;
                }
                _index = _count;
                return false;
            }

            public void Reset() => _index = -1;

            public void Dispose() { }
        }
    }
}
