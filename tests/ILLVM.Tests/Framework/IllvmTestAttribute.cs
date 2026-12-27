namespace ILLVM.Tests.Framework;

/// <summary>
/// 标记一个 ILLVM 端到端测试方法，供测试运行器自动发现、按分类或按名称过滤执行。
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class IllvmTestAttribute : Attribute
{
    public string Category { get; }
    public string? Name { get; set; }
    public int Order { get; set; } = 100;

    public IllvmTestAttribute(string category)
    {
        Category = category;
    }
}
