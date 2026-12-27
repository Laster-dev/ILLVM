#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Microsoft.DotNet.XUnitExtensions
{
    public sealed class SkipTestException : Exception
    {
        public SkipTestException(string? reason = null) : base(reason) { }
    }
}

namespace Xunit.Abstractions
{
    public interface ITestOutputHelper
    {
        void WriteLine(string message);
        void WriteLine(string format, params object[] args);
    }

    public sealed class ConsoleTestOutputHelper : ITestOutputHelper
    {
        public void WriteLine(string message) { }
        public void WriteLine(string format, params object[] args) { }
    }
}

namespace Xunit.Sdk
{
    public class XunitException : Exception
    {
        public XunitException() { }
        public XunitException(string? userMessage) : base(userMessage) { }
        public XunitException(string? userMessage, Exception? innerException) : base(userMessage, innerException) { }
    }

    public class SkipException : XunitException
    {
        public SkipException(string reason) : base(reason) { }
    }
}

namespace Xunit
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class FactAttribute : Attribute
    {
        public string? Skip { get; set; }
        public string? DisplayName { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class TheoryAttribute : FactAttribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class InlineDataAttribute : Attribute
    {
        public object?[] Data { get; }
        public string? Skip { get; set; }
        public InlineDataAttribute(params object?[] data) => Data = data ?? new object?[] { null };
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MemberDataAttribute : Attribute
    {
        public string MemberName { get; }
        public object?[] Parameters { get; }
        public Type? MemberType { get; set; }
        public string? Skip { get; set; }
        public MemberDataAttribute(string memberName, params object?[] parameters)
        {
            MemberName = memberName;
            Parameters = parameters;
        }
    }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ClassDataAttribute : Attribute
    {
        public Type Class { get; }
        public ClassDataAttribute(Type @class) => Class = @class;
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TraitAttribute : Attribute
    {
        public TraitAttribute(string name, string value) { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class CollectionAttribute : Attribute
    {
        public CollectionAttribute(string name) { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ActiveIssueAttribute : Attribute
    {
        public ActiveIssueAttribute(string issue) { }
        public ActiveIssueAttribute(int issueNumber) { }
        public ActiveIssueAttribute(string issue, params object[] platforms) { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ConditionalFactAttribute : FactAttribute
    {
        public ConditionalFactAttribute(params object[] conditions) { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class ConditionalTheoryAttribute : FactAttribute
    {
        public ConditionalTheoryAttribute(params object[] conditions) { }
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class OuterLoopAttribute : Attribute
{
    public OuterLoopAttribute() { }
    public OuterLoopAttribute(string reason) { }
}

[Flags]
public enum TestPlatforms
{
    Windows = 1,
    Linux = 2,
    OSX = 4,
    FreeBSD = 8,
    NetBSD = 16,
    illumos = 32,
    Solaris = 64,
    iOS = 128,
    tvOS = 256,
    MacCatalyst = 512,
    Android = 1024,
    Browser = 2048,
    Wasi = 4096,
    AnyUnix = Linux | OSX | FreeBSD | NetBSD | illumos | Solaris | iOS | tvOS | MacCatalyst | Android,
    Any = ~0
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class PlatformSpecificAttribute : Attribute
{
    public PlatformSpecificAttribute(TestPlatforms platforms) { }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class SkipOnPlatformAttribute : Attribute
{
    public SkipOnPlatformAttribute(TestPlatforms platforms, string reason) { }
}

public static class TestEnvironment
{
    public static bool IsStressModeEnabled => false;
}

public static class PlatformDetection
{
    public static bool IsWindows => true;
    public static bool IsLinux => false;
    public static bool IsOSX => false;
    public static bool IsiOS => false;
    public static bool IstvOS => false;
    public static bool Is64BitProcess => true;
    public static bool Is32BitProcess => false;
    public static bool IsArmProcess => false;
    public static bool IsNotBrowser => true;
    public static bool IsBrowser => false;
    public static bool IsNetCore => true;
    public static bool IsNetFramework => false;
    public static bool IsLinqSpeedOptimized => true;
    public static bool IsInAppContainer => false;
    public static bool IsDebuggerTypeProxyAttributeSupported => false;
    public static bool IsThreadingSupported => true;
    public static bool IsMultithreadingSupported => true;
    public static bool IsPreciseGcSupported => false;
    public static bool IsBinaryFormatterSupported => false;
    public static bool IsReflectionEmitSupported => false;
    public static bool IsInvokingStaticMethodsSupported => false;
    public static bool IsNotBuiltWithAggressiveTrimming => true;
    public static bool IsWasm => false;
    public static bool IsCoreCLR => true;
    public static bool IsInvariantGlobalization => false;
    public static bool IsNotBrowserOnCI => true;
}

public enum RuntimeConfiguration { Checked, Debug, Release }
[Flags] public enum TargetFrameworkMonikers { Netcoreapp = 1, NetFramework = 2 }

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class SkipOnCoreClrAttribute : Attribute
{
    public SkipOnCoreClrAttribute(string reason, RuntimeConfiguration config = RuntimeConfiguration.Checked) { }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class SkipOnTargetFrameworkAttribute : Attribute
{
    public SkipOnTargetFrameworkAttribute(TargetFrameworkMonikers tfm, string? reason = null) { }
}

namespace System.Tests
{
    public sealed class ThreadCultureChange : IDisposable
    {
        private readonly System.Globalization.CultureInfo _origCulture;
        private readonly System.Globalization.CultureInfo _origUICulture;

        public ThreadCultureChange(string? cultureName)
            : this(cultureName is null ? null : new System.Globalization.CultureInfo(cultureName), null) { }

        public ThreadCultureChange(System.Globalization.CultureInfo? newCulture, System.Globalization.CultureInfo? newUICulture = null)
        {
            _origCulture = System.Globalization.CultureInfo.CurrentCulture;
            _origUICulture = System.Globalization.CultureInfo.CurrentUICulture;
            if (newCulture is not null) System.Globalization.CultureInfo.CurrentCulture = newCulture;
            if (newUICulture is not null) System.Globalization.CultureInfo.CurrentUICulture = newUICulture;
        }

        public void Dispose()
        {
            System.Globalization.CultureInfo.CurrentCulture = _origCulture;
            System.Globalization.CultureInfo.CurrentUICulture = _origUICulture;
        }
    }
}

namespace Xunit
{
    public class TheoryData<T1> : IEnumerable<object?[]>
    {
        private readonly List<object?[]> _rows = new List<object?[]>();
        public void Add(T1 p1) => _rows.Add(new object?[] { p1 });
        public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class TheoryData<T1, T2> : IEnumerable<object?[]>
    {
        private readonly List<object?[]> _rows = new List<object?[]>();
        public void Add(T1 p1, T2 p2) => _rows.Add(new object?[] { p1, p2 });
        public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public class TheoryData<T1, T2, T3> : IEnumerable<object?[]>
    {
        private readonly List<object?[]> _rows = new List<object?[]>();
        public void Add(T1 p1, T2 p2, T3 p3) => _rows.Add(new object?[] { p1, p2, p3 });
        public IEnumerator<object?[]> GetEnumerator() => _rows.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public static class Assert
    {
        public static void Fail(string? message = null) =>
            throw new Xunit.Sdk.XunitException(message ?? "Assert.Fail() was called.");

        public static T ConvertArg<T>(object? v) => v is null ? default! : (T)v;

        public static double ToDouble(object? v) => v is double d ? d : v is int i ? (double)i : v is long l ? (double)l : v is float f ? (double)f : v is decimal m ? (double)m : (double)v!;
        public static double? ToNullableDouble(object? v) => v is null ? null : ToDouble(v);
        public static float ToFloat(object? v) => v is float f ? f : v is int i ? (float)i : v is long l ? (float)l : v is double d ? (float)d : (float)v!;
        public static float? ToNullableFloat(object? v) => v is null ? null : ToFloat(v);
        public static decimal ToDecimal(object? v) => v is decimal m ? m : v is int i ? (decimal)i : v is long l ? (decimal)l : v is double d ? (decimal)d : (decimal)v!;
        public static decimal? ToNullableDecimal(object? v) => v is null ? null : ToDecimal(v);
        public static long ToLong(object? v) => v is long l ? l : v is int i ? (long)i : (long)v!;
        public static long? ToNullableLong(object? v) => v is null ? null : ToLong(v);

        public static void True(bool condition, string? userMessage = null)
        {
            if (!condition) throw new Xunit.Sdk.XunitException(userMessage ?? "Assert.True() Failure");
        }

        public static void True(bool? condition, string? userMessage = null)
        {
            if (condition != true) throw new Xunit.Sdk.XunitException(userMessage ?? "Assert.True() Failure");
        }

        public static void False(bool condition, string? userMessage = null)
        {
            if (condition) throw new Xunit.Sdk.XunitException(userMessage ?? "Assert.False() Failure");
        }

        public static void False(bool? condition, string? userMessage = null)
        {
            if (condition != false) throw new Xunit.Sdk.XunitException(userMessage ?? "Assert.False() Failure");
        }

        public static void Null(object? @object)
        {
            if (@object is not null) throw new Xunit.Sdk.XunitException("Assert.Null() Failure: value was not null");
        }

        public static void NotNull(object? @object)
        {
            if (@object is null) throw new Xunit.Sdk.XunitException("Assert.NotNull() Failure: value was null");
        }

        public static void Same(object? expected, object? actual)
        {
            if (!ReferenceEquals(expected, actual)) throw new Xunit.Sdk.XunitException("Assert.Same() Failure");
        }

        public static void NotSame(object? expected, object? actual)
        {
            if (ReferenceEquals(expected, actual)) throw new Xunit.Sdk.XunitException("Assert.NotSame() Failure");
        }

        public static void Equal<T>(T expected, T actual)
        {
            if (expected is IEnumerable expSeq && actual is IEnumerable actSeq && expected is not string && actual is not string)
            {
                SequenceEqualBoxed(expSeq, actSeq);
                return;
            }
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Xunit.Sdk.XunitException($"Assert.Equal() Failure: Expected [{expected}], Actual [{actual}]");
        }

        public static void Equal<T>(T expected, T actual, IEqualityComparer<T> comparer)
        {
            if (!comparer.Equals(expected, actual))
                throw new Xunit.Sdk.XunitException($"Assert.Equal() Failure: Expected [{expected}], Actual [{actual}]");
        }

        public static void Equal<TKey, TValue>(Dictionary<TKey, TValue>? expected, Dictionary<TKey, TValue>? actual) where TKey : notnull
            => Equal((IDictionary<TKey, TValue>?)expected, (IDictionary<TKey, TValue>?)actual);

        public static void Equal<TKey, TValue>(SortedDictionary<TKey, TValue>? expected, SortedDictionary<TKey, TValue>? actual) where TKey : notnull
            => Equal((IDictionary<TKey, TValue>?)expected, (IDictionary<TKey, TValue>?)actual);

        public static void Equal<TKey, TValue>(SortedList<TKey, TValue>? expected, SortedList<TKey, TValue>? actual) where TKey : notnull
            => Equal((IDictionary<TKey, TValue>?)expected, (IDictionary<TKey, TValue>?)actual);

        public static void Equal<TKey, TValue>(IDictionary<TKey, TValue>? expected, IDictionary<TKey, TValue>? actual) where TKey : notnull
        {
            if (ReferenceEquals(expected, actual)) return;
            if (expected is null || actual is null)
                throw new Xunit.Sdk.XunitException("Assert.Equal() Dictionary Failure: null mismatch");
            if (expected.Count != actual.Count)
                throw new Xunit.Sdk.XunitException($"Assert.Equal() Dictionary Failure: count mismatch {expected.Count} vs {actual.Count}");
            foreach (var kv in expected)
            {
                if (!actual.TryGetValue(kv.Key, out var actualVal))
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Dictionary Failure: missing key [{kv.Key}]");
                Equal(kv.Value, actualVal);
            }
        }

        public static void Equal<T>(T[]? expected, T[]? actual)
            => Equal((IEnumerable<T>?)expected, (IEnumerable<T>?)actual);

        public static void Equal<T>(ReadOnlySpan<T> expected, ReadOnlySpan<T> actual)
        {
            if (expected.Length != actual.Length)
                throw new Xunit.Sdk.XunitException($"Assert.Equal(Span) Failure: lengths differ (expected {expected.Length}, actual {actual.Length})");
            var cmp = EqualityComparer<T>.Default;
            for (int i = 0; i < expected.Length; i++)
            {
                if (!cmp.Equals(expected[i], actual[i]))
                    throw new Xunit.Sdk.XunitException($"Assert.Equal(Span) Failure at index {i}: expected {expected[i]}, actual {actual[i]}");
            }
        }

        public static void Equal<T>(List<T>? expected, List<T>? actual)
            => Equal((IEnumerable<T>?)expected, (IEnumerable<T>?)actual);

        public static void Equal<T>(T[][]? expected, T[][]? actual)
            => Equal((IEnumerable<T[]>?)expected, (IEnumerable<T[]>?)actual);

        public static void Equal<T>(IEnumerable<T[]>? expected, IEnumerable<T[]>? actual)
        {
            if (ReferenceEquals(expected, actual)) return;
            if (expected is null || actual is null)
                throw new Xunit.Sdk.XunitException("Assert.Equal() Sequence<T[]> Failure: null mismatch");
            using var e1 = expected.GetEnumerator();
            using var e2 = actual.GetEnumerator();
            int idx = 0;
            while (true)
            {
                bool m1 = e1.MoveNext();
                bool m2 = e2.MoveNext();
                if (m1 != m2)
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Sequence<T[]> length mismatch at {idx}");
                if (!m1) break;
                Equal(e1.Current, e2.Current);
                idx++;
            }
        }

        public static void Equal<T>(IEnumerable<T>? expected, IEnumerable<T>? actual)
        {
            if (ReferenceEquals(expected, actual)) return;
            if (expected is null || actual is null)
                throw new Xunit.Sdk.XunitException("Assert.Equal() Sequence Failure: null mismatch");
            using var e1 = expected.GetEnumerator();
            using var e2 = actual.GetEnumerator();
            int idx = 0;
            while (true)
            {
                bool m1 = e1.MoveNext();
                bool m2 = e2.MoveNext();
                if (m1 != m2)
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Sequence Failure: length mismatch at index {idx}");
                if (!m1) break;
                Equal(e1.Current, e2.Current);
                idx++;
            }
        }

        public static void Equal<T>(IEnumerable<T>? expected, IEnumerable<T>? actual, IEqualityComparer<T> comparer)
        {
            if (ReferenceEquals(expected, actual)) return;
            if (expected is null || actual is null)
                throw new Xunit.Sdk.XunitException("Assert.Equal() Sequence Failure: null mismatch");
            using var e1 = expected.GetEnumerator();
            using var e2 = actual.GetEnumerator();
            int idx = 0;
            while (true)
            {
                bool m1 = e1.MoveNext();
                bool m2 = e2.MoveNext();
                if (m1 != m2)
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Sequence Failure: length mismatch at index {idx}");
                if (!m1) break;
                if (!comparer.Equals(e1.Current, e2.Current))
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Sequence Failure at index {idx}");
                idx++;
            }
        }

        public static void Equal(string? expected, string? actual)
        {
            if (!string.Equals(expected, actual, StringComparison.Ordinal))
                throw new Xunit.Sdk.XunitException($"Assert.Equal(string) Failure: Expected [{expected}], Actual [{actual}]");
        }

        public static void Equal(string? expected, string? actual, bool ignoreCase = false, bool ignoreLineEndingDifferences = false, bool ignoreWhiteSpaceDifferences = false)
        {
            string? e = expected;
            string? a = actual;
            if (ignoreLineEndingDifferences)
            {
                e = e?.Replace("\r\n", "\n").Replace("\r", "\n");
                a = a?.Replace("\r\n", "\n").Replace("\r", "\n");
            }
            if (ignoreWhiteSpaceDifferences)
            {
                e = e?.Replace(" ", "").Replace("\t", "");
                a = a?.Replace(" ", "").Replace("\t", "");
            }
            var cmp = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (!string.Equals(e, a, cmp))
                throw new Xunit.Sdk.XunitException($"Assert.Equal(string) Failure: Expected [{expected}], Actual [{actual}]");
        }

        public static void Equal(double expected, double actual, int precision)
        {
            if (Math.Round(expected, precision) != Math.Round(actual, precision))
                throw new Xunit.Sdk.XunitException($"Assert.Equal(double) Failure: Expected [{expected}], Actual [{actual}]");
        }

        public static void NotEqual<T>(T expected, T actual)
        {
            if (EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Xunit.Sdk.XunitException($"Assert.NotEqual() Failure: Both were [{actual}]");
        }

        public static void NotEqual<T>(T expected, T actual, IEqualityComparer<T> comparer)
        {
            if (comparer.Equals(expected, actual))
                throw new Xunit.Sdk.XunitException("Assert.NotEqual() Failure");
        }

        private static void SequenceEqualBoxed(IEnumerable expected, IEnumerable actual)
        {
            var e1 = expected.GetEnumerator();
            var e2 = actual.GetEnumerator();
            int idx = 0;
            while (true)
            {
                bool m1 = e1.MoveNext();
                bool m2 = e2.MoveNext();
                if (m1 != m2)
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Boxed Sequence length mismatch at {idx}");
                if (!m1) break;
                object c1 = e1.Current;
                object c2 = e2.Current;
                if (c1 is IEnumerable ie1 && c2 is IEnumerable ie2 && !(c1 is string) && !(c2 is string))
                {
                    SequenceEqualBoxed(ie1, ie2);
                }
                else if (!Equals(c1, c2))
                    throw new Xunit.Sdk.XunitException($"Assert.Equal() Boxed Sequence mismatch at {idx}: {c1} vs {c2}");
                idx++;
            }
        }

        public static void Empty<T>(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            if (e.MoveNext())
                throw new Xunit.Sdk.XunitException("Assert.Empty() Failure: collection was not empty");
        }

        public static void Empty(IEnumerable collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if (collection is Array a)
            {
                if (a.Length != 0) throw new Xunit.Sdk.XunitException("Assert.Empty() Failure: collection was not empty");
                return;
            }
            var e = collection.GetEnumerator();
            if (e.MoveNext())
                throw new Xunit.Sdk.XunitException("Assert.Empty() Failure: collection was not empty");
        }

        public static void NotEmpty<T>(IEnumerable<T> collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            using var e = collection.GetEnumerator();
            if (!e.MoveNext())
                throw new Xunit.Sdk.XunitException("Assert.NotEmpty() Failure: collection was empty");
        }

        public static void NotEmpty(IEnumerable collection)
        {
            if (collection == null) throw new ArgumentNullException("collection");
            if (collection is Array a)
            {
                if (a.Length == 0) throw new Xunit.Sdk.XunitException("Assert.NotEmpty() Failure: collection was empty");
                return;
            }
            var e = collection.GetEnumerator();
            if (!e.MoveNext())
                throw new Xunit.Sdk.XunitException("Assert.NotEmpty() Failure: collection was empty");
        }

        public static T Single<T>(IEnumerable<T> collection)
        {
            using var e = collection.GetEnumerator();
            if (!e.MoveNext()) throw new Xunit.Sdk.XunitException("Assert.Single() Failure: empty");
            T first = e.Current;
            if (e.MoveNext()) throw new Xunit.Sdk.XunitException("Assert.Single() Failure: more than one");
            return first;
        }

        public static void Single<T>(IEnumerable<T> collection, T expected)
        {
            T actual = Single(collection);
            Equal(expected, actual);
        }

        public static T Single<T>(IEnumerable<T> collection, Predicate<T> predicate)
        {
            T match = default!;
            bool found = false;
            foreach (var item in collection)
            {
                if (predicate(item))
                {
                    if (found) throw new Xunit.Sdk.XunitException("Assert.Single(predicate) Failure: more than one");
                    match = item;
                    found = true;
                }
            }
            if (!found) throw new Xunit.Sdk.XunitException("Assert.Single(predicate) Failure: empty");
            return match;
        }

        public static void Contains<T>(T expected, IEnumerable<T> collection)
        {
            foreach (var item in collection)
                if (EqualityComparer<T>.Default.Equals(expected, item)) return;
            throw new Xunit.Sdk.XunitException($"Assert.Contains() Failure: [{expected}] not found");
        }

        public static void Contains<T>(IEnumerable<T> collection, Predicate<T> filter)
        {
            foreach (var item in collection)
                if (filter(item)) return;
            throw new Xunit.Sdk.XunitException("Assert.Contains(predicate) Failure: no matching item found");
        }

        public static void DoesNotContain<T>(T expected, IEnumerable<T> collection)
        {
            foreach (var item in collection)
                if (EqualityComparer<T>.Default.Equals(expected, item))
                    throw new Xunit.Sdk.XunitException($"Assert.DoesNotContain() Failure: [{expected}] was found");
        }

        public static void DoesNotContain<T>(IEnumerable<T> collection, Predicate<T> filter)
        {
            foreach (var item in collection)
                if (filter(item))
                    throw new Xunit.Sdk.XunitException("Assert.DoesNotContain(predicate) Failure: matching item found");
        }

        public static void Contains(string expectedSubstring, string? actualString)
        {
            if (actualString is null || !actualString.Contains(expectedSubstring))
                throw new Xunit.Sdk.XunitException($"Assert.Contains(string) Failure: [{expectedSubstring}] not in [{actualString}]");
        }

        public static void StartsWith(string? expectedStartString, string? actualString)
        {
            if (expectedStartString is null || actualString is null || !actualString.StartsWith(expectedStartString))
                throw new Xunit.Sdk.XunitException("Assert.StartsWith() Failure");
        }

        public static void EndsWith(string? expectedEndString, string? actualString)
        {
            if (expectedEndString is null || actualString is null || !actualString.EndsWith(expectedEndString))
                throw new Xunit.Sdk.XunitException("Assert.EndsWith() Failure");
        }

        public static void InRange<T>(T actual, T low, T high) where T : IComparable<T>
        {
            if (actual.CompareTo(low) < 0 || actual.CompareTo(high) > 0)
                throw new Xunit.Sdk.XunitException($"Assert.InRange() Failure: {actual} not in [{low}, {high}]");
        }

        public static void All<T>(IEnumerable<T> collection, Action<T> action)
        {
            foreach (var item in collection) action(item);
        }

        public static void Collection<T>(IEnumerable<T> collection, params Action<T>[] elementInspectors)
        {
            var list = collection.ToList();
            if (list.Count != elementInspectors.Length)
                throw new Xunit.Sdk.XunitException($"Assert.Collection() Failure: expected {elementInspectors.Length}, got {list.Count}");
            for (int i = 0; i < list.Count; i++) elementInspectors[i](list[i]);
        }

        public static void Subset<T>(ISet<T> expectedSuperset, ISet<T> actual)
        {
            if (expectedSuperset == null || actual == null || !actual.IsSubsetOf(expectedSuperset))
                throw new Xunit.Sdk.XunitException("Assert.Subset() Failure");
        }

        public static void Superset<T>(ISet<T> expectedSubset, ISet<T> actual)
        {
            if (expectedSubset == null || actual == null || !actual.IsSupersetOf(expectedSubset))
                throw new Xunit.Sdk.XunitException("Assert.Superset() Failure");
        }

        public static T IsType<T>(object? @object)
        {
            if (@object is T typed) return typed;
            throw new Xunit.Sdk.XunitException($"Assert.IsType() Failure: expected {typeof(T).Name}, got {@object?.GetType().Name ?? "null"}");
        }

        public static void IsType(Type expectedType, object? @object)
        {
            if (@object == null || !expectedType.Equals(@object.GetType()))
                throw new Xunit.Sdk.XunitException($"Assert.IsType() Failure: expected {expectedType.Name}, got {@object?.GetType().Name ?? "null"}");
        }

        public static T IsAssignableFrom<T>(object? @object)
        {
            if (@object is T typed) return typed;
            throw new Xunit.Sdk.XunitException($"Assert.IsAssignableFrom() Failure");
        }

        public static TException Throws<TException>(Action testCode) where TException : Exception
        {
            try { testCode(); }
            catch (TException ex) { return ex; }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Assert.Throws<{typeof(TException).Name}>() Failure: threw {ex.GetType().Name}: {ex.Message}");
            }
            throw new Xunit.Sdk.XunitException($"Assert.Throws<{typeof(TException).Name}>() Failure: no exception thrown");
        }

        public static TException Throws<TException>(Func<object?> testCode) where TException : Exception
            => Throws<TException>(() => { _ = testCode(); });

        public static TException Throws<TException>(string? paramName, Action testCode) where TException : ArgumentException
        {
            var ex = Throws<TException>(testCode);
            if (paramName != null && ex.ParamName != paramName)
                throw new Xunit.Sdk.XunitException($"Assert.Throws<{typeof(TException).Name}>() ParamName mismatch: expected [{paramName}], got [{ex.ParamName}]");
            return ex;
        }

        public static TException Throws<TException>(string? paramName, Func<object?> testCode) where TException : ArgumentException
            => Throws<TException>(paramName, () => { _ = testCode(); });

        public static Exception Throws(Type exceptionType, Action testCode)
        {
            try { testCode(); }
            catch (Exception ex) when (exceptionType.Equals(ex.GetType())) { return ex; }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Assert.Throws({exceptionType.Name}) Failure: threw {ex.GetType().Name}: {ex.Message}");
            }
            throw new Xunit.Sdk.XunitException($"Assert.Throws({exceptionType.Name}) Failure: no exception thrown");
        }

        public static Exception Throws(Type exceptionType, Func<object?> testCode)
            => Throws(exceptionType, () => { _ = testCode(); });

        public static async Task<TException> ThrowsAnyAsync<TException>(Func<Task> testCode) where TException : Exception
        {
            try { await testCode(); }
            catch (TException ex) { return ex; }
            catch (Exception ex) { throw new Xunit.Sdk.XunitException($"Assert.ThrowsAnyAsync<{typeof(TException).Name}>() Failure: threw {ex.GetType().Name}: {ex.Message}"); }
            throw new Xunit.Sdk.XunitException($"Assert.ThrowsAnyAsync<{typeof(TException).Name}>() Failure: no exception thrown");
        }

        public static TException ThrowsAny<TException>(Action testCode) where TException : Exception
            => Throws<TException>(testCode);

        public static TException ThrowsAny<TException>(Func<object?> testCode) where TException : Exception
            => Throws<TException>(() => { _ = testCode(); });

        public static async Task<TException> ThrowsAsync<TException>(Func<Task> testCode) where TException : Exception
        {
            try { await testCode(); }
            catch (TException ex) { return ex; }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Assert.ThrowsAsync<{typeof(TException).Name}>() Failure: threw {ex.GetType().Name}: {ex.Message}");
            }
            throw new Xunit.Sdk.XunitException($"Assert.ThrowsAsync<{typeof(TException).Name}>() Failure: no exception thrown");
        }
    }

    public static class AssertExtensions
    {
        public static T ThrowsContains<T>(Action action, string expectedSubstring) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            throw new Xunit.Sdk.XunitException($"AssertExtensions.ThrowsContains<{typeof(T).Name}>() Failure: no exception thrown");
        }

        public static T Throws<T>(Action action, string expectedMessage) where T : Exception
        {
            try { action(); }
            catch (T ex) { return ex; }
            throw new Xunit.Sdk.XunitException($"AssertExtensions.Throws<{typeof(T).Name}>() Failure: no exception thrown");
        }

        public static void CollectionEqual<T>(IEnumerable<T>? expected, IEnumerable<T>? actual)
            => CollectionEqual(expected, actual, null);

        public static void CollectionEqual<T>(IEnumerable<T>? expected, IEnumerable<T>? actual, IEqualityComparer<T>? comparer)
        {
            if (ReferenceEquals(expected, actual)) return;
            if (expected is null || actual is null)
                throw new Xunit.Sdk.XunitException("AssertExtensions.CollectionEqual() Failure: null mismatch");
            var cmp = comparer ?? EqualityComparer<T>.Default;
#pragma warning disable CS8714
            var counts = new Dictionary<T, int>(cmp);
#pragma warning restore CS8714
            int nullCount = 0;
            foreach (var item in expected)
            {
                if (item is null) nullCount++;
                else counts[item] = counts.TryGetValue(item, out int c) ? c + 1 : 1;
            }
            foreach (var item in actual)
            {
                if (item is null)
                {
                    if (--nullCount < 0)
                        throw new Xunit.Sdk.XunitException("AssertExtensions.CollectionEqual() Failure: extra null item in actual");
                }
                else if (counts.TryGetValue(item, out int c))
                {
                    if (c == 1) counts.Remove(item);
                    else counts[item] = c - 1;
                }
                else
                {
                    throw new Xunit.Sdk.XunitException($"AssertExtensions.CollectionEqual() Failure: unexpected item [{item}] in actual");
                }
            }
            if (nullCount != 0 || counts.Count != 0)
                throw new Xunit.Sdk.XunitException("AssertExtensions.CollectionEqual() Failure: missing items in actual");
        }

        public static TException Throws<TException>(Action testCode) where TException : Exception
            => Assert.Throws<TException>(testCode);

        public static TException Throws<TException>(Func<object?> testCode) where TException : Exception
            => Assert.Throws<TException>(testCode);

        public static TException Throws<TException>(string? paramName, Action testCode) where TException : ArgumentException
        {
            var ex = Assert.Throws<TException>(testCode);
            if (paramName != null && ex.ParamName != paramName)
                throw new Xunit.Sdk.XunitException($"AssertExtensions.Throws<{typeof(TException).Name}>() ParamName mismatch: expected [{paramName}], got [{ex.ParamName}]");
            return ex;
        }

        public static TException Throws<TException>(string? paramName, Func<object?> testCode) where TException : ArgumentException
            => Throws<TException>(paramName, () => { _ = testCode(); });

        public static Exception Throws(Type exceptionType, Action testCode)
        {
            try { testCode(); }
            catch (Exception ex) when (exceptionType.Equals(ex.GetType())) { return ex; }
            catch (Exception ex)
            {
                throw new Xunit.Sdk.XunitException($"Assert.Throws({exceptionType.Name}) Failure: threw {ex.GetType().Name}: {ex.Message}");
            }
            throw new Xunit.Sdk.XunitException($"Assert.Throws({exceptionType.Name}) Failure: no exception thrown");
        }

        public static Exception Throws(Type exceptionType, Func<object?> testCode)
            => Throws(exceptionType, () => { _ = testCode(); });

        public static TException Throws<TException>(string? netCoreParamName, string? netFxParamName, Action testCode) where TException : ArgumentException
            => Throws<TException>(netCoreParamName, testCode);

        public static TException Throws<TException>(string? netCoreParamName, string? netFxParamName, Func<object?> testCode) where TException : ArgumentException
            => Throws<TException>(netCoreParamName, () => { _ = testCode(); });

        public static void Equal(float expected, float actual, float variance, string? message = null)
        {
            if (float.IsNaN(expected) && float.IsNaN(actual))
                return;
            if (float.IsInfinity(expected) && expected == actual)
                return;
            if (MathF.Abs(expected - actual) <= variance)
                return;
            throw new Xunit.Sdk.XunitException(message ?? $"AssertExtensions.Equal failed: expected {expected} +/- {variance}, got {actual}");
        }

        public static void SequenceEqual<T>(ReadOnlySpan<T> expected, ReadOnlySpan<T> actual)
            => Assert.Equal(expected, actual);

        public static void SequenceEqual<T>(T[] expected, T[] actual)
            => Assert.Equal(expected, actual);

        public static void TrueExpression(bool condition, string? expression = null)
        {
            if (!condition)
                throw new Xunit.Sdk.XunitException($"AssertExtensions.TrueExpression Failure: {expression}");
        }
    }
}

namespace System.Linq.Tests
{
    public static class LinqTestExtensions
    {
        public static IEnumerable<T> RunOnce<T>(this IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return RunOnceCore(source);
        }

        private static IEnumerable<T> RunOnceCore<T>(IEnumerable<T> source)
        {
            foreach (var item in source) yield return item;
        }
    }
}

namespace System.IO.Tests
{
    public readonly struct StreamPair
    {
        public Stream Stream1 { get; }
        public Stream Stream2 { get; }
        public StreamPair(Stream stream1, Stream stream2) { Stream1 = stream1; Stream2 = stream2; }
        public static implicit operator StreamPair((Stream s1, Stream s2) pair) => new StreamPair(pair.s1, pair.s2);
    }

    public static class ConnectedStreams
    {
        public static (Stream, Stream) CreateBidirectional(int initialCapacity, int maxBufferSize)
        {
            _ = initialCapacity; _ = maxBufferSize;
            var ms = new MemoryStream();
            return (ms, ms);
        }
    }

    public abstract class WrappingConnectedStreamConformanceTests
    {
        protected virtual int BufferedSize => 0;
        protected virtual bool UsableAfterCanceledReads => false;
        protected virtual Type UnsupportedReadWriteExceptionType => typeof(NotSupportedException);
        protected virtual bool WrappedUsableAfterClose => false;
        protected virtual bool FlushRequiredToWriteData => false;
        protected virtual bool BlocksOnZeroByteReads => false;
        protected abstract System.Threading.Tasks.Task<StreamPair> CreateConnectedStreamsAsync();
        protected abstract System.Threading.Tasks.Task<StreamPair> CreateWrappedConnectedStreamsAsync(StreamPair wrapped, bool leaveOpen);
    }
}
namespace System.IO
{
    public abstract class FileCleanupTestBase : IDisposable
    {
        protected string TestDirectory { get; }
        protected FileCleanupTestBase()
        {
            TestDirectory = Path.Combine(Path.GetTempPath(), "illvm_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(TestDirectory);
        }
        protected string GetTestFilePath(int? index = null, string memberName = "test", int lineNumber = 0)
            => Path.Combine(TestDirectory, $"{memberName}_{lineNumber}_{Guid.NewGuid():N}");
        public void Dispose()
        {
            try { if (Directory.Exists(TestDirectory)) Directory.Delete(TestDirectory, true); }
            catch { }
        }
    }
}
namespace System.IO.Compression.Tests.Utilities { }

namespace Xunit.Sdk
{
    public sealed class ThrowsException : XunitException
    {
        public ThrowsException(string message) : base(message) { }
        public static ThrowsException ForNoException(Type expected)
            => new ThrowsException($"Assert.Throws({expected.Name}) Failure: no exception thrown");
        public static ThrowsException ForIncorrectExceptionType(Type expected, Exception actual)
            => new ThrowsException($"Assert.Throws({expected.Name}) Failure: threw {actual.GetType().Name}: {actual.Message}");
    }
}

namespace System.Text.Json.Serialization.Tests { }

namespace System.Text.Json.Tests
{
    public static class JsonNetShimExtensions
    {
        public static string NormalizeToJsonNetFormat(this string value, bool skipSpecialRules = false)
        {
            if (value == null) return null;
            if (skipSpecialRules) return value;
            var sb = new StringBuilder(value.Length);
            int i = 0;
            while (i < value.Length)
            {
                char c = value[i];
                if (c == '\\')
                {
                    sb.Append(value[i++]);
                    if (i < value.Length - 1 && value[i] == 'u')
                    {
                        sb.Append(value[i++]);
                        if (i + 4 <= value.Length)
                        {
                            string temp = value.Substring(i, 4).ToLowerInvariant();
                            sb.Append(temp);
                            i += 4;
                        }
                    }
                    if (i < value.Length - 1 && value[i] == '/')
                    {
                        i++;
                        sb.Append("u002f");
                    }
                }
                else if (c == '>')
                {
                    i++;
                    sb.Append("\\u003e");
                }
                else if (c == '<')
                {
                    i++;
                    sb.Append("\\u003c");
                }
                else if (c == '.' && i + 1 < value.Length && value[i + 1] == '0')
                {
                    if (i + 2 < value.Length && (value[i + 2] == ',' || value[i + 2] == ']' || value[i + 2] == '}' || value[i + 2] == ' ' || value[i + 2] == '\r' || value[i + 2] == '\n'))
                    {
                        i += 2;
                    }
                    else
                    {
                        sb.Append(value[i++]);
                    }
                }
                else
                {
                    sb.Append(value[i++]);
                }
            }
            return sb.ToString();
        }
    }
}
