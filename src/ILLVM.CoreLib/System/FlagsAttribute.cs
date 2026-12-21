namespace System
{
    /// <summary>指示可以将枚举作为位域（即一组标志）处理。</summary>
    [AttributeUsage(AttributeTargets.Enum)]
    public class FlagsAttribute : Attribute
    {
        public FlagsAttribute() { }
    }
}
