#nullable enable

using System.Threading;

namespace System.Runtime.InteropServices.WindowsRuntime
{
    public enum RoInitType
    {
        SingleThreaded = 0,
        MultiThreaded = 1
    }

    /// <summary>
    /// 零 CRT WinRT 互操作层（基于 Windows combase.dll：RoInitialize / RoActivateInstance / RoGetActivationFactory / HSTRING）。
    /// </summary>
    public static unsafe class WindowsRuntimeMarshal
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_init")]
        private static extern int NativeRoInit(int initType);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_uninit")]
        private static extern void NativeRoUninit();

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_hstring_create")]
        private static extern int NativeHStringCreate(char* chars, int len, out IntPtr hstr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_hstring_delete")]
        private static extern int NativeHStringDelete(IntPtr hstr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_hstring_buffer")]
        private static extern char* NativeHStringBuffer(IntPtr hstr, out int len);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_get_activation_factory")]
        private static extern int NativeGetActivationFactory(IntPtr hstrClassId, ref Guid iid, out IntPtr factory);

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_winrt_activate_instance")]
        private static extern int NativeActivateInstance(IntPtr hstrClassId, out IntPtr instance);

        public static int Initialize(RoInitType initType = RoInitType.MultiThreaded)
            => NativeRoInit((int)initType);

        public static void Uninitialize()
            => NativeRoUninit();

        public static IntPtr StringToHString(string? s)
        {
            if (string.IsNullOrEmpty(s)) return IntPtr.Zero;
            fixed (char* p = s)
            {
                int hr = NativeHStringCreate(p, s!.Length, out IntPtr hstr);
                Marshal.ThrowExceptionForHR(hr);
                return hstr;
            }
        }

        public static string PtrToStringHString(IntPtr hstr)
        {
            if (hstr == IntPtr.Zero) return string.Empty;
            char* buf = NativeHStringBuffer(hstr, out int len);
            if (buf == null || len <= 0) return string.Empty;
            return new string(buf, 0, len);
        }

        public static void FreeHString(IntPtr hstr)
        {
            if (hstr != IntPtr.Zero)
                NativeHStringDelete(hstr);
        }

        public static IntPtr GetActivationFactory(string activatableClassId, Guid iid)
        {
            ArgumentException.ThrowIfNullOrEmpty(activatableClassId);
            IntPtr hstr = StringToHString(activatableClassId);
            try
            {
                int hr = NativeGetActivationFactory(hstr, ref iid, out IntPtr factory);
                Marshal.ThrowExceptionForHR(hr);
                return factory;
            }
            finally
            {
                FreeHString(hstr);
            }
        }

        public static IntPtr ActivateInstance(string activatableClassId)
        {
            ArgumentException.ThrowIfNullOrEmpty(activatableClassId);
            IntPtr hstr = StringToHString(activatableClassId);
            try
            {
                int hr = NativeActivateInstance(hstr, out IntPtr instance);
                Marshal.ThrowExceptionForHR(hr);
                return instance;
            }
            finally
            {
                FreeHString(hstr);
            }
        }
    }

    /// <summary>RAII 托管 WinRT HSTRING 句柄（确定性 Dispose，零泄漏）。</summary>
    public sealed class HStringHandle : IDisposable
    {
        private IntPtr _handle;

        public HStringHandle(string? value)
        {
            _handle = WindowsRuntimeMarshal.StringToHString(value);
        }

        public IntPtr DangerousGetHandle() => _handle;

        public override string ToString() => WindowsRuntimeMarshal.PtrToStringHString(_handle);

        public void Dispose()
        {
            IntPtr h = Interlocked.Exchange(ref _handle, IntPtr.Zero);
            if (h != IntPtr.Zero)
                WindowsRuntimeMarshal.FreeHString(h);
        }
    }
}
