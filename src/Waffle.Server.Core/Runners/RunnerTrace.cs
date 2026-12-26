namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runs;
    using Waffle.Telemetry;

    /// <summary>
    /// Makes the trace of a run on a runner from the stored messages of its lease, while they arrive. It only reads what is
    /// stored and acknowledged, so it can fall behind, stop and start over without losing a record. After a restart it reads the
    /// messages again to know what it knew, and writes only what comes after the mark that it left in the journal. The rows
    /// follow from the messages, so writing some of them again after a crash changes nothing in the end. Not thread safe.
    /// </summary>
    internal sealed class RunnerTrace
    {
        private const int _Page = 16;
        private readonly RunExecution _Execution;
        private readonly RunnerLeaseStore _Leases;
        private readonly RunnerLease _Lease;
        private ServerTelemetrySink _Sink;
        private RunnerRecordAssembler _Assembler = new RunnerRecordAssembler();
        private List<TelemetryRecord> _Held = new List<TelemetryRecord>();
        private RunnerRecord? _Report = null;
        private RunnerRecord? _Packs = null;
        private string? _Damage = null;
        private long _First = 0;
        private long _Position = 0;
        private int _Attempt = 0;
        private int _Unreadable = 0;
        private RunnerTraceMark? _Mark = null;

        /// <summary>
        /// Trace records that could not be read or stored. Default 0.
        /// </summary>
        internal int Unreadable
        {
            get { return _Unreadable; }
        }

        /// <summary>
        /// Why a record other than one of the trace could not be read, or null.
        /// </summary>
        internal string? Damage
        {
            get { return _Damage; }
        }

        /// <summary>
        /// Start a trace at the first message of a lease.
        /// </summary>
        /// <param name="execution">Execution that waits for the run.</param>
        /// <param name="leases">Stored messages.</param>
        /// <param name="lease">Lease.</param>
        internal RunnerTrace(RunExecution execution, RunnerLeaseStore leases, RunnerLease lease)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _Leases = Require.NotNull(leases, nameof(leases));
            _Lease = Require.NotNull(lease, nameof(lease));
            _Sink = Restart(0);
        }

        /// <summary>
        /// Store the trace of the messages that came since the last step. A step takes only a few of them.
        /// </summary>
        /// <returns>True when more are waiting.</returns>
        /// <exception cref="ServerException"><c>databaseUnavailable</c>: call it again later. Nothing is lost.</exception>
        internal async Task<bool> StepAsync()
        {
            _Mark ??= await _Leases.ReadMarkAsync(_Lease, CancellationToken.None).ConfigureAwait(false);
            // Read in this order: a start from the beginning that comes later is found by the next step.
            long first = _Lease.FirstSequence;
            long last = _Lease.LastSequence;
            if (first > _First)
            {
                // With a mark after the new start, the rows from before it are gone already.
                if (_Mark.Position <= first) await StartOverAsync(_Lease.Repeats).ConfigureAwait(false);
                _Sink = Restart(first);
            }
            // What could not be stored the last time.
            await StoreAsync().ConfigureAwait(false);
            if (_Position >= last) return false;
            List<RunnerSequencedMessage> messages = await _Leases.ReadAsync(_Lease, _Position, _Page, CancellationToken.None).ConfigureAwait(false);
            foreach (RunnerSequencedMessage message in messages)
            {
                if (message is RunnerTelemetryBatch batch) Take(batch);
                _Position = message.Sequence;
                _Sink.IsReplay = message.Sequence <= _Mark.Position;
                await StoreAsync().ConfigureAwait(false);
                if (message.Sequence == _Mark.Position) _Unreadable = _Mark.Unreadable;
            }
            // Without messages the run was deleted meanwhile.
            if (messages.Count < 1) _Position = last;
            else if (_Position > _Mark.Position)
            {
                RunnerTraceMark mark = new RunnerTraceMark { Position = _Position, Unreadable = _Unreadable };
                await RunnerLeaseStore.WriteMarkAsync(_Execution, _Lease, mark).ConfigureAwait(false);
                _Mark = mark;
            }
            return _Position < last;
        }

        /// <summary>
        /// Store the trace of every message that has come.
        /// </summary>
        /// <returns>Task.</returns>
        internal async Task DrainAsync()
        {
            while (await StepAsync().ConfigureAwait(false))
            {
            }
        }

        /// <summary>
        /// Remove the rows of all that was given up, because the run starts over, and keep what it used as the earlier part of the run.
        /// Both happen at once, so a crash neither loses nor doubles it.
        /// </summary>
        /// <param name="repeats">Whether this lease had started the run before. Otherwise only what earlier leases left counts.</param>
        /// <returns>Task.</returns>
        internal async Task StartOverAsync(bool repeats)
        {
            Run run = _Execution.Run;
            Run? stored = await _Leases.ReadRunAsync(_Lease).ConfigureAwait(false);
            // Without it the run was deleted.
            if (stored == null) return;
            if (repeats)
            {
                (_Execution.Most ?? RunProgress.From(stored)).CopyAtLeastTo(stored);
                await _Leases.CountStoredAsync(stored).ConfigureAwait(false);
                _Execution.Price(stored);
            }
            stored.GiveUp(stored);
            stored.ClearCounts();
            run.EarlierRequests = stored.EarlierRequests;
            run.EarlierInputTokens = stored.EarlierInputTokens;
            run.EarlierOutputTokens = stored.EarlierOutputTokens;
            run.EarlierCostUsd = stored.EarlierCostUsd;
            run.ClearCounts();
            WriteBatch batch = new WriteBatch().DeleteTelemetry(_Lease.RunId, DateTime.UnixEpoch).DeleteChildren<Waffle.Server.Core.Models.TaskResult>(_Lease.RunId).UpdateResult(stored);
            await _Execution.WriteAsync(batch, new List<string> { "phases", "trials", "sessions", "turns", "requests", "attempts", "tool-calls", "commands", "file-changes", "harness-events", "checks", "judge-votes", "performance", "tasks" }).ConfigureAwait(false);
            // What the runner said since then is about the new start.
            _Execution.ForgetProgress(!repeats);
        }

        /// <summary>
        /// Close phases that a runner did not end, because its process or the wait for it ended.
        /// </summary>
        /// <returns>Task.</returns>
        internal async Task ClosePhasesAsync()
        {
            WriteBatch batch = new WriteBatch().ClosePhases(_Lease.RunId);
            await _Execution.WriteAsync(batch, new List<string> { "phases" }).ConfigureAwait(false);
        }

        /// <summary>
        /// The report of an attempt. Drain the trace first.
        /// </summary>
        /// <param name="attempt">Attempt, at least 1.</param>
        /// <returns>Report, or null when it is missing or damaged.</returns>
        internal EvaluationReport? Report(int attempt)
        {
            Require.Range(attempt, 1, Int32.MaxValue, nameof(attempt));
            return Read(_Report, attempt, json => ReportStore.Parse(Encoding.UTF8.GetBytes(json)));
        }

        /// <summary>
        /// The results of task packs of an attempt. Drain the trace first.
        /// </summary>
        /// <param name="attempt">Attempt, at least 1.</param>
        /// <returns>Results, or null when there are none or they are damaged.</returns>
        internal PackEvaluation? Packs(int attempt)
        {
            Require.Range(attempt, 1, Int32.MaxValue, nameof(attempt));
            return Read(_Packs, attempt, json => JsonSerializer.Deserialize(json, PackJsonContext.Default.PackEvaluation));
        }

        private static DateTime Shift(DateTime utc, TimeSpan difference)
        {
            long ticks = utc.Ticks;
            // Neither clock is to be trusted with the ends of the calendar.
            if (difference.Ticks > DateTime.MaxValue.Ticks - ticks) return DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
            if (difference.Ticks < -ticks) return DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
            return DateTime.SpecifyKind(utc, DateTimeKind.Utc).Add(difference);
        }

        // A runner's data can be anything, and one bad record must not cost the run. A database that is away is another matter.
        private static bool IsRefused(Exception e)
        {
            if (e is ServerException server) return server.Code != ErrorCodes.DatabaseUnavailable;
            return e is RunnerProtocolException || e is JsonException || e is ArgumentException || e is FormatException || e is OverflowException || e is NotSupportedException || (e is InvalidOperationException && !(e is ObjectDisposedException));
        }

        private ServerTelemetrySink Restart(long first)
        {
            _First = first;
            _Position = first;
            _Attempt = 0;
            _Unreadable = 0;
            _Damage = null;
            _Report = null;
            _Packs = null;
            _Held = new List<TelemetryRecord>();
            _Assembler = new RunnerRecordAssembler();
            // Only what this lease delivered counts, because it holds the whole run.
            _Execution.Run.TelemetryComplete = true;
            _Execution.Run.DroppedRecords = 0;
            return new ServerTelemetrySink(_Execution, _Lease.Epoch > 1);
        }

        private void Take(RunnerTelemetryBatch batch)
        {
            int now = batch.Records.Count > 0 ? batch.Records[0].Attempt : _Attempt;
            if (now != _Attempt && _Attempt != 0)
            {
                // Each attempt counts its lost records from 0, so each has a sink that adds to what is there.
                _Sink = new ServerTelemetrySink(_Execution, true);
                _Assembler = new RunnerRecordAssembler();
            }
            _Attempt = now;
            foreach (RunnerRecord part in batch.Records)
            {
                try
                {
                    RunnerRecord? whole = _Assembler.Add(part);
                    if (whole?.Data == null) continue;
                    if (whole.Kind == "report") _Report = whole;
                    else if (whole.Kind == "packs") _Packs = whole;
                    // The sink leaves content out when the run does not want it, whatever the runner sent.
                    else if (whole.Kind == RunnerTelemetrySink.RecordKind && TelemetryJson.Deserialize(Encoding.UTF8.GetBytes(whole.Data.Value.GetRawText())) is TelemetryRecord record)
                    {
                        record.StartUtc = Shift(record.StartUtc, _Lease.ClockAt(batch.Sequence) ?? TimeSpan.Zero);
                        _Held.Add(record);
                    }
                }
                catch (Exception e) when (IsRefused(e))
                {
                    if (part.Kind == RunnerTelemetrySink.RecordKind) _Unreadable++;
                    else _Damage = e.Message;
                }
            }
        }

        private async Task StoreAsync()
        {
            if (_Held.Count < 1) return;
            try
            {
                await _Sink.WriteAsync(_Held, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception e) when (IsRefused(e))
            {
                // Something in it cannot be stored. The others can.
                int refused = 0;
                foreach (TelemetryRecord record in _Held)
                {
                    try
                    {
                        await _Sink.WriteAsync(new List<TelemetryRecord> { record }, CancellationToken.None).ConfigureAwait(false);
                    }
                    catch (Exception one) when (IsRefused(one))
                    {
                        refused++;
                    }
                }
                _Unreadable += refused;
            }
            _Held = new List<TelemetryRecord>();
        }

        private T? Read<T>(RunnerRecord? record, int attempt, Func<string, T?> parse) where T : class
        {
            if (record?.Data == null || record.Attempt != attempt) return null;
            try
            {
                return parse(record.Data.Value.GetRawText());
            }
            catch (Exception e) when (IsRefused(e))
            {
                _Damage = e.Message;
                return null;
            }
        }
    }
}
