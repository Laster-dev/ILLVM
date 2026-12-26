using System;

namespace System.Runtime.InteropServices
{
    public enum CharSet
    {
        None = 1,
        Ansi = 2,
        Unicode = 3,
        Auto = 4
    }

    public enum CallingConvention
    {
        Winapi = 1,
        Cdecl = 2,
        StdCall = 3,
        ThisCall = 4,
        FastCall = 5
    }

    public enum LayoutKind
    {
        Sequential = 0,
        Extended = 1,
        Explicit = 2,
        Auto = 3
    }

    public enum UnmanagedType
    {
        Bool = 2,
        I1 = 3,
        U1 = 4,
        I2 = 5,
        U2 = 6,
        I4 = 7,
        U4 = 8,
        I8 = 9,
        U8 = 10,
        R4 = 11,
        R8 = 12,
        Currency = 15,
        BStr = 19,
        LPStr = 20,
        LPWStr = 21,
        LPTStr = 22,
        ByValTStr = 23,
        IUnknown = 25,
        IDispatch = 26,
        Struct = 27,
        Interface = 28,
        SafeArray = 29,
        ByValArray = 30,
        SysInt = 31,
        SysUInt = 32,
        VBByRefStr = 34,
        AnsiBStr = 35,
        TBStr = 36,
        VariantBool = 37,
        FunctionPtr = 38,
        AsAny = 40,
        LPArray = 42,
        LPStruct = 43,
        CustomMarshaler = 44,
        Error = 45,
        IInspectable = 46,
        HString = 47,
        LPUTF8Str = 48
    }

    /// <summary>
    /// 声明外部原生 C / Win32 函数导入（由 ILLVM 编译器映射为 LLVM external declare 并自动链接对应库）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DllImportAttribute : Attribute
    {
        public string Value { get; }
        public string EntryPoint;
        public CharSet CharSet;
        public bool SetLastError;
        public bool ExactSpelling;
        public bool PreserveSig = true;
        public CallingConvention CallingConvention;
        public bool BestFitMapping;
        public bool ThrowOnUnmappableChar;

        public DllImportAttribute(string dllName)
        {
            Value = dllName;
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class StructLayoutAttribute : Attribute
    {
        public LayoutKind Value { get; }
        public int Pack;
        public int Size;
        public CharSet CharSet;

        public StructLayoutAttribute(LayoutKind layoutKind) { Value = layoutKind; }
        public StructLayoutAttribute(short layoutKind) { Value = (LayoutKind)layoutKind; }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class FieldOffsetAttribute : Attribute
    {
        public int Value { get; }
        public FieldOffsetAttribute(int offset) { Value = offset; }
    }

    [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Field | AttributeTargets.ReturnValue, Inherited = false)]
    public sealed class MarshalAsAttribute : Attribute
    {
        public UnmanagedType Value { get; }
        public UnmanagedType ArraySubType;
        public int SizeConst;
        public short SizeParamIndex;

        public MarshalAsAttribute(UnmanagedType unmanagedType) { Value = unmanagedType; }
        public MarshalAsAttribute(short unmanagedType) { Value = (UnmanagedType)unmanagedType; }
    }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class InAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class OutAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class OptionalAttribute : Attribute { }
}

namespace System.Runtime
{
    using System.Runtime.InteropServices;

    /// <summary>ARC 自动引用计数运行时状态查询工具。</summary>
    public static class Arc
    {
        /// <summary>返回当前进程中存活的 ARC 堆对象数量（不含常驻字符串字面量）。</summary>
        [DllImport("illvm_runtime", EntryPoint = "illvm_arc_live_count")]
        public static extern long LiveObjectCount();
    }
}

namespace System.Runtime.CompilerServices
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>由 ILLVM 编译器在 IR 生成阶段直接内联替换的零开销泛型内建方法。</summary>
    internal static unsafe class CompilerIntrinsics
    {
        public static int GenericGetHashCode<T>(T value) => 0;
        public static bool GenericEquals<T>(T a, T b) => false;
        public static int GenericCompare<T>(T a, T b) => 0;
        public static object MemberwiseClone(object obj) => null;
        public static int ThrowNotComparable() => throw new ArgumentException("At least one object must implement IComparable.");
        public static void ThrowArrayTypeMismatch() => throw new ArrayTypeMismatchException("Attempted to access an element as a type incompatible with the array.");

        public static byte* GetArrayDataPointer<T>(T[] array) => null;
        public static byte* GetStringDataPointer(string s) => null;
        public static byte* SpanElementAddress<T>(byte* ptr, int index) => null;
        public static T SpanRead<T>(byte* ptr, int index) => default;
        public static void SpanWrite<T>(byte* ptr, int index, T value) { }
        public static string SpanTryToString<T>(byte* ptr, int length) => null;
        public static ref T SpanAsRef<T>(byte* ptr) => throw null;
        public static bool TypeImplementsInterface(int srcTypeId, int ifaceTypeId) => false;
        public static byte[] GetEmbeddedResourceBytes(string name) => null;
        public static Reflection.PropertyInfo[] GetPropertiesForType(int typeId) => Array.Empty<Reflection.PropertyInfo>();
        public static Reflection.FieldInfo[] GetFieldsForType(int typeId) => Array.Empty<Reflection.FieldInfo>();
        public static Reflection.ConstructorInfo[] GetConstructorsForType(int typeId) => Array.Empty<Reflection.ConstructorInfo>();
        public static Reflection.MethodInfo[] GetMethodsForType(int typeId) => Array.Empty<Reflection.MethodInfo>();
        public static object CreateInstanceByTypeId(int typeId) => null;
    }

    /// <summary>供编译器（如 fixed (char* p = str)）与 ILLVM.CoreLib 内部调用的运行时辅助类。</summary>
    public static partial class RuntimeHelpers
    {
        /// <summary>
        /// IllvmString 对象起始地址到首个 UTF-16 字符 data[0] 的字节偏移量：
        /// IllvmObjectHeader (16 bytes) + int32_t length (4 bytes) = 20 bytes。
        /// </summary>
        public static int OffsetToStringData => 20;
        public static void RunClassConstructor(RuntimeTypeHandle type) { }
        public static ReadOnlySpan<T> CreateSpan<T>(RuntimeFieldHandle fldHandle) => default;
        [DllImport("illvm_runtime", EntryPoint = "illvm_object_hash")]
        internal static extern int ObjectHash(object o);

        public static int GetHashCode(object o) => o != null ? ObjectHash(o) : 0;
        public static IntPtr AllocateTypeAssociatedMemory(Type type, int size) => InteropServices.Marshal.AllocHGlobal(size);

        public static T[] GetSubArray<T>(T[] array, Range range)
        {
            if (array == null) throw new ArgumentNullException("array");
            var (offset, length) = range.GetOffsetAndLength(array.Length);
            if (length == 0) return Array.Empty<T>();
            T[] dest = new T[length];
            Array.Copy(array, offset, dest, 0, length);
            return dest;
        }

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_concat")]
        internal static extern string StringConcat(string a, string b);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_length")]
        internal static extern int StringLength(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_equals")]
        internal static extern bool StringEquals(string a, string b);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_hash")]
        internal static extern int StringHash(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_char_at")]
        internal static extern int StringCharAt(string s, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_substring")]
        internal static extern string StringSubstring(string s, int start, int length);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_index_of")]
        internal static extern int StringIndexOf(string s, int ch);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_from_bytes")]
        internal static extern string StringFromBytes(byte[] bytes, int length);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_nls_change_case")]
        internal static extern unsafe int NlsChangeCase(char* locale, int toUpper, int linguistic, char* src, int srcLen, char* dst, int dstCap);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_nls_change_case_char")]
        internal static extern unsafe char NlsChangeCaseChar(char ch, int toUpper, char* locale);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_nls_compare_string")]
        internal static extern unsafe int NlsCompareString(char* locale, uint cmpFlags, char* s1, int len1, char* s2, int len2);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_nls_compare_ordinal")]
        internal static extern unsafe int NlsCompareOrdinal(char* s1, int len1, char* s2, int len2, int ignoreCase);

        [DllImport("illvm_runtime", EntryPoint = "illvm_i32_to_string")]
        internal static extern string Int32ToString(int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_i64_to_string")]
        internal static extern string Int64ToString(long value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_f64_to_string")]
        internal static extern string DoubleToString(double value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_f32_to_string")]
        internal static extern string SingleToString(float value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_parse_i32")]
        internal static extern int ParseInt32(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_parse_i64")]
        internal static extern long ParseInt64(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_utc_ticks")]
        internal static extern long UtcTicks();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tick_count64")]
        internal static extern long TickCount64();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_qpc_ticks")]
        internal static extern long QpcTicks();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_qpc_freq")]
        internal static extern long QpcFreq();

        [DllImport("illvm_runtime", EntryPoint = "illvm_array_length")]
        internal static extern int ArrayLength(Array arr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_write_all_text")]
        internal static extern bool FileWriteAllText(string path, string content);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_read_all_text")]
        internal static extern string FileReadAllText(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_exists")]
        internal static extern bool FileExists(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_delete")]
        internal static extern bool FileDelete(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_write_all_bytes")]
        internal static extern bool FileWriteAllBytes(string path, byte[] bytes);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_read_all_bytes")]
        internal static extern byte[] FileReadAllBytes(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_copy")]
        internal static extern bool FileCopy(string src, string dst, bool overwrite);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_move")]
        internal static extern bool FileMove(string src, string dst);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_exists")]
        internal static extern bool DirExists(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_create")]
        internal static extern bool DirCreate(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_delete")]
        internal static extern bool DirDelete(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_env_get_var")]
        internal static extern string EnvGetVar(string name);

        [DllImport("illvm_runtime", EntryPoint = "illvm_env_current_dir")]
        internal static extern string EnvCurrentDir();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_processor_count")]
        internal static extern int ProcessorCount();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_exit")]
        internal static extern void ProcessExit(int exitCode);

        [DllImport("illvm_runtime", EntryPoint = "illvm_process_run")]
        internal static extern bool ProcessRun(string cmdLine, out int exitCode);

        /* 并发原语 */
        [DllImport("illvm_runtime", EntryPoint = "illvm_thread_start_action")]
        internal static extern IntPtr ThreadStartAction(Action action);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_join")]
        internal static extern void ThreadJoin(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_sleep")]
        internal static extern void ThreadSleep(int milliseconds);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_current_thread_id")]
        internal static extern int CurrentThreadId();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_create")]
        internal static extern IntPtr LockCreate();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_enter")]
        internal static extern void LockEnter(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_exit")]
        internal static extern void LockExit(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_destroy")]
        internal static extern void LockDestroy(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_increment")]
        internal static extern int InterlockedIncrement(ref int location);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_decrement")]
        internal static extern int InterlockedDecrement(ref int location);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_add")]
        internal static extern int InterlockedAdd(ref int location, int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_exchange")]
        internal static extern int InterlockedExchange(ref int location, int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_cas")]
        internal static extern int InterlockedCompareExchange(ref int location, int value, int comparand);

        /* TCP 网络 */
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_listen")]
        internal static extern long TcpListen(int port);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_accept")]
        internal static extern long TcpAccept(long listenSock);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_connect")]
        internal static extern long TcpConnect(string host, int port);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_send_bytes")]
        internal static extern int TcpSendBytes(long sock, byte[] data, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_recv_bytes")]
        internal static extern int TcpRecvBytes(long sock, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_send_string")]
        internal static extern int TcpSendString(long sock, string text);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_recv_string")]
        internal static extern string TcpRecvString(long sock, int maxBytes);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_close")]
        internal static extern void TcpClose(long sock);
    }
}
