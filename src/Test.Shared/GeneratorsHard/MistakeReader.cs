namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Checks every step of a chain from its text alone, with the steps before it taken as they are written.
    /// </summary>
    internal static class MistakeReader
    {
        internal static string Solve(string prompt)
        {
            List<int> wrong = Wrong(prompt);
            return wrong.Count < 1 ? "NONE" : wrong[0].ToString(CultureInfo.InvariantCulture);
        }

        // The numbers of the wrong steps.
        internal static List<int> Wrong(string prompt)
        {
            string[] steps = prompt.Split("Somebody wrote these steps:\n\n")[1].Split("\n\n")[0].Split('\n').Select((s, i) =>
            {
                string label = "Step " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": ";
                if (!s.StartsWith(label, StringComparison.Ordinal)) throw new InvalidOperationException("steps are not numbered: " + s);
                return s.Substring(label.Length);
            }).ToArray();
            Func<int, bool> right = prompt.StartsWith("A post office", StringComparison.Ordinal) ? Bill(prompt, steps) : prompt.Contains("ages of", StringComparison.Ordinal) ? Ages(prompt, steps) : Rules(prompt, steps);
            return Enumerable.Range(0, steps.Length).Where(i => !right(i)).Select(i => i + 1).ToList();
        }

        private static Func<int, bool> Bill(string prompt, string[] steps)
        {
            List<long> n = HardCases.Numbers(HardCases.One(prompt, "(1\\. A parcel of up to.*?)\n"));
            // n: 1, limit, price, limit, limit, price, price.
            long abroad = HardCases.Numbers(HardCases.One(prompt, "goes abroad costs (\\d+)"))[0];
            long fragile = HardCases.Numbers(HardCases.One(prompt, "fragile parcel costs (\\d+)"))[0];
            bool hard = prompt.Contains("5. After that", StringComparison.Ordinal);
            long less = hard ? HardCases.Numbers(HardCases.One(prompt, "of that sender cost (\\d+)"))[0] : 0;
            long most = hard ? HardCases.Numbers(HardCases.One(prompt, "a price above (\\d+)"))[0] : Int64.MaxValue;
            if (HardCases.One(prompt, "unless it weighs up to (\\d+) kg") != n[1].ToString(CultureInfo.InvariantCulture)) throw new InvalidOperationException("another limit for fragile parcels");
            Dictionary<string, int> seen = new Dictionary<string, int>(StringComparer.Ordinal);
            List<long> prices = new List<long>();
            foreach (string line in prompt.Split('\n').Where(l => l.StartsWith("- Parcel", StringComparison.Ordinal)))
            {
                string[] g = HardCases.Groups(line, "- Parcel \\d+: from (\\w+), (\\d+) kg, (abroad|inland)(, express)?(, fragile)?")!;
                long weight = HardCases.Numbers(g[1])[0];
                seen[g[0]] = seen.GetValueOrDefault(g[0]) + 1;
                long price = weight > n[4] ? n[6] : weight > n[1] ? n[5] : n[2];
                price += g[2] == "abroad" ? abroad : 0;
                price += g[3].Length > 0 ? price : 0;
                price += g[4].Length > 0 && weight > n[1] ? fragile : 0;
                price -= seen[g[0]] >= 3 ? less : 0;
                prices.Add(price > most ? most : price);
            }
            return i =>
            {
                long[] said = Said(steps[i]);
                return said[0] == i + 1 && said[1] == prices[i] && said[2] == (i > 0 ? Said(steps[i - 1])[2] : 0) + said[1];
            };
        }

        private static long[] Said(string step)
        {
            return (HardCases.Groups(step, "Parcel (\\d+) costs (\\d+) coins\\. The sum so far is (\\d+) coins\\.") ?? throw new InvalidOperationException("unknown step: " + step)).Select(g => HardCases.Numbers(g)[0]).ToArray();
        }

        // A conclusion is right when a proof from it back to the facts exists.
        private static Func<int, bool> Rules(string prompt, string[] steps)
        {
            string[] parts = prompt.Split("\n\nThese rules hold:\n\n");
            List<string> facts = parts[0].Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l.Substring(2).TrimEnd('.')).ToList();
            Dictionary<string, string> partner = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string f in facts)
            {
                string[]? g = HardCases.Groups(f, "(\\w+) and (\\w+) are partners");
                if (g == null) continue;
                partner[g[0]] = g[1];
                partner[g[1]] = g[0];
            }
            // Conditions of the person, the condition of the partner or nothing, and the conclusion.
            List<string[]> rules = parts[1].Split("\n\n")[0].Split('\n').Select(l => HardCases.Groups(l.Replace(" can also ", " also can ", StringComparison.Ordinal).Replace(" may also ", " also may ", StringComparison.Ordinal), "\\d+\\. Everybody who (.*?)(?:, and whose partner (.*),)? also (.*)\\.") ?? throw new InvalidOperationException("unknown rule: " + l)).ToList();
            bool Follows(string person, string property, HashSet<string> known, string open)
            {
                string goal = person + " " + property;
                if (known.Contains(goal)) return true;
                if (open.Contains("|" + goal + "|", StringComparison.Ordinal)) return false;
                return rules.Where(r => r[2] == property).Any(r => Conditions(r[0]).All(c => Follows(person, c, known, open + goal + "|")) && (r[1].Length < 1 || Follows(partner[person], r[1], known, open + goal + "|")));
            }

            return i =>
            {
                HashSet<string> known = facts.Concat(steps.Take(i).Select(s => HardCases.Groups(s, "(.*?)(?: \\(rule \\d+\\))?\\.")![0])).ToHashSet(StringComparer.Ordinal);
                string[] g = HardCases.Groups(steps[i], "(\\w+) (.*?)(?: \\(rule (\\d+)\\))?\\.")!;
                bool ret = Follows(g[0], g[1], known, "|");
                // The rule that a right step names is one that gives it at once.
                if (ret && g[2].Length > 0)
                {
                    string[] r = rules[Int32.Parse(g[2], CultureInfo.InvariantCulture) - 1];
                    if (r[2] != g[1] || !Conditions(r[0]).All(c => known.Contains(g[0] + " " + c)) || (r[1].Length > 0 && !known.Contains(partner[g[0]] + " " + r[1]))) throw new InvalidOperationException("a right step names another rule: " + steps[i]);
                }
                return ret;
            };
        }

        private static string[] Conditions(string text)
        {
            return text.Replace(" and ", ", ", StringComparison.Ordinal).Split(", ");
        }

        // Every claim is a limit on a difference. The longest way between two buildings is what follows from all of them.
        private static Func<int, bool> Ages(string prompt, string[] steps)
        {
            List<string> facts = prompt.Split('\n').Where(l => l.StartsWith("Fact ", StringComparison.Ordinal)).Select(l => l.Substring(l.IndexOf(": ", StringComparison.Ordinal) + 2)).ToList();
            return i =>
            {
                List<string[]> known = facts.Concat(steps.Take(i)).Select(Claim).ToList();
                string[] said = Claim(steps[i]);
                Dictionary<string, long> least = new Dictionary<string, long>(StringComparer.Ordinal) { { said[1], 0 } };
                int buildings = known.SelectMany(k => new string[] { k[0], k[1] }).Distinct().Count();
                for (int round = 0; round < buildings; round++)
                    foreach (string[] k in known)
                        if (least.ContainsKey(k[1])) least[k[0]] = Math.Max(least.GetValueOrDefault(k[0], Int64.MinValue), least[k[1]] + Int64.Parse(k[2], CultureInfo.InvariantCulture));
                return least.ContainsKey(said[0]) && least[said[0]] >= Int64.Parse(said[2], CultureInfo.InvariantCulture);
            };
        }

        // First building, second building, and by how many years the first is older at least.
        private static string[] Claim(string text)
        {
            string[] g = HardCases.Groups(text, "The (.*?) is at (least|most) (\\d+) years? older than the (.*?)(?: \\(from .*\\))?\\.") ?? throw new InvalidOperationException("unknown claim: " + text);
            return g[1] == "least" ? new string[] { g[0], g[3], g[2] } : new string[] { g[3], g[0], "-" + g[2] };
        }
    }
}
