// CompressionOptions.cs
#nullable enable

namespace System.IO.Compression
{
    public sealed class BrotliCompressionOptions
    {
        public int Quality { get; set; } = -1;

        public int WindowBits { get; set; } = -1;
    }
}
