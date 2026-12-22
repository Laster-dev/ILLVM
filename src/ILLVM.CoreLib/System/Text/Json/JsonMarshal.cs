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
        {
            string name = property.Name;
            if (string.IsNullOrEmpty(name))
                return ReadOnlySpan<byte>.Empty;
            return new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(name));
        }

        public static ReadOnlySpan<byte> GetRawUtf8Value(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Undefined)
                return ReadOnlySpan<byte>.Empty;
            string raw = element.GetRawText();
            if (string.IsNullOrEmpty(raw))
                return ReadOnlySpan<byte>.Empty;
            return new ReadOnlySpan<byte>(Encoding.UTF8.GetBytes(raw));
        }
    }
}
