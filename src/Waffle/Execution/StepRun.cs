namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The records of a performance or pack step: one phase, in the run that contains the step or in a run of its own.
    /// </summary>
    internal sealed class StepRun
    {
        private readonly TelemetryRecorder _Recorder;
        private readonly TelemetryScope<PhaseTelemetry> _Phase;
        private readonly bool _Owned;
        private readonly TelemetryPolicy _Policy;

        internal PhaseMeter Meter { get; } = new PhaseMeter();

        internal TelemetryScope Scope
        {
            get { return _Phase; }
        }

        private StepRun(TelemetryRecorder recorder, bool owned, TelemetryPhaseEnum phase, long planned, TelemetryPolicy policy)
        {
            _Recorder = recorder;
            _Owned = owned;
            _Policy = policy;
            _Phase = recorder.Run.Begin(new PhaseTelemetry { Phase = phase, ItemsPlanned = planned }, policy);
        }

        /// <summary>
        /// Begin the phase inside the run of another recorder.
        /// </summary>
        internal static StepRun Inside(TelemetryRecorder recorder, TelemetryPhaseEnum phase, long planned, TelemetryPolicy policy)
        {
            ArgumentNullException.ThrowIfNull(recorder);
            ArgumentNullException.ThrowIfNull(policy);
            return new StepRun(recorder, false, phase, planned, policy);
        }

        /// <summary>
        /// Begin a run that has only this phase.
        /// </summary>
        internal static StepRun Alone(string runId, TelemetryOptions options, ITelemetrySink? sink, SubjectInfo subject, ReportJudge? judge, IReadOnlyDictionary<string, string> labels, string? profile, ResolvedSettings settings,
            TelemetryPhaseEnum phase, long planned)
        {
            ArgumentNullException.ThrowIfNull(options);
            ArgumentNullException.ThrowIfNull(labels);
            ArgumentNullException.ThrowIfNull(settings);
            TelemetryRecorder recorder = new TelemetryRecorder(runId, options, sink);
            if (sink != null)
            {
                RunTelemetry run = recorder.Run.Record;
                RunMapper.Environment(run);
                RunMapper.Subject(run, subject, judge);
                RunMapper.Labels(run, labels);
                RunMapper.Settings(run, profile, settings);
                run.SetMissing(TelemetryMissingEnum.NotApplicable, "configurationHash", "score", "suiteVersions", "suiteHashes", "commandLine");
                if (phase != TelemetryPhaseEnum.Packs) run.SetMissing(TelemetryMissingEnum.NotApplicable, "packVersions", "packHashes");
            }
            return new StepRun(recorder, true, phase, planned, recorder.RunPolicy);
        }

        internal TelemetryScope<CaseTelemetry> Case(CaseTelemetry record, int trials)
        {
            TelemetryScope<CaseTelemetry> ret = _Recorder.Run.Begin(record, _Policy);
            if (trials > 0) ret.EndAfter(trials);
            else ret.End();
            return ret;
        }

        /// <summary>
        /// Change the run record, when records are kept.
        /// </summary>
        internal void Run(Action<RunTelemetry> change)
        {
            ArgumentNullException.ThrowIfNull(change);
            if (_Recorder.HasSink) change(_Recorder.Run.Record);
        }

        /// <summary>
        /// Write the phase with status Running, so that whoever follows the run sees it from its start. Fill in the record of
        /// the run first.
        /// </summary>
        internal void Open()
        {
            _Phase.EnsureOpened();
        }

        /// <summary>
        /// A limit was reached. Only the first time counts for each limit.
        /// </summary>
        internal void Limit(string name, string message, Dictionary<string, string>? details = null)
        {
            if (Meter.Limit(name)) _Phase.Event(TelemetryEventEnum.Limit, message, name, null, details);
        }

        /// <summary>
        /// End the phase, and the run when this step is all of it.
        /// </summary>
        internal async Task EndAsync(TelemetryStatusEnum status, string? incomplete, List<string> warnings)
        {
            ArgumentNullException.ThrowIfNull(warnings);
            Meter.Fill(_Phase.Record);
            // Inside another run, only this step knows its warnings.
            foreach (string w in warnings) (_Owned ? _Recorder.Run : (TelemetryScope)_Phase).Event(TelemetryEventEnum.Warning, w);
            _Phase.End(status);
            if (!_Owned) return;
            RunTelemetry run = _Recorder.Run.Record;
            run.Complete = incomplete == null;
            run.IncompleteReason = incomplete;
            if (incomplete == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "incompleteReason");
            _Recorder.Run.End(status);
            warnings.AddRange((await _Recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false)).Warnings);
        }

        internal async Task FailAsync(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            Meter.Fill(_Phase.Record);
            if (TelemetryScope.StatusOf(exception) != TelemetryStatusEnum.Canceled) _Phase.Event(TelemetryEventEnum.Error, exception.Message);
            _Phase.Fail(exception);
            if (!_Owned) return;
            _Recorder.Run.Record.Complete = false;
            _Recorder.Run.Record.IncompleteReason = exception.Message;
            _Recorder.Run.Fail(exception);
            await _Recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
        }

        /// <summary>
        /// Name the limit that a text about a limit begins with, such as limits.maxTokens of 10 reached.
        /// </summary>
        internal static string? LimitName(string? reason)
        {
            if (reason == null) return null;
            string first = reason.Split(' ')[0];
            return first == "stepTimeoutSeconds" || first == "runTimeoutSeconds" || first.StartsWith("limits.", StringComparison.Ordinal) ? first : null;
        }
    }
}
