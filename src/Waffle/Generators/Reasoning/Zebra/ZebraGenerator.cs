namespace Waffle.Generators.Reasoning.Zebra
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// reasoning.puzzle.zebra: a row of houses whose residents differ in several ways, and clues that leave exactly one
    /// arrangement. Clues are added until a complete search finds one solution, and every clue that is not needed is
    /// removed. The whole arrangement is the answer. Levels 1 to 5: 3 houses with 3 properties, 4 with 4, 5 with 4, 5 with
    /// 5 and 6 with 6.
    /// </summary>
    public class ZebraGenerator : ICaseGenerator
    {
        private static readonly int[][] _Sizes = new int[][] { new int[] { 3, 3 }, new int[] { 4, 4 }, new int[] { 5, 4 }, new int[] { 5, 5 }, new int[] { 6, 6 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningZebra"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Sizes.Length);
            int houses = _Sizes[level - 1][0];
            int categories = _Sizes[level - 1][1];
            List<List<string>> words = ZebraCategory.All.Take(categories).Select(c => context.Random.Sample(c.Words, houses)).ToList();
            // House of each value. The words are in random order already, but the prompt lists them, so they are placed at random.
            int[] house = Enumerable.Range(0, categories).SelectMany(c => context.Random.Shuffle(Enumerable.Range(0, houses))).ToArray();
            List<ZebraClue> clues = Clues(context.Random, house, houses, categories);

            StringBuilder sb = new StringBuilder();
            sb.Append(houses).Append(" houses stand in a row, numbered 1 to ").Append(houses).Append(" from left to right. One person lives in each house. Each person has ");
            sb.Append(CaseKit.Series(ZebraCategory.All.Take(categories).Select(c => c.Has).ToList())).Append(":\n\n");
            for (int c = 0; c < categories; c++) sb.Append("- ").Append(ZebraCategory.All[c].Name).Append(": ").Append(String.Join(", ", words[c])).Append('\n');
            sb.Append("\nClues:\n");
            for (int i = 0; i < clues.Count; i++) sb.Append(i + 1).Append(". ").Append(Describe(clues[i], words, houses)).Append('\n');
            sb.Append("\nExactly one arrangement fits all clues. Work it out. End your reply with one line for each house, in this form:\n");
            sb.Append("HOUSE 1: ").Append(String.Join(", ", ZebraCategory.All.Take(categories).Select(c => "<" + c.Name + ">")));

            List<List<string>> rows = Enumerable.Range(0, houses).Select(h => Enumerable.Range(0, categories).Select(c => words[c][Array.IndexOf(house, h, c * houses, houses) - c * houses]).ToList()).ToList();
            CaseInstance ret = CaseKit.Single(context, null, null, sb.ToString(), "The clues leave one arrangement.\n" + Rows(rows));
            ret.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            ret.Parameters["houses"] = CaseKit.I(houses);
            ret.Parameters["properties"] = CaseKit.I(categories);
            ret.Parameters["clues"] = CaseKit.I(clues.Count);
            CaseKit.Grader(ret, "checker", CaseKit.Checker("arrangement", HouseRowsChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "rows", String.Join("\n", rows.Select(r => String.Join(",", r))) }
            }));
            // One pair of neighbors swapped in one property.
            string kept = rows[0][categories - 1];
            rows[0][categories - 1] = rows[1][categories - 1];
            rows[1][categories - 1] = kept;
            CaseKit.Flaw(CaseKit.Turn(ret), LevelKit.Guesser, "This looks right.\n" + Rows(rows));
            return new List<CaseInstance> { ret };
        }

        private static string Rows(List<List<string>> rows)
        {
            return String.Join("\n", rows.Select((r, h) => "HOUSE " + (h + 1) + ": " + String.Join(", ", r)));
        }

        private static List<ZebraClue> Clues(SeededRandom random, int[] house, int houses, int categories)
        {
            List<ZebraClue> pool = new List<ZebraClue>();
            for (int a = 0; a < house.Length; a++)
            {
                if (random.Next(4) == 0) pool.Add(new ZebraClue(ZebraClueEnum.At, a, a, house[a]));
                int other = random.Next(houses);
                if (other != house[a] && random.Next(2) == 0) pool.Add(new ZebraClue(ZebraClueEnum.NotAt, a, a, other));
                for (int b = 0; b < house.Length; b++)
                {
                    if (a == b) continue;
                    bool sameKind = a / houses == b / houses;
                    int gap = house[b] - house[a];
                    if (gap == 0 && a < b) pool.Add(new ZebraClue(ZebraClueEnum.Same, a, b, 0));
                    if (gap != 0 && a < b && !sameKind && random.Next(6) == 0) pool.Add(new ZebraClue(ZebraClueEnum.Different, a, b, 0));
                    if (gap == 1 && random.Next(2) == 0) pool.Add(new ZebraClue(ZebraClueEnum.DirectlyLeft, a, b, 0));
                    if (gap > 0 && random.Next(3) == 0) pool.Add(new ZebraClue(ZebraClueEnum.LeftOf, a, b, 0));
                    if (Math.Abs(gap) == 1 && random.Next(3) == 0) pool.Add(new ZebraClue(ZebraClueEnum.NextTo, a, b, 0));
                    if (Math.Abs(gap) > 1 && a < b && random.Next(2) == 0) pool.Add(new ZebraClue(ZebraClueEnum.Between, a, b, Math.Abs(gap) - 1));
                }
            }
            // With every "at" clue the pool is complete, so the search below always ends in one solution.
            pool = random.Shuffle(pool);
            pool.AddRange(Enumerable.Range(0, house.Length).Select(a => new ZebraClue(ZebraClueEnum.At, a, a, house[a])));
            int count = Math.Min(pool.Count, houses * categories / 2);
            while (count < pool.Count && ZebraSolver.Count(houses, categories, pool.GetRange(0, count), 2) != 1) count = Math.Min(pool.Count, count + 2);
            List<ZebraClue> chosen = pool.GetRange(0, count);
            // Statements that tell a house outright go first, so that the puzzle needs reasoning.
            foreach (ZebraClue c in chosen.OrderBy(c => c.Kind == ZebraClueEnum.At ? 0 : 1).ToList())
            {
                List<ZebraClue> rest = chosen.Where(x => !ReferenceEquals(x, c)).ToList();
                if (ZebraSolver.Count(houses, categories, rest, 2) == 1) chosen = rest;
            }
            if (ZebraSolver.Count(houses, categories, chosen, 2) != 1) throw new InvalidOperationException("reasoning.puzzle.zebra: the clues do not give one solution.");
            return random.Shuffle(chosen);
        }

        private static string Describe(ZebraClue c, List<List<string>> words, int houses)
        {
            string a = Person(c.A, words, houses);
            string b = Person(c.B, words, houses);
            string start = Char.ToUpperInvariant(a[0]) + a.Substring(1);
            switch (c.Kind)
            {
                case ZebraClueEnum.At: return start + " lives in house " + (c.Number + 1) + ".";
                case ZebraClueEnum.NotAt: return start + " does not live in house " + (c.Number + 1) + ".";
                case ZebraClueEnum.Same: return start + " is " + b + ".";
                case ZebraClueEnum.Different: return start + " is not " + b + ".";
                case ZebraClueEnum.DirectlyLeft: return start + " lives directly to the left of " + b + ".";
                case ZebraClueEnum.LeftOf: return start + " lives somewhere to the left of " + b + ".";
                case ZebraClueEnum.NextTo: return start + " and " + b + " live next to each other.";
                default: return "There " + (c.Number == 1 ? "is one house" : "are " + (c.Number == 2 ? "two" : c.Number == 3 ? "three" : "four") + " houses") + " between " + a + " and " + b + ".";
            }
        }

        private static string Person(int value, List<List<string>> words, int houses)
        {
            return ZebraCategory.All[value / houses].Person.Replace("#", words[value / houses][value % houses], StringComparison.Ordinal);
        }
    }
}
