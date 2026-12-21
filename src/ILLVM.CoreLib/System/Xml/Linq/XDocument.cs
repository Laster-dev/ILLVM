using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Xml.Linq
{
    public sealed class XNamespace : IEquatable<XNamespace>
    {
        private static XNamespace s_none;
        private static XNamespace s_xml;
        private static XNamespace s_xmlns;

        public static XNamespace None => s_none ?? (s_none = new XNamespace(string.Empty));
        public static XNamespace Xml => s_xml ?? (s_xml = new XNamespace("http://www.w3.org/XML/1998/namespace"));
        public static XNamespace Xmlns => s_xmlns ?? (s_xmlns = new XNamespace("http://www.w3.org/2000/xmlns/"));

        public string NamespaceName { get; }

        private XNamespace(string namespaceName)
        {
            NamespaceName = namespaceName;
        }

        public static XNamespace Get(string namespaceName)
        {
            if (namespaceName == null) throw new ArgumentNullException("namespaceName");
            if (namespaceName.Length == 0) return None;
            if (namespaceName == "http://www.w3.org/XML/1998/namespace") return Xml;
            if (namespaceName == "http://www.w3.org/2000/xmlns/") return Xmlns;
            return new XNamespace(namespaceName);
        }

        public XName GetName(string localName) => XName.Get(localName, this);

        public static implicit operator XNamespace(string namespaceName)
            => namespaceName == null ? null : Get(namespaceName);

        public static XName operator +(XNamespace ns, string localName)
            => (ns ?? None).GetName(localName);

        public bool Equals(XNamespace other)
            => (object)other != null && NamespaceName == other.NamespaceName;

        public static bool operator ==(XNamespace left, XNamespace right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(XNamespace left, XNamespace right) => !(left == right);

        public override int GetHashCode() => NamespaceName.GetHashCode();
        public override string ToString() => NamespaceName;
    }

    public sealed class XName : IEquatable<XName>
    {
        public string LocalName { get; }
        public XNamespace Namespace { get; }
        public string NamespaceName => Namespace.NamespaceName;

        internal XName(string localName, XNamespace ns)
        {
            if (string.IsNullOrEmpty(localName)) throw new ArgumentException("XName localName cannot be empty.");
            LocalName = localName;
            Namespace = ns ?? XNamespace.None;
        }

        public static XName Get(string expandedName)
        {
            if (string.IsNullOrEmpty(expandedName)) throw new ArgumentException("XName cannot be empty.");
            if (expandedName[0] == '{')
            {
                int close = expandedName.IndexOf('}');
                if (close > 0)
                    return new XName(expandedName.Substring(close + 1), XNamespace.Get(expandedName.Substring(1, close - 1)));
            }
            return new XName(expandedName, XNamespace.None);
        }

        public static XName Get(string localName, string namespaceName)
            => new XName(localName, string.IsNullOrEmpty(namespaceName) ? XNamespace.None : XNamespace.Get(namespaceName));

        internal static XName Get(string localName, XNamespace ns)
            => new XName(localName, ns);

        public static implicit operator XName(string expandedName) => expandedName == null ? null : Get(expandedName);

        public bool Equals(XName other)
            => (object)other != null && LocalName == other.LocalName && Namespace == other.Namespace;

        public static bool operator ==(XName left, XName right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(XName left, XName right) => !(left == right);
        public override int GetHashCode() => LocalName.GetHashCode() ^ NamespaceName.GetHashCode();
        public override string ToString() => string.IsNullOrEmpty(NamespaceName) ? LocalName : ("{" + NamespaceName + "}" + LocalName);
    }

    public sealed class XAttribute
    {
        public XName Name { get; }
        public string Value { get; set; }

        public bool IsNamespaceDeclaration
            => (Name.Namespace == XNamespace.None && Name.LocalName == "xmlns") || Name.Namespace == XNamespace.Xmlns;

        public XAttribute(XName name, string value)
        {
            Name = name ?? throw new ArgumentNullException("name");
            Value = value ?? string.Empty;
        }

        public override string ToString()
        {
            string attrName = Name.Namespace == XNamespace.Xmlns ? ("xmlns:" + Name.LocalName) : Name.LocalName;
            return attrName + "=\"" + XmlCodec.EscapeAttr(Value) + "\"";
        }
    }

    internal sealed class XmlNsBinding
    {
        public readonly string Prefix;
        public readonly string Uri;

        public XmlNsBinding(string prefix, string uri)
        {
            Prefix = prefix;
            Uri = uri;
        }
    }

    public abstract class XNode
    {
        internal abstract void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope);

        public override string ToString()
        {
            var sb = new StringBuilder();
            WriteTo(sb, 0, true, new List<XmlNsBinding>());
            return sb.ToString();
        }
    }

    public sealed class XText : XNode
    {
        public string Value { get; set; }
        public XText(string value) { Value = value ?? string.Empty; }
        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
            => sb.Append(XmlCodec.EscapeText(Value));
    }

    public sealed class XComment : XNode
    {
        public string Value { get; set; }
        public XComment(string value) { Value = value ?? string.Empty; }
        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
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

        public XNamespace GetDefaultNamespace()
        {
            for (int i = 0; i < _attributes.Count; i++)
            {
                var a = _attributes[i];
                if (a.Name.Namespace == XNamespace.None && a.Name.LocalName == "xmlns")
                    return XNamespace.Get(a.Value);
            }
            return XNamespace.None;
        }

        public XNamespace GetNamespaceOfPrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return GetDefaultNamespace();
            if (prefix == "xml") return XNamespace.Xml;
            if (prefix == "xmlns") return XNamespace.Xmlns;
            for (int i = 0; i < _attributes.Count; i++)
            {
                var a = _attributes[i];
                if (a.Name.Namespace == XNamespace.Xmlns && a.Name.LocalName == prefix)
                    return XNamespace.Get(a.Value);
            }
            return null;
        }

        public string GetPrefixOfNamespace(XNamespace ns)
        {
            if (ns == null || ns == XNamespace.None) return null;
            if (ns == XNamespace.Xml) return "xml";
            if (ns == XNamespace.Xmlns) return "xmlns";
            for (int i = 0; i < _attributes.Count; i++)
            {
                var a = _attributes[i];
                if (a.Name.Namespace == XNamespace.Xmlns && a.Value == ns.NamespaceName)
                    return a.Name.LocalName;
            }
            return null;
        }

        public static XElement Parse(string text) => XmlCodec.ParseElement(text);
        public static XElement Load(string uri) => Parse(File.ReadAllText(uri));
        public void Save(string fileName) => File.WriteAllText(fileName, ToString());

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            int savedScope = nsScope.Count;
            for (int i = 0; i < _attributes.Count; i++)
            {
                var a = _attributes[i];
                if (a.Name.Namespace == XNamespace.None && a.Name.LocalName == "xmlns")
                    nsScope.Add(new XmlNsBinding(string.Empty, a.Value));
                else if (a.Name.Namespace == XNamespace.Xmlns)
                    nsScope.Add(new XmlNsBinding(a.Name.LocalName, a.Value));
            }

            string elemNs = Name.NamespaceName;
            string activeDefaultNs = XmlCodec.LookupPrefixUri(nsScope, string.Empty);
            string qualifiedTagName;
            bool emitDefaultNsAttr = false;
            string defaultNsAttrVal = null;

            if (elemNs.Length == 0)
            {
                qualifiedTagName = Name.LocalName;
                if (activeDefaultNs.Length > 0)
                {
                    emitDefaultNsAttr = true;
                    defaultNsAttrVal = string.Empty;
                    nsScope.Add(new XmlNsBinding(string.Empty, string.Empty));
                }
            }
            else if (activeDefaultNs == elemNs)
            {
                qualifiedTagName = Name.LocalName;
            }
            else
            {
                string existingPrefix = XmlCodec.LookupUriPrefix(nsScope, elemNs);
                if (existingPrefix != null)
                {
                    qualifiedTagName = existingPrefix + ":" + Name.LocalName;
                }
                else
                {
                    qualifiedTagName = Name.LocalName;
                    emitDefaultNsAttr = true;
                    defaultNsAttrVal = elemNs;
                    nsScope.Add(new XmlNsBinding(string.Empty, elemNs));
                }
            }

            if (indented && indent > 0) for (int i = 0; i < indent * 2; i++) sb.Append(' ');
            sb.Append('<');
            sb.Append(qualifiedTagName);

            if (emitDefaultNsAttr)
            {
                sb.Append(" xmlns=\"");
                sb.Append(XmlCodec.EscapeAttr(defaultNsAttrVal));
                sb.Append('"');
            }

            for (int i = 0; i < _attributes.Count; i++)
            {
                var attr = _attributes[i];
                if (attr.Name.Namespace == XNamespace.Xmlns)
                {
                    sb.Append(" xmlns:");
                    sb.Append(attr.Name.LocalName);
                    sb.Append("=\"");
                    sb.Append(XmlCodec.EscapeAttr(attr.Value));
                    sb.Append('"');
                }
                else if (attr.Name.Namespace == XNamespace.None)
                {
                    sb.Append(' ');
                    sb.Append(attr.Name.LocalName);
                    sb.Append("=\"");
                    sb.Append(XmlCodec.EscapeAttr(attr.Value));
                    sb.Append('"');
                }
                else
                {
                    string attrNs = attr.Name.NamespaceName;
                    string p = XmlCodec.LookupUriPrefix(nsScope, attrNs);
                    if (p == null)
                    {
                        p = XmlCodec.AllocatePrefix(nsScope);
                        nsScope.Add(new XmlNsBinding(p, attrNs));
                        sb.Append(" xmlns:");
                        sb.Append(p);
                        sb.Append("=\"");
                        sb.Append(XmlCodec.EscapeAttr(attrNs));
                        sb.Append('"');
                    }
                    sb.Append(' ');
                    sb.Append(p);
                    sb.Append(':');
                    sb.Append(attr.Name.LocalName);
                    sb.Append("=\"");
                    sb.Append(XmlCodec.EscapeAttr(attr.Value));
                    sb.Append('"');
                }
            }

            if (_nodes.Count == 0)
            {
                sb.Append(" />");
                while (nsScope.Count > savedScope) nsScope.RemoveAt(nsScope.Count - 1);
                return;
            }
            sb.Append('>');
            bool hasChildElem = HasElements;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (indented && hasChildElem) sb.Append('\n');
                _nodes[i].WriteTo(sb, indent + 1, indented && hasChildElem, nsScope);
            }
            if (indented && hasChildElem)
            {
                sb.Append('\n');
                for (int i = 0; i < indent * 2; i++) sb.Append(' ');
            }
            sb.Append("</");
            sb.Append(qualifiedTagName);
            sb.Append('>');
            while (nsScope.Count > savedScope) nsScope.RemoveAt(nsScope.Count - 1);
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
        public override string ToString() => Root != null ? Root.ToString() : string.Empty;
    }

    internal static class XmlCodec
    {
        public static string LookupPrefixUri(List<XmlNsBinding> scope, string prefix)
        {
            if (prefix == "xml") return XNamespace.Xml.NamespaceName;
            if (prefix == "xmlns") return XNamespace.Xmlns.NamespaceName;
            for (int i = scope.Count - 1; i >= 0; i--)
            {
                if (scope[i].Prefix == prefix) return scope[i].Uri;
            }
            return string.Empty;
        }

        public static bool TryLookupPrefixUri(List<XmlNsBinding> scope, string prefix, out string uri)
        {
            if (prefix == "xml") { uri = XNamespace.Xml.NamespaceName; return true; }
            if (prefix == "xmlns") { uri = XNamespace.Xmlns.NamespaceName; return true; }
            for (int i = scope.Count - 1; i >= 0; i--)
            {
                if (scope[i].Prefix == prefix) { uri = scope[i].Uri; return true; }
            }
            uri = null;
            return false;
        }

        public static string LookupUriPrefix(List<XmlNsBinding> scope, string uri)
        {
            if (string.IsNullOrEmpty(uri)) return null;
            if (uri == XNamespace.Xml.NamespaceName) return "xml";
            if (uri == XNamespace.Xmlns.NamespaceName) return "xmlns";
            for (int i = scope.Count - 1; i >= 0; i--)
            {
                string p = scope[i].Prefix;
                if (p.Length > 0 && scope[i].Uri == uri)
                {
                    if (LookupPrefixUri(scope, p) == uri) return p;
                }
            }
            return null;
        }

        public static string AllocatePrefix(List<XmlNsBinding> scope)
        {
            int idx = 1;
            while (true)
            {
                string candidate = "p" + idx.ToString();
                if (!TryLookupPrefixUri(scope, candidate, out _)) return candidate;
                idx++;
            }
        }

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
            var nsScope = new List<XmlNsBinding>();
            return ReadElement(xml, ref pos, nsScope);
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

        private static XName ResolveElementName(string rawName, List<XmlNsBinding> nsScope)
        {
            int colon = rawName.IndexOf(':');
            if (colon > 0)
            {
                string prefix = rawName.Substring(0, colon);
                string local = rawName.Substring(colon + 1);
                if (!TryLookupPrefixUri(nsScope, prefix, out string uri))
                    throw new FormatException("Undeclared XML namespace prefix: " + prefix);
                return XName.Get(local, uri);
            }
            string defaultNs = LookupPrefixUri(nsScope, string.Empty);
            return XName.Get(rawName, defaultNs);
        }

        private static XName ResolveAttributeName(string rawName, List<XmlNsBinding> nsScope)
        {
            if (rawName == "xmlns") return XName.Get("xmlns", string.Empty);
            if (rawName.StartsWith("xmlns:"))
                return XNamespace.Xmlns + rawName.Substring(6);
            int colon = rawName.IndexOf(':');
            if (colon > 0)
            {
                string prefix = rawName.Substring(0, colon);
                string local = rawName.Substring(colon + 1);
                if (!TryLookupPrefixUri(nsScope, prefix, out string uri))
                    throw new FormatException("Undeclared XML namespace prefix: " + prefix);
                return XName.Get(local, uri);
            }
            return XName.Get(rawName, string.Empty);
        }

        private static XElement ReadElement(string s, ref int pos, List<XmlNsBinding> nsScope)
        {
            SkipWs(s, ref pos);
            if (pos >= s.Length || s[pos] != '<') throw new FormatException("Expected '<'.");
            pos++;
            string tagName = ReadName(s, ref pos);

            int savedScope = nsScope.Count;
            List<string> rawAttrNames = null;
            List<string> rawAttrVals = null;
            bool selfClosing = false;

            while (true)
            {
                SkipWs(s, ref pos);
                if (pos >= s.Length) throw new FormatException("Unterminated XML start tag.");
                if (s[pos] == '/' && pos + 1 < s.Length && s[pos + 1] == '>') { pos += 2; selfClosing = true; break; }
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

                if (rawAttrNames == null)
                {
                    rawAttrNames = new List<string>();
                    rawAttrVals = new List<string>();
                }
                rawAttrNames.Add(attrName);
                rawAttrVals.Add(attrVal);

                if (attrName == "xmlns")
                    nsScope.Add(new XmlNsBinding(string.Empty, attrVal));
                else if (attrName.StartsWith("xmlns:"))
                    nsScope.Add(new XmlNsBinding(attrName.Substring(6), attrVal));
            }

            XName resolvedTag = ResolveElementName(tagName, nsScope);
            var elem = new XElement(resolvedTag);

            if (rawAttrNames != null)
            {
                for (int i = 0; i < rawAttrNames.Count; i++)
                {
                    XName resolvedAttr = ResolveAttributeName(rawAttrNames[i], nsScope);
                    elem.SetAttributeValue(resolvedAttr, rawAttrVals[i]);
                }
            }

            if (selfClosing)
            {
                while (nsScope.Count > savedScope) nsScope.RemoveAt(nsScope.Count - 1);
                return elem;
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
                        while (nsScope.Count > savedScope) nsScope.RemoveAt(nsScope.Count - 1);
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
                    elem.Add(ReadElement(s, ref pos, nsScope));
                }
                else
                {
                    int textStart = pos;
                    while (pos < s.Length && s[pos] != '<') pos++;
                    string raw = s.Substring(textStart, pos - textStart);
                    if (!string.IsNullOrWhiteSpace(raw)) elem.Add(new XText(Unescape(raw)));
                }
            }
            while (nsScope.Count > savedScope) nsScope.RemoveAt(nsScope.Count - 1);
            throw new FormatException("Unterminated XML element: " + tagName);
        }
    }
}

namespace System.Xml
{
    public sealed class XmlWriterSettings
    {
        public bool Indent { get; set; }
        public string IndentChars { get; set; } = "  ";
        public string NewLineChars { get; set; } = "\n";
        public bool OmitXmlDeclaration { get; set; }
        public Encoding Encoding { get; set; } = Encoding.UTF8;
        public bool CloseOutput { get; set; }

        public XmlWriterSettings Clone()
        {
            return new XmlWriterSettings
            {
                Indent = Indent,
                IndentChars = IndentChars,
                NewLineChars = NewLineChars,
                OmitXmlDeclaration = OmitXmlDeclaration,
                Encoding = Encoding,
                CloseOutput = CloseOutput
            };
        }
    }

    /// <summary>
    /// 流式 XML 写入器（对齐 System.Xml.XmlWriter，支持 StringBuilder / TextWriter / Stream 输出，零反射、零 GC、全 ARC 托管）。
    /// </summary>
    public sealed class XmlWriter : IDisposable
    {
        private sealed class ElementFrame
        {
            public readonly string QualifiedName;
            public bool HasContent;
            public bool HasChildElements;
            public readonly int NsScopeMark;

            public ElementFrame(string qualifiedName, int nsScopeMark)
            {
                QualifiedName = qualifiedName;
                HasContent = false;
                HasChildElements = false;
                NsScopeMark = nsScopeMark;
            }
        }

        private TextWriter _writer;
        private readonly bool _ownsWriter;
        private readonly XmlWriterSettings _settings;
        private readonly List<ElementFrame> _stack = new List<ElementFrame>();
        private readonly List<System.Xml.Linq.XmlNsBinding> _nsScope = new List<System.Xml.Linq.XmlNsBinding>();
        private bool _inStartTag;
        private bool _hasOutput;
        private bool _docStarted;
        private bool _disposed;

        private XmlWriter(TextWriter writer, bool ownsWriter, XmlWriterSettings settings)
        {
            _writer = writer ?? throw new ArgumentNullException("output");
            _ownsWriter = ownsWriter;
            _settings = settings != null ? settings.Clone() : new XmlWriterSettings();
        }

        public XmlWriterSettings Settings => _settings;

        public static XmlWriter Create(StringBuilder output) => Create(output, null);

        public static XmlWriter Create(StringBuilder output, XmlWriterSettings settings)
        {
            if (output == null) throw new ArgumentNullException("output");
            return new XmlWriter(new StringWriter(output), true, settings);
        }

        public static XmlWriter Create(TextWriter output) => Create(output, null);

        public static XmlWriter Create(TextWriter output, XmlWriterSettings settings)
        {
            if (output == null) throw new ArgumentNullException("output");
            bool closeOutput = settings != null && settings.CloseOutput;
            return new XmlWriter(output, closeOutput, settings);
        }

        public static XmlWriter Create(Stream output) => Create(output, null);

        public static XmlWriter Create(Stream output, XmlWriterSettings settings)
        {
            if (output == null) throw new ArgumentNullException("output");
            Encoding enc = (settings != null && settings.Encoding != null) ? settings.Encoding : Encoding.UTF8;
            bool leaveOpen = !(settings != null && settings.CloseOutput);
            return new XmlWriter(new StreamWriter(output, enc, 1024, leaveOpen), true, settings);
        }

        private void CheckDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("XmlWriter");
        }

        private void CloseStartTagIfNeeded(bool isChildElement)
        {
            if (_inStartTag)
            {
                _writer.Write('>');
                _inStartTag = false;
            }
            if (_stack.Count > 0)
            {
                ElementFrame frame = _stack[_stack.Count - 1];
                frame.HasContent = true;
                if (isChildElement) frame.HasChildElements = true;
            }
        }

        private void WriteIndent(int depth)
        {
            if (!_settings.Indent) return;
            if (_hasOutput) _writer.Write(_settings.NewLineChars ?? "\n");
            string indentChars = _settings.IndentChars ?? "  ";
            for (int i = 0; i < depth; i++)
                _writer.Write(indentChars);
        }

        public void WriteStartDocument()
        {
            CheckDisposed();
            if (_docStarted || _hasOutput) throw new InvalidOperationException("WriteStartDocument must be called at the start of the document.");
            _docStarted = true;
            if (_settings.OmitXmlDeclaration) return;
            string encName = (_settings.Encoding != null && !string.IsNullOrEmpty(_settings.Encoding.WebName))
                ? _settings.Encoding.WebName
                : "utf-8";
            _writer.Write("<?xml version=\"1.0\" encoding=\"");
            _writer.Write(encName);
            _writer.Write("\"?>");
            _hasOutput = true;
        }

        public void WriteStartDocument(bool standalone)
        {
            CheckDisposed();
            if (_docStarted || _hasOutput) throw new InvalidOperationException("WriteStartDocument must be called at the start of the document.");
            _docStarted = true;
            if (_settings.OmitXmlDeclaration) return;
            string encName = (_settings.Encoding != null && !string.IsNullOrEmpty(_settings.Encoding.WebName))
                ? _settings.Encoding.WebName
                : "utf-8";
            _writer.Write("<?xml version=\"1.0\" encoding=\"");
            _writer.Write(encName);
            _writer.Write("\" standalone=\"");
            _writer.Write(standalone ? "yes" : "no");
            _writer.Write("\"?>");
            _hasOutput = true;
        }

        public void WriteEndDocument()
        {
            CheckDisposed();
            while (_stack.Count > 0)
                WriteEndElement();
            _docStarted = false;
        }

        public void WriteStartElement(string localName)
            => WriteStartElement(null, localName, null);

        public void WriteStartElement(string localName, string ns)
            => WriteStartElement(null, localName, ns);

        public void WriteStartElement(string prefix, string localName, string ns)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(localName)) throw new ArgumentException("localName cannot be null or empty.");

            CloseStartTagIfNeeded(isChildElement: true);
            WriteIndent(_stack.Count);

            int scopeMark = _nsScope.Count;
            string qualifiedName;
            string pendingNsAttrName = null;
            string pendingNsAttrVal = null;

            if (!string.IsNullOrEmpty(ns))
            {
                if (!string.IsNullOrEmpty(prefix))
                {
                    qualifiedName = prefix + ":" + localName;
                    if (System.Xml.Linq.XmlCodec.LookupPrefixUri(_nsScope, prefix) != ns)
                    {
                        pendingNsAttrName = "xmlns:" + prefix;
                        pendingNsAttrVal = ns;
                        _nsScope.Add(new System.Xml.Linq.XmlNsBinding(prefix, ns));
                    }
                }
                else
                {
                    string activeDefault = System.Xml.Linq.XmlCodec.LookupPrefixUri(_nsScope, string.Empty);
                    if (activeDefault == ns)
                    {
                        qualifiedName = localName;
                    }
                    else
                    {
                        string existingPrefix = System.Xml.Linq.XmlCodec.LookupUriPrefix(_nsScope, ns);
                        if (existingPrefix != null)
                        {
                            qualifiedName = existingPrefix + ":" + localName;
                        }
                        else
                        {
                            qualifiedName = localName;
                            pendingNsAttrName = "xmlns";
                            pendingNsAttrVal = ns;
                            _nsScope.Add(new System.Xml.Linq.XmlNsBinding(string.Empty, ns));
                        }
                    }
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(prefix))
                {
                    qualifiedName = prefix + ":" + localName;
                }
                else
                {
                    qualifiedName = localName;
                    string activeDefault = System.Xml.Linq.XmlCodec.LookupPrefixUri(_nsScope, string.Empty);
                    if (activeDefault.Length > 0)
                    {
                        pendingNsAttrName = "xmlns";
                        pendingNsAttrVal = string.Empty;
                        _nsScope.Add(new System.Xml.Linq.XmlNsBinding(string.Empty, string.Empty));
                    }
                }
            }

            _writer.Write('<');
            _writer.Write(qualifiedName);
            if (pendingNsAttrName != null)
            {
                _writer.Write(' ');
                _writer.Write(pendingNsAttrName);
                _writer.Write("=\"");
                _writer.Write(System.Xml.Linq.XmlCodec.EscapeAttr(pendingNsAttrVal));
                _writer.Write('"');
            }

            _stack.Add(new ElementFrame(qualifiedName, scopeMark));
            _inStartTag = true;
            _hasOutput = true;
        }

        public void WriteEndElement()
        {
            CheckDisposed();
            if (_stack.Count == 0) throw new InvalidOperationException("No open XML element to close.");

            int top = _stack.Count - 1;
            ElementFrame frame = _stack[top];
            _stack.RemoveAt(top);

            if (_inStartTag)
            {
                _writer.Write(" />");
                _inStartTag = false;
            }
            else
            {
                if (_settings.Indent && frame.HasChildElements)
                    WriteIndent(_stack.Count);
                _writer.Write("</");
                _writer.Write(frame.QualifiedName);
                _writer.Write('>');
            }

            while (_nsScope.Count > frame.NsScopeMark)
                _nsScope.RemoveAt(_nsScope.Count - 1);
        }

        public void WriteFullEndElement()
        {
            CheckDisposed();
            if (_stack.Count == 0) throw new InvalidOperationException("No open XML element to close.");

            if (_inStartTag)
            {
                _writer.Write('>');
                _inStartTag = false;
            }

            int top = _stack.Count - 1;
            ElementFrame frame = _stack[top];
            _stack.RemoveAt(top);

            if (_settings.Indent && frame.HasChildElements)
                WriteIndent(_stack.Count);
            _writer.Write("</");
            _writer.Write(frame.QualifiedName);
            _writer.Write('>');

            while (_nsScope.Count > frame.NsScopeMark)
                _nsScope.RemoveAt(_nsScope.Count - 1);
        }

        public void WriteAttributeString(string localName, string value)
            => WriteAttributeString(null, localName, null, value);

        public void WriteAttributeString(string localName, string ns, string value)
            => WriteAttributeString(null, localName, ns, value);

        public void WriteAttributeString(string prefix, string localName, string ns, string value)
        {
            CheckDisposed();
            if (!_inStartTag) throw new InvalidOperationException("WriteAttributeString can only be called while writing a start element tag.");
            if (string.IsNullOrEmpty(localName)) throw new ArgumentException("localName cannot be null or empty.");

            string val = value ?? string.Empty;
            string attrQName;

            if (localName == "xmlns" && string.IsNullOrEmpty(prefix))
            {
                attrQName = "xmlns";
                _nsScope.Add(new System.Xml.Linq.XmlNsBinding(string.Empty, val));
            }
            else if (prefix == "xmlns")
            {
                attrQName = "xmlns:" + localName;
                _nsScope.Add(new System.Xml.Linq.XmlNsBinding(localName, val));
            }
            else if (!string.IsNullOrEmpty(ns))
            {
                string p = prefix;
                if (string.IsNullOrEmpty(p))
                {
                    p = System.Xml.Linq.XmlCodec.LookupUriPrefix(_nsScope, ns);
                    if (p == null)
                    {
                        p = System.Xml.Linq.XmlCodec.AllocatePrefix(_nsScope);
                        _nsScope.Add(new System.Xml.Linq.XmlNsBinding(p, ns));
                        _writer.Write(" xmlns:");
                        _writer.Write(p);
                        _writer.Write("=\"");
                        _writer.Write(System.Xml.Linq.XmlCodec.EscapeAttr(ns));
                        _writer.Write('"');
                    }
                }
                else if (System.Xml.Linq.XmlCodec.LookupPrefixUri(_nsScope, p) != ns)
                {
                    _nsScope.Add(new System.Xml.Linq.XmlNsBinding(p, ns));
                    _writer.Write(" xmlns:");
                    _writer.Write(p);
                    _writer.Write("=\"");
                    _writer.Write(System.Xml.Linq.XmlCodec.EscapeAttr(ns));
                    _writer.Write('"');
                }
                attrQName = p + ":" + localName;
            }
            else
            {
                attrQName = string.IsNullOrEmpty(prefix) ? localName : (prefix + ":" + localName);
            }

            _writer.Write(' ');
            _writer.Write(attrQName);
            _writer.Write("=\"");
            _writer.Write(System.Xml.Linq.XmlCodec.EscapeAttr(val));
            _writer.Write('"');
        }

        public void WriteString(string text)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(text)) return;
            CloseStartTagIfNeeded(isChildElement: false);
            _writer.Write(System.Xml.Linq.XmlCodec.EscapeText(text));
            _hasOutput = true;
        }

        public void WriteRaw(string data)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(data)) return;
            CloseStartTagIfNeeded(isChildElement: false);
            _writer.Write(data);
            _hasOutput = true;
        }

        public void WriteElementString(string localName, string value)
        {
            WriteStartElement(localName);
            if (!string.IsNullOrEmpty(value)) WriteString(value);
            WriteEndElement();
        }

        public void WriteElementString(string localName, string ns, string value)
        {
            WriteStartElement(localName, ns);
            if (!string.IsNullOrEmpty(value)) WriteString(value);
            WriteEndElement();
        }

        public void WriteElementString(string prefix, string localName, string ns, string value)
        {
            WriteStartElement(prefix, localName, ns);
            if (!string.IsNullOrEmpty(value)) WriteString(value);
            WriteEndElement();
        }

        public void WriteComment(string text)
        {
            CheckDisposed();
            string t = text ?? string.Empty;
            if (t.IndexOf("--") >= 0 || (t.Length > 0 && t[t.Length - 1] == '-'))
                throw new ArgumentException("XML comment cannot contain '--' or end with '-'.");
            CloseStartTagIfNeeded(isChildElement: true);
            WriteIndent(_stack.Count);
            _writer.Write("<!--");
            _writer.Write(t);
            _writer.Write("-->");
            _hasOutput = true;
        }

        public void WriteCData(string text)
        {
            CheckDisposed();
            string t = text ?? string.Empty;
            if (t.IndexOf("]]>") >= 0)
                throw new ArgumentException("CDATA section cannot contain ']]>'.");
            CloseStartTagIfNeeded(isChildElement: false);
            _writer.Write("<![CDATA[");
            _writer.Write(t);
            _writer.Write("]]>");
            _hasOutput = true;
        }

        public void Flush()
        {
            CheckDisposed();
            _writer.Flush();
        }

        public void Close() => Dispose();

        public void Dispose()
        {
            if (!_disposed)
            {
                try
                {
                    while (_stack.Count > 0)
                        WriteEndElement();
                    _writer.Flush();
                }
                finally
                {
                    _disposed = true;
                    if (_ownsWriter && _writer != null)
                        _writer.Dispose();
                    _writer = null;
                }
            }
        }
    }
}
