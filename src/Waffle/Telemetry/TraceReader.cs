namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads a trace file, also one that a crash cut short. Lines that cannot be read are counted and skipped. Memory use
    /// does not grow with the size of the file. Reads once; not thread safe.
    /// </summary>
    public sealed class TraceReader : IDisposable
    {
        private const int _MaxLineBytes = 256 * 1024 * 1024;

        private readonly Stream _Stream;
        private readonly Dictionary<string, string> _Dimensions = new Dictionary<string, string>(StringComparer.Ordinal);
        private bool _Started = false;

        /// <summary>
        /// Lines read so far that were not a telemetry record. Default 0.
        /// </summary>
        public long DamagedLines { get; private set; }

        /// <summary>
        /// Records skipped so far because a newer version of Waffle wrote them. Default 0.
        /// </summary>
        public long UnknownRecords { get; private set; }

        /// <summary>
        /// Whether the file ended in the middle of a line or of its compressed data. Known when reading has finished.
        /// </summary>
        public bool Truncated { get; private set; }

        /// <summary>
        /// Whether the final record of the run was found. Known when reading has finished. When false, the run was killed or
        /// its telemetry was cut off.
        /// </summary>
        public bool RunFinished { get; private set; }

        /// <summary>
        /// Dimension of each case read so far, by case id. A case is known before the records below it are returned.
        /// </summary>
        public IReadOnlyDictionary<string, string> Dimensions
        {
            get { return _Dimensions; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="stream">JSON lines, compressed with gzip or not. Not null, readable. Disposed with the reader.</param>
        /// <exception cref="ArgumentNullException">Stream is null.</exception>
        /// <exception cref="ArgumentException">Stream cannot be read.</exception>
        public TraceReader(Stream stream)
        {
            ArgumentNullException.ThrowIfNull(stream);
            if (!stream.CanRead) throw new ArgumentException("The stream cannot be read.", nameof(stream));
            _Stream = stream;
        }

        /// <summary>
        /// Open a trace file.
        /// </summary>
        /// <param name="path">Path. Not blank.</param>
        /// <returns>Reader.</returns>
        /// <exception cref="ArgumentNullException">Path is null.</exception>
        /// <exception cref="ArgumentException">Path is blank.</exception>
        /// <exception cref="IOException">The file cannot be opened.</exception>
        public static TraceReader Open(string path)
        {
            Guard.NotBlank(path, nameof(path));
            return new TraceReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, true));
        }

        /// <summary>
        /// Every piece of work once, as it was when it ended. Work that never ended follows at the end with status
        /// Interrupted, and the run comes last.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        /// <exception cref="InvalidOperationException">The reader was used before.</exception>
        public async IAsyncEnumerable<TelemetryRecord> ReadAsync([EnumeratorCancellation] CancellationToken token = default)
        {
            Dictionary<string, TelemetryRecord> open = new Dictionary<string, TelemetryRecord>(StringComparer.Ordinal);
            Dictionary<string, TelemetryRecord> runs = new Dictionary<string, TelemetryRecord>(StringComparer.Ordinal);
            await foreach (TelemetryRecord r in ReadRawAsync(token).ConfigureAwait(false))
            {
                if (r is RunTelemetry)
                {
                    // A resumed run is written again by each part; the last one counts.
                    TelemetryRecord? earlier;
                    if (r.Status != TelemetryStatusEnum.Running || !runs.TryGetValue(r.Id, out earlier) || earlier.Status == TelemetryStatusEnum.Running) runs[r.Id] = r;
                    continue;
                }
                if (r.Status == TelemetryStatusEnum.Running)
                {
                    open[r.Id] = r;
                    continue;
                }
                open.Remove(r.Id);
                yield return r;
            }
            foreach (TelemetryRecord r in open.Values.OrderBy(x => x.Sequence).Concat(runs.Values))
            {
                if (r.Status == TelemetryStatusEnum.Running) r.Status = TelemetryStatusEnum.Interrupted;
                yield return r;
            }
        }

        /// <summary>
        /// The records as they were written. Work that has children appears twice: when it began, with status Running, and
        /// when it ended.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        /// <exception cref="InvalidOperationException">The reader was used before.</exception>
        public async IAsyncEnumerable<TelemetryRecord> ReadRawAsync([EnumeratorCancellation] CancellationToken token = default)
        {
            if (_Started) throw new InvalidOperationException("A trace reader reads its file once.");
            _Started = true;
            byte[] buffer = new byte[65536];
            int first = await FillAsync(_Stream, buffer, 2, token).ConfigureAwait(false);
            Stream head = new MemoryStream(buffer, 0, first, false);
            bool compressed = first == 2 && buffer[0] == 0x1f && buffer[1] == 0x8b;
            using (TracePrefixStream whole = new TracePrefixStream(head, _Stream))
            using (Stream source = compressed ? new GZipStream(whole, CompressionMode.Decompress) : whole)
            {
                byte[] block = new byte[65536];
                using (MemoryStream line = new MemoryStream())
                {
                    bool skipping = false;
                    while (true)
                    {
                        int count;
                        try
                        {
                            count = await source.ReadAsync(block, token).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is InvalidDataException || ex is EndOfStreamException)
                        {
                            Truncated = true;
                            break;
                        }
                        if (count == 0) break;
                        int start = 0;
                        while (start < count)
                        {
                            int end = Array.IndexOf(block, (byte)'\n', start, count - start);
                            int stop = end < 0 ? count : end;
                            if (line.Length + stop - start > _MaxLineBytes) skipping = true;
                            if (!skipping) line.Write(block, start, stop - start);
                            start = stop + 1;
                            if (end < 0) break;
                            TelemetryRecord? r = null;
                            if (skipping) DamagedLines++;
                            else r = Parse(line);
                            skipping = false;
                            line.SetLength(0);
                            if (r != null) yield return r;
                        }
                    }
                    if (line.Length > 0 || skipping)
                    {
                        // The last line has no line break: an exported file, or one cut short.
                        long damaged = DamagedLines;
                        TelemetryRecord? r = skipping ? null : Parse(line);
                        if (r != null) yield return r;
                        else Truncated = true;
                        DamagedLines = damaged;
                    }
                }
            }
        }

        /// <summary>
        /// Close the file.
        /// </summary>
        public void Dispose()
        {
            _Stream.Dispose();
        }

        private static async Task<int> FillAsync(Stream stream, byte[] buffer, int count, CancellationToken token)
        {
            int read = 0;
            while (read < count)
            {
                int n = await stream.ReadAsync(buffer.AsMemory(read, count - read), token).ConfigureAwait(false);
                if (n == 0) break;
                read += n;
            }
            return read;
        }

        private TelemetryRecord? Parse(MemoryStream line)
        {
            ReadOnlySpan<byte> json = line.GetBuffer().AsSpan(0, (int)line.Length);
            if (json.Trim((byte)' ').Trim((byte)'\r').Length == 0) return null;
            try
            {
                TelemetryRecord? r = TelemetryJson.Deserialize(json);
                if (r == null) UnknownRecords++;
                else if (r is RunTelemetry) RunFinished = r.Status != TelemetryStatusEnum.Running;
                else if (r is CaseTelemetry c && c.CaseId != null && c.Dimension != null) _Dimensions[c.CaseId] = c.Dimension;
                return r;
            }
            catch (JsonException)
            {
                DamagedLines++;
                return null;
            }
        }
    }
}
