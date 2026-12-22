using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace System.Xml.Linq
{
    [Flags]
    public enum LoadOptions
    {
        None = 0,
        PreserveWhitespace = 1,
        SetBaseUri = 2,
        SetLineInfo = 4
    }

    [Flags]
    public enum SaveOptions
    {
        None = 0,
        DisableFormatting = 1,
        OmitDuplicateNamespaces = 2
    }

    [Flags]
    public enum ReaderOptions
    {
        None = 0,
        OmitDuplicateNamespaces = 1
    }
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

        public override bool Equals(object obj)
            => obj is XNamespace ns && Equals(ns);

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

        public override bool Equals(object obj)
            => obj is XName n && Equals(n);

        public static bool operator ==(XName left, XName right)
            => ((object)left == (object)right) || ((object)left != null && left.Equals(right));

        public static bool operator !=(XName left, XName right) => !(left == right);
        public override int GetHashCode() => LocalName.GetHashCode() ^ NamespaceName.GetHashCode();
        public override string ToString() => string.IsNullOrEmpty(NamespaceName) ? LocalName : ("{" + NamespaceName + "}" + LocalName);
    }

    public sealed class XAttribute : XObject
    {
        private static readonly XAttribute[] s_emptySequence = new XAttribute[0];
        public static IEnumerable<XAttribute> EmptySequence => s_emptySequence;

        private string _value;

        public XName Name { get; }
        public string Value
        {
            get => _value;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                NotifyChanging(this, XObjectChangeEventArgs.Value);
                _value = value;
                NotifyChanged(this, XObjectChangeEventArgs.Value);
            }
        }
        public override XmlNodeType NodeType => XmlNodeType.Attribute;

        public XAttribute NextAttribute
        {
            get
            {
                XElement p = Parent;
                if (p == null) return null;
                var attrs = p.RawAttributes;
                int idx = attrs.IndexOf(this);
                return (idx >= 0 && idx + 1 < attrs.Count) ? attrs[idx + 1] : null;
            }
        }

        public XAttribute PreviousAttribute
        {
            get
            {
                XElement p = Parent;
                if (p == null) return null;
                var attrs = p.RawAttributes;
                int idx = attrs.IndexOf(this);
                return idx > 0 ? attrs[idx - 1] : null;
            }
        }

        public bool IsNamespaceDeclaration
            => (Name.Namespace == XNamespace.None && Name.LocalName == "xmlns") || Name.Namespace == XNamespace.Xmlns;

        public XAttribute(XName name, string value)
        {
            Name = name ?? throw new ArgumentNullException("name");
            _value = value ?? string.Empty;
        }

        public XAttribute(XName name, object value)
        {
            Name = name ?? throw new ArgumentNullException("name");
            if (value == null) throw new ArgumentNullException("value");
            _value = XmlCodec.GetStringValue(value);
        }

        public XAttribute(XAttribute other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Name = other.Name;
            _value = other._value;
        }

        public void SetValue(object value)
        {
            if (value == null) throw new ArgumentNullException("value");
            Value = XmlCodec.GetStringValue(value);
        }

        public void Remove()
        {
            XElement p = Parent;
            if (p == null) throw new InvalidOperationException("The parent is missing.");
            p.RemoveAttribute(this);
        }

        public override string ToString()
        {
            string attrName = Name.Namespace == XNamespace.Xmlns ? ("xmlns:" + Name.LocalName) : Name.LocalName;
            return attrName + "=\"" + XmlCodec.EscapeAttr(Value) + "\"";
        }

        public static explicit operator string(XAttribute attribute) => attribute?.Value;
        public static explicit operator bool(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : XmlCodec.ParseBool(attribute.Value);
        public static explicit operator bool?(XAttribute attribute) => attribute == null ? (bool?)null : XmlCodec.ParseBool(attribute.Value);
        public static explicit operator int(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : int.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator int?(XAttribute attribute) => attribute == null ? (int?)null : int.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator uint(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : uint.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator uint?(XAttribute attribute) => attribute == null ? (uint?)null : uint.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator long(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : long.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator long?(XAttribute attribute) => attribute == null ? (long?)null : long.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator ulong(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : ulong.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator ulong?(XAttribute attribute) => attribute == null ? (ulong?)null : ulong.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator float(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : float.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator float?(XAttribute attribute) => attribute == null ? (float?)null : float.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator double(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : double.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator double?(XAttribute attribute) => attribute == null ? (double?)null : double.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator decimal(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : decimal.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator decimal?(XAttribute attribute) => attribute == null ? (decimal?)null : decimal.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTime(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : DateTime.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTime?(XAttribute attribute) => attribute == null ? (DateTime?)null : DateTime.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTimeOffset(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : XmlCodec.ParseDateTimeOffset(attribute.Value);
        public static explicit operator DateTimeOffset?(XAttribute attribute) => attribute == null ? (DateTimeOffset?)null : XmlCodec.ParseDateTimeOffset(attribute.Value);
        public static explicit operator TimeSpan(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : TimeSpan.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator TimeSpan?(XAttribute attribute) => attribute == null ? (TimeSpan?)null : TimeSpan.Parse(attribute.Value, CultureInfo.InvariantCulture);
        public static explicit operator Guid(XAttribute attribute) => attribute == null ? throw new ArgumentNullException("attribute") : Guid.Parse(attribute.Value);
        public static explicit operator Guid?(XAttribute attribute) => attribute == null ? (Guid?)null : Guid.Parse(attribute.Value);
    }

    public sealed class XDeclaration
    {
        public string Version { get; set; }
        public string Encoding { get; set; }
        public string Standalone { get; set; }

        public XDeclaration(string version, string encoding, string standalone)
        {
            Version = version;
            Encoding = encoding;
            Standalone = standalone;
        }

        public XDeclaration(XDeclaration other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Version = other.Version;
            Encoding = other.Encoding;
            Standalone = other.Standalone;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.Append("<?xml");
            if (Version != null)
            {
                sb.Append(" version=\"");
                sb.Append(Version);
                sb.Append('"');
            }
            if (Encoding != null)
            {
                sb.Append(" encoding=\"");
                sb.Append(Encoding);
                sb.Append('"');
            }
            if (Standalone != null)
            {
                sb.Append(" standalone=\"");
                sb.Append(Standalone);
                sb.Append('"');
            }
            sb.Append("?>");
            return sb.ToString();
        }
    }

    public sealed class XNodeEqualityComparer : IEqualityComparer<XNode>
    {
        public XNodeEqualityComparer() { }

        public bool Equals(XNode x, XNode y) => XNode.DeepEquals(x, y);

        public int GetHashCode(XNode obj)
        {
            if (obj == null) return 0;
            return XmlCodec.ComputeNodeHashCode(obj);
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

    public abstract class XNode : XObject
    {
        private static XNodeEqualityComparer s_equalityComparer;
        private static XNodeDocumentOrderComparer s_documentOrderComparer;
        public static XNodeEqualityComparer EqualityComparer => s_equalityComparer ?? (s_equalityComparer = new XNodeEqualityComparer());
        public static XNodeDocumentOrderComparer DocumentOrderComparer => s_documentOrderComparer ?? (s_documentOrderComparer = new XNodeDocumentOrderComparer());

        public XNode NextNode
        {
            get
            {
                XContainer p = GetParent();
                if (p == null) return null;
                var nodes = p.RawNodes;
                int idx = nodes.IndexOf(this);
                return (idx >= 0 && idx + 1 < nodes.Count) ? nodes[idx + 1] : null;
            }
        }

        public XNode PreviousNode
        {
            get
            {
                XContainer p = GetParent();
                if (p == null) return null;
                var nodes = p.RawNodes;
                int idx = nodes.IndexOf(this);
                return idx > 0 ? nodes[idx - 1] : null;
            }
        }

        public IEnumerable<XElement> Ancestors()
        {
            var res = new List<XElement>();
            XElement p = Parent;
            while (p != null)
            {
                res.Add(p);
                p = p.Parent;
            }
            return res;
        }

        public IEnumerable<XElement> Ancestors(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            XElement p = Parent;
            while (p != null)
            {
                if (p.Name == name) res.Add(p);
                p = p.Parent;
            }
            return res;
        }

        public IEnumerable<XNode> NodesAfterSelf()
        {
            var res = new List<XNode>();
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx >= 0)
            {
                for (int i = idx + 1; i < nodes.Count; i++)
                    res.Add(nodes[i]);
            }
            return res;
        }

        public IEnumerable<XNode> NodesBeforeSelf()
        {
            var res = new List<XNode>();
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx > 0)
            {
                for (int i = 0; i < idx; i++)
                    res.Add(nodes[i]);
            }
            return res;
        }

        public IEnumerable<XElement> ElementsAfterSelf()
        {
            var res = new List<XElement>();
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx >= 0)
            {
                for (int i = idx + 1; i < nodes.Count; i++)
                {
                    if (nodes[i] is XElement el) res.Add(el);
                }
            }
            return res;
        }

        public IEnumerable<XElement> ElementsAfterSelf(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx >= 0)
            {
                for (int i = idx + 1; i < nodes.Count; i++)
                {
                    if (nodes[i] is XElement el && el.Name == name) res.Add(el);
                }
            }
            return res;
        }

        public IEnumerable<XElement> ElementsBeforeSelf()
        {
            var res = new List<XElement>();
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx > 0)
            {
                for (int i = 0; i < idx; i++)
                {
                    if (nodes[i] is XElement el) res.Add(el);
                }
            }
            return res;
        }

        public IEnumerable<XElement> ElementsBeforeSelf(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            XContainer p = GetParent();
            if (p == null) return res;
            var nodes = p.RawNodes;
            int idx = nodes.IndexOf(this);
            if (idx > 0)
            {
                for (int i = 0; i < idx; i++)
                {
                    if (nodes[i] is XElement el && el.Name == name) res.Add(el);
                }
            }
            return res;
        }

        public void Remove()
        {
            XContainer p = GetParent();
            if (p == null) throw new InvalidOperationException("The parent is missing.");
            p.RemoveNode(this);
        }

        public void AddAfterSelf(object content)
        {
            XContainer p = GetParent();
            if (p == null) throw new InvalidOperationException("The parent is missing.");
            var nodes = new List<XNode>();
            p.CollectContentNodes(content, nodes, null);
            int idx = p.RawNodes.IndexOf(this);
            if (idx < 0) throw new InvalidOperationException("The parent is missing.");
            for (int i = 0; i < nodes.Count; i++)
                p.InsertNodeAt(idx + 1 + i, nodes[i]);
        }

        public void AddAfterSelf(params object[] content) => AddAfterSelf((object)content);

        public void AddBeforeSelf(object content)
        {
            XContainer p = GetParent();
            if (p == null) throw new InvalidOperationException("The parent is missing.");
            var nodes = new List<XNode>();
            p.CollectContentNodes(content, nodes, null);
            int idx = p.RawNodes.IndexOf(this);
            if (idx < 0) throw new InvalidOperationException("The parent is missing.");
            for (int i = 0; i < nodes.Count; i++)
                p.InsertNodeAt(idx + i, nodes[i]);
        }

        public void AddBeforeSelf(params object[] content) => AddBeforeSelf((object)content);

        public void ReplaceWith(object content)
        {
            XContainer p = GetParent();
            if (p == null) throw new InvalidOperationException("The parent is missing.");
            var nodes = new List<XNode>();
            p.CollectContentNodes(content, nodes, null);
            int idx = p.RawNodes.IndexOf(this);
            if (idx < 0) throw new InvalidOperationException("The parent is missing.");
            p.RemoveNode(this);
            for (int i = 0; i < nodes.Count; i++)
                p.InsertNodeAt(idx + i, nodes[i]);
        }

        public void ReplaceWith(params object[] content) => ReplaceWith((object)content);

        public static int CompareDocumentOrder(XNode n1, XNode n2)
        {
            if (ReferenceEquals(n1, n2)) return 0;
            if (n1 == null) return -1;
            if (n2 == null) return 1;

            var path1 = new List<XNode>();
            XNode c1 = n1;
            while (c1 != null)
            {
                path1.Add(c1);
                c1 = c1.GetParent();
            }

            var path2 = new List<XNode>();
            XNode c2 = n2;
            while (c2 != null)
            {
                path2.Add(c2);
                c2 = c2.GetParent();
            }

            int i1 = path1.Count - 1;
            int i2 = path2.Count - 1;
            if (!ReferenceEquals(path1[i1], path2[i2]))
                throw new InvalidOperationException("A common ancestor is missing.");

            while (i1 > 0 && i2 > 0 && ReferenceEquals(path1[i1 - 1], path2[i2 - 1]))
            {
                i1--;
                i2--;
            }

            if (i1 == 0 && i2 == 0) return 0;
            if (i1 == 0) return -1;
            if (i2 == 0) return 1;

            XContainer common = (XContainer)path1[i1];
            int idx1 = common.RawNodes.IndexOf(path1[i1 - 1]);
            int idx2 = common.RawNodes.IndexOf(path2[i2 - 1]);
            return idx1.CompareTo(idx2);
        }

        public bool IsBefore(XNode node) => CompareDocumentOrder(this, node) < 0;
        public bool IsAfter(XNode node) => CompareDocumentOrder(this, node) > 0;

        internal abstract void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope);
        internal abstract XNode CloneNode();

        public abstract void WriteTo(XmlWriter writer);

        public virtual Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        public string ToString(SaveOptions options)
        {
            var sb = new StringBuilder();
            bool indented = (options & SaveOptions.DisableFormatting) == 0;
            WriteTo(sb, 0, indented, new List<XmlNsBinding>());
            return sb.ToString();
        }

        public override string ToString()
        {
            return ToString(SaveOptions.None);
        }

        public XmlReader CreateReader() => CreateReader(ReaderOptions.None);

        public XmlReader CreateReader(ReaderOptions readerOptions)
        {
            return XmlReader.Create(new StringReader(ToString(SaveOptions.DisableFormatting)));
        }

        public static XNode ReadFrom(XmlReader reader)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            return XmlCodec.ReadNode(reader);
        }

        public static Task<XNode> ReadFromAsync(XmlReader reader, CancellationToken cancellationToken)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XNode>(cancellationToken);
            return Task.FromResult(ReadFrom(reader));
        }

        public static bool DeepEquals(XNode n1, XNode n2)
        {
            if (ReferenceEquals(n1, n2)) return true;
            if (n1 == null || n2 == null) return false;
            return XmlCodec.NodesDeepEqual(n1, n2);
        }
    }

    public class XText : XNode
    {
        public string Value { get; set; }
        public override XmlNodeType NodeType => XmlNodeType.Text;

        public XText(string value) { Value = value ?? string.Empty; }

        public XText(XText other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Value = other.Value;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WriteString(Value);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XText(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
            => sb.Append(XmlCodec.EscapeText(Value));
    }

    public class XCData : XText
    {
        public override XmlNodeType NodeType => XmlNodeType.CDATA;

        public XCData(string value) : base(value) { }

        public XCData(XCData other) : base(other) { }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WriteCData(Value);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XCData(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            sb.Append("<![CDATA[");
            sb.Append(Value);
            sb.Append("]]>");
        }
    }

    public sealed class XComment : XNode
    {
        public string Value { get; set; }
        public override XmlNodeType NodeType => XmlNodeType.Comment;

        public XComment(string value) { Value = value ?? string.Empty; }

        public XComment(XComment other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Value = other.Value;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WriteComment(Value);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XComment(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            sb.Append("<!--");
            sb.Append(Value);
            sb.Append("-->");
        }
    }

    public sealed class XProcessingInstruction : XNode
    {
        public string Target { get; set; }
        public string Data { get; set; }
        public override XmlNodeType NodeType => XmlNodeType.ProcessingInstruction;

        public XProcessingInstruction(string target, string data)
        {
            if (target == null) throw new ArgumentNullException("target");
            if (data == null) throw new ArgumentNullException("data");
            Target = target;
            Data = data;
        }

        public XProcessingInstruction(XProcessingInstruction other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Target = other.Target;
            Data = other.Data;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WriteProcessingInstruction(Target, Data);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XProcessingInstruction(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            sb.Append("<?");
            sb.Append(Target);
            if (!string.IsNullOrEmpty(Data))
            {
                sb.Append(' ');
                sb.Append(Data);
            }
            sb.Append("?>");
        }
    }

    public sealed class XDocumentType : XNode
    {
        public string Name { get; set; }
        public string PublicId { get; set; }
        public string SystemId { get; set; }
        public string InternalSubset { get; set; }
        public override XmlNodeType NodeType => XmlNodeType.DocumentType;

        public XDocumentType(string name, string publicId, string systemId, string internalSubset)
        {
            Name = name ?? throw new ArgumentNullException("name");
            PublicId = publicId;
            SystemId = systemId;
            InternalSubset = internalSubset;
        }

        public XDocumentType(XDocumentType other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Name = other.Name;
            PublicId = other.PublicId;
            SystemId = other.SystemId;
            InternalSubset = other.InternalSubset;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            writer.WriteDocType(Name, PublicId, SystemId, InternalSubset);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XDocumentType(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            sb.Append("<!DOCTYPE ");
            sb.Append(Name);
            if (PublicId != null)
            {
                sb.Append(" PUBLIC \"");
                sb.Append(PublicId);
                sb.Append('"');
                if (SystemId != null)
                {
                    sb.Append(" \"");
                    sb.Append(SystemId);
                    sb.Append('"');
                }
            }
            else if (SystemId != null)
            {
                sb.Append(" SYSTEM \"");
                sb.Append(SystemId);
                sb.Append('"');
            }
            if (!string.IsNullOrEmpty(InternalSubset))
            {
                sb.Append(" [");
                sb.Append(InternalSubset);
                sb.Append(']');
            }
            sb.Append('>');
        }
    }

    /// <summary>
    /// 标准 XML 元素 DOM 节点（对齐 System.Xml.Linq.XElement，零反射、零 GC、无父指针 ARC 循环引用）。
    /// </summary>
    public sealed class XElement : XContainer
    {
        private static readonly XElement[] s_emptySequence = new XElement[0];
        public static IEnumerable<XElement> EmptySequence => s_emptySequence;

        private readonly List<XAttribute> _attributes = new List<XAttribute>();

        internal List<XAttribute> RawAttributes => _attributes;

        public XName Name { get; set; }
        public override XmlNodeType NodeType => XmlNodeType.Element;

        public XAttribute FirstAttribute => _attributes.Count > 0 ? _attributes[0] : null;
        public XAttribute LastAttribute => _attributes.Count > 0 ? _attributes[_attributes.Count - 1] : null;

        public XElement(XName name) { Name = name ?? throw new ArgumentNullException("name"); }

        public XElement(XName name, string value) : this(name)
        {
            if (value != null) AppendNode(new XText(value));
        }

        public XElement(XName name, XNode child) : this(name)
        {
            if (child != null) AppendNode(child);
        }

        public XElement(XName name, object content) : this(name)
        {
            AddContentObject(content);
        }

        public XElement(XName name, params object[] content) : this(name)
        {
            if (content != null)
            {
                for (int i = 0; i < content.Length; i++)
                    AddContentObject(content[i]);
            }
        }

        public XElement(XStreamingElement other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Name = other.Name;
            other.MaterializeInto(this);
        }

        public XElement(XElement other)
        {
            if (other == null) throw new ArgumentNullException("other");
            Name = other.Name;
            for (int i = 0; i < other._attributes.Count; i++)
            {
                var a = new XAttribute(other._attributes[i]);
                a.SetParent(this);
                _attributes.Add(a);
            }
            for (int i = 0; i < other._nodes.Count; i++)
            {
                var n = other._nodes[i].CloneNode();
                n.SetParent(this);
                _nodes.Add(n);
            }
        }

        internal override void AddAttribute(XAttribute attr)
        {
            if (attr == null) return;
            if (attr.GetParent() != null) attr = new XAttribute(attr);
            for (int i = 0; i < _attributes.Count; i++)
            {
                if (_attributes[i].Name == attr.Name)
                    throw new InvalidOperationException("Duplicate attribute.");
            }
            NotifyChanging(attr, XObjectChangeEventArgs.Add);
            attr.SetParent(this);
            _attributes.Add(attr);
            NotifyChanged(attr, XObjectChangeEventArgs.Add);
        }

        internal void RemoveAttribute(XAttribute attr)
        {
            int idx = _attributes.IndexOf(attr);
            if (idx < 0) return;
            NotifyChanging(attr, XObjectChangeEventArgs.Remove);
            _attributes.RemoveAt(idx);
            attr.SetParent(null);
            NotifyChanged(attr, XObjectChangeEventArgs.Remove);
        }

        private void AddAttributeObject(object content)
        {
            if (content == null) return;
            if (content is XAttribute attr)
            {
                SetAttributeValue(attr.Name, attr.Value);
            }
            else if (content is IEnumerable seq && !(content is string))
            {
                foreach (object item in seq)
                    AddAttributeObject(item);
            }
            else
            {
                throw new ArgumentException("Non-attribute content cannot be added as an attribute.");
            }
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
                if (value == null) throw new ArgumentNullException(nameof(value));
                RemoveNodes();
                if (!string.IsNullOrEmpty(value)) AppendNode(new XText(value));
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

        public void SetAttributeValue(XName name, string value)
        {
            if (name == null) throw new ArgumentNullException("name");
            for (int i = 0; i < _attributes.Count; i++)
            {
                if (_attributes[i].Name == name)
                {
                    if (value == null) RemoveAttribute(_attributes[i]);
                    else _attributes[i].Value = value;
                    return;
                }
            }
            if (value != null)
            {
                var attr = new XAttribute(name, value);
                NotifyChanging(attr, XObjectChangeEventArgs.Add);
                attr.SetParent(this);
                _attributes.Add(attr);
                NotifyChanged(attr, XObjectChangeEventArgs.Add);
            }
        }

        public void SetAttributeValue(XName name, object value)
        {
            if (name == null) throw new ArgumentNullException("name");
            SetAttributeValue(name, value == null ? null : XmlCodec.GetStringValue(value));
        }

        public void SetElementValue(XName name, object value)
        {
            if (name == null) throw new ArgumentNullException("name");
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XElement el && el.Name == name)
                {
                    if (value == null) RemoveNode(el);
                    else el.SetValue(value);
                    return;
                }
            }
            if (value != null) AppendNode(new XElement(name, XmlCodec.GetStringValue(value)));
        }

        public void SetValue(object value)
        {
            if (value == null) throw new ArgumentNullException("value");
            if (value is XNode || value is XAttribute)
                throw new ArgumentException("SetValue cannot accept an XNode or XAttribute.");
            RemoveNodes();
            string s = XmlCodec.GetStringValue(value);
            if (!string.IsNullOrEmpty(s)) AppendNode(new XText(s));
        }

        public void RemoveAttributes()
        {
            while (_attributes.Count > 0)
                RemoveAttribute(_attributes[_attributes.Count - 1]);
        }

        public void RemoveAll()
        {
            RemoveAttributes();
            RemoveNodes();
        }

        public void ReplaceAttributes(object content)
        {
            RemoveAttributes();
            AddAttributeObject(content);
        }

        public void ReplaceAttributes(params object[] content)
        {
            RemoveAttributes();
            if (content != null)
            {
                for (int i = 0; i < content.Length; i++)
                    AddAttributeObject(content[i]);
            }
        }

        public void ReplaceAll(object content)
        {
            var nodes = new List<XNode>();
            var attrs = new List<XAttribute>();
            CollectContentNodes(content, nodes, attrs);
            RemoveAll();
            for (int i = 0; i < attrs.Count; i++)
                AddAttribute(attrs[i]);
            for (int i = 0; i < nodes.Count; i++)
                AppendNode(nodes[i]);
        }

        public void ReplaceAll(params object[] content)
        {
            ReplaceAll((object)content);
        }

        public XAttribute Attribute(XName name)
        {
            for (int i = 0; i < _attributes.Count; i++)
                if (_attributes[i].Name == name) return _attributes[i];
            return null;
        }

        public IEnumerable<XAttribute> Attributes()
        {
            var res = new List<XAttribute>(_attributes.Count);
            for (int i = 0; i < _attributes.Count; i++) res.Add(_attributes[i]);
            return res;
        }

        public IEnumerable<XAttribute> Attributes(XName name)
        {
            var res = new List<XAttribute>();
            if (name == null) return res;
            for (int i = 0; i < _attributes.Count; i++)
                if (_attributes[i].Name == name) res.Add(_attributes[i]);
            return res;
        }

        public IEnumerable<XElement> AncestorsAndSelf()
        {
            var res = new List<XElement>();
            XElement p = this;
            while (p != null)
            {
                res.Add(p);
                p = p.Parent;
            }
            return res;
        }

        public IEnumerable<XElement> AncestorsAndSelf(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            XElement p = this;
            while (p != null)
            {
                if (p.Name == name) res.Add(p);
                p = p.Parent;
            }
            return res;
        }

        public IEnumerable<XElement> DescendantsAndSelf()
        {
            var res = new List<XElement>();
            res.Add(this);
            CollectDescendants(null, res);
            return res;
        }

        public IEnumerable<XElement> DescendantsAndSelf(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            if (Name == name) res.Add(this);
            CollectDescendants(name, res);
            return res;
        }

        public IEnumerable<XNode> DescendantNodesAndSelf()
        {
            var res = new List<XNode>();
            res.Add(this);
            CollectDescendantNodes(res);
            return res;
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

        public static XElement Parse(string text) => XmlCodec.ParseElement(text, false);
        public static XElement Parse(string text, LoadOptions options) => XmlCodec.ParseElement(text, (options & LoadOptions.PreserveWhitespace) != 0);

        public static XElement Load(string uri) => Parse(File.ReadAllText(uri));
        public static XElement Load(string uri, LoadOptions options)
        {
            var el = Parse(File.ReadAllText(uri), options);
            if ((options & LoadOptions.SetBaseUri) != 0) el.SetBaseUri(uri);
            return el;
        }

        public static XElement Load(Stream stream) => Load(stream, LoadOptions.None);
        public static XElement Load(Stream stream, LoadOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using (var sr = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
                return Parse(sr.ReadToEnd(), options);
        }

        public static XElement Load(TextReader textReader) => Load(textReader, LoadOptions.None);
        public static XElement Load(TextReader textReader, LoadOptions options)
        {
            if (textReader == null) throw new ArgumentNullException("textReader");
            return Parse(textReader.ReadToEnd(), options);
        }

        public static XElement Load(XmlReader reader) => Load(reader, LoadOptions.None);
        public static XElement Load(XmlReader reader, LoadOptions options)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            if (reader.MoveToContent() != XmlNodeType.Element)
                throw new InvalidOperationException("The XmlReader must be positioned on an element.");
            return (XElement)XmlCodec.ReadNode(reader);
        }

        public static Task<XElement> LoadAsync(Stream stream, LoadOptions options, CancellationToken cancellationToken)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XElement>(cancellationToken);
            return Task.FromResult(Load(stream, options));
        }

        public static Task<XElement> LoadAsync(TextReader textReader, LoadOptions options, CancellationToken cancellationToken)
        {
            if (textReader == null) throw new ArgumentNullException("textReader");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XElement>(cancellationToken);
            return Task.FromResult(Load(textReader, options));
        }

        public static Task<XElement> LoadAsync(XmlReader reader, LoadOptions options, CancellationToken cancellationToken)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XElement>(cancellationToken);
            return Task.FromResult(Load(reader, options));
        }

        public void Save(string fileName) => File.WriteAllText(fileName, ToString());
        public void Save(string fileName, SaveOptions options) => File.WriteAllText(fileName, ToString(options));

        public void Save(Stream stream) => Save(stream, SaveOptions.None);
        public void Save(Stream stream, SaveOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using (var sw = new StreamWriter(stream, Encoding.UTF8, 1024, true))
            {
                sw.Write(ToString(options));
                sw.Flush();
            }
        }

        public void Save(TextWriter textWriter) => Save(textWriter, SaveOptions.None);
        public void Save(TextWriter textWriter, SaveOptions options)
        {
            if (textWriter == null) throw new ArgumentNullException("textWriter");
            textWriter.Write(ToString(options));
        }

        public void Save(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            WriteTo(writer);
        }

        public Task SaveAsync(Stream stream, SaveOptions options, CancellationToken cancellationToken)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(stream, options);
            return Task.CompletedTask;
        }

        public Task SaveAsync(TextWriter textWriter, SaveOptions options, CancellationToken cancellationToken)
        {
            if (textWriter == null) throw new ArgumentNullException("textWriter");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(textWriter, options);
            return Task.CompletedTask;
        }

        public Task SaveAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(writer);
            return Task.CompletedTask;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            string elemNs = Name.NamespaceName;
            writer.WriteStartElement(null, Name.LocalName, elemNs.Length > 0 ? elemNs : null);
            for (int i = 0; i < _attributes.Count; i++)
            {
                var a = _attributes[i];
                if (a.Name.Namespace == XNamespace.None && a.Name.LocalName == "xmlns")
                    writer.WriteAttributeString(null, "xmlns", null, a.Value);
                else if (a.Name.Namespace == XNamespace.Xmlns)
                    writer.WriteAttributeString("xmlns", a.Name.LocalName, null, a.Value);
                else if (a.Name.Namespace == XNamespace.None)
                    writer.WriteAttributeString(null, a.Name.LocalName, null, a.Value);
                else
                    writer.WriteAttributeString(null, a.Name.LocalName, a.Name.NamespaceName, a.Value);
            }
            for (int i = 0; i < _nodes.Count; i++)
                _nodes[i].WriteTo(writer);
            writer.WriteEndElement();
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XElement(this);

        public static explicit operator string(XElement element) => element?.Value;
        public static explicit operator bool(XElement element) => element == null ? throw new ArgumentNullException("element") : XmlCodec.ParseBool(element.Value);
        public static explicit operator bool?(XElement element) => element == null ? (bool?)null : XmlCodec.ParseBool(element.Value);
        public static explicit operator int(XElement element) => element == null ? throw new ArgumentNullException("element") : int.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator int?(XElement element) => element == null ? (int?)null : int.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator uint(XElement element) => element == null ? throw new ArgumentNullException("element") : uint.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator uint?(XElement element) => element == null ? (uint?)null : uint.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator long(XElement element) => element == null ? throw new ArgumentNullException("element") : long.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator long?(XElement element) => element == null ? (long?)null : long.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator ulong(XElement element) => element == null ? throw new ArgumentNullException("element") : ulong.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator ulong?(XElement element) => element == null ? (ulong?)null : ulong.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator float(XElement element) => element == null ? throw new ArgumentNullException("element") : float.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator float?(XElement element) => element == null ? (float?)null : float.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator double(XElement element) => element == null ? throw new ArgumentNullException("element") : double.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator double?(XElement element) => element == null ? (double?)null : double.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator decimal(XElement element) => element == null ? throw new ArgumentNullException("element") : decimal.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator decimal?(XElement element) => element == null ? (decimal?)null : decimal.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTime(XElement element) => element == null ? throw new ArgumentNullException("element") : DateTime.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTime?(XElement element) => element == null ? (DateTime?)null : DateTime.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator DateTimeOffset(XElement element) => element == null ? throw new ArgumentNullException("element") : XmlCodec.ParseDateTimeOffset(element.Value);
        public static explicit operator DateTimeOffset?(XElement element) => element == null ? (DateTimeOffset?)null : XmlCodec.ParseDateTimeOffset(element.Value);
        public static explicit operator TimeSpan(XElement element) => element == null ? throw new ArgumentNullException("element") : TimeSpan.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator TimeSpan?(XElement element) => element == null ? (TimeSpan?)null : TimeSpan.Parse(element.Value, CultureInfo.InvariantCulture);
        public static explicit operator Guid(XElement element) => element == null ? throw new ArgumentNullException("element") : Guid.Parse(element.Value);
        public static explicit operator Guid?(XElement element) => element == null ? (Guid?)null : Guid.Parse(element.Value);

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

    public sealed class XDocument : XContainer
    {
        public XDeclaration Declaration { get; set; }

        public XDocumentType DocumentType
        {
            get
            {
                for (int i = 0; i < _nodes.Count; i++)
                    if (_nodes[i] is XDocumentType dt) return dt;
                return null;
            }
        }

        public XElement Root
        {
            get
            {
                for (int i = 0; i < _nodes.Count; i++)
                    if (_nodes[i] is XElement el) return el;
                return null;
            }
        }

        public override XmlNodeType NodeType => XmlNodeType.Document;

        public XDocument() { }
        public XDocument(XElement root) { if (root != null) AppendNode(root); }

        public XDocument(params object[] content)
        {
            if (content != null)
            {
                for (int i = 0; i < content.Length; i++)
                    AddDocumentContent(content[i]);
            }
        }

        public XDocument(XDeclaration declaration, params object[] content) : this(content)
        {
            Declaration = declaration;
        }

        public XDocument(XDocument other)
        {
            if (other == null) throw new ArgumentNullException("other");
            if (other.Declaration != null) Declaration = new XDeclaration(other.Declaration);
            for (int i = 0; i < other._nodes.Count; i++)
            {
                var n = other._nodes[i].CloneNode();
                n.SetParent(this);
                _nodes.Add(n);
            }
        }

        internal override void AddString(string s)
        {
            if (!string.IsNullOrWhiteSpace(s))
                throw new ArgumentException("Non-whitespace characters cannot be added to content.");
        }

        internal override void ValidateNode(XNode node, XNode previous)
        {
            if (node is XElement && Root != null)
                throw new InvalidOperationException("This operation would create an incorrectly structured document.");
            if (node is XDocumentType && DocumentType != null)
                throw new InvalidOperationException("This operation would create an incorrectly structured document.");
        }

        private void AddDocumentContent(object content)
        {
            if (content == null) return;
            if (content is XDeclaration decl)
            {
                Declaration = decl;
            }
            else
            {
                AddContentObject(content);
            }
        }

        public static XDocument Parse(string text) => new XDocument(XmlCodec.ParseElement(text, false));
        public static XDocument Parse(string text, LoadOptions options) => new XDocument(XmlCodec.ParseElement(text, (options & LoadOptions.PreserveWhitespace) != 0));

        public static XDocument Load(string uri) => Parse(File.ReadAllText(uri));
        public static XDocument Load(string uri, LoadOptions options)
        {
            var doc = Parse(File.ReadAllText(uri), options);
            if ((options & LoadOptions.SetBaseUri) != 0) doc.SetBaseUri(uri);
            return doc;
        }

        public static XDocument Load(Stream stream) => Load(stream, LoadOptions.None);
        public static XDocument Load(Stream stream, LoadOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using (var sr = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
                return Parse(sr.ReadToEnd(), options);
        }

        public static XDocument Load(TextReader textReader) => Load(textReader, LoadOptions.None);
        public static XDocument Load(TextReader textReader, LoadOptions options)
        {
            if (textReader == null) throw new ArgumentNullException("textReader");
            return Parse(textReader.ReadToEnd(), options);
        }

        public static XDocument Load(XmlReader reader) => Load(reader, LoadOptions.None);
        public static XDocument Load(XmlReader reader, LoadOptions options)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            var doc = new XDocument();
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    doc.AppendNode((XElement)XmlCodec.ReadNode(reader));
                }
                else if (reader.NodeType == XmlNodeType.DocumentType)
                {
                    doc.AppendNode(new XDocumentType(
                        reader.Name,
                        reader.GetAttribute("PUBLIC"),
                        reader.GetAttribute("SYSTEM"),
                        reader.Value));
                }
                else if (reader.NodeType == XmlNodeType.XmlDeclaration)
                {
                    doc.Declaration = new XDeclaration(
                        reader.GetAttribute("version"),
                        reader.GetAttribute("encoding"),
                        reader.GetAttribute("standalone"));
                }
            }
            return doc;
        }

        public static Task<XDocument> LoadAsync(Stream stream, LoadOptions options, CancellationToken cancellationToken)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XDocument>(cancellationToken);
            return Task.FromResult(Load(stream, options));
        }

        public static Task<XDocument> LoadAsync(TextReader textReader, LoadOptions options, CancellationToken cancellationToken)
        {
            if (textReader == null) throw new ArgumentNullException("textReader");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XDocument>(cancellationToken);
            return Task.FromResult(Load(textReader, options));
        }

        public static Task<XDocument> LoadAsync(XmlReader reader, LoadOptions options, CancellationToken cancellationToken)
        {
            if (reader == null) throw new ArgumentNullException("reader");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<XDocument>(cancellationToken);
            return Task.FromResult(Load(reader, options));
        }

        public void Save(string fileName) => File.WriteAllText(fileName, ToString());
        public void Save(string fileName, SaveOptions options) => File.WriteAllText(fileName, ToStringInternal(options));

        public void Save(Stream stream) => Save(stream, SaveOptions.None);
        public void Save(Stream stream, SaveOptions options)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            using (var sw = new StreamWriter(stream, Encoding.UTF8, 1024, true))
            {
                sw.Write(ToStringInternal(options));
                sw.Flush();
            }
        }

        public void Save(TextWriter textWriter) => Save(textWriter, SaveOptions.None);
        public void Save(TextWriter textWriter, SaveOptions options)
        {
            if (textWriter == null) throw new ArgumentNullException("textWriter");
            textWriter.Write(ToStringInternal(options));
        }

        public void Save(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            WriteTo(writer);
        }

        public Task SaveAsync(Stream stream, SaveOptions options, CancellationToken cancellationToken)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(stream, options);
            return Task.CompletedTask;
        }

        public Task SaveAsync(TextWriter textWriter, SaveOptions options, CancellationToken cancellationToken)
        {
            if (textWriter == null) throw new ArgumentNullException("textWriter");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(textWriter, options);
            return Task.CompletedTask;
        }

        public Task SaveAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            Save(writer);
            return Task.CompletedTask;
        }

        public override void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            for (int i = 0; i < _nodes.Count; i++)
                _nodes[i].WriteTo(writer);
        }

        public override Task WriteToAsync(XmlWriter writer, CancellationToken cancellationToken)
        {
            if (writer == null) throw new ArgumentNullException("writer");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            WriteTo(writer);
            return Task.CompletedTask;
        }

        internal override XNode CloneNode() => new XDocument(this);

        internal override void WriteTo(StringBuilder sb, int indent, bool indented, List<XmlNsBinding> nsScope)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (i > 0 && indented) sb.Append('\n');
                _nodes[i].WriteTo(sb, indent, indented, nsScope);
            }
        }

        private string ToStringInternal(SaveOptions options)
        {
            var sb = new StringBuilder();
            bool indented = (options & SaveOptions.DisableFormatting) == 0;
            if (Declaration != null)
            {
                sb.Append(Declaration.ToString());
                if (indented && _nodes.Count > 0) sb.Append('\n');
            }
            WriteTo(sb, 0, indented, new List<XmlNsBinding>());
            return sb.ToString();
        }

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

        public static string GetStringValue(object value)
        {
            if (value == null) return string.Empty;
            if (value is string s) return s;
            if (value is bool b) return b ? "true" : "false";
            if (value is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (value is double d) return d.ToString("R", CultureInfo.InvariantCulture);
            if (value is decimal m) return m.ToString(CultureInfo.InvariantCulture);
            if (value is int i) return i.ToString(CultureInfo.InvariantCulture);
            if (value is uint ui) return ui.ToString(CultureInfo.InvariantCulture);
            if (value is long l) return l.ToString(CultureInfo.InvariantCulture);
            if (value is ulong ul) return ul.ToString(CultureInfo.InvariantCulture);
            if (value is short sh) return sh.ToString(CultureInfo.InvariantCulture);
            if (value is ushort ush) return ush.ToString(CultureInfo.InvariantCulture);
            if (value is sbyte sb) return sb.ToString(CultureInfo.InvariantCulture);
            if (value is byte bt) return bt.ToString(CultureInfo.InvariantCulture);
            if (value is DateTime dt) return dt.ToString("O", CultureInfo.InvariantCulture);
            if (value is DateTimeOffset dto) return dto.ToString();
            if (value is TimeSpan ts) return ts.ToString();
            if (value is Guid g) return g.ToString();
            return value.ToString();
        }

        public static bool ParseBool(string s)
        {
            if (s == null) throw new FormatException("String was not recognized as a valid Boolean.");
            string trimmed = s.Trim();
            if (trimmed == "true" || trimmed == "1") return true;
            if (trimmed == "false" || trimmed == "0") return false;
            return bool.Parse(trimmed);
        }

        public static DateTimeOffset ParseDateTimeOffset(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) throw new FormatException("String was not recognized as a valid DateTimeOffset.");
            string trimmed = s.Trim();
            if (trimmed.EndsWith("Z") || trimmed.EndsWith("z"))
            {
                DateTime dt = DateTime.Parse(trimmed.Substring(0, trimmed.Length - 1), CultureInfo.InvariantCulture);
                return new DateTimeOffset(dt, TimeSpan.Zero);
            }
            int tIdx = trimmed.IndexOf('T');
            if (tIdx < 0) tIdx = trimmed.IndexOf(' ');
            if (tIdx >= 0)
            {
                int signIdx = trimmed.LastIndexOfAny(new[] { '+', '-' });
                if (signIdx > tIdx)
                {
                    string datePart = trimmed.Substring(0, signIdx);
                    string offsetPart = trimmed.Substring(signIdx);
                    int sign = offsetPart[0] == '-' ? -1 : 1;
                    string[] hm = offsetPart.Substring(1).Split(':');
                    int hours = int.Parse(hm[0], CultureInfo.InvariantCulture);
                    int mins = hm.Length > 1 ? int.Parse(hm[1], CultureInfo.InvariantCulture) : 0;
                    var offset = new TimeSpan(sign * hours, sign * mins, 0);
                    DateTime dt = DateTime.Parse(datePart, CultureInfo.InvariantCulture);
                    return new DateTimeOffset(dt, offset);
                }
            }
            return new DateTimeOffset(DateTime.Parse(trimmed, CultureInfo.InvariantCulture), TimeSpan.Zero);
        }

        public static bool NodesDeepEqual(XNode n1, XNode n2)
        {
            if (n1.GetType() != n2.GetType()) return false;
            if (n1 is XElement e1 && n2 is XElement e2)
            {
                if (e1.Name != e2.Name) return false;
                var a1 = e1.RawAttributes;
                var a2 = e2.RawAttributes;
                if (a1.Count != a2.Count) return false;
                for (int i = 0; i < a1.Count; i++)
                {
                    if (a1[i].Name != a2[i].Name || a1[i].Value != a2[i].Value) return false;
                }
                var c1 = e1.RawNodes;
                var c2 = e2.RawNodes;
                if (c1.Count != c2.Count) return false;
                for (int i = 0; i < c1.Count; i++)
                {
                    if (!NodesDeepEqual(c1[i], c2[i])) return false;
                }
                return true;
            }
            if (n1 is XText t1 && n2 is XText t2) return t1.Value == t2.Value;
            if (n1 is XComment cm1 && n2 is XComment cm2) return cm1.Value == cm2.Value;
            if (n1 is XProcessingInstruction pi1 && n2 is XProcessingInstruction pi2)
                return pi1.Target == pi2.Target && pi1.Data == pi2.Data;
            if (n1 is XDocumentType dt1 && n2 is XDocumentType dt2)
                return dt1.Name == dt2.Name && dt1.PublicId == dt2.PublicId && dt1.SystemId == dt2.SystemId && dt1.InternalSubset == dt2.InternalSubset;
            return false;
        }

        public static int ComputeNodeHashCode(XNode node)
        {
            if (node is XElement el)
            {
                int h = el.Name.GetHashCode();
                var attrs = el.RawAttributes;
                for (int i = 0; i < attrs.Count; i++)
                    h = (h * 397) ^ attrs[i].Name.GetHashCode() ^ attrs[i].Value.GetHashCode();
                var nodes = el.RawNodes;
                for (int i = 0; i < nodes.Count; i++)
                    h = (h * 397) ^ ComputeNodeHashCode(nodes[i]);
                return h;
            }
            if (node is XText t) return t.Value.GetHashCode();
            if (node is XComment cm) return cm.Value.GetHashCode();
            if (node is XProcessingInstruction pi) return pi.Target.GetHashCode() ^ pi.Data.GetHashCode();
            if (node is XDocumentType dt) return dt.Name.GetHashCode();
            return 0;
        }

        public static XNode ReadNode(XmlReader reader)
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    return ReadElementFromReader(reader);
                case XmlNodeType.Text:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    string tv = reader.Value;
                    reader.Read();
                    return new XText(tv);
                case XmlNodeType.CDATA:
                    string cv = reader.Value;
                    reader.Read();
                    return new XCData(cv);
                case XmlNodeType.Comment:
                    string cmv = reader.Value;
                    reader.Read();
                    return new XComment(cmv);
                case XmlNodeType.ProcessingInstruction:
                    string target = reader.Name;
                    string data = reader.Value;
                    reader.Read();
                    return new XProcessingInstruction(target, data);
                case XmlNodeType.DocumentType:
                    var dt = new XDocumentType(
                        reader.Name,
                        reader.GetAttribute("PUBLIC"),
                        reader.GetAttribute("SYSTEM"),
                        reader.Value);
                    reader.Read();
                    return dt;
                default:
                    throw new InvalidOperationException("Cannot read XNode from XmlNodeType: " + reader.NodeType.ToString());
            }
        }

        private static XElement ReadElementFromReader(XmlReader reader)
        {
            XName elemName = XName.Get(reader.LocalName, reader.NamespaceURI ?? string.Empty);
            var elem = new XElement(elemName);
            bool isEmpty = reader.IsEmptyElement;

            if (reader.MoveToFirstAttribute())
            {
                do
                {
                    if (reader.Name == "xmlns")
                        elem.SetAttributeValue(XName.Get("xmlns", string.Empty), reader.Value);
                    else if (reader.Prefix == "xmlns")
                        elem.SetAttributeValue(XNamespace.Xmlns + reader.LocalName, reader.Value);
                    else
                        elem.SetAttributeValue(XName.Get(reader.LocalName, reader.NamespaceURI ?? string.Empty), reader.Value);
                } while (reader.MoveToNextAttribute());
                reader.MoveToElement();
            }

            if (isEmpty)
            {
                reader.Read();
                return elem;
            }

            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement)
                {
                    reader.Read();
                    return elem;
                }
                if (reader.NodeType == XmlNodeType.Element)
                    elem.Add(ReadElementFromReader(reader));
                else if (reader.NodeType == XmlNodeType.Text || reader.NodeType == XmlNodeType.SignificantWhitespace)
                    elem.Add(new XText(reader.Value));
                else if (reader.NodeType == XmlNodeType.CDATA)
                    elem.Add(new XCData(reader.Value));
                else if (reader.NodeType == XmlNodeType.Comment)
                    elem.Add(new XComment(reader.Value));
                else if (reader.NodeType == XmlNodeType.ProcessingInstruction)
                    elem.Add(new XProcessingInstruction(reader.Name, reader.Value));
            }
            return elem;
        }

        public static XElement ParseElement(string xml) => ParseElement(xml, false);

        public static XElement ParseElement(string xml, bool preserveWhitespace)
        {
            if (string.IsNullOrWhiteSpace(xml)) throw new FormatException("Empty XML.");
            int pos = 0;
            SkipProlog(xml, ref pos);
            var nsScope = new List<XmlNsBinding>();
            return ReadElement(xml, ref pos, nsScope, preserveWhitespace);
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

        private static XElement ReadElement(string s, ref int pos, List<XmlNsBinding> nsScope, bool preserveWhitespace)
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
                        elem.Add(new XCData(s.Substring(pos + 9, end - (pos + 9))));
                        pos = end + 3;
                        continue;
                    }
                    elem.Add(ReadElement(s, ref pos, nsScope, preserveWhitespace));
                }
                else
                {
                    int textStart = pos;
                    while (pos < s.Length && s[pos] != '<') pos++;
                    string raw = s.Substring(textStart, pos - textStart);
                    if (preserveWhitespace || !string.IsNullOrWhiteSpace(raw)) elem.Add(new XText(Unescape(raw)));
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
        private System.Xml.Linq.XContainer _containerTarget;
        private List<System.Xml.Linq.XContainer> _containerStack;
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

        private XmlWriter(System.Xml.Linq.XContainer container)
        {
            _containerTarget = container ?? throw new ArgumentNullException("container");
            _containerStack = new List<System.Xml.Linq.XContainer>();
            _containerStack.Add(container);
            _settings = new XmlWriterSettings();
        }

        internal static XmlWriter Create(System.Xml.Linq.XContainer container)
            => new XmlWriter(container);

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
            if (_containerTarget != null) { _docStarted = true; return; }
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
            if (_containerTarget != null) { _docStarted = true; return; }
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
            if (_containerTarget != null)
            {
                while (_containerStack.Count > 1) _containerStack.RemoveAt(_containerStack.Count - 1);
                _docStarted = false;
                return;
            }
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

            if (_containerTarget != null)
            {
                var name = string.IsNullOrEmpty(ns)
                    ? System.Xml.Linq.XName.Get(localName)
                    : System.Xml.Linq.XName.Get(localName, ns);
                var el = new System.Xml.Linq.XElement(name);
                if (!string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(ns))
                    el.SetAttributeValue(System.Xml.Linq.XNamespace.Xmlns.GetName(prefix), ns);
                _containerStack[_containerStack.Count - 1].AppendNode(el);
                _containerStack.Add(el);
                return;
            }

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
            if (_containerTarget != null)
            {
                if (_containerStack.Count <= 1) throw new InvalidOperationException("No open XML element to close.");
                _containerStack.RemoveAt(_containerStack.Count - 1);
                return;
            }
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
            if (_containerTarget != null)
            {
                if (_containerStack.Count <= 1) throw new InvalidOperationException("No open XML element to close.");
                _containerStack.RemoveAt(_containerStack.Count - 1);
                return;
            }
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
            if (_containerTarget != null)
            {
                var el = _containerStack[_containerStack.Count - 1] as System.Xml.Linq.XElement;
                if (el == null) throw new InvalidOperationException("WriteAttributeString can only be called while writing an element.");
                System.Xml.Linq.XName attrName;
                if (localName == "xmlns" && string.IsNullOrEmpty(prefix))
                    attrName = System.Xml.Linq.XName.Get("xmlns");
                else if (prefix == "xmlns")
                    attrName = System.Xml.Linq.XNamespace.Xmlns.GetName(localName);
                else if (!string.IsNullOrEmpty(ns))
                    attrName = System.Xml.Linq.XName.Get(localName, ns);
                else
                    attrName = System.Xml.Linq.XName.Get(localName);
                el.SetAttributeValue(attrName, value ?? string.Empty);
                return;
            }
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
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AddString(text);
                return;
            }
            CloseStartTagIfNeeded(isChildElement: false);
            _writer.Write(System.Xml.Linq.XmlCodec.EscapeText(text));
            _hasOutput = true;
        }

        public void WriteRaw(string data)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(data)) return;
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AddString(data);
                return;
            }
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
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AppendNode(new System.Xml.Linq.XComment(t));
                return;
            }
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
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AppendNode(new System.Xml.Linq.XCData(t));
                return;
            }
            CloseStartTagIfNeeded(isChildElement: false);
            _writer.Write("<![CDATA[");
            _writer.Write(t);
            _writer.Write("]]>");
            _hasOutput = true;
        }

        public void WriteProcessingInstruction(string name, string text)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("name cannot be null or empty.");
            string t = text ?? string.Empty;
            if (t.IndexOf("?>") >= 0)
                throw new ArgumentException("Processing instruction cannot contain '?>'.");
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AppendNode(new System.Xml.Linq.XProcessingInstruction(name, t));
                return;
            }
            CloseStartTagIfNeeded(isChildElement: true);
            WriteIndent(_stack.Count);
            _writer.Write("<?");
            _writer.Write(name);
            if (t.Length > 0)
            {
                _writer.Write(' ');
                _writer.Write(t);
            }
            _writer.Write("?>");
            _hasOutput = true;
        }

        public void WriteDocType(string name, string pubid, string sysid, string subset)
        {
            CheckDisposed();
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("name cannot be null or empty.");
            if (_containerTarget != null)
            {
                _containerStack[_containerStack.Count - 1].AppendNode(new System.Xml.Linq.XDocumentType(name, pubid, sysid, subset));
                return;
            }
            CloseStartTagIfNeeded(isChildElement: true);
            WriteIndent(_stack.Count);
            _writer.Write("<!DOCTYPE ");
            _writer.Write(name);
            if (pubid != null)
            {
                _writer.Write(" PUBLIC \"");
                _writer.Write(pubid);
                _writer.Write('"');
                if (sysid != null)
                {
                    _writer.Write(" \"");
                    _writer.Write(sysid);
                    _writer.Write('"');
                }
            }
            else if (sysid != null)
            {
                _writer.Write(" SYSTEM \"");
                _writer.Write(sysid);
                _writer.Write('"');
            }
            if (!string.IsNullOrEmpty(subset))
            {
                _writer.Write(" [");
                _writer.Write(subset);
                _writer.Write(']');
            }
            _writer.Write('>');
            _hasOutput = true;
        }

        public void Flush()
        {
            CheckDisposed();
            _writer?.Flush();
        }

        public void Close() => Dispose();

        public void Dispose()
        {
            if (!_disposed)
            {
                if (_containerTarget != null)
                {
                    _disposed = true;
                    _containerTarget = null;
                    _containerStack = null;
                    return;
                }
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
