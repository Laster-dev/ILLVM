using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace System.Net.WebSockets
{
    public enum WebSocketState
    {
        None = 0,
        Connecting = 1,
        Open = 2,
        CloseSent = 3,
        CloseReceived = 4,
        Closed = 5,
        Aborted = 6
    }

    public enum WebSocketMessageType
    {
        Text = 0,
        Binary = 1,
        Close = 2
    }

    public enum WebSocketCloseStatus
    {
        NormalClosure = 1000,
        EndpointUnavailable = 1001,
        ProtocolError = 1002,
        InvalidMessageType = 1003,
        Empty = 1005,
        InvalidPayloadData = 1007,
        PolicyViolation = 1008,
        MessageTooBig = 1009,
        MandatoryExtension = 1010,
        InternalServerError = 1011
    }

    public enum WebSocketError
    {
        Success = 0,
        InvalidMessageType = 1,
        Faulted = 2,
        NativeError = 3,
        NotAWebSocket = 4,
        UnsupportedVersion = 5,
        UnsupportedProtocol = 6,
        HeaderError = 7,
        ConnectionClosedPrematurely = 8,
        InvalidState = 9
    }

    public class WebSocketReceiveResult
    {
        public int Count { get; }
        public bool EndOfMessage { get; }
        public WebSocketMessageType MessageType { get; }
        public WebSocketCloseStatus? CloseStatus { get; }
        public string CloseStatusDescription { get; }

        public WebSocketReceiveResult(int count, WebSocketMessageType messageType, bool endOfMessage)
            : this(count, messageType, endOfMessage, null, null)
        {
        }

        public WebSocketReceiveResult(
            int count,
            WebSocketMessageType messageType,
            bool endOfMessage,
            WebSocketCloseStatus? closeStatus,
            string closeStatusDescription)
        {
            if (count < 0) throw new ArgumentOutOfRangeException("count");
            Count = count;
            MessageType = messageType;
            EndOfMessage = endOfMessage;
            CloseStatus = closeStatus;
            CloseStatusDescription = closeStatusDescription;
        }
    }

    public sealed class WebSocketException : Exception
    {
        public WebSocketError WebSocketErrorCode { get; }

        public WebSocketException()
            : base("An internal WebSocket error occurred.")
        {
            WebSocketErrorCode = WebSocketError.Faulted;
        }

        public WebSocketException(string message)
            : base(message)
        {
            WebSocketErrorCode = WebSocketError.Faulted;
        }

        public WebSocketException(WebSocketError error)
            : base("WebSocket error: " + ((int)error).ToString())
        {
            WebSocketErrorCode = error;
        }

        public WebSocketException(WebSocketError error, string message)
            : base(message)
        {
            WebSocketErrorCode = error;
        }
    }

    public sealed class ClientWebSocketOptions
    {
        private readonly List<string> _headerNames = new List<string>();
        private readonly List<string> _headerValues = new List<string>();
        private readonly List<string> _subProtocols = new List<string>();
        private bool _isReadOnly;

        public TimeSpan KeepAliveInterval { get; set; } = TimeSpan.FromSeconds(30);
        public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(30);

        public void SetRequestHeader(string headerName, string headerValue)
        {
            ThrowIfReadOnly();
            if (string.IsNullOrWhiteSpace(headerName))
                throw new ArgumentException("Header name cannot be empty.", "headerName");

            string val = headerValue ?? string.Empty;
            for (int i = 0; i < _headerNames.Count; i++)
            {
                if (string.Equals(_headerNames[i], headerName, StringComparison.OrdinalIgnoreCase))
                {
                    _headerValues[i] = val;
                    return;
                }
            }
            _headerNames.Add(headerName);
            _headerValues.Add(val);
        }

        public void AddSubProtocol(string subProtocol)
        {
            ThrowIfReadOnly();
            if (string.IsNullOrWhiteSpace(subProtocol))
                throw new ArgumentException("Subprotocol cannot be empty.", "subProtocol");

            for (int i = 0; i < _subProtocols.Count; i++)
            {
                if (string.Equals(_subProtocols[i], subProtocol, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Duplicate subprotocol: " + subProtocol, "subProtocol");
            }
            _subProtocols.Add(subProtocol);
        }

        internal void SetReadOnly()
        {
            _isReadOnly = true;
        }

        internal string FormatHeadersForWinHttp()
        {
            if (_headerNames.Count == 0 && _subProtocols.Count == 0)
                return string.Empty;

            var sb = new StringBuilder();
            for (int i = 0; i < _headerNames.Count; i++)
            {
                sb.Append(_headerNames[i]);
                sb.Append(": ");
                sb.Append(_headerValues[i]);
                sb.Append("\r\n");
            }

            if (_subProtocols.Count > 0)
            {
                sb.Append("Sec-WebSocket-Protocol: ");
                for (int i = 0; i < _subProtocols.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(_subProtocols[i]);
                }
                sb.Append("\r\n");
            }

            return sb.ToString();
        }

        private void ThrowIfReadOnly()
        {
            if (_isReadOnly)
                throw new InvalidOperationException("The WebSocket has already been started.");
        }
    }

    /// <summary>
    /// 标准同步 WebSocket 客户端（基于 Win32 WinHTTP WebSocket PAL，支持原生 ws:// 与 wss:// TLS，零 CRT、零 GC、全 ARC 托管）。
    /// </summary>
    public sealed class ClientWebSocket : IDisposable
    {
        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_connect")]
        private static extern long NativeConnect(
            string host,
            int port,
            int isSecure,
            string pathAndQuery,
            string extraHeaders,
            int timeoutMs);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_send")]
        private static extern bool NativeSend(
            long handle,
            byte[] buf,
            int offset,
            int count,
            int msgType,
            int endOfMessage);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_receive")]
        private static extern bool NativeReceive(
            long handle,
            byte[] buf,
            int offset,
            int count,
            out int outCount,
            out int outMsgType,
            out int outEndOfMessage);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_close")]
        private static extern bool NativeClose(
            long handle,
            int closeStatus,
            string reason);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_query_close_status")]
        private static extern bool NativeQueryCloseStatus(
            long handle,
            out int outStatus,
            out string outReason);

        [DllImport("illvm_runtime", EntryPoint = "illvm_ws_dispose")]
        private static extern void NativeDispose(long handle);

        private long _handle;
        private int _state;
        private bool _disposed;
        private WebSocketCloseStatus? _closeStatus;
        private string _closeStatusDescription;
        private readonly ClientWebSocketOptions _options = new ClientWebSocketOptions();

        public WebSocketState State => (WebSocketState)Volatile.Read(ref _state);
        public ClientWebSocketOptions Options => _options;
        public WebSocketCloseStatus? CloseStatus => _closeStatus;
        public string CloseStatusDescription => _closeStatusDescription;

        public void Connect(Uri uri)
        {
            ThrowIfDisposed();
            if (uri == null) throw new ArgumentNullException("uri");
            if (!uri.IsAbsoluteUri)
                throw new ArgumentException("URI must be absolute.", "uri");

            bool isSecure;
            if (uri.Scheme == "ws") isSecure = false;
            else if (uri.Scheme == "wss") isSecure = true;
            else throw new ArgumentException("Only 'ws' and 'wss' schemes are supported.", "uri");

            int prev = Interlocked.CompareExchange(ref _state, (int)WebSocketState.Connecting, (int)WebSocketState.None);
            if (prev != (int)WebSocketState.None)
                throw new InvalidOperationException("The WebSocket has already been started.");

            _options.SetReadOnly();

            int port = uri.Port > 0 ? uri.Port : (isSecure ? 443 : 80);
            int timeoutMs = (int)_options.ConnectTimeout.TotalMilliseconds;
            if (timeoutMs <= 0) timeoutMs = 30000;

            string headers = _options.FormatHeadersForWinHttp();
            long h = NativeConnect(uri.Host, port, isSecure ? 1 : 0, uri.PathAndQuery, headers, timeoutMs);
            if (h == 0L)
            {
                Interlocked.Exchange(ref _state, (int)WebSocketState.Closed);
                throw new WebSocketException(WebSocketError.Faulted, "Unable to connect to the remote WebSocket server: " + uri.OriginalString);
            }

            Interlocked.Exchange(ref _handle, h);
            Interlocked.Exchange(ref _state, (int)WebSocketState.Open);
        }

        public void Send(byte[] buffer, WebSocketMessageType messageType, bool endOfMessage)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            Send(buffer, 0, buffer.Length, messageType, endOfMessage);
        }

        public void Send(byte[] buffer, int offset, int count, WebSocketMessageType messageType, bool endOfMessage)
        {
            ThrowIfDisposed();
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentOutOfRangeException("offset");
            if (messageType != WebSocketMessageType.Text && messageType != WebSocketMessageType.Binary)
                throw new ArgumentException("Send only supports Text and Binary message types.", "messageType");

            WebSocketState st = State;
            if (st != WebSocketState.Open && st != WebSocketState.CloseReceived)
                throw new WebSocketException(WebSocketError.InvalidState, "WebSocket is not in a valid state for sending.");

            long h = Interlocked.Read(ref _handle);
            if (h == 0L)
                throw new WebSocketException(WebSocketError.InvalidState, "WebSocket handle is closed.");

            if (!NativeSend(h, buffer, offset, count, (int)messageType, endOfMessage ? 1 : 0))
            {
                Interlocked.Exchange(ref _state, (int)WebSocketState.Aborted);
                throw new WebSocketException(WebSocketError.NativeError, "WinHTTP WebSocket send failed.");
            }
        }

        public void Send(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage)
        {
            if (buffer.Array == null) throw new ArgumentNullException("buffer");
            Send(buffer.Array, buffer.Offset, buffer.Count, messageType, endOfMessage);
        }

        public void Send(ReadOnlySpan<byte> buffer, WebSocketMessageType messageType, bool endOfMessage)
        {
            byte[] data = buffer.ToArray();
            Send(data, 0, data.Length, messageType, endOfMessage);
        }

        public WebSocketReceiveResult Receive(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException("buffer");
            return Receive(buffer, 0, buffer.Length);
        }

        public WebSocketReceiveResult Receive(byte[] buffer, int offset, int count)
        {
            ThrowIfDisposed();
            if (buffer == null) throw new ArgumentNullException("buffer");
            if (offset < 0 || count < 0 || offset > buffer.Length || count > buffer.Length - offset)
                throw new ArgumentOutOfRangeException("offset");

            WebSocketState st = State;
            if (st != WebSocketState.Open && st != WebSocketState.CloseSent)
                throw new WebSocketException(WebSocketError.InvalidState, "WebSocket is not in a valid state for receiving.");

            long h = Interlocked.Read(ref _handle);
            if (h == 0L)
                throw new WebSocketException(WebSocketError.InvalidState, "WebSocket handle is closed.");

            if (!NativeReceive(h, buffer, offset, count, out int bytesRead, out int msgTypeInt, out int eomInt))
            {
                Interlocked.Exchange(ref _state, (int)WebSocketState.Aborted);
                throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely, "WinHTTP WebSocket receive failed.");
            }

            WebSocketMessageType msgType = (WebSocketMessageType)msgTypeInt;
            if (msgType == WebSocketMessageType.Close)
            {
                WebSocketCloseStatus closeStatus = WebSocketCloseStatus.NormalClosure;
                string closeDesc = string.Empty;
                if (NativeQueryCloseStatus(h, out int nativeStatus, out string nativeReason))
                {
                    if (nativeStatus > 0) closeStatus = (WebSocketCloseStatus)nativeStatus;
                    if (nativeReason != null) closeDesc = nativeReason;
                }

                _closeStatus = closeStatus;
                _closeStatusDescription = closeDesc;

                WebSocketState nextState = (st == WebSocketState.CloseSent)
                    ? WebSocketState.Closed
                    : WebSocketState.CloseReceived;
                Interlocked.Exchange(ref _state, (int)nextState);

                return new WebSocketReceiveResult(0, WebSocketMessageType.Close, true, _closeStatus, _closeStatusDescription);
            }

            return new WebSocketReceiveResult(bytesRead, msgType, eomInt != 0);
        }

        public WebSocketReceiveResult Receive(ArraySegment<byte> buffer)
        {
            if (buffer.Array == null) throw new ArgumentNullException("buffer");
            return Receive(buffer.Array, buffer.Offset, buffer.Count);
        }

        public WebSocketReceiveResult Receive(Span<byte> buffer)
        {
            byte[] tmp = buffer.Length > 0 ? new byte[buffer.Length] : Array.Empty<byte>();
            WebSocketReceiveResult result = Receive(tmp, 0, tmp.Length);
            for (int i = 0; i < result.Count; i++)
            {
                buffer[i] = tmp[i];
            }
            return result;
        }

        public void Close(WebSocketCloseStatus closeStatus, string statusDescription)
        {
            ThrowIfDisposed();
            WebSocketState st = State;
            if (st == WebSocketState.Closed || st == WebSocketState.Aborted || st == WebSocketState.None)
                return;

            long h = Interlocked.Read(ref _handle);
            if (h != 0L)
            {
                if (!NativeClose(h, (int)closeStatus, statusDescription ?? string.Empty))
                {
                    Interlocked.Exchange(ref _state, (int)WebSocketState.Aborted);
                    ReleaseHandle();
                    throw new WebSocketException(WebSocketError.NativeError, "WinHTTP WebSocket close failed.");
                }
            }

            if (!_closeStatus.HasValue)
            {
                _closeStatus = closeStatus;
                _closeStatusDescription = statusDescription;
            }

            Interlocked.Exchange(ref _state, (int)WebSocketState.Closed);
            ReleaseHandle();
        }

        public void Abort()
        {
            if (_disposed) return;
            Interlocked.Exchange(ref _state, (int)WebSocketState.Aborted);
            ReleaseHandle();
        }

        public Threading.Tasks.Task ConnectAsync(Uri uri, Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Threading.Tasks.Task.Run(() => Connect(uri), cancellationToken);
        }

        public Threading.Tasks.Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Threading.Tasks.Task.Run(() => Send(buffer, messageType, endOfMessage), cancellationToken);
        }

        public Threading.Tasks.ValueTask SendAsync(ReadOnlyMemory<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, Threading.CancellationToken cancellationToken)
        {
            byte[] arr = buffer.ToArray();
            return new Threading.Tasks.ValueTask(SendAsync(new ArraySegment<byte>(arr), messageType, endOfMessage, cancellationToken));
        }

        public Threading.Tasks.Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Threading.Tasks.Task.Run(() => Receive(buffer), cancellationToken);
        }

        public Threading.Tasks.Task CloseAsync(WebSocketCloseStatus closeStatus, string statusDescription, Threading.CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Threading.Tasks.Task.Run(() => Close(closeStatus, statusDescription), cancellationToken);
        }

        public Threading.Tasks.Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string statusDescription, Threading.CancellationToken cancellationToken)
            => CloseAsync(closeStatus, statusDescription, cancellationToken);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            WebSocketState st = State;
            if (st != WebSocketState.Aborted)
            {
                Interlocked.Exchange(ref _state, (int)WebSocketState.Closed);
            }
            ReleaseHandle();
        }

        private void ReleaseHandle()
        {
            long h = Interlocked.Exchange(ref _handle, 0L);
            if (h != 0L)
            {
                NativeDispose(h);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException("ClientWebSocket");
        }
    }
}
