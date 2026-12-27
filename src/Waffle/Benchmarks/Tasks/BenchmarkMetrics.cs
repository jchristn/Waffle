namespace Waffle.Benchmarks.Tasks
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Scoring;

    /// <summary>
    /// Builds metrics with their Wilson intervals. Thread safe (stateless).
    /// </summary>
    internal static class BenchmarkMetrics
    {
        internal static BenchmarkMetric Share(string name, string description, int correct, int total)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(total);
            ArgumentOutOfRangeException.ThrowIfNegative(correct);
            ScoreInterval interval = WilsonInterval.Compute(correct, total);
            return new BenchmarkMetric { Name = name, Description = description, Correct = correct, Total = total, Accuracy = total < 1 ? 0 : correct / (double)total, Low = interval.Low, High = interval.High };
        }

        internal static BenchmarkMetric Accuracy(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            return Share("accuracy", "Correct answers of all items", items.Count(i => i.Correct), items.Count);
        }

        // The mean over categories. Its interval is the Wilson interval for as many items as would give a plain share the same variance.
        internal static BenchmarkMetric Macro(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            BenchmarkMetric ret = new BenchmarkMetric { Name = "macroAccuracy", Description = "Mean of the accuracy of each category", Total = items.Count };
            List<IGrouping<string, BenchmarkItemResult>> groups = items.GroupBy(i => i.Category, StringComparer.Ordinal).ToList();
            if (groups.Count < 1) return ret;
            ret.Accuracy = groups.Average(g => g.Count(i => i.Correct) / (double)g.Count());
            double variance = groups.Sum(g =>
            {
                // A category in which everything is right or wrong still has a variance.
                double p = (g.Count(i => i.Correct) + 0.5) / (g.Count() + 1.0);
                return p * (1 - p) / g.Count();
            }) / groups.Count / groups.Count;
            double share = (ret.Accuracy * items.Count + 0.5) / (items.Count + 1.0);
            int effective = (int)Math.Clamp(Math.Round(share * (1 - share) / variance), 1, items.Count);
            ScoreInterval interval = WilsonInterval.FromProportion(ret.Accuracy, effective);
            ret.Low = interval.Low;
            ret.High = interval.High;
            return ret;
        }
    }
}
