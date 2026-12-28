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

        internal static IEnumerable<BenchmarkMetric> PerCategory(IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            return items.GroupBy(i => i.Category, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => Share("category: " + g.Key, "Correct answers in this category", g.Count(i => i.Correct), g.Count()));
        }

        // The mean of points from 0 to 1. Its interval is the Wilson interval for as many items as would give a plain share the same variance.
        internal static BenchmarkMetric Mean(string name, string description, IReadOnlyList<BenchmarkItemResult> items)
        {
            ArgumentNullException.ThrowIfNull(items);
            BenchmarkMetric ret = new BenchmarkMetric { Name = name, Description = description, Total = items.Count };
            if (items.Count < 1) return ret;
            List<double> points = items.Select(i => i.Points ?? (i.Correct ? 1 : 0)).ToList();
            ret.Accuracy = Math.Clamp(points.Average(), 0, 1);
            // Two imagined items, one right and one wrong, keep the variance above zero.
            double mean = (points.Sum() + 1) / (points.Count + 2);
            double variance = (points.Sum(p => (p - mean) * (p - mean)) + ((1 - mean) * (1 - mean)) + (mean * mean)) / (points.Count + 2);
            int effective = (int)Math.Clamp(Math.Round(items.Count * mean * (1 - mean) / variance), items.Count, 1000000);
            ScoreInterval interval = WilsonInterval.FromProportion(ret.Accuracy, effective);
            ret.Low = interval.Low;
            ret.High = interval.High;
            return ret;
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
