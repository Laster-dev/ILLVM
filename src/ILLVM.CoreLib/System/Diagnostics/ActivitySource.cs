using System.Collections.Generic;
using System.Threading;

namespace System.Diagnostics
{
    public enum ActivitySamplingResult
    {
        None = 0,
        PropagationData = 1,
        AllData = 2,
        AllDataAndRecorded = 3
    }

    public delegate ActivitySamplingResult SampleActivity<T>(ref ActivityCreationOptions<T> options);

    public delegate void ExceptionRecorder(Activity activity, Exception exception, ref TagList tags);

    /// <summary>Creation options passed to ActivityListener sampling callbacks (aligned with .NET 11).</summary>
    public struct ActivityCreationOptions<T>
    {
        private ActivityTagsCollection _samplingTags;

        internal ActivityCreationOptions(
            ActivitySource source,
            string name,
            T parent,
            ActivityKind kind,
            IEnumerable<KeyValuePair<string, object>> tags,
            IEnumerable<ActivityLink> links,
            ActivityTraceId traceId,
            ActivityTagsCollection samplingTags,
            string traceState)
        {
            Source = source;
            Name = name;
            Parent = parent;
            Kind = kind;
            Tags = tags;
            Links = links;
            TraceId = traceId;
            _samplingTags = samplingTags;
            TraceState = traceState;
        }

        public ActivitySource Source { get; }
        public string Name { get; }
        public ActivityKind Kind { get; }
        public T Parent { get; }
        public IEnumerable<KeyValuePair<string, object>> Tags { get; }
        public IEnumerable<ActivityLink> Links { get; }
        public ActivityTraceId TraceId { get; }
        public string TraceState { get; init; }

        public ActivityTagsCollection SamplingTags
        {
            get
            {
                if (_samplingTags == null) _samplingTags = new ActivityTagsCollection();
                return _samplingTags;
            }
        }
    }

    public sealed class ActivitySourceOptions
    {
        public ActivitySourceOptions(string name)
        {
            if (name == null) throw new ArgumentNullException("name");
            Name = name;
        }

        public string Name { get; set; }
        public string Version { get; set; }
        public IEnumerable<KeyValuePair<string, object>> Tags { get; set; }
        public object Scope { get; set; }
        public string TelemetrySchemaUrl { get; set; }
    }

    /// <summary>Factory abstraction for creating ActivitySource instances (aligned with .NET 11 ActivitySourceFactory).</summary>
    public abstract class ActivitySourceFactory : IDisposable
    {
        protected ActivitySourceFactory() { }

        public ActivitySource Create(ActivitySourceOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            return CreateCore(options);
        }

        public ActivitySource Create(string name, string version = "", IEnumerable<KeyValuePair<string, object>> tags = null)
        {
            var options = new ActivitySourceOptions(name);
            options.Version = version;
            options.Tags = tags;
            return CreateCore(options);
        }

        protected abstract ActivitySource CreateCore(ActivitySourceOptions options);

        public virtual void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool disposing) { }
    }

    /// <summary>Global registry of ActivityListener instances (thread-safe, ARC-friendly).</summary>
    internal static class ActivityListenerRegistry
    {
        private static readonly Lock s_sync = new Lock();
        private static readonly List<ActivityListener> s_listeners = new List<ActivityListener>();

        public static void Add(ActivityListener listener)
        {
            using (s_sync.EnterScope())
            {
                if (!s_listeners.Contains(listener)) s_listeners.Add(listener);
            }
        }

        public static void Remove(ActivityListener listener)
        {
            using (s_sync.EnterScope())
            {
                s_listeners.Remove(listener);
            }
        }

        private static bool IsListenerActive(ActivityListener listener)
        {
            return listener != null
                && !listener.IsDisposed
                && listener.ShouldListenTo != null
                && (listener.ActivityStarted != null
                    || listener.ActivityStopped != null
                    || listener.Sample != null
                    || listener.SampleUsingParentId != null);
        }

        public static ActivityListener[] SnapshotAllActive()
        {
            using (s_sync.EnterScope())
            {
                var active = new List<ActivityListener>();
                for (int i = 0; i < s_listeners.Count; i++)
                {
                    if (IsListenerActive(s_listeners[i])) active.Add(s_listeners[i]);
                }
                return active.ToArray();
            }
        }

        public static ActivityListener[] SnapshotMatching(ActivitySource source)
        {
            ActivityListener[] all = SnapshotAllActive();
            var matched = new List<ActivityListener>();
            for (int i = 0; i < all.Length; i++)
            {
                Func<ActivitySource, bool> predicate = all[i].ShouldListenTo;
                if (predicate != null && predicate(source)) matched.Add(all[i]);
            }
            return matched.ToArray();
        }

        public static ActivityListener[] SnapshotForSource(ActivitySource source)
        {
            if (source == null) return Array.Empty<ActivityListener>();
            return SnapshotMatching(source);
        }

        public static bool HasListeners(ActivitySource source)
        {
            if (source == null) return false;
            ActivityListener[] all = SnapshotAllActive();
            for (int i = 0; i < all.Length; i++)
            {
                Func<ActivitySource, bool> predicate = all[i].ShouldListenTo;
                if (predicate != null && predicate(source)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// 分布式追踪活动源（对齐 .NET 11 System.Diagnostics.ActivitySource，支持 ActivityListener 监听与采样）。
    /// </summary>
    public sealed class ActivitySource : IDisposable
    {
        private static readonly KeyValuePair<string, object>[] s_emptyTags = Array.Empty<KeyValuePair<string, object>>();

        private bool _disposed;

        public ActivitySource(string name)
            : this(name, string.Empty, null) { }

        public ActivitySource(string name, string version)
            : this(name, version, null) { }

        public ActivitySource(string name, string version, IEnumerable<KeyValuePair<string, object>> tags)
            : this(name, version, tags, null, null) { }

        public ActivitySource(ActivitySourceOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (options.Name == null) throw new ArgumentNullException("options");
            Name = options.Name;
            Version = options.Version ?? string.Empty;
            Tags = Snapshot(options.Tags);
            Scope = options.Scope;
            TelemetrySchemaUrl = options.TelemetrySchemaUrl;
        }

        private ActivitySource(string name, string version, IEnumerable<KeyValuePair<string, object>> tags, object scope, string telemetrySchemaUrl)
        {
            if (name == null) throw new ArgumentNullException("name");
            Name = name;
            Version = version ?? string.Empty;
            Tags = Snapshot(tags);
            Scope = scope;
            TelemetrySchemaUrl = telemetrySchemaUrl;
        }

        public string Name { get; }
        public string Version { get; }
        public IEnumerable<KeyValuePair<string, object>> Tags { get; }
        public object Scope { get; }
        public string TelemetrySchemaUrl { get; }

        public static void AddActivityListener(ActivityListener listener)
        {
            if (listener == null) throw new ArgumentNullException("listener");
            ActivityListenerRegistry.Add(listener);
        }

        public bool HasListeners()
        {
            if (_disposed) return false;
            return ActivityListenerRegistry.HasListeners(this);
        }

        public Activity CreateActivity(string name, ActivityKind kind)
            => CreateActivityCore(name, kind, false, default, false, null, null, null, ActivityIdFormat.Unknown, default, false);

        public Activity CreateActivity(string name, ActivityKind kind, ActivityContext parentContext, IEnumerable<KeyValuePair<string, object>> tags = null, IEnumerable<ActivityLink> links = null, ActivityIdFormat idFormat = ActivityIdFormat.Unknown)
            => CreateActivityCore(name, kind, true, parentContext, false, null, tags, links, idFormat, default, false);

        public Activity CreateActivity(string name, ActivityKind kind, string parentId, IEnumerable<KeyValuePair<string, object>> tags = null, IEnumerable<ActivityLink> links = null, ActivityIdFormat idFormat = ActivityIdFormat.Unknown)
            => CreateActivityCore(name, kind, false, default, true, parentId, tags, links, idFormat, default, false);

        public Activity StartActivity(string name = "", ActivityKind kind = ActivityKind.Internal)
            => CreateActivityCore(name, kind, false, default, false, null, null, null, ActivityIdFormat.Unknown, default, true);

        public Activity StartActivity(string name, ActivityKind kind, ActivityContext parentContext, IEnumerable<KeyValuePair<string, object>> tags = null, IEnumerable<ActivityLink> links = null, DateTimeOffset startTime = default)
            => CreateActivityCore(name, kind, true, parentContext, false, null, tags, links, ActivityIdFormat.Unknown, startTime, true);

        public Activity StartActivity(string name, ActivityKind kind, string parentId, IEnumerable<KeyValuePair<string, object>> tags = null, IEnumerable<ActivityLink> links = null, DateTimeOffset startTime = default)
            => CreateActivityCore(name, kind, false, default, true, parentId, tags, links, ActivityIdFormat.Unknown, startTime, true);

        public Activity StartActivity(ActivityKind kind, ActivityContext parentContext = default, IEnumerable<KeyValuePair<string, object>> tags = null, IEnumerable<ActivityLink> links = null, DateTimeOffset startTime = default, string name = "")
            => CreateActivityCore(name, kind, true, parentContext, false, null, tags, links, ActivityIdFormat.Unknown, startTime, true);

        public void Dispose()
        {
            _disposed = true;
        }

        internal void NotifyActivityStopped(Activity activity)
        {
            if (_disposed) return;
            ActivityListener[] listeners = ActivityListenerRegistry.SnapshotMatching(this);
            for (int i = 0; i < listeners.Length; i++)
            {
                Action<Activity> callback = listeners[i].ActivityStopped;
                if (callback != null) callback(activity);
            }
        }

        private static KeyValuePair<string, object>[] Snapshot(IEnumerable<KeyValuePair<string, object>> tags)
        {
            if (tags == null) return s_emptyTags;
            var list = new List<KeyValuePair<string, object>>();
            foreach (KeyValuePair<string, object> pair in tags) list.Add(pair);
            return list.Count == 0 ? s_emptyTags : list.ToArray();
        }

        private static ActivitySamplingResult Combine(ActivitySamplingResult current, ActivitySamplingResult next)
            => (int)next > (int)current ? next : current;

        private static ActivityTraceId GenerateTraceId()
        {
            Func<ActivityTraceId> generator = Activity.TraceIdGenerator;
            return generator != null ? generator() : ActivityTraceId.CreateRandom();
        }

        private Activity CreateActivityCore(
            string name,
            ActivityKind kind,
            bool useExplicitContext,
            ActivityContext parentContext,
            bool useExplicitParentId,
            string parentId,
            IEnumerable<KeyValuePair<string, object>> tags,
            IEnumerable<ActivityLink> links,
            ActivityIdFormat idFormat,
            DateTimeOffset startTime,
            bool startIt)
        {
            if (_disposed) return null;
            ActivityListener[] listeners = ActivityListenerRegistry.SnapshotMatching(this);
            if (listeners.Length == 0) return null;

            KeyValuePair<string, object>[] tagArray = Snapshot(tags);
            ActivityLink[] linkArray = SnapshotLinks(links);
            IEnumerable<KeyValuePair<string, object>> tagsForOptions = tagArray.Length > 0 ? tagArray : null;
            IEnumerable<ActivityLink> linksForOptions = linkArray.Length > 0 ? linkArray : null;

            ActivityTagsCollection samplingTags = new ActivityTagsCollection();
            ActivitySamplingResult result = ActivitySamplingResult.None;
            string traceState = null;
            ActivityTraceId traceId = default;
            bool randomized = false;
            Activity current = Activity.Current;
            ActivityContext effectiveParent = default;
            bool useCurrentParent = false;

            if (useExplicitParentId)
            {
                traceId = GenerateTraceId();
                randomized = true;
                var options = new ActivityCreationOptions<string>(this, name, parentId, kind, tagsForOptions, linksForOptions, traceId, samplingTags, traceState);
                for (int i = 0; i < listeners.Length; i++)
                {
                    ActivityListener listener = listeners[i];
                    if (listener.SampleUsingParentId != null)
                    {
                        result = Combine(result, listener.SampleUsingParentId(ref options));
                    }
                    else if (listener.Sample != null)
                    {
                        var ctxOptions = new ActivityCreationOptions<ActivityContext>(this, name, default, kind, tagsForOptions, linksForOptions, traceId, samplingTags, traceState);
                        result = Combine(result, listener.Sample(ref ctxOptions));
                        if (ctxOptions.TraceState != null) traceState = ctxOptions.TraceState;
                    }
                }
                if (options.TraceState != null) traceState = options.TraceState;
                traceId = options.TraceId;
            }
            else
            {
                if (useExplicitContext)
                {
                    effectiveParent = parentContext;
                }
                else if (current != null)
                {
                    effectiveParent = current.Context;
                    useCurrentParent = true;
                }

                if (effectiveParent.TraceId != default)
                {
                    traceId = effectiveParent.TraceId;
                    randomized = false;
                }
                else
                {
                    traceId = GenerateTraceId();
                    randomized = true;
                }

                var options = new ActivityCreationOptions<ActivityContext>(this, name, effectiveParent, kind, tagsForOptions, linksForOptions, traceId, samplingTags, traceState);
                for (int i = 0; i < listeners.Length; i++)
                {
                    ActivityListener listener = listeners[i];
                    if (listener.Sample != null)
                    {
                        result = Combine(result, listener.Sample(ref options));
                    }
                    else if (listener.SampleUsingParentId != null)
                    {
                        string parentText = effectiveParent.TraceId != default
                            ? FormatTraceParent(effectiveParent)
                            : (useCurrentParent && current != null ? current.Id : null);
                        var strOptions = new ActivityCreationOptions<string>(this, name, parentText, kind, tagsForOptions, linksForOptions, traceId, samplingTags, traceState);
                        result = Combine(result, listener.SampleUsingParentId(ref strOptions));
                        if (strOptions.TraceState != null) traceState = strOptions.TraceState;
                    }
                }
                if (options.TraceState != null) traceState = options.TraceState;
                traceId = options.TraceId;
            }

            if (result == ActivitySamplingResult.None) return null;

            bool allData = result == ActivitySamplingResult.AllData || result == ActivitySamplingResult.AllDataAndRecorded;
            bool recorded = result == ActivitySamplingResult.AllDataAndRecorded;

            Activity activity = new Activity(name, true);
            activity.Kind = kind;
            activity.Source = this;
            activity.SetAllDataRequestedInternal(allData);
            activity.SetSamplingOutcome(allData, recorded);
            if (idFormat != ActivityIdFormat.Unknown) activity.SetIdFormat(idFormat);
            if (traceState != null) activity.TraceStateString = traceState;

            if (useExplicitParentId)
            {
                activity.ConfigureParentId(parentId);
            }
            else if (useExplicitContext || useCurrentParent)
            {
                bool hasParent = effectiveParent.TraceId != default;
                activity.ConfigureParentContext(effectiveParent, hasParent);
                if (hasParent)
                {
                    if (effectiveParent.TraceState != null && traceState == null)
                        activity.TraceStateString = effectiveParent.TraceState;
                    if (randomized) activity.ApplySamplingTrace(traceId, true);
                }
                else
                {
                    if (traceState != null) activity.TraceStateString = traceState;
                    activity.ApplySamplingTrace(traceId, true);
                }
            }

            for (int i = 0; i < tagArray.Length; i++)
                activity.AddTag(tagArray[i].Key, tagArray[i].Value);
            if (samplingTags.Count > 0)
            {
                foreach (KeyValuePair<string, object> pair in samplingTags)
                    activity.AddTag(pair.Key, pair.Value);
            }
            for (int i = 0; i < linkArray.Length; i++)
                activity.AddLink(linkArray[i]);

            if (startTime != default) activity.SetStartTime(startTime.UtcDateTime);

            if (startIt)
            {
                activity.Start();
                for (int i = 0; i < listeners.Length; i++)
                {
                    Action<Activity> callback = listeners[i].ActivityStarted;
                    if (callback != null) callback(activity);
                }
            }
            else
            {
                Activity.Current = activity;
            }
            return activity;
        }

        private static ActivityLink[] SnapshotLinks(IEnumerable<ActivityLink> links)
        {
            if (links == null) return Array.Empty<ActivityLink>();
            var list = new List<ActivityLink>();
            foreach (ActivityLink link in links) list.Add(link);
            return list.Count == 0 ? Array.Empty<ActivityLink>() : list.ToArray();
        }

        private static string FormatTraceParent(ActivityContext context)
        {
            int flags = (int)context.TraceFlags & 0xFF;
            return "00-" + context.TraceId.ToHexString() + "-" + context.SpanId.ToHexString() + "-"
                + ActivityHexHelper.ToLowerHexChar(flags >> 4) + ActivityHexHelper.ToLowerHexChar(flags);
        }
    }

    /// <summary>
    /// Listener that receives Activity lifecycle and sampling callbacks (aligned with .NET 11 ActivityListener).
    /// </summary>
    public sealed class ActivityListener : IDisposable
    {
        private bool _disposed;

        public ActivityListener() { }

        public Action<Activity> ActivityStarted { get; set; }
        public Action<Activity> ActivityStopped { get; set; }
        public ExceptionRecorder ExceptionRecorder { get; set; }
        public Func<ActivitySource, bool> ShouldListenTo { get; set; }
        public SampleActivity<string> SampleUsingParentId { get; set; }
        public SampleActivity<ActivityContext> Sample { get; set; }

        internal bool IsDisposed => _disposed;

        public void RefreshSources()
        {
            // HasListeners evaluates ShouldListenTo dynamically, so no cached state needs rebuilding.
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ActivityListenerRegistry.Remove(this);
        }
    }
}
