using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;

namespace System.ComponentModel
{
    public class PropertyChangedEventArgs : EventArgs
    {
        public virtual string PropertyName { get; }
        public PropertyChangedEventArgs(string propertyName) { PropertyName = propertyName; }
    }

    public delegate void PropertyChangedEventHandler(object sender, PropertyChangedEventArgs e);

    public interface INotifyPropertyChanged
    {
        event PropertyChangedEventHandler PropertyChanged;
    }

    public class CancelEventArgs : EventArgs
    {
        public bool Cancel { get; set; }
        public CancelEventArgs() : this(false) { }
        public CancelEventArgs(bool cancel) { Cancel = cancel; }
    }

    public class Win32Exception : Exception
    {
        public int NativeErrorCode { get; }
        public Win32Exception() : this(Runtime.InteropServices.Marshal.GetLastWin32Error()) { }
        public Win32Exception(int error) : base("Win32 error: " + error.ToString()) { NativeErrorCode = error; }
        public Win32Exception(int error, string message) : base(message) { NativeErrorCode = error; }
        public Win32Exception(string message) : base(message) { }
    }
}

namespace System.Collections.Specialized
{
    public enum NotifyCollectionChangedAction
    {
        Add = 0,
        Remove = 1,
        Replace = 2,
        Move = 3,
        Reset = 4
    }

    public class NotifyCollectionChangedEventArgs : EventArgs
    {
        public NotifyCollectionChangedAction Action { get; }
        public int NewStartingIndex { get; } = -1;
        public int OldStartingIndex { get; } = -1;
        public IList NewItems { get; }
        public IList OldItems { get; }

        public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action)
        {
            Action = action;
        }

        public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action, object changedItem, int index = -1)
        {
            Action = action;
            if (action == NotifyCollectionChangedAction.Add) NewStartingIndex = index;
            else OldStartingIndex = index;
        }

        public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action, object newItem, object oldItem, int index = -1)
        {
            Action = action;
            NewStartingIndex = index;
            OldStartingIndex = index;
        }

        public NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction action, object changedItem, int index, int oldIndex)
        {
            Action = action;
            NewStartingIndex = index;
            OldStartingIndex = oldIndex;
        }
    }

    public delegate void NotifyCollectionChangedEventHandler(object sender, NotifyCollectionChangedEventArgs e);

    public interface INotifyCollectionChanged
    {
        event NotifyCollectionChangedEventHandler CollectionChanged;
    }
}

namespace System.Collections.ObjectModel
{
    public class Collection<T> : IList<T>, IReadOnlyList<T>
    {
        private readonly IList<T> _items;
        protected IList<T> Items => _items;

        public Collection() { _items = new List<T>(); }
        public Collection(IList<T> list)
        {
            if (list == null) throw new ArgumentNullException("list");
            _items = list;
        }

        public int Count => _items.Count;
        bool ICollection<T>.IsReadOnly => _items.IsReadOnly;

        public T this[int index]
        {
            get => _items[index];
            set => SetItem(index, value);
        }

        public void Add(T item) => InsertItem(_items.Count, item);
        public void Clear() => ClearItems();
        public void CopyTo(T[] array, int index) => _items.CopyTo(array, index);
        public bool Contains(T item) => _items.Contains(item);
        public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();
        public int IndexOf(T item) => _items.IndexOf(item);
        public void Insert(int index, T item) => InsertItem(index, item);
        public bool Remove(T item)
        {
            int idx = _items.IndexOf(item);
            if (idx < 0) return false;
            RemoveItem(idx);
            return true;
        }
        public void RemoveAt(int index) => RemoveItem(index);

        protected virtual void ClearItems() => _items.Clear();
        protected virtual void InsertItem(int index, T item) => _items.Insert(index, item);
        protected virtual void RemoveItem(int index) => _items.RemoveAt(index);
        protected virtual void SetItem(int index, T item) => _items[index] = item;
    }

    public class ObservableCollection<T> : Collection<T>, INotifyCollectionChanged, INotifyPropertyChanged
    {
        public event NotifyCollectionChangedEventHandler CollectionChanged;
        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection() : base() { }
        public ObservableCollection(IEnumerable<T> collection) : base()
        {
            if (collection == null) throw new ArgumentNullException("collection");
            foreach (var item in collection) Items.Add(item);
        }
        public ObservableCollection(List<T> list) : base()
        {
            if (list == null) throw new ArgumentNullException("list");
            for (int i = 0; i < list.Count; i++) Items.Add(list[i]);
        }

        public void Move(int oldIndex, int newIndex) => MoveItem(oldIndex, newIndex);

        protected virtual void MoveItem(int oldIndex, int newIndex)
        {
            T item = this[oldIndex];
            base.RemoveItem(oldIndex);
            base.InsertItem(newIndex, item);
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Move, null, newIndex, oldIndex));
        }

        protected override void ClearItems()
        {
            base.ClearItems();
            OnPropertyChanged(new PropertyChangedEventArgs("Count"));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }

        protected override void InsertItem(int index, T item)
        {
            base.InsertItem(index, item);
            OnPropertyChanged(new PropertyChangedEventArgs("Count"));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, null, index));
        }

        protected override void RemoveItem(int index)
        {
            base.RemoveItem(index);
            OnPropertyChanged(new PropertyChangedEventArgs("Count"));
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, null, index));
        }

        protected override void SetItem(int index, T item)
        {
            base.SetItem(index, item);
            OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
            OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, null, null, index));
        }

        protected virtual void OnCollectionChanged(NotifyCollectionChangedEventArgs e)
            => CollectionChanged?.Invoke(this, e);

        protected virtual void OnPropertyChanged(PropertyChangedEventArgs e)
            => PropertyChanged?.Invoke(this, e);
    }
}
