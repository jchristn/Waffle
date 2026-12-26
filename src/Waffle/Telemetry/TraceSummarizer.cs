namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hosting;

    /// <summary>
    /// Adds up the records of a trace. Give it each piece of work once, as TraceReader.ReadAsync does. Not thread safe.
    /// </summary>
    public sealed class TraceSummarizer
    {
        private static readonly string[] _Stages = new string[] { "queueMs", "setupMs", "requestWaitMs", "retryWaitMs", "modelMs", "toolMs", "workspaceMs", "gradingMs", "cleanupMs", "otherMs" };
        private static readonly string[] _Timings = new string[] { "limiterWaitMs", "headersMs", "firstOutputMs", "totalMs", "gapP95Ms", "outputTokensPerSecond" };

        private readonly TraceSummary _Summary = new TraceSummary();
        private readonly Dictionary<string, List<double>> _Values = new Dictionary<string, List<double>>(StringComparer.Ordinal);
        private readonly Dictionary<string, TraceDimensionSummary> _Dimensions = new Dictionary<string, TraceDimensionSummary>(StringComparer.Ordinal);

        /// <summary>
        /// Add a record.
        /// </summary>
        /// <param name="record">Record. Not null.</param>
        /// <param name="dimension">Dimension of the case the record belongs to, or null.</param>
        /// <exception cref="ArgumentNullException">Record is null.</exception>
        public void Add(TelemetryRecord record, string? dimension)
        {
            ArgumentNullException.ThrowIfNull(record);
            _Summary.Records++;
            Count(_Summary.Kinds, record.Kind.ToString());
            switch (record)
            {
                case RunTelemetry r:
                    _Summary.RunId = r.RunId;
                    _Summary.Status = r.Status;
                    _Summary.Model = r.RequestedModel;
                    _Summary.Score = r.Score;
                    _Summary.DurationMs = r.DurationMs;
                    _Summary.TelemetryComplete = r.TelemetryComplete;
                    _Summary.DroppedRecords = r.DroppedRecords ?? 0;
                    _Summary.DroppedContent = r.DroppedContent ?? 0;
                    break;
                case CaseTelemetry c:
                    if (c.Dimension != null) Dimension(c.Dimension).Cases++;
                    break;
                case TrialTelemetry t:
                    Count(_Summary.Trials, t.Status.ToString());
                    foreach (string stage in _Stages)
                    {
                        double? ms = TelemetryAccess.Get(t, stage) as double?;
                        if (ms != null) _Summary.StageMs[stage] = (_Summary.StageMs.TryGetValue(stage, out double sum) ? sum : 0) + ms.Value;
                    }
                    if (dimension != null)
                    {
                        TraceDimensionSummary d = Dimension(dimension);
                        d.Trials++;
                        if (t.Status == TelemetryStatusEnum.Ok) d.Passed++;
                        else if (t.Status == TelemetryStatusEnum.Failed) d.Failed++;
                        else if (t.Status != TelemetryStatusEnum.Skipped && t.Status != TelemetryStatusEnum.NotGraded) d.Errors++;
                        d.DurationMs += t.DurationMs ?? 0;
                        d.InputTokens = Guard.Add(d.InputTokens, t.InputTokens ?? 0);
                        d.OutputTokens = Guard.Add(d.OutputTokens, t.OutputTokens ?? 0);
                    }
                    break;
                case RequestTelemetry r:
                    Count(_Summary.Requests, (r.Purpose ?? RequestPurposeEnum.Subject).ToString());
                    break;
                case PerformanceSampleTelemetry:
                    break;
                case AttemptTelemetry a:
                    _Summary.Attempts++;
                    if (a.RetryDecision == TelemetryRetryEnum.Retried) _Summary.Retries++;
                    if (a.ErrorClass != null) Count(_Summary.Errors, a.ErrorClass.Value.ToString());
                    _Summary.InputTokens = Guard.Add(_Summary.InputTokens, a.InputTokens ?? 0);
                    _Summary.OutputTokens = Guard.Add(_Summary.OutputTokens, a.OutputTokens ?? 0);
                    _Summary.CostUsd += (double)(a.CostUsd ?? 0);
                    foreach (string name in _Timings)
                    {
                        double? value = TelemetryAccess.Get(a, name) as double?;
                        if (value == null) continue;
                        List<double>? list;
                        if (!_Values.TryGetValue(name, out list)) _Values[name] = list = new List<double>();
                        list.Add(value.Value);
                    }
                    break;
                case ToolCallTelemetry:
                    _Summary.ToolCalls++;
                    break;
                case CheckTelemetry c:
                    Count(_Summary.Checks, c.Status.ToString());
                    break;
                case EventTelemetry e:
                    Count(_Summary.Events, (e.EventType ?? TelemetryEventEnum.Warning).ToString());
                    break;
            }
        }

        /// <summary>
        /// The totals so far.
        /// </summary>
        /// <param name="reader">Reader the records came from, for what it could not read, or null.</param>
        /// <returns>Summary.</returns>
        public TraceSummary Finish(TraceReader? reader)
        {
            if (reader != null)
            {
                _Summary.DamagedLines = reader.DamagedLines;
                _Summary.UnknownRecords = reader.UnknownRecords;
                _Summary.Truncated = reader.Truncated;
            }
            _Summary.Timings = new SortedDictionary<string, TraceStatistic>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<double>> v in _Values) _Summary.Timings[v.Key] = Statistic(v.Value);
            _Summary.Dimensions = _Dimensions.Values.OrderBy(d => d.Dimension, StringComparer.Ordinal).ToList();
            return _Summary;
        }

        private static TraceStatistic Statistic(List<double> values)
        {
            List<double> sorted = values.OrderBy(v => v).ToList();
            int n = sorted.Count;
            return new TraceStatistic
            {
                Count = n,
                Median = n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2,
                P95 = sorted[(int)Math.Ceiling(0.95 * n) - 1],
                Max = sorted[n - 1],
                Sum = sorted.Sum()
            };
        }

        private static void Count(SortedDictionary<string, long> counts, string key)
        {
            long n;
            counts.TryGetValue(key, out n);
            counts[key] = n + 1;
        }

        private TraceDimensionSummary Dimension(string name)
        {
            TraceDimensionSummary? d;
            if (!_Dimensions.TryGetValue(name, out d)) _Dimensions[name] = d = new TraceDimensionSummary { Dimension = name };
            return d;
        }
    }
}
