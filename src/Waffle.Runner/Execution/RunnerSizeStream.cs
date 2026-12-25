namespace Waffle.Runner.Execution
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Reads another stream up to a number of bytes and fails when there are more.
    /// </summary>
    internal sealed class RunnerSizeStream : Stream
    {
        private readonly Stream _Inner;
        private readonly long _MaxBytes;
        private long _Read = 0;

        public override bool CanRead
        {
            get { return true; }
        }

        public override bool CanSeek
        {
            get { return false; }
        }

        public override bool CanWrite
        {
            get { return false; }
        }

        public override long Length
        {
            get { throw new NotSupportedException(); }
        }

        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        internal RunnerSizeStream(Stream inner, long maxBytes)
        {
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _MaxBytes = RunnerGuard.Range(maxBytes, 1, Int64.MaxValue, nameof(maxBytes));
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return Count(_Inner.Read(buffer, offset, count));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return Count(await _Inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _Inner.Dispose();
            base.Dispose(disposing);
        }

        private int Count(int read)
        {
            _Read += read;
            if (_Read > _MaxBytes) throw new SubjectException("The endpoint returned more than " + (_MaxBytes / 1048576).ToString(CultureInfo.InvariantCulture) + " MB in one response.", null, false);
            return read;
        }
    }
}
