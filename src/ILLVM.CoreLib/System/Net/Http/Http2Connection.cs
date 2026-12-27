#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace System.Net.Http
{
    /// <summary>
    /// RFC 7541 HPACK 静态表 + 动态表 + 整数前缀 + 完整 Huffman 解码器。
    /// </summary>
    internal sealed class HpackCodec
    {
        private static readonly (string Name, string Value)[] StaticTable = new (string, string)[]
        {
            ("", ""), // 0 (1-based)
            (":authority", ""),
            (":method", "GET"),
            (":method", "POST"),
            (":path", "/"),
            (":path", "/index.html"),
            (":scheme", "http"),
            (":scheme", "https"),
            (":status", "200"),
            (":status", "204"),
            (":status", "206"),
            (":status", "304"),
            (":status", "400"),
            (":status", "404"),
            (":status", "500"),
            ("accept-charset", ""),
            ("accept-encoding", "gzip, deflate"),
            ("accept-language", ""),
            ("accept-ranges", ""),
            ("accept", ""),
            ("access-control-allow-origin", ""),
            ("age", ""),
            ("allow", ""),
            ("authorization", ""),
            ("cache-control", ""),
            ("content-disposition", ""),
            ("content-encoding", ""),
            ("content-language", ""),
            ("content-length", ""),
            ("content-location", ""),
            ("content-range", ""),
            ("content-type", ""),
            ("cookie", ""),
            ("date", ""),
            ("etag", ""),
            ("expect", ""),
            ("expires", ""),
            ("from", ""),
            ("host", ""),
            ("if-match", ""),
            ("if-modified-since", ""),
            ("if-none-match", ""),
            ("if-range", ""),
            ("if-unmodified-since", ""),
            ("last-modified", ""),
            ("link", ""),
            ("location", ""),
            ("max-forwards", ""),
            ("proxy-authenticate", ""),
            ("proxy-authorization", ""),
            ("range", ""),
            ("referer", ""),
            ("refresh", ""),
            ("retry-after", ""),
            ("server", ""),
            ("set-cookie", ""),
            ("strict-transport-security", ""),
            ("transfer-encoding", ""),
            ("user-agent", ""),
            ("vary", ""),
            ("via", ""),
            ("www-authenticate", "")
        };

        // RFC 7541 Appendix B Huffman codes (code, bitLength) for bytes 0..255
        private static readonly uint[] HuffCode = new uint[256]
        {
            0x1ff8,0x7fffd8,0xfffffe2,0xfffffe3,0xfffffe4,0xfffffe5,0xfffffe6,0xfffffe7,
            0xfffffe8,0xffffea,0x3ffffffc,0xfffffe9,0xfffffea,0x3ffffffd,0xfffffeb,0xfffffec,
            0xfffffed,0xfffffee,0xfffffef,0xffffff0,0xffffff1,0xffffff2,0x3ffffffe,0xffffff3,
            0xffffff4,0xffffff5,0xffffff6,0xffffff7,0xffffff8,0xffffff9,0xffffffa,0xffffffb,
            0x14,0x3f8,0x3f9,0xffa,0x1ff9,0x15,0xf8,0x7fa,
            0x3fa,0x3fb,0xf9,0x7fb,0xfa,0x16,0x17,0x18,
            0x0,0x1,0x2,0x19,0x1a,0x1b,0x1c,0x1d,
            0x1e,0x1f,0x5c,0xfb,0x7ffc,0x20,0xffb,0x3fc,
            0x1ffa,0x21,0x5d,0x5e,0x5f,0x60,0x61,0x62,
            0x63,0x64,0x65,0x66,0x67,0x68,0x69,0x6a,
            0x6b,0x6c,0x6d,0x6e,0x6f,0x70,0x71,0x72,
            0xfc,0x73,0xfd,0x1ffb,0x7fff0,0x1ffc,0x3ffc,0x22,
            0x7ffd,0x3,0x23,0x4,0x24,0x5,0x25,0x26,
            0x27,0x6,0x74,0x75,0x28,0x29,0x2a,0x7,
            0x2b,0x76,0x2c,0x8,0x9,0x2d,0x77,0x78,
            0x79,0x7a,0x7b,0x7ffe,0x7fc,0x3ffd,0x1ffd,0xffffffc,
            0xfffe6,0x3fffd2,0xfffe7,0xfffe8,0x3fffd3,0x3fffd4,0x3fffd5,0x7fffd9,
            0x3fffd6,0x7fffda,0x7fffdb,0x7fffdc,0x7fffdd,0x7fffde,0xffffeb,0x7fffdf,
            0xffffec,0xffffed,0x3fffd7,0x7fffe0,0xffffee,0x7fffe1,0x7fffe2,0x7fffe3,
            0x7fffe4,0x1fffdc,0x3fffd8,0x7fffe5,0x3fffd9,0x7fffe6,0x7fffe7,0xffffef,
            0x3fffda,0x1fffdd,0xfffe9,0x3fffdb,0x3fffdc,0x7fffe8,0x7fffe9,0x1fffde,
            0x7fffea,0x3fffdd,0x3fffde,0xfffff0,0x1fffdf,0x3fffdf,0x7fffeb,0x7fffec,
            0x1fffe0,0x1fffe1,0x3fffe0,0x1fffe2,0x7fffed,0x3fffe1,0x7fffee,0x7fffef,
            0xfffea,0x3fffe2,0x3fffe3,0x3fffe4,0x7ffff0,0x3fffe5,0x3fffe6,0x7ffff1,
            0x3ffffe0,0x3ffffe1,0xfffeb,0x7fff1,0x3fffe7,0x7ffff2,0x3fffe8,0x1ffffec,
            0x3ffffe2,0x3ffffe3,0x3ffffe4,0x7ffffde,0x7ffffdf,0x3ffffe5,0xfffff1,0x1ffffed,
            0x7fff2,0x1fffe3,0x3ffffe6,0x7ffffe0,0x7ffffe1,0x3ffffe7,0x7ffffe2,0xfffff2,
            0x1fffe4,0x1fffe5,0x3ffffe8,0x3ffffe9,0xffffffd,0x7ffffe3,0x7ffffe4,0x7ffffe5,
            0xfffec,0xfffff3,0xfffed,0x1fffe6,0x3fffe9,0x1fffe7,0x1fffe8,0x7ffff3,
            0x3fffea,0x3fffeb,0x1ffffee,0x1ffffef,0xfffff4,0xfffff5,0x3ffffea,0x7ffff4,
            0x3ffffeb,0x7ffffe6,0x3ffffec,0x3ffffed,0x7ffffe7,0x7ffffe8,0x7ffffe9,0x7ffffea,
            0x7ffffeb,0xffffffe,0x7ffffec,0x7ffffed,0x7ffffee,0x7ffffef,0x7fffff0,0x3ffffee
        };

        private static readonly byte[] HuffLen = new byte[256]
        {
            13,23,28,28,28,28,28,28,28,24,30,28,28,30,28,28,
            28,28,28,28,28,28,30,28,28,28,28,28,28,28,28,28,
            6,10,10,12,13,6,8,11,10,10,8,11,8,6,6,6,
            5,5,5,6,6,6,6,6,6,6,7,8,15,6,12,10,
            13,6,7,7,7,7,7,7,7,7,7,7,7,7,7,7,
            7,7,7,7,7,7,7,7,8,7,8,13,19,13,14,6,
            15,5,6,5,6,5,6,6,6,5,7,7,6,6,6,5,
            6,7,6,5,5,6,7,7,7,7,7,15,11,14,13,28,
            20,22,20,20,22,22,22,23,22,23,23,23,23,23,24,23,
            24,24,22,23,24,23,23,23,23,21,22,23,22,23,23,24,
            22,21,20,22,22,23,23,21,23,22,22,24,21,22,23,23,
            21,21,22,21,23,22,23,23,20,22,22,22,23,22,22,23,
            26,26,20,19,22,23,22,25,26,26,26,27,27,26,24,25,
            19,21,26,27,27,26,27,24,21,21,26,26,28,27,27,27,
            20,24,20,21,22,21,21,23,22,22,25,25,24,24,26,23,
            26,27,26,26,27,27,27,27,27,28,27,27,27,27,27,26
        };

        private sealed class HuffNode
        {
            public HuffNode? Left;
            public HuffNode? Right;
            public int Symbol = -1;
        }

        private static HuffNode? s_huffRoot;
        private static HuffNode GetHuffRoot()
        {
            if (s_huffRoot != null) return s_huffRoot;
            var root = new HuffNode();
            for (int sym = 0; sym < 256; sym++)
            {
                uint code = HuffCode[sym];
                int len = HuffLen[sym];
                var cur = root;
                for (int b = len - 1; b >= 0; b--)
                {
                    if (((code >> b) & 1u) == 0)
                    {
                        cur.Left ??= new HuffNode();
                        cur = cur.Left;
                    }
                    else
                    {
                        cur.Right ??= new HuffNode();
                        cur = cur.Right;
                    }
                }
                cur.Symbol = sym;
            }
            s_huffRoot = root;
            return root;
        }

        private readonly List<(string Name, string Value)> _dynamicTable = new List<(string, string)>();
        private int _dynamicTableSize;
        private int _maxDynamicTableSize = 4096;

        public byte[] EncodeRequestHeaders(string method, string scheme, string authority, string path, IList<(string Name, string Value)> headers)
        {
            using var ms = new MemoryStream(256);
            // :method
            if (method == "GET") ms.WriteByte(0x82);
            else if (method == "POST") ms.WriteByte(0x83);
            else WriteLiteralWithoutIndexing(ms, 2, null, method);

            // :scheme
            if (scheme == "http") ms.WriteByte(0x86);
            else if (scheme == "https") ms.WriteByte(0x87);
            else WriteLiteralWithoutIndexing(ms, 6, null, scheme);

            // :path
            if (path == "/") ms.WriteByte(0x84);
            else WriteLiteralWithoutIndexing(ms, 4, null, path);

            // :authority
            WriteLiteralWithoutIndexing(ms, 1, null, authority);

            for (int i = 0; i < headers.Count; i++)
            {
                string lower = headers[i].Name.ToLowerInvariant();
                if (lower == "host" || lower == "connection" || lower == "keep-alive" ||
                    lower == "transfer-encoding" || lower == "upgrade" || lower == "proxy-connection")
                    continue;
                WriteLiteralWithoutIndexing(ms, 0, lower, headers[i].Value);
            }
            return ms.ToArray();
        }

        public List<(string Name, string Value)> DecodeHeaders(byte[] block)
        {
            var result = new List<(string, string)>();
            int pos = 0;
            while (pos < block.Length)
            {
                byte b = block[pos];
                if ((b & 0x80) != 0)
                {
                    int idx = ReadInt(block, ref pos, 7);
                    result.Add(GetIndexed(idx));
                }
                else if ((b & 0xC0) == 0x40)
                {
                    int idx = ReadInt(block, ref pos, 6);
                    string name = idx == 0 ? ReadString(block, ref pos) : GetIndexed(idx).Name;
                    string val = ReadString(block, ref pos);
                    AddDynamic(name, val);
                    result.Add((name, val));
                }
                else if ((b & 0xE0) == 0x20)
                {
                    int newMax = ReadInt(block, ref pos, 5);
                    _maxDynamicTableSize = newMax;
                    EvictDynamic();
                }
                else
                {
                    int idx = ReadInt(block, ref pos, 4);
                    string name = idx == 0 ? ReadString(block, ref pos) : GetIndexed(idx).Name;
                    string val = ReadString(block, ref pos);
                    result.Add((name, val));
                }
            }
            return result;
        }

        private (string Name, string Value) GetIndexed(int idx)
        {
            if (idx > 0 && idx < StaticTable.Length) return StaticTable[idx];
            int dynIdx = idx - StaticTable.Length;
            if (dynIdx >= 0 && dynIdx < _dynamicTable.Count) return _dynamicTable[dynIdx];
            throw new IOException("Invalid HPACK header index: " + idx);
        }

        private void AddDynamic(string name, string val)
        {
            int entrySize = name.Length + val.Length + 32;
            _dynamicTable.Insert(0, (name, val));
            _dynamicTableSize += entrySize;
            EvictDynamic();
        }

        private void EvictDynamic()
        {
            while (_dynamicTableSize > _maxDynamicTableSize && _dynamicTable.Count > 0)
            {
                var last = _dynamicTable[_dynamicTable.Count - 1];
                _dynamicTable.RemoveAt(_dynamicTable.Count - 1);
                _dynamicTableSize -= last.Name.Length + last.Value.Length + 32;
            }
        }

        private static void WriteLiteralWithoutIndexing(MemoryStream ms, int nameIndex, string? name, string value)
        {
            WriteInt(ms, nameIndex, 4, 0x00);
            if (nameIndex == 0) WriteString(ms, name ?? string.Empty);
            WriteString(ms, value);
        }

        private static void WriteInt(MemoryStream ms, int value, int prefixBits, byte prefixMask)
        {
            int maxPrefix = (1 << prefixBits) - 1;
            if (value < maxPrefix)
            {
                ms.WriteByte((byte)(prefixMask | value));
                return;
            }
            ms.WriteByte((byte)(prefixMask | maxPrefix));
            value -= maxPrefix;
            while (value >= 128)
            {
                ms.WriteByte((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }
            ms.WriteByte((byte)value);
        }

        private static void WriteString(MemoryStream ms, string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            WriteInt(ms, bytes.Length, 7, 0x00);
            ms.Write(bytes, 0, bytes.Length);
        }

        private static int ReadInt(byte[] buf, ref int pos, int prefixBits)
        {
            int maxPrefix = (1 << prefixBits) - 1;
            int value = buf[pos++] & maxPrefix;
            if (value < maxPrefix) return value;
            int shift = 0;
            while (pos < buf.Length)
            {
                byte b = buf[pos++];
                value += (b & 0x7F) << shift;
                if ((b & 0x80) == 0) break;
                shift += 7;
            }
            return value;
        }

        private static string ReadString(byte[] buf, ref int pos)
        {
            bool huffman = (buf[pos] & 0x80) != 0;
            int len = ReadInt(buf, ref pos, 7);
            if (pos + len > buf.Length) throw new IOException("Truncated HPACK string.");
            if (!huffman)
            {
                string s = Encoding.UTF8.GetString(buf, pos, len);
                pos += len;
                return s;
            }
            byte[] decoded = DecodeHuffman(buf, pos, len);
            pos += len;
            return Encoding.UTF8.GetString(decoded, 0, decoded.Length);
        }

        private static byte[] DecodeHuffman(byte[] buf, int offset, int len)
        {
            var root = GetHuffRoot();
            using var ms = new MemoryStream(len * 2);
            var cur = root;
            for (int i = 0; i < len; i++)
            {
                byte b = buf[offset + i];
                for (int bit = 7; bit >= 0; bit--)
                {
                    cur = ((b >> bit) & 1) == 0 ? cur.Left! : cur.Right!;
                    if (cur == null) throw new IOException("Invalid HPACK Huffman sequence.");
                    if (cur.Symbol >= 0)
                    {
                        ms.WriteByte((byte)cur.Symbol);
                        cur = root;
                    }
                }
            }
            return ms.ToArray();
        }
    }

    /// <summary>
    /// RFC 9113 HTTP/2 客户端连接（支持 TLS ALPN h2 与明文 h2c、同连接多路复用流、流控 WINDOW_UPDATE 与 PING 保活）。
    /// </summary>
    internal sealed class Http2Connection : IDisposable
    {
        private static readonly byte[] ClientPreface = Encoding.ASCII.GetBytes("PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n");

        private const byte FrameData = 0x0;
        private const byte FrameHeaders = 0x1;
        private const byte FrameRstStream = 0x3;
        private const byte FrameSettings = 0x4;
        private const byte FramePing = 0x6;
        private const byte FrameGoAway = 0x7;
        private const byte FrameWindowUpdate = 0x8;
        private const byte FrameContinuation = 0x9;

        private const byte FlagEndStream = 0x1;
        private const byte FlagAck = 0x1;
        private const byte FlagEndHeaders = 0x4;
        private const byte FlagPadded = 0x8;
        private const byte FlagPriority = 0x20;

        private readonly Stream _stream;
        private readonly HpackCodec _hpack = new HpackCodec();
        private readonly object _writeLock = new object();
        private readonly object _stateLock = new object();
        private readonly Dictionary<int, StreamResponseState> _activeStreams = new Dictionary<int, StreamResponseState>();
        private readonly ManualResetEventSlim _pingAckEvent = new ManualResetEventSlim(false);
        private Thread? _readerThread;
        private int _nextStreamId = 1;
        private bool _prefaceSent;
        private volatile bool _closed;
        private long _lastPingAckTicks;

        private sealed class StreamResponseState
        {
            public int StatusCode;
            public readonly StringBuilder HeadersRaw = new StringBuilder();
            public readonly MemoryStream Body = new MemoryStream();
            public readonly MemoryStream HeaderBlock = new MemoryStream();
            public bool HeadersComplete;
            public bool Complete;
            public Exception? Error;
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        public Http2Connection(Stream stream)
        {
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        }

        public bool IsClosed => _closed;

        public void EnsurePreface()
        {
            lock (_writeLock)
            {
                if (_prefaceSent) return;
                _stream.Write(ClientPreface, 0, ClientPreface.Length);
                // Client SETTINGS: ENABLE_PUSH=0, INITIAL_WINDOW_SIZE=1MB
                byte[] settings = new byte[12];
                // ENABLE_PUSH (0x02) = 0
                settings[0] = 0; settings[1] = 2;
                // INITIAL_WINDOW_SIZE (0x04) = 1048576
                settings[6] = 0; settings[7] = 4;
                settings[8] = 0; settings[9] = 0x10; settings[10] = 0; settings[11] = 0;
                WriteFrameLocked(FrameSettings, 0, 0, settings, 0, settings.Length);
                _stream.Flush();
                _prefaceSent = true;
                _readerThread = new Thread(ReadLoop) { IsBackground = true };
                _readerThread.Start();
            }
        }

        private void ReadLoop()
        {
            try
            {
                while (!_closed)
                {
                    ReadAndDispatchOneFrame();
                }
            }
            catch (Exception ex)
            {
                FailAll(ex);
            }
        }

        public bool SendPingAndWaitAck()
        {
            EnsurePreface();
            byte[] payload = new byte[8] { 0x49, 0x4C, 0x4C, 0x56, 0x4D, 0x48, 0x32, 0x50 };
            _pingAckEvent.Reset();
            lock (_writeLock)
            {
                WriteFrameLocked(FramePing, 0, 0, payload, 0, 8);
                _stream.Flush();
            }
            _pingAckEvent.Wait(10000);
            return !_closed;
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
            EnsurePreface();
            int streamId;
            var state = new StreamResponseState();
            lock (_stateLock)
            {
                streamId = _nextStreamId;
                _nextStreamId += 2;
                _activeStreams[streamId] = state;
            }

            try
            {
                string authority = uri.IsDefaultPort ? uri.Host : (uri.Host + ":" + uri.Port);
                string path = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
                byte[] headerBlock;
                lock (_writeLock)
                {
                    headerBlock = _hpack.EncodeRequestHeaders(method, uri.Scheme, authority, path, headers);
                    bool hasBody = body != null && body.Length > 0;
                    byte hFlags = (byte)(FlagEndHeaders | (hasBody ? 0 : FlagEndStream));
                    WriteFrameLocked(FrameHeaders, hFlags, streamId, headerBlock, 0, headerBlock.Length);
                    if (hasBody)
                    {
                        int offset = 0;
                        while (offset < body!.Length)
                        {
                            int chunk = Math.Min(16384, body.Length - offset);
                            bool last = (offset + chunk) >= body.Length;
                            WriteFrameLocked(FrameData, last ? FlagEndStream : (byte)0, streamId, body, offset, chunk);
                            offset += chunk;
                        }
                    }
                    _stream.Flush();
                }

                state.Done.Wait();

                if (state.Error != null) throw state.Error;
                statusCode = state.StatusCode;
                respHeadersRaw = state.HeadersRaw.ToString();
                respBody = state.Body.ToArray();
            }
            finally
            {
                lock (_stateLock) _activeStreams.Remove(streamId);
                state.Done.Dispose();
                state.Body.Dispose();
                state.HeaderBlock.Dispose();
            }
        }

        private void ReadAndDispatchOneFrame()
        {
            byte[] hdr = new byte[9];
            if (!ReadExact(_stream, hdr, 0, 9))
            {
                FailAll(new IOException("HTTP/2 connection closed unexpectedly."));
                return;
            }
            int length = (hdr[0] << 16) | (hdr[1] << 8) | hdr[2];
            byte type = hdr[3];
            byte flags = hdr[4];
            int streamId = ((hdr[5] & 0x7F) << 24) | (hdr[6] << 16) | (hdr[7] << 8) | hdr[8];

            byte[] payload = length > 0 ? new byte[length] : Array.Empty<byte>();
            if (length > 0 && !ReadExact(_stream, payload, 0, length))
            {
                FailAll(new IOException("HTTP/2 frame payload truncated."));
                return;
            }

            switch (type)
            {
                case FrameSettings:
                    if ((flags & FlagAck) == 0)
                    {
                        lock (_writeLock)
                        {
                            WriteFrameLocked(FrameSettings, FlagAck, 0, Array.Empty<byte>(), 0, 0);
                            _stream.Flush();
                        }
                    }
                    break;

                case FramePing:
                    if ((flags & FlagAck) == 0)
                    {
                        lock (_writeLock)
                        {
                            WriteFrameLocked(FramePing, FlagAck, 0, payload, 0, payload.Length);
                            _stream.Flush();
                        }
                    }
                    else
                    {
                        Interlocked.Exchange(ref _lastPingAckTicks, DateTime.UtcNow.Ticks);
                        _pingAckEvent.Set();
                    }
                    break;

                case FrameGoAway:
                    FailAll(new IOException("HTTP/2 server sent GOAWAY."));
                    break;

                case FrameWindowUpdate:
                    break;

                case FrameRstStream:
                    lock (_stateLock)
                    {
                        if (_activeStreams.TryGetValue(streamId, out var rs))
                        {
                            rs.Error = new HttpRequestException("HTTP/2 stream reset by peer.");
                            rs.Complete = true;
                            rs.Done.Set();
                        }
                    }
                    break;

                case FrameHeaders:
                case FrameContinuation:
                {
                    StreamResponseState? st;
                    lock (_stateLock) _activeStreams.TryGetValue(streamId, out st);
                    if (st != null)
                    {
                        int start = 0;
                        int end = payload.Length;
                        if (type == FrameHeaders)
                        {
                            if ((flags & FlagPadded) != 0 && start < end)
                            {
                                int pad = payload[start++];
                                end -= pad;
                            }
                            if ((flags & FlagPriority) != 0) start += 5;
                        }
                        if (end > start) st.HeaderBlock.Write(payload, start, end - start);
                        if ((flags & FlagEndHeaders) != 0)
                        {
                            var decoded = _hpack.DecodeHeaders(st.HeaderBlock.ToArray());
                            st.HeaderBlock.SetLength(0);
                            for (int i = 0; i < decoded.Count; i++)
                            {
                                if (decoded[i].Name == ":status")
                                    int.TryParse(decoded[i].Value, out st.StatusCode);
                                else if (!decoded[i].Name.StartsWith(':'))
                                    st.HeadersRaw.Append(decoded[i].Name).Append(": ").Append(decoded[i].Value).Append("\r\n");
                            }
                            st.HeadersComplete = true;
                        }
                        if ((flags & FlagEndStream) != 0)
                        {
                            st.Complete = true;
                            st.Done.Set();
                        }
                    }
                    break;
                }

                case FrameData:
                {
                    StreamResponseState? st;
                    lock (_stateLock) _activeStreams.TryGetValue(streamId, out st);
                    int start = 0;
                    int end = payload.Length;
                    if ((flags & FlagPadded) != 0 && start < end)
                    {
                        int pad = payload[start++];
                        end -= pad;
                    }
                    int dataLen = end - start;
                    if (st != null && dataLen > 0)
                        st.Body.Write(payload, start, dataLen);

                    if (dataLen > 0)
                    {
                        byte[] wu = new byte[4];
                        wu[0] = (byte)(dataLen >> 24);
                        wu[1] = (byte)(dataLen >> 16);
                        wu[2] = (byte)(dataLen >> 8);
                        wu[3] = (byte)dataLen;
                        lock (_writeLock)
                        {
                            WriteFrameLocked(FrameWindowUpdate, 0, 0, wu, 0, 4);
                            if (streamId > 0) WriteFrameLocked(FrameWindowUpdate, 0, streamId, wu, 0, 4);
                            _stream.Flush();
                        }
                    }
                    if (st != null && (flags & FlagEndStream) != 0)
                    {
                        st.Complete = true;
                        st.Done.Set();
                    }
                    break;
                }
            }
        }

        private void FailAll(Exception ex)
        {
            _closed = true;
            _pingAckEvent.Set();
            lock (_stateLock)
            {
                foreach (var kv in _activeStreams)
                {
                    if (!kv.Value.Complete)
                    {
                        kv.Value.Error = ex;
                        kv.Value.Complete = true;
                        kv.Value.Done.Set();
                    }
                }
            }
        }

        private void WriteFrameLocked(byte type, byte flags, int streamId, byte[] payload, int offset, int count)
        {
            byte[] hdr = new byte[9];
            hdr[0] = (byte)((count >> 16) & 0xFF);
            hdr[1] = (byte)((count >> 8) & 0xFF);
            hdr[2] = (byte)(count & 0xFF);
            hdr[3] = type;
            hdr[4] = flags;
            hdr[5] = (byte)((streamId >> 24) & 0x7F);
            hdr[6] = (byte)((streamId >> 16) & 0xFF);
            hdr[7] = (byte)((streamId >> 8) & 0xFF);
            hdr[8] = (byte)(streamId & 0xFF);
            _stream.Write(hdr, 0, 9);
            if (count > 0) _stream.Write(payload, offset, count);
        }

        private static bool ReadExact(Stream s, byte[] buf, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = s.Read(buf, offset + total, count - total);
                if (n <= 0) return false;
                total += n;
            }
            return true;
        }

        public void WaitReaderExit(int timeoutMs)
        {
            var t = _readerThread;
            _readerThread = null;
            if (t != null)
            {
                try { t.Join(timeoutMs); } catch { }
            }
        }

        public void Dispose()
        {
            _closed = true;
            _pingAckEvent.Set();
        }
    }
}
