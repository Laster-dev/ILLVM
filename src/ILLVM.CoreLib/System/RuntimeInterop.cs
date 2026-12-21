using System;

namespace System.Runtime.InteropServices
{
    /// <summary>
    /// 声明外部原生 C / Win32 函数导入（由 ILLVM 编译器映射为 LLVM external declare 并自动链接对应库）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DllImportAttribute : Attribute
    {
        public string Value { get; }
        public string EntryPoint { get; set; }

        public DllImportAttribute(string dllName)
        {
            Value = dllName;
        }
    }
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
    internal static class CompilerIntrinsics
    {
        public static int GenericGetHashCode<T>(T value) => 0;
        public static bool GenericEquals<T>(T a, T b) => false;
        public static int GenericCompare<T>(T a, T b) => 0;
    }

    /// <summary>供 ILLVM.CoreLib 内部调用的底层 Win32 / 运行时桥接函数。</summary>
    internal static class RuntimeHelpers
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_string_concat")]
        public static extern string StringConcat(string a, string b);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_length")]
        public static extern int StringLength(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_equals")]
        public static extern bool StringEquals(string a, string b);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_hash")]
        public static extern int StringHash(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_char_at")]
        public static extern int StringCharAt(string s, int index);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_substring")]
        public static extern string StringSubstring(string s, int start, int length);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_index_of")]
        public static extern int StringIndexOf(string s, int ch);

        [DllImport("illvm_runtime", EntryPoint = "illvm_string_from_bytes")]
        public static extern string StringFromBytes(byte[] bytes, int length);

        [DllImport("illvm_runtime", EntryPoint = "illvm_i32_to_string")]
        public static extern string Int32ToString(int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_i64_to_string")]
        public static extern string Int64ToString(long value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_f64_to_string")]
        public static extern string DoubleToString(double value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_parse_i32")]
        public static extern int ParseInt32(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_parse_i64")]
        public static extern long ParseInt64(string s);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_utc_ticks")]
        public static extern long UtcTicks();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tick_count64")]
        public static extern long TickCount64();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_qpc_ticks")]
        public static extern long QpcTicks();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_qpc_freq")]
        public static extern long QpcFreq();

        [DllImport("illvm_runtime", EntryPoint = "illvm_array_length")]
        public static extern int ArrayLength(Array arr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_write_all_text")]
        public static extern bool FileWriteAllText(string path, string content);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_read_all_text")]
        public static extern string FileReadAllText(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_exists")]
        public static extern bool FileExists(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_delete")]
        public static extern bool FileDelete(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_write_all_bytes")]
        public static extern bool FileWriteAllBytes(string path, byte[] bytes);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_read_all_bytes")]
        public static extern byte[] FileReadAllBytes(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_copy")]
        public static extern bool FileCopy(string src, string dst, bool overwrite);

        [DllImport("illvm_runtime", EntryPoint = "illvm_file_move")]
        public static extern bool FileMove(string src, string dst);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_exists")]
        public static extern bool DirExists(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_create")]
        public static extern bool DirCreate(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_dir_delete")]
        public static extern bool DirDelete(string path);

        [DllImport("illvm_runtime", EntryPoint = "illvm_env_get_var")]
        public static extern string EnvGetVar(string name);

        [DllImport("illvm_runtime", EntryPoint = "illvm_env_current_dir")]
        public static extern string EnvCurrentDir();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_processor_count")]
        public static extern int ProcessorCount();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_exit")]
        public static extern void ProcessExit(int exitCode);

        [DllImport("illvm_runtime", EntryPoint = "illvm_process_run")]
        public static extern bool ProcessRun(string cmdLine, out int exitCode);

        /* 并发原语 */
        [DllImport("illvm_runtime", EntryPoint = "illvm_thread_start_action")]
        public static extern IntPtr ThreadStartAction(Action action);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_join")]
        public static extern void ThreadJoin(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_sleep")]
        public static extern void ThreadSleep(int milliseconds);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_current_thread_id")]
        public static extern int CurrentThreadId();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_create")]
        public static extern IntPtr LockCreate();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_enter")]
        public static extern void LockEnter(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_exit")]
        public static extern void LockExit(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_destroy")]
        public static extern void LockDestroy(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_increment")]
        public static extern int InterlockedIncrement(ref int location);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_decrement")]
        public static extern int InterlockedDecrement(ref int location);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_add")]
        public static extern int InterlockedAdd(ref int location, int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_exchange")]
        public static extern int InterlockedExchange(ref int location, int value);

        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_cas")]
        public static extern int InterlockedCompareExchange(ref int location, int value, int comparand);

        /* TCP 网络 */
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_listen")]
        public static extern long TcpListen(int port);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_accept")]
        public static extern long TcpAccept(long listenSock);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_connect")]
        public static extern long TcpConnect(string host, int port);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_send_bytes")]
        public static extern int TcpSendBytes(long sock, byte[] data, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_recv_bytes")]
        public static extern int TcpRecvBytes(long sock, byte[] buffer, int offset, int count);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_send_string")]
        public static extern int TcpSendString(long sock, string text);

        [DllImport("illvm_runtime", EntryPoint = "illvm_tcp_recv_string")]
        public static extern string TcpRecvString(long sock, int maxBytes);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_tcp_close")]
        public static extern void TcpClose(long sock);
    }
}
