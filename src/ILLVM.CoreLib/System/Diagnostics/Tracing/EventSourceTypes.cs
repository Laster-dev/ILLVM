using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace System
{
    public interface IServiceProvider
    {
        object GetService(Type serviceType);
    }
}

namespace System.Windows.Input
{
    public interface ICommand
    {
        event EventHandler CanExecuteChanged;
        bool CanExecute(object parameter);
        void Execute(object parameter);
    }
}

namespace System.Threading
{
    public interface IThreadPoolWorkItem
    {
        void Execute();
    }
}

namespace System.Reflection.Metadata
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class MetadataUpdateHandlerAttribute : Attribute
    {
        public MetadataUpdateHandlerAttribute(Type handlerType) { HandlerType = handlerType; }
        public Type HandlerType { get; }
    }
}

namespace System.Diagnostics.Tracing
{
    public enum EventLevel
    {
        LogAlways = 0,
        Critical = 1,
        Error = 2,
        Warning = 3,
        Informational = 4,
        Verbose = 5
    }

    [Flags]
    public enum EventKeywords : long
    {
        None = 0,
        All = -1
    }

    public enum EventCommand
    {
        Update = 0,
        SendManifest = -1,
        Enable = -2,
        Disable = -3
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class EventSourceAttribute : Attribute
    {
        public string Name { get; set; }
        public string Guid { get; set; }
        public string LocalizationResources { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class EventAttribute : Attribute
    {
        public EventAttribute(int eventId) { EventId = eventId; }
        public int EventId { get; }
        public EventLevel Level { get; set; } = EventLevel.Informational;
        public EventKeywords Keywords { get; set; }
        public string Message { get; set; }
        public byte Version { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class NonEventAttribute : Attribute { }

    public class EventWrittenEventArgs : EventArgs
    {
        public int EventId { get; internal set; }
        public string EventName { get; internal set; }
        public EventSource EventSource { get; internal set; }
        public EventLevel Level { get; internal set; }
        public EventKeywords Keywords { get; internal set; }
        public string Message { get; internal set; }
        public ReadOnlyCollection<object> Payload { get; internal set; }
        public ReadOnlyCollection<string> PayloadNames { get; internal set; }
        public DateTime TimeStamp { get; internal set; }
        public Guid ActivityId { get; internal set; }
        public Guid RelatedActivityId { get; internal set; }
        public string Channel { get; internal set; }
    }

    public class EventSource : IDisposable
    {
        public EventSource() { Name = GetType().Name; }
        public EventSource(string eventSourceName) { Name = eventSourceName ?? string.Empty; }
        protected EventSource(bool throwOnEventWriteErrors) : this() { }

        public string Name { get; }
        public Guid Guid { get; }
        public bool IsEnabled() => false;
        public bool IsEnabled(EventLevel level, EventKeywords keywords) => false;

        protected void WriteEvent(int eventId) { }
        protected void WriteEvent(int eventId, int arg1) { }
        protected void WriteEvent(int eventId, int arg1, int arg2) { }
        protected void WriteEvent(int eventId, int arg1, int arg2, int arg3) { }
        protected void WriteEvent(int eventId, long arg1) { }
        protected void WriteEvent(int eventId, long arg1, long arg2) { }
        protected void WriteEvent(int eventId, long arg1, long arg2, long arg3) { }
        protected void WriteEvent(int eventId, string arg1) { }
        protected void WriteEvent(int eventId, string arg1, string arg2) { }
        protected void WriteEvent(int eventId, string arg1, string arg2, string arg3) { }
        protected void WriteEvent(int eventId, string arg1, int arg2) { }
        protected void WriteEvent(int eventId, string arg1, int arg2, int arg3) { }
        protected void WriteEvent(int eventId, string arg1, long arg2) { }
        protected void WriteEvent(int eventId, long arg1, string arg2) { }
        protected void WriteEvent(int eventId, params object[] args) { }
        protected virtual void Dispose(bool disposing) { }
        public void Dispose() => Dispose(true);
    }

    public abstract class EventListener : IDisposable
    {
#pragma warning disable CS0067
        public event EventHandler<EventWrittenEventArgs> EventWritten;
#pragma warning restore CS0067
        public void EnableEvents(EventSource eventSource, EventLevel level) { }
        public void EnableEvents(EventSource eventSource, EventLevel level, EventKeywords matchAnyKeyword) { }
        public void EnableEvents(EventSource eventSource, EventLevel level, EventKeywords matchAnyKeyword, IDictionary<string, string> arguments) { }
        public void DisableEvents(EventSource eventSource) { }
        protected internal virtual void OnEventSourceCreated(EventSource eventSource) { }
        protected internal virtual void OnEventWritten(EventWrittenEventArgs eventData) => EventWritten?.Invoke(this, eventData);
        public virtual void Dispose() { }
    }
}
