// StringDictionary.cs
#nullable enable

using System.Collections.Generic;

namespace System.Collections.Specialized
{
    /// <summary>
    /// Standard case-insensitive string-to-string dictionary.
    /// </summary>
    public class StringDictionary : IEnumerable
    {
        private readonly IDictionary<string, string> _contents;

        public StringDictionary()
        {
            _contents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        internal StringDictionary(IDictionary<string, string> backing)
        {
            _contents = backing;
        }

        public virtual int Count => _contents.Count;

        public virtual bool IsSynchronized => false;

        public virtual object SyncRoot => this;

        public virtual string? this[string key]
        {
            get
            {
                if (key == null) throw new ArgumentNullException(nameof(key));
                return _contents.TryGetValue(key, out string? value) ? value : null;
            }
            set
            {
                if (key == null) throw new ArgumentNullException(nameof(key));
                if (value == null)
                {
                    _contents.Remove(key);
                }
                else
                {
                    _contents[key] = value;
                }
            }
        }

        public virtual ICollection Keys => CopyToArray(_contents.Keys);

        public virtual ICollection Values => CopyToArray(_contents.Values);

        private static string[] CopyToArray(ICollection<string> source)
        {
            var result = new string[source.Count];
            int index = 0;
            foreach (string item in source) result[index++] = item;
            return result;
        }

        public virtual void Add(string key, string? value)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (value == null) throw new ArgumentNullException(nameof(value));
            if (_contents.ContainsKey(key))
                throw new ArgumentException("Item has already been added.", nameof(key));
            _contents.Add(key, value);
        }

        public virtual void Clear() => _contents.Clear();

        public virtual bool ContainsKey(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return _contents.ContainsKey(key);
        }

        public virtual bool ContainsValue(string? value)
        {
            foreach (KeyValuePair<string, string> entry in _contents)
            {
                if (string.Equals(entry.Value, value, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public virtual void Remove(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            _contents.Remove(key);
        }

        public virtual IEnumerator GetEnumerator() => new Enumerator(_contents);

        private sealed class Enumerator : IEnumerator
        {
            private readonly List<KeyValuePair<string, string>> _entries;
            private int _index = -1;

            public Enumerator(IDictionary<string, string> contents)
            {
                _entries = new List<KeyValuePair<string, string>>(contents);
            }

            public DictionaryEntry Current
                => new DictionaryEntry(_entries[_index].Key, _entries[_index].Value);

            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                _index++;
                return _index < _entries.Count;
            }

            public void Reset() => _index = -1;
        }
    }
}
