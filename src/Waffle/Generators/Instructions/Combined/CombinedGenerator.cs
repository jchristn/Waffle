namespace Waffle.Generators.Instructions.Combined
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
    /// instructions.combined.lines: a few lines about a topic that meet several rules at once. A reply passes when it meets
    /// all of them. Levels 1 to 5 have 3, 5, 7, 9 and 11 rules. The rules of a case can be met together: the
    /// generator builds a reply and keeps the case only when that reply passes. The reply is a proof, not good prose.
    /// </summary>
    public class CombinedGenerator : ICaseGenerator
    {
        private static readonly string[] _Acrostics = new string[] { "STORM", "PLANT", "BREAD", "CLOUD", "TIGER", "MAPLE", "GARDEN", "WINTER", "BRIDGE", "CASTLE", "SILVER", "MARKET" };
        private static readonly string[] _Topics = new string[]
        {
            "a small harbor town", "a night train", "an old library", "a mountain village", "a busy kitchen", "a school garden", "a repair shop",
            "a ferry crossing", "a weekly market", "a quiet museum", "a lighthouse", "a bus station", "a bakery at dawn", "a chess club",
            "a rainy campsite", "a village choir", "a toy factory", "a river cruise", "a post office", "a bicycle race", "a flower shop",
            "a winter storm", "a fishing trip", "a neighborhood party", "a science fair", "a long hike", "an apple orchard", "a radio station",
            "a moving day", "a swimming pool", "a print shop", "a football match", "a street musician", "an island hotel", "a city park",
            "a pottery class", "a farm in summer", "a flea market", "a snowed-in cabin", "a railway bridge", "a night at the theater"
        };
        private static readonly string[] _Counted = new string[] { "river", "light", "paper", "music", "stone", "water", "smoke", "glass" };
        private static readonly string[] _Ends = new string[] { "morning", "home", "road", "again", "friends", "table", "window", "slowly" };

        // Words for the proof, with every letter that starts an acrostic line.
        private static readonly string[] _Words = ("ants army arch able acorn afar bold bird boat born bell bench calm corn clay coat crow camp dark dust deer dome door dawn each east echo edge elms even farm fern fire fish frog flag "
            + "gold gate goat gift grow gulls hand hill hope horn huts hush idle inch iron isle ivory inns jam jars jolt joy keen kept kind king knot kite lake lamb land leaf long loud mild mist moon moss mill many near nest nine noon north note "
            + "open oats oars once over owls pale park path pine pond pool quiet quilt rain reed roof rope rust rows sand seed ship snow soft south tall tent tide tree trail town under upon urns used vast vine vest view warm west wild wind wolf wool yard yarn year young").Split(' ');

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsCombined"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                List<string> rules = Rules(context.Random, level);
                List<string>? lines = Proof(context.Random, rules);
                if (lines == null || rules.Any(r => LineRules.Problem(r, lines) != null)) continue;
                // The topics go in turn, so that no two cases of a run read the same.
                string topic = _Topics[(LevelKit.Start(context, _Topics.Length) + context.Variant) % _Topics.Length];
                StringBuilder sb = new StringBuilder("Write a short text about ").Append(topic).Append(". It must meet all of these rules:\n\n");
                for (int i = 0; i < rules.Count; i++) sb.Append(i + 1).Append(". ").Append(LineRules.Sentence(rules[i])).Append('\n');
                sb.Append("\nA word is whatever stands between two spaces; a word with a hyphen counts as one word. Your reply must consist of these lines only, without a title, line numbers or remarks.");
                CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), String.Join("\n", lines));
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["constraints"] = CaseKit.I(rules.Count);
                CaseKit.Grader(c, "checker", CaseKit.Checker("rules", LineRulesChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "rules", String.Join("\n", rules) } }));
                CaseKit.Flaw(CaseKit.Turn(c), "Forgetter", String.Join("\n", lines.Take(lines.Count - 1)));
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("instructions.combined.lines: no rules found that go together.");
        }

        private static List<string> Rules(SeededRandom random, int level)
        {
            int count = 1 + 2 * level;
            string word = random.Pick(_Acrostics.Where(a => a.Length == (level < 4 ? 5 : 6)).ToArray());
            int lines = word.Length;
            string counted = random.Pick(_Counted);
            List<int> places = random.Shuffle(Enumerable.Range(1, lines));
            // One rule for the starts of the lines and one for their lengths, and a choice of the others.
            List<string> others = new List<string>
            {
                "without|" + random.Pick(level < 3 ? new string[] { "z", "q", "x", "j" } : new string[] { "b", "k", "f", "p", "v", "y" }),
                "count|" + counted + "|" + random.Range(2, lines - 1),
                "end|" + places[0] + "|" + random.Pick(_Ends),
                "number|" + random.Range(13, 98),
                "question|" + places[1],
                "capitals|" + places[2],
                "commas|" + random.Range(0, 3),
                "parentheses|" + places[3]
            };
            if (level > 2) others.Add("longest|" + random.Range(6, 7));
            if (level > 2) others.Add("starts|" + random.Pick(new string[] { "s", "t", "m", "w", "c" }) + "|" + random.Range(6, 9));
            List<string> ret = new List<string> { "lines|" + lines, random.Next(3) > 0 ? "acrostic|" + word : "alphabetical", random.Next(2) == 0 ? "words|" + random.Range(7, 11) : "growing|" + random.Range(5, 7) };
            if (level > 3) ret.Add("unique|");
            ret.AddRange(random.Shuffle(others).Take(count - ret.Count));
            int unique = ret.IndexOf("unique|");
            if (unique >= 0 && ret.Any(r => r.StartsWith("count|", StringComparison.Ordinal))) ret[unique] = "unique|" + counted;
            return ret;
        }

        private static List<string>? Proof(SeededRandom random, List<string> rules)
        {
            Dictionary<string, string[]> by = rules.ToDictionary(r => r.Split('|')[0], r => r.Split('|'));
            int count = Number(by["lines"][1]);
            string without = by.ContainsKey("without") ? by["without"][1] : "";
            List<string> bank = random.Shuffle(_Words.Where(w => without.Length < 1 || !w.Contains(without, StringComparison.Ordinal)));
            List<List<string>> lines = new List<List<string>>();
            string[] sorted = random.Sample("abcdefghilmnoprstw".Where(ch => without != ch.ToString()).ToList(), count).OrderBy(ch => ch).Select(ch => ch.ToString()).ToArray();
            for (int i = 0; i < count; i++)
            {
                string letter = by.ContainsKey("acrostic") ? by["acrostic"][1].Substring(i, 1).ToLowerInvariant() : sorted[i];
                string? first = bank.Find(w => w.StartsWith(letter, StringComparison.Ordinal));
                if (first == null) return null;
                bank.Remove(first);
                lines.Add(new List<string> { first });
            }
            int Needed(int i) => by.ContainsKey("words") ? Number(by["words"][1]) : Number(by["growing"][1]) + i;
            int end = by.ContainsKey("end") ? Number(by["end"][1]) - 1 : -1;
            if (by.ContainsKey("count"))
                for (int k = 0; k < Number(by["count"][2]); k++) lines[k].Add(by["count"][1]);
            if (by.ContainsKey("number")) lines[count - 1].Add(by["number"][1]);
            List<string> starting = by.ContainsKey("starts") ? bank.Where(w => w.StartsWith(by["starts"][1], StringComparison.Ordinal)).Take(Number(by["starts"][2])).ToList() : new List<string>();
            bank.RemoveAll(starting.Contains);
            bank.InsertRange(0, starting);
            for (int i = 0; i < count; i++)
            {
                while (lines[i].Count < Needed(i) - (i == end ? 1 : 0))
                {
                    if (bank.Count < 1) return null;
                    lines[i].Add(bank[0]);
                    bank.RemoveAt(0);
                }
                if (i == end) lines[i].Add(by["end"][2]);
            }
            int commas = by.ContainsKey("commas") ? Number(by["commas"][1]) : 0;
            List<string> ret = new List<string>();
            for (int i = 0; i < count; i++)
            {
                if (by.ContainsKey("parentheses") && Number(by["parentheses"][1]) - 1 == i) lines[i][2] = "(" + lines[i][2] + ")";
                if (i < commas) lines[i][1] += ",";
                string line = String.Join(" ", lines[i]);
                line = Char.ToUpperInvariant(line[0]) + line.Substring(1) + (by.ContainsKey("question") && Number(by["question"][1]) - 1 == i ? "?" : ".");
                ret.Add(by.ContainsKey("capitals") && Number(by["capitals"][1]) - 1 == i ? line.ToUpperInvariant() : line);
            }
            return ret;
        }

        private static int Number(string text)
        {
            return Int32.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
