namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Statistics of measured values. Thread safe (stateless).
    /// </summary>
    public static class PerformanceMath
    {
        /// <summary>
        /// Fewest samples for a 95th percentile. With fewer, it would only repeat the maximum.
        /// </summary>
        public const int MinimumP95Samples = 20;

        /// <summary>
        /// Fewest samples for a 99th percentile.
        /// </summary>
        public const int MinimumP99Samples = 100;

        /// <summary>
        /// Summarize values.
        /// </summary>
        /// <param name="values">Values, finite and at least 0. Not null.</param>
        /// <param name="unit">Unit. Not null.</param>
        /// <param name="estimated">Whether any value rests on an estimated token count.</param>
        /// <param name="reason">Why there are no values, used when the list is empty.</param>
        /// <returns>Statistics.</returns>
        /// <exception cref="ArgumentOutOfRangeException">A value is negative or not finite.</exception>
        public static MetricStatistics Summarize(IEnumerable<double> values, string unit, bool estimated, string? reason)
        {
            ArgumentNullException.ThrowIfNull(values);
            ArgumentNullException.ThrowIfNull(unit);
            List<double> sorted = values.ToList();
            foreach (double v in sorted)
                if (!Double.IsFinite(v) || v < 0) throw new ArgumentOutOfRangeException(nameof(values), v, "Values must be finite and at least 0.");
            sorted.Sort();
            int n = sorted.Count;
            MetricStatistics ret = new MetricStatistics { Unit = unit, Count = n, Estimated = estimated && n > 0 };
            if (n < 1)
            {
                string why = String.IsNullOrEmpty(reason) ? "no samples" : reason;
                foreach (string name in new string[] { "minimum", "median", "mean", "maximum", "standardDeviation", "p95", "p99" }) ret.Missing[name] = why;
                return ret;
            }
            ret.Minimum = sorted[0];
            ret.Maximum = sorted[n - 1];
            ret.Median = Median(sorted);
            double mean = sorted.Sum() / n;
            ret.Mean = mean;
            if (n > 1) ret.StandardDeviation = Math.Sqrt(sorted.Sum(v => (v - mean) * (v - mean)) / (n - 1));
            else ret.Missing["standardDeviation"] = Needs(2, n);
            if (n >= MinimumP95Samples) ret.P95 = Percentile(sorted, 95);
            else ret.Missing["p95"] = Needs(MinimumP95Samples, n);
            if (n >= MinimumP99Samples) ret.P99 = Percentile(sorted, 99);
            else ret.Missing["p99"] = Needs(MinimumP99Samples, n);
            return ret;
        }

        /// <summary>
        /// Percentile by nearest rank: the smallest value that at least the given share of values do not exceed.
        /// </summary>
        /// <param name="sorted">Values in ascending order, at least one. Not null.</param>
        /// <param name="percent">Percent, 1 to 100.</param>
        /// <returns>One of the values.</returns>
        /// <exception cref="ArgumentException">The list is empty.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Percent is out of range.</exception>
        public static double Percentile(IReadOnlyList<double> sorted, int percent)
        {
            ArgumentNullException.ThrowIfNull(sorted);
            if (sorted.Count < 1) throw new ArgumentException("A percentile needs at least one value.", nameof(sorted));
            if (percent < 1 || percent > 100) throw new ArgumentOutOfRangeException(nameof(percent), percent, "Percent must be between 1 and 100.");
            // Whole numbers, so that 95% of 20 is exactly rank 19.
            long rank = ((long)sorted.Count * percent + 99) / 100;
            return sorted[(int)rank - 1];
        }

        /// <summary>
        /// Median of sorted values.
        /// </summary>
        /// <param name="sorted">Values in ascending order, at least one. Not null.</param>
        /// <returns>Median.</returns>
        /// <exception cref="ArgumentException">The list is empty.</exception>
        public static double Median(IReadOnlyList<double> sorted)
        {
            ArgumentNullException.ThrowIfNull(sorted);
            if (sorted.Count < 1) throw new ArgumentException("A median needs at least one value.", nameof(sorted));
            int middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }

        private static string Needs(int needed, int have)
        {
            return "needs " + needed.ToString(CultureInfo.InvariantCulture) + " samples, has " + have.ToString(CultureInfo.InvariantCulture);
        }
    }
}
