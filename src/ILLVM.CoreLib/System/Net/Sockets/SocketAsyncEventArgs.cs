using System.Collections.Generic;

namespace System.Net.Sockets
{
    public class SocketAsyncEventArgs : EventArgs, IDisposable
    {
        private byte[] _buffer;
        private int _offset;
        private int _count;
        private Memory<byte> _memoryBuffer;
        private IList<ArraySegment<byte>> _bufferList;
        private bool _disposed;

        public SocketAsyncEventArgs() { }
        public SocketAsyncEventArgs(bool unsafeSuppressExecutionContextFlow) { }

        public event EventHandler<SocketAsyncEventArgs> Completed;

        public Socket AcceptSocket { get; set; }
        public Socket ConnectSocket { get; internal set; }
        public Exception ConnectByNameError { get; internal set; }
        public bool DisconnectReuseSocket { get; set; }
        public SocketAsyncOperation LastOperation { get; internal set; }
        public EndPoint RemoteEndPoint { get; set; }
        public IPPacketInformation ReceiveMessageFromPacketInfo { get; internal set; }
        public SendPacketsElement[] SendPacketsElements { get; set; }
        public TransmitFileOptions SendPacketsFlags { get; set; }
        public int SendPacketsSendSize { get; set; }
        public SocketError SocketError { get; set; }
        public SocketFlags SocketFlags { get; set; }
        public object UserToken { get; set; }
        public int BytesTransferred { get; internal set; }

        public byte[] Buffer => _buffer;
        public int Offset => _offset;
        public int Count => _count;
        public Memory<byte> MemoryBuffer => _memoryBuffer;

        public IList<ArraySegment<byte>> BufferList
        {
            get => _bufferList;
            set
            {
                if (value != null && (_buffer != null || !_memoryBuffer.IsEmpty))
                    throw new ArgumentException("Cannot set BufferList when Buffer is already set.");
                _bufferList = value;
            }
        }

        public void SetBuffer(byte[] buffer, int offset, int count)
        {
            if (buffer == null)
            {
                _buffer = null;
                _offset = 0;
                _count = 0;
                _memoryBuffer = Memory<byte>.Empty;
                return;
            }
            if (_bufferList != null)
                throw new ArgumentException("Cannot set Buffer when BufferList is already set.");
            if (offset < 0 || offset > buffer.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || count > buffer.Length - offset) throw new ArgumentOutOfRangeException("count");
            _buffer = buffer;
            _offset = offset;
            _count = count;
            _memoryBuffer = new Memory<byte>(buffer, offset, count);
        }

        public void SetBuffer(int offset, int count)
        {
            if (_buffer == null) throw new InvalidOperationException("No buffer is currently set.");
            if (offset < 0 || offset > _buffer.Length) throw new ArgumentOutOfRangeException("offset");
            if (count < 0 || count > _buffer.Length - offset) throw new ArgumentOutOfRangeException("count");
            _offset = offset;
            _count = count;
            _memoryBuffer = new Memory<byte>(_buffer, offset, count);
        }

        public void SetBuffer(Memory<byte> buffer)
        {
            if (_bufferList != null && !buffer.IsEmpty)
                throw new ArgumentException("Cannot set Buffer when BufferList is already set.");
            _buffer = null;
            _offset = 0;
            _count = buffer.Length;
            _memoryBuffer = buffer;
        }

        protected virtual void OnCompleted(SocketAsyncEventArgs e)
        {
            Completed?.Invoke(this, e);
        }

        internal void Complete(SocketAsyncOperation op, SocketError error, int bytesTransferred)
        {
            LastOperation = op;
            SocketError = error;
            BytesTransferred = bytesTransferred;
            OnCompleted(this);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _buffer = null;
                _bufferList = null;
                _memoryBuffer = Memory<byte>.Empty;
            }
        }
    }
}
