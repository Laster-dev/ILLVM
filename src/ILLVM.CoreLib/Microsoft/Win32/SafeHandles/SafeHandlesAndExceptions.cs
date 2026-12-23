// SafeHandlesAndExceptions.cs
#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace System.Runtime.InteropServices
{
    public abstract partial class SafeHandle : IDisposable
    {
        protected IntPtr handle;
        private readonly bool _ownsHandle;
        private bool _disposed;

        protected SafeHandle(IntPtr invalidHandleValue, bool ownsHandle)
        {
            handle = invalidHandleValue;
            _ownsHandle = ownsHandle;
        }

        public bool IsClosed => _disposed;
        public abstract bool IsInvalid { get; }
        public IntPtr DangerousGetHandle() => handle;
        protected void SetHandle(IntPtr handle) => this.handle = handle;
        public void SetHandleAsInvalid() => _disposed = true;
        protected abstract bool ReleaseHandle();

        public void Close() => Dispose();
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;
                if (_ownsHandle && !IsInvalid)
                {
                    ReleaseHandle();
                }
            }
        }
    }
}
namespace Microsoft.Win32.SafeHandles
{
    public abstract class SafeHandleZeroOrMinusOneIsInvalid : SafeHandle
    {
        protected SafeHandleZeroOrMinusOneIsInvalid(bool ownsHandle)
            : base(IntPtr.Zero, ownsHandle)
        {
        }

        public override bool IsInvalid => handle == IntPtr.Zero || handle == new IntPtr(-1);
    }

    public abstract class SafeHandleMinusOneIsInvalid : SafeHandle
    {
        protected SafeHandleMinusOneIsInvalid(bool ownsHandle)
            : base(new IntPtr(-1), ownsHandle)
        {
        }

        public override bool IsInvalid => handle == new IntPtr(-1);
    }

    public sealed class SafeWaitHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeWaitHandle()
            : base(ownsHandle: true)
        {
        }

        public SafeWaitHandle(IntPtr existingHandle, bool ownsHandle)
            : base(ownsHandle)
        {
            SetHandle(existingHandle);
        }

        protected override bool ReleaseHandle()
        {
            return true;
        }
    }

    public abstract class CriticalHandleZeroOrMinusOneIsInvalid : IDisposable
    {
        private IntPtr _handle;
        private bool _disposed;

        protected CriticalHandleZeroOrMinusOneIsInvalid()
        {
            _handle = IntPtr.Zero;
        }

        public IntPtr DangerousGetHandle() => _handle;

        protected void SetHandle(IntPtr handle) => _handle = handle;

        public bool IsClosed => _disposed;

        public bool IsInvalid => _handle == IntPtr.Zero || _handle == new IntPtr(-1);

        public void Close() => Dispose();

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (!IsInvalid)
            {
                ReleaseHandle();
                _handle = IntPtr.Zero;
            }
        }

        protected abstract bool ReleaseHandle();

        ~CriticalHandleZeroOrMinusOneIsInvalid()
        {
            Dispose(disposing: false);
        }
    }

    public abstract class CriticalHandleMinusOneIsInvalid : IDisposable
    {
        private IntPtr _handle;
        private bool _disposed;

        protected CriticalHandleMinusOneIsInvalid()
        {
            _handle = new IntPtr(-1);
        }

        public IntPtr DangerousGetHandle() => _handle;

        protected void SetHandle(IntPtr handle) => _handle = handle;

        public bool IsClosed => _disposed;

        public bool IsInvalid => _handle == new IntPtr(-1);

        public void Close() => Dispose();

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (!IsInvalid)
            {
                ReleaseHandle();
                _handle = new IntPtr(-1);
            }
        }

        protected abstract bool ReleaseHandle();

        ~CriticalHandleMinusOneIsInvalid()
        {
            Dispose(disposing: false);
        }
    }
}


namespace System.Collections.Generic
{
    public static class KeyValuePair
    {
        public static KeyValuePair<TKey, TValue> Create<TKey, TValue>(TKey key, TValue value)
        {
            return new KeyValuePair<TKey, TValue>(key, value);
        }
    }
}

namespace System
{
    public class ApplicationException : Exception
    {
        public ApplicationException()
        {
        }

        public ApplicationException(string? message)
            : base(message)
        {
        }

        public ApplicationException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class ArithmeticException : SystemException
    {
        public ArithmeticException()
        {
        }

        public ArithmeticException(string? message)
            : base(message)
        {
        }

        public ArithmeticException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class ArrayTypeMismatchException : SystemException
    {
        public ArrayTypeMismatchException()
        {
        }

        public ArrayTypeMismatchException(string? message)
            : base(message)
        {
        }

        public ArrayTypeMismatchException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class ContextMarshalException : SystemException
    {
        public ContextMarshalException()
        {
        }

        public ContextMarshalException(string? message)
            : base(message)
        {
        }

        public ContextMarshalException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class AppDomainUnloadedException : SystemException
    {
        public AppDomainUnloadedException()
        {
        }

        public AppDomainUnloadedException(string? message)
            : base(message)
        {
        }

        public AppDomainUnloadedException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class CannotUnloadAppDomainException : SystemException
    {
        public CannotUnloadAppDomainException()
        {
        }

        public CannotUnloadAppDomainException(string? message)
            : base(message)
        {
        }

        public CannotUnloadAppDomainException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public partial class BadImageFormatException : SystemException
    {
        private readonly string? _fileName;
        private readonly string? _fusionLog = null;

        public BadImageFormatException()
        {
        }

        public BadImageFormatException(string? message)
            : base(message)
        {
        }

        public BadImageFormatException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public BadImageFormatException(string? message, string? fileName)
            : base(message)
        {
            _fileName = fileName;
        }

        public BadImageFormatException(string? message, string? fileName, Exception? innerException)
            : base(message, innerException)
        {
            _fileName = fileName;
        }

        public string? FileName => _fileName;

        public string? FusionLog => _fusionLog;
    }

    public partial class AggregateException : Exception
    {
        private readonly Exception[] _innerExceptions;

        public AggregateException()
            : base("One or more errors occurred.")
        {
            _innerExceptions = Array.Empty<Exception>();
        }

        public AggregateException(params Exception[] innerExceptions)
            : this("One or more errors occurred.", innerExceptions)
        {
        }

        public AggregateException(IEnumerable<Exception> innerExceptions)
            : this("One or more errors occurred.", innerExceptions)
        {
        }

        public AggregateException(string? message, params Exception[] innerExceptions)
            : base(message)
        {
            ArgumentNullException.ThrowIfNull(innerExceptions);
            _innerExceptions = CopyExceptions(innerExceptions);
        }

        public AggregateException(string? message, IEnumerable<Exception> innerExceptions)
            : base(message)
        {
            ArgumentNullException.ThrowIfNull(innerExceptions);
            _innerExceptions = CopyExceptions(innerExceptions);
        }

        public AggregateException(string? message, IList<Exception> innerExceptions)
            : base(message)
        {
            ArgumentNullException.ThrowIfNull(innerExceptions);
            Exception[] copy = new Exception[innerExceptions.Count];
            for (int i = 0; i < innerExceptions.Count; i++)
            {
                copy[i] = innerExceptions[i] ?? throw new ArgumentException("Element cannot be null.", nameof(innerExceptions));
            }

            _innerExceptions = copy;
        }

        public System.Collections.ObjectModel.ReadOnlyCollection<Exception> InnerExceptions => new System.Collections.ObjectModel.ReadOnlyCollection<Exception>(_innerExceptions);

        public override Exception GetBaseException()
        {
            Exception current = this;
            while (current is AggregateException agg && agg._innerExceptions.Length == 1)
            {
                current = agg._innerExceptions[0].GetBaseException();
            }

            return current;
        }

        public AggregateException Flatten()
        {
            List<Exception> flattened = new List<Exception>();
            Queue<AggregateException> queue = new Queue<AggregateException>();
            queue.Enqueue(this);

            while (queue.Count > 0)
            {
                AggregateException current = queue.Dequeue();
                foreach (Exception ex in current._innerExceptions)
                {
                    if (ex is AggregateException nested)
                    {
                        queue.Enqueue(nested);
                    }
                    else
                    {
                        flattened.Add(ex);
                    }
                }
            }

            return new AggregateException(Message, flattened);
        }

        public void Handle(Func<Exception, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            List<Exception>? unhandled = null;
            for (int i = 0; i < _innerExceptions.Length; i++)
            {
                Exception ex = _innerExceptions[i];
                if (!predicate(ex))
                {
                    unhandled ??= new List<Exception>();
                    unhandled.Add(ex);
                }
            }

            if (unhandled is not null)
            {
                throw new AggregateException(Message, unhandled);
            }
        }

        private static Exception[] CopyExceptions(IEnumerable<Exception> source)
        {
            List<Exception> list = new List<Exception>();
            foreach (Exception ex in source)
            {
                if (ex is null)
                {
                    throw new ArgumentException("Element cannot be null.", nameof(source));
                }

                list.Add(ex);
            }

            return list.ToArray();
        }
    }
}
