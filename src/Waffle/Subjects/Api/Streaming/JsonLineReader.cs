namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads newline-delimited JSON: each line that is not blank is one event.
    /// </summary>
    internal sealed class JsonLineReader : IStreamReader
    {
        private readonly StreamReader _Reader;

        internal JsonLineReader(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            _Reader = new StreamReader(stream, new UTF8Encoding(false), true, 4096, true);
        }

        public async Task<string?> ReadAsync(CancellationToken token)
        {
            while (true)
            {
                string? line = await _Reader.ReadLineAsync(token).ConfigureAwait(false);
                if (line == null || !String.IsNullOrWhiteSpace(line)) return line;
            }
        }
    }
}
