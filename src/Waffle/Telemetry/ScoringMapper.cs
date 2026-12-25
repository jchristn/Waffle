namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Makes scoring records from a finished report. Thread safe (stateless).
    /// </summary>
    public static class ScoringMapper
    {
        private const string _Method = "stratified bootstrap over cases, 95%; Wilson over the case count when the bootstrap has no width";

        /// <summary>
        /// One record for the whole run, one for each dimension and one for each sub-dimension.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Records, ready to write.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static List<ScoringTelemetry> From(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            List<ScoringTelemetry> ret = new List<ScoringTelemetry>();
            int scored = report.Dimensions.Count(d => d.Score != null);

            ScoringTelemetry overall = Start("overall", "overall", report.Overall.Score, report.Overall.Low, report.Overall.High, report.Cases, report);
            overall.Weight = 1;
            overall.Inputs!["dimensions"] = report.Overall.Dimensions.ToString(CultureInfo.InvariantCulture);
            overall.SetMissing(TelemetryMissingEnum.NotApplicable, "confidence", "confidenceRules", "trapScore", "controlScore", "metrics");
            ret.Add(overall);

            foreach (DimensionResult d in report.Dimensions)
            {
                ScoringTelemetry r = Start("dimension", d.Id, d.Score, d.Low, d.High, report.Cases.Where(c => c.Dimension == d.Id), report);
                r.Weight = d.Score == null || scored == 0 ? 0 : 1.0 / scored;
                Confidence(r, d.Confidence);
                r.SetMissing(TelemetryMissingEnum.NotApplicable, "trapScore", "controlScore", "metrics");
                ret.Add(r);
                int subs = d.SubDimensions.Count(s => s.Score != null);
                foreach (SubDimensionResult s in d.SubDimensions)
                {
                    ScoringTelemetry t = Start("subDimension", s.Id, s.Score, s.Low, s.High, report.Cases.Where(c => c.SubDimension == s.Id), report);
                    t.Weight = s.Score == null || subs == 0 ? 0 : r.Weight / subs;
                    t.TrapScore = s.TrapScore;
                    t.ControlScore = s.ControlScore;
                    t.Metrics = new Dictionary<string, double>(s.Metrics, StringComparer.Ordinal);
                    Confidence(t, s.Confidence);
                    t.SetMissing(TelemetryMissingEnum.NotApplicable, "trapScore", "controlScore");
                    ret.Add(t);
                }
            }
            return ret;
        }

        private static ScoringTelemetry Start(string scope, string target, double? score, double? low, double? high, IEnumerable<CaseResult> cases, EvaluationReport report)
        {
            List<CaseResult> all = cases.ToList();
            List<TrialResult> trials = all.SelectMany(c => CaseAggregator.CountedTrials(c)).ToList();
            List<CheckResult> checks = all.SelectMany(c => c.Trials).Where(t => t.Status == TrialStatusEnum.Graded).SelectMany(t => t.Checks).Where(c => c.Required && c.Status != CheckStatusEnum.NotGraded).ToList();
            ScoringTelemetry r = new ScoringTelemetry
            {
                Scope = scope,
                Target = target,
                Score = score,
                Low = low,
                High = high,
                HalfWidth = (high - low) / 2,
                IntervalMethod = _Method,
                Cases = all.Count(c => c.Score != null),
                Trials = trials.Count,
                ErrorTrials = trials.Count(t => t.Status == TrialStatusEnum.Error),
                NotApplicable = all.Count(c => String.Equals(c.Status, "notApplicable", StringComparison.OrdinalIgnoreCase)),
                DeterministicChecks = checks.Count(c => !c.Judged),
                JudgedChecks = checks.Count(c => c.Judged),
                Inputs = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { "bootstrapResamples", report.Settings.BootstrapResamples.ToString(CultureInfo.InvariantCulture) },
                    { "capacityThreshold", report.Settings.CapacityThreshold.ToString(CultureInfo.InvariantCulture) },
                    { "maxErrorRate", report.Settings.MaxErrorRate.ToString(CultureInfo.InvariantCulture) },
                    { "seed", report.Settings.Seed.ToString(CultureInfo.InvariantCulture) },
                    { "trialsPerCase", report.Settings.Trials.ToString(CultureInfo.InvariantCulture) }
                },
                ExcludedCases = new Dictionary<string, string>(StringComparer.Ordinal),
                Status = score == null ? TelemetryStatusEnum.NotGraded : TelemetryStatusEnum.Ok
            };
            foreach (CaseResult c in all.Where(c => c.Score == null)) r.ExcludedCases[c.CaseId] = c.Reason ?? c.Trials.FirstOrDefault(t => t.Error != null)?.Error ?? c.Status;
            if (score == null) r.SetMissing(TelemetryMissingEnum.NotApplicable, "score", "low", "high", "halfWidth");
            r.SetMissing(TelemetryMissingEnum.NotApplicable, "durationMs");
            return r;
        }

        private static void Confidence(ScoringTelemetry r, ConfidenceInfo confidence)
        {
            r.Confidence = confidence.Label;
            r.ConfidenceRules = new List<string>(confidence.Reasons);
        }
    }
}
