using System.Runtime.CompilerServices;
using System.Text;

namespace System.Runtime.InteropServices
{
    public enum Architecture
    {
        X86 = 0,
        X64 = 1,
        Arm = 2,
        Arm64 = 3,
        Wasm = 4,
        S390x = 5,
        LoongArch64 = 6,
        Armv6 = 7,
        Ppc64le = 8,
        RiscV64 = 9
    }

    public readonly struct OSPlatform : IEquatable<OSPlatform>
    {
        private readonly string _osPlatform;
        private OSPlatform(string osPlatform) { _osPlatform = osPlatform; }

        public static OSPlatform FreeBSD { get; } = new OSPlatform("FREEBSD");
        public static OSPlatform Linux { get; } = new OSPlatform("LINUX");
        public static OSPlatform OSX { get; } = new OSPlatform("OSX");
        public static OSPlatform Windows { get; } = new OSPlatform("WINDOWS");

        public static OSPlatform Create(string osPlatform)
        {
            if (string.IsNullOrEmpty(osPlatform)) throw new ArgumentException("osPlatform");
            return new OSPlatform(osPlatform);
        }

        public bool Equals(OSPlatform other) => string.Equals(_osPlatform, other._osPlatform, StringComparison.Ordinal);
        public override bool Equals(object obj) => false;
        public override int GetHashCode() => _osPlatform != null ? _osPlatform.GetHashCode() : 0;
        public override string ToString() => _osPlatform ?? string.Empty;
        public static bool operator ==(OSPlatform left, OSPlatform right) => left.Equals(right);
        public static bool operator !=(OSPlatform left, OSPlatform right) => !left.Equals(right);
    }

    public static class RuntimeInformation
    {
        public static Architecture OSArchitecture => Architecture.X64;
        public static Architecture ProcessArchitecture => Architecture.X64;
        public static string OSDescription =>
            OperatingSystem.IsLinux() ? "Linux" :
            OperatingSystem.IsMacOS() ? "macOS" :
            "Microsoft Windows (x64)";
        public static string FrameworkDescription => "ILLVM Native AOT (.NET 11 CoreLib)";
        public static string RuntimeIdentifier =>
            OperatingSystem.IsLinux() ? "linux-x64" :
            OperatingSystem.IsMacOS() ? "osx-arm64" :
            "win-x64";

        public static bool IsOSPlatform(OSPlatform osPlatform)
        {
            if (OperatingSystem.IsWindows()) return osPlatform == OSPlatform.Windows;
            if (OperatingSystem.IsLinux()) return osPlatform == OSPlatform.Linux;
            if (OperatingSystem.IsMacOS()) return osPlatform == OSPlatform.OSX;
            return false;
        }
    }

    /// <summary>
    /// 标准 .NET 11 原生内存与互操作封送工具类（零 CRT，底层直调 Win32 ProcessHeap）。
    /// </summary>
    public static unsafe partial class Marshal
    {
        [DllImport("kernel32.dll", EntryPoint = "GetProcessHeap")]
        private static extern IntPtr Win32GetProcessHeap();

        [DllImport("kernel32.dll", EntryPoint = "HeapAlloc")]
        private static extern void* Win32HeapAlloc(IntPtr hHeap, uint dwFlags, UIntPtr dwBytes);

        [DllImport("kernel32.dll", EntryPoint = "HeapFree")]
        private static extern int Win32HeapFree(IntPtr hHeap, uint dwFlags, void* lpMem);

        [DllImport("kernel32.dll", EntryPoint = "GetLastError")]
        private static extern int Win32GetLastError();

        [DllImport("kernel32.dll", EntryPoint = "SetLastError")]
        private static extern void Win32SetLastError(int dwErrCode);

        public static int GetLastSystemError() => Win32GetLastError();
        public static void SetLastSystemError(int error) => Win32SetLastError(error);
        public static int GetLastPInvokeError() => Win32GetLastError();
        public static void SetLastPInvokeError(int error) => Win32SetLastError(error);
        public static int GetLastWin32Error() => Win32GetLastError();

        public static void ThrowExceptionForHR(int errorCode)
        {
            if (errorCode < 0)
                throw GetExceptionForHR(errorCode);
        }

        public static IntPtr AllocHGlobal(int cb) => AllocHGlobal((IntPtr)cb);

        public static IntPtr AllocHGlobal(IntPtr cb)
        {
            long bytes = cb.ToInt64();
            if (bytes < 0) throw new ArgumentOutOfRangeException("cb");
            if (bytes == 0) bytes = 1;
            void* p = Win32HeapAlloc(Win32GetProcessHeap(), 0, (UIntPtr)(ulong)bytes);
            if (p == null) throw new OutOfMemoryException("HeapAlloc failed.");
            return (IntPtr)p;
        }

        public static void FreeHGlobal(IntPtr hglobal)
        {
            void* p = hglobal.ToPointer();
            if (p != null) Win32HeapFree(Win32GetProcessHeap(), 0, p);
        }

        public static IntPtr AllocCoTaskMem(int cb)
        {
            if (cb < 0) throw new ArgumentOutOfRangeException("cb");
            void* p = NativeCoTaskMemAlloc((UIntPtr)(ulong)(cb == 0 ? 1 : cb));
            if (p == null) throw new OutOfMemoryException("CoTaskMemAlloc failed.");
            return (IntPtr)p;
        }

        public static IntPtr ReAllocCoTaskMem(IntPtr pv, int cb)
        {
            if (cb < 0) throw new ArgumentOutOfRangeException("cb");
            void* p = NativeCoTaskMemRealloc(pv.ToPointer(), (UIntPtr)(ulong)(cb == 0 ? 1 : cb));
            if (p == null) throw new OutOfMemoryException("CoTaskMemRealloc failed.");
            return (IntPtr)p;
        }

        public static void FreeCoTaskMem(IntPtr ptr)
        {
            void* p = ptr.ToPointer();
            if (p != null) NativeCoTaskMemFree(p);
        }

        public static void ZeroFreeCoTaskMemUTF8(IntPtr s)
        {
            byte* p = (byte*)s.ToPointer();
            if (p == null) return;
            while (*p != 0) { *p = 0; p++; }
            FreeCoTaskMem(s);
        }

        public static void ZeroFreeCoTaskMemAnsi(IntPtr s) => ZeroFreeCoTaskMemUTF8(s);

        public static void ZeroFreeGlobalAllocAnsi(IntPtr s) => ZeroFreeCoTaskMemUTF8(s);

        public static IntPtr StringToCoTaskMemUTF8(string s)
        {
            if (s == null) return IntPtr.Zero;
            byte[] utf8 = Encoding.UTF8.GetBytes(s);
            IntPtr mem = AllocCoTaskMem(utf8.Length + 1);
            byte* dst = (byte*)mem.ToPointer();
            for (int i = 0; i < utf8.Length; i++) dst[i] = utf8[i];
            dst[utf8.Length] = 0;
            return mem;
        }

        public static IntPtr StringToHGlobalAnsi(string s) => StringToCoTaskMemUTF8(s);
        public static IntPtr StringToCoTaskMemAnsi(string s) => StringToCoTaskMemUTF8(s);

        public static IntPtr StringToHGlobalUni(string s)
        {
            if (s == null) return IntPtr.Zero;
            IntPtr mem = AllocHGlobal((s.Length + 1) * 2);
            char* dst = (char*)mem.ToPointer();
            for (int i = 0; i < s.Length; i++) dst[i] = s[i];
            dst[s.Length] = '\0';
            return mem;
        }
        public static IntPtr StringToCoTaskMemUni(string s) => StringToHGlobalUni(s);

        public static string PtrToStringUTF8(IntPtr ptr)
        {
            byte* p = (byte*)ptr.ToPointer();
            if (p == null) return null;
            int len = 0;
            while (p[len] != 0) len++;
            if (len == 0) return string.Empty;
            byte[] buf = new byte[len];
            for (int i = 0; i < len; i++) buf[i] = p[i];
            return Encoding.UTF8.GetString(buf);
        }

        public static string PtrToStringUTF8(IntPtr ptr, int byteLen)
        {
            byte* p = (byte*)ptr.ToPointer();
            if (p == null) return null;
            if (byteLen <= 0) return string.Empty;
            byte[] buf = new byte[byteLen];
            for (int i = 0; i < byteLen; i++) buf[i] = p[i];
            return Encoding.UTF8.GetString(buf);
        }

        public static string PtrToStringAnsi(IntPtr ptr) => PtrToStringUTF8(ptr);
        public static string PtrToStringAnsi(IntPtr ptr, int len) => PtrToStringUTF8(ptr, len);

        public static string PtrToStringUni(IntPtr ptr)
        {
            char* p = (char*)ptr.ToPointer();
            if (p == null) return null;
            return new string(p);
        }

        public static string PtrToStringUni(IntPtr ptr, int len)
        {
            char* p = (char*)ptr.ToPointer();
            if (p == null) return null;
            return new string(p, 0, len);
        }

        public static void Copy(IntPtr source, byte[] destination, int startIndex, int length)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            byte* src = (byte*)source.ToPointer();
            for (int i = 0; i < length; i++) destination[startIndex + i] = src[i];
        }

        public static void Copy(byte[] source, int startIndex, IntPtr destination, int length)
        {
            if (source == null) throw new ArgumentNullException("source");
            byte* dst = (byte*)destination.ToPointer();
            for (int i = 0; i < length; i++) dst[i] = source[startIndex + i];
        }

        public static void Copy(IntPtr source, int[] destination, int startIndex, int length)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            int* src = (int*)source.ToPointer();
            for (int i = 0; i < length; i++) destination[startIndex + i] = src[i];
        }

        public static void Copy(int[] source, int startIndex, IntPtr destination, int length)
        {
            if (source == null) throw new ArgumentNullException("source");
            int* dst = (int*)destination.ToPointer();
            for (int i = 0; i < length; i++) dst[i] = source[startIndex + i];
        }

        public static void Copy(IntPtr source, float[] destination, int startIndex, int length)
        {
            if (destination == null) throw new ArgumentNullException("destination");
            float* src = (float*)source.ToPointer();
            for (int i = 0; i < length; i++) destination[startIndex + i] = src[i];
        }

        public static void Copy(float[] source, int startIndex, IntPtr destination, int length)
        {
            if (source == null) throw new ArgumentNullException("source");
            float* dst = (float*)destination.ToPointer();
            for (int i = 0; i < length; i++) dst[i] = source[startIndex + i];
        }

        public static byte ReadByte(IntPtr ptr, int ofs = 0) => *((byte*)ptr.ToPointer() + ofs);
        public static short ReadInt16(IntPtr ptr, int ofs = 0) => *(short*)((byte*)ptr.ToPointer() + ofs);
        public static int ReadInt32(IntPtr ptr, int ofs = 0) => *(int*)((byte*)ptr.ToPointer() + ofs);
        public static long ReadInt64(IntPtr ptr, int ofs = 0) => *(long*)((byte*)ptr.ToPointer() + ofs);
        public static IntPtr ReadIntPtr(IntPtr ptr, int ofs = 0) => *(IntPtr*)((byte*)ptr.ToPointer() + ofs);

        public static void WriteByte(IntPtr ptr, byte val) => *(byte*)ptr.ToPointer() = val;
        public static void WriteByte(IntPtr ptr, int ofs, byte val) => *((byte*)ptr.ToPointer() + ofs) = val;
        public static void WriteInt16(IntPtr ptr, short val) => *(short*)ptr.ToPointer() = val;
        public static void WriteInt16(IntPtr ptr, int ofs, short val) => *(short*)((byte*)ptr.ToPointer() + ofs) = val;
        public static void WriteInt32(IntPtr ptr, int val) => *(int*)ptr.ToPointer() = val;
        public static void WriteInt32(IntPtr ptr, int ofs, int val) => *(int*)((byte*)ptr.ToPointer() + ofs) = val;
        public static void WriteInt64(IntPtr ptr, long val) => *(long*)ptr.ToPointer() = val;
        public static void WriteInt64(IntPtr ptr, int ofs, long val) => *(long*)((byte*)ptr.ToPointer() + ofs) = val;
        public static void WriteIntPtr(IntPtr ptr, IntPtr val) => *(IntPtr*)ptr.ToPointer() = val;
        public static void WriteIntPtr(IntPtr ptr, int ofs, IntPtr val) => *(IntPtr*)((byte*)ptr.ToPointer() + ofs) = val;

        public static int SizeOf<T>() where T : unmanaged => sizeof(T);
        public static int SizeOf<T>(T structure) where T : unmanaged => sizeof(T);
        public static T PtrToStructure<T>(IntPtr ptr) where T : unmanaged => *(T*)ptr.ToPointer();
        public static void StructureToPtr<T>(T structure, IntPtr ptr, bool fDeleteOld) where T : unmanaged => *(T*)ptr.ToPointer() = structure;

        public static IntPtr GetFunctionPointerForDelegate<TDelegate>(TDelegate d) => IntPtr.Zero;
        public static TDelegate GetDelegateForFunctionPointer<TDelegate>(IntPtr ptr) => default;
    }
}
