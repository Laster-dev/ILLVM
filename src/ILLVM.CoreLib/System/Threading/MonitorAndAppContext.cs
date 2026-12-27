using System.Runtime.CompilerServices;

namespace System.Threading
{
    /// <summary>
    /// 标准 .NET 11 Monitor 监视器锁（支持 C# 传统 lock (obj) 语法；零 GC ARC 弱表关联原生 Lock）。
    /// </summary>
    public static class Monitor
    {
        private static readonly ConditionalWeakTable<object, Lock> s_locks = new ConditionalWeakTable<object, Lock>();
        private static long s_lockContentionCount;

        public static long LockContentionCount => Interlocked.Read(ref s_lockContentionCount);

        private static Lock GetLock(object obj)
        {
            if (obj == null) throw new ArgumentNullException("obj");
            if (obj is Lock l) return l;
            return s_locks.GetValue(obj, _ => new Lock());
        }

        public static void Enter(object obj)
        {
            Lock l = GetLock(obj);
            if (!l.TryEnter())
            {
                Interlocked.Increment(ref s_lockContentionCount);
                l.Enter();
            }
        }

        public static void Enter(object obj, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.");
            Lock l = GetLock(obj);
            if (!l.TryEnter())
            {
                Interlocked.Increment(ref s_lockContentionCount);
                l.Enter();
            }
            lockTaken = true;
        }

        public static bool TryEnter(object obj) => GetLock(obj).TryEnter();

        public static bool TryEnter(object obj, int millisecondsTimeout) => GetLock(obj).TryEnter(millisecondsTimeout);

        public static bool TryEnter(object obj, TimeSpan timeout) => GetLock(obj).TryEnter(timeout);

        public static void TryEnter(object obj, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.");
            lockTaken = GetLock(obj).TryEnter();
        }

        public static void TryEnter(object obj, int millisecondsTimeout, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.");
            lockTaken = GetLock(obj).TryEnter(millisecondsTimeout);
        }

        public static void TryEnter(object obj, TimeSpan timeout, ref bool lockTaken)
        {
            if (lockTaken) throw new ArgumentException("lockTaken must be false.");
            lockTaken = GetLock(obj).TryEnter(timeout);
        }

        public static void Exit(object obj) => GetLock(obj).Exit();
        public static bool IsEntered(object obj) => GetLock(obj).IsHeldByCurrentThread;
        public static bool Wait(object obj) => GetLock(obj).Wait(-1);
        public static bool Wait(object obj, int millisecondsTimeout) => GetLock(obj).Wait(millisecondsTimeout);
        public static bool Wait(object obj, int millisecondsTimeout, bool exitContext) => GetLock(obj).Wait(millisecondsTimeout);
        public static bool Wait(object obj, TimeSpan timeout) => GetLock(obj).Wait((int)timeout.TotalMilliseconds);
        public static bool Wait(object obj, TimeSpan timeout, bool exitContext) => GetLock(obj).Wait((int)timeout.TotalMilliseconds);
        public static void Pulse(object obj) => GetLock(obj).Pulse();
        public static void PulseAll(object obj) => GetLock(obj).PulseAll();
    }

    public enum ApartmentState
    {
        STA = 0,
        MTA = 1,
        Unknown = 2
    }

    public delegate void WaitCallback(object state);

    public static class ThreadPool
    {
        public static bool QueueUserWorkItem(WaitCallback callBack) => QueueUserWorkItem(callBack, null);
        public static bool QueueUserWorkItem(WaitCallback callBack, object state)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            Tasks.AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                WaitCallback cb = callBack;
                object st = state;
                callBack = null;
                state = null;
                cb(st);
            });
            return true;
        }
        public static bool QueueUserWorkItem<TState>(Action<TState> callBack, TState state, bool preferLocal)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            Tasks.AsyncRuntimeNative.PostWorkWithFlow(() =>
            {
                Action<TState> cb = callBack;
                TState st = state;
                callBack = null;
                state = default;
                cb(st);
            });
            return true;
        }
        public static bool UnsafeQueueUserWorkItem(WaitCallback callBack, object state)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            Tasks.AsyncRuntimeNative.PostWork(() =>
            {
                WaitCallback cb = callBack;
                object st = state;
                callBack = null;
                state = null;
                cb(st);
            });
            return true;
        }
        public static bool UnsafeQueueUserWorkItem<TState>(Action<TState> callBack, TState state, bool preferLocal)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            Tasks.AsyncRuntimeNative.PostWork(() =>
            {
                Action<TState> cb = callBack;
                TState st = state;
                callBack = null;
                state = default;
                cb(st);
            });
            return true;
        }
        public static bool UnsafeQueueUserWorkItem(IThreadPoolWorkItem callBack, bool preferLocal)
        {
            if (callBack == null) throw new ArgumentNullException("callBack");
            Tasks.AsyncRuntimeNative.PostWork(() =>
            {
                IThreadPoolWorkItem item = callBack;
                callBack = null;
                item.Execute();
            });
            return true;
        }
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.All, Inherited = true)]
    public sealed class CompilerGeneratedAttribute : Attribute { }
}

namespace Microsoft.Win32
{
    public sealed class RegistryKey : System.IDisposable
    {
        private System.IntPtr _hkey;
        private readonly bool _ownsHandle;

        internal RegistryKey(System.IntPtr hkey, bool ownsHandle)
        {
            _hkey = hkey;
            _ownsHandle = ownsHandle;
        }

        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int RegOpenKeyExW(
            System.IntPtr hKey,
            string lpSubKey,
            uint ulOptions,
            uint samDesired,
            out System.IntPtr phkResult);

        [System.Runtime.InteropServices.DllImport("advapi32.dll")]
        private static extern int RegCloseKey(System.IntPtr hKey);

        public object GetValue(string name) => GetValue(name, null);

        public object GetValue(string name, object defaultValue)
        {
            if (_hkey == System.IntPtr.Zero) return defaultValue;
            return Registry.ReadValue(_hkey, null, name, defaultValue);
        }

        public RegistryKey OpenSubKey(string name)
        {
            if (_hkey == System.IntPtr.Zero || string.IsNullOrEmpty(name)) return null;
            const uint KEY_READ = 0x20019u;
            int err = RegOpenKeyExW(_hkey, name, 0u, KEY_READ, out System.IntPtr sub);
            return err == 0 && sub != System.IntPtr.Zero ? new RegistryKey(sub, ownsHandle: true) : null;
        }

        public void Close() => Dispose();

        ~RegistryKey() => Dispose();

        public void Dispose()
        {
            if (_ownsHandle && _hkey != System.IntPtr.Zero)
            {
                RegCloseKey(_hkey);
                _hkey = System.IntPtr.Zero;
            }
        }
    }

    public static class Registry
    {
        public static readonly RegistryKey ClassesRoot = new RegistryKey(new System.IntPtr(unchecked((int)0x80000000)), false);
        public static readonly RegistryKey CurrentUser = new RegistryKey(new System.IntPtr(unchecked((int)0x80000001)), false);
        public static readonly RegistryKey LocalMachine = new RegistryKey(new System.IntPtr(unchecked((int)0x80000002)), false);
        public static readonly RegistryKey Users = new RegistryKey(new System.IntPtr(unchecked((int)0x80000003)), false);

        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern unsafe int RegGetValueW(
            System.IntPtr hkey,
            string lpSubKey,
            string lpValue,
            uint dwFlags,
            out uint pdwType,
            void* pvData,
            ref uint pcbData);

        internal static unsafe object ReadValue(System.IntPtr hRoot, string subKey, string valueName, object defaultValue)
        {
            const uint RRF_RT_ANY = 0x0000FFFFu;
            uint type = 0;
            uint size = 0;
            int err = RegGetValueW(hRoot, subKey, valueName, RRF_RT_ANY, out type, null, ref size);
            if (err != 0 || size == 0) return defaultValue;

            if (type == 4 && size == 4) // REG_DWORD
            {
                int val = 0;
                err = RegGetValueW(hRoot, subKey, valueName, RRF_RT_ANY, out type, &val, ref size);
                return err == 0 ? (object)val : defaultValue;
            }
            if (type == 11 && size == 8) // REG_QWORD
            {
                long val = 0;
                err = RegGetValueW(hRoot, subKey, valueName, RRF_RT_ANY, out type, &val, ref size);
                return err == 0 ? (object)val : defaultValue;
            }
            if (type == 1 || type == 2) // REG_SZ / REG_EXPAND_SZ
            {
                int charCount = (int)(size / 2);
                char[] buf = new char[charCount];
                fixed (char* p = buf)
                {
                    err = RegGetValueW(hRoot, subKey, valueName, RRF_RT_ANY, out type, p, ref size);
                    if (err != 0) return defaultValue;
                }
                int len = (int)(size / 2);
                if (len > 0 && buf[len - 1] == '\0') len--;
                return new string(buf, 0, len);
            }
            if (type == 3) // REG_BINARY
            {
                byte[] buf = new byte[size];
                fixed (byte* p = buf)
                {
                    err = RegGetValueW(hRoot, subKey, valueName, RRF_RT_ANY, out type, p, ref size);
                    if (err != 0) return defaultValue;
                }
                return buf;
            }
            return defaultValue;
        }

        public static object GetValue(string keyName, string valueName, object defaultValue)
        {
            if (string.IsNullOrEmpty(keyName)) return defaultValue;
            int sep = keyName.IndexOf('\\');
            string rootName = sep >= 0 ? keyName.Substring(0, sep) : keyName;
            string subKey = sep >= 0 ? keyName.Substring(sep + 1) : string.Empty;

            System.IntPtr hRoot;
            if (rootName == "HKEY_CURRENT_USER" || rootName == "HKCU")
                hRoot = new System.IntPtr(unchecked((int)0x80000001));
            else if (rootName == "HKEY_LOCAL_MACHINE" || rootName == "HKLM")
                hRoot = new System.IntPtr(unchecked((int)0x80000002));
            else if (rootName == "HKEY_CLASSES_ROOT" || rootName == "HKCR")
                hRoot = new System.IntPtr(unchecked((int)0x80000000));
            else if (rootName == "HKEY_USERS" || rootName == "HKU")
                hRoot = new System.IntPtr(unchecked((int)0x80000003));
            else
                return defaultValue;

            return ReadValue(hRoot, subKey, valueName, defaultValue);
        }
    }
}

namespace System.Security.Cryptography
{
    public sealed partial class IncrementalHash : IDisposable
    {
        private readonly IO.MemoryStream _ms = new IO.MemoryStream();
        private readonly HashAlgorithmName _alg;
        private IncrementalHash(HashAlgorithmName alg) { _alg = alg; }
        public static IncrementalHash CreateHash(HashAlgorithmName hashAlgorithm) => new IncrementalHash(hashAlgorithm);
        public void AppendData(byte[] data) { if (data != null) _ms.Write(data, 0, data.Length); }
        public void AppendData(byte[] data, int offset, int count) { if (data != null) _ms.Write(data, offset, count); }
        public void AppendData(ReadOnlySpan<byte> data)
        {
            byte[] tmp = data.ToArray();
            _ms.Write(tmp, 0, tmp.Length);
        }
        public byte[] GetHashAndReset()
        {
            byte[] all = _ms.ToArray();
            _ms.SetLength(0);
            string n = _alg.Name;
            if (n == "MD5") return MD5.HashData(all);
            if (n == "SHA1") return SHA1.HashData(all);
            if (n == "SHA384") return SHA384.HashData(all);
            if (n == "SHA512") return SHA512.HashData(all);
            return SHA256.HashData(all);
        }
        public void Dispose() { _ms.Dispose(); }
    }
}

namespace System.Threading.Tasks
{
    public sealed class ParallelLoopState
    {
        private volatile bool _stopped;
        public bool IsStopped => _stopped;
        public bool ShouldExitCurrentIteration => _stopped;
        public void Stop() => _stopped = true;
        public void Break() => _stopped = true;
    }

    public readonly struct ParallelLoopResult
    {
        public bool IsCompleted { get; }
        public long? LowestBreakIteration { get; }
        internal ParallelLoopResult(bool isCompleted, long? lowestBreakIteration)
        {
            IsCompleted = isCompleted;
            LowestBreakIteration = lowestBreakIteration;
        }
    }

    public static class Parallel
    {
        public static ParallelLoopResult For(int fromInclusive, int toExclusive, Action<int> body)
        {
            if (body == null) throw new ArgumentNullException("body");
            for (int i = fromInclusive; i < toExclusive; i++) body(i);
            return new ParallelLoopResult(true, null);
        }

        public static ParallelLoopResult For<TLocal>(int fromInclusive, int toExclusive, Func<TLocal> localInit, Func<int, ParallelLoopState, TLocal, TLocal> body, Action<TLocal> localFinally)
        {
            if (localInit == null) throw new ArgumentNullException(nameof(localInit));
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (localFinally == null) throw new ArgumentNullException(nameof(localFinally));
            var state = new ParallelLoopState();
            TLocal local = localInit();
            try
            {
                for (int i = fromInclusive; i < toExclusive; i++)
                {
                    if (state.ShouldExitCurrentIteration) break;
                    local = body(i, state, local);
                }
            }
            finally
            {
                localFinally(local);
            }
            return new ParallelLoopResult(!state.IsStopped, null);
        }
    }

    public abstract partial class TaskScheduler
    {
        private sealed class DefaultScheduler : TaskScheduler { }
        public static TaskScheduler Default { get; } = new DefaultScheduler();
        public static TaskScheduler Current => Default;
    }
}

namespace System
{
    public readonly struct GCMemoryInfo
    {
        public long HeapSizeBytes => 0;
        public long TotalCommittedBytes => 0;
        public long TotalAvailableMemoryBytes => 0;
        public long MemoryLoadBytes => 0;
        public long FragmentedBytes => 0;
        public long Index => 0;
    }
    public static class Activator
    {
        public static T CreateInstance<T>() => default; // 编译器内建：单态化展开为 newobj T::.ctor() 或 zeroinitializer

        public static object CreateInstance(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            object obj = Runtime.CompilerServices.CompilerIntrinsics.CreateInstanceByTypeId(type._typeId);
            if (obj == null) throw new MissingMethodException($"No parameterless constructor defined for type '{type.FullName}'.");
            return obj;
        }

        public static object CreateInstance(Type type, bool nonPublic) => CreateInstance(type);

        public static object CreateInstance(Type type, params object[] args)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (args == null || args.Length == 0) return CreateInstance(type);
            Reflection.ConstructorInfo[] ctors = type.GetConstructors();
            for (int i = 0; i < ctors.Length; i++)
            {
                Reflection.ParameterInfo[] ps = ctors[i].GetParameters();
                if (ps.Length == args.Length)
                    return ctors[i].Invoke(args);
            }
            throw new MissingMethodException($"Constructor on type '{type.FullName}' with {args.Length} argument(s) not found.");
        }
    }

    public abstract partial class FormattableString : IFormattable
    {
        public abstract string Format { get; }
        public abstract int ArgumentCount { get; }
        public abstract object[] GetArguments();
        public abstract object GetArgument(int index);
        public abstract string ToString(IFormatProvider formatProvider);
        string IFormattable.ToString(string ignored, IFormatProvider formatProvider) => ToString(formatProvider);
        public static string Invariant(FormattableString formattable) => formattable?.ToString(Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }
}

namespace System.Collections.Generic
{
    public sealed class ReferenceEqualityComparer : IEqualityComparer<object>, IEqualityComparer
    {
        public static ReferenceEqualityComparer Instance { get; } = new ReferenceEqualityComparer();
        private ReferenceEqualityComparer() { }
        public new bool Equals(object x, object y) => ReferenceEquals(x, y);
        public int GetHashCode(object obj) => obj != null ? Runtime.CompilerServices.RuntimeHelpers.ObjectHash(obj) : 0;
    }
}

namespace System
{
    public static partial class Nullable
    {
        public static int Compare<T>(T? n1, T? n2) where T : struct
        {
            if (n1.HasValue) return n2.HasValue ? Collections.Generic.Comparer<T>.Default.Compare(n1.Value, n2.Value) : 1;
            return n2.HasValue ? -1 : 0;
        }
        public static bool Equals<T>(T? n1, T? n2) where T : struct
        {
            if (n1.HasValue) return n2.HasValue && Collections.Generic.EqualityComparer<T>.Default.Equals(n1.Value, n2.Value);
            return !n2.HasValue;
        }
        public static Type GetUnderlyingType(Type nullableType)
        {
            if (nullableType == null) throw new ArgumentNullException("nullableType");
            return nullableType._underlyingType;
        }
    }
    /// <summary>
    /// ARC 确定性内存模型下的 GC 兼容占位类（KeepAlive / SuppressFinalize 为零开销空操作）。
    /// </summary>
    public enum GCCollectionMode
    {
        Default = 0,
        Forced = 1,
        Optimized = 2,
        Aggressive = 3
    }

    public sealed class AppDomain
    {
        public static AppDomain CurrentDomain { get; } = new AppDomain();
        private AppDomain() { }
        public string BaseDirectory => AppContext.BaseDirectory;
        public string FriendlyName => IO.Path.GetFileName(Environment.ProcessPath ?? "app");
#pragma warning disable CS0067
        public event EventHandler ProcessExit;
        public event EventHandler DomainUnload;
        public event UnhandledExceptionEventHandler UnhandledException;
#pragma warning restore CS0067
        public Reflection.Assembly[] GetAssemblies() => new[] { Reflection.Assembly.GetExecutingAssembly() };
    }

    public static class GC
    {
        public static int MaxGeneration => 2;
        public static void KeepAlive(object obj) { }
        public static void SuppressFinalize(object obj) { }
        public static void Collect() { }
        public static void Collect(int generation) { }
        public static void Collect(int generation, GCCollectionMode mode) { }
        public static void Collect(int generation, GCCollectionMode mode, bool blocking) { }
        public static void Collect(int generation, GCCollectionMode mode, bool blocking, bool compacting) { }
        public static void WaitForPendingFinalizers() { }
        public static long GetTotalMemory(bool forceFullCollection) => 0;
        public static long GetTotalAllocatedBytes(bool precise = false) => 0;
        public static long GetAllocatedBytesForCurrentThread() => 0;
        public static GCMemoryInfo GetGCMemoryInfo() => default;
        public static int CollectionCount(int generation) => 0;
        public static T[] AllocateUninitializedArray<T>(int length, bool pinned = false) => new T[length];
        public static T[] AllocateArray<T>(int length, bool pinned = false) => new T[length];
        public static void AddMemoryPressure(long bytesAllocated)
        {
            if (bytesAllocated <= 0) throw new ArgumentOutOfRangeException(nameof(bytesAllocated));
        }
        public static void RemoveMemoryPressure(long bytesAllocated)
        {
            if (bytesAllocated <= 0) throw new ArgumentOutOfRangeException(nameof(bytesAllocated));
        }
    }

    /// <summary>应用程序域上下文（对齐 .NET 11 AppContext）。</summary>
    public static partial class AppContext
    {
        private static readonly Collections.Generic.Dictionary<string, bool> s_switches = new Collections.Generic.Dictionary<string, bool>(StringComparer.Ordinal);

        public static string BaseDirectory
        {
            get
            {
                string proc = Environment.ProcessPath;
                if (string.IsNullOrEmpty(proc)) return Environment.CurrentDirectory + "\\";
                string dir = IO.Path.GetDirectoryName(proc);
                return string.IsNullOrEmpty(dir) ? Environment.CurrentDirectory + "\\" : (dir.EndsWith("\\") ? dir : dir + "\\");
            }
        }

        public static bool TryGetSwitch(string switchName, out bool isEnabled)
        {
            if (switchName == null) throw new ArgumentNullException("switchName");
            return s_switches.TryGetValue(switchName, out isEnabled);
        }

        public static void SetSwitch(string switchName, bool isEnabled)
        {
            if (switchName == null) throw new ArgumentNullException("switchName");
            s_switches[switchName] = isEnabled;
        }

        public static object GetData(string name) => null;
    }
}

namespace System.Collections
{
    public interface ICollection : IEnumerable
    {
        int Count { get; }
        bool IsSynchronized { get; }
        object SyncRoot { get; }
        void CopyTo(Array array, int index);
    }

    public interface IList : ICollection
    {
        object this[int index] { get; set; }
        bool IsReadOnly { get; }
        bool IsFixedSize { get; }
        int Add(object value);
        bool Contains(object value);
        void Clear();
        int IndexOf(object value);
        void Insert(int index, object value);
        void Remove(object value);
        void RemoveAt(int index);
    }
}

namespace System.Globalization
{
    /// <summary>提供将字符串拆分为文本元素的功能（对齐 .NET 11 StringInfo 核心子集）。</summary>
    public sealed partial class StringInfo
    {
        public string String { get; set; }
        public StringInfo() : this(string.Empty) { }
        public StringInfo(string value) { String = value ?? throw new ArgumentNullException("value"); }
        public int LengthInTextElements => String.Length;

        public static int GetNextTextElementLength(string str, int index)
        {
            if (str == null) throw new ArgumentNullException("str");
            if (index < 0 || index >= str.Length) return 0;
            if (char.IsHighSurrogate(str[index]) && index + 1 < str.Length && char.IsLowSurrogate(str[index + 1]))
                return 2;
            return 1;
        }

        public static int GetNextTextElementLength(ReadOnlySpan<char> str)
        {
            if (str.Length == 0) return 0;
            if (char.IsHighSurrogate(str[0]) && str.Length > 1 && char.IsLowSurrogate(str[1]))
                return 2;
            return 1;
        }

        public static int[] ParseCombiningCharacters(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            var list = new Collections.Generic.List<int>(str.Length);
            int i = 0;
            while (i < str.Length)
            {
                list.Add(i);
                int step = GetNextTextElementLength(str, i);
                i += step > 0 ? step : 1;
            }
            return list.ToArray();
        }

        public static TextElementEnumerator GetTextElementEnumerator(string str) => new TextElementEnumerator(str, 0);
        public static TextElementEnumerator GetTextElementEnumerator(string str, int index) => new TextElementEnumerator(str, index);
    }

    public sealed class TextElementEnumerator : Collections.IEnumerator
    {
        private readonly string _str;
        private int _index;
        private int _nextIndex;
        private string _current;
        internal TextElementEnumerator(string str, int index) { _str = str ?? throw new ArgumentNullException("str"); _index = index; _nextIndex = index; }
        public int ElementIndex => _index;
        public object Current => _current;
        public string GetTextElement() => _current;
        public bool MoveNext()
        {
            if (_nextIndex >= _str.Length) return false;
            _index = _nextIndex;
            int len = StringInfo.GetNextTextElementLength(_str, _index);
            if (len <= 0) len = 1;
            _current = _str.Substring(_index, len);
            _nextIndex = _index + len;
            return true;
        }
        public void Reset() { _index = 0; _nextIndex = 0; _current = null; }
    }
}

namespace System.Runtime.CompilerServices
{
    public static class FormattableStringFactory
    {
        private sealed class ConcreteFormattableString : FormattableString
        {
            private readonly string _format;
            private readonly object[] _args;
            public ConcreteFormattableString(string format, object[] args) { _format = format; _args = args; }
            public override string Format => _format;
            public override int ArgumentCount => _args != null ? _args.Length : 0;
            public override object[] GetArguments() => _args;
            public override object GetArgument(int index) => _args[index];
            public override string ToString(IFormatProvider formatProvider) => string.Format(formatProvider, _format, _args);
            public override string ToString() => string.Format(_format, _args);
        }

        public static FormattableString Create(string format, params object[] arguments)
            => new ConcreteFormattableString(format, arguments);
    }
}
