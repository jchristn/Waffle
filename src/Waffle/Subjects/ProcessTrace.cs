namespace Waffle.Subjects
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Times the start of a process and each line it writes, while its output is read. Used once.
    /// </summary>
    internal sealed class ProcessTrace
    {
        private readonly Action<string, double> _Line;
        private long _Started = 0;

        internal DateTime? StartedUtc { get; private set; }

        internal double? StartMs { get; private set; }

        /// <summary>
        /// Instantiate the trace.
        /// </summary>
        /// <param name="line">Receives each line that is not blank and the milliseconds since the process was started.</param>
        internal ProcessTrace(Action<string, double> line)
        {
            _Line = Guard.NotNull(line, nameof(line));
        }

        internal void Starting()
        {
            StartedUtc = DateTime.UtcNow;
            _Started = Stopwatch.GetTimestamp();
        }

        internal void Started()
        {
            StartMs = Stopwatch.GetElapsedTime(_Started).TotalMilliseconds;
        }

        /// <summary>
        /// Read everything, as ReadToEndAsync does.
        /// </summary>
        internal async Task<string> ReadAsync(StreamReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            StringBuilder all = new StringBuilder();
            char[] buffer = new char[4096];
            int start = 0;
            while (true)
            {
                int n = await reader.ReadAsync(buffer.AsMemory(), CancellationToken.None).ConfigureAwait(false);
                if (n < 1) break;
                double now = Stopwatch.GetElapsedTime(_Started).TotalMilliseconds;
                int before = all.Length;
                // The rest of a very long output is read and dropped, so that the process never waits for a full pipe.
                n = Math.Min(n, ProcessRunner.MaxOutputChars - before);
                all.Append(buffer, 0, n);
                for (int i = 0; i < n; i++)
                {
                    if (buffer[i] != '\n') continue;
                    Report(all.ToString(start, before + i - start), now);
                    start = before + i + 1;
                }
            }
            if (start < all.Length) Report(all.ToString(start, all.Length - start), Stopwatch.GetElapsedTime(_Started).TotalMilliseconds);
            return all.ToString();
        }

        private void Report(string line, double offsetMs)
        {
            string text = line.TrimEnd('\r');
            if (!String.IsNullOrWhiteSpace(text)) _Line(text, offsetMs);
        }
    }
}
