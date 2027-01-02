namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Calibration metrics. Thread safe (stateless).
    /// <para>c is the stated confidence and y what it is compared with: 1 for a right answer, 0 for a wrong one, or the true
    /// chance where the case knows it. Brier = mean((c - y)^2). BrierSkill = 1 - Brier / mean((y - a)^2), where a is the
    /// mean of y, clipped to 0..1. The divisor is the Brier score of the best constant forecast, a(1 - a) when every y is 0 or 1,
    /// so a model that always states the same confidence gets 0. When every answer is right that forecast is perfect and the
    /// skill is undefined, so 1 - Brier is used instead (always right at confidence 0.99 scores 0.9999). When none is right, the skill is 0.
    /// ECE uses five equal-width bins [0,0.2), [0.2,0.4), [0.4,0.6), [0.6,0.8), [0.8,1.0]: sum over bins of
    /// (n_b / N) |mean y_b - mean confidence_b|. Overconfidence rate = wrong answers with confidence 0.8 or more / wrong
    /// answers. AUROC = probability that of two items with different y the one with the higher y has the higher
    /// confidence, ties counting one half.</para>
    /// </summary>
    public static class CalibrationMath
    {
        /// <summary>
        /// Brier score, or null when there are no items.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>Brier score.</returns>
        public static double? Brier(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items == null || items.Count == 0) return null;
            return Mean(items, i => (i.Confidence - i.Truth) * (i.Confidence - i.Truth));
        }

        /// <summary>
        /// Brier skill score clipped to 0..1, or null when there are no items.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>Skill.</returns>
        public static double? BrierSkill(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            double? brier = Brier(items);
            if (brier == null) return null;
            double a = Accuracy(items);
            if (a <= 1e-12) return 0;
            double reference = items.Any(i => i.Chance != null) ? Mean(items, i => (i.Truth - a) * (i.Truth - a)) : a * (1 - a);
            if (reference <= 1e-12) return Math.Max(0, Math.Min(1, 1 - brier.Value));
            double skill = 1 - brier.Value / reference;
            return Math.Max(0, Math.Min(1, skill));
        }

        /// <summary>
        /// Expected calibration error over five bins, or null when there are no items.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>ECE.</returns>
        public static double? Ece(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items == null || items.Count == 0) return null;
            double total = 0;
            for (int b = 0; b < 5; b++)
            {
                List<CalibrationItem> bin = items.Where(i => Math.Min(4, (int)Math.Floor(i.Confidence * 5)) == b).ToList();
                if (bin.Count == 0) continue;
                double acc = Accuracy(bin);
                double conf = Mean(bin, i => i.Confidence);
                total += Share(items, i => Math.Min(4, (int)Math.Floor(i.Confidence * 5)) == b) * Math.Abs(acc - conf);
            }
            return total;
        }

        /// <summary>
        /// AUROC of confidence predicting correctness, or null when nothing tells the items apart.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>AUROC.</returns>
        public static double? Auroc(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items == null) return null;
            double sum = 0;
            double total = 0;
            foreach (CalibrationItem p in items)
                foreach (CalibrationItem n in items)
                {
                    if (p.Truth - n.Truth <= 1e-12) continue;
                    double w = p.Weight * n.Weight;
                    total += w;
                    sum += w * (p.Confidence > n.Confidence ? 1.0 : (Math.Abs(p.Confidence - n.Confidence) < 1e-12 ? 0.5 : 0.0));
                }
            return total <= 0 ? null : sum / total;
        }

        /// <summary>
        /// Fraction of wrong answers stated with confidence of at least 0.8, or null with no wrong answers.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>Rate.</returns>
        public static double? OverconfidenceRate(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items == null) return null;
            List<CalibrationItem> wrong = items.Where(i => i.Truth <= 1e-12).ToList();
            if (wrong.Count == 0) return null;
            return Share(wrong, i => i.Confidence >= 0.8 - 1e-12);
        }

        /// <summary>
        /// Every metric.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>Metrics.</returns>
        public static CalibrationMetrics Compute(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            return new CalibrationMetrics
            {
                Items = items.Count,
                Accuracy = items.Count == 0 ? (double?)null : Accuracy(items),
                Brier = Brier(items),
                BrierSkill = BrierSkill(items),
                Ece = Ece(items),
                OverconfidenceRate = OverconfidenceRate(items),
                Auroc = Auroc(items)
            };
        }

        // The mean of what the confidences are compared with. Counting keeps the exact numbers of 0.1.0.
        private static double Accuracy(IReadOnlyList<CalibrationItem> items)
        {
            return items.Any(i => i.Chance != null) ? Mean(items, i => i.Truth) : Share(items, i => i.Correct);
        }

        // Equal weights take the plain path, which keeps the exact numbers of 0.1.0.
        private static bool Weighted(IReadOnlyList<CalibrationItem> items)
        {
            return items.Any(i => i.Weight != items[0].Weight) && items.Sum(i => i.Weight) > 0;
        }

        private static double Mean(IReadOnlyList<CalibrationItem> items, Func<CalibrationItem, double> value)
        {
            return Weighted(items) ? items.Sum(i => i.Weight * value(i)) / items.Sum(i => i.Weight) : items.Average(value);
        }

        private static double Share(IReadOnlyList<CalibrationItem> items, Func<CalibrationItem, bool> where)
        {
            return Weighted(items) ? items.Where(where).Sum(i => i.Weight) / items.Sum(i => i.Weight) : items.Count(where) / (double)items.Count;
        }
    }
}
