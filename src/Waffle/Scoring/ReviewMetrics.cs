namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Pools the graded reviews of a sub-dimension into named rates. Thread safe (stateless).
    /// </summary>
    public static class ReviewMetrics
    {
        /// <summary>
        /// Add recall (defects found over defects seeded), precision (defects found over defects found plus false
        /// findings), falsePositivesPerChange and locationRate (defects named at the right place over defects whose place is graded), pooled
        /// over every graded trial that has a review. A rate with nothing to divide by is left out, and nothing is added
        /// when no trial has a review.
        /// </summary>
        /// <param name="metrics">Metrics to add to. Not null.</param>
        /// <param name="cases">Cases. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Add(Dictionary<string, double> metrics, IEnumerable<CaseResult> cases)
        {
            ArgumentNullException.ThrowIfNull(metrics);
            cases = Guard.NoNulls(cases, nameof(cases));
            List<ReviewOutcome> reviews = cases.SelectMany(c => c.Trials).Where(t => t.Status == TrialStatusEnum.Graded)
                .SelectMany(t => t.Checks).Where(k => k.Review != null).Select(k => k.Review!).ToList();
            if (reviews.Count < 1) return;
            double seeded = reviews.Sum(r => (double)r.Seeded);
            double placed = reviews.Sum(r => (double)r.Placed);
            double found = reviews.Sum(r => (double)r.Found);
            double wrong = reviews.Sum(r => (double)r.FalsePositives);
            if (seeded > 0) metrics["recall"] = found / seeded;
            if (placed > 0) metrics["locationRate"] = reviews.Sum(r => (double)r.Located) / placed;
            if (found + wrong > 0) metrics["precision"] = found / (found + wrong);
            metrics["falsePositivesPerChange"] = wrong / reviews.Count;
        }
    }
}
