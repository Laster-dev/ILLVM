namespace System.Runtime.CompilerServices
{
    /// <summary>指示索引器属性在元数据中的名称（例如 String 的 Chars）。</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class IndexerNameAttribute : Attribute
    {
        public IndexerNameAttribute(string indexerName) { }
    }
}
