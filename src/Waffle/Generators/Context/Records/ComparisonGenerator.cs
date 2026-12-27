namespace Waffle.Generators.Context.Records
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// context.comparison.lists: the same long list at two dates, and the question which entries changed. Every entry has to
    /// be looked at twice. Levels 1 to 5 have 70, 140, 280, 460 and 640 entries with 2, 3, 3, 4 and 5 changes; from level 3 on
    /// the second list has another order. The longest prompt has about 10K tokens at four characters a token, and more with a
    /// real tokenizer, which splits numbers finely.
    /// </summary>
    public class ComparisonGenerator : ICaseGenerator
    {
        private static readonly int[] _Entries = new int[] { 70, 140, 280, 460, 640 };
        private static readonly int[] _Changes = new int[] { 2, 3, 3, 4, 5 };
        private static readonly string[] _Colors = new string[] { "red", "blue", "green", "white", "black", "grey", "brown", "yellow" };
        private static readonly string[] _Things = new string[] { "chairs", "lamps", "crates", "ladders", "tables", "barrels", "carts", "benches", "shelves", "boxes" };
        private static readonly string[] _Places = new string[] { "hall", "attic", "cellar", "garage", "yard", "office", "loft", "shed" };

        /// <inheritdoc />
        public string Name
        {
            get { return "contextComparison"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Entries.Length);
            SeededRandom random = context.Random;
            List<string> ids = random.Sample(Enumerable.Range(1000, 9000).ToList(), _Entries[level - 1]).Select(n => "E" + AgentKit.N(n)).ToList();
            List<string[]> entries = ids.Select(i => new string[] { AgentKit.N(random.Range(2, 60)), random.Pick(_Colors), random.Pick(_Things), random.Pick(_Places) }).ToList();
            List<int> changed = random.Sample(Enumerable.Range(0, ids.Count).ToList(), _Changes[level - 1]);
            List<string> before = ids.Select((id, i) => Line(id, entries[i])).ToList();
            foreach (int i in changed)
            {
                // The number, the color or the place changes. The thing stays, as an entry is about one thing.
                int part = random.Pick(new List<int> { 0, 1, 3 });
                string old = entries[i][part];
                entries[i][part] = part == 0 ? AgentKit.N(Int32.Parse(old, System.Globalization.CultureInfo.InvariantCulture) + random.Range(1, 9)) : random.Pick((part == 1 ? _Colors : _Places).Where(w => w != old).ToArray());
            }
            List<int> order = Enumerable.Range(0, ids.Count).ToList();
            if (level > 2) order = random.Shuffle(order);

            StringBuilder sb = new StringBuilder("Below are two versions of the same stock list, one from March and one from June. Both have the same entry numbers. Read both, then answer the question at the end.\n\nMarch:\n");
            sb.Append(String.Join("\n", before)).Append("\n\nJune:\n");
            int start = sb.Length;
            int last = 0;
            foreach (int i in order)
            {
                if (changed.Contains(i)) last = sb.Length;
                sb.Append(Line(ids[i], entries[i])).Append('\n');
            }
            sb.Append("\nQuestion: in which entries does June differ from March in the number, the color or the place?").Append(level > 2 ? " The order of the lists does not matter." : "").Append(" There are ").Append(changed.Count).Append(" of them. Give their entry numbers on a final line in the form ANSWER: <entry>, <entry>, and so on.");
            List<string> right = changed.OrderBy(i => i).Select(i => ids[i]).ToList();
            CaseInstance c = LevelKit.Answered(context, level, sb.ToString(), "ANSWER: " + String.Join(", ", right), "set", String.Join(",", right), String.Join(",", ids));
            c.Parameters["entries"] = CaseKit.I(ids.Count);
            c.Parameters["changes"] = CaseKit.I(changed.Count);
            c.Hints["needleOffset"] = CaseKit.I(Math.Max(start, last));
            // One of them is missed and another entry named instead.
            CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + String.Join(", ", right.Skip(1).Append(ids.First(i => !right.Contains(i)))));
            return new List<CaseInstance> { c };
        }

        private static string Line(string id, string[] entry)
        {
            return id + ": " + entry[0] + " " + entry[1] + " " + entry[2] + ", " + entry[3];
        }
    }
}
