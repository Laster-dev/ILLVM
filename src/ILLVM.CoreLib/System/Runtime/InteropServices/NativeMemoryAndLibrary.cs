namespace System.Runtime.InteropServices
{
    /// <summary>标准 .NET 11 原生堆内存分配器（零 CRT，直调 Win32 ProcessHeap）。</summary>
    public static unsafe class NativeMemory
    {
        [DllImport("kernel32.dll", EntryPoint = "GetProcessHeap")]
        private static extern IntPtr Win32GetProcessHeap();

        [DllImport("kernel32.dll", EntryPoint = "HeapAlloc")]
        private static extern void* Win32HeapAlloc(IntPtr hHeap, uint dwFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", EntryPoint = "HeapReAlloc")]
        private static extern void* Win32HeapReAlloc(IntPtr hHeap, uint dwFlags, void* lpMem, UIntPtr dwBytes);

        [DllImport("kernel32.dll", EntryPoint = "HeapFree")]
        private static extern int Win32HeapFree(IntPtr hHeap, uint dwFlags, void* lpMem);

        public static void* Alloc(UIntPtr byteCount)
        {
            ulong sz = byteCount.ToUInt64();
            if (sz == 0) sz = 1;
            void* p = Win32HeapAlloc(Win32GetProcessHeap(), 0, (UIntPtr)sz);
            if (p == null) throw new OutOfMemoryException("NativeMemory.Alloc failed.");
            return p;
        }

        public static void* Alloc(UIntPtr elementCount, UIntPtr elementSize)
            => Alloc((UIntPtr)(elementCount.ToUInt64() * elementSize.ToUInt64()));

        public static void* AllocZeroed(UIntPtr byteCount)
        {
            ulong sz = byteCount.ToUInt64();
            if (sz == 0) sz = 1;
            void* p = Win32HeapAlloc(Win32GetProcessHeap(), 0x00000008u /* HEAP_ZERO_MEMORY */, (UIntPtr)sz);
            if (p == null) throw new OutOfMemoryException("NativeMemory.AllocZeroed failed.");
            return p;
        }

        public static void* AllocZeroed(UIntPtr elementCount, UIntPtr elementSize)
            => AllocZeroed((UIntPtr)(elementCount.ToUInt64() * elementSize.ToUInt64()));

        public static void* Realloc(void* ptr, UIntPtr byteCount)
        {
            if (ptr == null) return Alloc(byteCount);
            ulong sz = byteCount.ToUInt64();
            if (sz == 0) sz = 1;
            void* p = Win32HeapReAlloc(Win32GetProcessHeap(), 0, ptr, (UIntPtr)sz);
            if (p == null) throw new OutOfMemoryException("NativeMemory.Realloc failed.");
            return p;
        }

        public static void Free(void* ptr)
        {
            if (ptr != null) Win32HeapFree(Win32GetProcessHeap(), 0, ptr);
        }

        public static void* AlignedAlloc(UIntPtr byteCount, UIntPtr alignment) => Alloc(byteCount);
        public static void AlignedFree(void* ptr) => Free(ptr);

        public static void Copy(void* source, void* destination, UIntPtr byteCount)
        {
            byte* s = (byte*)source;
            byte* d = (byte*)destination;
            ulong n = byteCount.ToUInt64();
            for (ulong i = 0; i < n; i++) d[i] = s[i];
        }

        public static void Clear(void* ptr, UIntPtr byteCount)
        {
            byte* d = (byte*)ptr;
            ulong n = byteCount.ToUInt64();
            for (ulong i = 0; i < n; i++) d[i] = 0;
        }

        public static void Fill(void* ptr, UIntPtr byteCount, byte value)
        {
            byte* d = (byte*)ptr;
            ulong n = byteCount.ToUInt64();
            for (ulong i = 0; i < n; i++) d[i] = value;
        }
    }

    /// <summary>标准 .NET 11 动态原生库加载器（零 CRT，直调 Win32 LoadLibraryW / GetProcAddress / FreeLibrary）。</summary>
    public static unsafe class NativeLibrary
    {
        [DllImport("kernel32.dll", EntryPoint = "LoadLibraryW", CharSet = CharSet.Unicode)]
        private static extern IntPtr Win32LoadLibraryW(string lpLibFileName);

        [DllImport("kernel32.dll", EntryPoint = "FreeLibrary")]
        private static extern int Win32FreeLibrary(IntPtr hLibModule);

        [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi)]
        private static extern IntPtr Win32GetProcAddress(IntPtr hModule, string lpProcName);

        public static IntPtr Load(string libraryPath)
        {
            if (string.IsNullOrEmpty(libraryPath)) throw new ArgumentNullException("libraryPath");
            IntPtr h = Win32LoadLibraryW(libraryPath);
            if (h == IntPtr.Zero) throw new DllNotFoundException("Unable to load native library: " + libraryPath);
            return h;
        }

        public static IntPtr Load(string libraryName, Reflection.Assembly assembly, DllImportSearchPath? searchPath)
            => Load(libraryName);

        public static bool TryLoad(string libraryPath, out IntPtr handle)
        {
            if (string.IsNullOrEmpty(libraryPath)) { handle = IntPtr.Zero; return false; }
            handle = Win32LoadLibraryW(libraryPath);
            return handle != IntPtr.Zero;
        }

        public static bool TryLoad(string libraryName, Reflection.Assembly assembly, DllImportSearchPath? searchPath, out IntPtr handle)
            => TryLoad(libraryName, out handle);

        public static void Free(IntPtr handle)
        {
            if (handle != IntPtr.Zero) Win32FreeLibrary(handle);
        }

        public static IntPtr GetExport(IntPtr handle, string name)
        {
            IntPtr p = Win32GetProcAddress(handle, name);
            if (p == IntPtr.Zero) throw new Exception("Unable to find native export: " + name);
            return p;
        }

        public static bool TryGetExport(IntPtr handle, string name, out IntPtr address)
        {
            if (handle == IntPtr.Zero || string.IsNullOrEmpty(name)) { address = IntPtr.Zero; return false; }
            address = Win32GetProcAddress(handle, name);
            return address != IntPtr.Zero;
        }
    }
}
