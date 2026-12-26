namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Journaling;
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
        private readonly JournalRecorder _Journal;
        private readonly JournalHistory? _History;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="request">Request of the run.</param>
        /// <param name="recorded">Records of the run.</param>
        /// <param name="runId">Run id.</param>
        /// <param name="journal">Receives the end of the performance step.</param>
        /// <param name="history">Journal of a resumed run, or null.</param>
        internal RunSteps(EvaluationRequest request, RunRecorder recorded, string runId, JournalRecorder journal, JournalHistory? history)
        {
            _Journal = Guard.NotNull(journal, nameof(journal));
            _History = history;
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
                await GuardAsync("performance", report, () => PerformanceAsync(report, token)).ConfigureAwait(false);
            if (Wanted(RunStepEnum.Packs, _Request.Packs != null, "EvaluationRequest.Packs", stopped, report))
                await GuardAsync("packs", report, () => PacksAsync(report, token)).ConfigureAwait(false);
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

        private async Task PerformanceAsync(EvaluationReport report, CancellationToken token)
        {
            // Measured before the run was interrupted, and paid for.
            if (_History?.Performance != null)
            {
                report.Performance = _History.Performance;
                return;
            }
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
            PerformanceUsage earlier = _History?.PerformanceUsed ?? new PerformanceUsage();
            StepBudget left = new StepBudget(RunProfileResolver.Resolve(r.Profile, r.Settings, RunStepEnum.Performance, null).Values.Limits).Without(earlier.InputTokens + earlier.OutputTokens, earlier.CostUsd, earlier.Requests);
            if (_Request.LimitsCoverSteps) left.AtMost(LeftOfRun(report, earlier));
            PerformanceResult? partial = _History?.PartialPerformance;
            if (left.Spent && partial != null)
            {
                report.Performance = partial;
                Warn(report, ReportMessages.StepIncomplete("performance", String.Join("; ", partial.IncompleteReasons)));
                return;
            }
            if (left.Spent)
            {
                Warn(report, ReportMessages.StepSkipped("performance", ReportMessageCodes.BudgetReached));
                return;
            }
            r.Settings = TelemetrySetup.ExplicitCopy(r.Settings, null, null);
            r.Settings.Limits = left.Limits;
            // Nothing is judged in this step.
            if (r.Settings.Limits != null) r.Settings.Limits.IncludeJudge = null;
            PerformanceResult result = await new PerformanceEvaluator().RunAsync(r, null, token).ConfigureAwait(false);
            report.Performance = result;
            await _Journal.PerformanceAsync(result).ConfigureAwait(false);
            if (!result.Complete) Warn(report, ReportMessages.StepIncomplete("performance", String.Join("; ", result.IncompleteReasons)));
        }

        // The limits of the whole run, without what its cases and earlier steps used.
        private StepBudget LeftOfRun(EvaluationReport report, PerformanceUsage measured)
        {
            RunLimits given = _Request.ExplicitSettings(RunStepEnum.Behavior).Limits ?? new RunLimits();
            RunLimits? profile = _Request.Profile?.Defaults.Limits;
            StepBudget ret = new StepBudget(new RunLimits { MaxTokens = given.MaxTokens ?? profile?.MaxTokens, MaxCostUsd = given.MaxCostUsd ?? profile?.MaxCostUsd, MaxRequests = given.MaxRequests ?? profile?.MaxRequests, IncludeJudge = given.IncludeJudge ?? profile?.IncludeJudge });
            UsageSummary used = report.Usage;
            if (ret.CountsJudge) ret.Without(Guard.Add(used.JudgeInputTokens ?? 0, used.JudgeOutputTokens ?? 0), used.JudgeCostUsd, used.JudgeRequests);
            return ret.Without(report.Usage.InputTokens + report.Usage.OutputTokens, report.Usage.EstimatedCostUsd, report.Usage.Requests).Without(measured.InputTokens + measured.OutputTokens, measured.CostUsd, measured.Requests);
        }

        private async Task PacksAsync(EvaluationReport report, CancellationToken token)
        {
            PackStepRequest step = _Request.Packs!;
            IEpisodeSubject? subject = step.Subject ?? _Request.Subject as IEpisodeSubject;
            if (subject == null) throw new WaffleConfigurationException("the subject of the run cannot do pack tasks; give PackStepRequest.Subject.");
            RunLimits? rest = null;
            if (_Request.LimitsCoverSteps)
            {
                StepBudget left = LeftOfRun(report, Measured(report));
                if (left.Spent)
                {
                    Warn(report, ReportMessages.StepSkipped("packs", ReportMessageCodes.BudgetReached));
                    return;
                }
                rest = left.Limits;
            }
            PackEvaluationRequest r = new PackEvaluationRequest
            {
                Packs = step.Packs,
                Tasks = step.Tasks,
                Profile = _Request.Profile,
                Settings = step.Limits == null ? null : new RunSettings { Limits = step.Limits },
                RunLimits = rest,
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
            report.Packs = await evaluator.EvaluatePacksAsync(r, subject, token).ConfigureAwait(false);
        }

        // What the performance step used in this and in earlier attempts of the run.
        private PerformanceUsage Measured(EvaluationReport report)
        {
            PerformanceUsage before = _History?.PerformanceUsed ?? new PerformanceUsage();
            PerformanceUsage now = report.Performance?.Usage ?? new PerformanceUsage();
            return new PerformanceUsage { Requests = before.Requests + now.Requests, InputTokens = before.InputTokens + now.InputTokens, OutputTokens = before.OutputTokens + now.OutputTokens, CostUsd = before.CostUsd == null && now.CostUsd == null ? null : (before.CostUsd ?? 0) + (now.CostUsd ?? 0) };
        }

        private List<string> Secrets(List<string> own)
        {
            return own.Concat(_Request.SecretValues).Where(s => !String.IsNullOrEmpty(s)).Distinct(StringComparer.Ordinal).ToList();
        }
    }
}
