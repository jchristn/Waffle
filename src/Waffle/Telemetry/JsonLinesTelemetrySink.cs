namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.IO.Compression;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Writes records to a gzip file with one JSON object per line. Every batch is a complete gzip member, so whatever was
    /// written before a crash can be read, and a batch whose write failed is removed before it is written again.
    /// Not for concurrent calls, which the recorder never makes.
    /// </summary>
    public sealed class JsonLinesTelemetrySink : ITelemetrySink, IAsyncDisposable
    {
        /// <summary>
        /// Usual end of a trace file's name.
        /// </summary>
        public const string Extension = ".trace.jsonl.gz";

        private readonly string _Path;
        private readonly bool _Append;
        private FileStream? _File = null;
        private long _GoodLength = 0;
        private bool _Closed = false;

        /// <summary>
        /// Path of the file.
        /// </summary>
        public string FilePath
        {
            get { return _Path; }
        }

        /// <summary>
        /// Instantiate. The file and its folder are created when the first records arrive.
        /// </summary>
        /// <param name="path">Path of the file. Not blank.</param>
        /// <param name="append">Default false: replace an existing file. True for a resumed run: keep the records that can be
        /// read from it and add to them.</param>
        /// <exception cref="ArgumentNullException">Path is null.</exception>
        /// <exception cref="ArgumentException">Path is blank.</exception>
        public JsonLinesTelemetrySink(string path, bool append = false)
        {
            _Path = Path.GetFullPath(Guard.NotBlank(path, nameof(path)));
            _Append = append;
        }

        /// <summary>
        /// Path of the trace that belongs to a report: the report's name with .trace.jsonl.gz in place of .json.
        /// </summary>
        /// <param name="reportPath">Path of the report. Not blank.</param>
        /// <returns>Path of the trace.</returns>
        /// <exception cref="ArgumentNullException">Path is null.</exception>
        /// <exception cref="ArgumentException">Path is blank.</exception>
        public static string PathFor(string reportPath)
        {
            Guard.NotBlank(reportPath, nameof(reportPath));
            return (reportPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? reportPath.Substring(0, reportPath.Length - 5) : reportPath) + Extension;
        }

        /// <inheritdoc />
        /// <exception cref="ObjectDisposedException">The sink was completed.</exception>
        /// <exception cref="IOException">The file could not be written.</exception>
        public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(records);
            ObjectDisposedException.ThrowIf(_Closed, this);
            byte[] member = Compress(records);
            _File ??= await OpenAsync(token).ConfigureAwait(false);
            if (_File.Length != _GoodLength) _File.SetLength(_GoodLength);
            _File.Position = _GoodLength;
            await _File.WriteAsync(member, token).ConfigureAwait(false);
            await _File.FlushAsync(token).ConfigureAwait(false);
            _GoodLength += member.Length;
        }

        /// <inheritdoc />
        public async Task CompleteAsync(CancellationToken token)
        {
            await DisposeAsync().ConfigureAwait(false);
        }

        /// <summary>
        /// Close the file.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            _Closed = true;
            FileStream? file = _File;
            _File = null;
            if (file == null) return;
            if (file.Length != _GoodLength) file.SetLength(_GoodLength);
            await file.DisposeAsync().ConfigureAwait(false);
        }

        private static byte[] Compress(IReadOnlyList<TelemetryRecord> records)
        {
            using (MemoryStream buffer = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(buffer, CompressionLevel.Optimal, true))
                {
                    foreach (TelemetryRecord r in records)
                    {
                        gzip.Write(TelemetryJson.Serialize(r));
                        gzip.WriteByte((byte)'\n');
                    }
                }
                return buffer.ToArray();
            }
        }

        private async Task<FileStream> OpenAsync(CancellationToken token)
        {
            string? folder = Path.GetDirectoryName(_Path);
            if (!String.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            if (_Append && File.Exists(_Path)) await RepairAsync(token).ConfigureAwait(false);
            FileStream file = new FileStream(_Path, _Append ? FileMode.OpenOrCreate : FileMode.Create, FileAccess.Write, FileShare.Read, 1, true);
            _GoodLength = file.Length;
            return file;
        }

        /// <summary>
        /// A crash can leave half a member at the end, and nothing after that could be read. Write the readable records anew.
        /// </summary>
        private async Task RepairAsync(CancellationToken token)
        {
            string temporary = _Path + ".tmp";
            try
            {
                await using (FileStream output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                using (TraceReader reader = TraceReader.Open(_Path))
                {
                    List<TelemetryRecord> batch = new List<TelemetryRecord>();
                    await foreach (TelemetryRecord r in reader.ReadRawAsync(token).ConfigureAwait(false))
                    {
                        batch.Add(r);
                        if (batch.Count < 256) continue;
                        await output.WriteAsync(Compress(batch), token).ConfigureAwait(false);
                        batch.Clear();
                    }
                    if (batch.Count > 0) await output.WriteAsync(Compress(batch), token).ConfigureAwait(false);
                }
                File.Move(temporary, _Path, true);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
