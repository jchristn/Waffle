namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Counts the ways to meet the rules on worker pools by trying all sizes. Thread safe (stateless).
    /// </summary>
    internal static class PoolSolver
    {
        // Solutions up to a limit, where the count stops. Every pool has a size from low to high.
        internal static int Count(List<string> pools, List<PoolRule> rules, int low, int high, int limit)
        {
            Guard.NoNulls(pools, nameof(pools));
            Guard.NoNulls(rules, nameof(rules));
            return Next(pools, rules, Math.Max(0, low), high, Math.Max(1, limit), 0, new Dictionary<string, int>(StringComparer.Ordinal));
        }

        private static int Next(List<string> pools, List<PoolRule> rules, int low, int high, int limit, int at, Dictionary<string, int> sizes)
        {
            if (at == pools.Count) return 1;
            int found = 0;
            for (int size = low; size <= high && found < limit; size++)
            {
                sizes[pools[at]] = size;
                if (rules.TrueForAll(r => !r.Pools.Contains(pools[at]) || (r.Holds(sizes) && r.CanHold(sizes, low, high)))) found += Next(pools, rules, low, high, limit - found, at + 1, sizes);
            }
            sizes.Remove(pools[at]);
            return found;
        }
    }
}
