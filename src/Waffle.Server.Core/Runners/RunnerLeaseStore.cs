namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Runs;
    using Waffle.Subjects;

    /// <summary>
    /// Leases and the messages runners sent for them. Messages are stored as they came, once and without gaps, before they are
    /// acknowledged. The trace is made from them while the run is running and the results when it ends, so neither a lost link nor
    /// a restart loses paid work.
    /// </summary>
    public sealed class RunnerLeaseStore
    {
        /// <summary>
        /// Start of the journal kinds that belong to runner runs.
        /// </summary>
        internal const string KindPrefix = "runner";

        private const string _LeaseKind = "runnerLease";
        private const string _MessageKind = "runnerMessage";
        private const string _ClockKind = "runnerClock";
        private const string _TraceKind = "runnerTrace";
        private const int _MaxText = 2000;
        private static readonly TimeSpan _ClockStep = TimeSpan.FromMilliseconds(1);
        private const int _MaxValues = 20;
        private readonly IDatabase _Database;
        private readonly EventHub _Events;
        private readonly Dictionary<string, RunnerLease?> _Known = new Dictionary<string, RunnerLease?>();
        private readonly SemaphoreSlim _Loading = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="events">Events.</param>
        public RunnerLeaseStore(IDatabase database, EventHub events)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Events = Require.NotNull(events, nameof(events));
        }

        /// <summary>
        /// The current lease of a run.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Lease, or null when no runner has the run.</returns>
        public async Task<RunnerLease?> CurrentAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_Known.TryGetValue(run.Id, out RunnerLease? known)) return known;
                RunnerLease? ret = await LoadAsync(run, token).ConfigureAwait(false);
                // Only leases are remembered. Most runs never have one.
                if (ret != null) _Known[run.Id] = ret;
                return ret;
            }
            finally
            {
                _Loading.Release();
            }
        }

        /// <summary>
        /// Hand a run to a runner.
        /// </summary>
        /// <param name="run">Run. Its epoch becomes the number of the lease.</param>
        /// <param name="runnerId">Runner.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Lease.</returns>
        public async Task<RunnerLease> OpenAsync(Run run, string runnerId, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            Require.NotBlank(runnerId, nameof(runnerId));
            await DropAsync(run.Id, Int32.MaxValue, token).ConfigureAwait(false);
            RunnerLease ret = new RunnerLease(run.Id, run.TenantId, runnerId, run.Epoch, Require.Now());
            ret.Opened();
            RunJournalEntry entry = new RunJournalEntry { CreatedUtc = ret.OpenedUtc, TenantId = run.TenantId, RunId = run.Id, Epoch = run.Epoch, Kind = _LeaseKind, EntryKey = Number(run.Epoch), Document = JsonSerializer.Serialize(runnerId) };
            await _Database.ApplyAsync(new WriteBatch().AddNew(new List<RunJournalEntry> { entry }), token).ConfigureAwait(false);
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                _Known[run.Id] = ret;
            }
            finally
            {
                _Loading.Release();
            }
            return ret;
        }

        /// <summary>
        /// End leases of a run. Runners that still hold them are told to discard the run.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="upTo">Highest lease to end, so that a newer one is not hit.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DropAsync(string runId, int upTo, CancellationToken token = default)
        {
            Require.NotBlank(runId, nameof(runId));
            Require.Range(upTo, 0, Int32.MaxValue, nameof(upTo));
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_Known.TryGetValue(runId, out RunnerLease? known) && known != null && known.Epoch > upTo) return;
                _Known.Remove(runId);
                await _Database.ApplyAsync(new WriteBatch().Step(sql => sql.ExecuteAsync("DELETE FROM run_journal WHERE run_id = @p0 AND kind IN (@p1, @p2, @p3, @p4) AND epoch <= @p5", runId, _LeaseKind, _MessageKind, _ClockKind, _TraceKind, upTo)), token).ConfigureAwait(false);
            }
            finally
            {
                _Loading.Release();
            }
        }

        /// <summary>
        /// Forget a run that was deleted, and its lease with it.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task ForgetAsync(string runId, CancellationToken token)
        {
            Require.NotBlank(runId, nameof(runId));
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            _Known.Remove(runId);
            _Loading.Release();
        }

        /// <summary>
        /// Clean up after a run ended. A lease whose runner has not heard of the end stays, so that the runner is told.
        /// </summary>
        /// <param name="run">Run that ended.</param>
        /// <param name="state">How it ended.</param>
        /// <returns>Task.</returns>
        internal async Task SettleAsync(Run run, Enums.RunStateEnum state)
        {
            RunnerLease? lease = await CurrentAsync(Require.NotNull(run, nameof(run))).ConfigureAwait(false);
            if (lease != null && (lease.Completed != null || lease.Refused != null || state == Enums.RunStateEnum.Failed)) await DropAsync(run.Id, lease.Epoch).ConfigureAwait(false);
        }

        /// <summary>
        /// Get ready to continue a run that had ended. What was delivered but could not be stored as results is kept.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task RestartAsync(Run run, CancellationToken token)
        {
            RunnerLease? lease = await CurrentAsync(Require.NotNull(run, nameof(run)), token).ConfigureAwait(false);
            if (lease != null && (lease.Completed == null || lease.Completed.Outcome == RunnerRunOutcomeEnum.Cancelled)) await DropAsync(run.Id, lease.Epoch, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Store a message that came from a runner.
        /// </summary>
        /// <param name="runnerId">Runner that sent it.</param>
        /// <param name="message">Message.</param>
        /// <param name="clockDifference">How far the server's clock is ahead of the runner's. Any value is valid.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Answer: the last message stored without a gap, or a rejection when the lease is not current.</returns>
        public async Task<RunnerTelemetryAck> StoreAsync(string runnerId, RunnerSequencedMessage message, TimeSpan clockDifference, CancellationToken token = default)
        {
            Require.NotBlank(runnerId, nameof(runnerId));
            Require.NotNull(message, nameof(message));
            RunnerTelemetryAck ret = new RunnerTelemetryAck { RunId = message.RunId, LeaseEpoch = message.LeaseEpoch };
            Run? run = await _Database.Runs.ReadAsync(TenantScope.All, message.RunId, token).ConfigureAwait(false);
            RunnerLease? lease = run == null ? null : await CurrentAsync(run, token).ConfigureAwait(false);
            if (run == null || lease == null || lease.Epoch != message.LeaseEpoch || lease.RunnerId != runnerId) return Reject(ret);
            await lease.Storing.WaitAsync(token).ConfigureAwait(false);
            try
            {
                // Nothing follows the end, and a gap is closed by the runner, which sends again after the last number.
                if (message.Sequence == lease.LastSequence + 1 && lease.Completed == null)
                {
                    // Rows are read by creation time. A time made from the number keeps the order, whatever the clock does.
                    RunJournalEntry entry = new RunJournalEntry { CreatedUtc = lease.OpenedUtc.AddMicroseconds(message.Sequence), TenantId = run.TenantId, RunId = run.Id, Epoch = lease.Epoch, Kind = _MessageKind, EntryKey = Number(lease.Epoch) + "-" + message.Sequence.ToString("D12", CultureInfo.InvariantCulture), Document = RunnerProtocol.Serialize(message) };
                    List<RunJournalEntry> entries = new List<RunJournalEntry> { entry };
                    // The trace can be read again after a restart, and needs the clocks as they were at each message.
                    TimeSpan? before = lease.ClockAt(message.Sequence);
                    bool moved = before == null || (clockDifference - before.Value).Duration() >= _ClockStep;
                    if (moved) entries.Add(new RunJournalEntry { CreatedUtc = entry.CreatedUtc, TenantId = run.TenantId, RunId = run.Id, Epoch = lease.Epoch, Kind = _ClockKind, EntryKey = entry.EntryKey, Document = JsonSerializer.Serialize(clockDifference.Ticks) });
                    List<RunEvent> events = Events(run, lease, message);
                    try
                    {
                        await _Database.ApplyAsync(new WriteBatch().AddNew(entries).AddNew(events), token).ConfigureAwait(false);
                    }
                    catch (Errors.ServerException)
                    {
                        // The run may have been deleted since it was read. Other errors are for the caller.
                        if (await _Database.Runs.ReadAsync(TenantScope.All, run.Id, token).ConfigureAwait(false) == null) return Reject(ret);
                        throw;
                    }
                    if (moved) lease.SetClock(message.Sequence, clockDifference);
                    lease.Apply(message);
                    foreach (RunEvent item in events) _Events.Publish("run.event", run.TenantId, run.Id, item);
                    // Nobody waits for the end of a run that was cancelled while its runner was away.
                    if (message is RunnerRunCompleted && lease.Execution == null && run.State == Enums.RunStateEnum.Cancelled) await DropAsync(run.Id, lease.Epoch, token).ConfigureAwait(false);
                }
                ret.Accepted = true;
                ret.Sequence = lease.LastSequence;
                return ret;
            }
            finally
            {
                lease.Storing.Release();
            }
        }

        /// <summary>
        /// Read the run of a lease as it is stored.
        /// </summary>
        /// <param name="lease">Lease.</param>
        /// <returns>Run, or null when it was deleted.</returns>
        internal Task<Run?> ReadRunAsync(RunnerLease lease)
        {
            return _Database.Runs.ReadAsync(TenantScope.All, Require.NotNull(lease, nameof(lease)).RunId);
        }

        /// <summary>
        /// Raise the counts of a run to what its stored trace has.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>Task.</returns>
        internal Task CountStoredAsync(Run run)
        {
            return _Database.Analytics.CountStoredAsync(Require.NotNull(run, nameof(run)));
        }

        /// <summary>
        /// Read some of the stored messages of a lease.
        /// </summary>
        /// <param name="lease">Lease.</param>
        /// <param name="after">Number of the message before the first to read, 0 or more.</param>
        /// <param name="max">Most messages to read, 1 to 1000. Messages can be large.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Messages in order. None when there are no more.</returns>
        internal async Task<List<RunnerSequencedMessage>> ReadAsync(RunnerLease lease, long after, int max, CancellationToken token)
        {
            Require.NotNull(lease, nameof(lease));
            Require.Range(after, 0, Int64.MaxValue, nameof(after));
            Require.Range(max, 1, EnumerationQuery.MaxPageSize, nameof(max));
            string prefix = Number(lease.Epoch) + "-";
            RunJournalEntryFilter filter = new RunJournalEntryFilter { ParentId = lease.RunId, Kinds = new List<string> { _MessageKind }, CreatedAfterUtc = lease.OpenedUtc.AddMicroseconds(after + 1), MaxResults = max, Ordering = Enums.EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<RunJournalEntry> page = await _Database.RunJournal.EnumerateAsync(TenantScope.For(lease.TenantId), filter, true, token).ConfigureAwait(false);
            return page.Objects.Where(e => e.EntryKey.StartsWith(prefix, StringComparison.Ordinal)).Select(e => (RunnerSequencedMessage)RunnerProtocol.Deserialize(e.Document)).ToList();
        }

        private static string Number(int epoch)
        {
            return epoch.ToString(CultureInfo.InvariantCulture);
        }

        private static RunnerTelemetryAck Reject(RunnerTelemetryAck ack)
        {
            ack.Accepted = false;
            ack.Code = RunnerErrorCodes.StaleLease;
            ack.Sequence = 0;
            return ack;
        }

        private static List<RunEvent> Events(Run run, RunnerLease lease, RunnerSequencedMessage message)
        {
            List<RunEvent> ret = new List<RunEvent>();
            if (message is RunnerRunStateMessage state)
                Add("state", "info", new RunMessage(RunMessageCodes.RunnerState, "The runner reports: " + ServerJson.EnumText(state.State) + (state.Message == null || !run.CaptureContent ? "." : ". " + state.Message)) { Parameters = Values("state", ServerJson.EnumText(state.State), state.Message) });
            if (message is RunnerRunCompleted completed && completed.Outcome != RunnerRunOutcomeEnum.Completed)
                Add(completed.Outcome == RunnerRunOutcomeEnum.Failed ? "error" : "limit", "warning", new RunMessage(RunMessageCodes.RunnerRunEnded, (run.CaptureContent ? completed.Reason : null) ?? "The run is " + ServerJson.EnumText(completed.Outcome) + ".") { Parameters = Values("outcome", ServerJson.EnumText(completed.Outcome), completed.Reason) });
            if (message is RunnerTelemetryBatch batch)
            {
                if (batch.Lost) Add("warning", "warning", new RunMessage(RunMessageCodes.RecordsLost, "Records were damaged on the runner's disk and are lost."));
                foreach (RunnerRecord record in batch.Records.Where(r => r.Data != null && r.Data.Value.ValueKind == JsonValueKind.Object))
                {
                    JsonElement data = record.Data!.Value;
                    if (record.Kind == "event") AddSent(data);
                    else if (record.Kind == "trial" && data.TryGetProperty("result", out JsonElement result) && result.ValueKind == JsonValueKind.Object && Text(result, "error") is string error) AddFailed(data, result, error);
                }
            }
            return ret;

            Dictionary<string, string> Values(string name, string value, string? error)
            {
                Dictionary<string, string> values = new Dictionary<string, string> { { name, value } };
                if (run.CaptureContent && !String.IsNullOrWhiteSpace(error)) values["error"] = Cut(error);
                return values;
            }

            void AddFailed(JsonElement data, JsonElement result, string error)
            {
                string caseKey = Text(data, "caseId") ?? "";
                int? trial = data.TryGetProperty("trial", out JsonElement number) && number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out int n) && n >= 0 ? n : null;
                Dictionary<string, string> values = Values("case", Cut(caseKey), error);
                if (trial != null) values["trial"] = Number(trial.Value);
                values["errorClass"] = Class(null);
                Add("error", "error", new RunMessage(RunMessageCodes.TrialFailed, (caseKey.Length > 0 ? caseKey : "A case") + (trial == null ? "" : " trial " + Number(trial.Value)) + (run.CaptureContent ? ": " + error : " failed")) { Parameters = values }, caseKey, trial);
            }

            // What the runner sent, so nothing in it is taken as given.
            void AddSent(JsonElement data)
            {
                string kind = Text(data, "event") == "retry" ? "retry" : "warning";
                string? code = Text(data, "code");
                Dictionary<string, string> values = new Dictionary<string, string>();
                if (code != null && RunMessageCodes.Events.Contains(code) && data.TryGetProperty("parameters", out JsonElement sent) && sent.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty item in sent.EnumerateObject().Take(_MaxValues))
                        if (item.Value.ValueKind == JsonValueKind.String && item.Name.Length <= 64 && (item.Name != "error" || run.CaptureContent)) values[item.Name] = Cut(item.Value.GetString()!);
                if (values.ContainsKey("errorClass")) values["errorClass"] = Class(values["errorClass"]);
                string text = run.CaptureContent ? Text(data, "message") ?? "" : kind == "retry" ? "A request was sent again." : "The runner sent a note.";
                Add(kind, "warning", new RunMessage { Code = code != null && RunMessageCodes.Events.Contains(code) ? code : "", Text = text, Parameters = values }, values.GetValueOrDefault("case"), Int32.TryParse(values.GetValueOrDefault("trial"), NumberStyles.None, CultureInfo.InvariantCulture, out int trial) ? trial : null);
            }

            void Add(string kind, string severity, RunMessage text, string? caseKey = null, int? trial = null)
            {
                int index = ret.Count;
                ret.Add(new RunEvent
                {
                    // The same message gives the same rows. Numbers follow those the server gives in this attempt.
                    Id = Ids.RunEvent + Security.Tokens.Hash(lease.RunId + "|" + lease.Epoch + "|" + message.Sequence + "|" + index).Substring(0, 24), TenantId = run.TenantId, RunId = run.Id, Kind = kind, Severity = severity,
                    Code = text.Code.Length > 0 ? text.Code : null, Parameters = text.Parameters, Message = Cut(text.Text), CaseId = String.IsNullOrWhiteSpace(caseKey) ? null : ResultIds.Case(run.Id, caseKey), TrialId = String.IsNullOrWhiteSpace(caseKey) || trial == null ? null : ResultIds.Trial(run.Id, caseKey, trial.Value), Sequence = Math.Max(run.Epoch, lease.Epoch) * 1000000000L + 100000000L + Math.Min(message.Sequence * 500 + index, 899999999L)
                });
            }
        }

        private static string Class(string? sent)
        {
            return sent != null && CodeLists.ErrorClasses.Contains(sent) ? sent : ServerJson.EnumText(SubjectFailureEnum.Unknown);
        }

        private static string Cut(string text)
        {
            return text.Length > _MaxText ? text.Substring(0, _MaxText) : text;
        }

        /// <summary>
        /// Read how far the trace of a lease is stored.
        /// </summary>
        /// <param name="lease">Lease.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Mark. It is at 0 when nothing is stored.</returns>
        internal async Task<RunnerTraceMark> ReadMarkAsync(RunnerLease lease, CancellationToken token)
        {
            Require.NotNull(lease, nameof(lease));
            RunJournalEntryFilter filter = new RunJournalEntryFilter { ParentId = lease.RunId, Kinds = new List<string> { _TraceKind }, MaxResults = 1000 };
            EnumerationResult<RunJournalEntry> page = await _Database.RunJournal.EnumerateAsync(TenantScope.For(lease.TenantId), filter, true, token).ConfigureAwait(false);
            RunJournalEntry? entry = page.Objects.Find(e => e.Epoch == lease.Epoch);
            return entry == null ? new RunnerTraceMark() : JsonSerializer.Deserialize<RunnerTraceMark>(entry.Document) ?? new RunnerTraceMark();
        }

        /// <summary>
        /// Note how far the trace of a lease is stored.
        /// </summary>
        /// <param name="execution">Execution that holds the run. When another one took over, nothing is written.</param>
        /// <param name="lease">Lease.</param>
        /// <param name="mark">Mark.</param>
        /// <returns>Task.</returns>
        internal static async Task WriteMarkAsync(RunExecution execution, RunnerLease lease, RunnerTraceMark mark)
        {
            Require.NotNull(execution, nameof(execution));
            Require.NotNull(lease, nameof(lease));
            Require.NotNull(mark, nameof(mark));
            RunJournalEntry entry = new RunJournalEntry { CreatedUtc = lease.OpenedUtc, TenantId = lease.TenantId, RunId = lease.RunId, Epoch = lease.Epoch, Kind = _TraceKind, EntryKey = Number(lease.Epoch), Document = JsonSerializer.Serialize(mark) };
            WriteBatch batch = new WriteBatch().Step(sql => sql.ExecuteAsync("DELETE FROM run_journal WHERE run_id = @p0 AND kind = @p1 AND epoch = @p2", lease.RunId, _TraceKind, lease.Epoch)).AddNew(new List<RunJournalEntry> { entry });
            await execution.WriteAsync(batch, new List<string>()).ConfigureAwait(false);
        }

        private static string? Text(JsonElement item, string name)
        {
            return item.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        private async Task<RunnerLease?> LoadAsync(Run run, CancellationToken token)
        {
            RunnerLease? ret = null;
            List<RunnerSequencedMessage> messages = new List<RunnerSequencedMessage>();
            string prefix = "";
            SortedDictionary<long, TimeSpan> clocks = new SortedDictionary<long, TimeSpan>();
            await PagesAsync(run.TenantId, run.Id, 200, entry =>
            {
                if (entry.Kind == _LeaseKind && (ret == null || entry.Epoch > ret.Epoch))
                {
                    ret = new RunnerLease(run.Id, run.TenantId, JsonSerializer.Deserialize<string>(entry.Document)!, entry.Epoch, entry.CreatedUtc);
                    prefix = entry.EntryKey + "-";
                    messages.Clear();
                    clocks.Clear();
                }
                else if (entry.Kind == _ClockKind && ret != null && entry.EntryKey.StartsWith(prefix, StringComparison.Ordinal)) clocks[Int64.Parse(entry.EntryKey.AsSpan(prefix.Length), CultureInfo.InvariantCulture)] = TimeSpan.FromTicks(JsonSerializer.Deserialize<long>(entry.Document));
                else if (entry.Kind == _MessageKind && ret != null && entry.EntryKey.StartsWith(prefix, StringComparison.Ordinal))
                {
                    RunnerSequencedMessage message = (RunnerSequencedMessage)RunnerProtocol.Deserialize(entry.Document);
                    // Only the place of a batch matters here, not what it carries.
                    if (message is RunnerTelemetryBatch batch) batch.Records.Clear();
                    messages.Add(message);
                }
                return Task.CompletedTask;
            }, token).ConfigureAwait(false);
            foreach (KeyValuePair<long, TimeSpan> clock in clocks) ret!.SetClock(clock.Key, clock.Value);
            foreach (RunnerSequencedMessage message in messages.OrderBy(m => m.Sequence)) ret!.Apply(message);
            return ret;
        }

        private async Task PagesAsync(string tenantId, string runId, int size, Func<RunJournalEntry, Task> visit, CancellationToken token)
        {
            RunJournalEntryFilter filter = new RunJournalEntryFilter { ParentId = runId, Kinds = new List<string> { _LeaseKind, _MessageKind, _ClockKind }, MaxResults = size, Ordering = Enums.EnumerationOrderEnum.CreatedAscending };
            do
            {
                EnumerationResult<RunJournalEntry> page = await _Database.RunJournal.EnumerateAsync(TenantScope.For(tenantId), filter, true, token).ConfigureAwait(false);
                foreach (RunJournalEntry entry in page.Objects) await visit(entry).ConfigureAwait(false);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
        }
    }
}
