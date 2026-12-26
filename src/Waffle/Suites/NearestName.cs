namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Finds the known name that a misspelled one probably stands for. Thread safe (stateless).
    /// </summary>
    internal static class NearestName
    {
        private const int _LongestName = 100;

        /// <summary>
        /// The known name with the fewest changed letters, or null when none is close. Letter case does not count.
        /// </summary>
        /// <param name="name">Name as written. Not null.</param>
        /// <param name="known">Known names. Not null. On a tie the first one wins.</param>
        /// <returns>Known name or null.</returns>
        internal static string? Find(string name, IEnumerable<string> known)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(known);
            if (name.Length > _LongestName) return null;
            string written = name.ToLowerInvariant();
            string? ret = null;
            int best = Int32.MaxValue;
            foreach (string candidate in known)
            {
                int distance = Distance(written, candidate.ToLowerInvariant());
                if (distance >= best || distance > Math.Max(1, Math.Min(written.Length, candidate.Length) / 3)) continue;
                best = distance;
                ret = candidate;
            }
            return ret;
        }

        // Letters added, left out, replaced, or swapped with their neighbor.
        private static int Distance(string a, string b)
        {
            int[,] d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int least = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) least = Math.Min(least, d[i - 2, j - 2] + 1);
                    d[i, j] = least;
                }
            }
            return d[a.Length, b.Length];
        }
    }
}
