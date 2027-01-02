namespace Waffle.Subjects.Api.Streaming
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads the data of server-sent events. Comments and other fields are skipped; several data lines of one event are
    /// joined with a line feed. An event that the stream ends without finishing is still returned, because some servers
    /// omit the last blank line.
    /// </summary>
    internal sealed class SseReader : IStreamReader
    {
        private readonly StreamReader _Reader;
        private bool _Ended = false;

        internal SseReader(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            _Reader = new StreamReader(stream, new UTF8Encoding(false), true, 4096, true);
        }

        /// <summary>
        /// Read the next event.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Its data, or null at the end of the stream.</returns>
        public async Task<string?> ReadAsync(CancellationToken token)
        {
            StringBuilder? data = null;
            while (!_Ended)
            {
                string? line = await _Reader.ReadLineAsync(token).ConfigureAwait(false);
                if (line == null)
                {
                    _Ended = true;
                    break;
                }
                if (line.Length == 0)
                {
                    if (data != null) return data.ToString();
                    continue;
                }
                if (!line.StartsWith("data", StringComparison.Ordinal) || (line.Length > 4 && line[4] != ':')) continue;
                string value = line.Length > 5 ? line.Substring(line[5] == ' ' ? 6 : 5) : "";
                if (data == null) data = new StringBuilder(value);
                else data.Append('\n').Append(value);
            }
            return data?.ToString();
        }
    }
}
