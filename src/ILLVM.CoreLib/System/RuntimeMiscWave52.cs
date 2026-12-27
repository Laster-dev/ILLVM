#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace System.Security
{
    public sealed class SecurityElement
    {
        private string _tag;
        private string? _text;
        private Dictionary<string, string>? _attributes;
        private List<SecurityElement>? _children;

        public SecurityElement(string tag)
            : this(tag, null)
        {
        }

        public SecurityElement(string tag, string? text)
        {
            ArgumentNullException.ThrowIfNull(tag);
            if (!IsValidTag(tag))
            {
                throw new ArgumentException("Invalid security element tag.", nameof(tag));
            }
            if (text is not null && !IsValidText(text))
            {
                throw new ArgumentException("Invalid security element text.", nameof(text));
            }

            _tag = tag;
            _text = text;
        }

        public string Tag
        {
            get => _tag;
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                if (!IsValidTag(value))
                {
                    throw new ArgumentException("Invalid security element tag.", nameof(value));
                }
                _tag = value;
            }
        }

        public string? Text
        {
            get => _text;
            set
            {
                if (value is not null && !IsValidText(value))
                {
                    throw new ArgumentException("Invalid security element text.", nameof(value));
                }
                _text = value;
            }
        }

        public void AddAttribute(string name, string value)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(value);
            if (!IsValidAttributeName(name))
            {
                throw new ArgumentException("Invalid attribute name.", nameof(name));
            }
            if (!IsValidAttributeValue(value))
            {
                throw new ArgumentException("Invalid attribute value.", nameof(value));
            }

            _attributes ??= new Dictionary<string, string>();
            if (_attributes.ContainsKey(name))
            {
                throw new ArgumentException("Duplicate attribute name.", nameof(name));
            }
            _attributes[name] = value;
        }

        public void AddChild(SecurityElement child)
        {
            ArgumentNullException.ThrowIfNull(child);
            _children ??= new List<SecurityElement>();
            _children.Add(child);
        }

        public string? Attribute(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            if (_attributes is null)
            {
                return null;
            }
            return _attributes.TryGetValue(name, out string? value) ? value : null;
        }

        public SecurityElement Copy()
        {
            var copy = new SecurityElement(_tag, _text);
            if (_attributes is not null)
            {
                copy._attributes = new Dictionary<string, string>(_attributes);
            }
            if (_children is not null)
            {
                copy._children = new List<SecurityElement>(_children.Count);
                foreach (SecurityElement child in _children)
                {
                    copy._children.Add(child.Copy());
                }
            }
            return copy;
        }

        public bool Equal(SecurityElement? other)
        {
            if (other is null)
            {
                return false;
            }
            if (ReferenceEquals(this, other))
            {
                return true;
            }
            if (_tag != other._tag || _text != other._text)
            {
                return false;
            }

            if (_attributes is null || _attributes.Count == 0)
            {
                if (other._attributes is not null && other._attributes.Count > 0)
                {
                    return false;
                }
            }
            else
            {
                if (other._attributes is null || _attributes.Count != other._attributes.Count)
                {
                    return false;
                }
                foreach (KeyValuePair<string, string> kvp in _attributes)
                {
                    if (!other._attributes.TryGetValue(kvp.Key, out string? otherVal) || kvp.Value != otherVal)
                    {
                        return false;
                    }
                }
            }

            if (_children is null || _children.Count == 0)
            {
                if (other._children is not null && other._children.Count > 0)
                {
                    return false;
                }
            }
            else
            {
                if (other._children is null || _children.Count != other._children.Count)
                {
                    return false;
                }
                for (int i = 0; i < _children.Count; i++)
                {
                    if (!_children[i].Equal(other._children[i]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static string? Escape(string? str)
        {
            if (str is null)
            {
                return null;
            }

            StringBuilder? sb = null;
            for (int i = 0; i < str.Length; i++)
            {
                string? replacement = str[i] switch
                {
                    '<' => "&lt;",
                    '>' => "&gt;",
                    '"' => "&quot;",
                    '\'' => "&apos;",
                    '&' => "&amp;",
                    _ => null,
                };

                if (replacement is not null)
                {
                    sb ??= new StringBuilder(str.Length + 8);
                    sb.Append(str, 0, i);
                    sb.Append(replacement);
                    for (int j = i + 1; j < str.Length; j++)
                    {
                        replacement = str[j] switch
                        {
                            '<' => "&lt;",
                            '>' => "&gt;",
                            '"' => "&quot;",
                            '\'' => "&apos;",
                            '&' => "&amp;",
                            _ => null,
                        };
                        if (replacement is not null)
                        {
                            sb.Append(replacement);
                        }
                        else
                        {
                            sb.Append(str[j]);
                        }
                    }
                    return sb.ToString();
                }
            }

            return str;
        }

        public static SecurityElement? FromString(string? xml)
        {
            if (xml is null)
            {
                throw new ArgumentNullException(nameof(xml));
            }

            int index = 0;
            return ParseElement(xml, ref index);
        }

        public static bool IsValidAttributeName(string? name)
        {
            if (name is null || name.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c is '<' or '>' or '"' or '\'' or '&' || char.IsWhiteSpace(c))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsValidAttributeValue(string? value)
        {
            if (value is null)
            {
                return false;
            }
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c is '<' or '>' or '"')
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsValidTag(string? tag)
        {
            if (tag is null || tag.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < tag.Length; i++)
            {
                char c = tag[i];
                if (c is '<' or '>' || char.IsWhiteSpace(c))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsValidText(string? text)
        {
            if (text is null)
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c is '<' or '>')
                {
                    return false;
                }
            }
            return true;
        }

        public SecurityElement? SearchForChildByTag(string tag)
        {
            ArgumentNullException.ThrowIfNull(tag);
            if (_children is null)
            {
                return null;
            }
            foreach (SecurityElement child in _children)
            {
                if (child._tag == tag)
                {
                    return child;
                }
            }
            return null;
        }

        public string? SearchForTextOfTag(string tag)
        {
            ArgumentNullException.ThrowIfNull(tag);
            if (_tag == tag)
            {
                return _text;
            }
            if (_children is null)
            {
                return null;
            }
            foreach (SecurityElement child in _children)
            {
                string? found = child.SearchForTextOfTag(tag);
                if (found is not null)
                {
                    return found;
                }
            }
            return null;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            AppendTo(sb);
            return sb.ToString();
        }

        private void AppendTo(StringBuilder sb)
        {
            sb.Append('<');
            sb.Append(_tag);

            if (_attributes is not null)
            {
                foreach (KeyValuePair<string, string> kvp in _attributes)
                {
                    sb.Append(' ');
                    sb.Append(kvp.Key);
                    sb.Append("=\"");
                    sb.Append(Escape(kvp.Value));
                    sb.Append('"');
                }
            }

            bool hasText = _text is not null;
            bool hasChildren = _children is not null && _children.Count > 0;

            if (!hasText && !hasChildren)
            {
                sb.Append(" />");
                return;
            }

            sb.Append('>');
            if (hasText)
            {
                sb.Append(Escape(_text));
            }
            if (hasChildren)
            {
                foreach (SecurityElement child in _children!)
                {
                    child.AppendTo(sb);
                }
            }
            sb.Append("</");
            sb.Append(_tag);
            sb.Append('>');
        }

        private static SecurityElement ParseElement(string xml, ref int index)
        {
            SkipWhitespace(xml, ref index);
            if (index >= xml.Length || xml[index] != '<')
            {
                throw new ArgumentException("Invalid XML: expected '<'.");
            }
            index++;

            int tagStart = index;
            while (index < xml.Length && !char.IsWhiteSpace(xml[index]) && xml[index] != '>' && xml[index] != '/')
            {
                index++;
            }
            string tag = xml[tagStart..index];
            if (!IsValidTag(tag))
            {
                throw new ArgumentException("Invalid XML tag.");
            }

            var element = new SecurityElement(tag);

            while (index < xml.Length)
            {
                SkipWhitespace(xml, ref index);
                if (index >= xml.Length)
                {
                    throw new ArgumentException("Invalid XML: unexpected end of input.");
                }
                if (xml[index] == '/')
                {
                    index++;
                    if (index >= xml.Length || xml[index] != '>')
                    {
                        throw new ArgumentException("Invalid XML: expected '>'.");
                    }
                    index++;
                    return element;
                }
                if (xml[index] == '>')
                {
                    index++;
                    break;
                }

                int attrStart = index;
                while (index < xml.Length && xml[index] != '=' && !char.IsWhiteSpace(xml[index]) && xml[index] != '>' && xml[index] != '/')
                {
                    index++;
                }
                string attrName = xml[attrStart..index];
                SkipWhitespace(xml, ref index);
                if (index >= xml.Length || xml[index] != '=')
                {
                    throw new ArgumentException("Invalid XML: expected '='.");
                }
                index++;
                SkipWhitespace(xml, ref index);
                if (index >= xml.Length || (xml[index] != '"' && xml[index] != '\''))
                {
                    throw new ArgumentException("Invalid XML: expected quote.");
                }
                char quote = xml[index++];
                int valStart = index;
                while (index < xml.Length && xml[index] != quote)
                {
                    index++;
                }
                if (index >= xml.Length)
                {
                    throw new ArgumentException("Invalid XML: unterminated attribute.");
                }
                string attrValue = Unescape(xml[valStart..index]);
                index++;
                element.AddAttribute(attrName, attrValue);
            }

            var textBuilder = new StringBuilder();
            while (index < xml.Length)
            {
                if (xml[index] == '<')
                {
                    if (index + 1 < xml.Length && xml[index + 1] == '/')
                    {
                        index += 2;
                        int endTagStart = index;
                        while (index < xml.Length && xml[index] != '>')
                        {
                            index++;
                        }
                        if (index >= xml.Length)
                        {
                            throw new ArgumentException("Invalid XML: unterminated closing tag.");
                        }
                        string endTag = xml[endTagStart..index].Trim();
                        index++;
                        if (endTag != tag)
                        {
                            throw new ArgumentException($"Mismatched closing tag '{endTag}' for '{tag}'.");
                        }
                        if (textBuilder.Length > 0)
                        {
                            element._text = textBuilder.ToString();
                        }
                        return element;
                    }
                    else
                    {
                        if (textBuilder.Length > 0)
                        {
                            element._text = textBuilder.ToString();
                            textBuilder.Clear();
                        }
                        element.AddChild(ParseElement(xml, ref index));
                    }
                }
                else
                {
                    int textStart = index;
                    while (index < xml.Length && xml[index] != '<')
                    {
                        index++;
                    }
                    textBuilder.Append(Unescape(xml[textStart..index]));
                }
            }

            throw new ArgumentException($"Missing closing tag for '{tag}'.");
        }

        private static void SkipWhitespace(string s, ref int index)
        {
            while (index < s.Length && char.IsWhiteSpace(s[index]))
            {
                index++;
            }
        }

        private static string Unescape(string s)
        {
            if (!s.Contains('&'))
            {
                return s;
            }
            return s
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&quot;", "\"")
                .Replace("&apos;", "'")
                .Replace("&amp;", "&");
        }
    }

    public class SecurityException : SystemException
    {
        public SecurityException()
            : base("Security error.")
        {
        }

        public SecurityException(string? message)
            : base(message)
        {
        }

        public SecurityException(string? message, Exception? inner)
            : base(message, inner)
        {
        }

        public SecurityException(string? message, Type? type)
            : base(message)
        {
            PermissionType = type;
        }

        public SecurityException(string? message, Type? type, string? state)
            : base(message)
        {
            PermissionType = type;
            PermissionState = state;
        }

        public Type? PermissionType { get; set; }
        public object? Demanded { get; set; }
        public object? DenySetInstance { get; set; }
        public object? PermitOnlySetInstance { get; set; }
        public string? GrantedSet { get; set; }
        public string? PermissionState { get; set; }
        public string? RefusedSet { get; set; }
        public string? Url { get; set; }

        [Obsolete("This API supports obsolete formatter-based serialization.", DiagnosticId = "SYSLIB0051")]
        public override void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            throw new PlatformNotSupportedException();
        }

        public override string ToString()
        {
            return base.ToString();
        }
    }
}

namespace System.Runtime.Versioning
{
    public sealed class FrameworkName : IEquatable<FrameworkName>
    {
        public FrameworkName(string frameworkName)
        {
            ArgumentNullException.ThrowIfNull(frameworkName);
            if (frameworkName.Length == 0)
            {
                throw new ArgumentException("Framework name cannot be empty.", nameof(frameworkName));
            }

            string[] parts = frameworkName.Split(',');
            if (parts.Length < 2 || parts.Length > 3)
            {
                throw new ArgumentException("Invalid framework name format.", nameof(frameworkName));
            }

            Identifier = parts[0].Trim();
            if (Identifier.Length == 0)
            {
                throw new ArgumentException("Framework identifier cannot be empty.", nameof(frameworkName));
            }

            Version? version = null;
            string? profile = null;

            for (int i = 1; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                int eq = part.IndexOf('=');
                if (eq <= 0)
                {
                    throw new ArgumentException("Invalid framework name component.", nameof(frameworkName));
                }

                string key = part[..eq].Trim();
                string value = part[(eq + 1)..].Trim();

                if (key.Equals("Version", StringComparison.OrdinalIgnoreCase))
                {
                    if (value.StartsWith('v') || value.StartsWith('V'))
                    {
                        value = value[1..];
                    }
                    version = Version.Parse(value);
                }
                else if (key.Equals("Profile", StringComparison.OrdinalIgnoreCase))
                {
                    profile = value;
                }
                else
                {
                    throw new ArgumentException($"Unknown framework name component '{key}'.", nameof(frameworkName));
                }
            }

            if (version is null)
            {
                throw new ArgumentException("Framework name is missing Version.", nameof(frameworkName));
            }

            Version = version;
            Profile = profile ?? string.Empty;
            FullName = string.IsNullOrEmpty(Profile)
                ? $"{Identifier},Version=v{Version}"
                : $"{Identifier},Version=v{Version},Profile={Profile}";
        }

        public FrameworkName(string identifier, Version version)
            : this(identifier, version, null)
        {
        }

        public FrameworkName(string identifier, Version version, string? profile)
        {
            ArgumentNullException.ThrowIfNull(identifier);
            ArgumentNullException.ThrowIfNull(version);

            string trimmedId = identifier.Trim();
            if (trimmedId.Length == 0)
            {
                throw new ArgumentException("Framework identifier cannot be empty.", nameof(identifier));
            }

            Identifier = trimmedId;
            Version = version;
            Profile = profile ?? string.Empty;
            FullName = string.IsNullOrEmpty(Profile)
                ? $"{Identifier},Version=v{Version}"
                : $"{Identifier},Version=v{Version},Profile={Profile}";
        }

        public string Identifier { get; }
        public Version Version { get; }
        public string Profile { get; }
        public string FullName { get; }

        public bool Equals(FrameworkName? other)
        {
            if (other is null)
            {
                return false;
            }
            if (ReferenceEquals(this, other))
            {
                return true;
            }
            return Identifier == other.Identifier
                && Version == other.Version
                && Profile == other.Profile;
        }

        public override bool Equals(object? obj) => Equals(obj as FrameworkName);

        public override int GetHashCode() => HashCode.Combine(Identifier, Version, Profile);

        public override string ToString() => FullName;

        public static bool operator ==(FrameworkName? left, FrameworkName? right)
        {
            if (left is null)
            {
                return right is null;
            }
            return left.Equals(right);
        }

        public static bool operator !=(FrameworkName? left, FrameworkName? right) => !(left == right);
    }
}

namespace System.Globalization
{
    public partial class CultureNotFoundException : ArgumentException
    {
        public CultureNotFoundException()
            : base("Culture is not supported.")
        {
        }

        public CultureNotFoundException(string? message)
            : base(message)
        {
        }

        public CultureNotFoundException(string? message, Exception? innerException)
            : base(message, innerException)
        {
        }

        public CultureNotFoundException(string? paramName, string? message)
            : base(message, paramName)
        {
        }

        public CultureNotFoundException(string? message, string? invalidCultureName, Exception? innerException)
            : base(message, innerException)
        {
            InvalidCultureName = invalidCultureName;
        }

        public CultureNotFoundException(string? paramName, string? invalidCultureName, string? message)
            : base(message, paramName)
        {
            InvalidCultureName = invalidCultureName;
        }

        public CultureNotFoundException(string? message, int invalidCultureId, Exception? innerException)
            : base(message, innerException)
        {
            InvalidCultureId = invalidCultureId;
        }

        public CultureNotFoundException(string? paramName, int invalidCultureId, string? message)
            : base(message, paramName)
        {
            InvalidCultureId = invalidCultureId;
        }

        public int? InvalidCultureId { get; }
        public string? InvalidCultureName { get; }

        public override string Message
        {
            get
            {
                string baseMessage = base.Message;
                if (InvalidCultureName is not null)
                {
                    return $"{baseMessage} {InvalidCultureName} is an invalid culture identifier.";
                }
                if (InvalidCultureId is not null)
                {
                    return $"{baseMessage} {InvalidCultureId.Value} (0x{InvalidCultureId.Value:x4}) is an invalid culture identifier.";
                }
                return baseMessage;
            }
        }
    }
}

namespace System
{
    public abstract class TimeZone
    {
        private static TimeZone? s_currentTimeZone;

        protected TimeZone()
        {
        }

        public static TimeZone CurrentTimeZone
        {
            get
            {
                TimeZone? tz = s_currentTimeZone;
                if (tz is null)
                {
                    tz = new CurrentSystemTimeZone();
                    s_currentTimeZone = tz;
                }
                return tz;
            }
        }

        public abstract string DaylightName { get; }
        public abstract string StandardName { get; }

        public abstract Globalization.DaylightTime GetDaylightChanges(int year);
        public abstract TimeSpan GetUtcOffset(DateTime time);

        public virtual bool IsDaylightSavingTime(DateTime time)
        {
            return IsDaylightSavingTime(time, GetDaylightChanges(time.Year));
        }

        public static bool IsDaylightSavingTime(DateTime time, Globalization.DaylightTime daylightTimes)
        {
            ArgumentNullException.ThrowIfNull(daylightTimes);

            DateTime start = daylightTimes.Start;
            DateTime end = daylightTimes.End;
            if (start == end)
            {
                return false;
            }

            if (start < end)
            {
                return time >= start && time < end;
            }

            return time >= start || time < end;
        }

        public virtual DateTime ToLocalTime(DateTime time)
        {
            if (time.Kind == DateTimeKind.Local)
            {
                return time;
            }
            TimeSpan offset = GetUtcOffset(time);
            return new DateTime(time.Ticks + offset.Ticks, DateTimeKind.Local);
        }

        public virtual DateTime ToUniversalTime(DateTime time)
        {
            if (time.Kind == DateTimeKind.Utc)
            {
                return time;
            }
            TimeSpan offset = GetUtcOffset(time);
            return new DateTime(time.Ticks - offset.Ticks, DateTimeKind.Utc);
        }

        private sealed class CurrentSystemTimeZone : TimeZone
        {
            public override string StandardName => TimeZoneInfo.Local.StandardName;
            public override string DaylightName => TimeZoneInfo.Local.DaylightName;

            public override Globalization.DaylightTime GetDaylightChanges(int year)
            {
                return new Globalization.DaylightTime(DateTime.MinValue, DateTime.MinValue, TimeSpan.Zero);
            }

            public override TimeSpan GetUtcOffset(DateTime time)
            {
                return TimeZoneInfo.Local.GetUtcOffset(time);
            }
        }
    }
}

namespace System.Threading
{
    public partial class WaitHandle
    {
        public const int WaitTimeout = 258;
        private const int MaxWaitHandles = 64;
        private const int WaitAbandonedBase = 0x80;

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_sync_wait_multiple")]
        private static extern unsafe int NativeWaitMultiple(IntPtr* handles, int count, int waitAll, int timeoutMs);

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_sync_signal_and_wait")]
        private static extern int NativeSignalAndWait(IntPtr toSignal, IntPtr toWaitOn, int timeoutMs);

        public SafeWaitHandle SafeWaitHandle
        {
            get => GetSafeWaitHandleCore();
            set => SetSafeWaitHandleCore(value);
        }

        public virtual bool WaitOne(TimeSpan timeout, bool exitContext)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }
            return WaitOne((int)totalMs, exitContext);
        }

        public virtual bool WaitOne(int millisecondsTimeout, bool exitContext)
        {
            _ = exitContext;
            return WaitOne(millisecondsTimeout);
        }

        public static bool SignalAndWait(WaitHandle toSignal, WaitHandle toWaitOn)
        {
            return SignalAndWait(toSignal, toWaitOn, TimeSpan.FromMilliseconds(-1), false);
        }

        public static bool SignalAndWait(WaitHandle toSignal, WaitHandle toWaitOn, TimeSpan timeout, bool exitContext)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }
            return SignalAndWait(toSignal, toWaitOn, (int)totalMs, exitContext);
        }

        public static bool SignalAndWait(WaitHandle toSignal, WaitHandle toWaitOn, int millisecondsTimeout, bool exitContext)
        {
            ArgumentNullException.ThrowIfNull(toSignal);
            ArgumentNullException.ThrowIfNull(toWaitOn);
            if (millisecondsTimeout < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
            }
            _ = exitContext;

            IntPtr hSignal = toSignal.Handle;
            IntPtr hWait = toWaitOn.Handle;
            if ((nint)hSignal == (nint)0 || (nint)hSignal == (nint)(-1))
            {
                throw new ObjectDisposedException(nameof(toSignal));
            }
            if ((nint)hWait == (nint)0 || (nint)hWait == (nint)(-1))
            {
                throw new ObjectDisposedException(nameof(toWaitOn));
            }

            int r = NativeSignalAndWait(hSignal, hWait, millisecondsTimeout);
            if (r == 0)
            {
                return true;
            }
            if (r == WaitTimeout)
            {
                return false;
            }
            if (r == WaitAbandonedBase)
            {
                throw new AbandonedMutexException();
            }
            throw new InvalidOperationException("SignalObjectAndWait failed.");
        }

        public static bool WaitAll(WaitHandle[] waitHandles)
        {
            return WaitAll(waitHandles, TimeSpan.FromMilliseconds(-1), false);
        }

        public static bool WaitAll(WaitHandle[] waitHandles, TimeSpan timeout)
        {
            return WaitAll(waitHandles, timeout, false);
        }

        public static bool WaitAll(WaitHandle[] waitHandles, TimeSpan timeout, bool exitContext)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }
            return WaitAll(waitHandles, (int)totalMs, exitContext);
        }

        public static bool WaitAll(WaitHandle[] waitHandles, int millisecondsTimeout)
        {
            return WaitAll(waitHandles, millisecondsTimeout, false);
        }

        public static unsafe bool WaitAll(WaitHandle[] waitHandles, int millisecondsTimeout, bool exitContext)
        {
            ArgumentNullException.ThrowIfNull(waitHandles);
            if (waitHandles.Length == 0)
            {
                throw new ArgumentException("Cannot wait on an empty array.", nameof(waitHandles));
            }
            if (waitHandles.Length > MaxWaitHandles)
            {
                throw new NotSupportedException("The number of WaitHandles must be less than or equal to 64.");
            }
            if (millisecondsTimeout < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
            }
            _ = exitContext;

            int count = waitHandles.Length;
            IntPtr* nativeHandles = stackalloc IntPtr[count];
            for (int i = 0; i < count; i++)
            {
                WaitHandle wh = waitHandles[i];
                if (wh is null)
                {
                    throw new ArgumentNullException(nameof(waitHandles));
                }
                IntPtr h = wh.Handle;
                if ((nint)h == (nint)0 || (nint)h == (nint)(-1))
                {
                    throw new ObjectDisposedException(nameof(WaitHandle));
                }
                for (int j = 0; j < i; j++)
                {
                    if (nativeHandles[j] == h)
                    {
                        throw new DuplicateWaitObjectException(nameof(waitHandles), "Duplicate WaitHandle objects are not permitted in WaitAll.");
                    }
                }
                nativeHandles[i] = h;
            }

            int r = NativeWaitMultiple(nativeHandles, count, waitAll: 1, millisecondsTimeout);
            if (r >= 0 && r < count)
            {
                return true;
            }
            if (r == WaitTimeout)
            {
                return false;
            }
            if (r >= WaitAbandonedBase && r < WaitAbandonedBase + count)
            {
                throw new AbandonedMutexException();
            }
            throw new InvalidOperationException("WaitForMultipleObjects failed.");
        }

        public static int WaitAny(WaitHandle[] waitHandles)
        {
            return WaitAny(waitHandles, TimeSpan.FromMilliseconds(-1), false);
        }

        public static int WaitAny(WaitHandle[] waitHandles, TimeSpan timeout)
        {
            return WaitAny(waitHandles, timeout, false);
        }

        public static int WaitAny(WaitHandle[] waitHandles, TimeSpan timeout, bool exitContext)
        {
            long totalMs = (long)timeout.TotalMilliseconds;
            if (totalMs < -1 || totalMs > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }
            return WaitAny(waitHandles, (int)totalMs, exitContext);
        }

        public static int WaitAny(WaitHandle[] waitHandles, int millisecondsTimeout)
        {
            return WaitAny(waitHandles, millisecondsTimeout, false);
        }

        public static unsafe int WaitAny(WaitHandle[] waitHandles, int millisecondsTimeout, bool exitContext)
        {
            ArgumentNullException.ThrowIfNull(waitHandles);
            if (waitHandles.Length == 0)
            {
                throw new ArgumentException("Cannot wait on an empty array.", nameof(waitHandles));
            }
            if (waitHandles.Length > MaxWaitHandles)
            {
                throw new NotSupportedException("The number of WaitHandles must be less than or equal to 64.");
            }
            if (millisecondsTimeout < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(millisecondsTimeout));
            }
            _ = exitContext;

            int count = waitHandles.Length;
            IntPtr* nativeHandles = stackalloc IntPtr[count];
            for (int i = 0; i < count; i++)
            {
                WaitHandle wh = waitHandles[i];
                if (wh is null)
                {
                    throw new ArgumentNullException(nameof(waitHandles));
                }
                IntPtr h = wh.Handle;
                if ((nint)h == (nint)0 || (nint)h == (nint)(-1))
                {
                    throw new ObjectDisposedException(nameof(WaitHandle));
                }
                nativeHandles[i] = h;
            }

            int r = NativeWaitMultiple(nativeHandles, count, waitAll: 0, millisecondsTimeout);
            if (r >= 0 && r < count)
            {
                return r;
            }
            if (r == WaitTimeout)
            {
                return WaitTimeout;
            }
            if (r >= WaitAbandonedBase && r < WaitAbandonedBase + count)
            {
                int idx = r - WaitAbandonedBase;
                throw new AbandonedMutexException(idx, waitHandles[idx]);
            }
            throw new InvalidOperationException("WaitForMultipleObjects failed.");
        }
    }

    public partial class Timer
    {
        public static long ActiveCount => Volatile.Read(ref s_activeCount);

        public Timer(TimerCallback callback)
            : this(callback, null, TimeSpan.FromMilliseconds(-1), TimeSpan.FromMilliseconds(-1))
        {
        }

        public Timer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            : this(callback, state, (long)dueTime.TotalMilliseconds, (long)period.TotalMilliseconds)
        {
        }

        public Timer(TimerCallback callback, object? state, int dueTime, int period)
            : this(callback, state, (long)dueTime, (long)period)
        {
        }

        public Timer(TimerCallback callback, object? state, long dueTime, long period)
        {
            ArgumentNullException.ThrowIfNull(callback);
            if (dueTime < -1 || dueTime > MaxSupportedTimeout)
                throw new ArgumentOutOfRangeException(nameof(dueTime));
            if (period < -1 || period > MaxSupportedTimeout)
                throw new ArgumentOutOfRangeException(nameof(period));

            _callback = callback;
            _state = state!;
            _dueTimeMs = dueTime;
            _periodMs = period;
            Interlocked.Increment(ref s_activeCount);

            _sync.Enter();
            try
            {
                StartWorkerIfNeededLocked();
            }
            finally { _sync.Exit(); }
        }
        public Timer(TimerCallback callback, object? state, uint dueTime, uint period)
            : this(callback, state, (long)dueTime, (long)period)
        {
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            return Change((long)dueTime.TotalMilliseconds, (long)period.TotalMilliseconds);
        }

        public bool Change(long dueTime, long period)
        {
            if (dueTime < -1 || dueTime > MaxSupportedTimeout)
                throw new ArgumentOutOfRangeException(nameof(dueTime));
            if (period < -1 || period > MaxSupportedTimeout)
                throw new ArgumentOutOfRangeException(nameof(period));

            _sync.Enter();
            try
            {
                if (_disposed != 0) return false;
                _dueTimeMs = dueTime;
                _periodMs = period;
                _changeVersion++;
                StartWorkerIfNeededLocked();
                return true;
            }
            finally { _sync.Exit(); }
        }
        public bool Change(uint dueTime, uint period)
        {
            return Change((long)dueTime, (long)period);
        }

        [System.Runtime.InteropServices.DllImport("illvm_runtime", EntryPoint = "illvm_pal_event_set")]
        private static extern void NativeTimerNotifyEventSet(IntPtr handle);

        public bool Dispose(WaitHandle notifyObject)
        {
            ArgumentNullException.ThrowIfNull(notifyObject);
            bool disposedNow = DisposeCore();
            if (notifyObject is EventWaitHandle eventWaitHandle)
            {
                eventWaitHandle.Set();
            }
            else if (notifyObject is Semaphore semaphore)
            {
                semaphore.Release();
            }
            else if (notifyObject is Mutex mutex)
            {
                try { mutex.ReleaseMutex(); } catch { }
            }
            else
            {
                IntPtr h = notifyObject.Handle;
                if (h != IntPtr.Zero)
                    NativeTimerNotifyEventSet(h);
            }
            return disposedNow;
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

namespace System.Threading.Tasks
{
    public class ConcurrentExclusiveSchedulerPair
    {
        private readonly object _lock = new();
        private readonly TaskScheduler _underlyingScheduler;
        private readonly int _maxConcurrencyLevel;
        private readonly int _maxItemsPerTask;
        private readonly Queue<Task> _concurrentQueue = new();
        private readonly Queue<Task> _exclusiveQueue = new();
        private readonly TaskCompletionSource _completionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _activeConcurrentTasks;
        private bool _activeExclusiveTask;
        private bool _processingScheduled;
        private bool _completing;

        public ConcurrentExclusiveSchedulerPair()
            : this(TaskScheduler.Current, Environment.ProcessorCount, -1)
        {
        }

        public ConcurrentExclusiveSchedulerPair(TaskScheduler taskScheduler)
            : this(taskScheduler, Environment.ProcessorCount, -1)
        {
        }

        public ConcurrentExclusiveSchedulerPair(TaskScheduler taskScheduler, int maxConcurrencyLevel)
            : this(taskScheduler, maxConcurrencyLevel, -1)
        {
        }

        public ConcurrentExclusiveSchedulerPair(TaskScheduler taskScheduler, int maxConcurrencyLevel, int maxItemsPerTask)
        {
            ArgumentNullException.ThrowIfNull(taskScheduler);
            if (maxConcurrencyLevel == 0 || maxConcurrencyLevel < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxConcurrencyLevel));
            }
            if (maxItemsPerTask == 0 || maxItemsPerTask < -1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxItemsPerTask));
            }

            _underlyingScheduler = taskScheduler;
            _maxConcurrencyLevel = maxConcurrencyLevel == -1 ? int.MaxValue : maxConcurrencyLevel;
            _maxItemsPerTask = maxItemsPerTask == -1 ? int.MaxValue : maxItemsPerTask;
            ConcurrentScheduler = new ConcurrentTasksScheduler(this);
            ExclusiveScheduler = new ExclusiveTasksScheduler(this);
        }

        public Task Completion => _completionSource.Task;
        public TaskScheduler ConcurrentScheduler { get; }
        public TaskScheduler ExclusiveScheduler { get; }

        public void Complete()
        {
            lock (_lock)
            {
                _completing = true;
                CheckCompletionLocked();
            }
        }

        private void QueueConcurrent(Task task)
        {
            lock (_lock)
            {
                if (_completing)
                {
                    throw new InvalidOperationException("Scheduler pair is completing.");
                }
                _concurrentQueue.Enqueue(task);
                RequestDrainLocked();
            }
        }

        private void QueueExclusive(Task task)
        {
            lock (_lock)
            {
                if (_completing)
                {
                    throw new InvalidOperationException("Scheduler pair is completing.");
                }
                _exclusiveQueue.Enqueue(task);
                RequestDrainLocked();
            }
        }

        private void RequestDrainLocked()
        {
            if (_processingScheduled)
            {
                return;
            }
            _processingScheduled = true;
            Task.Factory.StartNew(DrainLoop, CancellationToken.None, TaskCreationOptions.None, _underlyingScheduler);
        }

        private void DrainLoop()
        {
            while (true)
            {
                Task? nextTask = null;
                bool isExclusive = false;

                lock (_lock)
                {
                    if (!_activeExclusiveTask && _activeConcurrentTasks == 0 && _exclusiveQueue.Count > 0)
                    {
                        nextTask = _exclusiveQueue.Dequeue();
                        _activeExclusiveTask = true;
                        isExclusive = true;
                    }
                    else if (!_activeExclusiveTask && _activeConcurrentTasks < _maxConcurrencyLevel && _concurrentQueue.Count > 0)
                    {
                        nextTask = _concurrentQueue.Dequeue();
                        _activeConcurrentTasks++;
                        isExclusive = false;
                    }
                    else
                    {
                        _processingScheduled = false;
                        CheckCompletionLocked();
                        return;
                    }
                }

                int itemsExecuted = 0;
                while (nextTask is not null)
                {
                    if (isExclusive)
                    {
                        ExclusiveTasksScheduler.ExecuteTaskInlineInternal(nextTask);
                    }
                    else
                    {
                        ConcurrentTasksScheduler.ExecuteTaskInlineInternal(nextTask);
                    }

                    itemsExecuted++;
                    if (itemsExecuted >= _maxItemsPerTask)
                    {
                        break;
                    }

                    lock (_lock)
                    {
                        if (isExclusive)
                        {
                            if (_exclusiveQueue.Count > 0 && _concurrentQueue.Count == 0)
                            {
                                nextTask = _exclusiveQueue.Dequeue();
                            }
                            else
                            {
                                nextTask = null;
                            }
                        }
                        else
                        {
                            if (!_activeExclusiveTask && _concurrentQueue.Count > 0)
                            {
                                nextTask = _concurrentQueue.Dequeue();
                            }
                            else
                            {
                                nextTask = null;
                            }
                        }
                    }
                }

                lock (_lock)
                {
                    if (isExclusive)
                    {
                        _activeExclusiveTask = false;
                    }
                    else
                    {
                        _activeConcurrentTasks--;
                    }
                }
            }
        }

        private void CheckCompletionLocked()
        {
            if (_completing && !_activeExclusiveTask && _activeConcurrentTasks == 0 && _exclusiveQueue.Count == 0 && _concurrentQueue.Count == 0)
            {
                _completionSource.TrySetResult();
            }
        }

        private sealed class ConcurrentTasksScheduler : TaskScheduler
        {
            private readonly ConcurrentExclusiveSchedulerPair _pair;

            public ConcurrentTasksScheduler(ConcurrentExclusiveSchedulerPair pair) => _pair = pair;

            public override int MaximumConcurrencyLevel => _pair._maxConcurrencyLevel;

            internal void QueueTask(Task task) => _pair.QueueConcurrent(task);

            internal bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
            {
                lock (_pair._lock)
                {
                    if (_pair._activeExclusiveTask || _pair._completing)
                    {
                        return false;
                    }
                    _pair._activeConcurrentTasks++;
                }

                try
                {
                    return false;
                }
                finally
                {
                    lock (_pair._lock)
                    {
                        _pair._activeConcurrentTasks--;
                        _pair.CheckCompletionLocked();
                    }
                }
            }

            internal IEnumerable<Task>? GetScheduledTasks()
            {
                lock (_pair._lock)
                {
                    return _pair._concurrentQueue.ToArray();
                }
            }

            internal static void ExecuteTaskInlineInternal(Task task)
            {
                // Invoked from DrainLoop under pair scheduler.
            }
        }

        private sealed class ExclusiveTasksScheduler : TaskScheduler
        {
            private readonly ConcurrentExclusiveSchedulerPair _pair;

            public ExclusiveTasksScheduler(ConcurrentExclusiveSchedulerPair pair) => _pair = pair;

            public override int MaximumConcurrencyLevel => 1;

            internal void QueueTask(Task task) => _pair.QueueExclusive(task);

            internal bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
            {
                lock (_pair._lock)
                {
                    if (_pair._activeExclusiveTask || _pair._activeConcurrentTasks > 0 || _pair._completing)
                    {
                        return false;
                    }
                    _pair._activeExclusiveTask = true;
                }

                try
                {
                    return false;
                }
                finally
                {
                    lock (_pair._lock)
                    {
                        _pair._activeExclusiveTask = false;
                        _pair.CheckCompletionLocked();
                    }
                }
            }

            internal IEnumerable<Task>? GetScheduledTasks()
            {
                lock (_pair._lock)
                {
                    return _pair._exclusiveQueue.ToArray();
                }
            }

            internal static void ExecuteTaskInlineInternal(Task task)
            {
                // Invoked from DrainLoop under pair scheduler.
            }
        }
    }
}
