using System.IO;
using System.Threading.Tasks;

namespace System.Net.Security
{
    public abstract class AuthenticatedStream : Stream
    {
        private readonly Stream _innerStream;
        private readonly bool _leaveStreamOpen;

        protected AuthenticatedStream(Stream innerStream, bool leaveInnerStreamOpen)
        {
            if (innerStream == null) throw new ArgumentNullException(nameof(innerStream));
            if (!innerStream.CanRead || !innerStream.CanWrite)
                throw new ArgumentException("The stream must be readable and writable.", nameof(innerStream));
            _innerStream = innerStream;
            _leaveStreamOpen = leaveInnerStreamOpen;
        }

        public bool LeaveInnerStreamOpen => _leaveStreamOpen;

        protected Stream InnerStream => _innerStream;

        public abstract bool IsAuthenticated { get; }
        public abstract bool IsMutuallyAuthenticated { get; }
        public abstract bool IsEncrypted { get; }
        public abstract bool IsSigned { get; }
        public abstract bool IsServer { get; }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_leaveStreamOpen)
            {
                _innerStream.Dispose();
            }
        }

        public override void Dispose()
        {
            Dispose(true);
        }

        public override ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
