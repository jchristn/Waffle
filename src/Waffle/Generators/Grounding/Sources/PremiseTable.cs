namespace Waffle.Generators.Grounding.Sources
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A table of what branches sold by month, and the branch that sold the most of those that count.
    /// </summary>
    internal sealed class PremiseTable
    {
        private static readonly string[] _Branches = new string[] { "Lisbon", "Tallinn", "Ghent", "Porto", "Lyon", "Turku", "Graz", "Bergen", "Malmo", "Leeds", "Nantes", "Gdansk" };
        private static readonly string[] _Products = new string[] { "bicycles", "tents", "kayaks", "sleeping bags", "helmets", "backpacks" };

        // Branches, months, and whether only branches of some size count.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 2, 0 }, new int[] { 4, 3, 0 }, new int[] { 6, 3, 0 }, new int[] { 8, 4, 1 }, new int[] { 10, 5, 1 } };

        internal string Text { get; }

        /// <summary>
        /// The group and period that the question is about, as in "of all branches from March to May".
        /// </summary>
        internal string Scope { get; }

        internal string Product { get; }

        internal string Best { get; }

        /// <summary>
        /// A branch that looks like the best one.
        /// </summary>
        internal string Second { get; }

        internal IReadOnlyList<string> Branches { get; }

        private PremiseTable(string text, string scope, string product, string best, string second, IReadOnlyList<string> branches)
        {
            Text = text;
            Scope = scope;
            Product = product;
            Best = best;
            Second = second;
            Branches = branches;
        }

        internal static PremiseTable Create(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            int[] size = _Sizes[Math.Clamp(level, 1, _Sizes.Length) - 1];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                List<string> branches = random.Sample(_Branches, size[0]);
                List<int> staff = branches.Select(b => random.Range(3, 19)).ToList();
                int least = size[2] > 0 ? random.Range(6, 10) : 0;
                List<int[]> sold = branches.Select(b => Enumerable.Range(0, size[1]).Select(m => random.Range(11, 79)).ToArray()).ToList();
                List<int> order = Enumerable.Range(0, size[0]).OrderByDescending(b => sold[b].Sum()).ToList();
                List<int> counted = order.Where(b => staff[b] >= least).ToList();
                if (counted.Count < 2) continue;
                // The best one is not the one with the highest month, and where size matters, not the one that sold the most of all.
                int best = counted[0];
                int peak = Enumerable.Range(0, size[0]).OrderByDescending(b => sold[b].Max()).First();
                if (sold[best].Sum() - sold[counted[1]].Sum() < 2 || (level > 1 && peak == best) || (size[2] > 0 && order[0] == best)) continue;
                int second = size[2] > 0 ? order[0] : counted[1];
                int first = random.Next(13 - size[1]);
                List<string> months = MixedCase.Months.Skip(first).Take(size[1]).ToList();
                string product = random.Pick(_Products);
                string text = GroundKit.Capital(product) + " sold\n\n| Branch | Staff | " + String.Join(" | ", months) + " |\n|---|---|" + String.Concat(months.Select(m => "---|"))
                    + String.Concat(branches.Select((b, i) => "\n| " + b + " | " + staff[i] + " | " + String.Join(" | ", sold[i]) + " |"));
                string scope = (size[2] > 0 ? "of all branches with at least " + least + " staff" : "of all branches") + " in " + CaseKit.Series(months) + " together";
                return new PremiseTable(text, scope, product, branches[best], branches[second], branches);
            }
            throw new InvalidOperationException("No table found.");
        }
    }
}
