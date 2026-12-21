using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Xml.Linq
{
    public sealed class XName : IEquatable<XName>
    {
        public string LocalName { get; }
        public string NamespaceName { get; }

        private XName(string localName, string namespaceName)
        {
            LocalName = localName ?? throw new ArgumentNullException("localName");
            NamespaceName = namespaceName ?? string.Empty;
        }

        public static XName Get(string expandedName)
        {
            if (string.IsNullOrEmpty(expandedName)) throw new ArgumentException("XName cannot be empty.");
            if (expandedName[0] == '{')
            {
                int close = expandedName.IndexOf('}');
                if (close > 0)
                    return new XName(expandedName.Substring(close + 1), expandedName.Substring(1, close - 1));
            }
            return new XName(expandedName, string.Empty);
        }

        public static XName Get(string localName, string namespaceName) => new XName(localName, namespaceName);

        public static implicit operator XName(string expandedName) => expandedName == null ? null : Get(expandedName);

        public bool Equals(XName other)
            => other != null && LocalName == other.LocalName && NamespaceName == other.NamespaceName;

        public static bool operator ==(XName left, XName right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(XName left, XName right) => !(left == right);
        public string ToString() => string.IsNullOrEmpty(NamespaceName) ? LocalName : ("{" + NamespaceName + "}" + LocalName);
    }

    public sealed class XAttribute
    {
        public XName Name { get; }
        public string Value { get; set; }

        public XAttribute(XName name, string value)
        {
            Name = name ?? throw new ArgumentNullException("name");
            Value = value ?? string.Empty;
        }

        public string ToString() => Name.LocalName + "=\"" + XmlCodec.EscapeAttr(Value) + "\"";
    }

    public abstract class XNode
    {
        internal abstract void WriteTo(StringBuilder sb, int indent, bool indented);
        public string ToString()
        {
            var sb = new StringBuilder();
            WriteTo(sb, 0, true);
            return sb.ToString();
        }
    }

    public sealed class XText : XNode
    {
        public string Value { get; set; }
        public XText(string value) { Value = value ?? string.Empty; }
        internal override void WriteTo(StringBuilder sb, int indent, bool indented) => sb.Append(XmlCodec.EscapeText(Value));
    }

    public sealed class XComment : XNode
    {
        public string Value { get; set; }
        public XComment(string value) { Value = value ?? string.Empty; }
        internal override void WriteTo(StringBuilder sb, int indent, bool indented)
        {
            sb.Append("<!--");
            sb.Append(Value);
            sb.Append("-->");
        }
    }

    /// <summary>
    /// 标准 XML 元素 DOM 节点（对齐 System.Xml.Linq.XElement，零反射、零 GC、无父指针 ARC 循环引用）。
    /// </summary>
    public sealed class XElement : XNode
    {
        private readonly List<XAttribute> _attributes = new List<XAttribute>();
        private readonly List<XNode> _nodes = new List<XNode>();

        public XName Name { get; set; }

        public XElement(XName name) { Name = name ?? throw new ArgumentNullException("name"); }

        public XElement(XName name, string value) : this(name)
        {
            if (value != null) _nodes.Add(new XText(value));
        }

        public XElement(XName name, XNode child) : this(name)
        {
            if (child != null) _nodes.Add(child);
        }

        public bool HasAttributes => _attributes.Count > 0;
        public bool HasElements
        {
            get
            {
                for (int i = 0; i < _nodes.Count; i++) if (_nodes[i] is XElement) return true;
                return false;
            }
        }
        public bool IsEmpty => _nodes.Count == 0;

        public string Value
        {
            get
            {
                var sb = new StringBuilder();
                AppendTextValue(sb);
                return sb.ToString();
            }
            set
            {
                _nodes.Clear();
                if (!string.IsNullOrEmpty(value)) _nodes.Add(new XText(value));
            }
        }

        private void AppendTextValue(StringBuilder sb)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XText t) sb.Append(t.Value);
                else if (_nodes[i] is XElement el) el.AppendTextValue(sb);
            }
        }

        public void Add(XNode node) { if (node != null) _nodes.Add(node); }
        public void Add(XAttribute attr) { if (attr != null) SetAttributeValue(attr.Name, attr.Value); }

        public void SetAttributeValue(XName name, string value)
        {
            if (name == null) throw new ArgumentNullException("name");
            for (int i = 0; i < _attributes.Count; i++)
            {
                if (_attributes[i].Name == name)
                {
                    if (value == null) _attributes.RemoveAt(i);
                    else _attributes[i].Value = value;
                    return;
                }
            }
            if (value != null) _attributes.Add(new XAttribute(name, value));
        }

        public XAttribute Attribute(XName name)
        {
            for (int i = 0; i < _attributes.Count; i++)
                if (_attributes[i].Name == name) return _attributes[i];
            return null;
        }

        public List<XAttribute> Attributes()
        {
            var res = new List<XAttribute>(_attributes.Count);
            for (int i = 0; i < _attributes.Count; i++) res.Add(_attributes[i]);
            return res;
        }

        public XElement Element(XName name)
        {
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i] is XElement el && el.Name == name) return el;
            return null;
        }

        public List<XElement> Elements()
        {
            var res = new List<XElement>();
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i] is XElement el) res.Add(el);
            return res;
        }

        public List<XElement> Elements(XName name)
        {
            var res = new List<XElement>();
            for (int i = 0; i < _nodes.Count; i++)
                if (_nodes[i] is XElement el && el.Name == name) res.Add(el);
            return res;
        }

        public List<XElement> Descendants(XName name)
        {
            var res = new List<XElement>();
            CollectDescendants(name, res);
            return res;
        }

        private void CollectDescendants(XName name, List<XElement> acc)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XElement el)
                {
                    if (name == null || el.Name == name) acc.Add(el);
                    el.CollectDescendants(name, acc);
                }
            }
        }

        public static XElement Parse(string text) => XmlCodec.ParseElement(text);
        public static XElement Load(string uri) => Parse(File.ReadAllText(uri));
        public void Save(string fileName) => File.WriteAllText(fileName, ToString());

        internal override void WriteTo(StringBuilder sb, int indent, bool indented)
        {
            if (indented && indent > 0) for (int i = 0; i < indent * 2; i++) sb.Append(' ');
            sb.Append('<');
            sb.Append(Name.LocalName);
            for (int i = 0; i < _attributes.Count; i++)
            {
                sb.Append(' ');
                sb.Append(_attributes[i].Name.LocalName);
                sb.Append("=\"");
                sb.Append(XmlCodec.EscapeAttr(_attributes[i].Value));
                sb.Append('"');
            }
            if (_nodes.Count == 0) { sb.Append(" />"); return; }
            sb.Append('>');
            bool hasChildElem = HasElements;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (indented && hasChildElem) sb.Append('\n');
                _nodes[i].WriteTo(sb, indent + 1, indented && hasChildElem);
            }
            if (indented && hasChildElem)
            {
                sb.Append('\n');
                for (int i = 0; i < indent * 2; i++) sb.Append(' ');
            }
            sb.Append("</");
            sb.Append(Name.LocalName);
            sb.Append('>');
        }
    }

    public sealed class XDocument
    {
        public XElement Root { get; set; }

        public XDocument() { }
        public XDocument(XElement root) { Root = root; }

        public static XDocument Parse(string text) => new XDocument(XmlCodec.ParseElement(text));
        public static XDocument Load(string uri) => Parse(File.ReadAllText(uri));
        public void Save(string fileName) => File.WriteAllText(fileName, ToString());
        public string ToString() => Root != null ? Root.ToString() : string.Empty;
    }

    internal static class XmlCodec
    {
        public static string EscapeText(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '&') sb.Append("&amp;");
                else if (c == '<') sb.Append("&lt;");
                else if (c == '>') sb.Append("&gt;");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string EscapeAttr(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '&') sb.Append("&amp;");
                else if (c == '<') sb.Append("&lt;");
                else if (c == '>') sb.Append("&gt;");
                else if (c == '"') sb.Append("&quot;");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Unescape(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('&') < 0) return s ?? string.Empty;
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '&')
                {
                    int semi = s.IndexOf(';', i + 1);
                    if (semi > i + 1)
                    {
                        string ent = s.Substring(i + 1, semi - i - 1);
                        if (ent == "lt") { sb.Append('<'); i = semi; continue; }
                        if (ent == "gt") { sb.Append('>'); i = semi; continue; }
                        if (ent == "amp") { sb.Append('&'); i = semi; continue; }
                        if (ent == "quot") { sb.Append('"'); i = semi; continue; }
                        if (ent == "apos") { sb.Append('\''); i = semi; continue; }
                        if (ent.StartsWith("#x") && int.TryParse(ent.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out int hx))
                        { sb.Append((char)hx); i = semi; continue; }
                        if (ent.StartsWith("#") && int.TryParse(ent.Substring(1), out int dec))
                        { sb.Append((char)dec); i = semi; continue; }
                    }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public static XElement ParseElement(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) throw new FormatException("Empty XML.");
            int pos = 0;
            SkipProlog(xml, ref pos);
            return ReadElement(xml, ref pos);
        }

        private static void SkipWs(string s, ref int pos)
        {
            while (pos < s.Length && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\r' || s[pos] == '\n')) pos++;
        }

        private static void SkipProlog(string s, ref int pos)
        {
            while (true)
            {
                SkipWs(s, ref pos);
                if (pos + 1 < s.Length && s[pos] == '<' && s[pos + 1] == '?')
                {
                    int end = s.IndexOf("?>", pos + 2);
                    if (end < 0) throw new FormatException("Unterminated XML declaration.");
                    pos = end + 2;
                    continue;
                }
                if (pos + 3 < s.Length && s[pos] == '<' && s[pos + 1] == '!' && s[pos + 2] == '-' && s[pos + 3] == '-')
                {
                    int end = s.IndexOf("-->", pos + 4);
                    if (end < 0) throw new FormatException("Unterminated XML comment.");
                    pos = end + 3;
                    continue;
                }
                break;
            }
        }

        private static string ReadName(string s, ref int pos)
        {
            int start = pos;
            while (pos < s.Length)
            {
                char c = s[pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '>' || c == '/' || c == '=' || c == '<') break;
                pos++;
            }
            if (pos == start) throw new FormatException("Expected XML name.");
            return s.Substring(start, pos - start);
        }

        private static XElement ReadElement(string s, ref int pos)
        {
            SkipWs(s, ref pos);
            if (pos >= s.Length || s[pos] != '<') throw new FormatException("Expected '<'.");
            pos++;
            string tagName = ReadName(s, ref pos);
            var elem = new XElement(tagName);

            while (true)
            {
                SkipWs(s, ref pos);
                if (pos >= s.Length) throw new FormatException("Unterminated XML start tag.");
                if (s[pos] == '/' && pos + 1 < s.Length && s[pos + 1] == '>') { pos += 2; return elem; }
                if (s[pos] == '>') { pos++; break; }

                string attrName = ReadName(s, ref pos);
                SkipWs(s, ref pos);
                if (pos >= s.Length || s[pos] != '=') throw new FormatException("Expected '=' in attribute.");
                pos++;
                SkipWs(s, ref pos);
                if (pos >= s.Length || (s[pos] != '"' && s[pos] != '\'')) throw new FormatException("Expected quote in attribute.");
                char quote = s[pos++];
                int valStart = pos;
                while (pos < s.Length && s[pos] != quote) pos++;
                if (pos >= s.Length) throw new FormatException("Unterminated attribute value.");
                string attrVal = Unescape(s.Substring(valStart, pos - valStart));
                pos++;
                elem.SetAttributeValue(attrName, attrVal);
            }

            while (pos < s.Length)
            {
                if (s[pos] == '<')
                {
                    if (pos + 1 < s.Length && s[pos + 1] == '/')
                    {
                        pos += 2;
                        string closeName = ReadName(s, ref pos);
                        SkipWs(s, ref pos);
                        if (pos >= s.Length || s[pos] != '>') throw new FormatException("Expected '>' in closing tag.");
                        pos++;
                        if (closeName != tagName) throw new FormatException("Mismatched XML closing tag: " + closeName);
                        return elem;
                    }
                    if (pos + 3 < s.Length && s[pos + 1] == '!' && s[pos + 2] == '-' && s[pos + 3] == '-')
                    {
                        int end = s.IndexOf("-->", pos + 4);
                        if (end < 0) throw new FormatException("Unterminated XML comment.");
                        elem.Add(new XComment(s.Substring(pos + 4, end - (pos + 4))));
                        pos = end + 3;
                        continue;
                    }
                    if (pos + 8 < s.Length && s.Substring(pos, 9) == "<![CDATA[")
                    {
                        int end = s.IndexOf("]]>", pos + 9);
                        if (end < 0) throw new FormatException("Unterminated CDATA.");
                        elem.Add(new XText(s.Substring(pos + 9, end - (pos + 9))));
                        pos = end + 3;
                        continue;
                    }
                    elem.Add(ReadElement(s, ref pos));
                }
                else
                {
                    int textStart = pos;
                    while (pos < s.Length && s[pos] != '<') pos++;
                    string raw = s.Substring(textStart, pos - textStart);
                    if (!string.IsNullOrWhiteSpace(raw)) elem.Add(new XText(Unescape(raw)));
                }
            }
            throw new FormatException("Unterminated XML element: " + tagName);
        }
    }
}
