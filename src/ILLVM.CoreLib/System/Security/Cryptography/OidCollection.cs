using System.Collections;
using System.Collections.Generic;

namespace System.Security.Cryptography
{
    public sealed class OidCollection : ICollection, IEnumerable
    {
        private readonly List<Oid> _list = new List<Oid>();

        public OidCollection() { }

        public int Count => _list.Count;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        public Oid this[int index] => _list[index];

        public Oid this[string oid]
        {
            get
            {
                for (int i = 0; i < _list.Count; i++)
                {
                    Oid item = _list[i];
                    if (string.Equals(item.Value, oid, StringComparison.Ordinal) ||
                        string.Equals(item.FriendlyName, oid, StringComparison.OrdinalIgnoreCase))
                        return item;
                }
                return null;
            }
        }

        public int Add(Oid oid)
        {
            if (oid == null) throw new ArgumentNullException("oid");
            _list.Add(oid);
            return _list.Count - 1;
        }

        public void CopyTo(Oid[] array, int index) => _list.CopyTo(array, index);

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Multidimensional array is not supported.", "array");
            if (index < 0 || index + _list.Count > array.Length) throw new ArgumentOutOfRangeException("index");
            if (array is Oid[] oidArr) { CopyTo(oidArr, index); return; }
            if (array is object[] objArr)
            {
                for (int i = 0; i < _list.Count; i++) objArr[index + i] = _list[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public OidEnumerator GetEnumerator() => new OidEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class OidEnumerator : IEnumerator
    {
        private readonly OidCollection _collection;
        private int _current = -1;

        internal OidEnumerator(OidCollection collection)
        {
            _collection = collection;
        }

        public Oid Current => _collection[_current];
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (_current >= _collection.Count - 1) return false;
            _current++;
            return true;
        }

        public void Reset() => _current = -1;
    }
}
