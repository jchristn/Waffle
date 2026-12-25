namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A read-only stream that counts bytes and notes when the first one arrived.
    /// </summary>
    internal sealed class MeasuredStream : Stream
    {
        private readonly Stream _Inner;

        internal long Count { get; private set; } = 0;

        internal long? FirstByteTimestamp { get; private set; } = null;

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

        internal MeasuredStream(Stream inner)
        {
            _Inner = Guard.NotNull(inner, nameof(inner));
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return Note(_Inner.Read(buffer, offset, count));
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return Note(await _Inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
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

        private int Note(int read)
        {
            if (read > 0)
            {
                FirstByteTimestamp ??= Stopwatch.GetTimestamp();
                Count += read;
            }
            return read;
        }
    }
}
