// HttpMetricsEnrichmentContext.cs
#nullable enable

using System.Collections.Generic;
using System.Threading;

namespace System.Net.Http.Metrics
{
    /// <summary>
    /// Carries contextual data for HTTP metrics enrichment callbacks.
    /// </summary>
    public sealed class HttpMetricsEnrichmentContext
    {
        private static readonly HttpRequestOptionsKey<Action<HttpMetricsEnrichmentContext>> CallbackKey =
            new HttpRequestOptionsKey<Action<HttpMetricsEnrichmentContext>>("System.Net.Http.ILLVMMetricsEnrichmentCallback");

        private readonly Dictionary<string, object> _tags = new Dictionary<string, object>(StringComparer.Ordinal);

        private HttpMetricsEnrichmentContext(HttpRequestMessage request, HttpResponseMessage? response, Exception? exception)
        {
            Request = request;
            Response = response;
            Exception = exception;
        }

        public HttpRequestMessage Request { get; }

        public HttpResponseMessage? Response { get; }

        public Exception? Exception { get; }

        public static void AddCallback(HttpRequestMessage request, Action<HttpMetricsEnrichmentContext> callback)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            if (callback is null) throw new ArgumentNullException(nameof(callback));

            HttpRequestOptions options = request.Options;
            if (options.TryGetValue(CallbackKey, out Action<HttpMetricsEnrichmentContext>? existing) && existing != null)
            {
                options.Set(CallbackKey, (Action<HttpMetricsEnrichmentContext>)Delegate.Combine(existing, callback));
            }
            else
            {
                options.Set(CallbackKey, callback);
            }
        }

        public void AddCustomTag(string name, object? value)
        {
            if (name is null) throw new ArgumentNullException(nameof(name));
            if (value is null)
            {
                _tags.Remove(name);
                return;
            }
            _tags[name] = value;
        }

        internal static void InvokeCallbacks(
            HttpRequestMessage request,
            HttpResponseMessage? response,
            Exception? exception)
        {
            if (!request.Options.TryGetValue(CallbackKey, out Action<HttpMetricsEnrichmentContext>? callback) || callback is null)
            {
                return;
            }

            var context = new HttpMetricsEnrichmentContext(request, response, exception);
            callback(context);
        }
    }
}
