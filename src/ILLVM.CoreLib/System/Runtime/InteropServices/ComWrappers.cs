#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Runtime.InteropServices
{
    /// <summary>表示 COM 方法调用返回未识别 HRESULT 时抛出的异常（对齐 .NET 11 COMException）。</summary>
    public class COMException : ExternalException
    {
        public COMException() : base("COM error.") { HResult = unchecked((int)0x80004005); }
        public COMException(string? message) : base(message) { HResult = unchecked((int)0x80004005); }
        public COMException(string? message, Exception? inner) : base(message, inner) { HResult = unchecked((int)0x80004005); }
        public COMException(string? message, int errorCode) : base(message, errorCode) { HResult = errorCode; }

        public override string ToString()
        {
            string msg = Message;
            return $"{GetType().FullName} (0x{(uint)HResult:X8}): {msg}";
        }
    }

    public enum ComInterfaceType
    {
        InterfaceIsDual = 0,
        InterfaceIsIUnknown = 1,
        InterfaceIsIDispatch = 2,
        InterfaceIsIInspectable = 3
    }

    public enum ClassInterfaceType
    {
        None = 0,
        AutoDispatch = 1,
        AutoDual = 2
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false)]
    public sealed class ComImportAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
    public sealed class InterfaceTypeAttribute : Attribute
    {
        public InterfaceTypeAttribute(ComInterfaceType interfaceType) { Value = interfaceType; }
        public InterfaceTypeAttribute(short interfaceType) { Value = (ComInterfaceType)interfaceType; }
        public ComInterfaceType Value { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class, Inherited = false)]
    public sealed class ClassInterfaceAttribute : Attribute
    {
        public ClassInterfaceAttribute(ClassInterfaceType classInterfaceType) { Value = classInterfaceType; }
        public ClassInterfaceAttribute(short classInterfaceType) { Value = (ClassInterfaceType)classInterfaceType; }
        public ClassInterfaceType Value { get; }
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ProgIdAttribute : Attribute
    {
        public ProgIdAttribute(string progId) { Value = progId; }
        public string Value { get; }
    }

    [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
    public sealed class CoClassAttribute : Attribute
    {
        public CoClassAttribute(Type coClass) { CoClass = coClass; }
        public Type CoClass { get; }
    }

    [Flags]
    public enum CreateComInterfaceFlags
    {
        None = 0,
        CallerDefinedIUnknown = 1,
        TrackerSupport = 2
    }

    [Flags]
    public enum CreateObjectFlags
    {
        None = 0,
        TrackerObject = 1,
        UniqueInstance = 2,
        Aggregation = 4,
        Unwrap = 8
    }

    public static unsafe partial class Marshal
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_task_mem_alloc")]
        private static extern void* NativeCoTaskMemAlloc(UIntPtr cb);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_task_mem_realloc")]
        private static extern void* NativeCoTaskMemRealloc(void* pv, UIntPtr cb);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_task_mem_free")]
        private static extern void NativeCoTaskMemFree(void* pv);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_query_interface")]
        private static extern int NativeQueryInterface(IntPtr pUnk, ref Guid iid, out IntPtr ppv);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_add_ref")]
        private static extern int NativeAddRef(IntPtr pUnk);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_release")]
        private static extern int NativeRelease(IntPtr pUnk);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_initialize")]
        private static extern int NativeCoInitializeEx(uint coinit);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_uninitialize")]
        private static extern void NativeCoUninitialize();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_create_instance")]
        private static extern int NativeCoCreateInstance(ref Guid clsid, uint clsctx, ref Guid iid, out IntPtr ppv);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_bstr_alloc")]
        private static extern IntPtr NativeBstrAlloc(char* chars, int len);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_bstr_free")]
        private static extern void NativeBstrFree(IntPtr bstr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_bstr_len")]
        private static extern int NativeBstrLen(IntPtr bstr);

        public static int QueryInterface(IntPtr pUnk, ref Guid iid, out IntPtr ppv)
        {
            if (pUnk == IntPtr.Zero) throw new ArgumentNullException(nameof(pUnk));
            return NativeQueryInterface(pUnk, ref iid, out ppv);
        }

        public static int AddRef(IntPtr pUnk)
        {
            if (pUnk == IntPtr.Zero) throw new ArgumentNullException(nameof(pUnk));
            return NativeAddRef(pUnk);
        }

        public static int Release(IntPtr pUnk)
        {
            if (pUnk == IntPtr.Zero) throw new ArgumentNullException(nameof(pUnk));
            return NativeRelease(pUnk);
        }

        public static Exception? GetExceptionForHR(int errorCode)
        {
            if (errorCode >= 0) return null;
            return errorCode switch
            {
                unchecked((int)0x8007000E) => new OutOfMemoryException(),
                unchecked((int)0x80070057) => new ArgumentException(),
                unchecked((int)0x80004001) => new NotImplementedException(),
                unchecked((int)0x80004002) => new InvalidCastException("QueryInterface failed (E_NOINTERFACE)."),
                unchecked((int)0x80004003) => new NullReferenceException("Invalid pointer (E_POINTER)."),
                unchecked((int)0x80070005) => new UnauthorizedAccessException(),
                _ => new COMException($"COM call failed with HRESULT 0x{(uint)errorCode:X8}.", errorCode)
            };
        }

        public static int GetHRForException(Exception? e)
        {
            if (e == null) return 0;
            return e.HResult != 0 ? e.HResult : unchecked((int)0x80004005);
        }

        public static IntPtr StringToBSTR(string? s)
        {
            if (s == null) return IntPtr.Zero;
            fixed (char* p = s)
            {
                IntPtr bstr = NativeBstrAlloc(p, s.Length);
                if (bstr == IntPtr.Zero)
                    throw new OutOfMemoryException("SysAllocStringLen failed.");
                return bstr;
            }
        }

        public static string PtrToStringBSTR(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) throw new ArgumentNullException(nameof(ptr));
            int len = NativeBstrLen(ptr);
            if (len <= 0) return string.Empty;
            return new string((char*)ptr.ToPointer(), 0, len);
        }

        public static void FreeBSTR(IntPtr ptr)
        {
            if (ptr != IntPtr.Zero)
                NativeBstrFree(ptr);
        }

        public static void ZeroFreeBSTR(IntPtr s)
        {
            if (s == IntPtr.Zero) return;
            int len = NativeBstrLen(s);
            char* p = (char*)s.ToPointer();
            for (int i = 0; i < len; i++) p[i] = '\0';
            NativeBstrFree(s);
        }

        public static int CoInitializeEx(uint coInit = 0u /* COINIT_MULTITHREADED */)
            => NativeCoInitializeEx(coInit);

        public static void CoUninitialize()
            => NativeCoUninitialize();

        public static int CoCreateInstance(Guid clsid, uint clsContext, Guid iid, out IntPtr ppv)
            => NativeCoCreateInstance(ref clsid, clsContext, ref iid, out ppv);
    }

    /// <summary>
    /// 零 GC / ARC 原生 AOT 兼容的 COM 包装器抽象基类（100% 对齐 .NET 11 System.Runtime.InteropServices.ComWrappers）：
    /// - CCW（托管对象 -> 原生 IUnknown*）：由 pal_com.c 分配原生虚表与原子 COM 引用计数，持有托管对象 ARC 引用直至 Release 归零；
    /// - RCW（原生 IUnknown* -> 托管包装对象）：基于规范 IUnknown 身份表管理对象生命周期与弱引用复用。
    /// </summary>
    public abstract unsafe class ComWrappers
    {
        public struct ComInterfaceEntry
        {
            public Guid IID;
            public IntPtr Vtable;
        }

        public struct ComInterfaceDispatch
        {
            public IntPtr Vtable;

            public static T GetInstance<T>(ComInterfaceDispatch* dispatchIntf) where T : class
            {
                if (dispatchIntf == null) throw new ArgumentNullException(nameof(dispatchIntf));
                object? obj = NativeDispatchGetInstance((IntPtr)dispatchIntf);
                if (obj is T typed) return typed;
                throw new InvalidCastException($"COM dispatch instance is not of type {typeof(T).FullName}.");
            }
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_get_iunknown_impl")]
        private static extern void NativeGetIUnknownImpl(out IntPtr fpQueryInterface, out IntPtr fpAddRef, out IntPtr fpRelease);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_create_ccw")]
        private static extern IntPtr NativeCreateCcw(object instance, ComInterfaceEntry* entries, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_com_dispatch_get_instance")]
        private static extern object? NativeDispatchGetInstance(IntPtr dispatchPtr);

        private static ComWrappers? s_globalForMarshalling;
        private static ComWrappers? s_globalForTrackerSupport;
        private static readonly object s_globalLock = new object();

        private readonly object _tableLock = new object();
        private readonly Dictionary<IntPtr, WeakReference<object>> _rcwTable = new Dictionary<IntPtr, WeakReference<object>>();
        private readonly List<(WeakReference<object> Obj, IntPtr ComPtr)> _ccwTable = new List<(WeakReference<object>, IntPtr)>();

        public static void GetIUnknownImpl(out IntPtr fpQueryInterface, out IntPtr fpAddRef, out IntPtr fpRelease)
            => NativeGetIUnknownImpl(out fpQueryInterface, out fpAddRef, out fpRelease);

        public static void RegisterForMarshalling(ComWrappers instance)
        {
            ArgumentNullException.ThrowIfNull(instance);
            lock (s_globalLock)
            {
                if (s_globalForMarshalling != null)
                    throw new InvalidOperationException("A ComWrappers instance has already been registered for marshalling.");
                s_globalForMarshalling = instance;
            }
        }

        public static void RegisterForTrackerSupport(ComWrappers instance)
        {
            ArgumentNullException.ThrowIfNull(instance);
            lock (s_globalLock)
            {
                if (s_globalForTrackerSupport != null)
                    throw new InvalidOperationException("A ComWrappers instance has already been registered for tracker support.");
                s_globalForTrackerSupport = instance;
            }
        }

        internal static ComWrappers? GlobalInstanceForMarshalling => s_globalForMarshalling;

        public IntPtr GetOrCreateComInterfaceForObject(object instance, CreateComInterfaceFlags flags)
        {
            ArgumentNullException.ThrowIfNull(instance);

            lock (_tableLock)
            {
                for (int i = _ccwTable.Count - 1; i >= 0; i--)
                {
                    if (!_ccwTable[i].Obj.TryGetTarget(out object? existing))
                    {
                        _ccwTable.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(existing, instance))
                    {
                        IntPtr ptr = _ccwTable[i].ComPtr;
                        Marshal.AddRef(ptr);
                        return ptr;
                    }
                }
            }

            ComInterfaceEntry* entries = ComputeVtables(instance, flags, out int count);
            IntPtr ccw = NativeCreateCcw(instance, entries, count);
            if (ccw == IntPtr.Zero)
                throw new OutOfMemoryException("Failed to allocate native COM Callable Wrapper (CCW).");

            lock (_tableLock)
            {
                _ccwTable.Add((new WeakReference<object>(instance), ccw));
            }
            return ccw;
        }

        public bool TryGetComInstance(object obj, out IntPtr unknown)
        {
            ArgumentNullException.ThrowIfNull(obj);
            lock (_tableLock)
            {
                for (int i = _ccwTable.Count - 1; i >= 0; i--)
                {
                    if (!_ccwTable[i].Obj.TryGetTarget(out object? existing))
                    {
                        _ccwTable.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(existing, obj))
                    {
                        unknown = _ccwTable[i].ComPtr;
                        Marshal.AddRef(unknown);
                        return true;
                    }
                }
            }
            unknown = IntPtr.Zero;
            return false;
        }

        public object GetOrCreateObjectForComInstance(IntPtr externalComObject, CreateObjectFlags flags)
        {
            if (externalComObject == IntPtr.Zero)
                throw new ArgumentNullException(nameof(externalComObject));

            IntPtr identity = QueryCanonicalIUnknown(externalComObject);
            try
            {
                if ((flags & CreateObjectFlags.UniqueInstance) == 0)
                {
                    lock (_tableLock)
                    {
                        if (_rcwTable.TryGetValue(identity, out WeakReference<object>? weak) &&
                            weak.TryGetTarget(out object? existing))
                        {
                            return existing;
                        }
                    }
                }

                object? created = CreateObject(externalComObject, flags);
                if (created == null)
                    throw new InvalidOperationException("ComWrappers.CreateObject returned null.");

                if ((flags & CreateObjectFlags.UniqueInstance) == 0)
                {
                    lock (_tableLock)
                    {
                        _rcwTable[identity] = new WeakReference<object>(created);
                    }
                }
                return created;
            }
            finally
            {
                if (identity != IntPtr.Zero)
                    Marshal.Release(identity);
            }
        }

        public object GetOrRegisterObjectForComInstance(IntPtr externalComObject, CreateObjectFlags flags, object wrapper)
            => GetOrRegisterObjectForComInstance(externalComObject, flags, wrapper, IntPtr.Zero);

        public object GetOrRegisterObjectForComInstance(IntPtr externalComObject, CreateObjectFlags flags, object wrapper, IntPtr inner)
        {
            if (externalComObject == IntPtr.Zero)
                throw new ArgumentNullException(nameof(externalComObject));
            ArgumentNullException.ThrowIfNull(wrapper);

            IntPtr identity = QueryCanonicalIUnknown(externalComObject);
            try
            {
                lock (_tableLock)
                {
                    if ((flags & CreateObjectFlags.UniqueInstance) == 0 &&
                        _rcwTable.TryGetValue(identity, out WeakReference<object>? weak) &&
                        weak.TryGetTarget(out object? existing))
                    {
                        return existing;
                    }
                    _rcwTable[identity] = new WeakReference<object>(wrapper);
                }
                return wrapper;
            }
            finally
            {
                if (identity != IntPtr.Zero)
                    Marshal.Release(identity);
            }
        }

        public bool TryGetObject(IntPtr unknown, out object? obj)
        {
            if (unknown == IntPtr.Zero)
            {
                obj = null;
                return false;
            }
            IntPtr identity = QueryCanonicalIUnknown(unknown);
            try
            {
                lock (_tableLock)
                {
                    if (_rcwTable.TryGetValue(identity, out WeakReference<object>? weak) &&
                        weak.TryGetTarget(out object? existing))
                    {
                        obj = existing;
                        return true;
                    }
                }
            }
            finally
            {
                if (identity != IntPtr.Zero)
                    Marshal.Release(identity);
            }
            obj = null;
            return false;
        }

        private static readonly Guid IID_IUnknown = new Guid("00000000-0000-0000-C000-000000000046");

        private static IntPtr QueryCanonicalIUnknown(IntPtr pUnk)
        {
            Guid iid = IID_IUnknown;
            int hr = Marshal.QueryInterface(pUnk, ref iid, out IntPtr identity);
            if (hr >= 0 && identity != IntPtr.Zero)
                return identity;
            Marshal.AddRef(pUnk);
            return pUnk;
        }

        protected abstract ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count);
        protected abstract object? CreateObject(IntPtr externalComObject, CreateObjectFlags flags);
        protected abstract void ReleaseObjects(Collections.IEnumerable objects);
    }

    namespace Marshalling
    {
        [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
        public sealed class GeneratedComInterfaceAttribute : Attribute
        {
            public StringMarshalling StringMarshalling { get; set; }
            public Type? StringMarshallingCustomType { get; set; }
            public ComInterfaceOptions Options { get; set; } = ComInterfaceOptions.ManagedObjectWrapper | ComInterfaceOptions.ComObjectWrapper;
        }

        [AttributeUsage(AttributeTargets.Class, Inherited = false)]
        public sealed class GeneratedComClassAttribute : Attribute { }

        [AttributeUsage(AttributeTargets.Class, Inherited = false)]
        public sealed class ComExposedClassAttribute<T> : Attribute { }

        [Flags]
        public enum ComInterfaceOptions
        {
            None = 0,
            ManagedObjectWrapper = 1,
            ComObjectWrapper = 2
        }

        public unsafe interface IIUnknownInterfaceDetailsStrategy
        {
            ComWrappers.ComInterfaceEntry* GetIUnknownDerivedDetails(RuntimeTypeHandle handle, out int count);
        }

        public unsafe class StrategyBasedComWrappers : ComWrappers
        {
            protected override ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count)
            {
                count = 0;
                return null;
            }

            protected override object? CreateObject(IntPtr externalComObject, CreateObjectFlags flags)
                => new ComObject(externalComObject);

            protected override void ReleaseObjects(Collections.IEnumerable objects) { }
        }

        /// <summary>表示未绑定强类型接口时的通用 RCW 包装对象（确定性 IDisposable Release）。</summary>
        public sealed class ComObject : IDisposable
        {
            private IntPtr _unknown;

            public ComObject(IntPtr unknown)
            {
                _unknown = unknown;
                if (_unknown != IntPtr.Zero)
                    Marshal.AddRef(_unknown);
            }

            public IntPtr NativePointer => _unknown;

            public bool TryQueryInterface(Guid iid, out IntPtr ppv)
            {
                if (_unknown == IntPtr.Zero) { ppv = IntPtr.Zero; return false; }
                return Marshal.QueryInterface(_unknown, ref iid, out ppv) >= 0 && ppv != IntPtr.Zero;
            }

            public void Dispose()
            {
                IntPtr ptr = Interlocked.Exchange(ref _unknown, IntPtr.Zero);
                if (ptr != IntPtr.Zero)
                    Marshal.Release(ptr);
            }
        }
    }
}
