namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// Adds up the parts of what a run used, so that everything that shows a total means the same.
    /// </summary>
    internal static class RunTotals
    {
        /// <summary>
        /// Add counts. A sum that is too large stays at the largest number, because counts of an import can be anything.
        /// </summary>
        /// <param name="parts">Counts. Not null. Negative ones count as 0.</param>
        /// <returns>Sum.</returns>
        internal static long Sum(params long[] parts)
        {
            long ret = 0;
            foreach (long part in Require.NotNull(parts, nameof(parts))) ret = Math.Max(part, 0) > Int64.MaxValue - ret ? Int64.MaxValue : ret + Math.Max(part, 0);
            return ret;
        }

        /// <summary>
        /// Add the cost of a part.
        /// </summary>
        /// <param name="total">Total so far, null while no part had a cost. Any value is valid.</param>
        /// <param name="cost">Cost of the part, or null when it is not known. Any value is valid.</param>
        /// <param name="used">Whether the part used anything.</param>
        /// <returns>False when the part used something and its cost is not known, so that no total is.</returns>
        internal static bool Add(ref decimal? total, decimal? cost, bool used)
        {
            if (cost == null) return !used;
            total = (total ?? 0) + cost.Value;
            return true;
        }
    }
}
