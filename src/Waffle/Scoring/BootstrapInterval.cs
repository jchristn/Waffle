namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// Seeded, stratified percentile bootstrap: each resample draws, within every stratum, as many items as the
    /// stratum holds, with replacement; the interval is the 2.5th and 97.5th percentiles of the statistic over the
    /// resamples. Thread safe (stateless).
    /// </summary>
    public static class BootstrapInterval
    {
        /// <summary>
        /// Compute a percentile bootstrap interval.
        /// </summary>
        /// <typeparam name="T">Item type.</typeparam>
        /// <param name="items">Items (for example scored cases).</param>
        /// <param name="stratum">Stratum key of an item.</param>
        /// <param name="statistic">Statistic over a resample; null results are ignored.</param>
        /// <param name="resamples">Resamples, at least 100.</param>
        /// <param name="random">Seeded random stream.</param>
        /// <returns>Interval; null bounds when there are no items.</returns>
        public static ScoreInterval Compute<T>(IReadOnlyList<T> items, Func<T, string> stratum, Func<List<T>, double?> statistic, int resamples, SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(stratum);
            ArgumentNullException.ThrowIfNull(statistic);
            ArgumentNullException.ThrowIfNull(random);
            if (items.Count < 2) return new ScoreInterval();
            int b = Math.Max(100, resamples);
            List<List<T>> grouped = items.GroupBy(stratum, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.ToList()).ToList();
            // A stratum of one item never varies under resampling; pool all such strata so they contribute variance.
            List<List<T>> strata = grouped.Where(g => g.Count >= 2).ToList();
            List<T> singles = grouped.Where(g => g.Count < 2).SelectMany(g => g).ToList();
            if (singles.Count == 1 && strata.Count > 0) strata[0].Add(singles[0]);
            else if (singles.Count > 0) strata.Add(singles);
            List<double> stats = new List<double>(b);
            for (int r = 0; r < b; r++)
            {
                List<T> sample = new List<T>(items.Count);
                foreach (List<T> s in strata)
                    for (int i = 0; i < s.Count; i++) sample.Add(s[random.Next(s.Count)]);
                double? v = statistic(sample);
                if (v != null && !Double.IsNaN(v.Value)) stats.Add(v.Value);
            }
            if (stats.Count == 0) return new ScoreInterval();
            stats.Sort();
            return new ScoreInterval { Low = Percentile(stats, 0.025), High = Percentile(stats, 0.975) };
        }

        /// <summary>
        /// Linear-interpolated percentile of sorted values.
        /// </summary>
        /// <param name="sorted">Sorted values, at least one.</param>
        /// <param name="q">Quantile 0..1. Clamped.</param>
        /// <returns>Value.</returns>
        public static double Percentile(List<double> sorted, double q)
        {
            ArgumentNullException.ThrowIfNull(sorted);
            q = Guard.Fraction(q);
            if (sorted.Count == 0) throw new ArgumentException("No values.", nameof(sorted));
            double pos = q * (sorted.Count - 1);
            int lo = (int)Math.Floor(pos);
            int hi = (int)Math.Ceiling(pos);
            return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
        }
    }
}
