using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Xml
{
    public enum XmlNodeType
    {
        None = 0,
        Element = 1,
        Attribute = 2,
        Text = 3,
        CDATA = 4,
        EntityReference = 5,
        Entity = 6,
        ProcessingInstruction = 7,
        Comment = 8,
        Document = 9,
        DocumentType = 10,
        DocumentFragment = 11,
        Notation = 12,
        Whitespace = 13,
        SignificantWhitespace = 14,
        EndElement = 15,
        EndEntity = 16,
        XmlDeclaration = 17
    }

    public enum ReadState
    {
        Initial = 0,
        Interactive = 1,
        Error = 2,
        EndOfFile = 3,
        Closed = 4
    }

    public class XmlException : SystemException
    {
        public Exception InnerException { get; }
        public int LineNumber { get; }
        public int LinePosition { get; }

        public XmlException() : base("An XML error has occurred.") { }

        public XmlException(string message) : base(message) { }

        public XmlException(string message, Exception innerException) : base(message)
        {
            InnerException = innerException;
        }

        public XmlException(string message, Exception innerException, int lineNumber, int linePosition)
            : base(FormatMessage(message, lineNumber, linePosition))
        {
            InnerException = innerException;
            LineNumber = lineNumber;
            LinePosition = linePosition;
        }

        private static string FormatMessage(string message, int lineNumber, int linePosition)
        {
            if (lineNumber > 0)
            {
                string msg = string.IsNullOrEmpty(message) ? "An XML error has occurred." : message;
                return msg + " Line " + lineNumber.ToString() + ", position " + linePosition.ToString() + ".";
            }
            return message ?? "An XML error has occurred.";
        }
    }

    public sealed class XmlReaderSettings
    {
        public bool IgnoreWhitespace { get; set; }
        public bool IgnoreComments { get; set; }
        public bool IgnoreProcessingInstructions { get; set; }
        public bool CloseInput { get; set; }
        public long MaxCharactersInDocument { get; set; }

        public XmlReaderSettings Clone()
        {
            return new XmlReaderSettings
            {
                IgnoreWhitespace = IgnoreWhitespace,
                IgnoreComments = IgnoreComments,
                IgnoreProcessingInstructions = IgnoreProcessingInstructions,
                CloseInput = CloseInput,
                MaxCharactersInDocument = MaxCharactersInDocument
            };
        }
    }

    /// <summary>
    /// 流式只进 XML 拉取解析器（对齐 System.Xml.XmlReader，支持 TextReader / Stream / 文件路径，
    /// 完整命名空间作用域跟踪，零反射、零 GC、零装箱、全 ARC 托管）。
    /// </summary>
    public sealed class XmlReader : IDisposable
    {
        private const string XmlNamespaceUri = "http://www.w3.org/XML/1998/namespace";
        private const string XmlnsNamespaceUri = "http://www.w3.org/2000/xmlns/";

        private sealed class ElementFrame
        {
            public readonly string Name;
            public readonly string LocalName;
            public readonly string Prefix;
            public readonly string NamespaceURI;
            public readonly int NsScopeMark;

            public ElementFrame(string name, string localName, string prefix, string namespaceUri, int nsScopeMark)
            {
                Name = name;
                LocalName = localName;
                Prefix = prefix;
                NamespaceURI = namespaceUri;
                NsScopeMark = nsScopeMark;
            }
        }

        private sealed class AttrEntry
        {
            public readonly string Name;
            public string LocalName;
            public string Prefix;
            public string NamespaceURI;
            public readonly string Value;
            public readonly char QuoteChar;

            public AttrEntry(string name, string value, char quoteChar)
            {
                Name = name;
                LocalName = name;
                Prefix = string.Empty;
                NamespaceURI = string.Empty;
                Value = value;
                QuoteChar = quoteChar;
            }
        }

        private sealed class Utf8StreamTextReader : TextReader
        {
            private Stream _stream;
            private readonly bool _leaveOpen;
            private readonly byte[] _buf = new byte[4096];
            private int _bufPos;
            private int _bufLen;
            private int _peekedChar = -2;
            private int _pendingLowSurrogate = -1;
            private bool _bomChecked;

            public Utf8StreamTextReader(Stream stream, bool leaveOpen)
            {
                _stream = stream ?? throw new ArgumentNullException("stream");
                _leaveOpen = leaveOpen;
            }

            private int ReadNextByte()
            {
                if (_bufPos >= _bufLen)
                {
                    if (_stream == null) return -1;
                    _bufPos = 0;
                    _bufLen = _stream.Read(_buf, 0, _buf.Length);
                    if (_bufLen <= 0)
                    {
                        _bufLen = 0;
                        return -1;
                    }
                }
                return _buf[_bufPos++];
            }

            private void SkipUtf8BomIfPresent()
            {
                _bomChecked = true;
                if (_stream == null) return;
                while (_bufLen < 3)
                {
                    int n = _stream.Read(_buf, _bufLen, _buf.Length - _bufLen);
                    if (n <= 0) break;
                    _bufLen += n;
                }
                if (_bufLen >= 3 && _buf[0] == 0xEF && _buf[1] == 0xBB && _buf[2] == 0xBF)
                {
                    _bufPos = 3;
                }
            }

            private int ReadNextCharCore()
            {
                if (_pendingLowSurrogate >= 0)
                {
                    int low = _pendingLowSurrogate;
                    _pendingLowSurrogate = -1;
                    return low;
                }

                if (!_bomChecked)
                    SkipUtf8BomIfPresent();

                int b0 = ReadNextByte();
                if (b0 < 0) return -1;
                if (b0 < 0x80) return b0;

                if ((b0 & 0xE0) == 0xC0)
                {
                    int b1 = ReadNextByte();
                    if (b1 < 0) return '\uFFFD';
                    return ((b0 & 0x1F) << 6) | (b1 & 0x3F);
                }

                if ((b0 & 0xF0) == 0xE0)
                {
                    int b1 = ReadNextByte();
                    int b2 = ReadNextByte();
                    if (b1 < 0 || b2 < 0) return '\uFFFD';
                    return ((b0 & 0x0F) << 12) | ((b1 & 0x3F) << 6) | (b2 & 0x3F);
                }

                if ((b0 & 0xF8) == 0xF0)
                {
                    int b1 = ReadNextByte();
                    int b2 = ReadNextByte();
                    int b3 = ReadNextByte();
                    if (b1 < 0 || b2 < 0 || b3 < 0) return '\uFFFD';
                    int cp = ((b0 & 0x07) << 18) | ((b1 & 0x3F) << 12) | ((b2 & 0x3F) << 6) | (b3 & 0x3F);
                    if (cp >= 0x10000 && cp <= 0x10FFFF)
                    {
                        cp -= 0x10000;
                        _pendingLowSurrogate = 0xDC00 + (cp & 0x3FF);
                        return 0xD800 + (cp >> 10);
                    }
                    return '\uFFFD';
                }

                return '\uFFFD';
            }

            public override int Peek()
            {
                if (_peekedChar == -2)
                    _peekedChar = ReadNextCharCore();
                return _peekedChar;
            }

            public override int Read()
            {
                if (_peekedChar != -2)
                {
                    int ch = _peekedChar;
                    _peekedChar = -2;
                    return ch;
                }
                return ReadNextCharCore();
            }

            public override void Dispose()
            {
                if (_stream != null)
                {
                    if (!_leaveOpen) _stream.Dispose();
                    _stream = null;
                }
            }
        }

        private TextReader _input;
        private readonly bool _closeInput;
        private readonly XmlReaderSettings _settings;

        private readonly List<ElementFrame> _elementStack = new List<ElementFrame>();
        private readonly List<System.Xml.Linq.XmlNsBinding> _nsScope = new List<System.Xml.Linq.XmlNsBinding>();
        private readonly List<AttrEntry> _attributes = new List<AttrEntry>();
        private readonly StringBuilder _sb = new StringBuilder();

        private ReadState _readState = ReadState.Initial;
        private XmlNodeType _nodeType = XmlNodeType.None;
        private string _name = string.Empty;
        private string _localName = string.Empty;
        private string _prefix = string.Empty;
        private string _namespaceUri = string.Empty;
        private string _value = string.Empty;
        private int _depth;
        private bool _isEmptyElement;
        private int _attrIndex = -1;

        private bool _pendingPopEndElement;
        private int _pendingEmptyNsMark = -1;

        private int _peekRaw = -2;
        private bool _bomSkipped;
        private int _lineNumber = 1;
        private int _linePosition = 1;
        private long _charsRead;

        private XmlReader(TextReader input, bool closeInput, XmlReaderSettings settings)
        {
            _input = input ?? throw new ArgumentNullException("input");
            _closeInput = closeInput;
            _settings = settings != null ? settings.Clone() : new XmlReaderSettings();
        }

        public static XmlReader Create(string inputUri) => Create(inputUri, null);

        public static XmlReader Create(string inputUri, XmlReaderSettings settings)
        {
            if (inputUri == null) throw new ArgumentNullException("inputUri");
            if (inputUri.Length == 0) throw new ArgumentException("inputUri cannot be empty.");
            var fs = new FileStream(inputUri, FileMode.Open, FileAccess.Read, FileShare.Read);
            return new XmlReader(new Utf8StreamTextReader(fs, leaveOpen: false), closeInput: true, settings: settings);
        }

        public static XmlReader Create(TextReader input) => Create(input, null);

        public static XmlReader Create(TextReader input, XmlReaderSettings settings)
        {
            if (input == null) throw new ArgumentNullException("input");
            bool closeInput = settings != null && settings.CloseInput;
            return new XmlReader(input, closeInput, settings);
        }

        public static XmlReader Create(Stream input) => Create(input, null);

        public static XmlReader Create(Stream input, XmlReaderSettings settings)
        {
            if (input == null) throw new ArgumentNullException("input");
            bool leaveOpen = !(settings != null && settings.CloseInput);
            return new XmlReader(new Utf8StreamTextReader(input, leaveOpen), closeInput: true, settings: settings);
        }

        // ── Properties ───────────────────────────────────────────────────────────

        public XmlReaderSettings Settings => _settings;

        public ReadState ReadState => _readState;

        public bool EOF => _readState == ReadState.EndOfFile;

        public XmlNodeType NodeType => _attrIndex >= 0 ? XmlNodeType.Attribute : _nodeType;

        public string Name => _attrIndex >= 0 ? _attributes[_attrIndex].Name : _name;

        public string LocalName => _attrIndex >= 0 ? _attributes[_attrIndex].LocalName : _localName;

        public string Prefix => _attrIndex >= 0 ? _attributes[_attrIndex].Prefix : _prefix;

        public string NamespaceURI => _attrIndex >= 0 ? _attributes[_attrIndex].NamespaceURI : _namespaceUri;

        public string Value => _attrIndex >= 0 ? _attributes[_attrIndex].Value : _value;

        public bool HasValue
        {
            get
            {
                XmlNodeType nt = NodeType;
                return nt == XmlNodeType.Attribute
                    || nt == XmlNodeType.CDATA
                    || nt == XmlNodeType.Comment
                    || nt == XmlNodeType.DocumentType
                    || nt == XmlNodeType.ProcessingInstruction
                    || nt == XmlNodeType.SignificantWhitespace
                    || nt == XmlNodeType.Text
                    || nt == XmlNodeType.Whitespace
                    || nt == XmlNodeType.XmlDeclaration;
            }
        }

        public int Depth => _attrIndex >= 0 ? _depth + 1 : _depth;

        public bool IsEmptyElement => _attrIndex >= 0 ? false : _isEmptyElement;

        public bool HasAttributes => _attributes.Count > 0;

        public int AttributeCount => _attributes.Count;

        public bool IsDefault => false;

        public char QuoteChar => _attrIndex >= 0 ? _attributes[_attrIndex].QuoteChar : '"';

        public string this[int i] => GetAttribute(i);

        public string this[string name] => GetAttribute(name);

        public string this[string name, string namespaceURI] => GetAttribute(name, namespaceURI);

        // ── Low-level Character Input ────────────────────────────────────────────

        private int PeekRawChar()
        {
            if (_peekRaw == -2)
            {
                _peekRaw = _input != null ? _input.Read() : -1;
                if (!_bomSkipped)
                {
                    _bomSkipped = true;
                    if (_peekRaw == '\uFEFF')
                        _peekRaw = _input != null ? _input.Read() : -1;
                }
            }
            return _peekRaw;
        }

        private int ReadRawChar()
        {
            int ch;
            if (_peekRaw != -2)
            {
                ch = _peekRaw;
                _peekRaw = -2;
            }
            else
            {
                ch = _input != null ? _input.Read() : -1;
                if (!_bomSkipped)
                {
                    _bomSkipped = true;
                    if (ch == '\uFEFF')
                        ch = _input != null ? _input.Read() : -1;
                }
            }

            if (ch >= 0)
            {
                _charsRead++;
                if (_settings.MaxCharactersInDocument > 0 && _charsRead > _settings.MaxCharactersInDocument)
                    ThrowXml("Maximum character count in document exceeded.");
            }
            return ch;
        }

        private int PeekChar()
        {
            int ch = PeekRawChar();
            return ch == '\r' ? '\n' : ch;
        }

        private int ReadChar()
        {
            int ch = ReadRawChar();
            if (ch == '\r')
            {
                if (PeekRawChar() == '\n')
                    ReadRawChar();
                ch = '\n';
            }

            if (ch == '\n')
            {
                _lineNumber++;
                _linePosition = 1;
            }
            else if (ch >= 0)
            {
                _linePosition++;
            }
            return ch;
        }

        private void ThrowXml(string message)
        {
            _readState = ReadState.Error;
            ClearCurrentNode();
            throw new XmlException(message, null, _lineNumber, _linePosition);
        }

        private static bool IsXmlWhitespace(int ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r';

        private static bool IsNameStartChar(int ch)
        {
            if (ch < 0) return false;
            return ch == ':'
                || ch == '_'
                || (ch >= 'A' && ch <= 'Z')
                || (ch >= 'a' && ch <= 'z')
                || ch >= 0xC0;
        }

        private static bool IsNameChar(int ch)
        {
            if (ch < 0) return false;
            return IsNameStartChar(ch)
                || ch == '-'
                || ch == '.'
                || (ch >= '0' && ch <= '9')
                || ch == 0xB7;
        }

        private void SkipWhitespace()
        {
            while (IsXmlWhitespace(PeekChar()))
                ReadChar();
        }

        private string ReadName()
        {
            int first = PeekChar();
            if (!IsNameStartChar(first))
                ThrowXml("Expected an XML name.");

            _sb.Clear();
            _sb.Append((char)ReadChar());
            while (IsNameChar(PeekChar()))
                _sb.Append((char)ReadChar());
            return _sb.ToString();
        }

        private void ClearCurrentNode()
        {
            _nodeType = XmlNodeType.None;
            _name = string.Empty;
            _localName = string.Empty;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = string.Empty;
            _depth = 0;
            _isEmptyElement = false;
            _attrIndex = -1;
            _attributes.Clear();
        }

        private void PopNsScopeTo(int mark)
        {
            while (_nsScope.Count > mark)
                _nsScope.RemoveAt(_nsScope.Count - 1);
        }

        private void FinishPreviousNode()
        {
            _attrIndex = -1;
            _attributes.Clear();

            if (_pendingEmptyNsMark >= 0)
            {
                PopNsScopeTo(_pendingEmptyNsMark);
                _pendingEmptyNsMark = -1;
            }

            if (_pendingPopEndElement)
            {
                _pendingPopEndElement = false;
                if (_elementStack.Count > 0)
                {
                    int top = _elementStack.Count - 1;
                    ElementFrame frame = _elementStack[top];
                    _elementStack.RemoveAt(top);
                    PopNsScopeTo(frame.NsScopeMark);
                }
            }
        }

        // ── Entity & Character Reference Decoding ────────────────────────────────

        private void AppendEntityReference(StringBuilder target)
        {
            var entBuf = new StringBuilder(16);
            while (true)
            {
                int ch = ReadChar();
                if (ch < 0 || ch == '<' || IsXmlWhitespace(ch))
                    ThrowXml("Unterminated XML entity reference.");
                if (ch == ';') break;
                entBuf.Append((char)ch);
            }

            string ent = entBuf.ToString();
            if (ent.Length == 0)
                ThrowXml("Empty XML entity reference.");

            if (ent == "lt") { target.Append('<'); return; }
            if (ent == "gt") { target.Append('>'); return; }
            if (ent == "amp") { target.Append('&'); return; }
            if (ent == "quot") { target.Append('"'); return; }
            if (ent == "apos") { target.Append('\''); return; }

            if (ent[0] == '#')
            {
                int codePoint = 0;
                bool valid = false;
                if (ent.Length > 2 && (ent[1] == 'x' || ent[1] == 'X'))
                {
                    valid = TryParseHex(ent, 2, out codePoint);
                }
                else if (ent.Length > 1)
                {
                    valid = TryParseDec(ent, 1, out codePoint);
                }

                if (!valid || codePoint <= 0 || codePoint > 0x10FFFF || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
                    ThrowXml("Invalid XML character reference: &" + ent + ";");

                if (codePoint <= 0xFFFF)
                {
                    target.Append((char)codePoint);
                }
                else
                {
                    int adj = codePoint - 0x10000;
                    target.Append((char)(0xD800 + (adj >> 10)));
                    target.Append((char)(0xDC00 + (adj & 0x3FF)));
                }
                return;
            }

            ThrowXml("Reference to undeclared entity '" + ent + "'.");
        }

        private static bool TryParseHex(string s, int start, out int result)
        {
            result = 0;
            if (start >= s.Length) return false;
            for (int i = start; i < s.Length; i++)
            {
                char c = s[i];
                int digit;
                if (c >= '0' && c <= '9') digit = c - '0';
                else if (c >= 'a' && c <= 'f') digit = 10 + (c - 'a');
                else if (c >= 'A' && c <= 'F') digit = 10 + (c - 'A');
                else return false;
                if (result > 0x10FFFF) return false;
                result = (result << 4) | digit;
            }
            return true;
        }

        private static bool TryParseDec(string s, int start, out int result)
        {
            result = 0;
            if (start >= s.Length) return false;
            for (int i = start; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9') return false;
                if (result > 0x10FFFF) return false;
                result = result * 10 + (c - '0');
            }
            return true;
        }

        // ── Namespace Resolution ─────────────────────────────────────────────────

        public string LookupNamespace(string prefix)
        {
            string p = prefix ?? string.Empty;
            if (p == "xml") return XmlNamespaceUri;
            if (p == "xmlns") return XmlnsNamespaceUri;
            for (int i = _nsScope.Count - 1; i >= 0; i--)
            {
                if (_nsScope[i].Prefix == p)
                    return _nsScope[i].Uri;
            }
            return p.Length == 0 ? string.Empty : null;
        }

        private void SplitQualifiedName(string rawName, out string prefix, out string localName)
        {
            int colon = rawName.IndexOf(':');
            if (colon < 0)
            {
                prefix = string.Empty;
                localName = rawName;
                return;
            }
            if (colon == 0 || colon == rawName.Length - 1 || rawName.IndexOf(':', colon + 1) >= 0)
                ThrowXml("Invalid qualified XML name: '" + rawName + "'.");
            prefix = rawName.Substring(0, colon);
            localName = rawName.Substring(colon + 1);
        }

        // ── Core Pull Parser ─────────────────────────────────────────────────────

        public bool Read()
        {
            if (_readState == ReadState.Closed || _readState == ReadState.EndOfFile || _readState == ReadState.Error)
                return false;

            if (_readState == ReadState.Initial)
                _readState = ReadState.Interactive;

            while (true)
            {
                FinishPreviousNode();

                int next = PeekChar();
                if (next < 0)
                {
                    if (_elementStack.Count > 0)
                    {
                        ElementFrame unclosed = _elementStack[_elementStack.Count - 1];
                        ThrowXml("Unexpected end of file. Unclosed element: '" + unclosed.Name + "'.");
                    }
                    ClearCurrentNode();
                    _readState = ReadState.EndOfFile;
                    return false;
                }

                if (next == '<')
                {
                    ReadChar(); // consume '<'
                    int after = PeekChar();
                    if (after < 0)
                        ThrowXml("Unexpected end of file after '<'.");

                    if (after == '/')
                    {
                        ReadEndTag();
                        return true;
                    }
                    if (after == '?')
                    {
                        if (ReadProcessingInstructionOrXmlDecl())
                            return true;
                        continue;
                    }
                    if (after == '!')
                    {
                        if (ReadBangMarkup())
                            return true;
                        continue;
                    }

                    ReadStartTag();
                    return true;
                }
                else
                {
                    if (ReadTextOrWhitespace())
                        return true;
                }
            }
        }

        private void ReadStartTag()
        {
            string tagName = ReadName();
            int nsMark = _nsScope.Count;
            bool selfClosing = false;

            while (true)
            {
                bool hadWs = IsXmlWhitespace(PeekChar());
                SkipWhitespace();

                int ch = PeekChar();
                if (ch < 0)
                    ThrowXml("Unterminated start tag '<" + tagName + ">'.");

                if (ch == '>')
                {
                    ReadChar();
                    break;
                }

                if (ch == '/')
                {
                    ReadChar();
                    if (ReadChar() != '>')
                        ThrowXml("Expected '>' after '/' in empty element tag '<" + tagName + "/>'.");
                    selfClosing = true;
                    break;
                }

                if (!hadWs && _attributes.Count > 0)
                    ThrowXml("Whitespace is required between attributes in '<" + tagName + ">'.");

                string attrName = ReadName();
                SkipWhitespace();
                if (ReadChar() != '=')
                    ThrowXml("Expected '=' after attribute name '" + attrName + "'.");
                SkipWhitespace();

                int quote = ReadChar();
                if (quote != '"' && quote != '\'')
                    ThrowXml("Expected quote to start attribute value for '" + attrName + "'.");

                string attrVal = ReadAttributeValue((char)quote);

                for (int i = 0; i < _attributes.Count; i++)
                {
                    if (_attributes[i].Name == attrName)
                        ThrowXml("Duplicate attribute '" + attrName + "' on element '<" + tagName + ">'.");
                }

                _attributes.Add(new AttrEntry(attrName, attrVal, (char)quote));

                if (attrName == "xmlns")
                {
                    _nsScope.Add(new System.Xml.Linq.XmlNsBinding(string.Empty, attrVal));
                }
                else if (attrName.StartsWith("xmlns:"))
                {
                    string nsPrefix = attrName.Substring(6);
                    if (nsPrefix.Length == 0)
                        ThrowXml("Empty namespace prefix in 'xmlns:'.");
                    _nsScope.Add(new System.Xml.Linq.XmlNsBinding(nsPrefix, attrVal));
                }
            }

            // Resolve element QName against updated namespace scope
            SplitQualifiedName(tagName, out string elemPrefix, out string elemLocal);
            string elemNs;
            if (elemPrefix.Length > 0)
            {
                elemNs = LookupNamespace(elemPrefix);
                if (elemNs == null)
                    ThrowXml("Undeclared XML namespace prefix '" + elemPrefix + "' on element '<" + tagName + ">'.");
            }
            else
            {
                elemNs = LookupNamespace(string.Empty);
            }

            // Resolve attribute QNames against updated namespace scope
            for (int i = 0; i < _attributes.Count; i++)
            {
                AttrEntry attr = _attributes[i];
                if (attr.Name == "xmlns")
                {
                    attr.Prefix = string.Empty;
                    attr.LocalName = "xmlns";
                    attr.NamespaceURI = XmlnsNamespaceUri;
                }
                else if (attr.Name.StartsWith("xmlns:"))
                {
                    attr.Prefix = "xmlns";
                    attr.LocalName = attr.Name.Substring(6);
                    attr.NamespaceURI = XmlnsNamespaceUri;
                }
                else
                {
                    SplitQualifiedName(attr.Name, out string attrPrefix, out string attrLocal);
                    attr.Prefix = attrPrefix;
                    attr.LocalName = attrLocal;
                    if (attrPrefix.Length > 0)
                    {
                        string attrNs = LookupNamespace(attrPrefix);
                        if (attrNs == null)
                            ThrowXml("Undeclared XML namespace prefix '" + attrPrefix + "' on attribute '" + attr.Name + "'.");
                        attr.NamespaceURI = attrNs;
                    }
                    else
                    {
                        attr.NamespaceURI = string.Empty;
                    }
                }
            }

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.Element;
            _name = tagName;
            _localName = elemLocal;
            _prefix = elemPrefix;
            _namespaceUri = elemNs;
            _value = string.Empty;
            _isEmptyElement = selfClosing;
            _attrIndex = -1;

            if (selfClosing)
            {
                _pendingEmptyNsMark = nsMark;
            }
            else
            {
                _elementStack.Add(new ElementFrame(tagName, elemLocal, elemPrefix, elemNs, nsMark));
            }
        }

        private string ReadAttributeValue(char quote)
        {
            _sb.Clear();
            while (true)
            {
                int ch = ReadChar();
                if (ch < 0)
                    ThrowXml("Unterminated attribute value.");
                if (ch == quote)
                    return _sb.ToString();
                if (ch == '<')
                    ThrowXml("Character '<' is not allowed inside an attribute value.");
                if (ch == '&')
                {
                    AppendEntityReference(_sb);
                }
                else if (ch == '\t' || ch == '\n')
                {
                    _sb.Append(' ');
                }
                else
                {
                    _sb.Append((char)ch);
                }
            }
        }

        private void ReadEndTag()
        {
            ReadChar(); // consume '/'
            string closeName = ReadName();
            SkipWhitespace();
            if (ReadChar() != '>')
                ThrowXml("Expected '>' in closing tag '</" + closeName + ">'.");

            if (_elementStack.Count == 0)
                ThrowXml("Unexpected closing tag '</" + closeName + ">'.");

            ElementFrame frame = _elementStack[_elementStack.Count - 1];
            if (frame.Name != closeName)
                ThrowXml("Mismatched closing tag '</" + closeName + ">', expected '</" + frame.Name + ">'.");

            _depth = _elementStack.Count - 1;
            _nodeType = XmlNodeType.EndElement;
            _name = frame.Name;
            _localName = frame.LocalName;
            _prefix = frame.Prefix;
            _namespaceUri = frame.NamespaceURI;
            _value = string.Empty;
            _isEmptyElement = false;
            _attrIndex = -1;
            _pendingPopEndElement = true;
        }

        private bool ReadProcessingInstructionOrXmlDecl()
        {
            ReadChar(); // consume '?'
            string target = ReadName();

            if (!IsXmlWhitespace(PeekChar()) && PeekChar() != '?')
                ThrowXml("Expected whitespace or '?>' after processing instruction target '" + target + "'.");

            SkipWhitespace();

            _sb.Clear();
            while (true)
            {
                int ch = ReadChar();
                if (ch < 0)
                    ThrowXml("Unterminated processing instruction '<?" + target + "'.");
                if (ch == '?' && PeekChar() == '>')
                {
                    ReadChar(); // consume '>'
                    break;
                }
                _sb.Append((char)ch);
            }

            string data = _sb.ToString().TrimEnd();

            if (target == "xml")
            {
                _depth = _elementStack.Count;
                _nodeType = XmlNodeType.XmlDeclaration;
                _name = "xml";
                _localName = "xml";
                _prefix = string.Empty;
                _namespaceUri = string.Empty;
                _value = data;
                _isEmptyElement = false;
                _attrIndex = -1;
                ParsePseudoAttributes(data);
                return true;
            }

            if (_settings.IgnoreProcessingInstructions)
                return false;

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.ProcessingInstruction;
            _name = target;
            _localName = target;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = data;
            _isEmptyElement = false;
            _attrIndex = -1;
            return true;
        }

        private void ParsePseudoAttributes(string data)
        {
            int pos = 0;
            int len = data.Length;
            while (pos < len)
            {
                while (pos < len && IsXmlWhitespace(data[pos])) pos++;
                if (pos >= len) break;

                int nameStart = pos;
                while (pos < len && IsNameChar(data[pos])) pos++;
                if (pos == nameStart) break;
                string name = data.Substring(nameStart, pos - nameStart);

                while (pos < len && IsXmlWhitespace(data[pos])) pos++;
                if (pos >= len || data[pos] != '=') break;
                pos++;

                while (pos < len && IsXmlWhitespace(data[pos])) pos++;
                if (pos >= len || (data[pos] != '"' && data[pos] != '\'')) break;
                char quote = data[pos++];

                int valStart = pos;
                while (pos < len && data[pos] != quote) pos++;
                if (pos >= len) break;
                string val = data.Substring(valStart, pos - valStart);
                pos++;

                _attributes.Add(new AttrEntry(name, val, quote));
            }
        }

        private bool ReadBangMarkup()
        {
            ReadChar(); // consume '!'
            int ch = PeekChar();

            if (ch == '-')
            {
                ReadChar();
                if (ReadChar() != '-')
                    ThrowXml("Expected '<!--' to begin XML comment.");
                return ReadComment();
            }

            if (ch == '[')
            {
                ReadChar();
                ExpectLiteral("CDATA[");
                ReadCData();
                return true;
            }

            if (ch == 'D')
            {
                ExpectLiteral("DOCTYPE");
                ReadDocType();
                return true;
            }

            ThrowXml("Unrecognized markup '<!'.");
            return false;
        }

        private void ExpectLiteral(string literal)
        {
            for (int i = 0; i < literal.Length; i++)
            {
                int ch = ReadChar();
                if (ch != literal[i])
                    ThrowXml("Expected '" + literal + "'.");
            }
        }

        private bool ReadComment()
        {
            _sb.Clear();
            while (true)
            {
                int ch = ReadChar();
                if (ch < 0)
                    ThrowXml("Unterminated XML comment.");
                if (ch == '-' && PeekChar() == '-')
                {
                    ReadChar(); // consume second '-'
                    if (ReadChar() != '>')
                        ThrowXml("'--' is not permitted within XML comments.");
                    break;
                }
                _sb.Append((char)ch);
            }

            if (_settings.IgnoreComments)
                return false;

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.Comment;
            _name = string.Empty;
            _localName = string.Empty;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = _sb.ToString();
            _isEmptyElement = false;
            _attrIndex = -1;
            return true;
        }

        private void ReadCData()
        {
            _sb.Clear();
            while (true)
            {
                int ch = ReadChar();
                if (ch < 0)
                    ThrowXml("Unterminated CDATA section.");
                if (ch == ']' && PeekChar() == ']')
                {
                    ReadChar(); // consume second ']'
                    while (PeekChar() == ']')
                    {
                        _sb.Append(']');
                        ReadChar();
                    }
                    if (PeekChar() == '>')
                    {
                        ReadChar(); // consume '>'
                        break;
                    }
                    _sb.Append("]]");
                    continue;
                }
                _sb.Append((char)ch);
            }

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.CDATA;
            _name = string.Empty;
            _localName = string.Empty;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = _sb.ToString();
            _isEmptyElement = false;
            _attrIndex = -1;
        }

        private void ReadDocType()
        {
            SkipWhitespace();
            string docTypeName = ReadName();
            SkipWhitespace();

            _sb.Clear();
            int bracketDepth = 0;
            char inQuote = '\0';

            while (true)
            {
                int ch = ReadChar();
                if (ch < 0)
                    ThrowXml("Unterminated DOCTYPE declaration.");

                if (inQuote != '\0')
                {
                    if (ch == inQuote) inQuote = '\0';
                    if (bracketDepth > 0) _sb.Append((char)ch);
                    continue;
                }

                if (ch == '"' || ch == '\'')
                {
                    inQuote = (char)ch;
                    if (bracketDepth > 0) _sb.Append((char)ch);
                    continue;
                }

                if (ch == '[')
                {
                    bracketDepth++;
                    continue;
                }
                if (ch == ']' && bracketDepth > 0)
                {
                    bracketDepth--;
                    continue;
                }
                if (ch == '>' && bracketDepth == 0)
                    break;

                if (bracketDepth > 0)
                    _sb.Append((char)ch);
            }

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.DocumentType;
            _name = docTypeName;
            _localName = docTypeName;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = _sb.ToString();
            _isEmptyElement = false;
            _attrIndex = -1;
        }

        private bool ReadTextOrWhitespace()
        {
            _sb.Clear();
            bool allWhitespace = true;
            int bracketRun = 0;

            while (true)
            {
                int peek = PeekChar();
                if (peek < 0 || peek == '<')
                    break;

                int ch = ReadChar();
                if (ch == '&')
                {
                    allWhitespace = false;
                    bracketRun = 0;
                    AppendEntityReference(_sb);
                }
                else
                {
                    if (ch == ']')
                    {
                        bracketRun++;
                    }
                    else if (ch == '>' && bracketRun >= 2)
                    {
                        ThrowXml("']]>' is not allowed in character data.");
                    }
                    else
                    {
                        bracketRun = 0;
                    }

                    if (!IsXmlWhitespace(ch))
                        allWhitespace = false;

                    _sb.Append((char)ch);
                }
            }

            if (allWhitespace)
            {
                if (_settings.IgnoreWhitespace)
                    return false;

                _depth = _elementStack.Count;
                _nodeType = XmlNodeType.Whitespace;
                _name = string.Empty;
                _localName = string.Empty;
                _prefix = string.Empty;
                _namespaceUri = string.Empty;
                _value = _sb.ToString();
                _isEmptyElement = false;
                _attrIndex = -1;
                return true;
            }

            _depth = _elementStack.Count;
            _nodeType = XmlNodeType.Text;
            _name = string.Empty;
            _localName = string.Empty;
            _prefix = string.Empty;
            _namespaceUri = string.Empty;
            _value = _sb.ToString();
            _isEmptyElement = false;
            _attrIndex = -1;
            return true;
        }

        // ── Attribute Access & Navigation ────────────────────────────────────────

        public string GetAttribute(string name)
        {
            if (name == null) return null;
            for (int i = 0; i < _attributes.Count; i++)
            {
                if (_attributes[i].Name == name)
                    return _attributes[i].Value;
            }
            return null;
        }

        public string GetAttribute(string name, string namespaceURI)
        {
            if (name == null) return null;
            string ns = namespaceURI ?? string.Empty;
            for (int i = 0; i < _attributes.Count; i++)
            {
                AttrEntry attr = _attributes[i];
                if (attr.LocalName == name && attr.NamespaceURI == ns)
                    return attr.Value;
            }
            return null;
        }

        public string GetAttribute(int i)
        {
            if (i < 0 || i >= _attributes.Count)
                throw new ArgumentOutOfRangeException("i");
            return _attributes[i].Value;
        }

        public bool MoveToAttribute(string name)
        {
            if (name == null) return false;
            for (int i = 0; i < _attributes.Count; i++)
            {
                if (_attributes[i].Name == name)
                {
                    _attrIndex = i;
                    return true;
                }
            }
            return false;
        }

        public bool MoveToAttribute(string name, string ns)
        {
            if (name == null) return false;
            string targetNs = ns ?? string.Empty;
            for (int i = 0; i < _attributes.Count; i++)
            {
                AttrEntry attr = _attributes[i];
                if (attr.LocalName == name && attr.NamespaceURI == targetNs)
                {
                    _attrIndex = i;
                    return true;
                }
            }
            return false;
        }

        public void MoveToAttribute(int i)
        {
            if (i < 0 || i >= _attributes.Count)
                throw new ArgumentOutOfRangeException("i");
            _attrIndex = i;
        }

        public bool MoveToFirstAttribute()
        {
            if (_attributes.Count == 0)
                return false;
            _attrIndex = 0;
            return true;
        }

        public bool MoveToNextAttribute()
        {
            if (_attributes.Count == 0)
                return false;
            if (_attrIndex + 1 < _attributes.Count)
            {
                _attrIndex++;
                return true;
            }
            return false;
        }

        public bool MoveToElement()
        {
            if (_attrIndex >= 0)
            {
                _attrIndex = -1;
                return true;
            }
            return false;
        }

        // ── Content & Structural Navigation Helpers ──────────────────────────────

        public XmlNodeType MoveToContent()
        {
            if (_attrIndex >= 0)
                MoveToElement();

            while (true)
            {
                XmlNodeType nt = NodeType;
                if (nt == XmlNodeType.Element
                    || nt == XmlNodeType.EndElement
                    || nt == XmlNodeType.Text
                    || nt == XmlNodeType.CDATA
                    || nt == XmlNodeType.EntityReference
                    || nt == XmlNodeType.EndEntity)
                {
                    return nt;
                }

                if (!Read())
                    return NodeType;
            }
        }

        public bool IsStartElement()
            => MoveToContent() == XmlNodeType.Element;

        public bool IsStartElement(string name)
            => MoveToContent() == XmlNodeType.Element && Name == name;

        public bool IsStartElement(string localname, string ns)
            => MoveToContent() == XmlNodeType.Element && LocalName == localname && NamespaceURI == ns;

        public void ReadStartElement()
        {
            if (!IsStartElement())
                ThrowXml("Expected start element.");
            Read();
        }

        public void ReadStartElement(string name)
        {
            if (MoveToContent() != XmlNodeType.Element)
                ThrowXml("Expected start element '" + name + "'.");
            if (Name != name)
                ThrowXml("Expected start element '" + name + "', found '" + Name + "'.");
            Read();
        }

        public void ReadStartElement(string localname, string ns)
        {
            if (MoveToContent() != XmlNodeType.Element)
                ThrowXml("Expected start element '" + localname + "'.");
            if (LocalName != localname || NamespaceURI != ns)
                ThrowXml("Expected start element '" + localname + "' in namespace '" + ns + "'.");
            Read();
        }

        public void ReadEndElement()
        {
            if (MoveToContent() != XmlNodeType.EndElement)
                ThrowXml("Expected end element.");
            Read();
        }

        public bool ReadToFollowing(string name)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("name cannot be null or empty.");

            while (Read())
            {
                if (NodeType == XmlNodeType.Element && Name == name)
                    return true;
            }
            return false;
        }

        public bool ReadToFollowing(string localName, string namespaceURI)
        {
            if (string.IsNullOrEmpty(localName))
                throw new ArgumentException("localName cannot be null or empty.");
            string ns = namespaceURI ?? string.Empty;

            while (Read())
            {
                if (NodeType == XmlNodeType.Element && LocalName == localName && NamespaceURI == ns)
                    return true;
            }
            return false;
        }

        public string ReadElementContentAsString()
        {
            if (NodeType != XmlNodeType.Element)
                throw new InvalidOperationException("ReadElementContentAsString can only be called on an Element node.");

            if (IsEmptyElement)
            {
                Read();
                return string.Empty;
            }

            var content = new StringBuilder();
            while (Read())
            {
                XmlNodeType nt = NodeType;
                if (nt == XmlNodeType.EndElement)
                {
                    Read();
                    return content.ToString();
                }
                if (nt == XmlNodeType.Text
                    || nt == XmlNodeType.CDATA
                    || nt == XmlNodeType.Whitespace
                    || nt == XmlNodeType.SignificantWhitespace)
                {
                    content.Append(Value);
                }
                else if (nt == XmlNodeType.Comment || nt == XmlNodeType.ProcessingInstruction)
                {
                    continue;
                }
                else if (nt == XmlNodeType.Element)
                {
                    ThrowXml("ReadElementContentAsString cannot be called on an element that has child elements.");
                }
            }

            ThrowXml("Unexpected end of file while reading element content.");
            return string.Empty;
        }

        public string ReadElementContentAsString(string localName, string namespaceURI)
        {
            if (NodeType != XmlNodeType.Element)
                throw new InvalidOperationException("ReadElementContentAsString can only be called on an Element node.");
            if (LocalName != localName || NamespaceURI != (namespaceURI ?? string.Empty))
                ThrowXml("Expected element '" + localName + "' in namespace '" + (namespaceURI ?? string.Empty) + "'.");
            return ReadElementContentAsString();
        }

        public string ReadString()
        {
            if (_readState != ReadState.Interactive)
                return string.Empty;

            MoveToElement();
            if (NodeType == XmlNodeType.Element)
            {
                if (IsEmptyElement)
                    return string.Empty;
                if (!Read())
                    throw new InvalidOperationException("Unexpected end of file in ReadString.");
                if (NodeType == XmlNodeType.EndElement)
                    return string.Empty;
            }

            var content = new StringBuilder();
            while (true)
            {
                XmlNodeType nt = NodeType;
                if (nt == XmlNodeType.Text
                    || nt == XmlNodeType.CDATA
                    || nt == XmlNodeType.Whitespace
                    || nt == XmlNodeType.SignificantWhitespace)
                {
                    content.Append(Value);
                    if (!Read())
                        break;
                }
                else
                {
                    break;
                }
            }
            return content.ToString();
        }

        public void Skip()
        {
            if (_readState != ReadState.Interactive)
                return;

            MoveToElement();
            if (NodeType == XmlNodeType.Element && !IsEmptyElement)
            {
                int targetDepth = Depth;
                while (Read() && Depth > targetDepth)
                {
                }
                if (NodeType == XmlNodeType.EndElement)
                    Read();
            }
            else
            {
                Read();
            }
        }

        public void Close() => Dispose();

        public void Dispose()
        {
            if (_readState != ReadState.Closed)
            {
                _readState = ReadState.Closed;
                ClearCurrentNode();
                _elementStack.Clear();
                _nsScope.Clear();
                _sb.Clear();
                if (_closeInput && _input != null)
                    _input.Dispose();
                _input = null;
            }
        }
    }
}
