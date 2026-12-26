namespace Test.Shared.Cli
{
    using System;
    using System.IO;

    /// <summary>
    /// A stream whose reader is gone: every write fails.
    /// </summary>
    public sealed class BrokenStream : MemoryStream
    {
        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new IOException("Broken pipe");
        }

        /// <inheritdoc />
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            throw new IOException("Broken pipe");
        }
    }
}
