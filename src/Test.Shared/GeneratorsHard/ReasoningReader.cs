namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Test.Shared.GeneratorsText;

    /// <summary>
    /// Answers the higher levels of the older reasoning templates from their prompts alone, in other ways than the generators do.
    /// </summary>
    internal static class ReasoningReader
    {
        private static readonly string[] _Weekdays = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        // The numbered steps, one at a time.
        internal static string Trace(string prompt)
        {
            List<string> steps = Lines(prompt, @"^\d+\. (.*)$");
            Dictionary<string, long> v = Regex.Matches(steps[0], @"(\w) to (\d+)").ToDictionary(m => m.Groups[1].Value, m => Long(m.Groups[2].Value), StringComparer.Ordinal);
            for (int at = 1; ; at++)
            {
                string s = steps[at];
                string[]? g;
                if (s == "Stop.") return v[HardCases.One(prompt, @"What is the value of (\w) when")].ToString(CultureInfo.InvariantCulture);
                if ((g = HardCases.Groups(s, @"Add (\w+) to (\w)\.")) != null) v[g[1]] += v.TryGetValue(g[0], out long by) ? by : Long(g[0]);
                else if ((g = HardCases.Groups(s, @"If n is less than (\d+), go back to step (\d+)\.")) != null) at = v["n"] < Long(g[0]) ? (int)Long(g[1]) - 2 : at;
                else if ((g = HardCases.Groups(s, @"If (\w) is even, set \1 to \1 divided by 2\. Otherwise, add (\d+) to \1\.")) != null) v[g[0]] = v[g[0]] % 2 == 0 ? v[g[0]] / 2 : v[g[0]] + Long(g[1]);
                else if ((g = HardCases.Groups(s, @"If (\w) is greater than (\w), subtract \2 from \1\. Otherwise, add (\d+) to \1\.")) != null) v[g[0]] += v[g[0]] > v[g[1]] ? -v[g[1]] : Long(g[2]);
                else if ((g = HardCases.Groups(s, @"If (\w) is greater than (\w), swap the values of \1 and \2\. Otherwise, change nothing\.")) != null)
                {
                    long low = Math.Min(v[g[0]], v[g[1]]);
                    v[g[1]] = Math.Max(v[g[0]], v[g[1]]);
                    v[g[0]] = low;
                }
                else if ((g = HardCases.Groups(s, @"Set (\w) to the remainder when \1 plus (\w) is divided by (\d+)\.")) != null) v[g[0]] = (v[g[0]] + v[g[1]]) % Long(g[2]);
                else if ((g = HardCases.Groups(s, @"Set (\w) to the difference between \1 and (\w): the larger minus the smaller\.")) != null) v[g[0]] = Math.Max(v[g[0]], v[g[1]]) - Math.Min(v[g[0]], v[g[1]]);
                else throw new InvalidOperationException("unknown step: " + s);
            }
        }

        // From the question back to the numbers that are given.
        internal static string Boxes(string prompt)
        {
            Dictionary<string, string> told = Regex.Matches(prompt, @"(?m)^- The (\w+) depot has (.*)\.$").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
            return Boxes(told, HardCases.One(prompt, @"How many boxes does the (\w+) depot have"), 0).ToString(CultureInfo.InvariantCulture);
        }

        private static decimal Boxes(Dictionary<string, string> told, string name, int depth)
        {
            if (depth > 40) throw new InvalidOperationException("the numbers go in a circle");
            string s = told[name];
            List<decimal> of = Regex.Matches(s, @"the (\w+) depot").Select(m => Boxes(told, m.Groups[1].Value, depth + 1)).ToList();
            List<long> n = HardCases.Numbers(s);
            decimal ret = of.Count == 0 ? n[0] : s.StartsWith("twice", StringComparison.Ordinal) ? of[0] + of[0] : s.StartsWith("half", StringComparison.Ordinal) ? of[0] / 2 : s.EndsWith("together", StringComparison.Ordinal) ? of[0] + of[1]
                : s.Contains("three times", StringComparison.Ordinal) ? of[0] + of[0] + of[0] - n[0] : s.Contains('%') ? of[0] / 100 * n[0] : s.Contains("difference", StringComparison.Ordinal) ? Math.Max(of[0], of[1]) - Math.Min(of[0], of[1]) + n[0]
                : s.Contains("more boxes", StringComparison.Ordinal) ? of[0] + n[0] : s.Contains("fewer boxes", StringComparison.Ordinal) ? of[0] - n[0] : throw new InvalidOperationException("unknown: " + s);
            return ret == Math.Floor(ret) ? Math.Floor(ret) : throw new InvalidOperationException("not a whole number: " + s);
        }

        // A date and its weekday, with a calendar that is counted day by day.
        internal static string Plan(string prompt)
        {
            HashSet<string> closed = Regex.Matches(prompt, @"(\d{4}-\d\d-\d\d) \((\w+)\)").Select(m => _Weekdays[CountedDate.Parse(m.Groups[1].Value).Weekday] == m.Groups[2].Value ? m.Groups[1].Value : throw new InvalidOperationException("wrong weekday of " + m.Value)).ToHashSet(StringComparer.Ordinal);
            Func<CountedDate, bool> works = d => d.Weekday < 5 && !closed.Contains(d.ToString());
            List<string[]> told = Regex.Matches(prompt, @"(?m)^- The ([\w -]+?) is (.*)\.$").Select(m => new string[] { m.Groups[1].Value, m.Groups[2].Value }).ToList();
            Dictionary<string, CountedDate> at = new Dictionary<string, CountedDate>(StringComparer.Ordinal);
            while (at.Count < told.Count)
            {
                int before = at.Count;
                foreach (string[] t in told.Where(t => !at.ContainsKey(t[0])))
                {
                    List<string> of = told.Select(x => x[0]).Where(x => Regex.IsMatch(t[1], "the " + x + "( |,|$)")).ToList();
                    if (of.Any(x => !at.ContainsKey(x))) continue;
                    long n = HardCases.Numbers(t[1]).FirstOrDefault();
                    CountedDate d = of.Count < 1 ? CountedDate.Parse(t[1].Split(", ")[1]) : of.Select(x => at[x]).OrderBy(x => x.ToString(), StringComparer.Ordinal).Last();
                    if (of.Count < 1 && _Weekdays[d.Weekday] != t[1].Substring(3).Split(',')[0]) throw new InvalidOperationException("wrong weekday: " + t[1]);
                    if (t[1].Contains("calendar days after", StringComparison.Ordinal))
                    {
                        d = d.Step((int)n);
                        while (t[1].Contains("or on the next working day", StringComparison.Ordinal) && !works(d)) d = d.Step(1);
                    }
                    else if (t[1].Contains("working days after", StringComparison.Ordinal))
                    {
                        while (n > 0)
                        {
                            d = d.Step(1);
                            if (works(d)) n--;
                        }
                    }
                    else if (t[1].StartsWith("exactly one month after", StringComparison.Ordinal)) d = d.StepMonths(1);
                    else if (t[1].StartsWith("on the first ", StringComparison.Ordinal))
                    {
                        do d = d.Step(1); while (_Weekdays[d.Weekday] != t[1].Split(' ')[3]);
                    }
                    else if (t[1].StartsWith("on the last working day of the month", StringComparison.Ordinal))
                    {
                        string month = d.ToString().Substring(0, 7);
                        CountedDate last = d;
                        for (d = CountedDate.Parse(month + "-01"); d.ToString().StartsWith(month, StringComparison.Ordinal); d = d.Step(1)) if (works(d)) last = d;
                        d = last;
                    }
                    else if (of.Count > 0) throw new InvalidOperationException("unknown: " + t[1]);
                    at[t[0]] = d;
                }
                if (at.Count == before) throw new InvalidOperationException("the plan goes in a circle");
            }
            CountedDate end = at[HardCases.One(prompt, @"When is the ([\w -]+)\?")];
            return end + " " + _Weekdays[end.Weekday];
        }

        // A statement follows when its opposite cannot be true together with the facts.
        internal static string Following(string prompt)
        {
            string facts = prompt.Split("\n\nWhich of these statements")[0];
            List<string> said = Lines(facts, @"^- (.*)\.$");
            List<string> letters = new List<string>();
            Func<string, bool> follows = prompt.StartsWith("These rules", StringComparison.Ordinal) ? Factory(said, HardCases.One(facts, "Today this is known: (.*)\\.$").Split("; ")) : Town(said);
            foreach (Match m in Regex.Matches(prompt, @"(?m)^([A-H])\. (.*)\.$")) if (follows(m.Groups[2].Value)) letters.Add(m.Groups[1].Value);
            return String.Join(", ", letters);
        }

        private static Func<string, bool> Factory(List<string> rules, string[] today)
        {
            Func<string, string> thing = s => Regex.Match(s.Trim().ToLowerInvariant(), @"^the \w+").Value;
            Func<string, bool> yes = s => !s.Contains(" does not ", StringComparison.Ordinal);
            List<string> things = rules.Concat(today).SelectMany(r => Regex.Matches(r, @"\b[Tt]he \w+").Select(m => m.Value.ToLowerInvariant())).Distinct().ToList();
            Func<string, int, bool> holds = (s, world) => ((world >> things.IndexOf(thing(s)) & 1) == 1) == yes(s);
            List<int> worlds = Enumerable.Range(0, 1 << things.Count).Where(w => today.All(t => holds(t, w)) && rules.All(r =>
            {
                string[] two = r.Contains(": ", StringComparison.Ordinal) ? r.Split(": ")[1].Split("; ") : Array.Empty<string>();
                if (r.StartsWith("At least one of", StringComparison.Ordinal)) return two.Any(t => holds(t, w));
                if (r.StartsWith("These two things are never", StringComparison.Ordinal)) return !two.All(t => holds(t, w));
                string[] parts = r.Substring(3).Split(", ", 2);
                if (!parts[0].Split(" and ").All(p => holds(p, w))) return true;
                return two.Length > 0 ? two.Any(t => holds(t, w)) : holds(parts[1], w);
            })).ToList();
            if (worlds.Count < 1) throw new InvalidOperationException("the rules contradict each other");
            return s => things.Contains(thing(s)) && worlds.All(w => holds(s, w));
        }

        private static Func<string, bool> Town(List<string> facts)
        {
            const string role = @"\ban? ([a-z ]+?)";
            List<string> roles = facts.SelectMany(f => Regex.Matches(f, "(?:Every|No|At least one) ((?:chess )?[a-z]+)|" + role + "(?=,| and | at once| is |$)").Select(m => m.Groups[1].Value + m.Groups[2].Value)).Distinct().ToList();
            // What a rule says about one person.
            Func<string, HashSet<string>, bool> fits = (f, p) =>
            {
                string[]? g;
                if ((g = HardCases.Groups(f, "Every ([a-z ]+?) who is not " + role + " is " + role)) != null) return !p.Contains(g[0]) || p.Contains(g[1]) || p.Contains(g[2]);
                if ((g = HardCases.Groups(f, "Every ([a-z ]+?) is also " + role)) != null) return !p.Contains(g[0]) || p.Contains(g[1]);
                if ((g = HardCases.Groups(f, "No ([a-z ]+?) is " + role)) != null) return !p.Contains(g[0]) || !p.Contains(g[1]);
                if ((g = HardCases.Groups(f, "Nobody is " + role + ", " + role + " and " + role + " at once")) != null) return !g.All(p.Contains);
                throw new InvalidOperationException("unknown rule: " + f);
            };
            Func<string, HashSet<string>, bool> person = (f, p) =>
            {
                string[]? g;
                if ((g = HardCases.Groups(f, "At least one ([a-z ]+?) is (also|not) " + role)) != null) return p.Contains(g[0]) && p.Contains(g[2]) == (g[1] == "also");
                if ((g = HardCases.Groups(f, "[A-Z][a-z]+ is (not )?" + role + "(?: and (not )?" + role + ")?")) != null) return p.Contains(g[1]) == (g[0] == "") && (g[3] == "" || p.Contains(g[3]) == (g[2] == ""));
                throw new InvalidOperationException("unknown person: " + f);
            };
            Func<string, bool> general = f => Regex.IsMatch(f, "^(Every|No|Nobody) ");
            List<HashSet<string>> people = Enumerable.Range(0, 1 << roles.Count).Select(k => roles.Where((r, i) => (k >> i & 1) == 1).ToHashSet(StringComparer.Ordinal)).Where(p => facts.Where(general).All(f => fits(f, p))).ToList();
            List<string> known = facts.Where(f => !general(f)).ToList();
            return s =>
            {
                // The opposite of a rule is one more person who breaks it; the opposite of "at least one" is a rule for everyone.
                if (general(s)) return !people.Any(p => !fits(s, p));
                if (s.StartsWith("At least one", StringComparison.Ordinal)) return known.Any(k => !people.Any(p => person(k, p) && !person(s, p)));
                return !people.Any(p => person(known.Single(k => k.Split(' ')[0] == s.Split(' ')[0]), p) && !person(s, p));
            };
        }

        // Every way to give the items away, one item after the other; a clue is asked as soon as all it is about is given away. Every owner of the pet in question, one entry for each solution.
        internal static List<string> Owners(string prompt)
        {
            List<string> people = HardCases.One(prompt, @"people: (.*?)\. Each").Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").ToList();
            List<List<string>> kinds = Lines(prompt, "^- [a-z ]+: (.*)$").Select(l => l.Split(", ").ToList()).Prepend(people).ToList();
            List<string> items = kinds.SelectMany(k => k).ToList();
            int n = people.Count;
            List<int> highest = new List<int>();
            List<Func<int[], bool>> clues = new List<Func<int[], bool>>();
            foreach (string c in Lines(prompt, @"^\d+\. (.*)\.$"))
            {
                bool either = c.StartsWith("Exactly one", StringComparison.Ordinal);
                bool condition = c.StartsWith("If ", StringComparison.Ordinal);
                string[] parts = either ? c.Split(": ")[1].Split("; ") : condition ? c.Substring(3).Split(", then ") : new string[] { c };
                List<int[]> about = parts.Select(p => Regex.Matches(p, @"\w+").Select(m => items.IndexOf(m.Value)).Where(i => i >= 0).ToArray()).ToList();
                if (about.Any(x => x.Length != 2) || parts.Length != (either || condition ? 2 : 1)) throw new InvalidOperationException("unknown clue: " + c);
                List<bool> yes = parts.Select(p => !p.Contains(" not ", StringComparison.Ordinal)).ToList();
                Func<int[], int, bool> says = (at, i) => at[about[i][0]] == at[about[i][1]] == yes[i];
                highest.Add(about.SelectMany(x => x).Max());
                clues.Add(either ? at => says(at, 0) != says(at, 1) : condition ? at => !says(at, 0) || says(at, 1) : at => says(at, 0));
            }
            // For each item, the number of its owner.
            List<int[]> all = new List<int[]>();
            Give(Enumerable.Range(0, items.Count).ToArray(), n, n, items.Select((x, i) => clues.Where((c, k) => highest[k] == i).ToArray()).ToArray(), all);
            return all.Select(at => people[at[items.IndexOf(HardCases.One(prompt, @"Who owns the (\w+)\?"))]]).ToList();
        }

        private static void Give(int[] at, int item, int people, Func<int[], bool>[][] clues, List<int[]> all)
        {
            if (item == at.Length)
            {
                all.Add((int[])at.Clone());
                return;
            }
            for (int p = 0; p < people; p++)
            {
                bool free = true;
                for (int i = item / people * people; i < item; i++) free &= at[i] != p;
                at[item] = p;
                if (free && Array.TrueForAll(clues[item], c => c(at))) Give(at, item + 1, people, clues, all);
            }
        }

        // Slot by slot: which one or two of the tasks that are left go in. The schedules, each as the slots of the tasks in order.
        internal static List<int[]> Schedules(string prompt)
        {
            int tasks = (int)Long(HardCases.One(prompt, @"Schedule (\d+) tasks"));
            int slots = (int)Long(HardCases.One(prompt, @"time slots 1 to (\d+)"));
            List<Func<int[], int, bool>> rules = Lines(prompt, "^- (.*)$").Select(Rule).ToList();
            List<int[]> ret = new List<int[]>();
            Fill(new int[tasks], 1, slots, rules, ret);
            return ret;
        }

        private static void Fill(int[] at, int slot, int slots, List<Func<int[], int, bool>> rules, List<int[]> found)
        {
            List<int> left = Enumerable.Range(0, at.Length).Where(i => at[i] == 0).ToList();
            if (left.Count > (slots - slot + 1) * 2 || !rules.All(r => r(at, slot - 1))) return;
            if (slot > slots)
            {
                found.Add((int[])at.Clone());
                return;
            }
            Fill(at, slot + 1, slots, rules, found);
            for (int i = 0; i < left.Count; i++)
            {
                for (int k = i; k < left.Count; k++)
                {
                    at[left[i]] = slot;
                    at[left[k]] = slot;
                    Fill(at, slot + 1, slots, rules, found);
                    at[left[k]] = 0;
                    at[left[i]] = 0;
                }
            }
        }

        // Whether a rule can still be kept when the slots up to now are filled; a task that comes later has slot 0.
        private static Func<int[], int, bool> Rule(string rule)
        {
            string[]? g;
            Func<string, int> of = t => t[0] - 'A';
            if ((g = HardCases.Groups(rule, @"Task (\w) must be in an earlier slot than task (\w)\.")) != null)
            {
                int a = of(g[0]);
                int b = of(g[1]);
                return (at, now) => at[b] == 0 || (at[a] != 0 && at[a] < at[b]);
            }
            if ((g = HardCases.Groups(rule, @"Tasks (\w) and (\w) need the same person, so they cannot share a slot\.")) != null)
            {
                int a = of(g[0]);
                int b = of(g[1]);
                return (at, now) => at[a] == 0 || at[a] != at[b];
            }
            if ((g = HardCases.Groups(rule, @"Task (\w) cannot be in slot (\d+)\.")) != null)
            {
                int a = of(g[0]);
                long not = Long(g[1]);
                return (at, now) => at[a] != not;
            }
            g = HardCases.Groups(rule, @"Task (\w) must be exactly (\d+) slots later than task (\w)\.") ?? throw new InvalidOperationException("unknown rule: " + rule);
            int late = of(g[0]);
            int early = of(g[2]);
            long gap = Long(g[1]);
            return (at, now) => at[early] == 0 ? at[late] == 0 : at[late] == at[early] + gap || (at[late] == 0 && at[early] + gap > now);
        }

        private static List<string> Lines(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.Multiline, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
        }

        private static long Long(string text)
        {
            return Int64.Parse(text, CultureInfo.InvariantCulture);
        }
    }
}
