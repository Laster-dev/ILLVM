using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System.Threading
{
    /// <summary>表示在 Thread 上执行的方法。</summary>
    public delegate void ThreadStart();

    public enum ThreadPriority
    {
        Lowest = 0,
        BelowNormal = 1,
        Normal = 2,
        AboveNormal = 3,
        Highest = 4
    }

    [Flags]
    public enum ThreadState
    {
        Running = 0,
        StopRequested = 1,
        SuspendRequested = 2,
        Background = 4,
        Unstarted = 8,
        Stopped = 16,
        WaitSleepJoin = 32,
        Suspended = 64,
        AbortRequested = 128,
        Aborted = 256
    }

    /// <summary>标准 .NET 原生操作系统线程（底层通过 Win32 CreateThread，ARC 确定性清理）。</summary>
    public sealed class Thread : IDisposable
    {
        private static int s_nextUnstartedId = 0x40000000;
        private ThreadStart _start;
        private IntPtr _handle;
        private bool _joined;
        private bool _started;
        private int _managedThreadId;
        private int _pendingThreadId;
        private string _name;
        private bool _isBackground;
        private ThreadPriority _priority = ThreadPriority.Normal;
        private ExecutionContext _capturedContext;
        private ApartmentState _apartmentState = ApartmentState.STA;
        public ApartmentState GetApartmentState() => _apartmentState;
        public void SetApartmentState(ApartmentState state) => _apartmentState = state;
        public bool TrySetApartmentState(ApartmentState state) { _apartmentState = state; return true; }

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_yield")]
        private static extern bool NativeYield();

        [DllImport("illvm_runtime", EntryPoint = "illvm_thread_start_action")]
        private static extern IntPtr NativeStartThread(ThreadStart start);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_thread_get_id")]
        private static extern int NativeGetThreadId(IntPtr hThread);

        [DllImport("illvm_runtime", EntryPoint = "illvm_thread_set_priority")]
        private static extern int NativeSetPriority(IntPtr hThread, int priority);

        [DllImport("illvm_runtime", EntryPoint = "illvm_thread_get_current_processor_id")]
        private static extern int NativeGetCurrentProcessorId();

        private Thread(int existingThreadId)
        {
            _managedThreadId = existingThreadId;
            _started = true;
            _joined = false;
        }

        public Thread(ThreadStart start)
        {
            _start = start ?? throw new ArgumentNullException("start");
        }

        public Thread(ThreadStart start, int maxStackSize) : this(start)
        {
            if (maxStackSize < 0) throw new ArgumentOutOfRangeException("maxStackSize");
        }

        /// <summary>获取当前操作系统线程 ID。</summary>
        public static int CurrentThreadId => RuntimeHelpers.CurrentThreadId();

        public static Thread CurrentThread => new Thread(CurrentThreadId);

        public int ManagedThreadId
        {
            get
            {
                int tid = Volatile.Read(ref _managedThreadId);
                if (tid != 0) return tid;
                int pending = Volatile.Read(ref _pendingThreadId);
                if (pending == 0)
                {
                    pending = Interlocked.Increment(ref s_nextUnstartedId);
                    int prev = Interlocked.CompareExchange(ref _pendingThreadId, pending, 0);
                    if (prev != 0) pending = prev;
                }
                return pending;
            }
        }
        public string Name { get => _name; set => _name = value; }
        public bool IsBackground { get => _isBackground; set => _isBackground = value; }
        public bool IsThreadPoolThread => false;
        public ThreadPriority Priority
        {
            get => _priority;
            set
            {
                _priority = value;
                if (_started && !_joined && (nint)_handle != (nint)0)
                    NativeSetPriority(_handle, (int)value);
            }
        }
        public ThreadState ThreadState => !_started ? ThreadState.Unstarted : (_joined ? ThreadState.Stopped : ThreadState.Running);

        /// <summary>指示当前线程是否处于活动状态。</summary>
        public bool IsAlive => _started && !_joined;

        /// <summary>将当前线程挂起指定的毫秒数。</summary>
        public static void Sleep(int millisecondsTimeout)
            => RuntimeHelpers.ThreadSleep(millisecondsTimeout);

        /// <summary>将当前线程挂起指定的时间间隔。</summary>
        public static void Sleep(TimeSpan timeout)
            => RuntimeHelpers.ThreadSleep((int)timeout.TotalMilliseconds);

        /// <summary>导致调用线程将执行让渡给准备好在当前处理器上运行的另一线程。</summary>
        public static bool Yield() => NativeYield();

        public static void MemoryBarrier() => Interlocked.MemoryBarrier();
        public static void SpinWait(int iterations) { for (int i = 0; i < iterations; i++) Yield(); }
        public static int GetCurrentProcessorId() => NativeGetCurrentProcessorId();
        public static void BeginCriticalRegion() { }
        public static void EndCriticalRegion() { }
        public static void BeginThreadAffinity() { }
        public static void EndThreadAffinity() { }

        public static byte VolatileRead(ref byte address) => Volatile.Read(ref address);
        public static sbyte VolatileRead(ref sbyte address) => Volatile.Read(ref address);
        public static short VolatileRead(ref short address) => Volatile.Read(ref address);
        public static ushort VolatileRead(ref ushort address) => Volatile.Read(ref address);
        public static int VolatileRead(ref int address) => Volatile.Read(ref address);
        public static uint VolatileRead(ref uint address) => Volatile.Read(ref address);
        public static long VolatileRead(ref long address) => Volatile.Read(ref address);
        public static ulong VolatileRead(ref ulong address) => Volatile.Read(ref address);
        public static float VolatileRead(ref float address) => Volatile.Read(ref address);
        public static double VolatileRead(ref double address) => Volatile.Read(ref address);
        public static IntPtr VolatileRead(ref IntPtr address) => Volatile.Read(ref address);
        public static UIntPtr VolatileRead(ref UIntPtr address) => Volatile.Read(ref address);

        public static void VolatileWrite(ref byte address, byte value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref sbyte address, sbyte value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref short address, short value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref ushort address, ushort value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref int address, int value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref uint address, uint value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref long address, long value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref ulong address, ulong value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref float address, float value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref double address, double value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref IntPtr address, IntPtr value) => Volatile.Write(ref address, value);
        public static void VolatileWrite(ref UIntPtr address, UIntPtr value) => Volatile.Write(ref address, value);

        /// <summary>启动操作系统线程执行委托。</summary>
        // 原生线程执行期间必须保持 Thread 实例存活：委托的 target 持有 this，
        // 原生线程退出时释放委托，Thread 才随最后一个引用确定销毁。
        private void RunStart()
        {
            Volatile.Write(ref _managedThreadId, CurrentThreadId);
            ExecutionContext ec = _capturedContext;
            _capturedContext = null;
            if (ec != null && !ec.IsDefault)
                ExecutionContext.RunAction(ec, () => _start());
            else
                _start();
        }

        public void Start()
        {
            _capturedContext = ExecutionContext.CaptureForFlow();
            _handle = NativeStartThread(RunStart);
            int osTid = (nint)_handle != (nint)0 ? NativeGetThreadId(_handle) : 0;
            if (osTid != 0)
                Volatile.Write(ref _managedThreadId, osTid);
            _started = true;
            _joined = false;
            if (_priority != ThreadPriority.Normal && (nint)_handle != (nint)0)
                NativeSetPriority(_handle, (int)_priority);
        }

        public void UnsafeStart() => Start();

        /// <summary>阻塞调用线程，直到此线程终止。</summary>
        public void Join()
        {
            if (_started && !_joined && (nint)_handle != (nint)0)
            {
                _joined = true;
                RuntimeHelpers.ThreadJoin(_handle);
                _handle = default(IntPtr);
            }
        }

        public bool Join(int millisecondsTimeout)
        {
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            Join();
            return true;
        }

        public bool Join(TimeSpan timeout) => Join((int)timeout.TotalMilliseconds);

        public void Dispose() => Join();
    }

    /// <summary>为多个线程共享的变量提供原子操作（与原版 .NET Interlocked 对齐）。</summary>
    public static class Interlocked
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_increment_i64")] private static extern long NativeInc64(ref long loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_decrement_i64")] private static extern long NativeDec64(ref long loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_add_i64")]       private static extern long NativeAdd64(ref long loc, long val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_exchange_i64")]  private static extern long NativeExch64(ref long loc, long val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_cas_i64")]       private static extern long NativeCas64(ref long loc, long val, long cmp);
        [DllImport("illvm_runtime", EntryPoint = "illvm_interlocked_read_i64")]      private static extern long NativeRead64(ref long loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_memory_barrier")]            private static extern void NativeBarrier();

        public static int Increment(ref int location) => RuntimeHelpers.InterlockedIncrement(ref location);
        public static uint Increment(ref uint location) => unchecked((uint)RuntimeHelpers.InterlockedIncrement(ref UnsafeAsInt32(ref location)));
        public static long Increment(ref long location) => NativeInc64(ref location);
        public static ulong Increment(ref ulong location) => unchecked((ulong)NativeInc64(ref UnsafeAsInt64(ref location)));

        public static int Decrement(ref int location) => RuntimeHelpers.InterlockedDecrement(ref location);
        public static uint Decrement(ref uint location) => unchecked((uint)RuntimeHelpers.InterlockedDecrement(ref UnsafeAsInt32(ref location)));
        public static long Decrement(ref long location) => NativeDec64(ref location);
        public static ulong Decrement(ref ulong location) => unchecked((ulong)NativeDec64(ref UnsafeAsInt64(ref location)));

        public static int Add(ref int location, int value) => RuntimeHelpers.InterlockedAdd(ref location, value);
        public static uint Add(ref uint location, uint value) => unchecked((uint)RuntimeHelpers.InterlockedAdd(ref UnsafeAsInt32(ref location), unchecked((int)value)));
        public static long Add(ref long location, long value) => NativeAdd64(ref location, value);
        public static ulong Add(ref ulong location, ulong value) => unchecked((ulong)NativeAdd64(ref UnsafeAsInt64(ref location), unchecked((long)value)));

        public static int Exchange(ref int location, int value) => RuntimeHelpers.InterlockedExchange(ref location, value);
        public static uint Exchange(ref uint location, uint value) => unchecked((uint)RuntimeHelpers.InterlockedExchange(ref UnsafeAsInt32(ref location), unchecked((int)value)));
        public static long Exchange(ref long location, long value) => NativeExch64(ref location, value);
        public static ulong Exchange(ref ulong location, ulong value) => unchecked((ulong)NativeExch64(ref UnsafeAsInt64(ref location), unchecked((long)value)));
        public static float Exchange(ref float location, float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            int prev = RuntimeHelpers.InterlockedExchange(ref UnsafeAsInt32(ref location), bits);
            return BitConverter.Int32BitsToSingle(prev);
        }
        public static double Exchange(ref double location, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            long prev = NativeExch64(ref UnsafeAsInt64(ref location), bits);
            return BitConverter.Int64BitsToDouble(prev);
        }
        public static IntPtr Exchange(ref IntPtr location, IntPtr value)
            => (IntPtr)(nint)NativeExch64(ref UnsafeAsInt64(ref location), (long)(nint)value);
        public static UIntPtr Exchange(ref UIntPtr location, UIntPtr value)
            => (UIntPtr)(nuint)unchecked((ulong)NativeExch64(ref UnsafeAsInt64(ref location), unchecked((long)(ulong)(nuint)value)));
        public static byte Exchange(ref byte location, byte value) { byte old = location; location = value; NativeBarrier(); return old; }
        public static sbyte Exchange(ref sbyte location, sbyte value) { sbyte old = location; location = value; NativeBarrier(); return old; }
        public static short Exchange(ref short location, short value) { short old = location; location = value; NativeBarrier(); return old; }
        public static ushort Exchange(ref ushort location, ushort value) { ushort old = location; location = value; NativeBarrier(); return old; }

        private static readonly Lock s_refLock = new Lock();
        public static T Exchange<T>(ref T location, T value) where T : class
        {
            s_refLock.Enter();
            try { T old = location; location = value; return old; }
            finally { s_refLock.Exit(); }
        }
        public static T CompareExchange<T>(ref T location, T value, T comparand) where T : class
        {
            s_refLock.Enter();
            try
            {
                T old = location;
                if (ReferenceEquals(old, comparand)) location = value;
                return old;
            }
            finally { s_refLock.Exit(); }
        }

        public static int CompareExchange(ref int location, int value, int comparand) => RuntimeHelpers.InterlockedCompareExchange(ref location, value, comparand);
        public static uint CompareExchange(ref uint location, uint value, uint comparand)
            => unchecked((uint)RuntimeHelpers.InterlockedCompareExchange(ref UnsafeAsInt32(ref location), unchecked((int)value), unchecked((int)comparand)));
        public static long CompareExchange(ref long location, long value, long comparand) => NativeCas64(ref location, value, comparand);
        public static ulong CompareExchange(ref ulong location, ulong value, ulong comparand)
            => unchecked((ulong)NativeCas64(ref UnsafeAsInt64(ref location), unchecked((long)value), unchecked((long)comparand)));
        public static float CompareExchange(ref float location, float value, float comparand)
        {
            int prev = RuntimeHelpers.InterlockedCompareExchange(ref UnsafeAsInt32(ref location), BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(comparand));
            return BitConverter.Int32BitsToSingle(prev);
        }
        public static double CompareExchange(ref double location, double value, double comparand)
        {
            long prev = NativeCas64(ref UnsafeAsInt64(ref location), BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(comparand));
            return BitConverter.Int64BitsToDouble(prev);
        }
        public static IntPtr CompareExchange(ref IntPtr location, IntPtr value, IntPtr comparand)
            => (IntPtr)(nint)NativeCas64(ref UnsafeAsInt64(ref location), (long)(nint)value, (long)(nint)comparand);
        public static UIntPtr CompareExchange(ref UIntPtr location, UIntPtr value, UIntPtr comparand)
            => (UIntPtr)(nuint)unchecked((ulong)NativeCas64(ref UnsafeAsInt64(ref location), unchecked((long)(ulong)(nuint)value), unchecked((long)(ulong)(nuint)comparand)));
        public static byte CompareExchange(ref byte location, byte value, byte comparand) { byte old = location; if (old == comparand) location = value; NativeBarrier(); return old; }
        public static sbyte CompareExchange(ref sbyte location, sbyte value, sbyte comparand) { sbyte old = location; if (old == comparand) location = value; NativeBarrier(); return old; }
        public static short CompareExchange(ref short location, short value, short comparand) { short old = location; if (old == comparand) location = value; NativeBarrier(); return old; }
        public static ushort CompareExchange(ref ushort location, ushort value, ushort comparand) { ushort old = location; if (old == comparand) location = value; NativeBarrier(); return old; }

        public static int And(ref int location, int value)
        {
            int cur = location;
            while (true)
            {
                int prev = CompareExchange(ref location, cur & value, cur);
                if (prev == cur) return prev;
                cur = prev;
            }
        }
        public static uint And(ref uint location, uint value) => unchecked((uint)And(ref UnsafeAsInt32(ref location), unchecked((int)value)));
        public static long And(ref long location, long value)
        {
            long cur = Read(ref location);
            while (true)
            {
                long prev = CompareExchange(ref location, cur & value, cur);
                if (prev == cur) return prev;
                cur = prev;
            }
        }
        public static ulong And(ref ulong location, ulong value) => unchecked((ulong)And(ref UnsafeAsInt64(ref location), unchecked((long)value)));

        public static int Or(ref int location, int value)
        {
            int cur = location;
            while (true)
            {
                int prev = CompareExchange(ref location, cur | value, cur);
                if (prev == cur) return prev;
                cur = prev;
            }
        }
        public static uint Or(ref uint location, uint value) => unchecked((uint)Or(ref UnsafeAsInt32(ref location), unchecked((int)value)));
        public static long Or(ref long location, long value)
        {
            long cur = Read(ref location);
            while (true)
            {
                long prev = CompareExchange(ref location, cur | value, cur);
                if (prev == cur) return prev;
                cur = prev;
            }
        }
        public static ulong Or(ref ulong location, ulong value) => unchecked((ulong)Or(ref UnsafeAsInt64(ref location), unchecked((long)value)));

        public static long Read(ref long location) => NativeRead64(ref location);
        public static ulong Read(ref ulong location) => unchecked((ulong)NativeRead64(ref UnsafeAsInt64(ref location)));
        public static void MemoryBarrier() => NativeBarrier();
        public static void MemoryBarrierProcessWide() => NativeBarrier();

        private static unsafe ref int UnsafeAsInt32(ref uint loc) { fixed (uint* p = &loc) return ref *(int*)p; }
        private static unsafe ref int UnsafeAsInt32(ref float loc) { fixed (float* p = &loc) return ref *(int*)p; }
        private static unsafe ref long UnsafeAsInt64(ref ulong loc) { fixed (ulong* p = &loc) return ref *(long*)p; }
        private static unsafe ref long UnsafeAsInt64(ref double loc) { fixed (double* p = &loc) return ref *(long*)p; }
        private static unsafe ref long UnsafeAsInt64(ref IntPtr loc) { fixed (IntPtr* p = &loc) return ref *(long*)p; }
        private static unsafe ref long UnsafeAsInt64(ref UIntPtr loc) { fixed (UIntPtr* p = &loc) return ref *(long*)p; }
    }

    /// <summary>包含具有 Acquire/Release 内存屏障语义的易失性读写方法。</summary>
    public static class Volatile
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_read_i32")]   private static extern int NativeRead32(ref int loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_write_i32")]  private static extern void NativeWrite32(ref int loc, int val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_read_i64")]   private static extern long NativeRead64(ref long loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_write_i64")]  private static extern void NativeWrite64(ref long loc, long val);
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_read_bool")]  private static extern bool NativeReadBool(ref bool loc);
        [DllImport("illvm_runtime", EntryPoint = "illvm_volatile_write_bool")] private static extern void NativeWriteBool(ref bool loc, bool val);

        public static int Read(ref readonly int location) => NativeRead32(ref Runtime.CompilerServices.Unsafe.AsRef(in location));
        public static void Write(ref int location, int value) => NativeWrite32(ref location, value);
        public static long Read(ref readonly long location) => NativeRead64(ref Runtime.CompilerServices.Unsafe.AsRef(in location));
        public static void Write(ref long location, long value) => NativeWrite64(ref location, value);
        public static bool Read(ref readonly bool location) => NativeReadBool(ref Runtime.CompilerServices.Unsafe.AsRef(in location));
        public static void Write(ref bool location, bool value) => NativeWriteBool(ref location, value);
        public static byte Read(ref byte location) { byte v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref byte location, byte value) { Interlocked.MemoryBarrier(); location = value; }
        public static sbyte Read(ref sbyte location) { sbyte v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref sbyte location, sbyte value) { Interlocked.MemoryBarrier(); location = value; }
        public static short Read(ref short location) { short v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref short location, short value) { Interlocked.MemoryBarrier(); location = value; }
        public static ushort Read(ref ushort location) { ushort v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref ushort location, ushort value) { Interlocked.MemoryBarrier(); location = value; }
        public static uint Read(ref uint location) { uint v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref uint location, uint value) { Interlocked.MemoryBarrier(); location = value; }
        public static ulong Read(ref ulong location) { ulong v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref ulong location, ulong value) { Interlocked.MemoryBarrier(); location = value; }
        public static float Read(ref float location) { float v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref float location, float value) { Interlocked.MemoryBarrier(); location = value; }
        public static double Read(ref double location) { double v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref double location, double value) { Interlocked.MemoryBarrier(); location = value; }
        public static IntPtr Read(ref IntPtr location) { IntPtr v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref IntPtr location, IntPtr value) { Interlocked.MemoryBarrier(); location = value; }
        public static UIntPtr Read(ref UIntPtr location) { UIntPtr v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write(ref UIntPtr location, UIntPtr value) { Interlocked.MemoryBarrier(); location = value; }
        public static T Read<T>(ref T location) where T : class { T v = location; Interlocked.MemoryBarrier(); return v; }
        public static void Write<T>(ref T location, T value) where T : class { Interlocked.MemoryBarrier(); location = value; }
        public static void ReadBarrier() => Interlocked.MemoryBarrier();
        public static void WriteBarrier() => Interlocked.MemoryBarrier();
    }

    /// <summary>为基于自旋的等待提供支持。</summary>
    public struct SpinWait
    {
        private int _count;

        public int Count => _count;
        public bool NextSpinWillYield => _count >= 10;

        public void SpinOnce() => SpinOnce(20);

        public void SpinOnce(int sleep1Threshold)
        {
            if (sleep1Threshold < -1) throw new ArgumentOutOfRangeException("sleep1Threshold");
            if (NextSpinWillYield)
            {
                if (sleep1Threshold >= 0 && _count >= sleep1Threshold)
                    Thread.Sleep(1);
                else
                    Thread.Yield();
            }
            _count++;
        }

        public void Reset() => _count = 0;

        public static void SpinUntil(Func<bool> condition) => SpinUntil(condition, -1);

        public static bool SpinUntil(Func<bool> condition, TimeSpan timeout)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
                throw new ArgumentOutOfRangeException("timeout");
            return SpinUntil(condition, (int)totalMs);
        }

        public static bool SpinUntil(Func<bool> condition, int millisecondsTimeout)
        {
            if (condition == null) throw new ArgumentNullException("condition");
            if (millisecondsTimeout < -1) throw new ArgumentOutOfRangeException("millisecondsTimeout");
            if (condition()) return true;
            if (millisecondsTimeout == 0) return false;

            SpinWait sw = default;
            long deadline = millisecondsTimeout < 0 ? long.MaxValue : (Environment.TickCount64 + millisecondsTimeout);
            while (true)
            {
                sw.SpinOnce();
                if (condition()) return true;
                if (millisecondsTimeout >= 0 && Environment.TickCount64 >= deadline) return false;
            }
        }
    }

    /// <summary>
    /// 标准 .NET 9+ 轻量级互斥锁（底层为 Win32 SRWLOCK），支持 using (lk.EnterScope()) RAII 作用域自动解锁。
    /// </summary>
    public sealed class Lock : IDisposable
    {
        private IntPtr _handle;
        private int _ownerThreadId;
        private int _recursionCount;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_try_enter")]
        private static extern bool NativeTryEnter(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_wait")]
        private static extern bool NativeWait(IntPtr handle, int timeoutMs);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_pulse")]
        private static extern void NativePulse(IntPtr handle);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_lock_pulse_all")]
        private static extern void NativePulseAll(IntPtr handle);

        public Lock()
        {
            _handle = RuntimeHelpers.LockCreate();
        }

        public bool IsHeldByCurrentThread => Volatile.Read(ref _ownerThreadId) == Thread.CurrentThreadId;

        public void Enter()
        {
            int tid = Thread.CurrentThreadId;
            if (Volatile.Read(ref _ownerThreadId) == tid)
            {
                _recursionCount++;
                return;
            }
            RuntimeHelpers.LockEnter(_handle);
            _recursionCount = 1;
            Volatile.Write(ref _ownerThreadId, tid);
        }

        public bool TryEnter()
        {
            int tid = Thread.CurrentThreadId;
            if (Volatile.Read(ref _ownerThreadId) == tid)
            {
                _recursionCount++;
                return true;
            }
            if (!NativeTryEnter(_handle)) return false;
            _recursionCount = 1;
            Volatile.Write(ref _ownerThreadId, tid);
            return true;
        }

        public bool TryEnter(int millisecondsTimeout)
        {
            if (TryEnter()) return true;
            if (millisecondsTimeout == 0) return false;
            if (millisecondsTimeout < 0)
            {
                Enter();
                return true;
            }
            long deadline = Environment.TickCount64 + millisecondsTimeout;
            SpinWait sw = default;
            while (Environment.TickCount64 < deadline)
            {
                sw.SpinOnce(10);
                if (TryEnter()) return true;
            }
            return false;
        }

        public bool TryEnter(TimeSpan timeout) => TryEnter((int)timeout.TotalMilliseconds);

        public void Exit()
        {
            if (--_recursionCount > 0) return;
            Volatile.Write(ref _ownerThreadId, 0);
            RuntimeHelpers.LockExit(_handle);
        }

        internal bool Wait(int millisecondsTimeout)
        {
            int tid = Thread.CurrentThreadId;
            if (Volatile.Read(ref _ownerThreadId) != tid)
                throw new InvalidOperationException("Object synchronization method was called from an unsynchronized block of code.");
            int savedRec = _recursionCount;
            _recursionCount = 0;
            Volatile.Write(ref _ownerThreadId, 0);
            bool signaled = NativeWait(_handle, millisecondsTimeout);
            _recursionCount = savedRec;
            Volatile.Write(ref _ownerThreadId, tid);
            return signaled;
        }

        internal void Pulse()
        {
            if (Volatile.Read(ref _ownerThreadId) != Thread.CurrentThreadId)
                throw new InvalidOperationException("Object synchronization method was called from an unsynchronized block of code.");
            NativePulse(_handle);
        }

        internal void PulseAll()
        {
            if (Volatile.Read(ref _ownerThreadId) != Thread.CurrentThreadId)
                throw new InvalidOperationException("Object synchronization method was called from an unsynchronized block of code.");
            NativePulseAll(_handle);
        }

        /// <summary>获取锁并返回 RAII 作用域，配合 using 语句在离开作用域时确定性解锁。</summary>
        public Scope EnterScope()
        {
            Enter();
            return new Scope(this);
        }

        ~Lock() => Dispose();

        public void Dispose()
        {
            RuntimeHelpers.LockDestroy(_handle);
            _handle = default(IntPtr);
        }

        public sealed class Scope : IDisposable
        {
            private Lock _owner;
            private bool _released;

            public Scope(Lock owner) { _owner = owner; }

            public void Dispose()
            {
                if (!_released && _owner != null)
                {
                    _released = true;
                    _owner.Exit();
                }
            }
        }
    }
}
