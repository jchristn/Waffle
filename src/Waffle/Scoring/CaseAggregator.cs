namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Aggregation rules shared by the scorer and the comparer. Thread safe (stateless).
    /// <para>Trial score: passed required checks / required checks that were graded (NotGraded excluded); an
    /// errored trial scores 0 and stays in the denominator; a graded trial with no gradable required check is not
    /// counted. Case score: mean of counted trial scores. Sub-dimension score: mean of the kind group means (trap,
    /// control, standard), so trap and control templates weigh equally whatever their case counts. Dimension score:
    /// mean of sub-dimension scores. Overall: mean of dimension scores.</para>
    /// </summary>
    public static class CaseAggregator
    {
        /// <summary>
        /// Score one trial, setting TrialResult.Score. Returns null when the trial does not count.
        /// </summary>
        /// <param name="trial">Trial.</param>
        /// <returns>Score, or null when not counted (not applicable, not run, or nothing gradable).</returns>
        public static double? ScoreTrial(TrialResult trial)
        {
            ArgumentNullException.ThrowIfNull(trial);
            if (trial.Status == TrialStatusEnum.Error)
            {
                trial.Score = 0;
                return 0;
            }
            if (trial.Status != TrialStatusEnum.Graded) return null;
            List<CheckResult> gradable = trial.Checks.Where(c => c.Required && c.Status != CheckStatusEnum.NotGraded).ToList();
            if (gradable.Count == 0)
            {
                trial.Score = 0;
                return null;
            }
            trial.Score = gradable.Count(c => c.Status == CheckStatusEnum.Passed) / (double)gradable.Count;
            return trial.Score;
        }

        /// <summary>
        /// The trials of a case that count toward its score.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Counted trials (scores set).</returns>
        public static List<TrialResult> CountedTrials(CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(c);
            List<TrialResult> ret = new List<TrialResult>();
            if (!IsGradedStatus(c)) return ret;
            foreach (TrialResult t in c.Trials) if (ScoreTrial(t) != null) ret.Add(t);
            return ret;
        }

        /// <summary>
        /// Score a case: sets Score, PassAll and PassAny from its trials.
        /// </summary>
        /// <param name="c">Case.</param>
        public static void ScoreCase(CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(c);
            List<TrialResult> counted = CountedTrials(c);
            if (counted.Count == 0)
            {
                c.Score = null;
                c.PassAll = false;
                c.PassAny = false;
                return;
            }
            c.Score = counted.Average(t => t.Score);
            c.PassAll = counted.All(t => FullPass(t));
            c.PassAny = counted.Any(t => FullPass(t));
        }

        /// <summary>
        /// True when a trial was graded and every gradable required check passed.
        /// </summary>
        /// <param name="t">Trial.</param>
        /// <returns>True on a full pass.</returns>
        public static bool FullPass(TrialResult t)
        {
            ArgumentNullException.ThrowIfNull(t);
            return t.Status == TrialStatusEnum.Graded && t.Score >= 1.0 - 1e-12;
        }

        /// <summary>
        /// True when the case status is graded (not notApplicable or notRun).
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>True when graded.</returns>
        public static bool IsGradedStatus(CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(c);
            return !String.Equals(c.Status, "notApplicable", StringComparison.OrdinalIgnoreCase) && !String.Equals(c.Status, "notRun", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Mean of kind group means over scored cases, or null.
        /// </summary>
        /// <param name="cases">Cases with Score set.</param>
        /// <returns>Score.</returns>
        public static double? SubDimensionScore(IEnumerable<CaseResult> cases)
        {
            cases = Guard.NoNulls(cases, nameof(cases));
            List<double> means = cases.Where(c => c.Score != null).GroupBy(c => c.Kind, StringComparer.OrdinalIgnoreCase).Select(g => g.Average(c => c.Score!.Value)).ToList();
            return means.Count == 0 ? (double?)null : means.Average();
        }

        /// <summary>
        /// Mean of sub-dimension scores, or null.
        /// </summary>
        /// <param name="cases">Cases of one dimension.</param>
        /// <returns>Score.</returns>
        public static double? DimensionScore(IEnumerable<CaseResult> cases)
        {
            cases = Guard.NoNulls(cases, nameof(cases));
            List<double> subs = cases.GroupBy(c => c.SubDimension, StringComparer.Ordinal).Select(g => SubDimensionScore(g)).Where(s => s != null).Select(s => s!.Value).ToList();
            return subs.Count == 0 ? (double?)null : subs.Average();
        }

        /// <summary>
        /// Mean of dimension scores, or null.
        /// </summary>
        /// <param name="cases">Cases.</param>
        /// <returns>Score.</returns>
        public static double? OverallScore(IEnumerable<CaseResult> cases)
        {
            cases = Guard.NoNulls(cases, nameof(cases));
            List<double> dims = cases.GroupBy(c => c.Dimension, StringComparer.Ordinal).Select(g => DimensionScore(g)).Where(s => s != null).Select(s => s!.Value).ToList();
            return dims.Count == 0 ? (double?)null : dims.Average();
        }
    }
}
