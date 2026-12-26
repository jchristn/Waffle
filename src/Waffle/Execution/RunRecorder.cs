namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Suites;
    using Waffle.Telemetry;

    /// <summary>
    /// The records of one evaluation run above the level of a trial: the run, its phases, cases, limits and scoring.
    /// Nothing here decides what the run does.
    /// </summary>
    internal sealed class RunRecorder
    {
        private readonly EvaluationRequest _Request;
        private readonly bool _Stores;
        private readonly int _Part;
        private readonly object _Lock = new object();
        private readonly HashSet<string> _Limits = new HashSet<string>(StringComparer.Ordinal);
        private TelemetryScope<PhaseTelemetry>? _Evaluate = null;
        private TelemetryScope<PhaseTelemetry>? _Judge = null;

        internal TelemetryRecorder Recorder { get; }

        internal PhaseMeter Trials { get; } = new PhaseMeter();

        internal PhaseMeter Votes { get; } = new PhaseMeter();

        internal RunRecorder(EvaluationRequest request, string runId, int part)
        {
            _Request = Guard.NotNull(request, nameof(request));
            Guard.NotBlank(runId, nameof(runId));
            _Part = Guard.AtLeastZero(part);
            _Stores = request.TelemetrySink != null;
            Recorder = new TelemetryRecorder(runId, Options(request, _Part), request.TelemetrySink);
            if (!_Stores) return;
            RunTelemetry run = Recorder.Run.Record;
            RunMapper.Environment(run);
            RunMapper.Subject(run, request.Subject!.Info, request.Judge?.Info);
            RunMapper.Labels(run, request.Labels);
        }

        internal TelemetryScope<PhaseTelemetry> Phase(TelemetryPhaseEnum phase, long? planned)
        {
            return Recorder.Run.Begin(new PhaseTelemetry { Phase = phase, ItemsPlanned = planned });
        }

        /// <summary>
        /// Run a phase that works on its own from start to end.
        /// </summary>
        internal async Task<T> PhaseAsync<T>(TelemetryPhaseEnum phase, Func<Task<T>> work, Func<T, long> items)
        {
            ArgumentNullException.ThrowIfNull(work);
            ArgumentNullException.ThrowIfNull(items);
            using (TelemetryScope<PhaseTelemetry> scope = Phase(phase, null))
            {
                PhaseMeter meter = new PhaseMeter();
                meter.Enter();
                try
                {
                    T ret = await work().ConfigureAwait(false);
                    End(scope, meter, items(ret), TelemetryStatusEnum.Ok);
                    return ret;
                }
                catch (Exception ex)
                {
                    meter.Fill(scope.Record);
                    scope.Fail(ex);
                    throw;
                }
            }
        }

        internal void Configured(RunConfiguration config, int seed)
        {
            ArgumentNullException.ThrowIfNull(config);
            if (!_Stores) return;
            RunTelemetry run = Recorder.Run.Record;
            run.Seed = seed;
            ReportJudge? judge = config.Judges.Select(j => j.Info).FirstOrDefault();
            RunMapper.Subject(run, _Request.Subject!.Info, judge);
            RunMapper.Settings(run, _Request.Profile?.Name, RunProfileResolver.Resolve(config.Profile, _Request.ExplicitSettings(RunStepEnum.Behavior), RunStepEnum.Behavior, null));
            foreach (ResolvedSettingInfo row in config.Rows.Where(r => r.Value != null && (r.Step != "behavior" || !String.IsNullOrEmpty(r.Scope))))
            {
                string name = row.Step + (String.IsNullOrEmpty(row.Scope) ? "" : "." + row.Scope + "." + row.Name) + "." + row.Setting;
                run.Settings![name] = row.Value!;
                run.SettingOrigins![name] = row.Origin;
            }
        }

        /// <summary>
        /// Write the cases that need no trial and begin the others, each with the way its dimension is recorded.
        /// </summary>
        internal Dictionary<string, TelemetryScope<CaseTelemetry>> Cases(CaseGeneration generation, IReadOnlyDictionary<string, string?> notApplicable, IReadOnlyDictionary<string, int> pending, Func<CaseInstance, int> trials, Func<CaseInstance, TelemetryPolicy?> policy)
        {
            ArgumentNullException.ThrowIfNull(generation);
            ArgumentNullException.ThrowIfNull(notApplicable);
            ArgumentNullException.ThrowIfNull(pending);
            ArgumentNullException.ThrowIfNull(trials);
            ArgumentNullException.ThrowIfNull(policy);
            Dictionary<string, TelemetryScope<CaseTelemetry>> ret = new Dictionary<string, TelemetryScope<CaseTelemetry>>(StringComparer.Ordinal);
            foreach (CaseInstance c in generation.Cases)
            {
                string? reason = notApplicable[c.CaseId];
                int left;
                pending.TryGetValue(c.CaseId, out left);
                // The first part of a resumed run has already written the cases that have nothing left to do.
                if (left < 1 && (_Part > 0 || !_Stores)) continue;
                double ms;
                CaseTelemetry record = _Stores
                    ? CaseMapper.From(c, reason, trials(c), generation.GeneratorMs.TryGetValue(c.CaseId, out ms) ? ms : null)
                    : new CaseTelemetry { CaseId = c.CaseId, Template = c.TemplateId, Dimension = c.Dimension, SubDimension = c.SubDimension };
                if (left < 1)
                {
                    Recorder.Run.Write(record);
                    continue;
                }
                TelemetryScope<CaseTelemetry> scope = Recorder.Run.Begin(record, policy(c));
                scope.EndAfter(left);
                ret[c.CaseId] = scope;
            }
            return ret;
        }

        internal void BeginTrials(long trials, long votes, bool judged)
        {
            _Evaluate = Phase(TelemetryPhaseEnum.Evaluate, trials);
            if (judged) _Judge = Phase(TelemetryPhaseEnum.Judge, votes);
            // These take long, so whoever follows the run sees them from their start.
            _Evaluate.EnsureOpened();
            _Judge?.EnsureOpened();
        }

        /// <summary>
        /// A limit was reached. Only the first time counts for each limit.
        /// </summary>
        internal void Limit(string name, string message, Dictionary<string, string>? attributes)
        {
            Guard.NotBlank(name, nameof(name));
            lock (_Lock) if (!_Limits.Add(name)) return;
            Trials.Limit(name);
            Recorder.Run.Event(TelemetryEventEnum.Limit, message, name, null, attributes);
        }

        internal void Budget(RunBudget budget)
        {
            ArgumentNullException.ThrowIfNull(budget);
            foreach (KeyValuePair<string, string> reached in budget.Reached())
                Limit(reached.Key, "The limit of the run was reached: " + budget.Describe() + ".", budget.Details(reached.Value));
        }

        internal void Paused(double milliseconds)
        {
            Recorder.Run.Event(TelemetryEventEnum.Pause, "Paused between trials.", null, milliseconds);
        }

        internal void Resumed(long finished, long remaining)
        {
            if (_Part < 1) return;
            Recorder.Run.Event(TelemetryEventEnum.Resumed, "The run continued from its journal.", null, null, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["part"] = _Part.ToString(CultureInfo.InvariantCulture),
                ["finishedTrials"] = finished.ToString(CultureInfo.InvariantCulture),
                ["remainingTrials"] = remaining.ToString(CultureInfo.InvariantCulture)
            });
        }

        internal void EndTrials(TelemetryStatusEnum status)
        {
            if (_Judge != null) End(_Judge, Votes, null, status);
            if (_Evaluate != null) End(_Evaluate, Trials, null, status);
            _Judge = null;
            _Evaluate = null;
        }

        /// <summary>
        /// Record the scores and end the run. The report has its secret values removed already.
        /// </summary>
        internal async Task EndAsync(EvaluationReport report, TelemetryStatusEnum status)
        {
            ArgumentNullException.ThrowIfNull(report);
            Guard.Defined(status, nameof(status));
            if (_Stores)
            {
                foreach (ScoringTelemetry s in ScoringMapper.From(report)) Recorder.Run.Write(s);
                foreach (string w in report.Warnings) Recorder.Run.Event(TelemetryEventEnum.Warning, w);
                RunMapper.Report(Recorder.Run.Record, report);
            }
            Recorder.Run.End(status);
            TelemetryStatus delivered = await Recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            report.Warnings.AddRange(delivered.Warnings);
            ReportMessage incomplete = ReportMessages.TelemetryIncomplete(delivered.DroppedRecords, delivered.DroppedContent);
            if (delivered.Warnings.Contains(incomplete.Text)) (report.Messages ??= new List<ReportMessage>()).Add(incomplete);
        }

        internal void Fail(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            TelemetryStatusEnum status = TelemetryScope.StatusOf(exception);
            EndTrials(status);
            if (status != TelemetryStatusEnum.Canceled) Recorder.Run.Event(TelemetryEventEnum.Error, exception.Message);
            RunTelemetry run = Recorder.Run.Record;
            run.Complete = false;
            run.IncompleteReason = status == TelemetryStatusEnum.Canceled ? "canceled" : exception.Message;
            Recorder.Run.Fail(exception);
        }

        internal static void End(TelemetryScope<PhaseTelemetry> scope, PhaseMeter meter, long? completed, TelemetryStatusEnum status)
        {
            ArgumentNullException.ThrowIfNull(scope);
            ArgumentNullException.ThrowIfNull(meter);
            meter.Fill(scope.Record);
            if (completed != null)
            {
                scope.Record.ItemsPlanned ??= completed;
                scope.Record.ItemsCompleted = completed;
            }
            scope.End(status);
        }

        private static TelemetryOptions Options(EvaluationRequest request, int part)
        {
            RunSettings given = request.ExplicitSettings(RunStepEnum.Behavior);
            // An invalid profile is refused a moment later, with a message that says what is wrong.
            bool usable = request.Profile != null && RunProfileJson.Validate(request.Profile).Count < 1;
            RunSettings settings = usable ? RunProfileResolver.Resolve(request.Profile, given, RunStepEnum.Behavior, null).Values : given;
            List<object?> holders = new List<object?> { request.Subject, request.Judge };
            holders.AddRange(request.Judges.Values);
            holders.Add(request.Performance?.Subject);
            holders.Add(request.Packs?.Subject);
            holders.Add(request.Packs?.Judge);
            IEnumerable<string> secrets = request.SecretValues.Concat(request.Performance?.SecretValues ?? new List<string>());
            return TelemetrySetup.Options(request.Telemetry, settings, request.Transcripts, secrets, holders, request.Pricing, request.RedactEndpoint, part);
        }
    }
}
