// HttpMetrics.cs
#nullable enable

using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Threading;

namespace System.Net.Http
{
    public partial class HttpClientHandler
    {
        private readonly Lock _metricsSync = new Lock();
        private Meter? _httpMeter;
        private Histogram<double>? _requestDuration;

        public IMeterFactory? MeterFactory { get; set; }

        internal void RecordHttpRequestMetrics(HttpRequestMessage request, int statusCode, TimeSpan duration)
        {
            IMeterFactory? factory = MeterFactory;
            if (factory == null) return;

            using (_metricsSync.EnterScope())
            {
                if (_httpMeter == null)
                {
                    var options = new MeterOptions("System.Net.Http");
                    options.Version = "1.0";
                    _httpMeter = factory.Create(options);
                    _requestDuration = _httpMeter.CreateHistogram<double>(
                        "http.client.request.duration",
                        "s",
                        "Duration of HTTP client requests.");
                }
            }

            Histogram<double>? histogram = _requestDuration;
            if (histogram == null) return;

            Uri? uri = request.RequestUri;
            KeyValuePair<string, object>[] tags = new KeyValuePair<string, object>[4];
            tags[0] = new KeyValuePair<string, object>("http.request.method", request.Method.Method);
            tags[1] = new KeyValuePair<string, object>("server.address", uri != null ? uri.Host : string.Empty);
            tags[2] = new KeyValuePair<string, object>("server.port", uri != null ? uri.Port.ToString() : string.Empty);
            tags[3] = new KeyValuePair<string, object>("http.response.status_code", statusCode.ToString());
            histogram.Record(duration.TotalSeconds, new ReadOnlySpan<KeyValuePair<string, object>>(tags));
        }
    }
}
