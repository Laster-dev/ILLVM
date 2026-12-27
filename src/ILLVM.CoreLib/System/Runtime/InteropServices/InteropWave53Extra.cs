#nullable enable
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace System.Runtime.InteropServices
{
    public static partial class MemoryMarshal
    {
        public static IEnumerable<T> ToEnumerable<T>(ReadOnlyMemory<T> memory)
        {
            for (int i = 0; i < memory.Length; i++)
            {
                yield return memory.Span[i];
            }
        }

        public static Memory<T> AsMemory<T>(ReadOnlyMemory<T> memory) =>
            Unsafe.As<ReadOnlyMemory<T>, Memory<T>>(ref memory);

        public static Memory<T> CreateFromPinnedArray<T>(T[]? array, int start, int length)
        {
            if (array is null)
            {
                if (start != 0 || length != 0)
                {
                    ThrowArgumentOutOfRange();
                }

                return default;
            }

            if ((uint)start > (uint)array.Length || (uint)length > (uint)(array.Length - start))
            {
                ThrowArgumentOutOfRange();
            }

            return new Memory<T>(array, start, length);
        }

        public static unsafe ReadOnlySpan<byte> CreateReadOnlySpanFromNullTerminated(byte* value)
        {
            if (value is null)
            {
                return default;
            }

            int length = 0;
            while (value[length] != 0)
            {
                length++;
            }

            return new ReadOnlySpan<byte>(value, length);
        }

        public static unsafe ReadOnlySpan<char> CreateReadOnlySpanFromNullTerminated(char* value)
        {
            if (value is null)
            {
                return default;
            }

            int length = 0;
            while (value[length] != '\0')
            {
                length++;
            }

            return new ReadOnlySpan<char>(value, length);
        }

        public static ref readonly T AsRef<T>(ReadOnlySpan<byte> span) where T : struct
        {
            if (Unsafe.SizeOf<T>() > span.Length)
            {
                ThrowArgumentOutOfRange();
            }

            return ref Unsafe.As<byte, T>(ref Unsafe.AsRef(in span.GetPinnableReference()));
        }

        public static ref T AsRef<T>(Span<byte> span) where T : struct
        {
            if (Unsafe.SizeOf<T>() > span.Length)
            {
                ThrowArgumentOutOfRange();
            }

            return ref Unsafe.As<byte, T>(ref span.GetPinnableReference());
        }

        public static bool TryGetArray<T>(ReadOnlyMemory<T> memory, out ArraySegment<T> segment)
        {
            T[] array;
            int start;
            int length;
            if (memory.TryGetArray(out array, out start, out length))
            {
                segment = new ArraySegment<T>(array, start, length);
                return true;
            }
            segment = default;
            return false;
        }

        public static bool TryGetMemoryManager<T, TManager>(
            ReadOnlyMemory<T> memory,
            [NotNullWhen(true)] out TManager? manager)
            where TManager : MemoryManager<T>
        {
            manager = null;
            return false;
        }

        public static bool TryGetMemoryManager<T, TManager>(
            ReadOnlyMemory<T> memory,
            [NotNullWhen(true)] out TManager? manager,
            out int start,
            out int length)
            where TManager : MemoryManager<T>
        {
            manager = null;
            start = 0;
            length = 0;
            return false;
        }

        public static bool TryGetString(
            ReadOnlyMemory<char> memory,
            [NotNullWhen(true)] out string? text,
            out int start,
            out int length)
        {
            text = null;
            start = 0;
            length = 0;
            return false;
        }

        public static ref byte GetArrayDataReference(Array array)
        {
            if (array is null)
            {
                throw new ArgumentNullException(nameof(array));
            }

            return ref Unsafe.NullRef<byte>();
        }

        [DoesNotReturn]
        private static void ThrowArgumentOutOfRange() => throw new ArgumentOutOfRangeException();
    }

    public class ExternalException : SystemException
    {
        private readonly int _errorCode;

        public ExternalException()
            : base()
        {
            HResult = unchecked((int)0x80004005);
        }

        public ExternalException(string? message)
            : base(message)
        {
            HResult = unchecked((int)0x80004005);
        }

        public ExternalException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = unchecked((int)0x80004005);
        }

        public ExternalException(string? message, int errorCode)
            : base(message)
        {
            _errorCode = errorCode;
            HResult = errorCode;
        }

        public virtual int ErrorCode => _errorCode;

        public override string ToString()
        {
            string message = Message;
            string s = GetType().ToString();
            if (!string.IsNullOrEmpty(message))
            {
                s = s + ": " + message;
            }

            s = s + " (0x" + ErrorCode.ToString("X8") + ")";

            if (InnerException is not null)
            {
                s = s + " ---> " + InnerException.ToString();
            }

            string? stackTrace = StackTrace;
            if (!string.IsNullOrEmpty(stackTrace))
            {
                s = s + Environment.NewLine + stackTrace;
            }

            return s;
        }
    }
}

namespace System.Runtime.InteropServices.Marshalling
{
    public static class SpanMarshaller<T, TUnmanagedElement>
        where TUnmanagedElement : unmanaged
    {
        public static ReadOnlySpan<T> GetManagedValuesSource(Span<T> managed) => managed;

        public static unsafe ReadOnlySpan<TUnmanagedElement> GetUnmanagedValuesSource(
            TUnmanagedElement* unmanaged,
            int numOfElements) =>
            new ReadOnlySpan<TUnmanagedElement>(unmanaged, numOfElements);

        public static unsafe Span<T> AllocateContainerForManagedElements(
            TUnmanagedElement* unmanaged,
            int numOfElements)
        {
            if (unmanaged is null)
                return default;

            return new T[numOfElements];
        }

        public static Span<T> GetManagedValuesDestination(Span<T> managed) => managed;

        public static unsafe Span<TUnmanagedElement> GetUnmanagedValuesDestination(
            TUnmanagedElement* unmanaged,
            int numOfElements) =>
            new Span<TUnmanagedElement>(unmanaged, numOfElements);

        public static unsafe TUnmanagedElement* AllocateContainerForUnmanagedElements(
            Span<T> managed,
            out int numOfElements)
        {
            if (managed.IsEmpty)
            {
                numOfElements = 0;
                return null;
            }

            numOfElements = managed.Length;
            return (TUnmanagedElement*)NativeMemory.Alloc((UIntPtr)(uint)numOfElements, (UIntPtr)(uint)sizeof(TUnmanagedElement));
        }

        public static unsafe void Free(TUnmanagedElement* unmanaged) =>
            NativeMemory.Free(unmanaged);
    }
}

namespace System.Diagnostics
{
    public static class Debugger
    {
        public static readonly string? DefaultCategory = null;

        public static bool IsAttached => false;

        public static bool IsLogging() => false;

        public static bool Launch() => false;

        public static void Break()
        {
        }

        public static void BreakForUserUnhandledException(Exception? exception)
        {
        }

        public static void Log(int level, string? category, string? message)
        {
        }

        public static void NotifyOfCrossThreadDependency()
        {
        }
    }
}

namespace System.Runtime.Versioning
{
    [Flags]
    public enum ResourceScope
    {
        None = 0,
        Machine = 1,
        Process = 2,
        AppDomain = 4,
        Library = 8,
        Private = 16,
        Assembly = 32,
    }
}
