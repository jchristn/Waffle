namespace Waffle.Cli.Console
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;

    /// <summary>
    /// Writes messages for a person, and goes on without them when nobody can read them any more: the terminal of a run was
    /// closed, but its report still has to be written. As thread safe as the writer it wraps.
    /// </summary>
    public sealed class MessageWriter : TextWriter
    {
        private readonly TextWriter _Inner;

        /// <inheritdoc />
        public override Encoding Encoding
        {
            get { return _Inner.Encoding; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Writer to use. Not null. It is not disposed.</param>
        /// <exception cref="ArgumentNullException">inner is null.</exception>
        public MessageWriter(TextWriter inner)
        {
            ArgumentNullException.ThrowIfNull(inner);
            _Inner = inner;
        }

        /// <inheritdoc />
        public override void Write(char value)
        {
            Try(() => _Inner.Write(value));
        }

        /// <inheritdoc />
        public override void Write(string? value)
        {
            Try(() => _Inner.Write(value));
        }

        /// <inheritdoc />
        public override void Write(char[] buffer, int index, int count)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(count, buffer.Length - index);
            Try(() => _Inner.Write(buffer, index, count));
        }

        /// <inheritdoc />
        public override void WriteLine()
        {
            Try(() => _Inner.WriteLine());
        }

        /// <inheritdoc />
        public override void WriteLine(string? value)
        {
            Try(() => _Inner.WriteLine(value));
        }

        /// <inheritdoc />
        public override Task WriteAsync(string? value)
        {
            Write(value);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override Task WriteLineAsync()
        {
            WriteLine();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override Task WriteLineAsync(string? value)
        {
            WriteLine(value);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public override void Flush()
        {
            Try(_Inner.Flush);
        }

        /// <inheritdoc />
        public override Task FlushAsync()
        {
            Flush();
            return Task.CompletedTask;
        }

        private static void Try(Action write)
        {
            try
            {
                write();
            }
            catch (IOException)
            {
                // Nobody is there to read it.
            }
        }
    }
}
