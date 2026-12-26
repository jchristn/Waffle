namespace Waffle.Server.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finds the name that somebody probably meant. Thread safe (stateless).
    /// </summary>
    public static class NearestName
    {
        private const int _MaxLength = 128;

        /// <summary>
        /// Find the nearest name.
        /// </summary>
        /// <param name="name">Name that does not exist.</param>
        /// <param name="known">Names that exist.</param>
        /// <param name="prefix">Length of the start that all names share, which does not count as likeness. Minimum 0. Default 0.</param>
        /// <returns>Name, or null when none is near.</returns>
        public static string? Find(string name, IReadOnlyCollection<string> known, int prefix = 0)
        {
            Require.NotNull(name, nameof(name));
            Require.NotNull(known, nameof(known));
            Require.Range(prefix, 0, _MaxLength, nameof(prefix));
            // A long name would take time and is no typing mistake.
            if (known.Count < 1 || name.Length > _MaxLength) return null;
            string best = known.OrderBy(n => Distance(n, name)).First();
            int length = best.Length - prefix;
            return Distance(best, name) <= Math.Max(length > 4 ? 2 : 1, length / 3) ? best : null;
        }

        private static int Distance(string a, string b)
        {
            int[,] steps = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) steps[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) steps[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    steps[i, j] = Math.Min(Math.Min(steps[i - 1, j] + 1, steps[i, j - 1] + 1), steps[i - 1, j - 1] + cost);
                    // Two letters in the wrong order are one mistake.
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) steps[i, j] = Math.Min(steps[i, j], steps[i - 2, j - 2] + 1);
                }
            }
            return steps[a.Length, b.Length];
        }
    }
}
