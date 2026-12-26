namespace Waffle.Performance
{
    using System;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Reporting;
    using Waffle.Telemetry;

    /// <summary>
    /// Measures how fast a model answers: latency, throughput, the effect of input size and of simultaneous requests, and
    /// the context the endpoint serves. It runs by itself and never affects a behavior score. Thread safe.
    /// </summary>
    public class PerformanceEvaluator
    {
        /// <summary>
        /// Work out what a request will do, without sending anything.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <returns>Plan.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        public PerformancePlan Plan(PerformanceRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            return PerformancePlanner.Plan(request);
        }

        /// <summary>
        /// Measure. When canceled, or stopped by a time or usage limit, it returns what was measured so far, marked
        /// incomplete.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="progress">Receives progress after each attempt, or null. With simultaneous requests it is called
        /// from several threads.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        public async Task<PerformanceResult> RunAsync(PerformanceRequest request, IProgress<PerformanceProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            PerformanceRequest given = request.Copy();
            given.Settings = TelemetrySetup.ExplicitCopy(request.Settings, request.Telemetry, request.TelemetrySink);
            PerformancePlan plan = PerformancePlanner.Plan(given);
            int seed = request.Seed ?? RandomNumberGenerator.GetInt32(Int32.MaxValue);
            if (given.RunId == null && given.TelemetrySink != null) given.RunId = "wfp_" + Guid.NewGuid().ToString("N");
            StepRun run = Begin(given, plan);
            run.Run(r => { if (given.Recorder == null) r.Seed = seed; });
            run.Open();
            try
            {
                using (PerformanceRunner runner = new PerformanceRunner(given, plan, seed, run, progress ?? given.Progress, token))
                {
                    PerformanceResult result = await runner.RunAsync().ConfigureAwait(false);
                    if (given.Recorder == null) run.Run(r => r.ServedModel ??= result.ServedModel);
                    TelemetryStatusEnum status = result.Complete ? TelemetryStatusEnum.Ok : token.IsCancellationRequested ? TelemetryStatusEnum.Canceled : TelemetryStatusEnum.Failed;
                    await run.EndAsync(status, result.Complete ? null : String.Join("; ", result.IncompleteReasons), result.Warnings).ConfigureAwait(false);
                    return result;
                }
            }
            catch (Exception ex)
            {
                await run.FailAsync(ex).ConfigureAwait(false);
                throw;
            }
        }

        private static StepRun Begin(PerformanceRequest request, PerformancePlan plan)
        {
            RunSettings step = plan.StepSettings.Values;
            if (request.Recorder != null) return StepRun.Inside(request.Recorder, TelemetryPhaseEnum.Performance, plan.Requests, TelemetrySetup.Policy(step, request.Recorder.RunPolicy.Transcripts));
            // All samples are kept alike: a measurement has no outcome to choose by.
            TelemetryOptions options = TelemetrySetup.Options(request.Telemetry, step, TranscriptRetentionEnum.All, request.SecretValues, new object?[] { request.Subject }, request.Pricing, request.RedactEndpoint, 0);
            return StepRun.Alone(request.RunId ?? "wfp_none", options, request.TelemetrySink, request.Subject!.Info, null, request.Labels, request.Profile?.Name, plan.StepSettings, TelemetryPhaseEnum.Performance, plan.Requests);
        }
    }
}
