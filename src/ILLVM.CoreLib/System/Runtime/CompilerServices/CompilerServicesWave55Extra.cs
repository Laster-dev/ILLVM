#nullable enable

using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Threading;

namespace System.Runtime.CompilerServices
{
    // Note: MethodImplOptions enum already exists in CoreLib; add Async = 8192 there.

    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class AccessedThroughPropertyAttribute : Attribute
    {
        public AccessedThroughPropertyAttribute(string propertyName)
        {
            PropertyName = propertyName;
        }

        public string PropertyName { get; }
    }

    public sealed class CallConvSwift
    {
        public CallConvSwift() { }
    }

    [Flags]
    public enum CompilationRelaxations
    {
        NoStringInterning = 8,
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Module | AttributeTargets.Struct)]
    public class CompilationRelaxationsAttribute : Attribute
    {
        public CompilationRelaxationsAttribute(CompilationRelaxations relaxation)
        {
            CompilationRelaxations = (int)relaxation;
        }

        public CompilationRelaxationsAttribute(int relaxation)
        {
            CompilationRelaxations = relaxation;
        }

        public int CompilationRelaxations { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Enum | AttributeTargets.Struct, Inherited = false)]
    public sealed class CompilerGlobalScopeAttribute : Attribute
    {
        public CompilerGlobalScopeAttribute() { }
    }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = false, Inherited = false)]
    public sealed class CompilerLoweringPreserveAttribute : Attribute
    {
        public CompilerLoweringPreserveAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false, Inherited = false)]
    public sealed class DisablePrivateReflectionAttribute : Attribute
    {
        public DisablePrivateReflectionAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DiscardableAttribute : Attribute
    {
        public DiscardableAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class FixedAddressValueTypeAttribute : Attribute
    {
        public FixedAddressValueTypeAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Struct, Inherited = false)]
    public sealed class IsByRefLikeAttribute : Attribute
    {
        public IsByRefLikeAttribute() { }
    }

    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    public sealed class IsReadOnlyAttribute : Attribute
    {
        public IsReadOnlyAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Struct, Inherited = false)]
    public sealed class IsUnmanagedAttribute : Attribute
    {
        public IsUnmanagedAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class PreserveBaseOverridesAttribute : Attribute
    {
        public PreserveBaseOverridesAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
    public sealed class RequiresLocationAttribute : Attribute
    {
        public RequiresLocationAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
    public sealed class ScopedRefAttribute : Attribute
    {
        public ScopedRefAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Delegate, Inherited = false)]
    public sealed class SpecialNameAttribute : Attribute
    {
        public SpecialNameAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Assembly, Inherited = false)]
    public sealed class StringFreezingAttribute : Attribute
    {
        public StringFreezingAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface | AttributeTargets.Constructor | AttributeTargets.Method, Inherited = false)]
    public sealed class SuppressIldasmAttribute : Attribute
    {
        public SuppressIldasmAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = false)]
    public sealed class UnionAttribute : Attribute
    {
        public UnionAttribute() { }
    }

    public readonly struct ConfiguredAsyncDisposable
    {
        internal ConfiguredAsyncDisposable(IAsyncDisposable source, bool continueOnCapturedContext)
        {
            _source = source;
            _continueOnCapturedContext = continueOnCapturedContext;
        }

        private readonly IAsyncDisposable? _source;
        private readonly bool _continueOnCapturedContext;

        public ConfiguredValueTaskAwaitable DisposeAsync()
        {
            if (_source is null)
            {
                return default;
            }
            return _source.DisposeAsync().ConfigureAwait(_continueOnCapturedContext);
        }
    }

    public readonly struct ConfiguredCancelableAsyncEnumerable<T>
    {
        internal ConfiguredCancelableAsyncEnumerable(
            IAsyncEnumerable<T> enumerable,
            CancellationToken cancellationToken,
            bool continueOnCapturedContext)
        {
            _enumerable = enumerable;
            _cancellationToken = cancellationToken;
            _continueOnCapturedContext = continueOnCapturedContext;
        }

        private readonly IAsyncEnumerable<T> _enumerable;
        private readonly CancellationToken _cancellationToken;
        private readonly bool _continueOnCapturedContext;

        public ConfiguredCancelableAsyncEnumerable<T> ConfigureAwait(bool continueOnCapturedContext)
            => new(_enumerable, _cancellationToken, continueOnCapturedContext);

        public ConfiguredCancelableAsyncEnumerable<T> WithCancellation(CancellationToken cancellationToken)
            => new(_enumerable, cancellationToken, _continueOnCapturedContext);

        public Enumerator GetAsyncEnumerator()
            => new(_enumerable.GetAsyncEnumerator(_cancellationToken), _continueOnCapturedContext);

        public readonly struct Enumerator
        {
            internal Enumerator(IAsyncEnumerator<T> enumerator, bool continueOnCapturedContext)
            {
                _enumerator = enumerator;
                _continueOnCapturedContext = continueOnCapturedContext;
            }

            private readonly IAsyncEnumerator<T> _enumerator;
            private readonly bool _continueOnCapturedContext;

            public T Current => _enumerator.Current;

            public ConfiguredValueTaskAwaitable<bool> MoveNextAsync()
                => _enumerator.MoveNextAsync().ConfigureAwait(_continueOnCapturedContext);

            public ConfiguredValueTaskAwaitable DisposeAsync()
                => _enumerator.DisposeAsync().ConfigureAwait(_continueOnCapturedContext);
        }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter, Inherited = false)]
    public abstract class CustomConstantAttribute : Attribute
    {
        protected CustomConstantAttribute() { }

        public abstract object? Value { get; }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter, Inherited = false)]
    public sealed class DateTimeConstantAttribute : CustomConstantAttribute
    {
        private readonly DateTime _date;

        public DateTimeConstantAttribute(long ticks)
        {
            _date = new DateTime(ticks);
        }

        public override object Value => _date;
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Parameter, Inherited = false)]
    public sealed class DecimalConstantAttribute : Attribute
    {
        private readonly decimal _dec;

        public DecimalConstantAttribute(byte scale, byte sign, uint hi, uint mid, uint low)
        {
            _dec = new decimal((int)low, (int)mid, (int)hi, sign != 0, scale);
        }

        public DecimalConstantAttribute(byte scale, byte sign, int hi, int mid, int low)
        {
            _dec = new decimal(low, mid, hi, sign != 0, scale);
        }

        public decimal Value => _dec;
    }

    public enum LoadHint
    {
        Default = 0,
        Always = 1,
        Sometimes = 2,
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false, Inherited = false)]
    public sealed class DefaultDependencyAttribute : Attribute
    {
        public DefaultDependencyAttribute(LoadHint loadHint)
        {
            LoadHint = loadHint;
        }

        public LoadHint LoadHint { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class DependencyAttribute : Attribute
    {
        public DependencyAttribute(string dependentAssembly, LoadHint loadHint)
        {
            DependentAssembly = dependentAssembly;
            LoadHint = loadHint;
        }

        public string DependentAssembly { get; }
        public LoadHint LoadHint { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface | AttributeTargets.Delegate, Inherited = false)]
    public sealed class ExtensionMarkerAttribute : Attribute
    {
        public ExtensionMarkerAttribute(string name)
        {
            Name = name;
        }

        public ExtensionMarkerAttribute(string name, object? _)
        {
            Name = name;
        }

        public string Name { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class IsClosedTypeAttribute : Attribute
    {
        public IsClosedTypeAttribute() { }

        public Type[]? DerivedTypes { get; set; }
    }

    public interface IStrongBox
    {
        object? Value { get; set; }
    }

    public class StrongBox<T> : IStrongBox
    {
        public T? Value;

        public StrongBox() { }

        public StrongBox(T? value)
        {
            Value = value;
        }

        object? IStrongBox.Value
        {
            get => Value;
            set => Value = (T?)value;
        }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class IteratorStateMachineAttribute : StateMachineAttribute
    {
        public IteratorStateMachineAttribute(Type stateMachineType)
            : base(stateMachineType)
        {
        }
    }

    public interface ITuple
    {
        int Length { get; }
        object? this[int index] { get; }
    }

    public interface IUnion
    {
        object? Value { get; }
    }

    [AttributeUsage(AttributeTargets.Module, AllowMultiple = false, Inherited = false)]
    public sealed class MemorySafetyRulesAttribute : Attribute
    {
        public MemorySafetyRulesAttribute(int version)
        {
            Version = version;
        }

        public int Version { get; }
    }

    [AttributeUsage(AttributeTargets.Module, AllowMultiple = false, Inherited = false)]
    public sealed class RefSafetyRulesAttribute : Attribute
    {
        public RefSafetyRulesAttribute(int version)
        {
            Version = version;
        }

        public int Version { get; }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Parameter | AttributeTargets.ReturnValue | AttributeTargets.GenericParameter, Inherited = false)]
    public sealed class NullableAttribute : Attribute
    {
        public readonly byte[] NullableFlags;

        public NullableAttribute(byte flag)
        {
            NullableFlags = new[] { flag };
        }

        public NullableAttribute(byte[] flags)
        {
            NullableFlags = flags;
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Interface | AttributeTargets.Delegate, Inherited = false)]
    public sealed class NullableContextAttribute : Attribute
    {
        public readonly byte Flag;

        public NullableContextAttribute(byte flag)
        {
            Flag = flag;
        }
    }

    [AttributeUsage(AttributeTargets.Module, Inherited = false)]
    public sealed class NullablePublicOnlyAttribute : Attribute
    {
        public readonly bool IncludesInternals;

        public NullablePublicOnlyAttribute(bool includesInternals)
        {
            IncludesInternals = includesInternals;
        }
    }

    [AttributeUsage(AttributeTargets.Assembly, Inherited = false)]
    public sealed class ReferenceAssemblyAttribute : Attribute
    {
        public ReferenceAssemblyAttribute() { }

        public ReferenceAssemblyAttribute(string? description)
        {
            Description = description;
        }

        public string? Description { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, Inherited = false)]
    public sealed class RuntimeCompatibilityAttribute : Attribute
    {
        public RuntimeCompatibilityAttribute() { }

        public bool WrapNonExceptionThrows { get; set; }
    }

    public static partial class RuntimeFeature
    {
        public const string ByRefLikeGenerics = nameof(ByRefLikeGenerics);

        public static bool IsMultithreadingSupported => true;

        public static bool IsSupported(string feature) => feature switch
        {
            ByRefLikeGenerics => true,
            _ => false,
        };
    }

    public sealed class RuntimeWrappedException : Exception
    {
        private readonly object _wrappedException;

        public RuntimeWrappedException(object thrownObject)
            : base("An object that does not derive from System.Exception has been wrapped in a RuntimeWrappedException.")
        {
            _wrappedException = thrownObject;
        }

        public object WrappedException => _wrappedException;

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            throw new PlatformNotSupportedException();
        }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface | AttributeTargets.Delegate, Inherited = false, AllowMultiple = false)]
    public sealed class TypeForwardedFromAttribute : Attribute
    {
        public TypeForwardedFromAttribute(string assemblyFullName)
        {
            AssemblyFullName = assemblyFullName;
        }

        public string AssemblyFullName { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
    public sealed class TypeForwardedToAttribute : Attribute
    {
        public TypeForwardedToAttribute(Type destination)
        {
            Destination = destination;
        }

        public Type Destination { get; }
    }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class UnsafeAccessorAttribute : Attribute
    {
        public UnsafeAccessorAttribute(UnsafeAccessorKind kind)
        {
            Kind = kind;
        }

        public UnsafeAccessorKind Kind { get; }

        public string? Name { get; set; }
    }

    [AttributeUsage(AttributeTargets.GenericParameter, AllowMultiple = false, Inherited = false)]
    public sealed class UnsafeAccessorTypeAttribute : Attribute
    {
        public UnsafeAccessorTypeAttribute(string typeName)
        {
            TypeName = typeName;
        }

        public string TypeName { get; }
    }
}

namespace System.Runtime.Versioning
{
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
    public sealed class ComponentGuaranteesAttribute : Attribute
    {
        public ComponentGuaranteesAttribute(ComponentGuaranteesOptions guarantees)
        {
            Guarantees = guarantees;
        }

        public ComponentGuaranteesOptions Guarantees { get; }
    }

    public abstract class OSPlatformAttribute : Attribute
    {
        private protected OSPlatformAttribute(string platformName)
        {
            PlatformName = platformName;
        }

        public string PlatformName { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
    public sealed class SupportedOSPlatformAttribute : OSPlatformAttribute
    {
        public SupportedOSPlatformAttribute(string platformName)
            : base(platformName)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true, Inherited = false)]
    public sealed class SupportedOSPlatformGuardAttribute : OSPlatformAttribute
    {
        public SupportedOSPlatformGuardAttribute(string platformName)
            : base(platformName)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
    public sealed class UnsupportedOSPlatformAttribute : OSPlatformAttribute
    {
        public UnsupportedOSPlatformAttribute(string platformName)
            : base(platformName)
        {
        }

        public UnsupportedOSPlatformAttribute(string platformName, string? message)
            : base(platformName)
        {
            Message = message;
        }

        public string? Message { get; }
    }

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = true, Inherited = false)]
    public sealed class UnsupportedOSPlatformGuardAttribute : OSPlatformAttribute
    {
        public UnsupportedOSPlatformGuardAttribute(string platformName)
            : base(platformName)
        {
        }
    }

    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class ResourceConsumptionAttribute : Attribute
    {
        public ResourceConsumptionAttribute(ResourceScope resourceScope)
        {
            ResourceScope = resourceScope;
            ConsumptionScope = resourceScope;
        }

        public ResourceConsumptionAttribute(ResourceScope resourceScope, ResourceScope consumptionScope)
        {
            ResourceScope = resourceScope;
            ConsumptionScope = consumptionScope;
        }

        public ResourceScope ResourceScope { get; }
        public ResourceScope ConsumptionScope { get; }
    }

    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, Inherited = false)]
    public sealed class ResourceExposureAttribute : Attribute
    {
        public ResourceExposureAttribute(ResourceScope exposureLevel)
        {
            ResourceExposureLevel = exposureLevel;
        }

        public ResourceScope ResourceExposureLevel { get; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false, Inherited = false)]
    public sealed class TargetFrameworkAttribute : Attribute
    {
        public TargetFrameworkAttribute(string frameworkName)
        {
            FrameworkName = frameworkName;
        }

        public string FrameworkName { get; }
        public string? FrameworkDisplayName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false, Inherited = false)]
    public sealed class TargetPlatformAttribute : OSPlatformAttribute
    {
        public TargetPlatformAttribute(string platformName)
            : base(platformName)
        {
        }
    }

    public static class VersioningHelper
    {
        public static string MakeVersionSafeName(string? name, ResourceScope from, ResourceScope to)
            => MakeVersionSafeName(name, from, to, null);

        public static string MakeVersionSafeName(string? name, ResourceScope from, ResourceScope to, Type? type)
            => name ?? string.Empty;
    }
}

namespace System.Runtime.Serialization
{
    public interface IDeserializationCallback
    {
        void OnDeserialization(object? sender);
    }

    public interface IObjectReference
    {
        object GetRealObject(StreamingContext context);
    }

    public interface ISafeSerializationData
    {
        void CompleteDeserialization(object deserialized);
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class OnDeserializedAttribute : Attribute
    {
        public OnDeserializedAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class OnDeserializingAttribute : Attribute
    {
        public OnDeserializingAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class OnSerializedAttribute : Attribute
    {
        public OnSerializedAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class OnSerializingAttribute : Attribute
    {
        public OnSerializingAttribute() { }
    }

    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class OptionalFieldAttribute : Attribute
    {
        public OptionalFieldAttribute() { }

        public int VersionAdded { get; set; }
    }

    public sealed class SafeSerializationEventArgs : EventArgs
    {
        private readonly StreamingContext _streamingContext;
        private readonly List<object> _serializedStates = new();

        internal SafeSerializationEventArgs(StreamingContext streamingContext)
        {
            _streamingContext = streamingContext;
        }

        public StreamingContext StreamingContext => _streamingContext;

        public void AddSerializedState(ISafeSerializationData serializedState)
        {
            if (serializedState is null)
            {
                throw new ArgumentNullException(nameof(serializedState));
            }
            _serializedStates.Add(serializedState);
        }
    }
}

namespace System.Diagnostics.CodeAnalysis
{
    public sealed partial class ExperimentalAttribute : Attribute
    {
        public string? Message { get; set; }
    }

    public sealed partial class RequiresDynamicCodeAttribute : Attribute
    {
        public bool ExcludeStatics { get; set; }
    }

    public sealed partial class RequiresUnreferencedCodeAttribute : Attribute
    {
        public bool ExcludeStatics { get; set; }
    }

    public sealed partial class StringSyntaxAttribute : Attribute
    {
        public const string CSharp = nameof(CSharp);
        public const string FSharp = nameof(FSharp);
        public const string VisualBasic = nameof(VisualBasic);
    }
}
