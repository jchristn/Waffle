namespace Waffle.Generators.Reasoning.Sufficiency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;

    /// <summary>
    /// Linear facts about whole numbers that are at least 0. Tells whether they settle another linear value, and finds a
    /// second set of numbers that fits when they do not.
    /// </summary>
    internal static class FactSystem
    {
        // Whether the facts settle the value: it is a combination of them.
        internal static bool Settles(IReadOnlyList<int[]> facts, int[] value)
        {
            return Rank(facts) == Rank(facts.Append(value).ToList());
        }

        // Numbers other than the true ones that fit the facts and give the value something else; null when none is found.
        internal static int[]? Other(IReadOnlyList<int[]> facts, int[] value, int[] truth)
        {
            foreach (int[] d in Directions(facts, truth.Length))
            {
                if (Dot(d, value) == 0) continue;
                foreach (int sign in new int[] { 1, -1 })
                {
                    int[] other = truth.Select((t, i) => t + sign * d[i]).ToArray();
                    if (other.All(x => x >= 0)) return other;
                }
            }
            return null;
        }

        internal static int Dot(int[] a, int[] b)
        {
            int ret = 0;
            for (int i = 0; i < a.Length; i++) ret += a[i] * b[i];
            return ret;
        }

        // Whole-number directions that change no fact, one for each free unknown.
        private static List<int[]> Directions(IReadOnlyList<int[]> facts, int unknowns)
        {
            List<BigInteger[]> rows = Reduce(facts, unknowns);
            List<int> leads = rows.Select(r => Array.FindIndex(r, x => !x.IsZero)).ToList();
            List<int[]> ret = new List<int[]>();
            for (int free = 0; free < unknowns; free++)
            {
                if (leads.Contains(free)) continue;
                BigInteger scale = rows.Select((r, i) => BigInteger.Abs(r[leads[i]])).Aggregate(BigInteger.One, (a, b) => a / BigInteger.GreatestCommonDivisor(a, b) * b);
                BigInteger[] d = new BigInteger[unknowns];
                d[free] = scale;
                for (int i = 0; i < rows.Count; i++) d[leads[i]] = -rows[i][free] * scale / rows[i][leads[i]];
                BigInteger g = d.Aggregate(BigInteger.Zero, BigInteger.GreatestCommonDivisor);
                if (d.All(x => BigInteger.Abs(x / g) < 1000)) ret.Add(d.Select(x => (int)(x / g)).ToArray());
            }
            return ret;
        }

        private static int Rank(IReadOnlyList<int[]> facts)
        {
            return Reduce(facts, facts[0].Length).Count;
        }

        // Elimination without fractions; every lead is the only number in its column.
        private static List<BigInteger[]> Reduce(IReadOnlyList<int[]> facts, int unknowns)
        {
            List<BigInteger[]> rows = facts.Select(f => f.Select(x => (BigInteger)x).ToArray()).ToList();
            int done = 0;
            for (int column = 0; column < unknowns && done < rows.Count; column++)
            {
                int lead = rows.FindIndex(done, r => !r[column].IsZero);
                if (lead < 0) continue;
                BigInteger[] row = rows[lead];
                rows[lead] = rows[done];
                rows[done] = row;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (i == done || rows[i][column].IsZero) continue;
                    BigInteger factor = rows[i][column];
                    rows[i] = rows[i].Select((x, k) => x * row[column] - row[k] * factor).ToArray();
                }
                done++;
            }
            return rows.Take(done).ToList();
        }
    }
}
