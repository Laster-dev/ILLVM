using System.Runtime.InteropServices;
using System.Runtime.Serialization;

namespace System
{
    /// <summary>
    /// 标准 .NET 泛型弱引用（在 ILLVM 中基于内联 ARC weak_count 实现，用于打破循环引用）。
    /// </summary>
    public sealed class WeakReference<T> : IDisposable, ISerializable where T : class
    {
        private IntPtr _target;

        public WeakReference(T target)
        {
            _target = System.Runtime.CompilerServices.WeakRefHelpers.RetainWeak(target);
        }

        public WeakReference(T target, bool trackResurrection) : this(target)
        {
        }

        /// <summary>尝试获取目标对象的强引用；若目标已销毁则返回 false 且 target 为 null。</summary>
        public bool TryGetTarget(out T target)
        {
            target = (T)System.Runtime.CompilerServices.WeakRefHelpers.LoadWeak(_target);
            return target != null;
        }

        /// <summary>替换弱引用指向的目标对象。</summary>
        public void SetTarget(T target)
        {
            IntPtr old = _target;
            _target = System.Runtime.CompilerServices.WeakRefHelpers.RetainWeak(target);
            System.Runtime.CompilerServices.WeakRefHelpers.ReleaseWeak(old);
        }

        /// <summary>释放弱引用计数（ARC 销毁 WeakReference&lt;T&gt; 时由确定性终结器自动调用）。</summary>
        ~WeakReference() => Dispose();

        public void Dispose()
        {
            System.Runtime.CompilerServices.WeakRefHelpers.ReleaseWeak(_target);
            _target = default(IntPtr);
        }

        public void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info == null) throw new ArgumentNullException("info");
            TryGetTarget(out T target);
            info.AddValue("TrackedObject", target);
            info.AddValue("TrackResurrection", false);
        }
    }

    public class WeakReference : IDisposable, ISerializable
    {
        private IntPtr _target;

        public WeakReference(object target)
        {
            _target = System.Runtime.CompilerServices.WeakRefHelpers.RetainWeak(target);
        }

        public WeakReference(object target, bool trackResurrection) : this(target) { }

        public virtual bool IsAlive => Target != null;
        public virtual bool TrackResurrection => false;

        public virtual object Target
        {
            get => System.Runtime.CompilerServices.WeakRefHelpers.LoadWeak(_target);
            set
            {
                IntPtr old = _target;
                _target = System.Runtime.CompilerServices.WeakRefHelpers.RetainWeak(value);
                System.Runtime.CompilerServices.WeakRefHelpers.ReleaseWeak(old);
            }
        }

        ~WeakReference() => Dispose();

        public void Dispose()
        {
            System.Runtime.CompilerServices.WeakRefHelpers.ReleaseWeak(_target);
            _target = default(IntPtr);
        }

        public virtual void GetObjectData(SerializationInfo info, StreamingContext context)
        {
            if (info == null) throw new ArgumentNullException("info");
            info.AddValue("TrackedObject", Target);
            info.AddValue("TrackResurrection", false);
        }
    }
}

namespace System.Runtime.CompilerServices
{
    using System;
    using System.Runtime.InteropServices;

    internal static class WeakRefHelpers
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_arc_weak_retain_ptr")]
        public static extern IntPtr RetainWeak(object obj);

        [DllImport("illvm_runtime", EntryPoint = "illvm_arc_weak_release")]
        public static extern void ReleaseWeak(IntPtr ptr);

        [DllImport("illvm_runtime", EntryPoint = "illvm_arc_weak_load")]
        public static extern object LoadWeak(IntPtr ptr);
    }
}
