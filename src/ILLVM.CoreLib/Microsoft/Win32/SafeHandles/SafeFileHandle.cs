using System;
using System.Runtime.InteropServices;

namespace Microsoft.Win32.SafeHandles
{
    /// <summary>表示文件或标准 IO 设备操作系统句柄的 ARC 安全包装器。</summary>
    public sealed partial class SafeFileHandle : IDisposable
    {
        private IntPtr _handle;
        private readonly bool _ownsHandle;
        private bool _closed;

        [DllImport("illvm_runtime", EntryPoint = "illvm_pal_fs_close")]
        private static extern void NativeClose(IntPtr handle);

        public SafeFileHandle() : this(IntPtr.Zero, ownsHandle: false) { }

        public SafeFileHandle(IntPtr preexistingHandle, bool ownsHandle)
        {
            _handle = preexistingHandle;
            _ownsHandle = ownsHandle;
            _closed = false;
        }

        public bool IsInvalid => (nint)_handle == (nint)0 || (nint)_handle == (nint)(-1);
        public bool IsClosed => _closed;

        public IntPtr DangerousGetHandle() => _handle;

        public void Close() => Dispose();

        public void Dispose()
        {
            if (!_closed)
            {
                _closed = true;
                if (_ownsHandle && _handle != IntPtr.Zero && (nint)_handle != (nint)(-1))
                {
                    NativeClose(_handle);
                }
                _handle = (nint)0;
            }
        }
    }
}
