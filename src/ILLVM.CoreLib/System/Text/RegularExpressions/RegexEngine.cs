using System.Collections.Generic;
using System.Text;

namespace System.Text.RegularExpressions
{
    [Flags]
    public enum RegexOptions
    {
        None = 0,
        IgnoreCase = 1,
        Multiline = 2,
        ExplicitCapture = 4,
        Compiled = 8,
        Singleline = 16,
        IgnorePatternWhitespace = 32,
        RightToLeft = 64,
        ECMAScript = 256,
        CultureInvariant = 512,
        NonBacktracking = 1024
    }

    public delegate string MatchEvaluator(Match match);

    public class RegexMatchTimeoutException : TimeoutException
    {
        public string Input { get; }
        public string Pattern { get; }
        public TimeSpan MatchTimeout { get; }

        public RegexMatchTimeoutException() : base("The RegEx engine has timed out while trying to match a pattern to an input string.") { }
        public RegexMatchTimeoutException(string message) : base(message) { }
        public RegexMatchTimeoutException(string regexInput, string regexPattern, TimeSpan matchTimeout)
            : base("The RegEx engine has timed out.")
        {
            Input = regexInput;
            Pattern = regexPattern;
            MatchTimeout = matchTimeout;
        }
    }

    public class RegexParseException : ArgumentException
    {
        public int Offset { get; }
        public RegexParseException(string message, int offset) : base(message) { Offset = offset; }
    }

    public readonly ref struct ValueMatch
    {
        public int Index { get; }
        public int Length { get; }
        internal ValueMatch(int index, int length) { Index = index; Length = length; }
    }

    internal enum RxNodeKind : byte
    {
        Empty,
        Literal,
        Any,
        CharClass,
        Anchor,
        Concat,
        Alternate,
        Quantifier,
        Group,
        Backref,
        Lookahead,
        Lookbehind
    }

    internal enum RxAnchorKind : byte
    {
        StartOfStringOrLine, // ^
        EndOfStringOrLine,   // $
        StartOfString,       // \A
        EndOfString,         // \z
        EndOfStringBeforeNl, // \Z
        WordBoundary,        // \b
        NonWordBoundary      // \B
    }

    internal sealed class RxNode
    {
        public RxNodeKind Kind;
        public char LiteralChar;
        public RxAnchorKind Anchor;
        public bool Negated;
        public List<char> ClassSingles;
        public List<char> ClassRangeStarts;
        public List<char> ClassRangeEnds;
        public List<char> ClassEscapes; // 'd','D','w','W','s','S'
        public List<RxNode> Children;
        public RxNode Inner;
        public int Min;
        public int Max; // -1 = infinity
        public bool Lazy;
        public int GroupNumber; // 0 = non-capturing, >=1 = capturing
        public string GroupName;
        public int BackrefNumber;
    }

    internal sealed class CompiledRegex
    {
        public readonly string Pattern;
        public readonly RegexOptions Options;
        public readonly RxNode Root;
        public readonly RxNode[] RootSeq;
        public readonly string LiteralPrefix;
        public readonly int GroupCount; // includes group 0
        public readonly string[] GroupNames;
        public readonly int[] GroupNumbers;

        public CompiledRegex(string pattern, RegexOptions options)
        {
            Pattern = pattern;
            Options = options;
            var parser = new RxParser(pattern, options);
            Root = parser.Parse();
            RootSeq = Root.Kind == RxNodeKind.Concat ? Root.Children.ToArray() : new RxNode[] { Root };
            LiteralPrefix = ExtractLiteralPrefix(Root);
            GroupCount = parser.GroupCount;
            GroupNames = parser.GroupNames.ToArray();
            GroupNumbers = new int[GroupCount];
            for (int i = 0; i < GroupCount; i++) GroupNumbers[i] = i;
        }

        private static string ExtractLiteralPrefix(RxNode root)
        {
            var sb = new StringBuilder();
            CollectLiteralPrefix(root, sb);
            return sb.ToString();
        }

        private static bool CollectLiteralPrefix(RxNode node, StringBuilder sb)
        {
            if (node == null) return true;
            switch (node.Kind)
            {
                case RxNodeKind.Empty:
                    return true;
                case RxNodeKind.Literal:
                    sb.Append(node.LiteralChar);
                    return true;
                case RxNodeKind.Group:
                    return CollectLiteralPrefix(node.Inner, sb);
                case RxNodeKind.Concat:
                    for (int i = 0; i < node.Children.Count; i++)
                        if (!CollectLiteralPrefix(node.Children[i], sb)) return false;
                    return true;
                default:
                    return false;
            }
        }

        public int GroupNumberFromName(string name)
        {
            if (name == null) return -1;
            for (int i = 0; i < GroupNames.Length; i++)
                if (GroupNames[i] == name) return i;
            return -1;
        }

        public string GroupNameFromNumber(int i)
            => (i >= 0 && i < GroupNames.Length) ? GroupNames[i] : string.Empty;

        public bool TryMatchAt(string input, int startBound, int endBound, int pos, out int matchEnd, out int[] groupStarts, out int[] groupLengths)
        {
            groupStarts = new int[GroupCount];
            groupLengths = new int[GroupCount];
            for (int i = 0; i < GroupCount; i++) { groupStarts[i] = -1; groupLengths[i] = -1; }

            var matcher = new RxMatcher(input, startBound, endBound, Options, groupStarts, groupLengths);
            if (matcher.MatchRootSeq(RootSeq, pos, out matchEnd))
            {
                groupStarts[0] = pos;
                groupLengths[0] = matchEnd - pos;
                return true;
            }
            return false;
        }
    }

    internal sealed class RxParser
    {
        private readonly string _p;
        private readonly RegexOptions _opts;
        private int _pos;
        public int GroupCount = 1;
        public readonly List<string> GroupNames = new List<string>();

        public RxParser(string pattern, RegexOptions opts)
        {
            _p = pattern;
            _opts = opts;
            GroupNames.Add("0");
        }

        public RxNode Parse()
        {
            RxNode node = ParseAlternation();
            if (_pos < _p.Length)
                throw new RegexParseException("Unexpected ')' in regular expression.", _pos);
            return node;
        }

        private void SkipWhitespaceIfNeeded()
        {
            if ((_opts & RegexOptions.IgnorePatternWhitespace) == 0) return;
            while (_pos < _p.Length)
            {
                char c = _p[_pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') { _pos++; continue; }
                if (c == '#') { while (_pos < _p.Length && _p[_pos] != '\n') _pos++; continue; }
                break;
            }
        }

        private RxNode ParseAlternation()
        {
            var branches = new List<RxNode>();
            branches.Add(ParseConcat());
            while (true)
            {
                SkipWhitespaceIfNeeded();
                if (_pos < _p.Length && _p[_pos] == '|')
                {
                    _pos++;
                    branches.Add(ParseConcat());
                }
                else break;
            }
            if (branches.Count == 1) return branches[0];
            return new RxNode { Kind = RxNodeKind.Alternate, Children = branches };
        }

        private RxNode ParseConcat()
        {
            var items = new List<RxNode>();
            while (true)
            {
                SkipWhitespaceIfNeeded();
                if (_pos >= _p.Length || _p[_pos] == '|' || _p[_pos] == ')') break;
                items.Add(ParseQuantified());
            }
            if (items.Count == 0) return new RxNode { Kind = RxNodeKind.Empty };
            if (items.Count == 1) return items[0];
            return new RxNode { Kind = RxNodeKind.Concat, Children = items };
        }

        private RxNode ParseQuantified()
        {
            RxNode atom = ParseAtom();
            SkipWhitespaceIfNeeded();
            if (_pos >= _p.Length) return atom;

            char c = _p[_pos];
            int min = -1, max = -1;
            if (c == '*') { min = 0; max = -1; _pos++; }
            else if (c == '+') { min = 1; max = -1; _pos++; }
            else if (c == '?') { min = 0; max = 1; _pos++; }
            else if (c == '{')
            {
                int saved = _pos;
                if (TryParseBraceQuantifier(out min, out max)) { }
                else { _pos = saved; return atom; }
            }
            else return atom;

            bool lazy = false;
            if (_pos < _p.Length && _p[_pos] == '?') { lazy = true; _pos++; }
            return new RxNode { Kind = RxNodeKind.Quantifier, Inner = atom, Min = min, Max = max, Lazy = lazy };
        }

        private bool TryParseBraceQuantifier(out int min, out int max)
        {
            min = 0; max = 0;
            _pos++; // '{'
            int numStart = _pos;
            while (_pos < _p.Length && _p[_pos] >= '0' && _p[_pos] <= '9') _pos++;
            if (_pos == numStart) return false;
            min = int.Parse(_p.Substring(numStart, _pos - numStart));
            if (_pos < _p.Length && _p[_pos] == '}') { max = min; _pos++; return true; }
            if (_pos < _p.Length && _p[_pos] == ',')
            {
                _pos++;
                if (_pos < _p.Length && _p[_pos] == '}') { max = -1; _pos++; return true; }
                int maxStart = _pos;
                while (_pos < _p.Length && _p[_pos] >= '0' && _p[_pos] <= '9') _pos++;
                if (_pos == maxStart || _pos >= _p.Length || _p[_pos] != '}') return false;
                max = int.Parse(_p.Substring(maxStart, _pos - maxStart));
                _pos++;
                return true;
            }
            return false;
        }

        private RxNode ParseAtom()
        {
            char c = _p[_pos];
            if (c == '(') return ParseGroup();
            if (c == '[') return ParseCharClass();
            if (c == '.') { _pos++; return new RxNode { Kind = RxNodeKind.Any }; }
            if (c == '^') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.StartOfStringOrLine }; }
            if (c == '$') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.EndOfStringOrLine }; }
            if (c == '\\') return ParseEscape();
            if (c == '*' || c == '+' || c == '?')
                throw new RegexParseException("Quantifier has nothing to repeat.", _pos);
            _pos++;
            return new RxNode { Kind = RxNodeKind.Literal, LiteralChar = c };
        }

        private RxNode ParseGroup()
        {
            _pos++; // '('
            int grpNum = 0;
            string grpName = null;
            if (_pos < _p.Length && _p[_pos] == '?')
            {
                _pos++;
                if (_pos < _p.Length && _p[_pos] == ':')
                {
                    _pos++;
                    grpNum = 0;
                }
                else if (_pos < _p.Length && (_p[_pos] == '=' || _p[_pos] == '!'))
                {
                    bool neg = _p[_pos] == '!';
                    _pos++;
                    RxNode laInner = ParseAlternation();
                    if (_pos >= _p.Length || _p[_pos] != ')')
                        throw new RegexParseException("Unterminated group '('.", _pos);
                    _pos++;
                    return new RxNode { Kind = RxNodeKind.Lookahead, Inner = laInner, Negated = neg };
                }
                else if (_pos + 1 < _p.Length && _p[_pos] == '<' && (_p[_pos + 1] == '=' || _p[_pos + 1] == '!'))
                {
                    bool neg = _p[_pos + 1] == '!';
                    _pos += 2;
                    RxNode lbInner = ParseAlternation();
                    if (_pos >= _p.Length || _p[_pos] != ')')
                        throw new RegexParseException("Unterminated group '('.", _pos);
                    _pos++;
                    return new RxNode { Kind = RxNodeKind.Lookbehind, Inner = lbInner, Negated = neg };
                }
                else if (_pos < _p.Length && _p[_pos] == '<')
                {
                    _pos++;
                    int nameStart = _pos;
                    while (_pos < _p.Length && _p[_pos] != '>') _pos++;
                    if (_pos >= _p.Length) throw new RegexParseException("Unterminated group name.", _pos);
                    grpName = _p.Substring(nameStart, _pos - nameStart);
                    _pos++;
                    grpNum = GroupCount++;
                    GroupNames.Add(grpName);
                }
                else
                {
                    throw new RegexParseException("Unsupported group construct.", _pos);
                }
            }
            else if ((_opts & RegexOptions.ExplicitCapture) == 0)
            {
                grpNum = GroupCount++;
                grpName = grpNum.ToString();
                GroupNames.Add(grpName);
            }

            RxNode inner = ParseAlternation();
            if (_pos >= _p.Length || _p[_pos] != ')')
                throw new RegexParseException("Unterminated group '('.", _pos);
            _pos++;
            if (grpNum == 0) return inner;
            return new RxNode { Kind = RxNodeKind.Group, Inner = inner, GroupNumber = grpNum, GroupName = grpName };
        }

        private RxNode ParseCharClass()
        {
            _pos++; // '['
            var node = new RxNode
            {
                Kind = RxNodeKind.CharClass,
                ClassSingles = new List<char>(),
                ClassRangeStarts = new List<char>(),
                ClassRangeEnds = new List<char>(),
                ClassEscapes = new List<char>()
            };
            if (_pos < _p.Length && _p[_pos] == '^') { node.Negated = true; _pos++; }
            bool first = true;
            while (_pos < _p.Length && (_p[_pos] != ']' || first))
            {
                first = false;
                if (_p[_pos] == '\\' && _pos + 1 < _p.Length)
                {
                    char next = _p[_pos + 1];
                    if (next == 'd' || next == 'D' || next == 'w' || next == 'W' || next == 's' || next == 'S')
                    {
                        node.ClassEscapes.Add(next);
                        _pos += 2;
                        continue;
                    }
                }
                char ch = ReadClassChar();
                if (_pos + 1 < _p.Length && _p[_pos] == '-' && _p[_pos + 1] != ']')
                {
                    _pos++; // '-'
                    char end = ReadClassChar();
                    node.ClassRangeStarts.Add(ch);
                    node.ClassRangeEnds.Add(end);
                }
                else
                {
                    node.ClassSingles.Add(ch);
                }
            }
            if (_pos >= _p.Length || _p[_pos] != ']')
                throw new RegexParseException("Unterminated character class '['.", _pos);
            _pos++;
            return node;
        }

        private char ReadClassChar()
        {
            if (_p[_pos] == '\\' && _pos + 1 < _p.Length)
            {
                _pos++;
                return DecodeEscapeChar();
            }
            return _p[_pos++];
        }

        private RxNode ParseEscape()
        {
            _pos++; // '\\'
            if (_pos >= _p.Length) throw new RegexParseException("Trailing backslash in regex.", _pos);
            char c = _p[_pos];
            if (c == 'd' || c == 'D' || c == 'w' || c == 'W' || c == 's' || c == 'S')
            {
                _pos++;
                var cc = new RxNode
                {
                    Kind = RxNodeKind.CharClass,
                    ClassSingles = new List<char>(),
                    ClassRangeStarts = new List<char>(),
                    ClassRangeEnds = new List<char>(),
                    ClassEscapes = new List<char>()
                };
                cc.ClassEscapes.Add(c);
                return cc;
            }
            if (c == 'b') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.WordBoundary }; }
            if (c == 'B') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.NonWordBoundary }; }
            if (c == 'A') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.StartOfString }; }
            if (c == 'z') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.EndOfString }; }
            if (c == 'Z') { _pos++; return new RxNode { Kind = RxNodeKind.Anchor, Anchor = RxAnchorKind.EndOfStringBeforeNl }; }
            if (c >= '1' && c <= '9')
            {
                _pos++;
                return new RxNode { Kind = RxNodeKind.Backref, BackrefNumber = c - '0' };
            }
            char lit = DecodeEscapeChar();
            return new RxNode { Kind = RxNodeKind.Literal, LiteralChar = lit };
        }

        private char DecodeEscapeChar()
        {
            char c = _p[_pos++];
            switch (c)
            {
                case 'n': return '\n';
                case 'r': return '\r';
                case 't': return '\t';
                case 'f': return '\f';
                case 'v': return '\v';
                case 'a': return '\a';
                case '0': return '\0';
                case 'x':
                    if (_pos + 2 <= _p.Length) { int v = ParseHex(_p, _pos, 2); _pos += 2; return (char)v; }
                    return 'x';
                case 'u':
                    if (_pos + 4 <= _p.Length) { int v = ParseHex(_p, _pos, 4); _pos += 4; return (char)v; }
                    return 'u';
                default: return c;
            }
        }

        private static int ParseHex(string s, int start, int count)
        {
            int val = 0;
            for (int i = 0; i < count; i++)
            {
                char c = s[start + i];
                int d = (c >= '0' && c <= '9') ? (c - '0') : (c >= 'a' && c <= 'f') ? (10 + c - 'a') : (c >= 'A' && c <= 'F') ? (10 + c - 'A') : 0;
                val = (val << 4) | d;
            }
            return val;
        }
    }

    internal sealed class RxMatcher
    {
        private readonly string _input;
        private readonly int _startBound;
        private int _endBound;
        private readonly RegexOptions _opts;
        private readonly bool _ignoreCase;
        private readonly bool _multiline;
        private readonly bool _singleline;
        private readonly int[] _gStarts;
        private readonly int[] _gLengths;

        public RxMatcher(string input, int startBound, int endBound, RegexOptions opts, int[] gStarts, int[] gLengths)
        {
            _input = input;
            _startBound = startBound;
            _endBound = endBound;
            _opts = opts;
            _ignoreCase = (opts & RegexOptions.IgnoreCase) != 0;
            _multiline = (opts & RegexOptions.Multiline) != 0;
            _singleline = (opts & RegexOptions.Singleline) != 0;
            _gStarts = gStarts;
            _gLengths = gLengths;
        }

        public bool MatchNode(RxNode node, int pos, out int nextPos)
            => MatchSequence(new RxNode[] { node }, 0, pos, out nextPos);

        public bool MatchRootSeq(RxNode[] seq, int pos, out int nextPos)
            => MatchSequence(seq, 0, pos, out nextPos);

        private bool MatchSingleAtom(RxNode node, char ch)
        {
            if (node.Kind == RxNodeKind.Literal) return CharEquals(ch, node.LiteralChar);
            if (node.Kind == RxNodeKind.Any) return _singleline || ch != '\n';
            return MatchCharClass(node, ch);
        }

        private bool MatchSequence(RxNode[] seq, int idx, int pos, out int endPos)
        {
            while (idx < seq.Length)
            {
                RxNode node = seq[idx];
                switch (node.Kind)
                {
                    case RxNodeKind.Empty:
                        idx++;
                        continue;

                    case RxNodeKind.Literal:
                        if (pos < _endBound && CharEquals(_input[pos], node.LiteralChar))
                        {
                            idx++;
                            pos++;
                            continue;
                        }
                        endPos = pos; return false;

                    case RxNodeKind.Any:
                        if (pos < _endBound && (_singleline || _input[pos] != '\n'))
                        {
                            idx++;
                            pos++;
                            continue;
                        }
                        endPos = pos; return false;

                    case RxNodeKind.CharClass:
                        if (pos < _endBound && MatchCharClass(node, _input[pos]))
                        {
                            idx++;
                            pos++;
                            continue;
                        }
                        endPos = pos; return false;

                    case RxNodeKind.Anchor:
                        if (MatchAnchor(node.Anchor, pos))
                        {
                            idx++;
                            continue;
                        }
                        endPos = pos; return false;

                    case RxNodeKind.Concat:
                {
                    int childCount = node.Children.Count;
                    RxNode[] expanded = new RxNode[childCount + (seq.Length - idx - 1)];
                    for (int i = 0; i < childCount; i++) expanded[i] = node.Children[i];
                    for (int i = idx + 1; i < seq.Length; i++) expanded[childCount + (i - idx - 1)] = seq[i];
                    return MatchSequence(expanded, 0, pos, out endPos);
                }

                case RxNodeKind.Alternate:
                {
                    int rem = seq.Length - idx - 1;
                    RxNode[] sub = new RxNode[1 + rem];
                    for (int i = 0; i < rem; i++) sub[1 + i] = seq[idx + 1 + i];
                    for (int b = 0; b < node.Children.Count; b++)
                    {
                        int[] savedS = CloneArr(_gStarts);
                        int[] savedL = CloneArr(_gLengths);
                        sub[0] = node.Children[b];
                        if (MatchSequence(sub, 0, pos, out endPos)) return true;
                        RestoreArr(_gStarts, savedS);
                        RestoreArr(_gLengths, savedL);
                    }
                    endPos = pos; return false;
                }

                case RxNodeKind.Group:
                {
                    if (node.GroupNumber < 0)
                    {
                        int realGrp = -node.GroupNumber;
                        int startPos = node.Min;
                        int oldS = _gStarts[realGrp], oldL = _gLengths[realGrp];
                        _gStarts[realGrp] = startPos;
                        _gLengths[realGrp] = pos - startPos;
                        if (MatchSequence(seq, idx + 1, pos, out endPos)) return true;
                        _gStarts[realGrp] = oldS;
                        _gLengths[realGrp] = oldL;
                        endPos = pos; return false;
                    }
                    int grp = node.GroupNumber;
                    int prevS = _gStarts[grp], prevL = _gLengths[grp];
                    int rem = seq.Length - idx - 1;
                    RxNode[] sub = new RxNode[2 + rem];
                    sub[0] = node.Inner;
                    sub[1] = new RxNode { Kind = RxNodeKind.Group, GroupNumber = -grp, Min = pos }; // end-capture marker
                    for (int i = 0; i < rem; i++) sub[2 + i] = seq[idx + 1 + i];
                    if (MatchSequence(sub, 0, pos, out endPos)) return true;
                    _gStarts[grp] = prevS;
                    _gLengths[grp] = prevL;
                    endPos = pos; return false;
                }

                case RxNodeKind.Quantifier:
                    return MatchQuantifier(node, seq, idx, pos, out endPos);

                case RxNodeKind.Backref:
                {
                    int g = node.BackrefNumber;
                    if (g < 0 || g >= _gStarts.Length || _gStarts[g] < 0) { endPos = pos; return false; }
                    int gs = _gStarts[g], gl = _gLengths[g];
                    if (pos + gl > _endBound) { endPos = pos; return false; }
                    for (int i = 0; i < gl; i++)
                        if (!CharEquals(_input[pos + i], _input[gs + i])) { endPos = pos; return false; }
                    return MatchSequence(seq, idx + 1, pos + gl, out endPos);
                }

                case RxNodeKind.Lookahead:
                {
                    int[] savedS = CloneArr(_gStarts);
                    int[] savedL = CloneArr(_gLengths);
                    bool matched = MatchSequence(new[] { node.Inner }, 0, pos, out _);
                    if (node.Negated)
                    {
                        RestoreArr(_gStarts, savedS);
                        RestoreArr(_gLengths, savedL);
                        if (matched) { endPos = pos; return false; }
                        return MatchSequence(seq, idx + 1, pos, out endPos);
                    }
                    if (!matched)
                    {
                        RestoreArr(_gStarts, savedS);
                        RestoreArr(_gLengths, savedL);
                        endPos = pos; return false;
                    }
                    if (MatchSequence(seq, idx + 1, pos, out endPos)) return true;
                    RestoreArr(_gStarts, savedS);
                    RestoreArr(_gLengths, savedL);
                    endPos = pos; return false;
                }

                case RxNodeKind.Lookbehind:
                {
                    int[] savedS = CloneArr(_gStarts);
                    int[] savedL = CloneArr(_gLengths);
                    int savedEnd = _endBound;
                    _endBound = pos;
                    bool matched = false;
                    RxNode[] lbSeq = new[] { node.Inner };
                    if (TryGetFixedLength(node.Inner, out int fixedLen))
                    {
                        int s = pos - fixedLen;
                        if (s >= 0 && MatchSequence(lbSeq, 0, s, out int mEnd) && mEnd == pos)
                            matched = true;
                    }
                    else
                    {
                        for (int s = pos; s >= 0; s--)
                        {
                            RestoreArr(_gStarts, savedS);
                            RestoreArr(_gLengths, savedL);
                            if (MatchSequence(lbSeq, 0, s, out int mEnd) && mEnd == pos)
                            {
                                matched = true;
                                break;
                            }
                        }
                    }
                    _endBound = savedEnd;
                    if (node.Negated)
                    {
                        RestoreArr(_gStarts, savedS);
                        RestoreArr(_gLengths, savedL);
                        if (matched) { endPos = pos; return false; }
                        return MatchSequence(seq, idx + 1, pos, out endPos);
                    }
                    if (!matched)
                    {
                        RestoreArr(_gStarts, savedS);
                        RestoreArr(_gLengths, savedL);
                        endPos = pos; return false;
                    }
                    if (MatchSequence(seq, idx + 1, pos, out endPos)) return true;
                    RestoreArr(_gStarts, savedS);
                    RestoreArr(_gLengths, savedL);
                    endPos = pos; return false;
                }
                }

                endPos = pos;
                return false;
            }
            endPos = pos;
            return true;
        }

        private static bool TryGetFixedLength(RxNode node, out int length)
        {
            if (node == null) { length = 0; return true; }
            switch (node.Kind)
            {
                case RxNodeKind.Empty:
                case RxNodeKind.Anchor:
                case RxNodeKind.Lookahead:
                case RxNodeKind.Lookbehind:
                    length = 0; return true;
                case RxNodeKind.Literal:
                case RxNodeKind.Any:
                case RxNodeKind.CharClass:
                    length = 1; return true;
                case RxNodeKind.Group:
                    return TryGetFixedLength(node.Inner, out length);
                case RxNodeKind.Concat:
                {
                    int sum = 0;
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        if (!TryGetFixedLength(node.Children[i], out int cl)) { length = 0; return false; }
                        sum += cl;
                    }
                    length = sum; return true;
                }
                case RxNodeKind.Alternate:
                {
                    if (node.Children.Count == 0) { length = 0; return true; }
                    if (!TryGetFixedLength(node.Children[0], out int first)) { length = 0; return false; }
                    for (int i = 1; i < node.Children.Count; i++)
                        if (!TryGetFixedLength(node.Children[i], out int cl) || cl != first) { length = 0; return false; }
                    length = first; return true;
                }
                case RxNodeKind.Quantifier:
                    if (node.Min == node.Max && node.Max >= 0 && TryGetFixedLength(node.Inner, out int il))
                    {
                        length = node.Min * il; return true;
                    }
                    length = 0; return false;
                default:
                    length = 0; return false;
            }
        }

        private bool MatchQuantifier(RxNode q, RxNode[] seq, int idx, int pos, out int endPos)
        {
            int maxReps = q.Max < 0 ? (_endBound - pos) : q.Max;
            RxNode inner = q.Inner;

            // Fast path for single-character atoms (Literal / Any / CharClass): zero heap allocations!
            if (inner.Kind == RxNodeKind.Literal || inner.Kind == RxNodeKind.Any || inner.Kind == RxNodeKind.CharClass)
            {
                if (q.Lazy)
                {
                    int cur = pos;
                    for (int r = 0; r < q.Min; r++)
                    {
                        if (cur >= _endBound || !MatchSingleAtom(inner, _input[cur])) { endPos = pos; return false; }
                        cur++;
                    }
                    int remMax = maxReps - q.Min;
                    for (int r = 0; r <= remMax; r++)
                    {
                        if (MatchSequence(seq, idx + 1, cur, out endPos)) return true;
                        if (r == remMax || cur >= _endBound || !MatchSingleAtom(inner, _input[cur])) break;
                        cur++;
                    }
                    endPos = pos;
                    return false;
                }
                else
                {
                    int cur = pos;
                    int fastCount = 0;
                    while (fastCount < maxReps && cur < _endBound && MatchSingleAtom(inner, _input[cur]))
                    {
                        cur++;
                        fastCount++;
                    }
                    if (fastCount < q.Min) { endPos = pos; return false; }
                    for (int r = fastCount; r >= q.Min; r--)
                    {
                        if (MatchSequence(seq, idx + 1, pos + r, out endPos)) return true;
                    }
                    endPos = pos;
                    return false;
                }
            }

            int genMaxReps = q.Max < 0 ? (_endBound - pos + 1) : q.Max;
            RxNode[] innerSeq = new RxNode[] { inner };
            if (q.Lazy)
            {
                int cur = pos;
                for (int r = 0; r < q.Min; r++)
                {
                    if (!MatchSequence(innerSeq, 0, cur, out int next)) { endPos = pos; return false; }
                    cur = next;
                }
                for (int r = q.Min; r <= genMaxReps; r++)
                {
                    if (MatchSequence(seq, idx + 1, cur, out endPos)) return true;
                    if (r == genMaxReps) break;
                    if (!MatchSequence(innerSeq, 0, cur, out int next)) break;
                    if (next == cur) break; // prevent infinite zero-width loop
                    cur = next;
                }
                endPos = pos;
                return false;
            }

            var positions = new List<int>();
            positions.Add(pos);
            int gcur = pos;
            for (int r = 0; r < genMaxReps; r++)
            {
                if (!MatchSequence(innerSeq, 0, gcur, out int next)) break;
                if (next == gcur && r >= q.Min) break; // prevent infinite zero-width loop
                gcur = next;
                positions.Add(gcur);
            }

            int count = positions.Count - 1;
            if (count < q.Min) { endPos = pos; return false; }

            for (int r = count; r >= q.Min; r--)
            {
                if (MatchSequence(seq, idx + 1, positions[r], out endPos)) return true;
            }
            endPos = pos;
            return false;
        }

        private bool CharEquals(char a, char b)
        {
            if (a == b) return true;
            if (!_ignoreCase) return false;
            return char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
        }

        private bool MatchCharClass(RxNode node, char ch)
        {
            bool matched = false;
            for (int i = 0; i < node.ClassSingles.Count; i++)
                if (CharEquals(ch, node.ClassSingles[i])) { matched = true; break; }
            if (!matched)
            {
                char cmp = _ignoreCase ? char.ToLowerInvariant(ch) : ch;
                for (int i = 0; i < node.ClassRangeStarts.Count; i++)
                {
                    char lo = _ignoreCase ? char.ToLowerInvariant(node.ClassRangeStarts[i]) : node.ClassRangeStarts[i];
                    char hi = _ignoreCase ? char.ToLowerInvariant(node.ClassRangeEnds[i]) : node.ClassRangeEnds[i];
                    if (cmp >= lo && cmp <= hi) { matched = true; break; }
                }
            }
            if (!matched)
            {
                for (int i = 0; i < node.ClassEscapes.Count; i++)
                {
                    if (MatchEscapeClass(node.ClassEscapes[i], ch)) { matched = true; break; }
                }
            }
            return node.Negated ? !matched : matched;
        }

        private static bool MatchEscapeClass(char esc, char ch)
        {
            switch (esc)
            {
                case 'd': return ch >= '0' && ch <= '9';
                case 'D': return !(ch >= '0' && ch <= '9');
                case 'w': return IsWordChar(ch);
                case 'W': return !IsWordChar(ch);
                case 's': return char.IsWhiteSpace(ch);
                case 'S': return !char.IsWhiteSpace(ch);
                default: return false;
            }
        }

        private static bool IsWordChar(char ch)
            => (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_';

        private bool MatchAnchor(RxAnchorKind kind, int pos)
        {
            switch (kind)
            {
                case RxAnchorKind.StartOfString: return pos == _startBound;
                case RxAnchorKind.EndOfString: return pos == _endBound;
                case RxAnchorKind.EndOfStringBeforeNl: return pos == _endBound || (pos == _endBound - 1 && _input[pos] == '\n');
                case RxAnchorKind.StartOfStringOrLine: return pos == _startBound || (_multiline && pos > _startBound && _input[pos - 1] == '\n');
                case RxAnchorKind.EndOfStringOrLine: return pos == _endBound || (_multiline && _input[pos] == '\n');
                case RxAnchorKind.WordBoundary:
                {
                    bool left = pos > _startBound && IsWordChar(_input[pos - 1]);
                    bool right = pos < _endBound && IsWordChar(_input[pos]);
                    return left != right;
                }
                case RxAnchorKind.NonWordBoundary:
                {
                    bool left = pos > _startBound && IsWordChar(_input[pos - 1]);
                    bool right = pos < _endBound && IsWordChar(_input[pos]);
                    return left == right;
                }
                default: return false;
            }
        }

        private static int[] CloneArr(int[] a) { int[] c = new int[a.Length]; for (int i = 0; i < a.Length; i++) c[i] = a[i]; return c; }
        private static void RestoreArr(int[] dst, int[] src) { for (int i = 0; i < dst.Length; i++) dst[i] = src[i]; }
    }
}
