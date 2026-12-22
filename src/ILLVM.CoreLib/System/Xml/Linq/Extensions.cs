using System.Collections.Generic;

namespace System.Xml.Linq
{
    public sealed class XNodeDocumentOrderComparer : IComparer<XNode>
    {
        public XNodeDocumentOrderComparer() { }

        public int Compare(XNode x, XNode y) => XNode.CompareDocumentOrder(x, y);
    }

    public static class Extensions
    {
        public static IEnumerable<XAttribute> Attributes(this IEnumerable<XElement> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XAttribute>();
            foreach (XElement e in source)
            {
                if (e != null)
                {
                    var attrs = e.RawAttributes;
                    for (int i = 0; i < attrs.Count; i++)
                        res.Add(attrs[i]);
                }
            }
            return res;
        }

        public static IEnumerable<XAttribute> Attributes(this IEnumerable<XElement> source, XName name)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XAttribute>();
            if (name == null) return res;
            foreach (XElement e in source)
            {
                if (e != null)
                {
                    var attrs = e.RawAttributes;
                    for (int i = 0; i < attrs.Count; i++)
                    {
                        if (attrs[i].Name == name)
                            res.Add(attrs[i]);
                    }
                }
            }
            return res;
        }

        public static IEnumerable<XElement> Ancestors<T>(this IEnumerable<T> source) where T : XNode
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            foreach (T node in source)
            {
                if (node != null)
                {
                    XElement p = node.Parent;
                    while (p != null)
                    {
                        res.Add(p);
                        p = p.Parent;
                    }
                }
            }
            return res;
        }

        public static IEnumerable<XElement> Ancestors<T>(this IEnumerable<T> source, XName name) where T : XNode
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            if (name == null) return res;
            foreach (T node in source)
            {
                if (node != null)
                {
                    XElement p = node.Parent;
                    while (p != null)
                    {
                        if (p.Name == name) res.Add(p);
                        p = p.Parent;
                    }
                }
            }
            return res;
        }

        public static IEnumerable<XElement> AncestorsAndSelf(this IEnumerable<XElement> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            foreach (XElement e in source)
            {
                XElement p = e;
                while (p != null)
                {
                    res.Add(p);
                    p = p.Parent;
                }
            }
            return res;
        }

        public static IEnumerable<XElement> AncestorsAndSelf(this IEnumerable<XElement> source, XName name)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            if (name == null) return res;
            foreach (XElement e in source)
            {
                XElement p = e;
                while (p != null)
                {
                    if (p.Name == name) res.Add(p);
                    p = p.Parent;
                }
            }
            return res;
        }

        public static IEnumerable<XElement> Descendants<T>(this IEnumerable<T> source) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            foreach (T c in source)
            {
                if (c != null)
                    c.CollectDescendants(null, res);
            }
            return res;
        }

        public static IEnumerable<XElement> Descendants<T>(this IEnumerable<T> source, XName name) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            if (name == null) return res;
            foreach (T c in source)
            {
                if (c != null)
                    c.CollectDescendants(name, res);
            }
            return res;
        }

        public static IEnumerable<XElement> DescendantsAndSelf(this IEnumerable<XElement> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            foreach (XElement e in source)
            {
                if (e != null)
                {
                    res.Add(e);
                    e.CollectDescendants(null, res);
                }
            }
            return res;
        }

        public static IEnumerable<XElement> DescendantsAndSelf(this IEnumerable<XElement> source, XName name)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            if (name == null) return res;
            foreach (XElement e in source)
            {
                if (e != null)
                {
                    if (e.Name == name) res.Add(e);
                    e.CollectDescendants(name, res);
                }
            }
            return res;
        }

        public static IEnumerable<XElement> Elements<T>(this IEnumerable<T> source) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            foreach (T c in source)
            {
                if (c != null)
                {
                    var nodes = c.RawNodes;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (nodes[i] is XElement el)
                            res.Add(el);
                    }
                }
            }
            return res;
        }

        public static IEnumerable<XElement> Elements<T>(this IEnumerable<T> source, XName name) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XElement>();
            if (name == null) return res;
            foreach (T c in source)
            {
                if (c != null)
                {
                    var nodes = c.RawNodes;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        if (nodes[i] is XElement el && el.Name == name)
                            res.Add(el);
                    }
                }
            }
            return res;
        }

        public static IEnumerable<XNode> DescendantNodes<T>(this IEnumerable<T> source) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XNode>();
            foreach (T c in source)
            {
                if (c != null)
                    c.CollectDescendantNodes(res);
            }
            return res;
        }

        public static IEnumerable<XNode> DescendantNodesAndSelf(this IEnumerable<XElement> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XNode>();
            foreach (XElement e in source)
            {
                if (e != null)
                {
                    res.Add(e);
                    e.CollectDescendantNodes(res);
                }
            }
            return res;
        }

        public static IEnumerable<XNode> Nodes<T>(this IEnumerable<T> source) where T : XContainer
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<XNode>();
            foreach (T c in source)
            {
                if (c != null)
                {
                    var nodes = c.RawNodes;
                    for (int i = 0; i < nodes.Count; i++)
                        res.Add(nodes[i]);
                }
            }
            return res;
        }

        public static IEnumerable<T> InDocumentOrder<T>(this IEnumerable<T> source) where T : XNode
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var res = new List<T>();
            foreach (T item in source)
                res.Add(item);
            if (res.Count <= 1) return res;
            res.Sort((a, b) => XNode.CompareDocumentOrder(a, b));
            return res;
        }

        public static void Remove(this IEnumerable<XAttribute> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var snapshot = new List<XAttribute>();
            foreach (XAttribute attr in source)
            {
                if (attr != null) snapshot.Add(attr);
            }
            for (int i = 0; i < snapshot.Count; i++)
                snapshot[i].Remove();
        }

        public static void Remove<T>(this IEnumerable<T> source) where T : XNode
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var snapshot = new List<T>();
            foreach (T node in source)
            {
                if (node != null) snapshot.Add(node);
            }
            for (int i = 0; i < snapshot.Count; i++)
                snapshot[i].Remove();
        }
    }
}
