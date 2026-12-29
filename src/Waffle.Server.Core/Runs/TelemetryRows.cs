namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Results;
    using Waffle.Server.Core.Security;
    using Waffle.Hosting;
    using Waffle.Telemetry;

    /// <summary>
    /// Turns one batch of telemetry records into rows.
    /// </summary>
    internal sealed class TelemetryRows
    {
        private const int _Preview = 500;
        private const string _RunLevel = "";

        private readonly Run _Run;
        private readonly PayloadBatch _Payloads;
        private readonly Dictionary<string, TelemetryTrial> _Trials;
        private readonly Dictionary<string, CaseTelemetry> _Cases;
        private readonly IReadOnlyDictionary<string, string> _CaseNames = new Dictionary<string, string>();
        private readonly HashSet<string> _Clear = new HashSet<string>();
        private readonly HashSet<string> _Kinds = new HashSet<string>();
        // By row id, so that the last record of a row wins.
        private readonly Dictionary<string, RunPhase> _Phases = new Dictionary<string, RunPhase>();
        private readonly Dictionary<string, RunCase> _CaseRows = new Dictionary<string, RunCase>();
        private readonly Dictionary<string, Trial> _TrialRows = new Dictionary<string, Trial>();
        private readonly Dictionary<string, TrialSession> _Sessions = new Dictionary<string, TrialSession>();
        private readonly Dictionary<string, Turn> _Turns = new Dictionary<string, Turn>();
        private readonly Dictionary<string, ModelRequest> _Requests = new Dictionary<string, ModelRequest>();
        private readonly Dictionary<string, RequestAttempt> _Attempts = new Dictionary<string, RequestAttempt>();
        private readonly bool _IsContinued;
        private readonly Dictionary<string, ToolCallRecord> _Calls = new Dictionary<string, ToolCallRecord>();
        private readonly Dictionary<string, WorkspaceCommand> _Commands = new Dictionary<string, WorkspaceCommand>();
        private readonly Dictionary<string, FileChange> _Files = new Dictionary<string, FileChange>();
        private readonly Dictionary<string, HarnessEvent> _HarnessEvents = new Dictionary<string, HarnessEvent>();
        private readonly Dictionary<string, Check> _Checks = new Dictionary<string, Check>();
        private readonly Dictionary<string, JudgeVote> _Votes = new Dictionary<string, JudgeVote>();
        private readonly Dictionary<string, PerformanceSample> _Samples = new Dictionary<string, PerformanceSample>();

        /// <summary>
        /// Result lists that change, named like their route.
        /// </summary>
        internal IReadOnlyList<string> Kinds
        {
            get { return _Kinds.OrderBy(k => k, StringComparer.Ordinal).ToList(); }
        }

        /// <summary>
        /// Row ids of trials that ended in this batch.
        /// </summary>
        internal List<string> Ended { get; } = new List<string>();

        /// <summary>
        /// Whether the first cases of the run take the place of those that were planned. Default false.
        /// </summary>
        internal bool ReplacesPlan { get; init; } = false;

        /// <summary>
        /// Names of own cases by case key, because records of a run do not have them. Default empty.
        /// </summary>
        internal IReadOnlyDictionary<string, string> CaseNames
        {
            get { return _CaseNames; }
            init { _CaseNames = Require.NotNull(value); }
        }

        /// <summary>
        /// Whether there are rows of cases.
        /// </summary>
        internal bool HasCases
        {
            get { return _CaseRows.Count > 0; }
        }

        /// <summary>
        /// Trials whose earlier rows this batch removes.
        /// </summary>
        internal IEnumerable<TelemetryTrial> Cleared
        {
            get { return _Clear.Where(_Trials.ContainsKey).Select(id => _Trials[id]).ToList(); }
        }

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="payloads">Receives content.</param>
        /// <param name="trials">What is remembered of open trials, by row id.</param>
        /// <param name="cases">Cases seen, by case key.</param>
        /// <param name="continued">Whether an earlier attempt of the run left rows.</param>
        internal TelemetryRows(Run run, PayloadBatch payloads, Dictionary<string, TelemetryTrial> trials, Dictionary<string, CaseTelemetry> cases, bool continued)
        {
            _IsContinued = continued;
            _Run = Require.NotNull(run, nameof(run));
            _Payloads = Require.NotNull(payloads, nameof(payloads));
            _Trials = Require.NotNull(trials, nameof(trials));
            _Cases = Require.NotNull(cases, nameof(cases));
        }

        /// <summary>
        /// Add a record.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task AddAsync(TelemetryRecord record, CancellationToken token)
        {
            Require.NotNull(record, nameof(record));
            bool open = record.Status == TelemetryStatusEnum.Running;
            string? trialId = record.CaseId == null || record.Trial == null ? null : ResultIds.Trial(_Run.Id, record.CaseId, Int(record.Trial));
            TelemetryTrial state = State(trialId);
            // A sample of the performance step is an attempt too, so it comes first.
            if (record is PerformanceSampleTelemetry sample && !open) Add(sample, state);
            else if (record is PhaseTelemetry phase) Add(phase);
            else if (record is CaseTelemetry item) Add(item);
            else if (record is RequestTelemetry request && !open) await AddAsync(request, trialId, state, token).ConfigureAwait(false);
            else if (record is AttemptTelemetry attempt && !(record is PerformanceSampleTelemetry) && !open) await AddAsync(attempt, trialId, state, token).ConfigureAwait(false);
            if (trialId == null) return;
            if (record is SessionTelemetry session) Add(session, trialId, state);
            else if (record is TurnTelemetry turn) await AddAsync(turn, trialId, state, token).ConfigureAwait(false);
            else if (open) return;
            else if (record is TrialTelemetry trial) Add(trial, trialId, state);
            else if (record is ToolCallTelemetry call) await AddAsync(call, trialId, state, token).ConfigureAwait(false);
            else if (record is WorkspaceCommandTelemetry command) await AddAsync(command, trialId, state, token).ConfigureAwait(false);
            else if (record is FileChangeTelemetry file) await AddAsync(file, trialId, state, token).ConfigureAwait(false);
            else if (record is HarnessEventTelemetry harness) await AddAsync(harness, trialId, token).ConfigureAwait(false);
            else if (record is JudgeVoteTelemetry vote) await AddAsync(vote, trialId, state, token).ConfigureAwait(false);
            else if (record is CheckTelemetry check) Add(check, trialId, state);
        }

        /// <summary>
        /// Whether a pause, a cancellation or the end of the process stopped the work. That is no failure.
        /// </summary>
        private static bool Stopped(TelemetryRecord record)
        {
            return record.Status == TelemetryStatusEnum.Canceled || record.Status == TelemetryStatusEnum.Interrupted;
        }

        /// <summary>
        /// Milliseconds from the start of the run. Records count from the start of their own part, and a continued run and its
        /// task packs are parts of their own, so those are placed by their time.
        /// </summary>
        private double Offset(TelemetryRecord record)
        {
            if (_Run.RunnerId != null && _Run.StartedUtc != null)
            {
                // A runner starts its own count with each of its attempts, and its clock can jump, so the server's clock is the limit.
                double elapsed = Math.Max(0, (DateTime.UtcNow - _Run.StartedUtc.Value).TotalMilliseconds);
                double own = Math.Min(record.OffsetMs, elapsed);
                return Math.Clamp((record.StartUtc - _Run.StartedUtc.Value).TotalMilliseconds, own, elapsed);
            }
            if (_Run.StartedUtc == null || (_Run.Epoch <= 1 && String.Equals(record.RunId, _Run.Id, StringComparison.Ordinal))) return record.OffsetMs;
            return Math.Max(record.OffsetMs, (record.StartUtc - _Run.StartedUtc.Value).TotalMilliseconds);
        }

        /// <summary>
        /// Add the rows to a batch.
        /// </summary>
        /// <param name="batch">Batch.</param>
        internal void AddTo(WriteBatch batch)
        {
            Require.NotNull(batch, nameof(batch));
            foreach (string trial in _Clear) batch.DeleteTrace(trial);
            batch.Save(_Phases.Values.ToList());
            if (_IsContinued) batch.AddNew(_CaseRows.Values.ToList());
            else
            {
                // The cases that were planned when the run was created. A runner with other suites can have others.
                if (_CaseRows.Count > 0 && ReplacesPlan) batch.DeleteChildren<RunCase>(_Run.Id);
                batch.Save(_CaseRows.Values.ToList());
            }
            batch.Save(_TrialRows.Values.ToList()).Save(_Sessions.Values.ToList()).Save(_Turns.Values.ToList())
                .Save(_Requests.Values.ToList()).Save(_Attempts.Values.ToList()).Save(_Calls.Values.ToList()).Save(_Commands.Values.ToList()).Save(_Files.Values.ToList())
                .Save(_HarnessEvents.Values.ToList()).Save(_Checks.Values.ToList()).Save(_Votes.Values.ToList()).Save(_Samples.Values.ToList());
        }

        private static int Int(long? value)
        {
            return (int)Math.Clamp(value ?? 0, 0L, Int32.MaxValue);
        }

        private static int? IntOrNull(long? value)
        {
            return value == null ? null : Int(value);
        }

        private static double? Finite(double? value)
        {
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value);
        }

        private static double? Fraction(double? value)
        {
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Clamp(value.Value, 0, 1);
        }

        private static string Name(Enum value)
        {
            return ServerJson.EnumText(value);
        }

        private static string? NameOrNull(Enum? value)
        {
            return value == null ? null : Name(value);
        }

        private static Dictionary<string, string> Missing(TelemetryRecord record)
        {
            return record.Missing == null ? new Dictionary<string, string>() : record.Missing.ToDictionary(m => m.Key, m => Name(m.Value));
        }

        private static string? Source(TelemetryRecord record, long? tokens)
        {
            if (tokens == null) return null;
            return record.OriginOf("outputTokens") == TelemetryOriginEnum.Estimated ? "estimated" : "reported";
        }

        // Records end with Ok only when the work was done.
        private static string Success(TelemetryRecord record)
        {
            if (Stopped(record)) return "cancelled";
            return record.Status == TelemetryStatusEnum.Ok ? "succeeded" : "failed";
        }

        private static string? Shorten(string? text)
        {
            return text != null && text.Length > _Preview ? text.Substring(0, _Preview) : text;
        }

        // The recorder leaves content out already. This holds even if a sender does not.
        private string? Content(string? text)
        {
            return _Run.CaptureContent ? text : null;
        }

        private string Row(string prefix, string recordId)
        {
            return prefix + Tokens.Hash(_Run.Id + "|" + Require.NotBlank(recordId, nameof(recordId))).Substring(0, 24);
        }

        private Task<string?> StoreAsync(string? text, string contentType, string owner, string ownerId, string field, CancellationToken token)
        {
            return _Payloads.AddAsync(Content(text), contentType, "content", owner, ownerId, field, token);
        }

        private TelemetryTrial State(string? trialId)
        {
            string key = trialId ?? _RunLevel;
            if (!_Trials.TryGetValue(key, out TelemetryTrial? state))
            {
                state = new TelemetryTrial();
                _Trials[key] = state;
            }
            return state;
        }

        // An item that failed is through, and so is one that a step left out without a limit, for example a task nobody could grade.
        private static long Done(PhaseTelemetry r)
        {
            bool all = r.Status == TelemetryStatusEnum.Ok && (r.LimitsReached == null || r.LimitsReached.Count < 1);
            return RunTotals.Sum(r.ItemsCompleted ?? 0, r.ItemsFailed ?? 0, all ? r.ItemsSkipped ?? 0 : 0);
        }

        private void Add(PhaseTelemetry r)
        {
            if (r.Phase == null) return;
            string id = Row(Ids.RunPhase, r.Id);
            _Phases[id] = new RunPhase
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, Position = (int)r.Phase.Value, Name = Name(r.Phase.Value),
                Status = r.Status == TelemetryStatusEnum.Running ? "running" : r.Status == TelemetryStatusEnum.Ok ? "completed" : r.Status == TelemetryStatusEnum.Skipped ? "skipped" : Stopped(r) ? "cancelled" : "failed",
                StartedUtc = r.StartUtc, StartOffsetMs = Offset(r), DurationMs = Finite(r.DurationMs), QueuedMs = Finite(r.QueuedMs), ActiveMs = Finite(r.ActiveMs),
                ItemCount = Int(r.ItemsPlanned), CompletedCount = Int(Done(r)), LimitReached = r.LimitsReached == null || r.LimitsReached.Count < 1 ? null : String.Join(", ", r.LimitsReached)
            };
            _Kinds.Add("phases");
        }

        private void Add(CaseTelemetry r)
        {
            if (String.IsNullOrWhiteSpace(r.CaseId)) return;
            if (!_Cases.TryGetValue(r.CaseId, out CaseTelemetry? known)) _Cases[r.CaseId] = known = r;
            // The report replaces the row. Until then it names the case. It is written once, so that a resumed run keeps scores.
            if (!ReferenceEquals(known, r)) return;
            string id = ResultIds.Case(_Run.Id, r.CaseId);
            _CaseRows[id] = new RunCase
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, Position = Math.Max(0, _Cases.Count - 1), CaseKey = r.CaseId, CaseName = NameOf(r.CaseId), Template = r.Template ?? "", Dimension = r.Dimension ?? "", SubDimension = r.SubDimension ?? "",
                Kind = r.CaseKind == null ? "standard" : Name(r.CaseKind.Value), Variant = Int(r.Variant), ParaphraseIndex = Int(r.Paraphrase), Parameters = r.Parameters ?? new Dictionary<string, string>(),
                Status = r.Applicable == false ? "notApplicable" : "notRun", Reason = r.ApplicabilityReason, TrialCount = Int(r.TrialsPlanned)
            };
            _Kinds.Add("cases");
        }

        private void Add(TrialTelemetry r, string trialId, TelemetryTrial state)
        {
            Ended.Add(trialId);
            string? status = r.Outcome == "Graded" || r.Outcome == "Error" || r.Outcome == "NotApplicable" || r.Outcome == "NotRun" ? JsonName(r.Outcome) : null;
            if (status == null)
            {
                // A canceled trial has no result. It runs again when the run continues.
                if (r.Status == TelemetryStatusEnum.Canceled || r.Status == TelemetryStatusEnum.Interrupted) return;
                status = r.Status == TelemetryStatusEnum.Error || r.Status == TelemetryStatusEnum.TimedOut ? "error" : "graded";
            }
            CaseTelemetry? c = _Cases.GetValueOrDefault(r.CaseId!);
            _TrialRows[trialId] = new Trial
            {
                Id = trialId, TenantId = _Run.TenantId, RunId = _Run.Id, Position = Int(r.Sequence), CaseId = ResultIds.Case(_Run.Id, r.CaseId!), CaseKey = r.CaseId!, CaseName = NameOf(r.CaseId!), Template = c?.Template ?? "", Dimension = c?.Dimension ?? "", SubDimension = c?.SubDimension ?? "",
                TrialNumber = Int(r.Trial), Status = status, Score = Fraction(r.Score) ?? 0, StartedUtc = r.StartUtc, StartOffsetMs = Offset(r), DurationMs = Conversation(r),
                TotalMs = Finite(r.DurationMs), QueueMs = Finite(r.QueueMs), SetupMs = Finite(r.SetupMs), RequestWaitMs = Finite(r.RequestWaitMs), RetryWaitMs = Finite(r.RetryWaitMs), FirstOutputWaitMs = Finite(r.FirstOutputWaitMs),
                GeneratingMs = Finite(r.GeneratingMs), ResponseMs = Finite(r.ResponseMs), ModelMs = Finite(r.ModelMs), ToolMs = Finite(r.ToolMs), GradingMs = Finite(r.GradingMs), CleanupMs = Finite(r.CleanupMs), OtherMs = Finite(r.OtherMs),
                Missing = Trial.TimesOf(Missing(r)),
                InputTokens = r.InputTokens ?? 0, OutputTokens = r.OutputTokens ?? 0, CachedInputTokens = r.CachedInputTokens, CacheWriteTokens = r.CacheWriteTokens, ReasoningTokens = r.ReasoningTokens,
                Requests = Int(r.Requests), Retries = Int(r.Retries), Error = Content(r.Error), ErrorClass = status == "error" ? state.ErrorClass ?? "unknown" : null, StopReason = r.StopReason,
                ChecksTotal = Int((r.ChecksPassed ?? 0) + (r.ChecksFailed ?? 0) + (r.ChecksNotGraded ?? 0) - state.Unscored.Count), ChecksPassed = Int((r.ChecksPassed ?? 0) - state.Unscored.Values.Count(p => p))
            };
            _Kinds.Add("trials");
        }

        private string? NameOf(string caseId)
        {
            return CaseNames.TryGetValue(caseId, out string? name) ? name : null;
        }

        // What the report calls the duration of a trial, so that a run without a report does not state another one.
        private static long Conversation(TrialTelemetry r)
        {
            return (long)Math.Clamp((Finite(r.DurationMs) ?? 0) - (Finite(r.QueueMs) ?? 0) - (Finite(r.GradingMs) ?? 0), 0, Int64.MaxValue / 2);
        }

        private static string JsonName(string name)
        {
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        private void Add(SessionTelemetry r, string trialId, TelemetryTrial state)
        {
            // The trial runs again: its trace is that of the last attempt. Requests stay, because they were paid for.
            if (_IsContinued && !state.Cleared) _Clear.Add(trialId);
            string id = Row(Ids.TrialSession, r.Id);
            _Sessions[id] = new TrialSession { Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionIndex = Int(r.Index), TurnCount = Int(r.Turns) };
            _Kinds.Add("sessions");
        }

        private async Task AddAsync(TurnTelemetry r, string trialId, TelemetryTrial state, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(r.ParentId)) return;
            state.SessionOfTurn[r.Id] = r.ParentId;
            state.TurnIndexes[r.Id] = Int(r.Index);
            string id = Row(Ids.Turn, r.Id);
            Turn row = new Turn
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = Row(Ids.TrialSession, r.ParentId), TurnIndex = Int(r.Index),
                // Without the text, bytes are the closest measure there is.
                InputChars = r.UserText?.Length ?? Int(r.InputBytes), OutputChars = r.FinalText?.Length ?? Int(r.OutputBytes), ToolSteps = Int(r.ToolSteps),
                StartOffsetMs = Offset(r), DurationMs = Finite(r.DurationMs), ModelMs = Finite(r.ModelMs), ToolMs = Finite(r.ToolMs), IterationLimitReached = r.IterationLimitReached ?? false
            };
            row.InputPayloadId = await StoreAsync(r.UserText, "text/plain", "turn", id, "input", token).ConfigureAwait(false);
            row.OutputPayloadId = await StoreAsync(r.FinalText, "text/plain", "turn", id, "output", token).ConfigureAwait(false);
            _Turns[id] = row;
            _Kinds.Add("turns");
        }

        private async Task AddAsync(AttemptTelemetry r, string? trialId, TelemetryTrial state, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(r.ParentId)) return;
            string id = Row(Ids.RequestAttempt, r.Id);
            RequestAttempt row = new RequestAttempt
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, RequestId = Row(Ids.ModelRequest, r.ParentId), TrialId = trialId, Number = Int(r.Number), StartOffsetMs = Offset(r),
                LimiterWaitMs = Finite(r.LimiterWaitMs), RateLimitWaitMs = Finite(r.RateLimitWaitMs), ConnectionOpened = r.ConnectionReused == null ? null : !r.ConnectionReused, DnsMs = Finite(r.DnsMs), ConnectMs = Finite(r.ConnectMs), TlsMs = Finite(r.TlsMs),
                HeadersMs = Finite(r.HeadersMs), FirstByteMs = Finite(r.FirstByteMs), FirstReasoningMs = Finite(r.FirstReasoningMs), FirstTextMs = Finite(r.FirstTextMs), FirstToolCallMs = Finite(r.FirstToolCallMs),
                FirstOutputMs = Finite(r.FirstOutputMs), LastOutputMs = Finite(r.LastOutputMs), TotalMs = Finite(r.TotalMs), GapMedianMs = Finite(r.GapMedianMs), GapP95Ms = Finite(r.GapP95Ms), GapMaxMs = Finite(r.GapMaxMs),
                OutputParts = IntOrNull(r.Chunks), RequestBytes = r.RequestBytes, ResponseBytes = r.ResponseBytes, HttpVersion = r.HttpVersion, StatusCode = IntOrNull(r.StatusCode),
                ResponseHeaders = Headers(r), ProviderRequestId = r.ProviderRequestId, ErrorClass = NameOrNull(r.ErrorClass), Error = Content(r.Error), RetryDelayMs = Finite(r.RetryDelayMs), FinishReason = r.FinishReason, Missing = Missing(r),
                RetryDecision = Decision(r.RetryDecision)
            };
            row.RequestPayloadId = await StoreAsync(r.RequestBody, "application/json", "requestAttempt", id, "request", token).ConfigureAwait(false);
            row.ResponsePayloadId = await StoreAsync(r.ResponseBody, "text/plain", "requestAttempt", id, "response", token).ConfigureAwait(false);
            _Attempts[id] = row;
            state.LastAttempts[r.ParentId] = row;
            state.Streamed[r.ParentId] = r.Streamed;
            _Kinds.Add("attempts");
        }

        private static string? Decision(TelemetryRetryEnum? value)
        {
            switch (value)
            {
                case TelemetryRetryEnum.Retried: return "retried";
                case TelemetryRetryEnum.NotRetryable: return "notRetryable";
                case TelemetryRetryEnum.Exhausted:
                case TelemetryRetryEnum.Canceled: return "gaveUp";
                default: return null;
            }
        }

        private static Dictionary<string, string> Headers(AttemptTelemetry r)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> h in (r.ResponseHeaders ?? new Dictionary<string, string>()).Concat(r.RateLimitHeaders ?? new Dictionary<string, string>())) ret[h.Key] = h.Value;
            return ret;
        }

        private async Task AddAsync(RequestTelemetry r, string? trialId, TelemetryTrial state, CancellationToken token)
        {
            string id = Row(Ids.ModelRequest, r.Id);
            RequestAttempt? last = state.LastAttempts.GetValueOrDefault(r.Id);
            bool failed = r.Status != TelemetryStatusEnum.Ok && !Stopped(r);
            string? parent = r.ParentId;
            bool inTurn = parent != null && state.SessionOfTurn.ContainsKey(parent);
            ModelRequest row = new ModelRequest
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, TurnId = inTurn ? Row(Ids.Turn, parent!) : null, Purpose = Name(r.Purpose ?? RequestPurposeEnum.Subject), Provider = r.Provider,
                RequestedModel = r.RequestedModel, ServedModel = r.ServedModel, EndpointHost = r.EndpointHost, StreamingMode = NameOrNull(r.StreamingMode), MessageCount = Int(r.Messages), ToolDefinitionCount = Int(r.ToolDefinitions), ToolDefinitionBytes = r.ToolDefinitionBytes ?? 0,
                EstimatedInputTokens = r.EstimatedInputTokens, Sampling = Sampling(r), StartOffsetMs = Offset(r), DurationMs = Finite(r.DurationMs), Attempts = Int(r.Attempts), Status = Success(r), FinishReason = r.FinishReason, RefusedBy = r.RefusedBy,
                InputTokens = r.InputTokens, OutputTokens = r.OutputTokens, CachedInputTokens = r.CachedInputTokens, CacheWriteTokens = r.CacheWriteTokens, ReasoningTokens = r.ReasoningTokens, TokensSource = Source(r, r.OutputTokens), CostUsd = r.CostUsd,
                Streamed = state.Streamed.GetValueOrDefault(r.Id), ErrorClass = failed ? last?.ErrorClass ?? "unknown" : null, ResponsePayloadId = last?.ResponsePayloadId, Missing = Missing(r)
            };
            row.RequestPayloadId = await StoreAsync(r.RequestBody, "application/json", "modelRequest", id, "request", token).ConfigureAwait(false) ?? last?.RequestPayloadId;
            if (r.Purpose == RequestPurposeEnum.Judge && parent != null)
            {
                state.RequestOfVote[parent] = id;
                int cut = parent.LastIndexOf('/');
                // The vote lies below its check, and ids are paths.
                if (cut > 0) row.CheckId = Row(Ids.Check, parent.Substring(0, cut));
            }
            if (failed && r.Purpose != RequestPurposeEnum.Judge) state.ErrorClass = row.ErrorClass;
            _Requests[id] = row;
            _Kinds.Add("requests");
        }

        private static Dictionary<string, string> Sampling(RequestTelemetry r)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            if (r.Temperature != null) ret["temperature"] = r.Temperature.Value.ToString(CultureInfo.InvariantCulture);
            if (r.TopP != null) ret["topP"] = r.TopP.Value.ToString(CultureInfo.InvariantCulture);
            if (r.MaxTokens != null) ret["maxTokens"] = r.MaxTokens.Value.ToString(CultureInfo.InvariantCulture);
            if (r.ReasoningEffort != null) ret["reasoningEffort"] = r.ReasoningEffort;
            if (r.SamplingSeed != null) ret["seed"] = r.SamplingSeed.Value.ToString(CultureInfo.InvariantCulture);
            return ret;
        }

        private async Task AddAsync(ToolCallTelemetry r, string trialId, TelemetryTrial state, CancellationToken token)
        {
            string id = Row(Ids.ToolCallRecord, r.Id);
            string? session = r.ParentId == null ? null : state.SessionOfTurn.GetValueOrDefault(r.ParentId);
            ToolCallRecord row = new ToolCallRecord
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = session == null ? null : Row(Ids.TrialSession, session), TurnIndex = r.ParentId == null ? 0 : state.TurnIndexes.GetValueOrDefault(r.ParentId),
                Step = Int(r.Step), Position = state.Place("tool", r.Id), Name = String.IsNullOrWhiteSpace(r.Name) ? "unknown" : r.Name, ArgumentsPreview = Shorten(Content(r.Arguments)), ResultPreview = Shorten(Content(r.Result)), ResultBytes = r.ResultBytes ?? 0,
                IsError = r.IsError ?? false, Malformed = r.Valid == false, ExitCode = ExitCode(r.ExitCode), StartOffsetMs = Offset(r), DurationMs = Finite(r.DurationMs), RepeatedCount = Int(r.RepeatedCalls)
            };
            row.ArgumentsPayloadId = await StoreAsync(r.Arguments, "application/json", "toolCall", id, "arguments", token).ConfigureAwait(false);
            row.ResultPayloadId = await StoreAsync(r.Result, "text/plain", "toolCall", id, "result", token).ConfigureAwait(false);
            _Calls[id] = row;
            _Kinds.Add("tool-calls");
        }

        private static int? ExitCode(long? value)
        {
            return value == null ? null : (int)Math.Clamp(value.Value, Int32.MinValue, Int32.MaxValue);
        }

        private async Task AddAsync(WorkspaceCommandTelemetry r, string trialId, TelemetryTrial state, CancellationToken token)
        {
            string id = Row(Ids.WorkspaceCommand, r.Id);
            WorkspaceCommand row = new WorkspaceCommand
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, Position = state.Place("command", r.Id), Executable = r.Executable ?? "", Arguments = _Run.CaptureContent && r.Arguments != null ? r.Arguments : new List<string>(),
                WorkingDirectory = r.WorkingDirectory, EnvironmentNames = r.EnvironmentNames ?? new List<string>(), ExitCode = ExitCode(r.ExitCode), StartOffsetMs = Offset(r), DurationMs = Finite(r.DurationMs), CpuMs = Finite(r.CpuMs), PeakMemoryBytes = r.PeakMemoryBytes,
                TimedOut = r.TimedOut ?? false, Truncated = r.StdoutTruncated == true || r.StderrTruncated == true, StdoutBytes = r.StdoutBytes ?? Bytes(r.Stdout), StderrBytes = r.StderrBytes ?? Bytes(r.Stderr)
            };
            row.StdoutPayloadId = await StoreAsync(r.Stdout, "text/plain", "workspaceCommand", id, "stdout", token).ConfigureAwait(false);
            row.StderrPayloadId = await StoreAsync(r.Stderr, "text/plain", "workspaceCommand", id, "stderr", token).ConfigureAwait(false);
            _Commands[id] = row;
            _Kinds.Add("commands");
        }

        private static long Bytes(string? text)
        {
            return text == null ? 0 : Encoding.UTF8.GetByteCount(text);
        }

        private async Task AddAsync(FileChangeTelemetry r, string trialId, TelemetryTrial state, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(r.Path)) return;
            string id = Row(Ids.FileChange, r.Id);
            LineEndingEnum? endings = r.LineEndingsAfter ?? r.LineEndingsBefore;
            FileChange row = new FileChange
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = r.ParentId == null ? null : Row(Ids.TrialSession, r.ParentId), Position = state.Place("file", r.Id), Path = r.Path, Operation = Name(r.Operation ?? FileOperationEnum.Modified),
                SizeBefore = r.BytesBefore, SizeAfter = r.BytesAfter, HashBefore = r.HashBefore, HashAfter = r.HashAfter, LinesBefore = IntOrNull(r.LinesBefore), LinesAfter = IntOrNull(r.LinesAfter), LinesAdded = IntOrNull(r.LinesAdded), LinesRemoved = IntOrNull(r.LinesRemoved), ByteOrderMark = r.ByteOrderMarkAfter ?? r.ByteOrderMarkBefore,
                // A lone carriage return is not a line ending of the contract. Null says that it is something else.
                LineEndings = endings == null || endings == LineEndingEnum.Cr ? null : endings.Value.ToString().ToLowerInvariant()
            };
            row.DiffPayloadId = await StoreAsync(r.Diff, "text/plain", "fileChange", id, "diff", token).ConfigureAwait(false);
            _Files[id] = row;
            _Kinds.Add("file-changes");
        }

        private async Task AddAsync(HarnessEventTelemetry r, string trialId, CancellationToken token)
        {
            string id = Row(Ids.HarnessEvent, r.Id);
            HarnessEvent row = new HarnessEvent { Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, Sequence = r.Index ?? 0, EventType = String.IsNullOrWhiteSpace(r.Type) ? "unknown" : r.Type, OffsetMs = Finite(r.EventOffsetMs) };
            row.PayloadId = await StoreAsync(r.Body, "application/json", "harnessEvent", id, "event", token).ConfigureAwait(false);
            _HarnessEvents[id] = row;
            _Kinds.Add("harness-events");
        }

        private void Add(CheckTelemetry r, string trialId, TelemetryTrial state)
        {
            string id = Row(Ids.Check, r.Id);
            CaseTelemetry? c = _Cases.GetValueOrDefault(r.CaseId!);
            int position = state.Place("check", r.Id);
            if (r.Required == false) state.Unscored[r.Id] = r.Status == TelemetryStatusEnum.Ok;
            _Checks[id] = new Check
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, Position = position, TrialId = trialId, CaseId = ResultIds.Case(_Run.Id, r.CaseId!), Template = c?.Template ?? "", Dimension = c?.Dimension ?? "", SubDimension = c?.SubDimension ?? "",
                CheckKey = String.IsNullOrWhiteSpace(r.CheckId) ? "check" + (position + 1).ToString(CultureInfo.InvariantCulture) : r.CheckId, Status = r.Outcome == null ? "notGraded" : Name(r.Outcome.Value), Grader = r.Grader ?? "", Judged = r.Judged ?? false, Required = r.Required ?? true,
                GroupName = r.Group, Confidence = Fraction(r.StatedConfidence), Answered = r.Answered, Evidence = Content(r.Evidence), Expected = Content(r.Expected), Observed = Content(r.Observed), DurationMs = Finite(r.DurationMs)
            };
            _Kinds.Add("checks");
            if (r.Agreement == null || !state.Votes.TryGetValue(r.Id, out Dictionary<string, JudgeVote>? votes)) return;
            foreach (JudgeVote vote in votes.Values)
            {
                vote.Agreement = Fraction(r.Agreement);
                _Votes[vote.Id] = vote;
            }
            _Kinds.Add("judge-votes");
        }

        private async Task AddAsync(JudgeVoteTelemetry r, string trialId, TelemetryTrial state, CancellationToken token)
        {
            string id = Row(Ids.JudgeVote, r.Id);
            JudgeVote row = new JudgeVote
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, CheckId = r.ParentId == null ? null : Row(Ids.Check, r.ParentId), VoteNumber = Int(r.Vote), JudgeModel = r.JudgeModel, Passed = r.Passed, Evidence = Content(r.Evidence),
                RequestId = state.RequestOfVote.GetValueOrDefault(r.Id), Attempts = Int(r.Attempts), ParseFailures = Int(r.ParseFailures)
            };
            row.PromptPayloadId = await StoreAsync(r.Prompt, "text/plain", "judgeVote", id, "prompt", token).ConfigureAwait(false);
            row.ReplyPayloadId = await StoreAsync(r.RawReply, "text/plain", "judgeVote", id, "reply", token).ConfigureAwait(false);
            _Votes[id] = row;
            _Kinds.Add("judge-votes");
            if (r.ParentId == null) return;
            if (!state.Votes.TryGetValue(r.ParentId, out Dictionary<string, JudgeVote>? votes)) state.Votes[r.ParentId] = votes = new Dictionary<string, JudgeVote>();
            votes[id] = row;
        }

        private void Add(PerformanceSampleTelemetry r, TelemetryTrial state)
        {
            string id = Row(Ids.PerformanceSample, r.Id);
            _Samples[id] = new PerformanceSample
            {
                Id = id, TenantId = _Run.TenantId, RunId = _Run.Id, Position = state.Place("sample", r.Id), Probe = PerformanceRows.Probe(r.Probe), Workload = r.Workload, Warmup = r.Warmup ?? false, Concurrency = Int(r.Concurrency ?? 1), Exclusive = r.Exclusive, TargetInputTokens = IntOrNull(r.TargetInputTokens),
                InputTokens = r.InputTokens ?? r.ActualInputTokens, OutputTokens = r.OutputTokens, TokensSource = Source(r, r.OutputTokens), HeadersMs = Finite(r.HeadersMs), FirstByteMs = Finite(r.FirstByteMs), FirstOutputMs = Finite(r.FirstOutputMs), LastOutputMs = Finite(r.LastOutputMs), TotalMs = Finite(r.TotalMs),
                OutputTokensPerSecond = Finite(r.OutputTokensPerSecond), EndToEndTokensPerSecond = Finite(r.EndToEndTokensPerSecond), Status = Success(r), Error = Content(r.Error), Missing = Missing(r)
            };
            _Kinds.Add("performance");
        }
    }
}
