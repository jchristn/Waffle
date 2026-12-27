namespace Waffle.Ranking
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// The step-down correction of Holm for many tests at once. The chance that any true hypothesis is rejected stays at or below the
    /// level, whatever the dependence between the tests. Thread safe (stateless).
    /// </summary>
    public static class HolmCorrection
    {
        /// <summary>
        /// Adjust p-values. An adjusted value at or below the level means that the hypothesis is rejected at that level.
        /// </summary>
        /// <param name="values">P-values, each 0 to 1. Not null.</param>
        /// <returns>Adjusted values, in the order given, each 0 to 1 and never below the value it was made from.</returns>
        /// <exception cref="ArgumentOutOfRangeException">A value is not a number from 0 to 1.</exception>
        public static List<double> Adjust(IReadOnlyList<double> values)
        {
            ArgumentNullException.ThrowIfNull(values);
            foreach (double value in values) Guard.Range(value, 0, 1, nameof(values));
            List<int> order = Enumerable.Range(0, values.Count).OrderBy(i => values[i]).ThenBy(i => i).ToList();
            double[] ret = new double[values.Count];
            double largest = 0;
            for (int i = 0; i < order.Count; i++)
            {
                largest = Math.Max(largest, Math.Min(1, values[order[i]] * (order.Count - i)));
                ret[order[i]] = largest;
            }
            return ret.ToList();
        }
    }
}
