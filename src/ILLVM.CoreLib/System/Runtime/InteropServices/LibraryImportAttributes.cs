namespace System.Runtime.InteropServices
{
    public enum StringMarshalling
    {
        Custom = 0,
        Utf8 = 1,
        Utf16 = 2
    }

    [Flags]
    public enum DllImportSearchPath
    {
        LegacyBehavior = 0,
        AssemblyDirectory = 2,
        UseDllDirectoryForDependencies = 256,
        ApplicationDirectory = 512,
        UserDirectories = 1024,
        System32 = 2048,
        SafeDirectories = 4096
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class LibraryImportAttribute : Attribute
    {
        public string LibraryName { get; }
        public string EntryPoint { get; set; }
        public StringMarshalling StringMarshalling { get; set; }
        public Type StringMarshallingCustomType { get; set; }
        public bool SetLastError { get; set; }

        public LibraryImportAttribute(string libraryName) { LibraryName = libraryName; }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class PreserveSigAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class UnmanagedCallConvAttribute : Attribute
    {
        public Type[] CallConvs;
    }

    public enum GCHandleType
    {
        Weak = 0,
        WeakTrackResurrection = 1,
        Normal = 2,
        Pinned = 3
    }

    public struct GCHandle
    {
        private IntPtr _handle;

        [DllImport("illvm_runtime", EntryPoint = "illvm_gchandle_alloc")]
        private static extern IntPtr NativeAlloc(object value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_gchandle_get")]
        private static extern object NativeGet(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_gchandle_free")]
        private static extern void NativeFree(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_gchandle_pin_addr")]
        private static extern IntPtr NativePinAddr(IntPtr handle);

        public bool IsAllocated => _handle != IntPtr.Zero;

        public object Target
        {
            get => _handle != IntPtr.Zero ? NativeGet(_handle) : null;
            set
            {
                IntPtr old = _handle;
                _handle = value != null ? NativeAlloc(value) : IntPtr.Zero;
                if (old != IntPtr.Zero) NativeFree(old);
            }
        }

        public static GCHandle Alloc(object value) => new GCHandle { _handle = value != null ? NativeAlloc(value) : IntPtr.Zero };
        public static GCHandle Alloc(object value, GCHandleType type) => Alloc(value);

        public void Free()
        {
            if (_handle != IntPtr.Zero)
            {
                NativeFree(_handle);
                _handle = IntPtr.Zero;
            }
        }

        public IntPtr AddrOfPinnedObject() => _handle != IntPtr.Zero ? NativePinAddr(_handle) : IntPtr.Zero;
        public static IntPtr ToIntPtr(GCHandle value) => value._handle;
        public static GCHandle FromIntPtr(IntPtr value) => new GCHandle { _handle = value };
    }

    public enum PosixSignal
    {
        SIGHUP = -1,
        SIGINT = -2,
        SIGQUIT = -3,
        SIGTERM = -4,
        SIGCHLD = -5,
        SIGCONT = -6,
        SIGWINCH = -7,
        SIGTTIN = -8,
        SIGTTOU = -9,
        SIGTSTP = -10
    }

    public sealed class PosixSignalContext
    {
        public PosixSignal Signal { get; }
        public bool Cancel { get; set; }
        public PosixSignalContext(PosixSignal signal) { Signal = signal; }
    }

    public sealed class PosixSignalRegistration : IDisposable
    {
        public static PosixSignalRegistration Create(PosixSignal signal, Action<PosixSignalContext> handler)
            => new PosixSignalRegistration();
        public void Dispose() { }
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
    public sealed class DisableRuntimeMarshallingAttribute : Attribute { }
}

namespace System.CodeDom.Compiler
{
    [AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
    public sealed class GeneratedCodeAttribute : Attribute
    {
        public string Tool { get; }
        public string Version { get; }
        public GeneratedCodeAttribute(string tool, string version) { Tool = tool; Version = version; }
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
    public sealed class UnscopedRefAttribute : Attribute { }
}

namespace System.Runtime.InteropServices.Marshalling
{
    [AttributeUsage(AttributeTargets.ReturnValue | AttributeTargets.Parameter, AllowMultiple = true)]
    public sealed class MarshalUsingAttribute : Attribute
    {
        public Type NativeType { get; }
        public string CountElementName { get; set; }
        public int ConstantElementCount { get; set; }
        public int ElementIndirectionDepth { get; set; }
        public MarshalUsingAttribute() { }
        public MarshalUsingAttribute(Type nativeType) { NativeType = nativeType; }
    }

    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CustomMarshallerAttribute : Attribute
    {
        public struct GenericPlaceholder { }
        public Type ManagedType { get; }
        public MarshalMode MarshalMode { get; }
        public Type MarshallerType { get; }
        public CustomMarshallerAttribute(Type managedType, MarshalMode marshalMode, Type marshallerType)
        {
            ManagedType = managedType;
            MarshalMode = marshalMode;
            MarshallerType = marshallerType;
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    public sealed class ContiguousCollectionMarshallerAttribute : Attribute { }

    public enum MarshalMode
    {
        Default = 0,
        ManagedToUnmanagedIn = 1,
        ManagedToUnmanagedRef = 2,
        ManagedToUnmanagedOut = 3,
        UnmanagedToManagedIn = 4,
        UnmanagedToManagedRef = 5,
        UnmanagedToManagedOut = 6,
        ElementIn = 7,
        ElementRef = 8,
        ElementOut = 9
    }

    [CustomMarshaller(typeof(string), MarshalMode.Default, typeof(Utf16StringMarshaller))]
    [CustomMarshaller(typeof(string), MarshalMode.ManagedToUnmanagedIn, typeof(ManagedToUnmanagedIn))]
    public static unsafe class Utf16StringMarshaller
    {
        public static ushort* ConvertToUnmanaged(string managed)
            => (ushort*)Marshal.StringToCoTaskMemUni(managed).ToPointer();
        public static string ConvertToManaged(ushort* unmanaged)
            => Marshal.PtrToStringUni((IntPtr)unmanaged);
        public static void Free(ushort* unmanaged)
            => Marshal.FreeCoTaskMem((IntPtr)unmanaged);

        public ref struct ManagedToUnmanagedIn
        {
            public static int BufferSize => 256;
            private ushort* _ptr;
            private bool _allocated;
            public void FromManaged(string managed, Span<ushort> buffer)
            {
                if (managed == null) { _ptr = null; _allocated = false; return; }
                _ptr = (ushort*)Marshal.StringToCoTaskMemUni(managed).ToPointer();
                _allocated = true;
            }
            public ushort* ToUnmanaged() => _ptr;
            public void Free() { if (_allocated && _ptr != null) { Marshal.FreeCoTaskMem((IntPtr)_ptr); _ptr = null; } }
        }
    }

    [CustomMarshaller(typeof(string), MarshalMode.Default, typeof(Utf8StringMarshaller))]
    [CustomMarshaller(typeof(string), MarshalMode.ManagedToUnmanagedIn, typeof(ManagedToUnmanagedIn))]
    public static unsafe class Utf8StringMarshaller
    {
        public static byte* ConvertToUnmanaged(string managed)
            => (byte*)Marshal.StringToCoTaskMemUTF8(managed).ToPointer();
        public static string ConvertToManaged(byte* unmanaged)
            => Marshal.PtrToStringUTF8((IntPtr)unmanaged);
        public static void Free(byte* unmanaged)
            => Marshal.FreeCoTaskMem((IntPtr)unmanaged);

        public ref struct ManagedToUnmanagedIn
        {
            public static int BufferSize => 256;
            private byte* _ptr;
            private bool _allocated;
            public void FromManaged(string managed, Span<byte> buffer)
            {
                if (managed == null) { _ptr = null; _allocated = false; return; }
                _ptr = (byte*)Marshal.StringToCoTaskMemUTF8(managed).ToPointer();
                _allocated = true;
            }
            public byte* ToUnmanaged() => _ptr;
            public void Free() { if (_allocated && _ptr != null) { Marshal.FreeCoTaskMem((IntPtr)_ptr); _ptr = null; } }
        }
    }

    [ContiguousCollectionMarshaller]
    [CustomMarshaller(typeof(CustomMarshallerAttribute.GenericPlaceholder[]), MarshalMode.Default, typeof(ArrayMarshaller<,>))]
    [CustomMarshaller(typeof(CustomMarshallerAttribute.GenericPlaceholder[]), MarshalMode.ManagedToUnmanagedIn, typeof(ArrayMarshaller<,>.ManagedToUnmanagedIn))]
    public static unsafe class ArrayMarshaller<T, TUnmanagedElement> where TUnmanagedElement : unmanaged
    {
        public static TUnmanagedElement* AllocateContainerForUnmanagedElements(T[] managed, out int numElements)
        {
            if (managed == null) { numElements = 0; return null; }
            numElements = managed.Length;
            int space = numElements == 0 ? 1 : numElements;
            return (TUnmanagedElement*)NativeMemory.Alloc((UIntPtr)(ulong)space, (UIntPtr)(ulong)sizeof(TUnmanagedElement));
        }
        public static ReadOnlySpan<T> GetManagedValuesSource(T[] managed) => managed;
        public static Span<TUnmanagedElement> GetUnmanagedValuesDestination(TUnmanagedElement* unmanaged, int numElements)
            => new Span<TUnmanagedElement>(unmanaged, numElements);
        public static T[] AllocateContainerForManagedElements(TUnmanagedElement* unmanaged, int numElements)
            => unmanaged == null ? null : new T[numElements];
        public static Span<T> GetManagedValuesDestination(T[] managed) => managed;
        public static ReadOnlySpan<TUnmanagedElement> GetUnmanagedValuesSource(TUnmanagedElement* unmanagedValue, int numElements)
            => new ReadOnlySpan<TUnmanagedElement>(unmanagedValue, numElements);
        public static void Free(TUnmanagedElement* unmanaged) => NativeMemory.Free(unmanaged);

        public ref struct ManagedToUnmanagedIn
        {
            public static int BufferSize => 0x200 / sizeof(TUnmanagedElement);
            private T[] _managedArray;
            private TUnmanagedElement* _allocatedMemory;
            private Span<TUnmanagedElement> _span;

            public void FromManaged(T[] array, Span<TUnmanagedElement> buffer)
            {
                _allocatedMemory = null;
                if (array == null) { _managedArray = null; _span = default; return; }
                _managedArray = array;
                if (array.Length <= buffer.Length) { _span = buffer.Slice(0, array.Length); }
                else
                {
                    int space = array.Length == 0 ? 1 : array.Length;
                    _allocatedMemory = (TUnmanagedElement*)NativeMemory.Alloc((UIntPtr)(ulong)space, (UIntPtr)(ulong)sizeof(TUnmanagedElement));
                    _span = new Span<TUnmanagedElement>(_allocatedMemory, array.Length);
                }
            }
            public ReadOnlySpan<T> GetManagedValuesSource() => _managedArray;
            public Span<TUnmanagedElement> GetUnmanagedValuesDestination() => _span;
            public ref TUnmanagedElement GetPinnableReference() => ref _span.GetPinnableReference();
            public TUnmanagedElement* ToUnmanaged() => (TUnmanagedElement*)CompilerServices.Unsafe.AsPointer(ref GetPinnableReference());
            public void Free() { if (_allocatedMemory != null) { NativeMemory.Free(_allocatedMemory); _allocatedMemory = null; } }
            public static ref T GetPinnableReference(T[] array)
                => ref (array == null ? ref CompilerServices.Unsafe.AsRef<T>(null) : ref array.AsSpan().GetPinnableReference());
        }
    }
}
