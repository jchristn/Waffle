namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Rows of the dimensions and sub-dimensions of a run, for its report and for the scores so far. Not thread safe.
    /// </summary>
    internal sealed class DimensionRows
    {
        /// <summary>
        /// Dimensions.
        /// </summary>
        internal List<RunDimension> Dimensions { get; } = new List<RunDimension>();

        /// <summary>
        /// Sub-dimensions.
        /// </summary>
        internal List<RunSubDimension> SubDimensions { get; } = new List<RunSubDimension>();

        /// <summary>
        /// Create the rows from scores.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="scores">Scores, in the order of the rows.</param>
        /// <param name="cases">Rows of all cases of the run. They say how many are planned and how many have ended.</param>
        /// <returns>Rows.</returns>
        internal static DimensionRows From(Run run, IReadOnlyList<DimensionResult> scores, IReadOnlyList<RunCase> cases)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(scores, nameof(scores));
            Require.NotNull(cases, nameof(cases));
            DimensionRows ret = new DimensionRows();
            ILookup<string, RunCase> planned = cases.Where(c => c.Status != "notApplicable").ToLookup(c => c.Dimension, StringComparer.Ordinal);
            foreach (DimensionResult d in scores)
            {
                List<RunCase> own = planned[d.Id].ToList();
                ret.Dimensions.Add(new RunDimension
                {
                    TenantId = run.TenantId, RunId = run.Id, Position = ret.Dimensions.Count, Dimension = d.Id, Name = d.Name, Score = d.Score, Low = d.Low, High = d.High, Cases = d.Cases, PlannedCases = own.Count, CompletedCases = own.Count(Ended), Trials = d.Trials,
                    ChecksTotal = d.Checks.Total, ChecksPassed = d.Checks.Passed, ChecksDeterministic = d.Checks.Deterministic, ChecksJudged = d.Checks.Judged, ChecksNotGraded = d.Checks.NotGraded,
                    Errors = d.Errors, NotApplicable = d.NotApplicable, Confidence = ReportStore.Lower(d.Confidence.Label.ToString()), ConfidenceReasons = d.Confidence.Reasons, TrialAgreement = d.Stability.TrialAgreement, ParaphraseSpread = d.Stability.ParaphraseSpread
                });
                foreach (SubDimensionResult s in d.SubDimensions)
                {
                    List<RunCase> parts = own.Where(c => c.SubDimension == s.Id).ToList();
                    ret.SubDimensions.Add(new RunSubDimension
                    {
                        TenantId = run.TenantId, RunId = run.Id, Position = ret.SubDimensions.Count, Dimension = d.Id, SubDimension = s.Id, Score = s.Score, Low = s.Low, High = s.High, Cases = s.Cases, PlannedCases = parts.Count, CompletedCases = parts.Count(Ended), Trials = s.Trials,
                        Indicative = s.Indicative, TrapScore = s.TrapScore, ControlScore = s.ControlScore, Confidence = ReportStore.Lower(s.Confidence.Label.ToString()), ConfidenceReasons = s.Confidence.Reasons, Metrics = s.Metrics,
                        Curve = s.Curve == null ? null : ServerJson.ToElement(s.Curve), Grid = s.Grid == null ? null : ServerJson.ToElement(s.Grid), Calibration = s.Calibration == null ? null : ServerJson.ToElement(s.Calibration)
                    });
                }
            }
            return ret;
        }

        private static bool Ended(RunCase c)
        {
            return c.TrialCount > 0 && c.CompletedTrials >= c.TrialCount;
        }
    }
}
