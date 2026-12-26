namespace Waffle.Runner.Spool
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Collects the records of one attempt, removes secrets and writes them to the spool in batches. When memory or disk
    /// runs low it drops content first and records second, and counts what it dropped. Thread safe.
    /// </summary>
    public class RunnerRecordWriter : IRunnerRecordWriter, IDisposable
    {
        /// <summary>
        /// Kind of the record that holds the report.
        /// </summary>
        public const string ReportKind = "report";

        /// <summary>
        /// Kind of the record that holds the results of task packs.
        /// </summary>
        public const string PacksKind = "packs";

        private const int _MaxInlineBytes = 512 * 1024;
        private const int _MaxBatchChars = 1024 * 1024;
        private const int _FlushChars = 256 * 1024;
        private const long _MaxQueuedChars = 32 * 1024 * 1024;
        private readonly object _Lock = new object();
        private readonly object _FlushLock = new object();
        private readonly RunnerSpool _Spool;
        private readonly RunnerSpoolBudget _Budget;
        private readonly RunnerSecrets _Secrets;
        private readonly IRunnerLog _Log;
        private readonly Action _Written;
        private readonly int _Attempt;
        private readonly bool _CaptureContent;
        private readonly TimeSpan _Interval;
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly SemaphoreSlim _Hurry = new SemaphoreSlim(0, 1);
        private readonly Task _Loop;
        private readonly HashSet<string> _Waiting = new HashSet<string>(StringComparer.Ordinal);
        private List<KeyValuePair<RunnerRecord, string?>> _Queue = new List<KeyValuePair<RunnerRecord, string?>>();
        private long _QueuedChars = 0;
        private long _QueuedBytes = 0;
        private long _Sequence = 0;
        private long _DroppedRecords = 0;
        private long _DroppedContent = 0;
        private long _LastLost = 0;
        private bool _Disposed = false;

        /// <summary>
        /// Records made, including dropped ones.
        /// </summary>
        public long Records
        {
            get { lock (_Lock) return _Sequence; }
        }

        /// <summary>
        /// Records dropped.
        /// </summary>
        public long DroppedRecords
        {
            get { lock (_Lock) return _DroppedRecords; }
        }

        /// <summary>
        /// Records whose content was dropped for lack of space.
        /// </summary>
        public long DroppedContent
        {
            get { lock (_Lock) return _DroppedContent; }
        }

        /// <summary>
        /// Instantiate and start the timer.
        /// </summary>
        /// <param name="spool">Spool. Not null.</param>
        /// <param name="budget">Shared limit. Not null.</param>
        /// <param name="secrets">Known secrets. Not null.</param>
        /// <param name="log">Log. Not null.</param>
        /// <param name="attempt">Attempt, at least 1.</param>
        /// <param name="captureContent">Whether content may be recorded.</param>
        /// <param name="interval">Longest time a record waits in memory. Above zero.</param>
        /// <param name="written">Called after a batch was written. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Attempt or interval is out of range.</exception>
        public RunnerRecordWriter(RunnerSpool spool, RunnerSpoolBudget budget, RunnerSecrets secrets, IRunnerLog log, int attempt, bool captureContent, TimeSpan interval, Action written)
        {
            _Spool = RunnerGuard.NotNull(spool, nameof(spool));
            _Budget = RunnerGuard.NotNull(budget, nameof(budget));
            _Secrets = RunnerGuard.NotNull(secrets, nameof(secrets));
            _Log = RunnerGuard.NotNull(log, nameof(log));
            _Written = RunnerGuard.NotNull(written, nameof(written));
            _Attempt = RunnerGuard.Range(attempt, 1, 1000000, nameof(attempt));
            _CaptureContent = captureContent;
            _Interval = RunnerGuard.Range(interval, TimeSpan.FromMilliseconds(1), TimeSpan.FromDays(1), nameof(interval));
            _Loop = Task.Run(LoopAsync);
        }

        /// <inheritdoc />
        public void Write(string kind, string json, string? jsonWithoutContent)
        {
            Enqueue(null, kind, json, jsonWithoutContent);
        }

        /// <inheritdoc />
        public bool WriteOnce(string key, string kind, string json, string? jsonWithoutContent)
        {
            RunnerGuard.Text(key, 4096, nameof(key));
            // Case ids can hold any character, and the spool wants short plain keys.
            return Enqueue(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)), 0, 16), kind, json, jsonWithoutContent);
        }

        /// <summary>
        /// Write everything collected, then the report.
        /// </summary>
        /// <param name="json">Report as JSON. Not null.</param>
        /// <returns>False when there was no room for it.</returns>
        /// <exception cref="ArgumentNullException">Json is null.</exception>
        /// <exception cref="IOException">It could not be written.</exception>
        public bool WriteReport(string json)
        {
            return WriteResult(ReportKind, json);
        }

        /// <summary>
        /// Write everything collected, then the results of task packs.
        /// </summary>
        /// <param name="json">Results as JSON. Not null.</param>
        /// <returns>False when there was no room for them.</returns>
        /// <exception cref="ArgumentNullException">Json is null.</exception>
        /// <exception cref="IOException">They could not be written.</exception>
        public bool WritePacks(string json)
        {
            return WriteResult(PacksKind, json);
        }

        /// <summary>
        /// Write everything collected so far to the spool.
        /// </summary>
        public void Flush()
        {
            lock (_FlushLock)
            {
                List<KeyValuePair<RunnerRecord, string?>> records;
                long queued;
                lock (_Lock)
                {
                    if (_Queue.Count < 1) return;
                    records = _Queue;
                    _Queue = new List<KeyValuePair<RunnerRecord, string?>>();
                    _QueuedChars = 0;
                    queued = _QueuedBytes;
                    _QueuedBytes = 0;
                }
                List<RunnerRecord> batch = new List<RunnerRecord>();
                List<string> keys = new List<string>();
                long size = 0;
                foreach (KeyValuePair<RunnerRecord, string?> record in records)
                {
                    foreach (RunnerRecord part in RunnerRecordAssembler.Split(record.Key, _MaxInlineBytes))
                    {
                        // The size as it is written, so that a batch stays below the message limit in every language.
                        long length = part.Chunk == null ? RunnerProtocol.SizeOf(part.Data!.Value) : part.Chunk.Content.Length;
                        if (batch.Count > 0 && (batch.Count >= 500 || size + length > _MaxBatchChars))
                        {
                            Append(batch, keys);
                            batch = new List<RunnerRecord>();
                            keys = new List<string>();
                            size = 0;
                        }
                        batch.Add(part);
                        size += length;
                    }
                    // The key goes with the last part: a record counts as written when all of it is.
                    if (record.Value != null) keys.Add(record.Value);
                }
                if (batch.Count > 0) Append(batch, keys);
                // Released only now, when the spool counts them, so that they are never missing from the total.
                _Budget.Queue(-queued);
            }
            _Written();
        }

        /// <summary>
        /// Stop the timer. Call Flush first to keep what was collected.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Stop the timer.
        /// </summary>
        /// <param name="disposing">Whether called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!disposing) return;
            lock (_Lock)
            {
                if (_Disposed) return;
                _Disposed = true;
                _Budget.Queue(-_QueuedBytes);
                _QueuedBytes = 0;
            }
            _Stop.Cancel();
        }

        private bool Enqueue(string? key, string kind, string json, string? jsonWithoutContent)
        {
            RunnerGuard.Id(kind, nameof(kind));
            ArgumentNullException.ThrowIfNull(json);
            if (kind == ReportKind || kind == PacksKind) throw new ArgumentException("The runner writes the " + kind + " record itself.", nameof(kind));
            string text = _CaptureContent || jsonWithoutContent == null ? json : jsonWithoutContent;
            bool hurry;
            lock (_Lock)
            {
                if (_Disposed) return false;
                if (key != null && (_Waiting.Contains(key) || _Spool.HasKey(key))) return false;
                _Sequence++;
                JsonElement data = Parse(text);
                long bytes = RunnerProtocol.SizeOf(data);
                RunnerSpoolRoomEnum room = _Budget.RoomFor(bytes);
                bool reduced = false;
                if (room == RunnerSpoolRoomEnum.NoContent && _CaptureContent && jsonWithoutContent != null)
                {
                    text = jsonWithoutContent;
                    data = Parse(text);
                    bytes = RunnerProtocol.SizeOf(data);
                    reduced = true;
                    _DroppedContent++;
                }
                if (room >= RunnerSpoolRoomEnum.NoRecords || _QueuedChars + text.Length > _MaxQueuedChars)
                {
                    if (_DroppedRecords++ == 0) _Log.Write(RunnerLogLevelEnum.Warning, "Records are being dropped, because too many wait to be sent.");
                    return true;
                }
                RunnerRecord record = new RunnerRecord { Attempt = _Attempt, Sequence = _Sequence, Kind = kind, Data = data, ContentDropped = reduced };
                _Queue.Add(new KeyValuePair<RunnerRecord, string?>(record, key));
                if (key != null) _Waiting.Add(key);
                _QueuedChars += text.Length;
                // Records waiting in memory will need room on disk, so they count toward the limit already.
                _QueuedBytes += bytes;
                _Budget.Queue(bytes);
                hurry = _QueuedChars >= _FlushChars;
            }
            if (hurry) Hurry();
            return true;
        }

        private bool WriteResult(string kind, string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            RunnerRecord record;
            lock (_Lock)
            {
                _Sequence++;
                record = new RunnerRecord { Attempt = _Attempt, Sequence = _Sequence, Kind = kind, Data = Parse(json) };
            }
            Flush();
            List<RunnerRecord> parts = RunnerRecordAssembler.Split(record, _MaxInlineBytes);
            long size = 0;
            foreach (RunnerRecord p in parts) size += p.Chunk == null ? RunnerProtocol.SizeOf(p.Data!.Value) : p.Chunk.Content.Length;
            if (_Budget.RoomFor(size) == RunnerSpoolRoomEnum.Full)
            {
                lock (_Lock) _DroppedRecords++;
                _Log.Write(RunnerLogLevelEnum.Error, "The " + (kind == ReportKind ? "report was" : "task pack results were") + " dropped, because the space for unsent messages is used up.");
                return false;
            }
            foreach (RunnerRecord part in parts) _Spool.Append(new RunnerTelemetryBatch { Records = new List<RunnerRecord> { part } });
            _Written();
            return true;
        }

        private JsonElement Parse(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(_Secrets.ScrubJson(json), new JsonDocumentOptions { MaxDepth = 256 })) return doc.RootElement.Clone();
        }

        private void Append(List<RunnerRecord> records, List<string> keys)
        {
            try
            {
                _Spool.Append(new RunnerTelemetryBatch { Records = records }, keys);
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is RunnerProtocolException)
            {
                lock (_Lock)
                {
                    // Parts of one record can be in several batches. It is lost once.
                    foreach (RunnerRecord record in records)
                    {
                        if (record.Sequence <= _LastLost) continue;
                        _LastLost = record.Sequence;
                        _DroppedRecords++;
                    }
                }
                _Log.Write(RunnerLogLevelEnum.Error, "Records were lost: " + ex.Message);
            }
            lock (_Lock) _Waiting.ExceptWith(keys);
        }

        private void Hurry()
        {
            try { _Hurry.Release(); }
            catch (SemaphoreFullException) { }
        }

        private async Task LoopAsync()
        {
            try
            {
                while (true)
                {
                    await _Hurry.WaitAsync(_Interval, _Stop.Token).ConfigureAwait(false);
                    Flush();
                }
            }
            catch (OperationCanceledException)
            {
                // Disposed.
            }
        }
    }
}
