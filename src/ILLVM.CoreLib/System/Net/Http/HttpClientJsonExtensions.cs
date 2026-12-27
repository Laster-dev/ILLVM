using System;
using System.IO;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace System.Net.Http.Json
{
    public sealed class JsonContent : HttpContent
    {
        private readonly byte[] _bytes;

        private JsonContent(object inputValue, Type inputType, MediaTypeHeaderValue mediaType, JsonSerializerOptions options)
        {
            Value = inputValue;
            ObjectType = inputType ?? throw new ArgumentNullException(nameof(inputType));
            string json = JsonSerializer.Serialize(inputValue, options);
            _bytes = Encoding.UTF8.GetBytes(json);
            Headers.ContentType = mediaType ?? new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        }

        public Type ObjectType { get; }
        public object Value { get; }

        public static JsonContent Create<T>(T inputValue, MediaTypeHeaderValue mediaType = null, JsonSerializerOptions options = null)
            => new JsonContent(inputValue, typeof(T), mediaType, options);

        public static JsonContent Create(object inputValue, Type inputType, MediaTypeHeaderValue mediaType = null, JsonSerializerOptions options = null)
            => new JsonContent(inputValue, inputType, mediaType, options);

        public override byte[] ReadAsByteArray() => _bytes;
    }

    public static class HttpClientJsonExtensions
    {
        public static async Task<TValue> GetFromJsonAsync<TValue>(this HttpClient client, string requestUri, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            using HttpResponseMessage response = await client.GetAsync(requestUri, cancellationToken);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<TValue>(json, options);
        }

        public static Task<TValue> GetFromJsonAsync<TValue>(this HttpClient client, Uri requestUri, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
            => client.GetFromJsonAsync<TValue>(requestUri?.ToString(), options, cancellationToken);

        public static Task<HttpResponseMessage> PostAsJsonAsync<TValue>(this HttpClient client, string requestUri, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            return client.PostAsync(requestUri, JsonContent.Create(value, null, options), cancellationToken);
        }

        public static Task<HttpResponseMessage> PostAsJsonAsync<TValue>(this HttpClient client, Uri requestUri, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
            => client.PostAsJsonAsync(requestUri?.ToString(), value, options, cancellationToken);

        public static Task<HttpResponseMessage> PutAsJsonAsync<TValue>(this HttpClient client, string requestUri, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            return client.PutAsync(requestUri, JsonContent.Create(value, null, options), cancellationToken);
        }

        public static Task<HttpResponseMessage> PutAsJsonAsync<TValue>(this HttpClient client, Uri requestUri, TValue value, JsonSerializerOptions options = null, CancellationToken cancellationToken = default)
            => client.PutAsJsonAsync(requestUri?.ToString(), value, options, cancellationToken);
    }
}
