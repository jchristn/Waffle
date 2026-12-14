namespace Waffle.Judging
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Cohen's kappa for two raters giving pass or fail verdicts: (po - pe) / (1 - pe), where po is the observed
    /// agreement and pe the agreement expected from each rater's pass rate. Thread safe (stateless).
    /// </summary>
    public static class CohenKappa
    {
        /// <summary>
        /// Compute kappa.
        /// </summary>
        /// <param name="a">First rater's verdicts.</param>
        /// <param name="b">Second rater's verdicts, same length.</param>
        /// <returns>Kappa, or null when there are no pairs or pe is 1 (kappa undefined).</returns>
        /// <exception cref="ArgumentException">Lengths differ.</exception>
        public static double? Compute(IReadOnlyList<bool> a, IReadOnlyList<bool> b)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(b);
            if (a.Count != b.Count) throw new ArgumentException("Verdict lists differ in length (" + a.Count + " and " + b.Count + ").", nameof(b));
            int n = a.Count;
            if (n == 0) return null;
            int agree = 0;
            int aPass = 0;
            int bPass = 0;
            for (int i = 0; i < n; i++)
            {
                if (a[i] == b[i]) agree++;
                if (a[i]) aPass++;
                if (b[i]) bPass++;
            }
            double po = agree / (double)n;
            double pa = aPass / (double)n;
            double pb = bPass / (double)n;
            double pe = pa * pb + (1 - pa) * (1 - pb);
            if (Math.Abs(1 - pe) < 1e-12) return null;
            return (po - pe) / (1 - pe);
        }
    }
}
