using System.Text;
using System.Text.Json;

namespace System.Runtime.InteropServices
{
    /// <summary>
    /// Provides unsafe/interop helpers for inspecting raw UTF-8 JSON property names and values.
    /// </summary>
    public static class JsonMarshal
    {
        public static ReadOnlySpan<byte> GetRawUtf8PropertyName(JsonProperty property)
            => property.GetRawUtf8NameSpan();

        public static ReadOnlySpan<byte> GetRawUtf8Value(JsonElement element)
            => element.GetRawUtf8Span();
    }
}
