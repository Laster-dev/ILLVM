#nullable enable

using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;

namespace System.Runtime.Serialization
{
    public class SerializationException : SystemException
    {
        public SerializationException() : base("Serialization error.") { }
        public SerializationException(string? message) : base(message) { }
        public SerializationException(string? message, Exception? innerException) : base(message, innerException) { }
    }

    public interface IFormatterConverter
    {
        object Convert(object value, Type type);
        object Convert(object value, TypeCode typeCode);
        bool ToBoolean(object value);
        byte ToByte(object value);
        char ToChar(object value);
        DateTime ToDateTime(object value);
        decimal ToDecimal(object value);
        double ToDouble(object value);
        short ToInt16(object value);
        int ToInt32(object value);
        long ToInt64(object value);
        sbyte ToSByte(object value);
        float ToSingle(object value);
        string? ToString(object value);
        ushort ToUInt16(object value);
        uint ToUInt32(object value);
        ulong ToUInt64(object value);
    }

    public readonly struct SerializationEntry
    {
        public SerializationEntry(string name, object? value, Type objectType)
        {
            Name = name;
            Value = value;
            ObjectType = objectType;
        }

        public string Name { get; }
        public object? Value { get; }
        public Type ObjectType { get; }
    }

    public sealed class SerializationInfoEnumerator : IEnumerator
    {
        private readonly string[] _names;
        private readonly object?[] _values;
        private readonly Type[] _types;
        private readonly int _numItems;
        private int _currItem = -1;

        internal SerializationInfoEnumerator(string[] names, object?[] values, Type[] types, int numItems)
        {
            _names = names;
            _values = values;
            _types = types;
            _numItems = numItems;
        }

        public bool MoveNext()
        {
            if (_currItem + 1 < _numItems)
            {
                _currItem++;
                return true;
            }
            return false;
        }

        public void Reset() => _currItem = -1;

        public SerializationEntry Current
        {
            get
            {
                if (_currItem < 0 || _currItem >= _numItems)
                    throw new InvalidOperationException();
                return new SerializationEntry(_names[_currItem], _values[_currItem], _types[_currItem]);
            }
        }

        object IEnumerator.Current => Current;

        public string Name => Current.Name;
        public object? Value => Current.Value;
        public Type ObjectType => Current.ObjectType;
    }

    public sealed partial class SerializationInfo
    {
        private string[] _names = new string[4];
        private object?[] _values = new object?[4];
        private Type[] _types = new Type[4];
        private readonly Dictionary<string, int> _nameToIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private int _memberCount;
        private Type _objectType = typeof(object);
        private string _fullTypeName = string.Empty;
        private string _assemblyName = string.Empty;
        private bool _isFullTypeNameSetExplicit;
        private bool _isAssemblyNameSetExplicit;

        public SerializationInfo(Type type, IFormatterConverter converter)
        {
            _objectType = type;
            _fullTypeName = type?.FullName ?? type?.ToString() ?? string.Empty;
            _assemblyName = string.Empty;
        }

        public SerializationInfo(Type type, IFormatterConverter converter, bool requireSameTokenInPartialTrust)
            : this(type, converter)
        {
        }

        private void AddMember(string name, object? value, Type type)
        {
            if (_nameToIndex.ContainsKey(name))
                throw new SerializationException("Cannot add the same member twice.");

            if (_memberCount == _names.Length)
            {
                int newLen = _names.Length * 2;
                Array.Resize(ref _names, newLen);
                Array.Resize(ref _values, newLen);
                Array.Resize(ref _types, newLen);
            }

            _nameToIndex[name] = _memberCount;
            _names[_memberCount] = name;
            _values[_memberCount] = value;
            _types[_memberCount] = type;
            _memberCount++;
        }

        private bool TryGetMember(string name, out object? value, out Type? type)
        {
            if (_nameToIndex.TryGetValue(name, out int idx))
            {
                value = _values[idx];
                type = _types[idx];
                return true;
            }
            value = null;
            type = null;
            return false;
        }
        public string AssemblyName
        {
            get => _assemblyName;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _assemblyName = value;
                _isAssemblyNameSetExplicit = true;
            }
        }

        public string FullTypeName
        {
            get => _fullTypeName;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                _fullTypeName = value;
                _isFullTypeNameSetExplicit = true;
            }
        }

        public bool IsAssemblyNameSetExplicit => _isAssemblyNameSetExplicit;

        public bool IsFullTypeNameSetExplicit => _isFullTypeNameSetExplicit;

        public int MemberCount => _memberCount;

        public Type ObjectType => _objectType;

        public void SetType(Type type)
        {
            if (_objectType != type)
            {
                _objectType = type;
                _fullTypeName = type?.FullName ?? type?.ToString() ?? string.Empty;
                _assemblyName = string.Empty;
                _isFullTypeNameSetExplicit = false;
                _isAssemblyNameSetExplicit = false;
            }
        }

        public void AddValue(string name, object? value)
        {
            ArgumentNullException.ThrowIfNull(name);
            Type type = value is null ? typeof(object) : value.GetType();
            AddValue(name, value, type);
        }

        public void AddValue(string name, object? value, Type type)
        {
            ArgumentNullException.ThrowIfNull(name);
            AddMember(name, value, type);
        }

        public void AddValue(string name, bool value) => AddValue(name, (object)value, typeof(bool));

        public void AddValue(string name, byte value) => AddValue(name, (object)value, typeof(byte));

        public void AddValue(string name, char value) => AddValue(name, (object)value, typeof(char));

        public void AddValue(string name, DateTime value) => AddValue(name, (object)value, typeof(DateTime));

        public void AddValue(string name, decimal value) => AddValue(name, (object)value, typeof(decimal));

        public void AddValue(string name, double value) => AddValue(name, (object)value, typeof(double));

        public void AddValue(string name, short value) => AddValue(name, (object)value, typeof(short));

        public void AddValue(string name, int value) => AddValue(name, (object)value, typeof(int));

        public void AddValue(string name, long value) => AddValue(name, (object)value, typeof(long));

        public void AddValue(string name, sbyte value) => AddValue(name, (object)value, typeof(sbyte));

        public void AddValue(string name, float value) => AddValue(name, (object)value, typeof(float));

        public void AddValue(string name, ushort value) => AddValue(name, (object)value, typeof(ushort));

        public void AddValue(string name, uint value) => AddValue(name, (object)value, typeof(uint));

        public void AddValue(string name, ulong value) => AddValue(name, (object)value, typeof(ulong));

        public bool GetBoolean(string name)
        {
            object? value = GetValue(name, typeof(bool));
            if (value is bool b)
                return b;
            throw new SerializationException();
        }

        public byte GetByte(string name)
        {
            object? value = GetValue(name, typeof(byte));
            if (value is byte b)
                return b;
            throw new SerializationException();
        }

        public char GetChar(string name)
        {
            object? value = GetValue(name, typeof(char));
            if (value is char c)
                return c;
            throw new SerializationException();
        }

        public DateTime GetDateTime(string name)
        {
            object? value = GetValue(name, typeof(DateTime));
            if (value is DateTime dt)
                return dt;
            throw new SerializationException();
        }

        public decimal GetDecimal(string name)
        {
            object? value = GetValue(name, typeof(decimal));
            if (value is decimal d)
                return d;
            throw new SerializationException();
        }

        public double GetDouble(string name)
        {
            object? value = GetValue(name, typeof(double));
            if (value is double d)
                return d;
            throw new SerializationException();
        }

        public short GetInt16(string name)
        {
            object? value = GetValue(name, typeof(short));
            if (value is short s)
                return s;
            throw new SerializationException();
        }

        public int GetInt32(string name)
        {
            object? value = GetValue(name, typeof(int));
            if (value is int i)
                return i;
            throw new SerializationException();
        }

        public long GetInt64(string name)
        {
            object? value = GetValue(name, typeof(long));
            if (value is long l)
                return l;
            throw new SerializationException();
        }

        public sbyte GetSByte(string name)
        {
            object? value = GetValue(name, typeof(sbyte));
            if (value is sbyte sb)
                return sb;
            throw new SerializationException();
        }

        public float GetSingle(string name)
        {
            object? value = GetValue(name, typeof(float));
            if (value is float f)
                return f;
            throw new SerializationException();
        }

        public string? GetString(string name)
        {
            object? value = GetValue(name, typeof(string));
            if (value is null)
                return null;
            if (value is string s)
                return s;
            throw new SerializationException();
        }

        public ushort GetUInt16(string name)
        {
            object? value = GetValue(name, typeof(ushort));
            if (value is ushort us)
                return us;
            throw new SerializationException();
        }

        public uint GetUInt32(string name)
        {
            object? value = GetValue(name, typeof(uint));
            if (value is uint ui)
                return ui;
            throw new SerializationException();
        }

        public ulong GetUInt64(string name)
        {
            object? value = GetValue(name, typeof(ulong));
            if (value is ulong ul)
                return ul;
            throw new SerializationException();
        }

        public object? GetValue(string name, Type type)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(type);

            if (!TryGetMember(name, out object? value, out Type? memberType) || memberType is null)
                throw new SerializationException();

            if (!type.IsAssignableFrom(memberType))
                throw new InvalidCastException();

            return value;
        }

        public SerializationInfoEnumerator GetEnumerator()
            => new SerializationInfoEnumerator(_names, _values, _types, _memberCount);
    }
}

namespace System.ComponentModel
{
    public sealed partial class EditorBrowsableAttribute
    {
        public override bool Equals(object? obj)
            => obj is EditorBrowsableAttribute other && other.State == State;

        public override int GetHashCode() => (int)State;
    }
}