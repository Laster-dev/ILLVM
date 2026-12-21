namespace System
{
    /// <summary>指定数学舍入方法应如何处理两个数字之间的中间值。</summary>
    public enum MidpointRounding
    {
        ToEven = 0,
        AwayFromZero = 1,
        ToZero = 2,
        ToNegativeInfinity = 3,
        ToPositiveInfinity = 4
    }
}
