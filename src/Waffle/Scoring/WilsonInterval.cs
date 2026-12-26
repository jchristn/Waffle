namespace Waffle.Scoring
{
    using System;

    /// <summary>
    /// Wilson score interval for a binomial proportion. Thread safe (stateless).
    /// </summary>
    public static class WilsonInterval
    {
        /// <summary>
        /// Compute the interval.
        /// </summary>
        /// <param name="successes">Successes, 0 to trials.</param>
        /// <param name="trials">Trials; 0 gives a null interval.</param>
        /// <param name="z">Normal quantile. Default 1.959964 (95%), 0 to 100.</param>
        /// <returns>Interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Successes outside 0..trials.</exception>
        public static ScoreInterval Compute(int successes, int trials, double z = 1.959964)
        {
            if (trials < 0 || successes < 0 || successes > trials) throw new ArgumentOutOfRangeException(nameof(successes), "Successes " + successes + " must be within 0.." + trials + ".");
            Guard.Range(z, 0, 100, nameof(z));
            if (trials == 0) return new ScoreInterval();
            return FromProportion(successes / (double)trials, trials, z);
        }

        /// <summary>
        /// Wilson interval for a proportion (which may be a mean of partial scores) observed over n items.
        /// </summary>
        /// <param name="proportion">Observed proportion, clamped to 0..1.</param>
        /// <param name="trials">Number of items; 0 gives a null interval.</param>
        /// <param name="z">Normal quantile. Default 1.959964 (95%), 0 to 100.</param>
        /// <returns>Interval.</returns>
        public static ScoreInterval FromProportion(double proportion, int trials, double z = 1.959964)
        {
            Guard.Range(z, 0, 100, nameof(z));
            if (trials <= 0) return new ScoreInterval();
            double n = trials;
            double p = Guard.Fraction(proportion);
            double z2 = z * z;
            double denom = 1 + z2 / n;
            double center = (p + z2 / (2 * n)) / denom;
            double half = z * Math.Sqrt(p * (1 - p) / n + z2 / (4 * n * n)) / denom;
            return new ScoreInterval { Low = Math.Max(0, center - half), High = Math.Min(1, center + half) };
        }
    }
}
