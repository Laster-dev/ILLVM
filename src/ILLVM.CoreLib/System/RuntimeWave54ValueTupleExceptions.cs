#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Threading;

namespace System
{
    public partial struct ValueTuple<T1>
    {
        public bool Equals(ValueTuple<T1> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1);

        public int CompareTo(ValueTuple<T1> other)
            => Comparer<T1>.Default.Compare(Item1, other.Item1);

        public override int GetHashCode()
            => HashCode.Combine(Item1);

        public override string ToString()
            => $"({Item1})";
    }

    public partial struct ValueTuple<T1, T2>
    {
        public bool Equals(ValueTuple<T1, T2> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2);

        public int CompareTo(ValueTuple<T1, T2> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            return c != 0 ? c : Comparer<T2>.Default.Compare(Item2, other.Item2);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2);

        public override string ToString()
            => $"({Item1}, {Item2})";
    }

    public partial struct ValueTuple<T1, T2, T3>
    {
        public bool Equals(ValueTuple<T1, T2, T3> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3);

        public int CompareTo(ValueTuple<T1, T2, T3> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            return c != 0 ? c : Comparer<T3>.Default.Compare(Item3, other.Item3);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3})";
    }

    public partial struct ValueTuple<T1, T2, T3, T4>
    {
        public bool Equals(ValueTuple<T1, T2, T3, T4> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3)
            && EqualityComparer<T4>.Default.Equals(Item4, other.Item4);

        public int CompareTo(ValueTuple<T1, T2, T3, T4> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            if (c != 0) return c;
            c = Comparer<T3>.Default.Compare(Item3, other.Item3);
            return c != 0 ? c : Comparer<T4>.Default.Compare(Item4, other.Item4);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3, Item4);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3}, {Item4})";
    }

    public partial struct ValueTuple<T1, T2, T3, T4, T5>
    {
        public bool Equals(ValueTuple<T1, T2, T3, T4, T5> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3)
            && EqualityComparer<T4>.Default.Equals(Item4, other.Item4)
            && EqualityComparer<T5>.Default.Equals(Item5, other.Item5);

        public int CompareTo(ValueTuple<T1, T2, T3, T4, T5> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            if (c != 0) return c;
            c = Comparer<T3>.Default.Compare(Item3, other.Item3);
            if (c != 0) return c;
            c = Comparer<T4>.Default.Compare(Item4, other.Item4);
            return c != 0 ? c : Comparer<T5>.Default.Compare(Item5, other.Item5);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3, Item4, Item5);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3}, {Item4}, {Item5})";
    }

    public partial struct ValueTuple<T1, T2, T3, T4, T5, T6>
    {
        public bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3)
            && EqualityComparer<T4>.Default.Equals(Item4, other.Item4)
            && EqualityComparer<T5>.Default.Equals(Item5, other.Item5)
            && EqualityComparer<T6>.Default.Equals(Item6, other.Item6);

        public int CompareTo(ValueTuple<T1, T2, T3, T4, T5, T6> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            if (c != 0) return c;
            c = Comparer<T3>.Default.Compare(Item3, other.Item3);
            if (c != 0) return c;
            c = Comparer<T4>.Default.Compare(Item4, other.Item4);
            if (c != 0) return c;
            c = Comparer<T5>.Default.Compare(Item5, other.Item5);
            return c != 0 ? c : Comparer<T6>.Default.Compare(Item6, other.Item6);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3}, {Item4}, {Item5}, {Item6})";
    }

    public partial struct ValueTuple<T1, T2, T3, T4, T5, T6, T7>
    {
        public bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6, T7> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3)
            && EqualityComparer<T4>.Default.Equals(Item4, other.Item4)
            && EqualityComparer<T5>.Default.Equals(Item5, other.Item5)
            && EqualityComparer<T6>.Default.Equals(Item6, other.Item6)
            && EqualityComparer<T7>.Default.Equals(Item7, other.Item7);

        public int CompareTo(ValueTuple<T1, T2, T3, T4, T5, T6, T7> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            if (c != 0) return c;
            c = Comparer<T3>.Default.Compare(Item3, other.Item3);
            if (c != 0) return c;
            c = Comparer<T4>.Default.Compare(Item4, other.Item4);
            if (c != 0) return c;
            c = Comparer<T5>.Default.Compare(Item5, other.Item5);
            if (c != 0) return c;
            c = Comparer<T6>.Default.Compare(Item6, other.Item6);
            return c != 0 ? c : Comparer<T7>.Default.Compare(Item7, other.Item7);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6, Item7);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3}, {Item4}, {Item5}, {Item6}, {Item7})";
    }

    public partial struct ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest>
        where TRest : struct
    {
        public bool Equals(ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest> other)
            => EqualityComparer<T1>.Default.Equals(Item1, other.Item1)
            && EqualityComparer<T2>.Default.Equals(Item2, other.Item2)
            && EqualityComparer<T3>.Default.Equals(Item3, other.Item3)
            && EqualityComparer<T4>.Default.Equals(Item4, other.Item4)
            && EqualityComparer<T5>.Default.Equals(Item5, other.Item5)
            && EqualityComparer<T6>.Default.Equals(Item6, other.Item6)
            && EqualityComparer<T7>.Default.Equals(Item7, other.Item7)
            && EqualityComparer<TRest>.Default.Equals(Rest, other.Rest);

        public int CompareTo(ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest> other)
        {
            int c = Comparer<T1>.Default.Compare(Item1, other.Item1);
            if (c != 0) return c;
            c = Comparer<T2>.Default.Compare(Item2, other.Item2);
            if (c != 0) return c;
            c = Comparer<T3>.Default.Compare(Item3, other.Item3);
            if (c != 0) return c;
            c = Comparer<T4>.Default.Compare(Item4, other.Item4);
            if (c != 0) return c;
            c = Comparer<T5>.Default.Compare(Item5, other.Item5);
            if (c != 0) return c;
            c = Comparer<T6>.Default.Compare(Item6, other.Item6);
            if (c != 0) return c;
            c = Comparer<T7>.Default.Compare(Item7, other.Item7);
            return c != 0 ? c : Comparer<TRest>.Default.Compare(Rest, other.Rest);
        }

        public override int GetHashCode()
            => HashCode.Combine(Item1, Item2, Item3, Item4, Item5, Item6, Item7, Rest);

        public override string ToString()
            => $"({Item1}, {Item2}, {Item3}, {Item4}, {Item5}, {Item6}, {Item7}, {Rest})";
    }

    public partial class OperationCanceledException
    {
        private readonly CancellationToken _cancellationToken;

        public OperationCanceledException(CancellationToken cancellationToken)
            : base("The operation was canceled.")
        {
            _cancellationToken = cancellationToken;
        }

        public OperationCanceledException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public OperationCanceledException(string? message, Exception? innerException, CancellationToken cancellationToken)
            : base(message, innerException)
        {
            _cancellationToken = cancellationToken;
        }

        public OperationCanceledException(string? message, CancellationToken cancellationToken)
            : base(message)
        {
            _cancellationToken = cancellationToken;
        }

        public CancellationToken CancellationToken => _cancellationToken;
    }

    public class TypeLoadException : SystemException
    {
        private readonly string? _className = null;

        public TypeLoadException()
            : base("Failure has occurred while loading a type.")
        {
        }

        public TypeLoadException(string? message)
            : base(message)
        {
        }

        public TypeLoadException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public override string Message => base.Message;

        public string TypeName => _className ?? string.Empty;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info is null)
                throw new ArgumentNullException(nameof(info));
        }
    }

    public class MemberAccessException : SystemException
    {
        public MemberAccessException()
            : base("Cannot access member.")
        {
        }

        public MemberAccessException(string? message)
            : base(message)
        {
        }

        public MemberAccessException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class MissingMemberException : MemberAccessException
    {
        protected string? ClassName;
        protected string? MemberName;
        protected byte[]? Signature;

        public MissingMemberException()
            : base("Attempted to access a missing member.")
        {
        }

        public MissingMemberException(string? message)
            : base(message)
        {
        }

        public MissingMemberException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public MissingMemberException(string? className, string? memberName)
        {
            ClassName = className;
            MemberName = memberName;
        }

        public override string Message => base.Message;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info is null)
                throw new ArgumentNullException(nameof(info));
        }
    }

    public partial class MissingMethodException : MissingMemberException
    {
        public MissingMethodException()
            : base("Attempted to access a missing method.")
        {
        }

        public MissingMethodException(string? message)
            : base(message)
        {
        }

        public MissingMethodException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public MissingMethodException(string? className, string? methodName)
            : base(className, methodName)
        {
        }
    }

    public partial class MissingFieldException : MissingMemberException
    {
        public MissingFieldException()
            : base("Attempted to access a missing field.")
        {
        }

        public MissingFieldException(string? message)
            : base(message)
        {
        }

        public MissingFieldException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public MissingFieldException(string? className, string? fieldName)
            : base(className, fieldName)
        {
        }
    }

    public class MethodAccessException : MemberAccessException
    {
        public MethodAccessException()
            : base("Attempt to access the method failed.")
        {
        }

        public MethodAccessException(string? message)
            : base(message)
        {
        }

        public MethodAccessException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class FieldAccessException : MemberAccessException
    {
        public FieldAccessException()
            : base("Attempt to access the field failed.")
        {
        }

        public FieldAccessException(string? message)
            : base(message)
        {
        }

        public FieldAccessException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class InvalidProgramException : SystemException
    {
        public InvalidProgramException()
            : base("Common Language Runtime detected an invalid program.")
        {
        }

        public InvalidProgramException(string? message)
            : base(message)
        {
        }

        public InvalidProgramException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class InvalidTimeZoneException : Exception
    {
        public InvalidTimeZoneException()
            : base("The time zone data is invalid.")
        {
        }

        public InvalidTimeZoneException(string? message)
            : base(message)
        {
        }

        public InvalidTimeZoneException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class InsufficientExecutionStackException : SystemException
    {
        public InsufficientExecutionStackException()
            : base("Insufficient stack to continue executing the program safely.")
        {
        }

        public InsufficientExecutionStackException(string? message)
            : base(message)
        {
        }

        public InsufficientExecutionStackException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class InsufficientMemoryException : OutOfMemoryException
    {
        public InsufficientMemoryException()
            : base("Insufficient memory to continue the execution of the program.")
        {
        }

        public InsufficientMemoryException(string? message)
            : base(message)
        {
        }

        public InsufficientMemoryException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class MulticastNotSupportedException : SystemException
    {
        public MulticastNotSupportedException()
            : base("Attempted to add multiple callbacks to a delegate that does not support multicast.")
        {
        }

        public MulticastNotSupportedException(string? message)
            : base(message)
        {
        }

        public MulticastNotSupportedException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class DuplicateWaitObjectException : ArgumentException
    {
        public DuplicateWaitObjectException()
            : base("Duplicate object in argument.")
        {
        }

        public DuplicateWaitObjectException(string? message)
            : base(message)
        {
        }

        public DuplicateWaitObjectException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public DuplicateWaitObjectException(string? parameterName, string? message)
            : base(message, parameterName)
        {
        }
    }

    public class NotImplementedException : SystemException
    {
        public NotImplementedException()
            : base("The method or operation is not implemented.")
        {
        }

        public NotImplementedException(string? message)
            : base(message)
        {
        }

        public NotImplementedException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class NullReferenceException : SystemException
    {
        public NullReferenceException()
            : base("Object reference not set to an instance of an object.")
        {
        }

        public NullReferenceException(string? message)
            : base(message)
        {
        }

        public NullReferenceException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }

    public class ExecutionEngineException : SystemException
    {
        public ExecutionEngineException()
            : base("Internal error occurred.")
        {
        }

        public ExecutionEngineException(string? message)
            : base(message)
        {
        }

        public ExecutionEngineException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }
    }
}
