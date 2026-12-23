using System.Collections.Generic;
using System.Threading;

namespace System.Diagnostics
{
    /// <summary>
    /// Abstract base for diagnostic event sources (aligned with .NET 11 System.Diagnostics.DiagnosticSource).
    /// </summary>
    public abstract class DiagnosticSource
    {
        protected DiagnosticSource() { }

        public abstract void Write(string name, object value);

        public void Write<T>(string name, T value)
        {
            Write(name, (object)value);
        }

        public abstract bool IsEnabled(string name);

        public virtual bool IsEnabled(string name, object arg1, object arg2 = null)
        {
            return IsEnabled(name);
        }

        public Activity StartActivity(Activity activity, object args)
        {
            if (activity == null) throw new ArgumentNullException("activity");
            activity.Start();
            if (IsEnabled(activity.OperationName + ".Start"))
                Write(activity.OperationName + ".Start", args);
            return activity;
        }

        public Activity StartActivity<T>(Activity activity, T args)
        {
            return StartActivity(activity, (object)args);
        }

        public void StopActivity(Activity activity, object args)
        {
            if (activity == null) throw new ArgumentNullException("activity");
            if (IsEnabled(activity.OperationName + ".Stop"))
                Write(activity.OperationName + ".Stop", args);
            activity.Stop();
        }

        public void StopActivity<T>(Activity activity, T args)
        {
            StopActivity(activity, (object)args);
        }

        public virtual void OnActivityImport(Activity activity, object payload) { }

        public virtual void OnActivityExport(Activity activity, object payload) { }
    }

    /// <summary>
    /// Observable diagnostic event source (aligned with .NET 11 System.Diagnostics.DiagnosticListener).
    /// </summary>
    public class DiagnosticListener : DiagnosticSource, IObservable<KeyValuePair<string, object>>, IDisposable
    {
        private static readonly Lock s_allListenersSync = new Lock();
        private static readonly List<DiagnosticListener> s_allListeners = new List<DiagnosticListener>();
        private static readonly List<IObserver<DiagnosticListener>> s_allObservers = new List<IObserver<DiagnosticListener>>();

        private readonly Lock _sync = new Lock();
        private readonly List<Subscription> _subscriptions = new List<Subscription>();
        private bool _disposed;

        public DiagnosticListener(string name)
        {
            Name = name;
            using (s_allListenersSync.EnterScope())
            {
                s_allListeners.Add(this);
                if (s_allObservers.Count > 0)
                {
                    IObserver<DiagnosticListener>[] observers = s_allObservers.ToArray();
                    for (int i = 0; i < observers.Length; i++)
                        observers[i].OnNext(this);
                }
            }
        }

        public static IObservable<DiagnosticListener> AllListeners => AllListenersObservable.Instance;

        public string Name { get; }

        public override string ToString() => Name;

        public bool IsEnabled()
        {
            return IsEnabled(Name, null, null);
        }

        public override bool IsEnabled(string name)
        {
            return IsEnabled(name, null, null);
        }

        public override bool IsEnabled(string name, object arg1, object arg2 = null)
        {
            Subscription[] snapshot;
            using (_sync.EnterScope())
            {
                if (_disposed || _subscriptions.Count == 0) return false;
                snapshot = _subscriptions.ToArray();
            }
            for (int i = 0; i < snapshot.Length; i++)
            {
                Subscription sub = snapshot[i];
                if (sub.IsEnabled == null) return true;
                if (sub.IsEnabled(name, arg1, arg2)) return true;
            }
            return false;
        }

        public override void Write(string name, object value)
        {
            if (value == null) return;
            Subscription[] snapshot;
            using (_sync.EnterScope())
            {
                if (_disposed || _subscriptions.Count == 0) return;
                snapshot = _subscriptions.ToArray();
            }
            var pair = new KeyValuePair<string, object>(name, value);
            for (int i = 0; i < snapshot.Length; i++)
            {
                IObserver<KeyValuePair<string, object>> observer = snapshot[i].Observer;
                if (observer != null) observer.OnNext(pair);
            }
        }

        public override void OnActivityImport(Activity activity, object payload)
        {
            Subscription[] snapshot;
            using (_sync.EnterScope())
            {
                if (_disposed) return;
                snapshot = _subscriptions.ToArray();
            }
            for (int i = 0; i < snapshot.Length; i++)
            {
                Action<Activity, object> callback = snapshot[i].OnActivityImport;
                if (callback != null) callback(activity, payload);
            }
        }

        public override void OnActivityExport(Activity activity, object payload)
        {
            Subscription[] snapshot;
            using (_sync.EnterScope())
            {
                if (_disposed) return;
                snapshot = _subscriptions.ToArray();
            }
            for (int i = 0; i < snapshot.Length; i++)
            {
                Action<Activity, object> callback = snapshot[i].OnActivityExport;
                if (callback != null) callback(activity, payload);
            }
        }

        public virtual IDisposable Subscribe(IObserver<KeyValuePair<string, object>> observer)
        {
            return SubscribeCore(observer, null, null, null);
        }

        public virtual IDisposable Subscribe(IObserver<KeyValuePair<string, object>> observer, Predicate<string> isEnabled)
        {
            if (isEnabled == null) throw new ArgumentNullException("isEnabled");
            Func<string, object, object, bool> predicate = (name, arg1, arg2) => isEnabled(name);
            return SubscribeCore(observer, predicate, null, null);
        }

        public virtual IDisposable Subscribe(IObserver<KeyValuePair<string, object>> observer, Func<string, object, object, bool> isEnabled)
        {
            if (isEnabled == null) throw new ArgumentNullException("isEnabled");
            return SubscribeCore(observer, isEnabled, null, null);
        }

        public virtual IDisposable Subscribe(
            IObserver<KeyValuePair<string, object>> observer,
            Func<string, object, object, bool> isEnabled,
            Action<Activity, object> onActivityImport = null,
            Action<Activity, object> onActivityExport = null)
        {
            return SubscribeCore(observer, isEnabled, onActivityImport, onActivityExport);
        }

        private IDisposable SubscribeCore(
            IObserver<KeyValuePair<string, object>> observer,
            Func<string, object, object, bool> isEnabled,
            Action<Activity, object> onActivityImport,
            Action<Activity, object> onActivityExport)
        {
            if (observer == null) throw new ArgumentNullException("observer");
            var subscription = new Subscription(this, observer, isEnabled, onActivityImport, onActivityExport);
            using (_sync.EnterScope())
            {
                if (_disposed) return subscription;
                _subscriptions.Add(subscription);
            }
            return subscription;
        }

        private void Unsubscribe(Subscription subscription)
        {
            using (_sync.EnterScope())
            {
                _subscriptions.Remove(subscription);
            }
        }

        public virtual void Dispose()
        {
            using (_sync.EnterScope())
            {
                if (_disposed) return;
                _disposed = true;
                _subscriptions.Clear();
            }
            using (s_allListenersSync.EnterScope())
            {
                s_allListeners.Remove(this);
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly DiagnosticListener _owner;
            private bool _disposed;

            public Subscription(
                DiagnosticListener owner,
                IObserver<KeyValuePair<string, object>> observer,
                Func<string, object, object, bool> isEnabled,
                Action<Activity, object> onActivityImport,
                Action<Activity, object> onActivityExport)
            {
                _owner = owner;
                Observer = observer;
                IsEnabled = isEnabled;
                OnActivityImport = onActivityImport;
                OnActivityExport = onActivityExport;
            }

            public IObserver<KeyValuePair<string, object>> Observer { get; }
            public Func<string, object, object, bool> IsEnabled { get; }
            public Action<Activity, object> OnActivityImport { get; }
            public Action<Activity, object> OnActivityExport { get; }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _owner.Unsubscribe(this);
            }
        }

        private sealed class AllListenersObservable : IObservable<DiagnosticListener>
        {
            public static readonly AllListenersObservable Instance = new AllListenersObservable();

            public IDisposable Subscribe(IObserver<DiagnosticListener> observer)
            {
                if (observer == null) throw new ArgumentNullException("observer");
                DiagnosticListener[] existing;
                using (s_allListenersSync.EnterScope())
                {
                    s_allObservers.Add(observer);
                    existing = s_allListeners.ToArray();
                }
                for (int i = 0; i < existing.Length; i++)
                    observer.OnNext(existing[i]);
                return new AllListenersSubscription(observer);
            }

            private sealed class AllListenersSubscription : IDisposable
            {
                private readonly IObserver<DiagnosticListener> _observer;
                private bool _disposed;

                public AllListenersSubscription(IObserver<DiagnosticListener> observer)
                {
                    _observer = observer;
                }

                public void Dispose()
                {
                    if (_disposed) return;
                    _disposed = true;
                    using (s_allListenersSync.EnterScope())
                    {
                        s_allObservers.Remove(_observer);
                    }
                }
            }
        }
    }
}
