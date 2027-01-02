namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.json.bare from level 2: a question about towns whose whole answer is one JSON object, with null for what the
    /// text does not say, converted units, and values that have to be worked out.
    /// </summary>
    internal static class TownCases
    {
        private static readonly string[] _Endings = new string[] { "ton", "ford", "by", "field", "port" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = level < 4 ? 1 : level < 5 ? 3 : 5;
            List<string> places = r.Sample(WordBank.Places, count);
            StringBuilder facts = new StringBuilder();
            List<DataNode> towns = new List<DataNode>();
            List<long?> people = new List<long?>();
            List<long?> before = new List<long?>();
            List<long?> hectares = new List<long?>();
            List<string> names = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string name = Char.ToUpperInvariant(places[i][0]) + places[i].Substring(1) + r.Pick(_Endings);
                // One town of the larger sets has every fact, so that there is something to compare.
                int without = i == 0 && level > 3 ? -1 : r.Next(4);
                int second = level == 2 ? (without + r.Range(1, 3)) % 4 : -1;
                if (level == 3 && without == 2) without = 1;
                bool[] silent = Enumerable.Range(0, 4).Select(k => k == without || k == second).ToArray();
                int founded = r.Range(1650, 1950);
                long area = r.Range(310, 9900);
                long early = r.Range(1200, 48000);
                long late = early + r.Range(150, 2900);
                bool coast = r.Next(2) == 0;
                List<string> lines = new List<string>();
                if (!silent[0]) lines.Add("was founded in " + founded);
                if (!silent[1]) lines.Add("covers " + OutputKit.Count(area) + " hectares");
                if (!silent[2]) lines.Add("had " + OutputKit.Count(late) + " residents in 2021" + (level > 2 || r.Next(2) == 0 ? ", up from " + OutputKit.Count(early) + " in 2011" : ""));
                if (!silent[3]) lines.Add(coast ? "sits on the coast" : "is far from the sea");
                facts.Append(name).Append(' ').Append(CaseKit.Series(r.Shuffle(lines))).Append(".\n");
                DataNode t = DataNode.Object().With("town", name).With("founded", silent[0] ? DataNode.Nothing() : DataNode.Number(founded))
                    .With("areaKm2", silent[1] ? DataNode.Nothing() : DataNode.Digits(OutputKit.Money(area).TrimEnd('0').TrimEnd('.')))
                    .With("residents", silent[2] ? DataNode.Nothing() : DataNode.Number(late)).With("coastal", silent[3] ? DataNode.Nothing() : DataNode.Bool(coast));
                t.With("missing", DataNode.Texts(t.Members.Where(m => m.Value.Kind == DataKindEnum.Null).Select(m => m.Key).OrderBy(k => k, StringComparer.Ordinal)));
                towns.Add(t);
                names.Add(name);
                people.Add(silent[2] ? null : late);
                before.Add(silent[2] ? null : early);
                hectares.Add(silent[1] ? null : area);
            }

            StringBuilder p = new StringBuilder("Facts:\n").Append(facts).Append('\n');
            if (level == 3) p.Append("By how many residents did ").Append(names[0]).Append(" grow from 2011 to 2021?");
            if (level == 4) p.Append("Of the towns for which the facts give the residents in 2021, which one had the most?");
            if (level == 5) p.Append("Of the towns for which the facts give both the residents in 2021 and the area, which one is the most densely populated?");
            if (level > 2) p.Append(" Your entire reply must be one JSON object");
            else p.Append("Describe the town in one JSON object. Your entire reply must be that object");
            p.Append(": no introduction, no explanation and no code fence.\n\n");
            string shape = "\n- \"town\": text\n- \"founded\": a number\n- \"areaKm2\": a number, the area in square kilometres (100 hectares are 1 square kilometre)\n- \"residents\": a number, the residents in 2021\n- \"coastal\": true when the town is on the coast, false when it is not"
                + "\n- \"missing\": a list with the names of the keys above that are null, in alphabetical order, or an empty list\n";
            DataNode root = towns[0];
            if (level < 4)
            {
                p.Append("It has these keys:").Append(shape);
                if (level == 3)
                {
                    p.Append("- \"answer\": a number, the answer to the question\n");
                    root.With("answer", people[0]!.Value - before[0]!.Value);
                }
            }
            else
            {
                root = DataNode.Object();
                p.Append("It has these keys:\n- \"answer\": text, the name of the town\n- \"towns\": a list with one object for each town, in the order of the facts\n");
                if (level == 4)
                {
                    long most = people.Max()!.Value;
                    if (people.Count(n => n == most) > 1) return Make(context, level);
                    root.With("answer", names[people.IndexOf(most)]).With("towns", DataNode.List(towns)).With("known", people.Where(n => n != null).Sum()!.Value);
                    p.Append("- \"known\": a number, the sum of the residents in 2021 of the towns that the facts give them for\n");
                }
                else
                {
                    List<long?> density = new List<long?>();
                    for (int i = 0; i < count; i++)
                    {
                        long? d = people[i] == null || hectares[i] == null ? null : (200 * people[i]!.Value + hectares[i]!.Value) / (2 * hectares[i]!.Value);
                        // A value just at the limit between two whole numbers would depend on how it is rounded.
                        if (d != null && 200 * people[i]!.Value % hectares[i]!.Value == 0) return Make(context, level);
                        density.Add(d);
                        List<KeyValuePair<string, DataNode>> m = towns[i].Members;
                        m.Insert(m.Count - 1, new KeyValuePair<string, DataNode>("perKm2", d == null ? DataNode.Nothing() : DataNode.Number(d.Value)));
                        DataNode missing = DataNode.Texts(m.Where(x => x.Value.Kind == DataKindEnum.Null).Select(x => x.Key).OrderBy(k => k, StringComparer.Ordinal));
                        m[m.Count - 1] = new KeyValuePair<string, DataNode>("missing", missing);
                    }
                    List<int> order = Enumerable.Range(0, count).Where(i => density[i] != null).OrderByDescending(i => density[i]).ToList();
                    if (order.Count < 2 || order.Select(i => density[i]).Distinct().Count() < order.Count) return Make(context, level);
                    root.With("answer", names[order[0]]).With("towns", DataNode.List(towns)).With("ranking", DataNode.Texts(order.Select(i => names[i])));
                    p.Append("- \"ranking\": a list with the names of the towns whose \"perKm2\" is known, from the highest to the lowest\n");
                    shape = shape.Replace("\n- \"missing\"", "\n- \"perKm2\": a number, the residents in 2021 for each square kilometre, rounded to a whole number\n- \"missing\"", StringComparison.Ordinal);
                }
                p.Append("\nEach town has these keys:").Append(shape);
            }
            p.Append("\nA value that the facts do not give, or that cannot be worked out from them, is null. Do not add other keys.");
            CaseInstance c = OutputKit.Document(context, level, p.ToString(), root, "json", false);
            c.Parameters["towns"] = CaseKit.I(count);
            return c;
        }
    }
}
