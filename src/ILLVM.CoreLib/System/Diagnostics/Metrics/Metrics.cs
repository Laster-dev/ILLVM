// Metrics.cs
#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace System.Diagnostics.Metrics
{
    /// <summary>Represents a callback invoked when an instrument records a measurement.</summary>
    public delegate void MeasurementCallback<T>(Instrument instrument, T measurement, ReadOnlySpan<KeyValuePair<string, object>> tags, object state);

    /// <summary>Options used to construct a <see cref="Meter"/>.</summary>
    public class MeterOptions
    {
        public MeterOptions(string name)
        {
            Name = name;
        }

        public string Name { get; set; }
        public string? Version { get; set; }
        public IEnumerable<KeyValuePair<string, object>>? Tags { get; set; }
        public object? Scope { get; set; }
        public string? TelemetrySchemaUrl { get; set; }
    }

    /// <summary>Factory abstraction for creating <see cref="Meter"/> instances.</summary>
    public interface IMeterFactory : IDisposable
    {
        Meter Create(MeterOptions options);
    }

    /// <summary>Extension methods for <see cref="IMeterFactory"/>.</summary>
    public static class MeterFactoryExtensions
    {
        public static Meter Create(this IMeterFactory meterFactory, string name, string? version = null, IEnumerable<KeyValuePair<string, object>>? tags = null)
        {
            if (meterFactory == null) throw new ArgumentNullException("meterFactory");
            var options = new MeterOptions(name);
            options.Version = version;
            options.Tags = tags;
            return meterFactory.Create(options);
        }
    }

    /// <summary>Advice metadata attached to an instrument.</summary>
    public class InstrumentAdvice<T>
    {
        public IReadOnlyList<T>? HistogramBucketBoundaries { get; set; }
    }

    internal sealed class InstrumentSubscription
    {
        public MeterListener Listener = null!;
        public object? State;
    }

    /// <summary>Base class of all metrics instruments.</summary>
    public abstract class Instrument
    {
        private readonly Meter _meter;
        private readonly string _name;
        private readonly string? _unit;
        private readonly string? _description;
        private readonly KeyValuePair<string, object>[] _tags;
        private readonly Lock _sync = new Lock();
        private List<InstrumentSubscription>? _subscriptions;

        internal Instrument(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags)
        {
            if (meter == null) throw new ArgumentNullException("meter");
            if (name == null) throw new ArgumentNullException("name");
            _meter = meter;
            _name = name;
            _unit = unit;
            _description = description;
            _tags = CopyTags(tags);
        }

        private static KeyValuePair<string, object>[] CopyTags(IEnumerable<KeyValuePair<string, object>>? tags)
        {
            if (tags == null) return Array.Empty<KeyValuePair<string, object>>();
            var list = new List<KeyValuePair<string, object>>();
            foreach (KeyValuePair<string, object> tag in tags) list.Add(tag);
            return list.ToArray();
        }

        public Meter Meter => _meter;
        public string Name => _name;
        public string? Description => _description;
        public string? Unit => _unit;
        public IEnumerable<KeyValuePair<string, object>> Tags => _tags;
        public virtual bool IsObservable => false;

        public bool Enabled
        {
            get
            {
                using (_sync.EnterScope())
                {
                    return _subscriptions != null && _subscriptions.Count > 0;
                }
            }
        }

        internal void Register()
        {
            _meter.TrackInstrument(this);
            InstrumentRegistry.RegisterInstrument(this);
        }

        internal virtual void CallObserve() { }

        internal void Subscribe(MeterListener listener, object? state)
        {
            using (_sync.EnterScope())
            {
                if (_subscriptions == null) _subscriptions = new List<InstrumentSubscription>();
                for (int i = 0; i < _subscriptions.Count; i++)
                {
                    if (_subscriptions[i].Listener == listener)
                    {
                        _subscriptions[i].State = state;
                        return;
                    }
                }
                var sub = new InstrumentSubscription();
                sub.Listener = listener;
                sub.State = state;
                _subscriptions.Add(sub);
            }
        }

        internal object? Unsubscribe(MeterListener listener)
        {
            using (_sync.EnterScope())
            {
                if (_subscriptions == null) return null;
                for (int i = 0; i < _subscriptions.Count; i++)
                {
                    if (_subscriptions[i].Listener == listener)
                    {
                        object? oldState = _subscriptions[i].State;
                        _subscriptions.RemoveAt(i);
                        return oldState;
                    }
                }
                return null;
            }
        }

        internal InstrumentSubscription[]? SnapshotSubscriptions()
        {
            using (_sync.EnterScope())
            {
                if (_subscriptions == null || _subscriptions.Count == 0) return null;
                return _subscriptions.ToArray();
            }
        }

        internal void NotifyMeterDisposed()
        {
            InstrumentSubscription[]? subscriptions;
            using (_sync.EnterScope())
            {
                subscriptions = _subscriptions == null || _subscriptions.Count == 0 ? null : _subscriptions.ToArray();
                _subscriptions = null;
            }
            if (subscriptions == null) return;
            for (int i = 0; i < subscriptions.Length; i++)
                subscriptions[i].Listener.NotifyCompleted(this, subscriptions[i].State);
        }
    }

    /// <summary>Base class of instruments that record values of type <typeparamref name="T"/>.</summary>
    public abstract class Instrument<T> : Instrument where T : struct
    {
        private readonly InstrumentAdvice<T>? _advice;

        internal Instrument(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, InstrumentAdvice<T>? advice = null)
            : base(meter, name, unit, description, tags)
        {
            _advice = advice;
        }

        public InstrumentAdvice<T>? Advice => _advice;

        internal void RecordMeasurement(T value, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            InstrumentSubscription[]? subscriptions = SnapshotSubscriptions();
            if (subscriptions == null) return;
            for (int i = 0; i < subscriptions.Length; i++)
                subscriptions[i].Listener.RecordMeasurement(this, value, tags, subscriptions[i].State);
        }
    }

    /// <summary>A counter instrument that supports non-negative increments.</summary>
    public sealed class Counter<T> : Instrument<T> where T : struct
    {
        internal Counter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags)
            : base(meter, name, unit, description, tags) { }

        public void Add(T delta) => RecordMeasurement(delta, ReadOnlySpan<KeyValuePair<string, object>>.Empty);

        public void Add(T delta, KeyValuePair<string, object> tag)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[1];
            tags[0] = tag;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[2];
            tags[0] = tag1;
            tags[1] = tag2;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2, KeyValuePair<string, object> tag3)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[3];
            tags[0] = tag1;
            tags[1] = tag2;
            tags[2] = tag3;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object>[] tags)
        {
            RecordMeasurement(delta, tags == null ? ReadOnlySpan<KeyValuePair<string, object>>.Empty : new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            RecordMeasurement(delta, tags);
        }

        public void Add(T delta, ref TagList tagList)
        {
            KeyValuePair<string, object>[] tags = TagList.ToArray(ref tagList);
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }
    }

    /// <summary>An instrument that records values that can go up or down.</summary>
    public sealed class UpDownCounter<T> : Instrument<T> where T : struct
    {
        internal UpDownCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags)
            : base(meter, name, unit, description, tags) { }

        public void Add(T delta) => RecordMeasurement(delta, ReadOnlySpan<KeyValuePair<string, object>>.Empty);

        public void Add(T delta, KeyValuePair<string, object> tag)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[1];
            tags[0] = tag;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[2];
            tags[0] = tag1;
            tags[1] = tag2;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2, KeyValuePair<string, object> tag3)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[3];
            tags[0] = tag1;
            tags[1] = tag2;
            tags[2] = tag3;
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, KeyValuePair<string, object>[] tags)
        {
            RecordMeasurement(delta, tags == null ? ReadOnlySpan<KeyValuePair<string, object>>.Empty : new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Add(T delta, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            RecordMeasurement(delta, tags);
        }

        public void Add(T delta, ref TagList tagList)
        {
            KeyValuePair<string, object>[] tags = TagList.ToArray(ref tagList);
            RecordMeasurement(delta, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }
    }

    /// <summary>An instrument that records histogram measurements.</summary>
    public sealed class Histogram<T> : Instrument<T> where T : struct
    {
        internal Histogram(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, InstrumentAdvice<T>? advice)
            : base(meter, name, unit, description, tags, advice) { }

        public void Record(T value) => RecordMeasurement(value, ReadOnlySpan<KeyValuePair<string, object>>.Empty);

        public void Record(T value, KeyValuePair<string, object> tag)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[1];
            tags[0] = tag;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[2];
            tags[0] = tag1;
            tags[1] = tag2;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2, KeyValuePair<string, object> tag3)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[3];
            tags[0] = tag1;
            tags[1] = tag2;
            tags[2] = tag3;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object>[] tags)
        {
            RecordMeasurement(value, tags == null ? ReadOnlySpan<KeyValuePair<string, object>>.Empty : new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            RecordMeasurement(value, tags);
        }

        public void Record(T value, ref TagList tagList)
        {
            KeyValuePair<string, object>[] tags = TagList.ToArray(ref tagList);
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }
    }

    /// <summary>An instrument that records instantaneous gauge values.</summary>
    public sealed class Gauge<T> : Instrument<T> where T : struct
    {
        internal Gauge(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags)
            : base(meter, name, unit, description, tags) { }

        public void Record(T value) => RecordMeasurement(value, ReadOnlySpan<KeyValuePair<string, object>>.Empty);

        public void Record(T value, KeyValuePair<string, object> tag)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[1];
            tags[0] = tag;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[2];
            tags[0] = tag1;
            tags[1] = tag2;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object> tag1, KeyValuePair<string, object> tag2, KeyValuePair<string, object> tag3)
        {
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[3];
            tags[0] = tag1;
            tags[1] = tag2;
            tags[2] = tag3;
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, KeyValuePair<string, object>[] tags)
        {
            RecordMeasurement(value, tags == null ? ReadOnlySpan<KeyValuePair<string, object>>.Empty : new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }

        public void Record(T value, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            RecordMeasurement(value, tags);
        }

        public void Record(T value, ref TagList tagList)
        {
            KeyValuePair<string, object>[] tags = TagList.ToArray(ref tagList);
            RecordMeasurement(value, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }
    }

    /// <summary>Base class of instruments that report measurements asynchronously via callbacks.</summary>
    public abstract class ObservableInstrument<T> : Instrument<T> where T : struct
    {
        private readonly Func<T>? _singleValue;
        private readonly Func<Measurement<T>>? _singleMeasurement;
        private readonly Func<IEnumerable<Measurement<T>>>? _multipleMeasurements;

        internal ObservableInstrument(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<T> observeValue)
            : base(meter, name, unit, description, tags)
        {
            _singleValue = observeValue;
        }

        internal ObservableInstrument(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<Measurement<T>> observeValue)
            : base(meter, name, unit, description, tags)
        {
            _singleMeasurement = observeValue;
        }

        internal ObservableInstrument(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<IEnumerable<Measurement<T>>> observeValues)
            : base(meter, name, unit, description, tags)
        {
            _multipleMeasurements = observeValues;
        }

        public override bool IsObservable => true;

        internal override void CallObserve()
        {
            if (!Enabled) return;
            if (_multipleMeasurements != null)
            {
                IEnumerable<Measurement<T>> values = _multipleMeasurements();
                if (values == null) return;
                foreach (Measurement<T> measurement in values)
                    RecordMeasurement(measurement.Value, measurement.Tags);
            }
            else if (_singleMeasurement != null)
            {
                Measurement<T> measurement = _singleMeasurement();
                RecordMeasurement(measurement.Value, measurement.Tags);
            }
            else if (_singleValue != null)
            {
                RecordMeasurement(_singleValue(), ReadOnlySpan<KeyValuePair<string, object>>.Empty);
            }
        }
    }

    /// <summary>An asynchronous counter of monotonically increasing values.</summary>
    public sealed class ObservableCounter<T> : ObservableInstrument<T> where T : struct
    {
        internal ObservableCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<T> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<Measurement<T>> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<IEnumerable<Measurement<T>>> observeValues)
            : base(meter, name, unit, description, tags, observeValues) { }
    }

    /// <summary>An asynchronous instrument that reports instantaneous values.</summary>
    public sealed class ObservableGauge<T> : ObservableInstrument<T> where T : struct
    {
        internal ObservableGauge(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<T> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableGauge(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<Measurement<T>> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableGauge(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<IEnumerable<Measurement<T>>> observeValues)
            : base(meter, name, unit, description, tags, observeValues) { }
    }

    /// <summary>An asynchronous instrument that records values that can increase or decrease.</summary>
    public sealed class ObservableUpDownCounter<T> : ObservableInstrument<T> where T : struct
    {
        internal ObservableUpDownCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<T> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableUpDownCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<Measurement<T>> observeValue)
            : base(meter, name, unit, description, tags, observeValue) { }

        internal ObservableUpDownCounter(Meter meter, string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags, Func<IEnumerable<Measurement<T>>> observeValues)
            : base(meter, name, unit, description, tags, observeValues) { }
    }

    /// <summary>A measurement with a value and tags.</summary>
    public readonly struct Measurement<T>
    {
        private readonly T _value;
        private readonly KeyValuePair<string, object>[]? _tags;

        public Measurement(T value)
        {
            _value = value;
            _tags = null;
        }

        public Measurement(T value, IEnumerable<KeyValuePair<string, object>> tags)
        {
            _value = value;
            if (tags == null)
            {
                _tags = null;
            }
            else
            {
                var list = new List<KeyValuePair<string, object>>();
                foreach (KeyValuePair<string, object> tag in tags) list.Add(tag);
                _tags = list.Count == 0 ? null : list.ToArray();
            }
        }

        public Measurement(T value, KeyValuePair<string, object>[] tags)
        {
            _value = value;
            _tags = tags == null || tags.Length == 0 ? null : tags;
        }

        public Measurement(T value, ReadOnlySpan<KeyValuePair<string, object>> tags)
        {
            _value = value;
            _tags = tags.Length == 0 ? null : tags.ToArray();
        }

        public Measurement(T value, ref TagList tags)
        {
            _value = value;
            KeyValuePair<string, object>[] array = TagList.ToArray(ref tags);
            _tags = array.Length == 0 ? null : array;
        }

        public T Value => _value;

        public ReadOnlySpan<KeyValuePair<string, object>> Tags
            => _tags == null ? ReadOnlySpan<KeyValuePair<string, object>>.Empty : new ReadOnlySpan<KeyValuePair<string, object>>(_tags);
    }

    /// <summary>Creates instruments and publishes them to <see cref="MeterListener"/> instances.</summary>
    public class Meter : IDisposable
    {
        private readonly string _name;
        private readonly string? _version;
        private readonly IEnumerable<KeyValuePair<string, object>>? _tags;
        private readonly object? _scope;
        private readonly string? _telemetrySchemaUrl;
        private readonly Lock _sync = new Lock();
        private readonly List<WeakReference<Instrument>> _instruments = new List<WeakReference<Instrument>>();
        private bool _disposed;

        public Meter(string name) : this(name, null) { }

        public Meter(string name, string? version) : this(name, version, null, null) { }

        public Meter(string name, string? version, IEnumerable<KeyValuePair<string, object>>? tags, object? scope = null)
        {
            if (name == null) throw new ArgumentNullException("name");
            _name = name;
            _version = version;
            _tags = tags;
            _scope = scope;
        }

        public Meter(MeterOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (options.Name == null) throw new ArgumentNullException("name");
            _name = options.Name;
            _version = options.Version;
            _tags = options.Tags;
            _scope = options.Scope;
            _telemetrySchemaUrl = options.TelemetrySchemaUrl;
        }

        public string Name => _name;
        public string? Version => _version;
        public IEnumerable<KeyValuePair<string, object>>? Tags => _tags;
        public object? Scope => _scope;
        public string? TelemetrySchemaUrl => _telemetrySchemaUrl;

        internal void TrackInstrument(Instrument instrument)
        {
            using (_sync.EnterScope())
            {
                if (_disposed) throw new ObjectDisposedException("Meter");
                _instruments.Add(new WeakReference<Instrument>(instrument));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException("Meter");
        }

        public Counter<T> CreateCounter<T>(string name, string? unit = null, string? description = null) where T : struct
            => CreateCounter<T>(name, unit, description, null);

        public Counter<T> CreateCounter<T>(string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            var counter = new Counter<T>(this, name, unit, description, tags);
            counter.Register();
            return counter;
        }

        public Gauge<T> CreateGauge<T>(string name) where T : struct
            => CreateGauge<T>(name, null, null, null);

        public Gauge<T> CreateGauge<T>(string name, string? unit = null, string? description = null, IEnumerable<KeyValuePair<string, object>>? tags = null) where T : struct
        {
            ThrowIfDisposed();
            var gauge = new Gauge<T>(this, name, unit, description, tags);
            gauge.Register();
            return gauge;
        }

        public Histogram<T> CreateHistogram<T>(string name) where T : struct
            => CreateHistogram<T>(name, null, null, null, null);

        public Histogram<T> CreateHistogram<T>(string name, string? unit, string? description) where T : struct
            => CreateHistogram<T>(name, unit, description, null, null);

        public Histogram<T> CreateHistogram<T>(string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
            => CreateHistogram<T>(name, unit, description, tags, null);

        public Histogram<T> CreateHistogram<T>(string name, string? unit = null, string? description = null, IEnumerable<KeyValuePair<string, object>>? tags = null, InstrumentAdvice<T>? advice = null) where T : struct
        {
            ThrowIfDisposed();
            var histogram = new Histogram<T>(this, name, unit, description, tags, advice);
            histogram.Register();
            return histogram;
        }

        public UpDownCounter<T> CreateUpDownCounter<T>(string name, string? unit = null, string? description = null) where T : struct
            => CreateUpDownCounter<T>(name, unit, description, null);

        public UpDownCounter<T> CreateUpDownCounter<T>(string name, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            var counter = new UpDownCounter<T>(this, name, unit, description, tags);
            counter.Register();
            return counter;
        }

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<T> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableCounter<T>(name, observeValue, unit, description, null);

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<T> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableCounter<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<Measurement<T>> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableCounter<T>(name, observeValue, unit, description, null);

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<Measurement<T>> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableCounter<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit = null, string? description = null) where T : struct
            => CreateObservableCounter<T>(name, observeValues, unit, description, null);

        public ObservableCounter<T> CreateObservableCounter<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValues == null) throw new ArgumentNullException("observeValues");
            var instrument = new ObservableCounter<T>(this, name, unit, description, tags, observeValues);
            instrument.Register();
            return instrument;
        }

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<T> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableGauge<T>(name, observeValue, unit, description, null);

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<T> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableGauge<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<Measurement<T>> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableGauge<T>(name, observeValue, unit, description, null);

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<Measurement<T>> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableGauge<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit = null, string? description = null) where T : struct
            => CreateObservableGauge<T>(name, observeValues, unit, description, null);

        public ObservableGauge<T> CreateObservableGauge<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValues == null) throw new ArgumentNullException("observeValues");
            var instrument = new ObservableGauge<T>(this, name, unit, description, tags, observeValues);
            instrument.Register();
            return instrument;
        }

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<T> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableUpDownCounter<T>(name, observeValue, unit, description, null);

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<T> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableUpDownCounter<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<Measurement<T>> observeValue, string? unit = null, string? description = null) where T : struct
            => CreateObservableUpDownCounter<T>(name, observeValue, unit, description, null);

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<Measurement<T>> observeValue, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValue == null) throw new ArgumentNullException("observeValue");
            var instrument = new ObservableUpDownCounter<T>(this, name, unit, description, tags, observeValue);
            instrument.Register();
            return instrument;
        }

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit = null, string? description = null) where T : struct
            => CreateObservableUpDownCounter<T>(name, observeValues, unit, description, null);

        public ObservableUpDownCounter<T> CreateObservableUpDownCounter<T>(string name, Func<IEnumerable<Measurement<T>>> observeValues, string? unit, string? description, IEnumerable<KeyValuePair<string, object>>? tags) where T : struct
        {
            ThrowIfDisposed();
            if (observeValues == null) throw new ArgumentNullException("observeValues");
            var instrument = new ObservableUpDownCounter<T>(this, name, unit, description, tags, observeValues);
            instrument.Register();
            return instrument;
        }

        public void Dispose()
        {
            using (_sync.EnterScope())
            {
                if (_disposed) return;
                _disposed = true;
                for (int i = 0; i < _instruments.Count; i++)
                {
                    if (_instruments[i].TryGetTarget(out Instrument instrument))
                        instrument.NotifyMeterDisposed();
                }
                _instruments.Clear();
            }
        }
    }

    /// <summary>Global registry of instruments and listeners.</summary>
    internal static class InstrumentRegistry
    {
        private static readonly Lock s_sync = new Lock();
        private static readonly List<WeakReference<Instrument>> s_instruments = new List<WeakReference<Instrument>>();
        private static readonly List<WeakReference<MeterListener>> s_listeners = new List<WeakReference<MeterListener>>();

        public static void RegisterInstrument(Instrument instrument)
        {
            MeterListener[]? listeners = null;
            using (s_sync.EnterScope())
            {
                PruneInstrumentsLocked();
                s_instruments.Add(new WeakReference<Instrument>(instrument));
                listeners = CollectListenersLocked();
            }
            if (listeners != null)
                for (int i = 0; i < listeners.Length; i++)
                    listeners[i].OnInstrumentCreated(instrument);
        }

        public static void RegisterListener(MeterListener listener)
        {
            Instrument[]? instruments = null;
            using (s_sync.EnterScope())
            {
                PruneListenersLocked();
                s_listeners.Add(new WeakReference<MeterListener>(listener));
                instruments = CollectInstrumentsLocked();
            }
            if (instruments != null)
                for (int i = 0; i < instruments.Length; i++)
                    listener.OnInstrumentCreated(instruments[i]);
        }

        public static void UnregisterListener(MeterListener listener)
        {
            using (s_sync.EnterScope())
            {
                for (int i = s_listeners.Count - 1; i >= 0; i--)
                {
                    if (s_listeners[i].TryGetTarget(out MeterListener existing) && existing == listener ||
                        !s_listeners[i].TryGetTarget(out _))
                    {
                        s_listeners.RemoveAt(i);
                    }
                }
            }
        }

        public static Instrument[] CollectInstruments()
        {
            using (s_sync.EnterScope())
            {
                return CollectInstrumentsLocked();
            }
        }

        private static Instrument[] CollectInstrumentsLocked()
        {
            PruneInstrumentsLocked();
            var list = new List<Instrument>();
            for (int i = 0; i < s_instruments.Count; i++)
            {
                if (s_instruments[i].TryGetTarget(out Instrument instrument))
                    list.Add(instrument);
            }
            return list.ToArray();
        }

        private static MeterListener[] CollectListenersLocked()
        {
            PruneListenersLocked();
            var list = new List<MeterListener>();
            for (int i = 0; i < s_listeners.Count; i++)
            {
                if (s_listeners[i].TryGetTarget(out MeterListener listener))
                    list.Add(listener);
            }
            return list.ToArray();
        }

        private static void PruneInstrumentsLocked()
        {
            for (int i = s_instruments.Count - 1; i >= 0; i--)
            {
                if (!s_instruments[i].TryGetTarget(out _)) s_instruments.RemoveAt(i);
            }
        }

        private static void PruneListenersLocked()
        {
            for (int i = s_listeners.Count - 1; i >= 0; i--)
            {
                if (!s_listeners[i].TryGetTarget(out _)) s_listeners.RemoveAt(i);
            }
        }
    }

    /// <summary>Listens for instrument creation, measurement recording and observable callbacks.</summary>
    public class MeterListener : IDisposable
    {
        private sealed class EnabledEntry
        {
            public Instrument Instrument = null!;
            public object? State;
        }

        private readonly Lock _sync = new Lock();
        private readonly List<EnabledEntry> _enabled = new List<EnabledEntry>();
        private readonly List<object> _callbacks = new List<object>();
        private bool _started;
        private bool _disposed;

        public Action<Instrument, MeterListener>? InstrumentPublished { get; set; }
        public Action<Instrument, object>? MeasurementsCompleted { get; set; }

        public void EnableMeasurementEvents(Instrument instrument, object? state = null)
        {
            if (instrument == null) throw new ArgumentNullException("instrument");
            using (_sync.EnterScope())
            {
                if (_disposed) throw new ObjectDisposedException("MeterListener");
                bool found = false;
                for (int i = 0; i < _enabled.Count; i++)
                {
                    if (_enabled[i].Instrument == instrument)
                    {
                        _enabled[i].State = state;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    var entry = new EnabledEntry();
                    entry.Instrument = instrument;
                    entry.State = state;
                    _enabled.Add(entry);
                }
            }
            instrument.Subscribe(this, state);
        }

        public object? DisableMeasurementEvents(Instrument instrument)
        {
            if (instrument == null) throw new ArgumentNullException("instrument");
            bool removed = false;
            object? state = null;
            using (_sync.EnterScope())
            {
                for (int i = 0; i < _enabled.Count; i++)
                {
                    if (_enabled[i].Instrument == instrument)
                    {
                        state = _enabled[i].State;
                        _enabled.RemoveAt(i);
                        removed = true;
                        break;
                    }
                }
            }
            if (!removed) return null;
            instrument.Unsubscribe(this);
            MeasurementsCompleted?.Invoke(instrument, state!);
            return state;
        }

        public void SetMeasurementEventCallback<T>(MeasurementCallback<T> measurementCallback)
        {
            if (measurementCallback == null) throw new ArgumentNullException("measurementCallback");
            using (_sync.EnterScope())
            {
                for (int i = 0; i < _callbacks.Count; i++)
                {
                    if (_callbacks[i] is MeasurementCallback<T>)
                    {
                        _callbacks[i] = measurementCallback;
                        return;
                    }
                }
                _callbacks.Add(measurementCallback);
            }
        }

        public void Start()
        {
            using (_sync.EnterScope())
            {
                if (_disposed) throw new ObjectDisposedException("MeterListener");
                if (_started) return;
                _started = true;
            }
            InstrumentRegistry.RegisterListener(this);
        }

        public void RecordObservableInstruments()
        {
            Instrument[] instruments = InstrumentRegistry.CollectInstruments();
            for (int i = 0; i < instruments.Length; i++)
            {
                Instrument instrument = instruments[i];
                if (instrument.IsObservable && instrument.Enabled)
                    instrument.CallObserve();
            }
        }

        public void Dispose()
        {
            EnabledEntry[]? entries = null;
            using (_sync.EnterScope())
            {
                if (_disposed) return;
                _disposed = true;
                entries = _enabled.Count == 0 ? null : _enabled.ToArray();
                _enabled.Clear();
                _callbacks.Clear();
            }
            InstrumentRegistry.UnregisterListener(this);
            if (entries != null)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    entries[i].Instrument.Unsubscribe(this);
                    MeasurementsCompleted?.Invoke(entries[i].Instrument, entries[i].State!);
                }
            }
        }

        internal void OnInstrumentCreated(Instrument instrument)
        {
            using (_sync.EnterScope())
            {
                if (!_started || _disposed) return;
            }
            Action<Instrument, MeterListener>? callback = InstrumentPublished;
            if (callback != null) callback(instrument, this);
        }

        internal void NotifyCompleted(Instrument instrument, object? state)
        {
            MeasurementsCompleted?.Invoke(instrument, state!);
        }

        internal void RecordMeasurement<T>(Instrument instrument, T value, ReadOnlySpan<KeyValuePair<string, object>> tags, object? state)
        {
            MeasurementCallback<T>? callback = null;
            using (_sync.EnterScope())
            {
                for (int i = 0; i < _callbacks.Count; i++)
                {
                    if (_callbacks[i] is MeasurementCallback<T> typed)
                    {
                        callback = typed;
                        break;
                    }
                }
            }
            if (callback != null) callback(instrument, value, tags, state!);
        }
    }
}
