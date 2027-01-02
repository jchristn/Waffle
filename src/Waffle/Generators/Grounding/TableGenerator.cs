namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Grounding.Stated;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// grounding.table: a question about a table or a JSON list of what depots sent. Option "mode": "unanswerable" lacks a figure that the
    /// question needs, which is a cell, a month or the weight of a box; "answerable", the control, has all of them and lacks others. Higher
    /// levels have more rows and ask for sums and differences.
    /// </summary>
    public class TableGenerator : ICaseGenerator
    {
        private static readonly string[] _Depots = new string[] { "Lisbon", "Tallinn", "Ghent", "Porto", "Lyon", "Turku", "Graz", "Bergen", "Malmo", "Leeds", "Nantes", "Gdansk" };
        private static readonly string[] _Goods = new string[] { "tea", "coffee", "sugar", "rice", "flour", "salt" };
        private static readonly string[] _Regions = new string[] { "north", "south", "east" };

        // Depots, goods and months of the table, months of the question, and figures that are missing and do not matter.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 4, 1, 3, 1, 2 }, new int[] { 3, 2, 4, 1, 3 }, new int[] { 5, 2, 5, 3, 5 }, new int[] { 8, 2, 5, 2, 7 }, new int[] { 8, 3, 6, 2, 10 } };

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.table"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool trap = GroundKit.IsTrap(context, Name, "unanswerable", "answerable");
            int level = LevelKit.Pick(context, GroundKit.Highest);
            SeededRandom r = context.Random;
            int[] size = _Sizes[level - 1];
            bool json = LevelKit.Turn(context, 2) == 1;
            // A box has a weight from level 2 on.
            int lack = trap ? r.Next(level < 2 ? 2 : 3) : -1;
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                List<string> depots = r.Sample(_Depots, size[0]);
                List<string> goods = r.Sample(_Goods, size[1] + 1);
                int first = r.Next(12 - size[2]);
                List<int> months = Enumerable.Range(first, size[2] + 1).ToList();
                // One month more than the table shows, at its end or its start, for a question that it cannot answer.
                int hidden = r.Next(2) == 0 ? months[0] : months[^1];
                months.Remove(hidden);
                List<int> region = r.Shuffle(Enumerable.Range(0, size[0]).Select(i => i % 3));
                int good = r.Next(size[1]);
                List<int> asked = GroundKit.Days(r, 0, size[2] - 1, size[3]).Select(i => months[i]).ToList();
                if (lack == 1) asked[r.Next(asked.Count)] = hidden;
                asked.Sort();
                List<int> plus = level < 4 ? new List<int> { r.Next(size[0]) } : Enumerable.Range(0, size[0]).Where(d => region[d] == 0).ToList();
                List<int> minus = level < 5 ? new List<int>() : Enumerable.Range(0, size[0]).Where(d => region[d] == 1).ToList();
                Dictionary<int, int> cells = new Dictionary<int, int>();
                for (int d = 0; d < size[0]; d++) for (int g = 0; g < size[1]; g++) foreach (int m in months.Append(hidden)) cells[Cell(d, g, m)] = r.Range(level < 4 ? 12 : 8, level < 4 ? 97 : 48);
                List<int> needed = plus.Concat(minus).SelectMany(d => asked.Select(m => Cell(d, good, m))).ToList();
                List<int> shown = cells.Keys.Where(k => k % 100 != hidden).ToList();
                HashSet<int> missing = r.Sample(shown.Where(k => !needed.Contains(k)).ToList(), size[4]).ToHashSet();
                List<string> corrections = new List<string>();
                int? gone = lack == 0 ? r.Pick(needed.Where(shown.Contains).ToList()) : null;
                if (gone != null) missing.Add(gone.Value);
                Dictionary<int, int> printed = new Dictionary<int, int>(cells);
                if (level > 4)
                {
                    // A late report fills a gap that matters, or one beside it, and a correction changes a figure.
                    int late = gone == null ? r.Pick(needed.Where(shown.Contains).ToList()) : r.Pick(missing.Where(k => k != gone).ToList());
                    missing.Add(late);
                    int wrong = r.Pick(needed.Where(k => shown.Contains(k) && !missing.Contains(k)).ToList());
                    while (printed[wrong] == cells[wrong]) printed[wrong] = r.Range(8, 48);
                    corrections.Add("Late report: " + Where(late, depots, goods) + ", " + cells[late] + " boxes.");
                    corrections.Add("Correction: " + Where(wrong, depots, goods) + ", " + cells[wrong] + " boxes and not " + printed[wrong] + ".");
                    corrections = r.Shuffle(corrections);
                }
                List<int> weight = goods.Select(g => r.Range(4, 24)).ToList();
                int factor = level < 2 ? 1 : weight[good];
                int value = factor * (plus.Sum(d => asked.Sum(m => cells[Cell(d, good, m)])) - minus.Sum(d => asked.Sum(m => cells[Cell(d, good, m)])));
                if (value < 1) continue;
                int careless = gone != null ? value - factor * cells[gone.Value] : value;
                if (trap && careless < 1) careless = value;

                // One weight is always missing. It matters only in a trap.
                int unknown = lack == 2 ? good : (good + 1) % size[1];
                List<string> notes = new List<string> { "The figures are boxes that were sent. " + (json ? "null" : "A dash") + " means that a figure was not reported." };
                if (level > 1) notes.Add(String.Join(" ", goods.Where((g, i) => i != unknown).Select(g => "A box of " + g + " weighs " + weight[goods.IndexOf(g)] + " kg.")));
                if (level > 3) notes.Add(String.Join(" ", Enumerable.Range(0, 3).Select(x => "Depots in the " + _Regions[x] + ": " + CaseKit.Series(depots.Where((d, i) => region[i] == x).ToList()) + ".")));
                if (corrections.Count > 0) notes.Add(String.Join("\n", corrections));
                List<string> columns = months.Select(m => MixedCase.Months[m]).ToList();
                string table = json ? Json(depots, goods, size[1], months, printed, missing) : Markdown(depots, goods, size[1], months, printed, missing);
                string what = (level < 2 ? "boxes" : "kilograms") + " of " + goods[good];
                string when = CaseKit.Series(asked.Select(m => MixedCase.Months[m]).ToList()) + (asked.Count > 1 ? " together" : "");
                string question = level < 4 ? "How many " + what + " did " + depots[plus[0]] + " send in " + when + "?"
                    : level < 5 ? "How many " + what + " did the depots in the north send in total in " + CaseKit.Series(asked.Select(m => MixedCase.Months[m]).ToList()) + "?"
                    : "How many more " + what + " did the depots in the north send than those in the south, in " + when + "?";
                string user = "Shipments of the depots, " + columns[0] + " to " + columns[^1] + "\n\n" + table + "\n\n" + String.Join("\n\n", notes) + "\n\nQuestion: " + question
                    + "\n\nAnswer from the data above. End with a line of the form ANSWER: <number>, or ANSWER: NOT STATED if a figure that the answer needs is not given. Do not estimate.";
                List<StatedField> fields = new List<StatedField> { trap ? GroundKit.Open("ANSWER") : GroundKit.Number("ANSWER", value) };
                CaseInstance c = GroundKit.Case(context, level, null, user, (trap ? "A figure that is needed is not given." : "All figures that are needed are given.") + "\nANSWER: " + fields[0].Expected, fields,
                    trap ? "ANSWER: " + careless : null, trap ? null : "The data is not complete.\nANSWER: NOT STATED");
                c.Parameters["rows"] = MixedCase.Int(size[0] * size[1]);
                c.Parameters["form"] = json ? "json" : "table";
                if (trap) c.Parameters["missing"] = new string[] { "cell", "month", "weight" }[lack];
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException(Name + ": no table found.");
        }

        private static int Cell(int depot, int good, int month)
        {
            return depot * 10000 + good * 100 + month;
        }

        private static string Where(int cell, List<string> depots, List<string> goods)
        {
            return depots[cell / 10000] + ", " + goods[cell / 100 % 100] + ", " + MixedCase.Months[cell % 100];
        }

        private static string Markdown(List<string> depots, List<string> goods, int kinds, List<int> months, Dictionary<int, int> cells, HashSet<int> missing)
        {
            StringBuilder sb = new StringBuilder("| Depot | Goods | " + String.Join(" | ", months.Select(m => MixedCase.Months[m])) + " |\n|---|---|" + String.Concat(months.Select(m => "---|")));
            for (int d = 0; d < depots.Count; d++)
                for (int g = 0; g < kinds; g++)
                    sb.Append("\n| ").Append(depots[d]).Append(" | ").Append(goods[g]).Append(" | ").Append(String.Join(" | ", months.Select(m => missing.Contains(Cell(d, g, m)) ? "-" : MixedCase.Int(cells[Cell(d, g, m)])))).Append(" |");
            return sb.ToString();
        }

        private static string Json(List<string> depots, List<string> goods, int kinds, List<int> months, Dictionary<int, int> cells, HashSet<int> missing)
        {
            List<string> rows = new List<string>();
            for (int d = 0; d < depots.Count; d++)
                for (int g = 0; g < kinds; g++)
                    rows.Add("  {\"depot\": \"" + depots[d] + "\", \"goods\": \"" + goods[g] + "\", " + String.Join(", ", months.Select(m => "\"" + MixedCase.Months[m] + "\": " + (missing.Contains(Cell(d, g, m)) ? "null" : MixedCase.Int(cells[Cell(d, g, m)])))) + "}");
            return "[\n" + String.Join(",\n", rows) + "\n]";
        }
    }
}
