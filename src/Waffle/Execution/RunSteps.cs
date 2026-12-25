namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs the performance and packs steps of an evaluation after its cases. Whatever goes wrong in them ends up as a warning,
    /// because the results of the cases must not be lost. They never change a score.
    /// </summary>
    internal sealed class RunSteps
    {
        private readonly EvaluationRequest _Request;
        private readonly RunRecorder _Recorded;
        private readonly string _RunId;

        internal RunSteps(EvaluationRequest request, RunRecorder recorded, string runId)
        {
            _Request = Guard.NotNull(request, nameof(request));
            _Recorded = Guard.NotNull(recorded, nameof(recorded));
            _RunId = Guard.NotBlank(runId, nameof(runId));
        }

        /// <summary>
        /// Run the steps the profile turns on.
        /// </summary>
        /// <param name="report">Report to add to.</param>
        /// <param name="stopped">Code of what stopped the run (`canceled`, `runTimeLimit` or `budgetReached`), or null when nothing did.</param>
        /// <param name="token">Cancellation token.</param>
        internal async Task RunAsync(EvaluationReport report, string? stopped, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(report);
            if (Wanted(RunStepEnum.Performance, _Request.Performance != null, "EvaluationRequest.Performance", stopped, report))
                await GuardAsync("performance", report, async () => report.Performance = await PerformanceAsync(token).ConfigureAwait(false)).ConfigureAwait(false);
            if (Wanted(RunStepEnum.Packs, _Request.Packs != null, "EvaluationRequest.Packs", stopped, report))
                await GuardAsync("packs", report, async () => report.Packs = await PacksAsync(token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private bool Wanted(RunStepEnum step, bool given, string property, string? stopped, EvaluationReport report)
        {
            StepProfile? profile = null;
            _Request.Profile?.Steps.TryGetValue(step, out profile);
            bool enabled = profile != null && profile.Settings.Enabled != false;
            string name = RunProfileResolver.StepName(step);
            if (!enabled)
            {
                if (given) Warn(report, ReportMessages.StepNotEnabled(name, property));
                return false;
            }
            string? skipped;
            if (_Request.SkippedSteps.TryGetValue(step, out skipped))
            {
                Warn(report, ReportMessages.StepLeftOut(name, skipped));
                return false;
            }
            if (!given) Warn(report, ReportMessages.StepNotGiven(name, property));
            else if (stopped != null) Warn(report, ReportMessages.StepSkipped(name, stopped));
            return given && stopped == null;
        }

        private static void Warn(EvaluationReport report, ReportMessage message)
        {
            report.Warnings.Add(message.Text);
            (report.Messages ??= new List<ReportMessage>()).Add(message);
        }

        private async Task GuardAsync(string name, EvaluationReport report, Func<Task> work)
        {
            try
            {
                await work().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Warn(report, ReportMessages.StepStopped(name));
            }
            catch (Exception ex)
            {
                // Any failure: the steps call code of the host, and the results of the cases are already complete.
                ReportMessage message = ReportMessages.StepFailed(name, ex.Message);
                _Recorded.Recorder.Run.Event(TelemetryEventEnum.Error, message.Text);
                Warn(report, message);
            }
        }

        private Task<PerformanceResult> PerformanceAsync(CancellationToken token)
        {
            PerformanceRequest r = _Request.Performance!.Copy();
            r.Subject ??= _Request.Subject;
            r.Profile ??= _Request.Profile;
            if (r.Limiter == null)
            {
                r.Limiter = _Request.Limiter;
                r.LimiterScope = _Request.LimiterScope;
            }
            r.TokenBudget ??= _Request.TokenBudget;
            r.RunId = _RunId;
            if (r.Pricing.InputPerMillionTokens == null && r.Pricing.OutputPerMillionTokens == null) r.Pricing = _Request.Pricing;
            if (r.Labels.Count < 1) r.Labels = _Request.Labels;
            r.SecretValues = Secrets(r.SecretValues);
            r.RedactEndpoint |= _Request.RedactEndpoint;
            r.Telemetry = _Request.Telemetry;
            r.TelemetrySink = _Request.TelemetrySink;
            r.Recorder = _Recorded.Recorder;
            return new PerformanceEvaluator().RunAsync(r, null, token);
        }

        private Task<PackEvaluation> PacksAsync(CancellationToken token)
        {
            PackStepRequest step = _Request.Packs!;
            IEpisodeSubject? subject = step.Subject ?? _Request.Subject as IEpisodeSubject;
            if (subject == null) throw new WaffleConfigurationException("the subject of the run cannot do pack tasks; give PackStepRequest.Subject.");
            PackEvaluationRequest r = new PackEvaluationRequest
            {
                Packs = step.Packs,
                Tasks = step.Tasks,
                Profile = _Request.Profile,
                Settings = step.Limits == null ? null : new RunSettings { Limits = step.Limits },
                Workspaces = step.Workspaces,
                Sampling = _Request.Sampling,
                Pricing = _Request.Pricing.InputPerMillionTokens == null && _Request.Pricing.OutputPerMillionTokens == null ? null : _Request.Pricing,
                Limiter = _Request.Limiter,
                LimiterScope = _Request.LimiterScope,
                TokenBudget = _Request.TokenBudget,
                DefaultTimeoutSeconds = step.DefaultTimeoutSeconds,
                Progress = step.Progress,
                RunId = _RunId,
                Labels = _Request.Labels,
                SecretValues = Secrets(new List<string>()),
                RedactEndpoint = _Request.RedactEndpoint,
                Telemetry = _Request.Telemetry,
                TelemetrySink = _Request.TelemetrySink,
                Recorder = _Recorded.Recorder
            };
            TaskPackEvaluator evaluator = new TaskPackEvaluator { AllowCommands = step.AllowCommands, Judge = step.Judge ?? _Request.Judge };
            return evaluator.EvaluatePacksAsync(r, subject, token);
        }

        private List<string> Secrets(List<string> own)
        {
            return own.Concat(_Request.SecretValues).Where(s => !String.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).ToList();
        }
    }
}
