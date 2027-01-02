namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Solves ambiguity.consistent from the sentences of the specification: turns each into a condition and tries all sizes.
    /// </summary>
    internal static class PoolReader
    {
        internal static string Solve(string prompt)
        {
            int[]? sizes = Solutions(prompt, 1).FirstOrDefault();
            List<string> pools = Pools(prompt);
            return sizes == null ? "The specification contradicts itself." : "| Pool | Workers |\n|---|---|\n" + String.Concat(pools.Select((p, i) => "| " + p + " | " + sizes[i].ToString(CultureInfo.InvariantCulture) + " |\n"));
        }

        internal static List<string> Pools(string prompt)
        {
            return Regex.Split(Regex.Match(prompt, @"The pools are (.+?)\. Choose").Groups[1].Value, @", and | and |, ").ToList();
        }

        // Up to a number of solutions.
        internal static List<int[]> Solutions(string prompt, int limit)
        {
            List<string> pools = Pools(prompt);
            List<Func<int[], int, bool>> rules = new List<Func<int[], int, bool>>();
            int low = 0;
            int high = 0;
            foreach (Match line in Regex.Matches(prompt, @"^\d+\. (.+)$", RegexOptions.Multiline))
            {
                string s = line.Groups[1].Value;
                int n = Regex.IsMatch(s, @"\d") ? Int32.Parse(Regex.Match(s, @"\d+").Value, CultureInfo.InvariantCulture) : 0;
                List<int> named = Regex.Matches(s, @"\b[a-z]+\b").Select(w => pools.IndexOf(w.Value)).Where(i => i >= 0).ToList();
                if (s.StartsWith("All pools together", StringComparison.Ordinal)) named = Enumerable.Range(0, pools.Count).ToList();
                if (s.StartsWith("Every pool has at least", StringComparison.Ordinal)) low = n;
                else if (s.StartsWith("Every pool has at most", StringComparison.Ordinal)) high = n;
                else if (s.StartsWith("No two pools", StringComparison.Ordinal)) rules.Add((v, k) => v.Take(k).Distinct().Count() == k);
                else if (s.Contains("as many workers as", StringComparison.Ordinal))
                {
                    int factor = s.Contains("twice", StringComparison.Ordinal) ? 2 : s.Contains("three times", StringComparison.Ordinal) ? 3 : n;
                    rules.Add((v, k) => named.Max() >= k || v[named[0]] == factor * v[named[1]]);
                }
                else if (s.Contains("more than the", StringComparison.Ordinal)) rules.Add((v, k) => named.Max() >= k || v[named[0]] >= v[named[1]] + n);
                else if (s.Contains("multiple of", StringComparison.Ordinal)) rules.Add((v, k) => named[0] >= k || v[named[0]] % n == 0);
                else if (s.Contains("together have exactly", StringComparison.Ordinal)) rules.Add((v, k) => named.Max() >= k || named.Sum(i => v[i]) == n);
                else if (s.Contains("together have at most", StringComparison.Ordinal)) rules.Add((v, k) => named.Max() >= k || named.Sum(i => v[i]) <= n);
                else if (s.Contains("number of workers", StringComparison.Ordinal) || named.Count > 0) throw new InvalidOperationException("The solver does not know the rule: " + s);
            }
            List<int[]> ret = new List<int[]>();
            Try(new int[pools.Count], 0, low, high, rules, ret, limit);
            return ret;
        }

        private static void Try(int[] sizes, int at, int low, int high, List<Func<int[], int, bool>> rules, List<int[]> found, int limit)
        {
            if (at == sizes.Length) found.Add((int[])sizes.Clone());
            for (int n = low; at < sizes.Length && n <= high && found.Count < limit; n++)
            {
                sizes[at] = n;
                if (rules.All(r => r(sizes, at + 1))) Try(sizes, at + 1, low, high, rules, found, limit);
            }
        }
    }
}
