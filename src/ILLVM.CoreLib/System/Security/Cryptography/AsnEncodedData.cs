using System.Collections;
using System.Collections.Generic;

namespace System.Security.Cryptography
{
    public class AsnEncodedData
    {
        private Oid _oid;
        private byte[] _rawData;

        protected AsnEncodedData()
        {
            _rawData = Array.Empty<byte>();
        }

        public AsnEncodedData(byte[] rawData)
        {
            _rawData = rawData != null ? (byte[])rawData.Clone() : throw new ArgumentNullException("rawData");
        }

        public AsnEncodedData(ReadOnlySpan<byte> rawData)
        {
            _rawData = rawData.ToArray();
        }

        public AsnEncodedData(AsnEncodedData asnEncodedData)
        {
            if (asnEncodedData == null) throw new ArgumentNullException("asnEncodedData");
            _oid = asnEncodedData._oid != null ? new Oid(asnEncodedData._oid) : null;
            _rawData = asnEncodedData._rawData != null ? (byte[])asnEncodedData._rawData.Clone() : Array.Empty<byte>();
        }

        public AsnEncodedData(Oid oid, byte[] rawData)
        {
            _oid = oid != null ? new Oid(oid) : null;
            _rawData = rawData != null ? (byte[])rawData.Clone() : throw new ArgumentNullException("rawData");
        }

        public AsnEncodedData(Oid oid, ReadOnlySpan<byte> rawData)
        {
            _oid = oid != null ? new Oid(oid) : null;
            _rawData = rawData.ToArray();
        }

        public AsnEncodedData(string oid, byte[] rawData)
            : this(new Oid(oid), rawData) { }

        public AsnEncodedData(string oid, ReadOnlySpan<byte> rawData)
            : this(new Oid(oid), rawData) { }

        public Oid Oid
        {
            get => _oid;
            set => _oid = value != null ? new Oid(value) : null;
        }

        public byte[] RawData
        {
            get => _rawData;
            set => _rawData = value ?? throw new ArgumentNullException("value");
        }

        public virtual void CopyFrom(AsnEncodedData asnEncodedData)
        {
            if (asnEncodedData == null) throw new ArgumentNullException("asnEncodedData");
            _oid = asnEncodedData._oid != null ? new Oid(asnEncodedData._oid) : null;
            _rawData = asnEncodedData._rawData != null ? (byte[])asnEncodedData._rawData.Clone() : Array.Empty<byte>();
        }

        public virtual string Format(bool multiLine)
        {
            if (_rawData == null || _rawData.Length == 0) return string.Empty;
            var sb = new System.Text.StringBuilder(_rawData.Length * 2);
            const string hex = "0123456789ABCDEF";
            for (int i = 0; i < _rawData.Length; i++)
            {
                if (i > 0 && multiLine && (i % 16) == 0) sb.Append("\r\n");
                else if (i > 0) sb.Append(' ');
                byte b = _rawData[i];
                sb.Append(hex[b >> 4]);
                sb.Append(hex[b & 0x0F]);
            }
            return sb.ToString();
        }
    }

    public sealed class AsnEncodedDataCollection : ICollection, IEnumerable
    {
        private readonly List<AsnEncodedData> _list = new List<AsnEncodedData>();

        public AsnEncodedDataCollection() { }

        public AsnEncodedDataCollection(AsnEncodedData asnEncodedData)
        {
            if (asnEncodedData == null) throw new ArgumentNullException("asnEncodedData");
            _list.Add(asnEncodedData);
        }

        public int Count => _list.Count;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public AsnEncodedData this[int index] => _list[index];

        public int Add(AsnEncodedData asnEncodedData)
        {
            if (asnEncodedData == null) throw new ArgumentNullException("asnEncodedData");
            _list.Add(asnEncodedData);
            return _list.Count - 1;
        }

        public void Remove(AsnEncodedData asnEncodedData)
        {
            if (asnEncodedData == null) throw new ArgumentNullException("asnEncodedData");
            _list.Remove(asnEncodedData);
        }

        public void CopyTo(AsnEncodedData[] array, int index) => _list.CopyTo(array, index);

        void ICollection.CopyTo(Array array, int index)
        {
            if (array == null) throw new ArgumentNullException("array");
            if (array.Rank != 1) throw new ArgumentException("Multidimensional array is not supported.", "array");
            if (index < 0 || index + _list.Count > array.Length) throw new ArgumentOutOfRangeException("index");
            if (array is AsnEncodedData[] typed) { CopyTo(typed, index); return; }
            if (array is object[] objArr)
            {
                for (int i = 0; i < _list.Count; i++) objArr[index + i] = _list[i];
                return;
            }
            throw new ArgumentException("Invalid array type.", "array");
        }

        public AsnEncodedDataEnumerator GetEnumerator() => new AsnEncodedDataEnumerator(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public sealed class AsnEncodedDataEnumerator : IEnumerator
    {
        private readonly AsnEncodedDataCollection _collection;
        private int _current = -1;

        internal AsnEncodedDataEnumerator(AsnEncodedDataCollection collection)
        {
            _collection = collection;
        }

        public AsnEncodedData Current => _collection[_current];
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
