using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace System.Xml.Linq
{
    public class XStreamingElement
    {
        private XName _name;
        private List<object> _content;

        public XName Name
        {
            get => _name;
            set => _name = value ?? throw new ArgumentNullException(nameof(value));
        }

        public XStreamingElement(XName name)
        {
            _name = name ?? throw new ArgumentNullException(nameof(name));
        }

        public XStreamingElement(XName name, object content) : this(name)
        {
            Add(content);
        }

        public XStreamingElement(XName name, params object[] content) : this(name)
        {
            Add(content);
        }

        public void Add(object content)
        {
            if (content == null) return;
            if (_content == null) _content = new List<object>();
            _content.Add(content);
        }

        public void Add(params object[] content)
        {
            if (content == null) return;
            if (_content == null) _content = new List<object>();
            for (int i = 0; i < content.Length; i++)
            {
                if (content[i] != null)
                    _content.Add(content[i]);
            }
        }

        public void WriteTo(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            string ns = _name.NamespaceName;
            if (string.IsNullOrEmpty(ns))
                writer.WriteStartElement(_name.LocalName);
            else
                writer.WriteStartElement(_name.LocalName, ns);

            if (_content != null)
            {
                for (int i = 0; i < _content.Count; i++)
                    WriteContentObject(writer, _content[i]);
            }

            writer.WriteEndElement();
        }

        private static void WriteContentObject(XmlWriter writer, object content)
        {
            if (content == null) return;
            if (content is XAttribute attr)
            {
                string attrNs = attr.Name.NamespaceName;
                if (attr.Name.Namespace == XNamespace.Xmlns)
                    writer.WriteAttributeString("xmlns", attr.Name.LocalName, XNamespace.Xmlns.NamespaceName, attr.Value);
                else if (string.IsNullOrEmpty(attrNs))
                    writer.WriteAttributeString(attr.Name.LocalName, attr.Value);
                else
                    writer.WriteAttributeString(attr.Name.LocalName, attrNs, attr.Value);
            }
            else if (content is XStreamingElement se)
            {
                se.WriteTo(writer);
            }
            else if (content is XNode node)
            {
                node.WriteTo(writer);
            }
            else if (content is string s)
            {
                writer.WriteString(s);
            }
            else if (content is object[] arr)
            {
                for (int i = 0; i < arr.Length; i++)
                    WriteContentObject(writer, arr[i]);
            }
            else if (content is IEnumerable seq)
            {
                foreach (object item in seq)
                    WriteContentObject(writer, item);
            }
            else
            {
                writer.WriteString(XmlCodec.GetStringValue(content));
            }
        }

        public void Save(Stream stream) => Save(stream, SaveOptions.None);

        public void Save(Stream stream, SaveOptions options)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            using (var sw = new StreamWriter(stream, Encoding.UTF8, 1024, true))
            {
                sw.Write(ToString(options));
                sw.Flush();
            }
        }

        public void Save(TextWriter textWriter) => Save(textWriter, SaveOptions.None);

        public void Save(TextWriter textWriter, SaveOptions options)
        {
            if (textWriter == null) throw new ArgumentNullException(nameof(textWriter));
            textWriter.Write(ToString(options));
        }

        public void Save(XmlWriter writer)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            WriteTo(writer);
        }

        public void Save(string fileName) => Save(fileName, SaveOptions.None);

        public void Save(string fileName, SaveOptions options)
        {
            if (fileName == null) throw new ArgumentNullException(nameof(fileName));
            File.WriteAllText(fileName, ToString(options));
        }

        public override string ToString() => ToString(SaveOptions.None);

        public string ToString(SaveOptions options)
        {
            var sb = new StringBuilder();
            var settings = new XmlWriterSettings
            {
                Indent = (options & SaveOptions.DisableFormatting) == 0,
                OmitXmlDeclaration = true
            };
            using (var writer = XmlWriter.Create(sb, settings))
            {
                WriteTo(writer);
                writer.Flush();
            }
            return sb.ToString();
        }

        internal void MaterializeInto(XElement target)
        {
            if (_content == null) return;
            for (int i = 0; i < _content.Count; i++)
                target.AddContentObject(_content[i]);
        }
    }
}
