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

            // Read RFC 9114 response frames (HEADERS=0x01, DATA=0x00)
            statusCode = 0;
            var hdrSb = new StringBuilder();
            using var bodyMs = new MemoryStream();
            while (TryReadVarInt(stream, out long frameType) && TryReadVarInt(stream, out long frameLen))
            {
                byte[] payload = frameLen > 0 ? new byte[frameLen] : Array.Empty<byte>();
                if (frameLen > 0 && !ReadExact(stream, payload, (int)frameLen)) break;
                if (frameType == 0x01 && payload.Length >= 2)
                {
                    DecodeQpackResponseHeaders(payload, ref statusCode, hdrSb);
                }
                else if (frameType == 0x00 && payload.Length > 0)
                {
                    bodyMs.Write(payload, 0, payload.Length);
                }
            }
            respHeadersRaw = hdrSb.ToString();
            respBody = bodyMs.ToArray();
        }

        private static bool TryReadVarInt(Stream s, out long value)
        {
            int b0 = s.ReadByte();
            if (b0 < 0) { value = 0; return false; }
            int prefix = b0 >> 6;
            int len = 1 << prefix;
            long v = b0 & 0x3F;
            for (int i = 1; i < len; i++)
            {
                int bi = s.ReadByte();
                if (bi < 0) { value = 0; return false; }
                v = (v << 8) | (uint)bi;
            }
            value = v;
            return true;
        }

        private static bool ReadExact(Stream s, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = s.Read(buf, off, count - off);
                if (n <= 0) return false;
                off += n;
            }
            return true;
        }

        private static void DecodeQpackResponseHeaders(byte[] payload, ref int statusCode, StringBuilder hdrSb)
        {
            int pos = 2; // skip Required Insert Count & Delta Base
            while (pos < payload.Length)
            {
                byte b = payload[pos];
                if ((b & 0xC0) == 0xC0) // Indexed Static Table Field Line
                {
                    int idx = b & 0x3F;
                    pos++;
                    if (idx == 25) statusCode = 200;
                    else if (idx == 24) statusCode = 103;
                    else if (idx == 26) statusCode = 304;
                    else if (idx == 27) statusCode = 404;
                    else if (idx == 28) statusCode = 503;
                }
                else if ((b & 0xE0) == 0x20) // Literal Field Line With Literal Name
                {
                    int nLen = b & 0x07;
                    pos++;
                    if (pos + nLen > payload.Length) break;
                    string name = Encoding.UTF8.GetString(payload, pos, nLen);
                    pos += nLen;
                    if (pos >= payload.Length) break;
                    int vLen = payload[pos++] & 0x7F;
                    if (pos + vLen > payload.Length) break;
                    string val = Encoding.UTF8.GetString(payload, pos, vLen);
                    pos += vLen;
                    if (name == ":status") int.TryParse(val, out statusCode);
                    else if (!name.StartsWith(':')) hdrSb.Append(name).Append(": ").Append(val).Append("\r\n");
                }
                else
                {
                    pos++;
                }
            }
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
