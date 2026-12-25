namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// Records the telemetry of one run: gives records their ids, parents and times, adds up totals, feeds spans and
    /// metrics, and passes records to a sink in the background. Recording never waits for storage and never throws because
    /// storage fails. Thread safe.
    /// </summary>
    public sealed class TelemetryRecorder : IAsyncDisposable
    {
        private readonly string _RunId;
        private readonly TelemetryOptions _Options;
        private readonly TelemetryPipeline? _Pipeline;
        private readonly TelemetryScope<RunTelemetry> _Run;
        private readonly long _Started;
        private readonly DateTime _StartedUtc;
        private readonly object _CompleteLock = new object();
        private int _OpenRequests = 0;
        private int _PeakRequests = 0;
        private Task<TelemetryStatus>? _Completion = null;

        /// <summary>
        /// The run. It is Current from the moment the recorder is created. Fill in its record before the first phase begins,
        /// so that a trace that ends early still says what was run.
        /// </summary>
        public TelemetryScope<RunTelemetry> Run
        {
            get { return _Run; }
        }

        /// <summary>
        /// Run id.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
        }

        /// <summary>
        /// Whether subjects should be asked for request and response bodies.
        /// </summary>
        public bool WantsBodies
        {
            get { return HasSink && RunPolicy.WantsBodies; }
        }

        internal bool HasSink
        {
            get { return _Pipeline != null; }
        }

        internal TelemetryPolicy RunPolicy { get; }

        /// <summary>
        /// Instantiate the recorder and begin the run.
        /// </summary>
        /// <param name="runId">Run id. Not blank.</param>
        /// <param name="options">Options, or null for the defaults.</param>
        /// <param name="sink">Where records go, or null for spans and metrics only. The recorder does not dispose it.</param>
        /// <exception cref="ArgumentNullException">Run id is null.</exception>
        /// <exception cref="ArgumentException">Run id is blank.</exception>
        public TelemetryRecorder(string runId, TelemetryOptions? options, ITelemetrySink? sink)
        {
            Guard.NotBlank(runId, nameof(runId));
            _Options = (options ?? new TelemetryOptions()).Copy();
            TelemetryPreparer preparer = new TelemetryPreparer(_Options);
            _RunId = runId;
            RunPolicy = preparer.RunPolicy;
            if (sink != null) _Pipeline = new TelemetryPipeline(_Options, preparer, sink);
            _Started = _Options.Clock.GetTimestamp();
            _StartedUtc = _Options.Clock.GetUtcNow().UtcDateTime;
            RunTelemetry record = new RunTelemetry
            {
                Id = runId,
                RunId = runId,
                StartUtc = _StartedUtc,
                Status = TelemetryStatusEnum.Running,
                TelemetryLevel = _Options.Level.ToString().ToLowerInvariant(),
                CaptureContent = _Options.CaptureContent
            };
            if (_Options.CaptureContent == null) record.SetMissing(TelemetryMissingEnum.NotApplicable, "captureContent");
            _Run = new TelemetryScope<RunTelemetry>(this, null, record);
            WaffleDiagnostics.ChangeRuns(1);
            Activity? activity = WaffleDiagnostics.Source.StartActivity("waffle.run", ActivityKind.Internal);
            activity?.SetTag("waffle.run.id", runId);
            _Run.SetActivity(activity);
            TelemetryScope.MakeCurrent(_Run);
        }

        /// <summary>
        /// What has happened to the records so far.
        /// </summary>
        /// <returns>Status.</returns>
        public TelemetryStatus Status()
        {
            return _Pipeline == null ? new TelemetryStatus() : _Pipeline.Status();
        }

        /// <summary>
        /// End the run if it has not ended, deliver what is left and close the sink. Waits at most DrainTimeoutSeconds for
        /// the sink. Later calls return the same result.
        /// </summary>
        /// <param name="token">Stops the wait early, which loses the records that are left. Pass None for a canceled run whose
        /// telemetry should be kept.</param>
        /// <returns>What was delivered and lost. Its warnings belong in the report.</returns>
        public Task<TelemetryStatus> CompleteAsync(CancellationToken token)
        {
            lock (_CompleteLock) return _Completion ??= CompleteOnceAsync(token);
        }

        /// <summary>
        /// Same as CompleteAsync, for runs that end with an exception. A run that has not ended is recorded as canceled.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            await CompleteAsync(CancellationToken.None).ConfigureAwait(false);
        }

        internal long Timestamp()
        {
            return _Options.Clock.GetTimestamp();
        }

        internal double ElapsedSince(long timestamp)
        {
            return _Options.Clock.GetElapsedTime(timestamp).TotalMilliseconds;
        }

        /// <summary>
        /// Give a new record its place in the tree.
        /// </summary>
        internal void Open(TelemetryScope scope, TelemetryScope parent)
        {
            TelemetryRecord r = scope.Record;
            r.CaseId ??= parent.Record.CaseId;
            r.Trial ??= parent.Record.Trial;
            double offset = Math.Max(0, ElapsedSince(_Started) - (r.DurationMs ?? 0));
            r.RunId = _RunId;
            r.OffsetMs = offset;
            r.StartUtc = _StartedUtc.AddMilliseconds(offset);
            r.Status = TelemetryStatusEnum.Running;
            r.Id = NewId(r, parent);
            if (!IsParent(parent.Record.Kind, r.Kind)) _Pipeline?.Warn("Telemetry: a " + r.Kind + " record was made inside a " + parent.Record.Kind + " record.");

            if (r is ToolCallTelemetry call && call.RepeatedCalls == null)
                call.RepeatedCalls = (scope.Nearest(TelemetryRecordKindEnum.Trial) ?? parent).CountCall(call.Name + "\n" + call.Arguments);
            if (r is RequestTelemetry)
            {
                int open = Interlocked.Increment(ref _OpenRequests);
                int peak = Volatile.Read(ref _PeakRequests);
                while (open > peak)
                {
                    int seen = Interlocked.CompareExchange(ref _PeakRequests, open, peak);
                    if (seen == peak) break;
                    peak = seen;
                }
            }
            if (WaffleDiagnostics.Source.HasListeners()) scope.SetActivity(TelemetrySpans.Start(r, parent));

            TelemetryScope? above = parent;
            while (above != null && !above.Emits) above = above.Parent;
            r.ParentId = above?.Record.Id ?? _RunId;
            if (scope.Emits) above?.EnsureOpened();
        }

        internal void WriteOpening(TelemetryRecord record, TelemetryPolicy policy)
        {
            if (_Pipeline == null) return;
            TelemetryRecord copy = TelemetryAccess.Copy(record);
            copy.Status = TelemetryStatusEnum.Running;
            copy.DurationMs = null;
            foreach (TelemetryAccessor a in TelemetryAccess.Contents(copy.Kind)) a.Set(copy, null);
            _Pipeline.Enqueue(copy, policy, false);
        }

        /// <summary>
        /// Fill in what follows from the records below. Called while the scope is locked.
        /// </summary>
        internal void Complete(TelemetryScope scope)
        {
            if (scope.Record is AttemptTelemetry attempt)
            {
                RequestTelemetry? request = scope.Parent?.Record as RequestTelemetry;
                if (request != null) scope.Parent!.ShareBody(attempt);
                AttemptMath.Complete(attempt, request?.Purpose == RequestPurposeEnum.Judge ? null : _Options.Pricing);
            }
            TotalsMapper.Fill(scope.Record, scope.Totals);
            if (scope.Record is RunTelemetry run) run.PeakConcurrency ??= Volatile.Read(ref _PeakRequests);
        }

        /// <summary>
        /// Count a finished record and send it on.
        /// </summary>
        internal void Close(TelemetryScope scope, List<TelemetryItem>? held)
        {
            TelemetryRecord r = scope.Record;
            RequestTelemetry? request = scope.Nearest(TelemetryRecordKindEnum.Request)?.Record as RequestTelemetry;
            bool judge = request?.Purpose == RequestPurposeEnum.Judge;

            // A performance sample repeats what the attempts below it already counted.
            bool counted = r is PerformanceSampleTelemetry && scope.Totals.Attempts > 0;
            for (TelemetryScope? s = scope.Parent; s != null && !counted; s = s.Parent) s.AddTotals(r, judge && !(s.Record is RequestTelemetry));

            if (!counted) Measure(scope, request);
            TelemetrySpans.Stop(scope);

            TelemetryScope? trial = scope.Nearest(TelemetryRecordKindEnum.Trial);
            if (held != null)
            {
                foreach (TelemetryItem h in held)
                {
                    if (r is CheckTelemetry && h.Record is JudgeVoteTelemetry vote)
                    {
                        if (vote.Passed == null || r.Status == TelemetryStatusEnum.NotGraded || r.Status == TelemetryStatusEnum.Canceled) vote.SetMissing(TelemetryMissingEnum.NotApplicable, "agreesWithResult");
                        else vote.AgreesWithResult = vote.Passed == (r.Status == TelemetryStatusEnum.Ok);
                    }
                    Send(h.Record, h.Policy, trial);
                }
            }
            if (scope.Emits && !(r is RunTelemetry))
            {
                TelemetryRecord copy = TelemetryAccess.Copy(r);
                if (!(r is JudgeVoteTelemetry) || scope.Parent?.Record.Kind != TelemetryRecordKindEnum.Check || !scope.Parent.Hold(copy, scope.Policy)) Send(copy, scope.Policy, trial);
            }
            if (r is AttemptTelemetry a && a.RetryDecision == TelemetryRetryEnum.Retried) scope.Parent?.Event(TelemetryEventEnum.Retry, a.Error, null, a.RetryDelayMs);
        }

        private void Send(TelemetryRecord record, TelemetryPolicy policy, TelemetryScope? trial)
        {
            if (trial != null && trial.Holds(record, policy)) return;
            TelemetryStatusEnum outcome = trial == null ? TelemetryStatusEnum.Ok : trial.Record.Status;
            _Pipeline?.Enqueue(record, policy, outcome != TelemetryStatusEnum.Ok);
        }

        private void Measure(TelemetryScope scope, RequestTelemetry? request)
        {
            switch (scope.Record)
            {
                case RunTelemetry run:
                    WaffleDiagnostics.ChangeRuns(-1);
                    WaffleDiagnostics.RunEnded(run.Status);
                    break;
                case TrialTelemetry trial:
                    WaffleDiagnostics.TrialEnded(trial, (scope.Parent?.Record as CaseTelemetry)?.Dimension);
                    break;
                case RequestTelemetry r:
                    Interlocked.Decrement(ref _OpenRequests);
                    WaffleDiagnostics.RequestEnded(r);
                    break;
                case PerformanceSampleTelemetry p:
                    WaffleDiagnostics.AttemptEnded(p, new RequestTelemetry { Purpose = RequestPurposeEnum.Performance });
                    break;
                case AttemptTelemetry a:
                    WaffleDiagnostics.AttemptEnded(a, request);
                    break;
                case CheckTelemetry c:
                    WaffleDiagnostics.CheckEnded(c);
                    break;
            }
        }

        private async Task<TelemetryStatus> CompleteOnceAsync(CancellationToken token)
        {
            _Run.Dispose();
            if (_Pipeline == null) return new TelemetryStatus();
            RunTelemetry record = (RunTelemetry)TelemetryAccess.Copy(_Run.Record);
            TelemetryStatus status = await _Pipeline.CompleteAsync(record, token).ConfigureAwait(false);
            WaffleDiagnostics.Dropped(status.DroppedRecords, status.DroppedContent);
            return status;
        }

        private string NewId(TelemetryRecord r, TelemetryScope parent)
        {
            string name;
            bool number = false;
            switch (r)
            {
                case PhaseTelemetry p: name = "phase:" + (p.Phase == null ? "none" : TelemetryLabels.Name(p.Phase)); break;
                case CaseTelemetry: name = "case:" + r.CaseId; break;
                case TrialTelemetry: name = "t" + Text(r.Trial); break;
                case SessionTelemetry s: name = "s" + Text(s.Index); number = s.Index == null; break;
                case TurnTelemetry u: name = "u" + Text(u.Index); number = u.Index == null; break;
                case RequestTelemetry: name = "r"; number = true; break;
                case PerformanceSampleTelemetry f: name = "perf:" + f.Probe + "-"; number = true; break;
                case AttemptTelemetry a:
                    name = "a" + Text(a.Number);
                    number = a.Number == null;
                    break;
                case ToolCallTelemetry: name = "tool"; number = true; break;
                case WorkspaceCommandTelemetry: name = "command"; number = true; break;
                case FileChangeTelemetry: name = "file"; number = true; break;
                case HarnessTelemetry: name = "harness"; number = true; break;
                case HarnessEventTelemetry h: name = "e" + Text(h.Index); number = h.Index == null; break;
                case CheckTelemetry c: name = "check:" + c.CheckId; break;
                case JudgeVoteTelemetry v: name = "v" + Text(v.Vote); number = v.Vote == null; break;
                case ScoringTelemetry c: name = "score:" + (c.Target ?? c.Scope); break;
                default: name = "event"; number = true; break;
            }
            string unique = parent.UniqueName(name, number);
            if (r is AttemptTelemetry attempt && !(r is PerformanceSampleTelemetry) && attempt.Number == null) attempt.Number = Int64.Parse(unique.AsSpan(1), CultureInfo.InvariantCulture);
            if (r is JudgeVoteTelemetry vote && vote.Vote == null) vote.Vote = Int64.Parse(unique.AsSpan(1), CultureInfo.InvariantCulture);
            if (!(parent.Record is RunTelemetry)) return parent.Record.Id + "/" + unique;
            return _Options.Part == 0 ? unique : unique + "~p" + _Options.Part.ToString(CultureInfo.InvariantCulture);
        }

        private static string Text(long? number)
        {
            return number == null ? "" : number.Value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Whether records of one kind may stand directly below another.
        /// </summary>
        /// <param name="parent">Kind of the parent.</param>
        /// <param name="child">Kind of the child.</param>
        /// <returns>True when they may.</returns>
        public static bool IsParent(TelemetryRecordKindEnum parent, TelemetryRecordKindEnum child)
        {
            Guard.Defined(parent, nameof(parent));
            Guard.Defined(child, nameof(child));
            switch (child)
            {
                case TelemetryRecordKindEnum.Run: return false;
                case TelemetryRecordKindEnum.Phase:
                case TelemetryRecordKindEnum.Case: return parent == TelemetryRecordKindEnum.Run;
                case TelemetryRecordKindEnum.Trial: return parent == TelemetryRecordKindEnum.Case;
                case TelemetryRecordKindEnum.Session: return parent == TelemetryRecordKindEnum.Trial;
                case TelemetryRecordKindEnum.Turn: return parent == TelemetryRecordKindEnum.Session;
                case TelemetryRecordKindEnum.Request:
                    return parent == TelemetryRecordKindEnum.Turn || parent == TelemetryRecordKindEnum.JudgeVote || parent == TelemetryRecordKindEnum.PerformanceSample || parent == TelemetryRecordKindEnum.Phase || parent == TelemetryRecordKindEnum.Run;
                case TelemetryRecordKindEnum.Attempt: return parent == TelemetryRecordKindEnum.Request;
                case TelemetryRecordKindEnum.ToolCall: return parent == TelemetryRecordKindEnum.Turn;
                case TelemetryRecordKindEnum.WorkspaceCommand:
                case TelemetryRecordKindEnum.FileChange:
                    return parent == TelemetryRecordKindEnum.Session || parent == TelemetryRecordKindEnum.Turn || parent == TelemetryRecordKindEnum.Trial || parent == TelemetryRecordKindEnum.Check || parent == TelemetryRecordKindEnum.ToolCall;
                case TelemetryRecordKindEnum.Harness: return parent == TelemetryRecordKindEnum.Request || parent == TelemetryRecordKindEnum.Attempt || parent == TelemetryRecordKindEnum.Turn;
                case TelemetryRecordKindEnum.HarnessEvent: return parent == TelemetryRecordKindEnum.Harness;
                case TelemetryRecordKindEnum.Check: return parent == TelemetryRecordKindEnum.Trial;
                case TelemetryRecordKindEnum.JudgeVote: return parent == TelemetryRecordKindEnum.Check || parent == TelemetryRecordKindEnum.Trial || parent == TelemetryRecordKindEnum.Phase || parent == TelemetryRecordKindEnum.Run;
                case TelemetryRecordKindEnum.PerformanceSample:
                case TelemetryRecordKindEnum.Scoring: return parent == TelemetryRecordKindEnum.Run || parent == TelemetryRecordKindEnum.Phase;
                default: return true;
            }
        }
    }
}
