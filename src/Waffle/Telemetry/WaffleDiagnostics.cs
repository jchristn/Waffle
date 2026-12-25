namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.Metrics;
    using System.Threading;
    using Waffle.Hosting;
    using Waffle.Provenance;

    /// <summary>
    /// Spans and metrics for OpenTelemetry, made with the .NET base libraries only. A host that wants them collects the
    /// activity source and the meter named Waffle; without a collector they cost next to nothing. Thread safe.
    /// </summary>
    public static class WaffleDiagnostics
    {
        /// <summary>
        /// Name of the activity source and of the meter.
        /// </summary>
        public const string Name = "Waffle";

        internal static readonly ActivitySource Source = new ActivitySource(Name, EnvironmentCapture.Tool().Version);

        private static readonly Meter _Meter = new Meter(Name, EnvironmentCapture.Tool().Version);
        private static readonly Histogram<double> _RequestDuration = _Meter.CreateHistogram<double>("waffle_request_duration_seconds", "s", "Duration of requests, retries included.");
        private static readonly Histogram<double> _FirstOutput = _Meter.CreateHistogram<double>("waffle_first_output_seconds", "s", "Time to first output of streamed attempts.");
        private static readonly Histogram<double> _TokensPerSecond = _Meter.CreateHistogram<double>("waffle_output_tokens_per_second", "{token}/s", "Output tokens per second after the first output.");
        private static readonly Histogram<double> _StageDuration = _Meter.CreateHistogram<double>("waffle_trial_stage_duration_seconds", "s", "Time a trial spent in each stage.");
        private static readonly Histogram<double> _GraderDuration = _Meter.CreateHistogram<double>("waffle_grader_duration_seconds", "s", "Duration of grader calls.");
        private static readonly Counter<long> _Runs = _Meter.CreateCounter<long>("waffle_runs", "{run}", "Finished runs.");
        private static readonly Counter<long> _Trials = _Meter.CreateCounter<long>("waffle_trials", "{trial}", "Finished trials.");
        private static readonly Counter<long> _Attempts = _Meter.CreateCounter<long>("waffle_attempts", "{attempt}", "Attempts to send a request.");
        private static readonly Counter<long> _Retries = _Meter.CreateCounter<long>("waffle_retries", "{attempt}", "Attempts that were repeated.");
        private static readonly Counter<long> _Tokens = _Meter.CreateCounter<long>("waffle_tokens", "{token}", "Tokens used.");
        private static readonly Counter<double> _Cost = _Meter.CreateCounter<double>("waffle_cost_usd", "USD", "Cost at the configured prices.");
        private static readonly Counter<long> _Checks = _Meter.CreateCounter<long>("waffle_checks", "{check}", "Checks made.");
        private static readonly Counter<long> _DroppedRecords = _Meter.CreateCounter<long>("waffle_dropped_records", "{record}", "Telemetry records that were lost or lost their content.");
        private static long _ActiveRuns = 0;
        private static long _QueueDepth = 0;
        private static long _ConnectedRunners = 0;
        private static long _SpoolBytes = 0;

        static WaffleDiagnostics()
        {
            _Meter.CreateObservableGauge<long>("waffle_active_runs", () => Interlocked.Read(ref _ActiveRuns), "{run}", "Runs in progress.");
            _Meter.CreateObservableGauge<long>("waffle_queue_depth", () => Interlocked.Read(ref _QueueDepth), "{trial}", "Trials waiting for a place.");
            _Meter.CreateObservableGauge<long>("waffle_connected_runners", () => Interlocked.Read(ref _ConnectedRunners), "{runner}", "Connected runners.");
            _Meter.CreateObservableGauge<long>("waffle_spool_bytes", () => Interlocked.Read(ref _SpoolBytes), "By", "Telemetry waiting on disk.");
        }

        /// <summary>
        /// Runners connected to this process. Set by a server. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public static long ConnectedRunners
        {
            get { return Interlocked.Read(ref _ConnectedRunners); }
            set { Interlocked.Exchange(ref _ConnectedRunners, Guard.AtLeastZero(value)); }
        }

        internal static void ChangeRuns(int delta)
        {
            Interlocked.Add(ref _ActiveRuns, delta);
        }

        internal static void ChangeQueue(int delta)
        {
            Interlocked.Add(ref _QueueDepth, delta);
        }

        internal static void ChangeSpool(long delta)
        {
            if (delta != 0) Interlocked.Add(ref _SpoolBytes, delta);
        }

        internal static void RunEnded(TelemetryStatusEnum status)
        {
            _Runs.Add(1, Tag("outcome", TelemetryLabels.Name<TelemetryStatusEnum>(status)));
        }

        internal static void Dropped(long records, long content)
        {
            if (records > 0) _DroppedRecords.Add(records, Tag("what", "record"));
            if (content > 0) _DroppedRecords.Add(content, Tag("what", "content"));
        }

        internal static void TrialEnded(TrialTelemetry trial, string? dimension)
        {
            if (!_Trials.Enabled && !_StageDuration.Enabled) return;
            KeyValuePair<string, object?> d = Tag("dimension", TelemetryLabels.Dimension(dimension));
            _Trials.Add(1, d, Tag("outcome", TelemetryLabels.Name<TelemetryStatusEnum>(trial.Status)));
            Stage(trial.QueueMs, TelemetryStageEnum.Queued, d);
            Stage(trial.SetupMs, TelemetryStageEnum.Setup, d);
            Stage(trial.ModelMs, TelemetryStageEnum.Model, d);
            Stage(trial.ToolMs, TelemetryStageEnum.Tool, d);
            Stage(trial.WorkspaceMs, TelemetryStageEnum.Workspace, d);
            Stage(trial.GradingMs, TelemetryStageEnum.Grading, d);
            Stage(trial.CleanupMs, TelemetryStageEnum.Cleanup, d);
        }

        internal static void RequestEnded(RequestTelemetry request)
        {
            if (!_RequestDuration.Enabled) return;
            _RequestDuration.Record((request.DurationMs ?? 0) / 1000, Provider(request), Purpose(request), Tag("outcome", TelemetryLabels.Name<TelemetryStatusEnum>(request.Status)));
        }

        internal static void AttemptEnded(AttemptTelemetry attempt, RequestTelemetry? request)
        {
            KeyValuePair<string, object?> provider = Provider(request);
            KeyValuePair<string, object?> purpose = Purpose(request);
            if (_Attempts.Enabled) _Attempts.Add(1, provider, purpose, Tag("outcome", attempt.ErrorClass == null ? TelemetryLabels.Name<TelemetryStatusEnum>(attempt.Status) : TelemetryLabels.Name(attempt.ErrorClass)));
            if (attempt.RetryDecision == TelemetryRetryEnum.Retried) _Retries.Add(1, provider, purpose, Tag("reason", TelemetryLabels.Name(attempt.ErrorClass)));
            if (attempt.FirstOutputMs != null) _FirstOutput.Record(attempt.FirstOutputMs.Value / 1000, provider, purpose);
            if (attempt.OutputTokensPerSecond != null) _TokensPerSecond.Record(attempt.OutputTokensPerSecond.Value, provider, purpose);
            if (_Tokens.Enabled)
            {
                Tokens(attempt.InputTokens, "input", provider, purpose);
                Tokens(attempt.OutputTokens, "output", provider, purpose);
                Tokens(attempt.CachedInputTokens, "cached_input", provider, purpose);
                Tokens(attempt.CacheWriteTokens, "cache_write", provider, purpose);
                Tokens(attempt.ReasoningTokens, "reasoning", provider, purpose);
            }
            if (attempt.CostUsd != null) _Cost.Add((double)attempt.CostUsd.Value, provider, purpose);
        }

        internal static void CheckEnded(CheckTelemetry check)
        {
            if (_Checks.Enabled) _Checks.Add(1, Tag("grader", TelemetryLabels.Grader(check.Grader)), Tag("outcome", TelemetryLabels.Name<TelemetryStatusEnum>(check.Status)));
        }

        internal static void GraderEnded(string? grader, double ms)
        {
            _GraderDuration.Record(ms / 1000, Tag("grader", TelemetryLabels.Grader(grader)));
        }

        private static void Stage(double? ms, TelemetryStageEnum stage, KeyValuePair<string, object?> dimension)
        {
            if (ms != null) _StageDuration.Record(ms.Value / 1000, Tag("stage", TelemetryLabels.Name<TelemetryStageEnum>(stage)), dimension);
        }

        private static void Tokens(long? count, string type, KeyValuePair<string, object?> provider, KeyValuePair<string, object?> purpose)
        {
            if (count != null) _Tokens.Add(count.Value, provider, purpose, Tag("type", type));
        }

        private static KeyValuePair<string, object?> Provider(RequestTelemetry? request)
        {
            return Tag("provider", TelemetryLabels.Provider(request?.Provider));
        }

        private static KeyValuePair<string, object?> Purpose(RequestTelemetry? request)
        {
            return Tag("purpose", TelemetryLabels.Name<RequestPurposeEnum>(request?.Purpose));
        }

        private static KeyValuePair<string, object?> Tag(string name, string value)
        {
            return new KeyValuePair<string, object?>(name, value);
        }
    }
}
