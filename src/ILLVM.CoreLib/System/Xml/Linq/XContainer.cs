using System.Collections;
using System.Collections.Generic;

namespace System.Xml.Linq
{
    public abstract class XContainer : XNode
    {
        internal readonly List<XNode> _nodes = new List<XNode>();
        internal List<XNode> RawNodes => _nodes;

        internal XContainer() { }

        public XNode FirstNode => _nodes.Count > 0 ? _nodes[0] : null;
        public XNode LastNode => _nodes.Count > 0 ? _nodes[_nodes.Count - 1] : null;

        internal virtual void AddAttribute(XAttribute attr)
        {
            throw new ArgumentException("An attribute cannot be added to content.");
        }

        internal virtual void AddString(string s)
        {
            AppendNode(new XText(s));
        }

        internal virtual void ValidateNode(XNode node, XNode previous) { }

        internal void AppendNode(XNode node)
        {
            if (node == null) return;
            if (node.GetParent() != null) node = node.CloneNode();
            ValidateNode(node, LastNode);
            NotifyChanging(node, XObjectChangeEventArgs.Add);
            node.SetParent(this);
            _nodes.Add(node);
            NotifyChanged(node, XObjectChangeEventArgs.Add);
        }

        internal void InsertNodeAt(int index, XNode node)
        {
            if (node == null) return;
            if (node.GetParent() != null) node = node.CloneNode();
            ValidateNode(node, index > 0 ? _nodes[index - 1] : null);
            NotifyChanging(node, XObjectChangeEventArgs.Add);
            node.SetParent(this);
            _nodes.Insert(index, node);
            NotifyChanged(node, XObjectChangeEventArgs.Add);
        }

        internal void RemoveNode(XNode node)
        {
            if (node == null) return;
            int idx = _nodes.IndexOf(node);
            if (idx < 0) return;
            NotifyChanging(node, XObjectChangeEventArgs.Remove);
            _nodes.RemoveAt(idx);
            node.SetParent(null);
            NotifyChanged(node, XObjectChangeEventArgs.Remove);
        }

        internal void AddContentObject(object content)
        {
            if (content == null) return;
            if (content is XNode node)
            {
                AppendNode(node);
            }
            else if (content is XAttribute attr)
            {
                AddAttribute(attr);
            }
            else if (content is string s)
            {
                AddString(s);
            }
            else if (content is XStreamingElement se)
            {
                AppendNode(new XElement(se));
            }
            else if (content is object[] arr)
            {
                for (int i = 0; i < arr.Length; i++)
                    AddContentObject(arr[i]);
            }
            else if (content is IEnumerable seq)
            {
                foreach (object item in seq)
                    AddContentObject(item);
            }
            else
            {
                AddString(XmlCodec.GetStringValue(content));
            }
        }

        internal void CollectContentNodes(object content, List<XNode> nodesOut, List<XAttribute> attrsOut)
        {
            if (content == null) return;
            if (content is XNode node)
            {
                nodesOut.Add(node.GetParent() != null ? node.CloneNode() : node);
            }
            else if (content is XAttribute attr)
            {
                if (attrsOut == null) throw new ArgumentException("An attribute cannot be added to content.");
                attrsOut.Add(attr);
            }
            else if (content is string s)
            {
                nodesOut.Add(new XText(s));
            }
            else if (content is XStreamingElement se)
            {
                nodesOut.Add(new XElement(se));
            }
            else if (content is object[] arr)
            {
                for (int i = 0; i < arr.Length; i++)
                    CollectContentNodes(arr[i], nodesOut, attrsOut);
            }
            else if (content is IEnumerable seq)
            {
                foreach (object item in seq)
                    CollectContentNodes(item, nodesOut, attrsOut);
            }
            else
            {
                nodesOut.Add(new XText(XmlCodec.GetStringValue(content)));
            }
        }

        public void Add(object content)
        {
            AddContentObject(content);
        }

        public void Add(params object[] content)
        {
            if (content != null)
            {
                for (int i = 0; i < content.Length; i++)
                    AddContentObject(content[i]);
            }
        }

        public void AddFirst(object content)
        {
            var nodes = new List<XNode>();
            var attrs = this is XElement ? new List<XAttribute>() : null;
            CollectContentNodes(content, nodes, attrs);
            if (attrs != null && attrs.Count > 0)
            {
                for (int i = 0; i < attrs.Count; i++)
                    AddAttribute(attrs[i]);
            }
            for (int i = nodes.Count - 1; i >= 0; i--)
                InsertNodeAt(0, nodes[i]);
        }

        public void AddFirst(params object[] content)
        {
            AddFirst((object)content);
        }

        public void RemoveNodes()
        {
            while (_nodes.Count > 0)
                RemoveNode(_nodes[_nodes.Count - 1]);
        }

        public void ReplaceNodes(object content)
        {
            var nodes = new List<XNode>();
            var attrs = this is XElement ? new List<XAttribute>() : null;
            CollectContentNodes(content, nodes, attrs);
            RemoveNodes();
            if (attrs != null)
            {
                for (int i = 0; i < attrs.Count; i++)
                    AddAttribute(attrs[i]);
            }
            for (int i = 0; i < nodes.Count; i++)
                AppendNode(nodes[i]);
        }

        public void ReplaceNodes(params object[] content)
        {
            ReplaceNodes((object)content);
        }

        public IEnumerable<XNode> Nodes()
        {
            var res = new List<XNode>(_nodes.Count);
            for (int i = 0; i < _nodes.Count; i++)
                res.Add(_nodes[i]);
            return res;
        }

        public XElement Element(XName name)
        {
            if (name == null) return null;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XElement el && el.Name == name)
                    return el;
            }
            return null;
        }

        public IEnumerable<XElement> Elements()
        {
            var res = new List<XElement>();
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XElement el)
                    res.Add(el);
            }
            return res;
        }

        public IEnumerable<XElement> Elements(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i] is XElement el && el.Name == name)
                    res.Add(el);
            }
            return res;
        }

        public IEnumerable<XElement> Descendants()
        {
            var res = new List<XElement>();
            CollectDescendants(null, res);
            return res;
        }

        public IEnumerable<XElement> Descendants(XName name)
        {
            var res = new List<XElement>();
            if (name == null) return res;
            CollectDescendants(name, res);
            return res;
        }

        internal void CollectDescendants(XName name, List<XElement> acc)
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

        public IEnumerable<XNode> DescendantNodes()
        {
            var res = new List<XNode>();
            CollectDescendantNodes(res);
            return res;
        }

        internal void CollectDescendantNodes(List<XNode> acc)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                XNode n = _nodes[i];
                acc.Add(n);
                if (n is XContainer c)
                    c.CollectDescendantNodes(acc);
            }
        }

        public XmlWriter CreateWriter()
        {
            return XmlWriter.Create(this);
        }
    }
}
