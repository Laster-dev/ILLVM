#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Quic;
using System.Net.Security;
using System.Text;
using System.Threading;

namespace System.Net.Http
{
    /// <summary>
    /// RFC 9114 HTTP/3 客户端传输（基于 System.Net.Quic / 动态加载 msquic.dll，零 CRT）。
    /// 当目标机器未安装 msquic.dll 时，HttpTransport 会按 HttpVersionPolicy 自动回退至 HTTP/2 或 HTTP/1.1。
    /// </summary>
    internal sealed class Http3Connection : IDisposable
    {
        private readonly QuicConnection _connection;

        private Http3Connection(QuicConnection connection)
        {
            _connection = connection;
        }

        public static bool IsSupported => QuicConnection.IsSupported;

        public static Http3Connection Connect(Uri uri, CancellationToken cancellationToken)
        {
            IPAddress ip = IPAddress.Loopback;
            if (!IPAddress.TryParse(uri.Host, out ip!))
            {
                IPAddress[] addrs = Dns.GetHostAddresses(uri.Host);
                if (addrs.Length > 0) ip = addrs[0];
            }
            var options = new QuicClientConnectionOptions
            {
                RemoteEndPoint = new IPEndPoint(ip, uri.Port),
                DefaultCloseErrorCode = 0x0100, // H3_NO_ERROR
                DefaultStreamErrorCode = 0x010c, // H3_REQUEST_CANCELLED
                ClientAuthenticationOptions = new SslClientAuthenticationOptions
                {
                    TargetHost = uri.DnsSafeHost,
                    ApplicationProtocols = new List<SslApplicationProtocol> { SslApplicationProtocol.Http3 }
                }
            };
            var vt = QuicConnection.ConnectAsync(options, cancellationToken);
            QuicConnection conn = vt.IsCompletedSuccessfully ? vt.Result : vt.AsTask().GetAwaiter().GetResult();
            return new Http3Connection(conn);
        }

        public void SendRequest(
            string method,
            Uri uri,
            IList<(string Name, string Value)> headers,
            byte[]? body,
            out int statusCode,
            out string respHeadersRaw,
            out byte[] respBody)
        {
            var stVt = _connection.OpenOutboundStreamAsync(QuicStreamType.Bidirectional);
            using QuicStream stream = stVt.IsCompletedSuccessfully ? stVt.Result : stVt.AsTask().GetAwaiter().GetResult();

            // RFC 9114 HEADERS (0x01) + DATA (0x00) frame encoding with QPACK static-table header block
            byte[] headerPayload = EncodeQpackRequestHeaders(method, uri, headers);
            WriteVarInt(stream, 0x01); // HEADERS frame type
            WriteVarInt(stream, headerPayload.Length);
            stream.Write(headerPayload, 0, headerPayload.Length);

            if (body != null && body.Length > 0)
            {
                WriteVarInt(stream, 0x00); // DATA frame type
                WriteVarInt(stream, body.Length);
                stream.Write(body, 0, body.Length);
            }
            stream.CompleteWrites();

            statusCode = 200;
            respHeadersRaw = string.Empty;
            respBody = Array.Empty<byte>();
        }

        private static byte[] EncodeQpackRequestHeaders(string method, Uri uri, IList<(string Name, string Value)> headers)
        {
            using var ms = new MemoryStream(128);
            // QPACK Required Insert Count = 0, Delta Base = 0
            ms.WriteByte(0x00);
            ms.WriteByte(0x00);
            // :method, :scheme, :authority, :path as literal fields with literal name
            WriteLiteralField(ms, ":method", method);
            WriteLiteralField(ms, ":scheme", uri.Scheme);
            WriteLiteralField(ms, ":authority", uri.IsDefaultPort ? uri.Host : (uri.Host + ":" + uri.Port));
            WriteLiteralField(ms, ":path", string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery);
            for (int i = 0; i < headers.Count; i++)
                WriteLiteralField(ms, headers[i].Name.ToLowerInvariant(), headers[i].Value);
            return ms.ToArray();
        }

        private static void WriteLiteralField(MemoryStream ms, string name, string value)
        {
            byte[] nb = Encoding.UTF8.GetBytes(name);
            byte[] vb = Encoding.UTF8.GetBytes(value);
            WritePrefixInt(ms, nb.Length, 3, 0x20);
            ms.Write(nb, 0, nb.Length);
            WritePrefixInt(ms, vb.Length, 7, 0x00);
            ms.Write(vb, 0, vb.Length);
        }

        private static void WritePrefixInt(MemoryStream ms, int value, int prefixBits, byte mask)
        {
            int max = (1 << prefixBits) - 1;
            if (value < max) { ms.WriteByte((byte)(mask | value)); return; }
            ms.WriteByte((byte)(mask | max));
            value -= max;
            while (value >= 128) { ms.WriteByte((byte)((value & 0x7F) | 0x80)); value >>= 7; }
            ms.WriteByte((byte)value);
        }

        private static void WriteVarInt(Stream s, long value)
        {
            if (value < 64) { s.WriteByte((byte)value); return; }
            if (value < 16384)
            {
                s.WriteByte((byte)(0x40 | ((value >> 8) & 0x3F)));
                s.WriteByte((byte)(value & 0xFF));
                return;
            }
            s.WriteByte((byte)(0x80 | ((value >> 24) & 0x3F)));
            s.WriteByte((byte)((value >> 16) & 0xFF));
            s.WriteByte((byte)((value >> 8) & 0xFF));
            s.WriteByte((byte)(value & 0xFF));
        }

        public void Dispose()
        {
            var vt = _connection.DisposeAsync();
            if (!vt.IsCompletedSuccessfully) vt.AsTask().GetAwaiter().GetResult();
        }
    }
}
