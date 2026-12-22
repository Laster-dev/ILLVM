using System.Collections.Generic;

namespace System.Xml.Linq
{
    public enum XObjectChange
    {
        Add = 0,
        Remove = 1,
        Name = 2,
        Value = 3
    }

    public class XObjectChangeEventArgs : EventArgs
    {
        public static readonly XObjectChangeEventArgs Add = new XObjectChangeEventArgs(XObjectChange.Add);
        public static readonly XObjectChangeEventArgs Remove = new XObjectChangeEventArgs(XObjectChange.Remove);
        public static readonly XObjectChangeEventArgs Name = new XObjectChangeEventArgs(XObjectChange.Name);
        public static readonly XObjectChangeEventArgs Value = new XObjectChangeEventArgs(XObjectChange.Value);

        public XObjectChange ObjectChange { get; }

        public XObjectChangeEventArgs(XObjectChange objectChange)
        {
            ObjectChange = objectChange;
        }
    }

    public abstract class XObject
    {
        private WeakReference<XContainer> _parent;
        private string _baseUri;
        private List<object> _annotations;

        internal void SetBaseUri(string baseUri) => _baseUri = baseUri;

        public event EventHandler<XObjectChangeEventArgs> Changing;
        public event EventHandler<XObjectChangeEventArgs> Changed;

        internal XObject() { }

        public abstract XmlNodeType NodeType { get; }

        public string BaseUri
        {
            get
            {
                if (_baseUri != null) return _baseUri;
                XContainer p = GetParent();
                return p != null ? p.BaseUri : string.Empty;
            }
        }

        public XElement Parent => GetParent() as XElement;

        public XDocument Document
        {
            get
            {
                XObject cur = this;
                while (cur != null)
                {
                    if (cur is XDocument doc) return doc;
                    cur = cur.GetParent();
                }
                return null;
            }
        }

        internal XContainer GetParent()
        {
            if (_parent == null) return null;
            return _parent.TryGetTarget(out XContainer p) ? p : null;
        }

        internal void SetParent(XContainer parent)
        {
            if (parent == null)
            {
                _parent = null;
            }
            else if (_parent == null)
            {
                _parent = new WeakReference<XContainer>(parent);
            }
            else
            {
                _parent.SetTarget(parent);
            }
        }

        internal bool NotifyChanging(object sender, XObjectChangeEventArgs e)
        {
            bool notified = false;
            XObject cur = this;
            while (cur != null)
            {
                var handler = cur.Changing;
                if (handler != null)
                {
                    handler(sender, e);
                    notified = true;
                }
                cur = cur.GetParent();
            }
            return notified;
        }

        internal bool NotifyChanged(object sender, XObjectChangeEventArgs e)
        {
            bool notified = false;
            XObject cur = this;
            while (cur != null)
            {
                var handler = cur.Changed;
                if (handler != null)
                {
                    handler(sender, e);
                    notified = true;
                }
                cur = cur.GetParent();
            }
            return notified;
        }

        public void AddAnnotation(object annotation)
        {
            if (annotation == null) throw new ArgumentNullException(nameof(annotation));
            if (_annotations == null) _annotations = new List<object>();
            _annotations.Add(annotation);
        }

        public object Annotation(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (_annotations != null)
            {
                for (int i = 0; i < _annotations.Count; i++)
                {
                    object a = _annotations[i];
                    if (type.IsInstanceOfType(a)) return a;
                }
            }
            return null;
        }

        public T Annotation<T>() where T : class
        {
            if (_annotations != null)
            {
                for (int i = 0; i < _annotations.Count; i++)
                {
                    if (_annotations[i] is T t) return t;
                }
            }
            return null;
        }

        public IEnumerable<object> Annotations(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            var res = new List<object>();
            if (_annotations != null)
            {
                for (int i = 0; i < _annotations.Count; i++)
                {
                    object a = _annotations[i];
                    if (type.IsInstanceOfType(a)) res.Add(a);
                }
            }
            return res;
        }

        public IEnumerable<T> Annotations<T>() where T : class
        {
            var res = new List<T>();
            if (_annotations != null)
            {
                for (int i = 0; i < _annotations.Count; i++)
                {
                    if (_annotations[i] is T t) res.Add(t);
                }
            }
            return res;
        }

        public void RemoveAnnotations(Type type)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (_annotations == null) return;
            for (int i = _annotations.Count - 1; i >= 0; i--)
            {
                if (type.IsInstanceOfType(_annotations[i]))
                    _annotations.RemoveAt(i);
            }
        }

        public void RemoveAnnotations<T>() where T : class
        {
            if (_annotations == null) return;
            for (int i = _annotations.Count - 1; i >= 0; i--)
            {
                if (_annotations[i] is T)
                    _annotations.RemoveAt(i);
            }
        }
    }
}
