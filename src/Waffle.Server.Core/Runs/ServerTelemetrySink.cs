namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;
    using Waffle.Telemetry;

    /// <summary>
    /// Stores the telemetry of a run as rows that can be browsed while it runs. Row ids follow from the record ids, so a batch
    /// that is written again changes nothing. Overall results are not taken from here but from the report, and events come from
    /// the executor.
    /// </summary>
    public sealed class ServerTelemetrySink : ITelemetrySink
    {
        private readonly RunExecution _Execution;
        private readonly bool _IsContinued;
        private readonly bool _CompleteBefore;
        private readonly long _DroppedBefore;
        private readonly Dictionary<string, TelemetryTrial> _Trials = new Dictionary<string, TelemetryTrial>();
        private readonly Dictionary<string, CaseTelemetry> _Cases = new Dictionary<string, CaseTelemetry>();

        private readonly Dictionary<string, RunTelemetry> _Runs = new Dictionary<string, RunTelemetry>(StringComparer.Ordinal);
        private readonly List<string> _Ended = new List<string>();
        private long _LastSequence = -1;
        private string? _LastId = null;
        private bool _Closed = false;
        private bool _HasCases = false;
        private Dictionary<string, string>? _CaseNames = null;

        /// <summary>
        /// Whether another attempt took over the run. Records are ignored from then on.
        /// </summary>
        public bool Lost { get; private set; } = false;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="execution">Execution whose records are stored.</param>
        /// <param name="continued">Whether the records continue what an earlier attempt stored. Null, the default, is true for every execution of the run but the first.</param>
        public ServerTelemetrySink(RunExecution execution, bool? continued = null)
        {
            _Execution = Require.NotNull(execution, nameof(execution));
            _IsContinued = continued ?? execution.Run.Epoch > 1;
            _CompleteBefore = execution.Run.TelemetryComplete;
            _DroppedBefore = execution.Run.DroppedRecords;
        }

        /// <summary>
        /// Whether the rows of the records are stored already, so that the records only bring back what the sink remembers.
        /// Default false.
        /// </summary>
        internal bool IsReplay { get; set; } = false;

        /// <summary>
        /// Store records.
        /// </summary>
        /// <param name="records">Records, parents first.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task. When it fails, the same records can be written again.</returns>
        public async Task WriteAsync(IReadOnlyList<TelemetryRecord> records, CancellationToken token)
        {
            Require.NotNull(records, nameof(records));
            if (Lost || records.Count < 1) return;
            if (records[0].Sequence != _LastSequence || !String.Equals(records[0].Id, _LastId, StringComparison.Ordinal))
            {
                // Trials are forgotten one batch later, because the batch that ended them can come again.
                foreach (string id in _Ended) _Trials.Remove(id);
                _Ended.Clear();
            }
            PayloadBatch payloads = _Execution.NewPayloads();
            if (_CaseNames == null && records.Any(r => !String.IsNullOrWhiteSpace(r.CaseId))) _CaseNames = await _Execution.CaseNamesAsync(token).ConfigureAwait(false);
            TelemetryRows rows = new TelemetryRows(_Execution.Run, payloads, _Trials, _Cases, _IsContinued) { ReplacesPlan = !_HasCases, CaseNames = _CaseNames ?? new Dictionary<string, string>() };
            foreach (TelemetryRecord record in records) await rows.AddAsync(record, token).ConfigureAwait(false);
            Follow(records);
            WriteBatch batch = new WriteBatch();
            rows.AddTo(batch);
            if (batch.Count > 0 && !IsReplay)
            {
                payloads.AddTo(batch);
                // The attempt before this one can have ended without a word.
                if (_IsContinued && !_Closed) batch.ClosePhases(_Execution.Run.Id, true);
                Lost = !await _Execution.WriteAsync(batch, rows.Kinds, token).ConfigureAwait(false);
            }
            // Rows that are stored already were stored after the phases before them had been closed.
            if (batch.Count > 0) _Closed = true;
            _HasCases |= rows.HasCases;
            // Only now, because a batch that failed comes again and needs what is remembered.
            foreach (TelemetryTrial trial in rows.Cleared) trial.Cleared = true;
            _Ended.AddRange(rows.Ended);
            _LastSequence = records[0].Sequence;
            _LastId = records[0].Id;
            // Task packs end with a record of their own. By id, because a batch can come again.
            foreach (RunTelemetry run in records.OfType<RunTelemetry>().Where(r => r.Status != TelemetryStatusEnum.Running)) _Runs[run.Id] = run;
            if (_Runs.Count < 1) return;
            // Earlier attempts of the run count too.
            _Execution.Run.TelemetryComplete = _CompleteBefore && _Runs.Values.All(r => r.TelemetryComplete ?? true);
            _Execution.Run.DroppedRecords = _DroppedBefore + _Runs.Values.Sum(r => Math.Max(0, r.DroppedRecords ?? 0));
        }

        /// <summary>
        /// Tell which trials are at work. A trial is recorded while it still waits for its turn, and its conversation when it begins.
        /// </summary>
        private void Follow(IReadOnlyList<TelemetryRecord> records)
        {
            foreach (TelemetryRecord record in records)
            {
                if (String.IsNullOrWhiteSpace(record.CaseId) || record.Trial == null) continue;
                string id = ResultIds.Trial(_Execution.Run.Id, record.CaseId, (int)Math.Clamp(record.Trial.Value, 0L, Int32.MaxValue));
                if (record is SessionTelemetry && record.Status == TelemetryStatusEnum.Running) _Execution.Standings.Began(id);
                else if (record is TrialTelemetry && record.Status != TelemetryStatusEnum.Running) _Execution.Standings.Over(id);
            }
        }

        /// <summary>
        /// Nothing is held back, so there is nothing to finish.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task CompleteAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
