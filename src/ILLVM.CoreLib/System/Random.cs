namespace System
{
    /// <summary>纯 C# 实现的伪随机数生成器（SplitMix64，100% 对齐 .NET 11 System.Random）。</summary>
    public class Random
    {
        private static Random s_shared;
        public static Random Shared
        {
            get
            {
                if (s_shared == null) s_shared = new Random();
                return s_shared;
            }
        }

        private ulong _state;

        public Random()
        {
            _state = (ulong)System.Runtime.CompilerServices.RuntimeHelpers.QpcTicks()
                   ^ (ulong)System.Runtime.CompilerServices.RuntimeHelpers.UtcTicks();
            if (_state == 0) _state = 0x9E3779B97F4A7C15UL;
        }

        public Random(int Seed)
        {
            _state = (ulong)(uint)Seed + 0x9E3779B97F4A7C15UL;
        }

        internal ulong NextUInt64()
        {
            _state = _state + 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public virtual int Next() => (int)(NextUInt64() & 0x7FFFFFFFUL);

        public virtual int Next(int maxValue)
        {
            if (maxValue < 0) throw new ArgumentOutOfRangeException("maxValue");
            if (maxValue <= 1) return 0;
            return (int)(NextUInt64() % (ulong)maxValue);
        }

        public virtual int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue) throw new ArgumentOutOfRangeException("minValue");
            long range = (long)maxValue - (long)minValue;
            if (range <= 1) return minValue;
            return (int)((long)minValue + (long)(NextUInt64() % (ulong)range));
        }

        public virtual long NextInt64() => (long)(NextUInt64() & 0x7FFFFFFFFFFFFFFFUL);

        public virtual long NextInt64(long maxValue)
        {
            if (maxValue < 0) throw new ArgumentOutOfRangeException("maxValue");
            if (maxValue <= 1) return 0;
            return (long)(NextUInt64() % (ulong)maxValue);
        }

        public virtual long NextInt64(long minValue, long maxValue)
        {
            if (minValue > maxValue) throw new ArgumentOutOfRangeException("minValue");
            ulong range = unchecked((ulong)(maxValue - minValue));
            if (range <= 1UL) return minValue;
            return unchecked((long)((ulong)minValue + (NextUInt64() % range)));
        }

        public virtual float NextSingle() => (float)(NextUInt64() >> 40) * (1.0f / 16777216.0f);

        public virtual double NextDouble() => (double)(NextUInt64() >> 11) * (1.0 / 9007199254740992.0);

        public virtual void NextBytes(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            NextBytes((Span<byte>)buffer);
        }

        public virtual void NextBytes(Span<byte> buffer)
        {
            int i = 0;
            while (i + 8 <= buffer.Length)
            {
                ulong v = NextUInt64();
                for (int b = 0; b < 8; b++)
                {
                    buffer[i + b] = (byte)(v & 0xFFUL);
                    v >>= 8;
                }
                i += 8;
            }
            if (i < buffer.Length)
            {
                ulong v = NextUInt64();
                while (i < buffer.Length)
                {
                    buffer[i++] = (byte)(v & 0xFFUL);
                    v >>= 8;
                }
            }
        }

        public void GetItems<T>(ReadOnlySpan<T> choices, Span<T> destination)
        {
            if (choices.IsEmpty) throw new ArgumentException("choices cannot be empty.");
            for (int i = 0; i < destination.Length; i++)
                destination[i] = choices[Next(choices.Length)];
        }

        public T[] GetItems<T>(T[] choices, int length)
        {
            if (choices == null) throw new ArgumentNullException("choices");
            return GetItems((ReadOnlySpan<T>)choices, length);
        }

        public T[] GetItems<T>(ReadOnlySpan<T> choices, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            T[] result = new T[length];
            GetItems(choices, (Span<T>)result);
            return result;
        }

        public void Shuffle<T>(T[] values)
        {
            if (values == null) throw new ArgumentNullException("values");
            Shuffle((Span<T>)values);
        }

        public void Shuffle<T>(Span<T> values)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = Next(i + 1);
                if (j != i)
                {
                    T tmp = values[i];
                    values[i] = values[j];
                    values[j] = tmp;
                }
            }
        }

        public string GetString(ReadOnlySpan<char> choices, int length)
        {
            if (choices.IsEmpty) throw new ArgumentException("choices cannot be empty.");
            if (length < 0) throw new ArgumentOutOfRangeException("length");
            char[] buf = new char[length];
            for (int i = 0; i < length; i++)
                buf[i] = choices[Next(choices.Length)];
            return new string(buf);
        }

        public string GetHexString(int stringLength, bool lowercase = false)
        {
            if (stringLength < 0) throw new ArgumentOutOfRangeException("stringLength");
            char[] buf = new char[stringLength];
            GetHexString((Span<char>)buf, lowercase);
            return new string(buf);
        }

        public void GetHexString(Span<char> destination, bool lowercase = false)
        {
            const string upper = "0123456789ABCDEF";
            const string lower = "0123456789abcdef";
            string chars = lowercase ? lower : upper;
            for (int i = 0; i < destination.Length; i++)
                destination[i] = chars[(int)(NextUInt64() & 15UL)];
        }
    }
}
