namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A body stream that returns each scripted chunk from its own read.
    /// </summary>
    public sealed class ScriptedStream : Stream
    {
        private readonly Queue<ScriptedChunk> _Chunks;
        private byte[] _Current = Array.Empty<byte>();
        private int _At = 0;

        /// <inheritdoc />
        public override bool CanRead
        {
            get { return true; }
        }

        /// <inheritdoc />
        public override bool CanSeek
        {
            get { return false; }
        }

        /// <inheritdoc />
        public override bool CanWrite
        {
            get { return false; }
        }

        /// <inheritdoc />
        public override long Length
        {
            get { throw new NotSupportedException(); }
        }

        /// <inheritdoc />
        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="chunks">Chunks. Not null.</param>
        public ScriptedStream(IEnumerable<ScriptedChunk> chunks)
        {
            ArgumentNullException.ThrowIfNull(chunks);
            _Chunks = new Queue<ScriptedChunk>(chunks);
        }

        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            while (_At >= _Current.Length)
            {
                if (_Chunks.Count < 1) return 0;
                ScriptedChunk next = _Chunks.Dequeue();
                if (next.DelayMs != 0) await Task.Delay(next.DelayMs, cancellationToken).ConfigureAwait(false);
                if (next.Break) throw new IOException("The connection was reset.");
                _Current = next.Data;
                _At = 0;
            }
            int n = Math.Min(buffer.Length, _Current.Length - _At);
            _Current.AsMemory(_At, n).CopyTo(buffer);
            _At += n;
            return n;
        }

        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException("Read asynchronously.");
        }

        /// <inheritdoc />
        public override void Flush()
        {
        }

        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
