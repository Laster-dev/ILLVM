using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace System.Text.RegularExpressions
{
    public class Capture
    {
        protected readonly string _text;
        public int Index { get; }
        public int Length { get; }
        public string Value => _text == null || Length <= 0 ? string.Empty : _text.Substring(Index, Length);
        public ReadOnlySpan<char> ValueSpan => Value.AsSpan();

        internal Capture(string text, int index, int length)
        {
            _text = text;
            Index = index;
            Length = length;
        }

        public override string ToString() => Value;
    }

    public class CaptureCollection : IReadOnlyList<Capture>
    {
        private readonly Capture[] _items;
        internal CaptureCollection(Capture[] items) { _items = items ?? Array.Empty<Capture>(); }
        public int Count => _items.Length;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public Capture this[int i] => _items[i];

        public void CopyTo(Array array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            _items.CopyTo(array, arrayIndex);
        }

        public void CopyTo(Capture[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            Array.Copy(_items, 0, array, arrayIndex, _items.Length);
        }

        public IEnumerator GetEnumerator() => new ArrayEnum(_items);
        IEnumerator<Capture> IEnumerable<Capture>.GetEnumerator() => new ArrayEnum(_items);

        private sealed class ArrayEnum : IEnumerator<Capture>
        {
            private readonly Capture[] _a; private int _i = -1;
            public ArrayEnum(Capture[] a) { _a = a; }
            public Capture Current => _a[_i];
            object IEnumerator.Current => Current;
            public bool MoveNext() { _i++; return _i < _a.Length; }
            public void Reset() => _i = -1;
            public void Dispose() { }
        }
    }

    public class Group : Capture
    {
        internal static readonly Group EmptyGroup = new Group(string.Empty, 0, 0, false, string.Empty);

        public bool Success { get; }
        public string Name { get; }
        public CaptureCollection Captures => Success
            ? new CaptureCollection(new Capture[] { new Capture(_text, Index, Length) })
            : new CaptureCollection(Array.Empty<Capture>());

        internal Group(string text, int index, int length, bool success, string name)
            : base(text, index, length)
        {
            Success = success;
            Name = name ?? string.Empty;
        }

        public static Group Synchronized(Group inner)
        {
            if (inner == null) throw new ArgumentNullException("inner");
            return inner;
        }
    }

    public class GroupCollection : IReadOnlyList<Group>
    {
        private readonly Group[] _groups;
        private readonly CompiledRegex _compiled;

        internal GroupCollection(Group[] groups, CompiledRegex compiled)
        {
            _groups = groups ?? Array.Empty<Group>();
            _compiled = compiled;
        }

        public int Count => _groups.Length;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;

        public Group this[int groupnum]
            => (groupnum >= 0 && groupnum < _groups.Length) ? _groups[groupnum] : Group.EmptyGroup;

        public Group this[string groupname]
        {
            get
            {
                if (_compiled == null || groupname == null) return Group.EmptyGroup;
                int num = _compiled.GroupNumberFromName(groupname);
                return num >= 0 ? this[num] : Group.EmptyGroup;
            }
        }

        public IEnumerable<string> Keys
        {
            get
            {
                var keys = new List<string>(_groups.Length);
                for (int i = 0; i < _groups.Length; i++)
                    keys.Add(_groups[i].Name);
                return keys;
            }
        }

        public IEnumerable<Group> Values => _groups;

        public bool ContainsKey(string groupname)
        {
            if (groupname == null) return false;
            if (_compiled != null)
                return _compiled.GroupNumberFromName(groupname) >= 0;
            for (int i = 0; i < _groups.Length; i++)
                if (_groups[i].Name == groupname) return true;
            return false;
        }

        public bool TryGetValue(string groupname, out Group value)
        {
            if (groupname != null)
            {
                if (_compiled != null)
                {
                    int num = _compiled.GroupNumberFromName(groupname);
                    if (num >= 0 && num < _groups.Length)
                    {
                        value = _groups[num];
                        return true;
                    }
                }
                else
                {
                    for (int i = 0; i < _groups.Length; i++)
                    {
                        if (_groups[i].Name == groupname)
                        {
                            value = _groups[i];
                            return true;
                        }
                    }
                }
            }
            value = null;
            return false;
        }

        public void CopyTo(Array array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            _groups.CopyTo(array, arrayIndex);
        }

        public void CopyTo(Group[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            Array.Copy(_groups, 0, array, arrayIndex, _groups.Length);
        }

        public IEnumerator GetEnumerator() => new GroupEnum(_groups);
        IEnumerator<Group> IEnumerable<Group>.GetEnumerator() => new GroupEnum(_groups);

        private sealed class GroupEnum : IEnumerator<Group>
        {
            private readonly Group[] _g; private int _i = -1;
            public GroupEnum(Group[] g) { _g = g; }
            public Group Current => _g[_i];
            object IEnumerator.Current => Current;
            public bool MoveNext() { _i++; return _i < _g.Length; }
            public void Reset() => _i = -1;
            public void Dispose() { }
        }
    }

    public class Match : Group
    {
        private static Match s_empty;
        public static Match Empty
        {
            get
            {
                if (s_empty == null) s_empty = new Match(null, string.Empty, 0, 0, 0, 0, false, null, null);
                return s_empty;
            }
        }

        private readonly Regex _regex;
        private readonly int _textBeg;
        private readonly int _textEnd;
        private readonly GroupCollection _groups;

        internal Match(Regex regex, string text, int textBeg, int textEnd, int index, int length, bool success, int[] gStarts, int[] gLengths)
            : base(text, index, length, success, "0")
        {
            _regex = regex;
            _textBeg = textBeg;
            _textEnd = textEnd;
            if (success && regex != null && gStarts != null)
            {
                Group[] arr = new Group[gStarts.Length];
                arr[0] = new Group(text, index, length, true, "0");
                for (int i = 1; i < gStarts.Length; i++)
                {
                    bool ok = gStarts[i] >= 0;
                    arr[i] = new Group(text, ok ? gStarts[i] : 0, ok ? gLengths[i] : 0, ok, regex.GroupNameFromNumber(i));
                }
                _groups = new GroupCollection(arr, regex._compiled);
            }
            else
            {
                _groups = new GroupCollection(new Group[] { Group.EmptyGroup }, regex != null ? regex._compiled : null);
            }
        }

        public virtual GroupCollection Groups => _groups;

        public Match NextMatch()
        {
            if (!Success || _regex == null) return Empty;
            int nextStart = Length == 0 ? Index + 1 : Index + Length;
            if (nextStart > _textEnd) return Empty;
            return _regex.MatchInternal(_text, _textBeg, _textEnd, nextStart);
        }

        public virtual string Result(string replacement)
        {
            if (replacement == null) throw new ArgumentNullException("replacement");
            if (!Success) throw new InvalidOperationException("Cannot format Result on an unsuccessful Match.");
            return ExpandReplacement(replacement);
        }

        internal string ExpandReplacement(string replacement)
        {
            var sb = new StringBuilder(replacement.Length);
            for (int i = 0; i < replacement.Length; i++)
            {
                if (replacement[i] != '$' || i + 1 >= replacement.Length)
                {
                    sb.Append(replacement[i]);
                    continue;
                }
                char next = replacement[i + 1];
                if (next == '$') { sb.Append('$'); i++; }
                else if (next == '&') { sb.Append(Value); i++; }
                else if (next == '`') { sb.Append(_text.Substring(0, Index)); i++; }
                else if (next == '\'') { sb.Append(_text.Substring(Index + Length)); i++; }
                else if (next >= '0' && next <= '9')
                {
                    int num = next - '0';
                    i++;
                    sb.Append(Groups[num].Value);
                }
                else if (next == '{')
                {
                    int close = replacement.IndexOf('}', i + 2);
                    if (close > i + 2)
                    {
                        string name = replacement.Substring(i + 2, close - (i + 2));
                        if (int.TryParse(name, out int num)) sb.Append(Groups[num].Value);
                        else sb.Append(Groups[name].Value);
                        i = close;
                    }
                    else sb.Append('$');
                }
                else sb.Append('$');
            }
            return sb.ToString();
        }

        public static Match Synchronized(Match inner)
        {
            if (inner == null) throw new ArgumentNullException("inner");
            return inner;
        }
    }

    public class MatchCollection : IReadOnlyList<Match>
    {
        private readonly Match[] _matches;
        internal MatchCollection(Match[] matches) { _matches = matches ?? Array.Empty<Match>(); }
        public int Count => _matches.Length;
        public bool IsReadOnly => true;
        public bool IsSynchronized => false;
        public object SyncRoot => this;
        public Match this[int i] => _matches[i];

        public void CopyTo(Array array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            _matches.CopyTo(array, arrayIndex);
        }

        public void CopyTo(Match[] array, int arrayIndex)
        {
            if (array == null) throw new ArgumentNullException("array");
            Array.Copy(_matches, 0, array, arrayIndex, _matches.Length);
        }

        public IEnumerator GetEnumerator() => new MatchEnum(_matches);
        IEnumerator<Match> IEnumerable<Match>.GetEnumerator() => new MatchEnum(_matches);

        private sealed class MatchEnum : IEnumerator<Match>
        {
            private readonly Match[] _m; private int _i = -1;
            public MatchEnum(Match[] m) { _m = m; }
            public Match Current => _m[_i];
            object IEnumerator.Current => Current;
            public bool MoveNext() { _i++; return _i < _m.Length; }
            public void Reset() => _i = -1;
            public void Dispose() { }
        }
    }

    /// <summary>
    /// 标准正则表达式引擎（对齐 .NET 11 System.Text.RegularExpressions.Regex，纯 C# 零反射、零 CRT、零 GC）。
    /// </summary>
    public class Regex
    {
        public static readonly TimeSpan InfiniteMatchTimeout = TimeSpan.FromMilliseconds(-1);
        public static int CacheSize { get; set; } = 15;

        protected internal string pattern;
        protected internal RegexOptions roptions;
        protected internal TimeSpan internalMatchTimeout;
        protected internal RegexRunnerFactory factory;
        protected internal int capsize;

        internal CompiledRegex _compiled;
        private RegexRunner _cachedRunner;
        private readonly TimeSpan _timeout;

        protected Regex()
        {
            internalMatchTimeout = InfiniteMatchTimeout;
            _timeout = InfiniteMatchTimeout;
        }

        protected static void ValidateMatchTimeout(TimeSpan matchTimeout) { }

        private CompiledRegex EnsureCompiled()
            => _compiled ?? (_compiled = new CompiledRegex(pattern ?? string.Empty, roptions));

        public Regex(string pattern) : this(pattern, RegexOptions.None, InfiniteMatchTimeout) { }
        public Regex(string pattern, RegexOptions options) : this(pattern, options, InfiniteMatchTimeout) { }
        public Regex(string pattern, RegexOptions options, TimeSpan matchTimeout)
        {
            if (pattern == null) throw new ArgumentNullException("pattern");
            this.pattern = pattern;
            this.roptions = options;
            this.internalMatchTimeout = matchTimeout;
            _compiled = new CompiledRegex(pattern, options);
            _timeout = matchTimeout;
        }

        public RegexOptions Options => factory != null ? roptions : EnsureCompiled().Options;
        public TimeSpan MatchTimeout => _timeout;
        public bool RightToLeft => (Options & RegexOptions.RightToLeft) != 0;
        public override string ToString() => pattern ?? EnsureCompiled().Pattern;

        public string[] GetGroupNames() => EnsureCompiled().GroupNames;
        public int[] GetGroupNumbers() => EnsureCompiled().GroupNumbers;
        public string GroupNameFromNumber(int i) => _compiled != null ? _compiled.GroupNameFromNumber(i) : i.ToString();
        public int GroupNumberFromName(string name) => EnsureCompiled().GroupNumberFromName(name);

        internal Match MatchInternal(string input, int startBound, int endBound, int startAt)
        {
            if (factory != null)
            {
                var runner = _cachedRunner ?? (_cachedRunner = factory.CreateInstance());
                int capCount = capsize > 0 ? capsize : 1;
                runner.ResetForScan(input, startBound, endBound, startAt, capCount);
                runner.InvokeScan(input.AsSpan(startBound, endBound - startBound));
                if (runner.HasMatch0())
                {
                    int mIdx = startBound + runner.GetStart(0);
                    int mLen = runner.GetLength(0);
                    runner.CopyCaptures(startBound, out int[] rgs, out int[] rgl);
                    return new Match(this, input, startBound, endBound, mIdx, mLen, true, rgs, rgl);
                }
                return RegularExpressions.Match.Empty;
            }
            var c = EnsureCompiled();
            if (c.FindMatch(input, startBound, endBound, startAt, out int matchStart, out int matchEnd, out int[] gs, out int[] gl))
                return new Match(this, input, startBound, endBound, matchStart, matchEnd - matchStart, true, gs, gl);
            return RegularExpressions.Match.Empty;
        }

        public bool IsMatch(string input) => Match(input).Success;
        public bool IsMatch(string input, int startat) => Match(input, startat).Success;
        public bool IsMatch(ReadOnlySpan<char> input) => Match(new string(input)).Success;
        public bool IsMatch(ReadOnlySpan<char> input, int startat) => Match(new string(input), startat).Success;

        public Match Match(string input)
        {
            if (input == null) throw new ArgumentNullException("input");
            return MatchInternal(input, 0, input.Length, 0);
        }

        public Match Match(string input, int startat)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (startat < 0 || startat > input.Length) throw new ArgumentOutOfRangeException("startat");
            return MatchInternal(input, 0, input.Length, startat);
        }

        public Match Match(string input, int beginning, int length)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (beginning < 0 || beginning > input.Length) throw new ArgumentOutOfRangeException("beginning");
            if (length < 0 || beginning + length > input.Length) throw new ArgumentOutOfRangeException("length");
            return MatchInternal(input, beginning, beginning + length, beginning);
        }

        public MatchCollection Matches(string input) => Matches(input, 0);

        public MatchCollection Matches(string input, int startat)
        {
            if (input == null) throw new ArgumentNullException("input");
            var list = new List<Match>();
            Match m = Match(input, startat);
            while (m.Success)
            {
                list.Add(m);
                m = m.NextMatch();
            }
            return new MatchCollection(list.ToArray());
        }

        public int Count(string input) => Matches(input).Count;
        public int Count(ReadOnlySpan<char> input) => Matches(new string(input)).Count;
        public int Count(ReadOnlySpan<char> input, int startat) => Matches(new string(input), startat).Count;

        public string Replace(string input, string replacement) => Replace(input, replacement, -1, 0);
        public string Replace(string input, string replacement, int count) => Replace(input, replacement, count, 0);
        public string Replace(string input, string replacement, int count, int startat)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (replacement == null) throw new ArgumentNullException("replacement");
            if (count == 0) return input;
            if (factory != null && replacement.IndexOf('$') < 0)
            {
                var runner = _cachedRunner ?? (_cachedRunner = factory.CreateInstance());
                int capCount = capsize > 0 ? capsize : 1;
                ReadOnlySpan<char> span = input.AsSpan();
                StringBuilder fastSb = null;
                int fastLastEnd = 0;
                int fastReplaced = 0;
                int pos = startat;
                while (pos <= input.Length && (count < 0 || fastReplaced < count))
                {
                    runner.ResetForScan(input, 0, input.Length, pos, capCount);
                    runner.InvokeScan(span);
                    if (!runner.HasMatch0()) break;
                    int mIdx = runner.GetStart(0);
                    int mLen = runner.GetLength(0);
                    if (fastSb == null) fastSb = new StringBuilder(input.Length);
                    if (mIdx > fastLastEnd) fastSb.Append(input, fastLastEnd, mIdx - fastLastEnd);
                    fastSb.Append(replacement);
                    fastLastEnd = mIdx + mLen;
                    fastReplaced++;
                    pos = mLen == 0 ? mIdx + 1 : fastLastEnd;
                }
                if (fastSb == null) return input;
                if (fastLastEnd < input.Length) fastSb.Append(input, fastLastEnd, input.Length - fastLastEnd);
                return fastSb.ToString();
            }
            if (factory == null && replacement.IndexOf('$') < 0 && EnsureCompiled().TryFastReplace(input, replacement, count, startat, out string fastResult))
                return fastResult;
            var sb = new StringBuilder(input.Length);
            int lastEnd = 0;
            int replaced = 0;
            Match m = Match(input, startat);
            while (m.Success && (count < 0 || replaced < count))
            {
                sb.Append(input.Substring(lastEnd, m.Index - lastEnd));
                sb.Append(m.ExpandReplacement(replacement));
                lastEnd = m.Index + m.Length;
                replaced++;
                m = m.NextMatch();
            }
            sb.Append(input.Substring(lastEnd));
            return sb.ToString();
        }

        public string Replace(string input, MatchEvaluator evaluator) => Replace(input, evaluator, -1, 0);
        public string Replace(string input, MatchEvaluator evaluator, int count) => Replace(input, evaluator, count, 0);
        public string Replace(string input, MatchEvaluator evaluator, int count, int startat)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (evaluator == null) throw new ArgumentNullException("evaluator");
            if (count == 0) return input;
            var sb = new StringBuilder(input.Length);
            int lastEnd = 0;
            int replaced = 0;
            Match m = Match(input, startat);
            while (m.Success && (count < 0 || replaced < count))
            {
                sb.Append(input.Substring(lastEnd, m.Index - lastEnd));
                sb.Append(evaluator(m));
                lastEnd = m.Index + m.Length;
                replaced++;
                m = m.NextMatch();
            }
            sb.Append(input.Substring(lastEnd));
            return sb.ToString();
        }

        public string[] Split(string input) => Split(input, 0, 0);
        public string[] Split(string input, int count) => Split(input, count, 0);
        public string[] Split(string input, int count, int startat)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            if (count == 1) return new string[] { input };
            var parts = new List<string>();
            int lastEnd = 0;
            Match m = Match(input, startat);
            while (m.Success && (count == 0 || parts.Count + 1 < count))
            {
                parts.Add(input.Substring(lastEnd, m.Index - lastEnd));
                for (int g = 1; g < m.Groups.Count; g++)
                    if (m.Groups[g].Success) parts.Add(m.Groups[g].Value);
                lastEnd = m.Index + m.Length;
                m = m.NextMatch();
            }
            parts.Add(input.Substring(lastEnd));
            return parts.ToArray();
        }

        public ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char> input) => new ValueMatchEnumerator(this, input, 0);
        public ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char> input, int startat) => new ValueMatchEnumerator(this, input, startat);
        public ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input) => new ValueSplitEnumerator(this, input, 0, 0);
        public ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input, int count) => new ValueSplitEnumerator(this, input, count, 0);
        public ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input, int count, int startat) => new ValueSplitEnumerator(this, input, count, startat);

        public static bool IsMatch(string input, string pattern) => new Regex(pattern).IsMatch(input);
        public static bool IsMatch(string input, string pattern, RegexOptions options) => new Regex(pattern, options).IsMatch(input);
        public static bool IsMatch(string input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).IsMatch(input);
        public static bool IsMatch(ReadOnlySpan<char> input, string pattern) => new Regex(pattern).IsMatch(input);
        public static bool IsMatch(ReadOnlySpan<char> input, string pattern, RegexOptions options) => new Regex(pattern, options).IsMatch(input);
        public static bool IsMatch(ReadOnlySpan<char> input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).IsMatch(input);

        public static Match Match(string input, string pattern) => new Regex(pattern).Match(input);
        public static Match Match(string input, string pattern, RegexOptions options) => new Regex(pattern, options).Match(input);
        public static Match Match(string input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Match(input);

        public static MatchCollection Matches(string input, string pattern) => new Regex(pattern).Matches(input);
        public static MatchCollection Matches(string input, string pattern, RegexOptions options) => new Regex(pattern, options).Matches(input);
        public static MatchCollection Matches(string input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Matches(input);

        public static int Count(string input, string pattern) => new Regex(pattern).Count(input);
        public static int Count(string input, string pattern, RegexOptions options) => new Regex(pattern, options).Count(input);
        public static int Count(string input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Count(input);
        public static int Count(ReadOnlySpan<char> input, string pattern) => new Regex(pattern).Count(input);
        public static int Count(ReadOnlySpan<char> input, string pattern, RegexOptions options) => new Regex(pattern, options).Count(input);
        public static int Count(ReadOnlySpan<char> input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Count(input);

        public static string Replace(string input, string pattern, string replacement) => new Regex(pattern).Replace(input, replacement);
        public static string Replace(string input, string pattern, string replacement, RegexOptions options) => new Regex(pattern, options).Replace(input, replacement);
        public static string Replace(string input, string pattern, string replacement, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Replace(input, replacement);
        public static string Replace(string input, string pattern, MatchEvaluator evaluator) => new Regex(pattern).Replace(input, evaluator);
        public static string Replace(string input, string pattern, MatchEvaluator evaluator, RegexOptions options) => new Regex(pattern, options).Replace(input, evaluator);
        public static string Replace(string input, string pattern, MatchEvaluator evaluator, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Replace(input, evaluator);

        public static string[] Split(string input, string pattern) => new Regex(pattern).Split(input);
        public static string[] Split(string input, string pattern, RegexOptions options) => new Regex(pattern, options).Split(input);
        public static string[] Split(string input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).Split(input);

        public static ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char> input, string pattern) => new Regex(pattern).EnumerateMatches(input);
        public static ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char> input, string pattern, RegexOptions options) => new Regex(pattern, options).EnumerateMatches(input);
        public static ValueMatchEnumerator EnumerateMatches(ReadOnlySpan<char> input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).EnumerateMatches(input);

        public static ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input, string pattern) => new Regex(pattern).EnumerateSplits(input);
        public static ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input, string pattern, RegexOptions options) => new Regex(pattern, options).EnumerateSplits(input);
        public static ValueSplitEnumerator EnumerateSplits(ReadOnlySpan<char> input, string pattern, RegexOptions options, TimeSpan matchTimeout) => new Regex(pattern, options, matchTimeout).EnumerateSplits(input);

        public static string Escape(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            var sb = new StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
            {
                char c = str[i];
                if (c == '\\' || c == '*' || c == '+' || c == '?' || c == '|' || c == '{' || c == '[' || c == '(' || c == ')' || c == '^' || c == '$' || c == '.' || c == '#' || c == ' ')
                {
                    sb.Append('\\');
                    sb.Append(c);
                }
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Unescape(string str)
        {
            if (str == null) throw new ArgumentNullException("str");
            var sb = new StringBuilder(str.Length);
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] == '\\' && i + 1 < str.Length)
                {
                    char n = str[++i];
                    if (n == 'n') sb.Append('\n');
                    else if (n == 'r') sb.Append('\r');
                    else if (n == 't') sb.Append('\t');
                    else if (n == 'f') sb.Append('\f');
                    else if (n == 'v') sb.Append('\v');
                    else sb.Append(n);
                }
                else sb.Append(str[i]);
            }
            return sb.ToString();
        }

        public ref struct ValueMatchEnumerator
        {
            private readonly MatchCollection _matches;
            private int _index;
            internal ValueMatchEnumerator(Regex regex, ReadOnlySpan<char> input, int startat)
            {
                _matches = regex.Matches(new string(input), startat);
                _index = -1;
            }
            public ValueMatch Current => new ValueMatch(_matches[_index].Index, _matches[_index].Length);
            public bool MoveNext() { _index++; return _index < _matches.Count; }
            public ValueMatchEnumerator GetEnumerator() => this;
        }

        public ref struct ValueSplitEnumerator
        {
            private readonly Range[] _ranges;
            private int _index;
            internal ValueSplitEnumerator(Regex regex, ReadOnlySpan<char> input, int count, int startat)
            {
                string s = new string(input);
                var list = new List<Range>();
                int lastEnd = 0;
                Match m = regex.Match(s, startat);
                while (m.Success && (count == 0 || list.Count + 1 < count))
                {
                    list.Add(new Range(lastEnd, m.Index));
                    lastEnd = m.Index + m.Length;
                    m = m.NextMatch();
                }
                list.Add(new Range(lastEnd, s.Length));
                _ranges = list.ToArray();
                _index = -1;
            }
            public Range Current => _ranges[_index];
            public bool MoveNext() { _index++; return _index < _ranges.Length; }
            public ValueSplitEnumerator GetEnumerator() => this;
        }
    }

    public abstract class RegexRunnerFactory
    {
        protected internal abstract RegexRunner CreateInstance();
    }

    public abstract class RegexRunner
    {
        protected internal int runtextbeg;
        protected internal int runtextend;
        protected internal int runtextstart;
        protected internal string runtext;
        protected internal int runtextpos;
        protected internal int[] runtrack;
        protected internal int runtrackpos;
        protected internal int[] runstack;
        protected internal int runstackpos;
        protected internal int[] runcrawl;
        protected internal int runcrawlpos;
        protected internal int runtrackcount;

        private int[] _capStarts;
        private int[] _capLengths;
        private int[] _crawlCap;
        private int[] _crawlPrevStart;
        private int[] _crawlPrevLen;
        private int _crawlCount;

        internal void ResetForScan(string input, int startBound, int endBound, int startAt, int capCount)
        {
            runtext = input;
            runtextbeg = 0;
            runtextend = endBound - startBound;
            runtextstart = startAt - startBound;
            runtextpos = startAt - startBound;
            if (_capStarts == null || _capStarts.Length < capCount)
            {
                _capStarts = new int[capCount];
                _capLengths = new int[capCount];
            }
            for (int i = 0; i < capCount; i++)
            {
                _capStarts[i] = -1;
                _capLengths[i] = -1;
            }
            if (_crawlCap == null)
            {
                _crawlCap = new int[32];
                _crawlPrevStart = new int[32];
                _crawlPrevLen = new int[32];
            }
            _crawlCount = 0;
        }

        internal void InvokeScan(ReadOnlySpan<char> text) => Scan(text);
        internal bool HasMatch0() => _capStarts != null && _capStarts.Length > 0 && _capStarts[0] >= 0;
        internal int GetStart(int cap) => _capStarts[cap];
        internal int GetLength(int cap) => _capLengths[cap];

        internal void CopyCaptures(int offset, out int[] starts, out int[] lengths)
        {
            int n = _capStarts.Length;
            starts = new int[n];
            lengths = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (_capStarts[i] >= 0)
                {
                    starts[i] = _capStarts[i] + offset;
                    lengths[i] = _capLengths[i];
                }
                else
                {
                    starts[i] = -1;
                    lengths[i] = -1;
                }
            }
        }

        protected virtual void Scan(ReadOnlySpan<char> text) { }
        protected void CheckTimeout() { }

        protected void Capture(int capnum, int start, int end)
        {
            if (end < start) { int t = start; start = end; end = t; }
            if (_crawlCount >= _crawlCap.Length)
            {
                int newCap = _crawlCap.Length * 2;
                Array.Resize(ref _crawlCap, newCap);
                Array.Resize(ref _crawlPrevStart, newCap);
                Array.Resize(ref _crawlPrevLen, newCap);
            }
            _crawlCap[_crawlCount] = capnum;
            _crawlPrevStart[_crawlCount] = _capStarts[capnum];
            _crawlPrevLen[_crawlCount] = _capLengths[capnum];
            _crawlCount++;
            _capStarts[capnum] = start;
            _capLengths[capnum] = end - start;
        }

        protected void TransferCapture(int capnum, int uncapnum, int start, int end)
        {
            Capture(capnum, start, end);
            if (uncapnum >= 0 && uncapnum < _capStarts.Length)
            {
                _capStarts[uncapnum] = -1;
                _capLengths[uncapnum] = -1;
            }
        }

        protected void Uncapture()
        {
            if (_crawlCount <= 0) return;
            _crawlCount--;
            int cap = _crawlCap[_crawlCount];
            _capStarts[cap] = _crawlPrevStart[_crawlCount];
            _capLengths[cap] = _crawlPrevLen[_crawlCount];
        }

        protected int Crawlpos() => _crawlCount;
        protected bool IsMatched(int cap) => _capStarts != null && cap >= 0 && cap < _capStarts.Length && _capStarts[cap] >= 0;
        protected int MatchIndex(int cap) => IsMatched(cap) ? _capStarts[cap] : 0;
        protected int MatchLength(int cap) => IsMatched(cap) ? _capLengths[cap] : 0;
        protected bool IsBoundary(int index, int startpos, int endpos)
        {
            bool leftWord = index > startpos && IsWordChar(runtext[index - 1]);
            bool rightWord = index < endpos && IsWordChar(runtext[index]);
            return leftWord != rightWord;
        }
        protected bool IsECMABoundary(int index, int startpos, int endpos) => IsBoundary(index, startpos, endpos);

        private static bool IsWordChar(char c)
            => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_';

        public static bool CharInClass(char ch, string set)
        {
            if (set == null) return false;
            bool negate = false;
            int i = 0;
            if (set.Length > 0 && set[0] == '^')
            {
                negate = true;
                i = 1;
            }

            bool matched = false;
            while (i < set.Length && !matched)
            {
                char current = set[i];
                if (current == '\\' && i + 1 < set.Length)
                {
                    matched = MatchEscapeClass(ch, set[i + 1]);
                    i += 2;
                    continue;
                }

                if (i + 2 < set.Length && set[i + 1] == '-')
                {
                    char rangeEnd = set[i + 2];
                    if (rangeEnd != '\\' && ch >= current && ch <= rangeEnd)
                    {
                        matched = true;
                    }
                    i += 3;
                    continue;
                }

                if (ch == current) matched = true;
                i++;
            }

            return negate ? !matched : matched;
        }

        private static bool MatchEscapeClass(char ch, char escape)
        {
            switch (escape)
            {
                case 'd': return ch >= '0' && ch <= '9';
                case 'D': return !(ch >= '0' && ch <= '9');
                case 'w': return (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_';
                case 'W': return !((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_');
                case 's': return ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r' || ch == '\f' || ch == '\v';
                case 'S': return !(ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r' || ch == '\f' || ch == '\v');
                case 'n': return ch == '\n';
                case 'r': return ch == '\r';
                case 't': return ch == '\t';
                case 'f': return ch == '\f';
                case 'v': return ch == '\v';
                default: return ch == escape;
            }
        }
    }

    public class RegexCompilationInfo
    {
        public string Pattern { get; set; }
        public RegexOptions Options { get; set; }
        public string Name { get; set; }
        public string Namespace { get; set; }
        public bool IsPublic { get; set; }
        public TimeSpan MatchTimeout { get; set; }

        public RegexCompilationInfo(string pattern, RegexOptions options, string name, string ns, bool isPublic)
            : this(pattern, options, name, ns, isPublic, Regex.InfiniteMatchTimeout)
        {
        }

        public RegexCompilationInfo(string pattern, RegexOptions options, string name, string ns, bool isPublic, TimeSpan matchTimeout)
        {
            if (pattern == null) throw new ArgumentNullException(nameof(pattern));
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (ns == null) throw new ArgumentNullException(nameof(ns));
            if (matchTimeout < TimeSpan.Zero && matchTimeout != Regex.InfiniteMatchTimeout)
                throw new ArgumentOutOfRangeException(nameof(matchTimeout));
            Pattern = pattern;
            Options = options;
            Name = name;
            Namespace = ns;
            IsPublic = isPublic;
            MatchTimeout = matchTimeout;
        }
    }

    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    public sealed class GeneratedRegexAttribute : Attribute
    {
        public string Pattern { get; }
        public RegexOptions Options { get; }
        public int MatchTimeoutMilliseconds { get; }
        public string CultureName { get; }

        public GeneratedRegexAttribute(string pattern) : this(pattern, RegexOptions.None, -1, string.Empty) { }
        public GeneratedRegexAttribute(string pattern, RegexOptions options) : this(pattern, options, -1, string.Empty) { }
        public GeneratedRegexAttribute(string pattern, RegexOptions options, string cultureName) : this(pattern, options, -1, cultureName) { }
        public GeneratedRegexAttribute(string pattern, RegexOptions options, int matchTimeoutMilliseconds) : this(pattern, options, matchTimeoutMilliseconds, string.Empty) { }
        public GeneratedRegexAttribute(string pattern, RegexOptions options, int matchTimeoutMilliseconds, string cultureName)
        {
            Pattern = pattern;
            Options = options;
            MatchTimeoutMilliseconds = matchTimeoutMilliseconds;
            CultureName = cultureName;
        }
    }
}
