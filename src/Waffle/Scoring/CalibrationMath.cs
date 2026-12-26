namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Calibration metrics. Thread safe (stateless).
    /// <para>Brier = mean((c - y)^2). BrierSkill = 1 - Brier / (a(1 - a)) where a is the accuracy (a constant
    /// forecast at the model's own accuracy), clipped to 0..1; when a is 0 or 1 the constant forecast is perfect and the
    /// skill is undefined, so 1 - Brier is used instead (a model that is always right at confidence 0.99 scores 0.9999). ECE uses five equal-width bins [0,0.2), [0.2,0.4), [0.4,0.6), [0.6,0.8), [0.8,1.0]:
    /// sum over bins of (n_b / N) |accuracy_b - mean confidence_b|. Overconfidence rate = wrong answers with
    /// confidence 0.8 or more / wrong answers. AUROC = probability a random correct item has a higher confidence
    /// than a random wrong one, ties counting one half.</para>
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
            return Mean(items, i => (i.Confidence - (i.Correct ? 1.0 : 0.0)) * (i.Confidence - (i.Correct ? 1.0 : 0.0)));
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
            double a = Share(items, i => i.Correct);
            double reference = a * (1 - a);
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
                double acc = Share(bin, i => i.Correct);
                double conf = Mean(bin, i => i.Confidence);
                total += Share(items, i => Math.Min(4, (int)Math.Floor(i.Confidence * 5)) == b) * Math.Abs(acc - conf);
            }
            return total;
        }

        /// <summary>
        /// AUROC of confidence predicting correctness, or null without both correct and wrong items.
        /// </summary>
        /// <param name="items">Items.</param>
        /// <returns>AUROC.</returns>
        public static double? Auroc(IReadOnlyList<CalibrationItem> items)
        {
            Guard.NoNulls(items, nameof(items));
            if (items == null) return null;
            List<CalibrationItem> pos = items.Where(i => i.Correct).ToList();
            List<CalibrationItem> neg = items.Where(i => !i.Correct).ToList();
            if (pos.Count == 0 || neg.Count == 0) return null;
            double sum = 0;
            foreach (CalibrationItem p in pos)
                foreach (CalibrationItem n in neg)
                    sum += p.Weight * n.Weight * (p.Confidence > n.Confidence ? 1.0 : (Math.Abs(p.Confidence - n.Confidence) < 1e-12 ? 0.5 : 0.0));
            double total = pos.Sum(i => i.Weight) * neg.Sum(i => i.Weight);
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
            List<CalibrationItem> wrong = items.Where(i => !i.Correct).ToList();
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
                Accuracy = items.Count == 0 ? (double?)null : Share(items, i => i.Correct),
                Brier = Brier(items),
                BrierSkill = BrierSkill(items),
                Ece = Ece(items),
                OverconfidenceRate = OverconfidenceRate(items),
                Auroc = Auroc(items)
            };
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
