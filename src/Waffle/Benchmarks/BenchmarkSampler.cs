namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Benchmarks.Tasks;
    using Waffle.Hashing;

    /// <summary>
    /// Draws a fixed sample in which each category has its share. Thread safe (stateless).
    /// </summary>
    internal static class BenchmarkSampler
    {
        internal static List<BenchmarkItem> Draw(IReadOnlyList<BenchmarkItem> items, int count, int seed)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            if (count >= items.Count) return items.ToList();
            List<IGrouping<string, BenchmarkItem>> groups = items.GroupBy(i => i.Category, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
            // Whole shares first, then one more for the largest remainders.
            Dictionary<string, int> shares = groups.ToDictionary(g => g.Key, g => (int)((long)g.Count() * count / items.Count), StringComparer.Ordinal);
            foreach (IGrouping<string, BenchmarkItem> g in groups.OrderByDescending(g => (long)g.Count() * count % items.Count).ThenBy(g => g.Key, StringComparer.Ordinal).Take(count - shares.Values.Sum())) shares[g.Key]++;
            HashSet<string> chosen = new HashSet<string>(StringComparer.Ordinal);
            foreach (IGrouping<string, BenchmarkItem> g in groups)
                foreach (BenchmarkItem item in SeededRandom.From(seed, "benchmark", g.Key, g.Count().ToString(CultureInfo.InvariantCulture)).Sample(g.ToList(), shares[g.Key])) chosen.Add(item.Id);
            return items.Where(i => chosen.Contains(i.Id)).ToList();
        }
    }
}
