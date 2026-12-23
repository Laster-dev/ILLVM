// CodeAnalysisExtraAttributes.cs
#nullable enable

using System;
using System.Globalization;

namespace System.Diagnostics.CodeAnalysis
{
    [AttributeUsage(
        AttributeTargets.Parameter |
        AttributeTargets.Property |
        AttributeTargets.ReturnValue |
        AttributeTargets.Field,
        Inherited = false)]
    public sealed class ConstantExpectedAttribute : Attribute
    {
        public object? Min { get; set; }

        public object? Max { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Constructor |
        AttributeTargets.Field |
        AttributeTargets.Method |
        AttributeTargets.Property |
        AttributeTargets.Event,
        AllowMultiple = true,
        Inherited = false)]
    public sealed class DynamicDependencyAttribute : Attribute
    {
        public DynamicDependencyAttribute(string memberSignature)
        {
            MemberSignature = memberSignature;
        }

        public DynamicDependencyAttribute(string memberSignature, Type type)
        {
            MemberSignature = memberSignature;
            Type = type;
        }

        public DynamicDependencyAttribute(string memberSignature, string typeName, string assemblyName)
        {
            MemberSignature = memberSignature;
            TypeName = typeName;
            AssemblyName = assemblyName;
        }

        public DynamicDependencyAttribute(DynamicallyAccessedMemberTypes memberTypes, Type type)
        {
            MemberTypes = memberTypes;
            Type = type;
        }

        public DynamicDependencyAttribute(DynamicallyAccessedMemberTypes memberTypes, string typeName, string assemblyName)
        {
            MemberTypes = memberTypes;
            TypeName = typeName;
            AssemblyName = assemblyName;
        }

        public string? MemberSignature { get; }

        public DynamicallyAccessedMemberTypes MemberTypes { get; }

        public Type? Type { get; }

        public string? TypeName { get; }

        public string? AssemblyName { get; }

        public string? Condition { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Assembly |
        AttributeTargets.Module |
        AttributeTargets.Class |
        AttributeTargets.Struct |
        AttributeTargets.Enum |
        AttributeTargets.Constructor |
        AttributeTargets.Method |
        AttributeTargets.Property |
        AttributeTargets.Field |
        AttributeTargets.Event |
        AttributeTargets.Interface |
        AttributeTargets.Delegate,
        Inherited = false)]
    public sealed partial class ExperimentalAttribute : Attribute
    {
        public ExperimentalAttribute(string diagnosticId)
        {
            DiagnosticId = diagnosticId;
        }

        public string DiagnosticId { get; }

        public string? UrlFormat { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Property |
        AttributeTargets.Method,
        AllowMultiple = true,
        Inherited = false)]
    public sealed class FeatureGuardAttribute : Attribute
    {
        public FeatureGuardAttribute(Type featureType)
        {
            FeatureType = featureType;
        }

        public Type FeatureType { get; }
    }

    [AttributeUsage(
        AttributeTargets.Property,
        Inherited = false)]
    public sealed class FeatureSwitchDefinitionAttribute : Attribute
    {
        public FeatureSwitchDefinitionAttribute(string switchName)
        {
            SwitchName = switchName;
        }

        public string SwitchName { get; }
    }

    [AttributeUsage(
        AttributeTargets.Assembly |
        AttributeTargets.Module |
        AttributeTargets.Class |
        AttributeTargets.Struct |
        AttributeTargets.Constructor |
        AttributeTargets.Method |
        AttributeTargets.Property |
        AttributeTargets.Event |
        AttributeTargets.Interface,
        Inherited = false)]
    public sealed class RequiresAssemblyFilesAttribute : Attribute
    {
        public RequiresAssemblyFilesAttribute()
        {
        }

        public RequiresAssemblyFilesAttribute(string? message)
        {
            Message = message;
        }

        public string? Message { get; }

        public string? Url { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Class |
        AttributeTargets.Struct |
        AttributeTargets.Constructor |
        AttributeTargets.Method |
        AttributeTargets.Property |
        AttributeTargets.Event |
        AttributeTargets.Interface,
        Inherited = false)]
    public sealed partial class RequiresDynamicCodeAttribute : Attribute
    {
        public RequiresDynamicCodeAttribute(string message)
        {
            Message = message;
        }

        public string Message { get; }

        public string? Url { get; set; }
    }

    [AttributeUsage(
        AttributeTargets.Class |
        AttributeTargets.Struct |
        AttributeTargets.Constructor |
        AttributeTargets.Method |
        AttributeTargets.Property |
        AttributeTargets.Event |
        AttributeTargets.Interface,
        Inherited = false)]
    public sealed class RequiresUnsafeAttribute : Attribute
    {
    }
}

namespace System.ComponentModel
{
    [AttributeUsage(AttributeTargets.All)]
    public class DefaultValueAttribute : Attribute
    {
        private object? _value;

        public DefaultValueAttribute(Type type, string value)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (type == typeof(string))
            {
                _value = value;
            }
            else if (type == typeof(bool))
            {
                _value = bool.Parse(value);
            }
            else if (type == typeof(char))
            {
                _value = value.Length == 1 ? value[0] : char.Parse(value);
            }
            else if (type == typeof(byte))
            {
                _value = byte.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(sbyte))
            {
                _value = sbyte.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(short))
            {
                _value = short.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(ushort))
            {
                _value = ushort.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(int))
            {
                _value = int.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(uint))
            {
                _value = uint.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(long))
            {
                _value = long.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(ulong))
            {
                _value = ulong.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(float))
            {
                _value = float.Parse(value, CultureInfo.InvariantCulture);
            }
            else if (type == typeof(double))
            {
                _value = double.Parse(value, CultureInfo.InvariantCulture);
            }
            else
            {
                _value = value;
            }
        }

        public DefaultValueAttribute(char value) => _value = value;

        public DefaultValueAttribute(byte value) => _value = value;

        public DefaultValueAttribute(short value) => _value = value;

        public DefaultValueAttribute(int value) => _value = value;

        public DefaultValueAttribute(long value) => _value = value;

        public DefaultValueAttribute(float value) => _value = value;

        public DefaultValueAttribute(double value) => _value = value;

        public DefaultValueAttribute(bool value) => _value = value;

        public DefaultValueAttribute(string? value) => _value = value;

        public DefaultValueAttribute(object? value) => _value = value;

        public DefaultValueAttribute(sbyte value) => _value = value;

        public DefaultValueAttribute(ushort value) => _value = value;

        public DefaultValueAttribute(uint value) => _value = value;

        public DefaultValueAttribute(ulong value) => _value = value;

        public virtual object? Value => _value;

        protected void SetValue(object? value) => _value = value;

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            if (obj is DefaultValueAttribute other)
            {
                if (Value is null)
                {
                    return other.Value is null;
                }

                return Value.Equals(other.Value);
            }

            return false;
        }

        public override int GetHashCode() => Value?.GetHashCode() ?? 0;
    }
}
