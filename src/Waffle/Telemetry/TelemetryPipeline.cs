namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using Waffle.Reporting;

    /// <summary>
    /// Carries records from the run to the sink. Enqueue only takes a short lock. One background task prepares records and
    /// puts them in the ready queue, or on disk when the sink is behind. A second one gives them to the sink in order.
    /// Thread safe.
    /// </summary>
    internal sealed class TelemetryPipeline
    {
        // Records beyond this wait on disk, not in memory.
        private const int _MaxReady = 10000;

        // Content that a prepared record still has is content to keep.
        private static readonly TelemetryPolicy _Prepared = new TelemetryPolicy(TelemetryLevelEnum.Full, true, TranscriptRetentionEnum.All);

        private readonly TelemetryOptions _Options;
        private readonly TelemetryPreparer _Preparer;
        private readonly ITelemetrySink _Sink;
        private readonly Channel<TelemetryItem> _Intake;
        private readonly object _IntakeLock = new object();
        private readonly object _ReadyLock = new object();
        private readonly Queue<TelemetryItem> _Ready = new Queue<TelemetryItem>();
        private readonly SemaphoreSlim _Signal = new SemaphoreSlim(0, 1);
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly TelemetrySpool _Spool;
        private readonly List<string> _Warnings = new List<string>();
        private readonly Task _Pump;
        private readonly Task _Delivery;
        private long _Sequence = 0;
        private long _IntakeBytes = 0;
        private long _ReadyBytes = 0;
        private long _Delivered = 0;
        private long _DroppedContent = 0;
        private long _Spooled = 0;
        private long _SinkFailures = 0;
        private bool _Closed = false;
        private bool _PumpDone = false;
        private bool _SpoolBroken = false;

        internal TelemetryPipeline(TelemetryOptions options, TelemetryPreparer preparer, ITelemetrySink sink)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(preparer);
            ArgumentNullException.ThrowIfNull(sink);
            _Options = options;
            _Preparer = preparer;
            _Sink = sink;
            _Spool = new TelemetrySpool(options.SpoolDirectory, options.MaxSpoolBytes);
            _Intake = Channel.CreateBounded<TelemetryItem>(new BoundedChannelOptions(options.QueueCapacity) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });

            // The background tasks must not inherit the caller's trace context.
            using (ExecutionContext.SuppressFlow())
            {
                _Pump = Task.Run(PumpAsync);
                _Delivery = Task.Run(DeliverAllAsync);
            }
        }

        /// <summary>
        /// Hand over a record. Never waits for storage.
        /// </summary>
        internal void Enqueue(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial)
        {
            ArgumentNullException.ThrowIfNull(record);
            ArgumentNullException.ThrowIfNull(policy);
            long size = TelemetryAccess.ContentSize(record);
            lock (_IntakeLock)
            {
                record.Sequence = ++_Sequence;
                if (_Closed) return;
                if (size > 0 && _IntakeBytes + size > _Options.MaxQueuedContentBytes)
                {
                    DropContent(record, policy, failedTrial);
                    size = 0;
                }
                if (_Intake.Writer.TryWrite(new TelemetryItem(record, policy, failedTrial, size))) _IntakeBytes += size;
            }
        }

        internal void Warn(string message)
        {
            string text = _Preparer.Redact(message);
            lock (_Warnings)
                if (_Warnings.Count < 100 && !_Warnings.Contains(text)) _Warnings.Add(text);
        }

        internal TelemetryStatus Status()
        {
            TelemetryStatus ret = new TelemetryStatus();
            lock (_IntakeLock) ret.Recorded = _Sequence;
            ret.Delivered = Interlocked.Read(ref _Delivered);
            ret.DroppedRecords = ret.Recorded - ret.Delivered;
            ret.DroppedContent = Interlocked.Read(ref _DroppedContent);
            ret.SinkFailures = Interlocked.Read(ref _SinkFailures);
            lock (_ReadyLock)
            {
                ret.SpooledRecords = _Spooled;
                ret.PeakSpoolBytes = _Spool.PeakBytes;
            }
            lock (_Warnings) ret.Warnings = new List<string>(_Warnings);
            ret.TelemetryComplete = ret.DroppedRecords == 0 && ret.DroppedContent == 0;
            return ret;
        }

        /// <summary>
        /// Deliver what is left, then the run's own record, and close the sink.
        /// </summary>
        internal async Task<TelemetryStatus> CompleteAsync(RunTelemetry run, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(run);
            lock (_IntakeLock) _Closed = true;
            _Intake.Writer.TryComplete();
            Task work = Task.WhenAll(_Pump, _Delivery);
            bool finished = await WaitAsync(work, TimeSpan.FromSeconds(_Options.DrainTimeoutSeconds), token).ConfigureAwait(false);
            if (!finished)
            {
                Warn("Telemetry storage did not catch up in time, so records were lost.");
                _Stop.Cancel();
                finished = await WaitAsync(work, TimeSpan.FromSeconds(2), CancellationToken.None).ConfigureAwait(false);
            }

            TelemetryStatus status = Status();
            bool closed = false;
            if (finished)
            {
                run.TelemetryComplete = status.TelemetryComplete;
                run.DroppedRecords = status.DroppedRecords;
                run.DroppedContent = status.DroppedContent;
                run.SinkFailures = status.SinkFailures;
                lock (_IntakeLock) run.Sequence = ++_Sequence;
                using (CancellationTokenSource last = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    last.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, _Options.DrainTimeoutSeconds)));
                    if (Prepare(run, _Preparer.RunPolicy, false)) await DeliverAsync(new List<TelemetryRecord> { run }, last.Token).ConfigureAwait(false);
                    try
                    {
                        await _Sink.CompleteAsync(last.Token).WaitAsync(last.Token).ConfigureAwait(false);
                        closed = true;
                    }
                    catch (Exception ex) when (!(ex is OutOfMemoryException))
                    {
                        Interlocked.Increment(ref _SinkFailures);
                        Warn("Telemetry storage could not be closed: " + ex.Message);
                    }
                }
            }
            else
            {
                // The sink never came back from its last call, so it cannot be given anything else.
                lock (_IntakeLock) _Sequence++;
            }
            lock (_ReadyLock) TrackSpool(() => _Spool.Dispose());
            if (finished)
            {
                _Stop.Dispose();
                _Signal.Dispose();
            }
            status = Status();
            if (!closed) status.TelemetryComplete = false;
            if (!status.TelemetryComplete)
                status.Warnings.Add("Telemetry is incomplete: " + status.DroppedRecords + " record(s) lost, " + status.DroppedContent + " record(s) without their content. Scores are not affected.");
            return status;
        }

        private static async Task<bool> WaitAsync(Task work, TimeSpan limit, CancellationToken token)
        {
            try
            {
                await work.WaitAsync(limit, token).ConfigureAwait(false);
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        private async Task PumpAsync()
        {
            try
            {
                await foreach (TelemetryItem item in _Intake.Reader.ReadAllAsync(_Stop.Token).ConfigureAwait(false))
                {
                    lock (_IntakeLock) _IntakeBytes -= item.ContentBytes;
                    if (Prepare(item.Record, item.Policy, item.FailedTrial)) Route(item.Record);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped: what is left counts as lost.
            }
            finally
            {
                lock (_ReadyLock)
                {
                    _PumpDone = true;
                    Wake();
                }
            }
        }

        private bool Prepare(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial)
        {
            try
            {
                _Preparer.Prepare(record, policy, failedTrial);
                return true;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException || ex is InvalidCastException)
            {
                // Without preparation the record could still hold a secret value, so it is not delivered.
                Warn("A telemetry record could not be prepared: " + ex.GetType().Name);
                return false;
            }
        }

        private void Route(TelemetryRecord record)
        {
            long size = TelemetryAccess.ContentSize(record);
            lock (_ReadyLock)
            {
                bool room = _Ready.Count < Math.Min(_MaxReady, _Options.QueueCapacity);
                if (_Spool.Empty && room && (size == 0 || _ReadyBytes + size <= _Options.MaxQueuedContentBytes))
                {
                    Ready(record, size);
                    return;
                }
                if (_Spool.MaxBytes == 0 || _SpoolBroken)
                {
                    if (!room) return;
                    if (size > 0 && _ReadyBytes + size > _Options.MaxQueuedContentBytes)
                    {
                        DropContent(record, _Prepared, true);
                        size = 0;
                    }
                    Ready(record, size);
                    return;
                }
                try
                {
                    // The last quarter is kept for records without content, so that records outlast content.
                    bool stored = false;
                    if (size > 0)
                    {
                        TrackSpool(() => stored = _Spool.TryAppend(TelemetryJson.Serialize(record), _Spool.MaxBytes / 4 * 3));
                        if (!stored) DropContent(record, _Prepared, true);
                    }
                    if (!stored) TrackSpool(() => stored = _Spool.TryAppend(TelemetryJson.Serialize(record), _Spool.MaxBytes));
                    if (stored) _Spooled++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    _SpoolBroken = true;
                    Warn("Telemetry could not be stored on disk while its storage was behind: " + ex.Message);
                }
                Wake();
            }
        }

        private void Ready(TelemetryRecord record, long size)
        {
            _Ready.Enqueue(new TelemetryItem(record, _Prepared, false, size));
            _ReadyBytes += size;
            if (_Ready.Count == 1 || _Ready.Count == _Options.BatchSize) Wake();
        }

        private void TrackSpool(Action change)
        {
            long before = _Spool.Bytes;
            try { change(); }
            finally { WaffleDiagnostics.ChangeSpool(_Spool.Bytes - before); }
        }

        private void DropContent(TelemetryRecord record, TelemetryPolicy policy, bool failedTrial)
        {
            bool wanted = TelemetryPreparer.KeepsContent(record, policy, failedTrial);
            if (TelemetryAccess.RemoveContent(record, TelemetryMissingEnum.Dropped) && wanted) Interlocked.Increment(ref _DroppedContent);
        }

        private void Wake()
        {
            if (_Signal.CurrentCount == 0) _Signal.Release();
        }

        private async Task DeliverAllAsync()
        {
            try
            {
                while (!_Stop.IsCancellationRequested)
                {
                    List<TelemetryRecord>? batch = null;
                    List<byte[]>? lines = null;
                    bool wait = false;
                    bool gather = false;
                    lock (_ReadyLock)
                    {
                        gather = _Ready.Count > 0 && _Ready.Count < _Options.BatchSize && !_PumpDone && _Spool.Empty;
                        if (_Ready.Count == 0)
                        {
                            if (!_Spool.Empty)
                            {
                                try
                                {
                                    TrackSpool(() => lines = _Spool.Take());
                                }
                                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                                {
                                    Warn("Telemetry stored on disk could not be read: " + ex.Message);
                                }
                            }
                            else if (_PumpDone) return;
                            else wait = true;
                        }
                    }
                    if (wait)
                    {
                        await _Signal.WaitAsync(_Stop.Token).ConfigureAwait(false);
                        continue;
                    }
                    if (gather && _Options.FlushIntervalMs > 0) await _Signal.WaitAsync(_Options.FlushIntervalMs, _Stop.Token).ConfigureAwait(false);
                    if (lines != null)
                    {
                        await DeliverLinesAsync(lines).ConfigureAwait(false);
                        continue;
                    }
                    lock (_ReadyLock)
                    {
                        batch = new List<TelemetryRecord>(Math.Min(_Ready.Count, _Options.BatchSize));
                        while (_Ready.Count > 0 && batch.Count < _Options.BatchSize)
                        {
                            TelemetryItem item = _Ready.Dequeue();
                            _ReadyBytes -= item.ContentBytes;
                            batch.Add(item.Record);
                        }
                    }
                    if (batch.Count > 0) await DeliverAsync(batch, _Stop.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped: what is left counts as lost.
            }
        }

        private async Task DeliverLinesAsync(List<byte[]> lines)
        {
            List<TelemetryRecord> batch = new List<TelemetryRecord>();
            for (int i = 0; i < lines.Count; i++)
            {
                try
                {
                    TelemetryRecord? r = TelemetryJson.Deserialize(lines[i]);
                    if (r != null) batch.Add(r);
                }
                catch (JsonException ex)
                {
                    Warn("A telemetry record stored on disk could not be read: " + ex.Message);
                }
                if (batch.Count > 0 && (batch.Count == _Options.BatchSize || i == lines.Count - 1))
                {
                    await DeliverAsync(batch, _Stop.Token).ConfigureAwait(false);
                    batch = new List<TelemetryRecord>();
                }
            }
        }

        private async Task DeliverAsync(List<TelemetryRecord> batch, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    await _Sink.WriteAsync(batch, token).WaitAsync(token).ConfigureAwait(false);
                    Interlocked.Add(ref _Delivered, batch.Count);
                    return;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    // A sink belongs to the host and may throw anything. Whatever it is, the run goes on.
                    Interlocked.Increment(ref _SinkFailures);
                    Warn("Telemetry could not be stored: " + ex.Message);
                }
                if (attempt >= _Options.SinkRetries) return;
                double delay = Math.Min(30000, _Options.SinkRetryDelayMs * Math.Pow(2, Math.Min(attempt, 20)));
                try
                {
                    if (delay > 0) await Task.Delay(TimeSpan.FromMilliseconds(delay), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }
}
