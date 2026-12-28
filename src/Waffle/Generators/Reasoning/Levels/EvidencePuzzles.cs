namespace Waffle.Generators.Reasoning.Levels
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
    /// The levels 2 to 5 of reasoning.evidence.follows: more facts, and more than one of the statements follows from them. What follows is
    /// worked out from all worlds that the facts allow.
    /// </summary>
    internal static class EvidencePuzzles
    {
        // Things that can hold, facts, and statements to judge.
        private static readonly int[][] _Rules = new int[][] { new int[] { 7, 6, 5 }, new int[] { 8, 9, 6 }, new int[] { 9, 11, 7 }, new int[] { 11, 14, 8 } };
        private static readonly int[][] _Groups = new int[][] { new int[] { 4, 3, 5 }, new int[] { 5, 5, 6 }, new int[] { 6, 7, 7 }, new int[] { 7, 9, 8 } };

        private static readonly string[][] _Events = new string[][]
        {
            new string[] { "the pump runs", "the pump does not run" }, new string[] { "the tank fills", "the tank does not fill" }, new string[] { "the valve opens", "the valve does not open" },
            new string[] { "the gauge turns green", "the gauge does not turn green" }, new string[] { "the bell rings", "the bell does not ring" }, new string[] { "the gate closes", "the gate does not close" },
            new string[] { "the fan starts", "the fan does not start" }, new string[] { "the lamp flashes", "the lamp does not flash" }, new string[] { "the belt moves", "the belt does not move" },
            new string[] { "the heater warms up", "the heater does not warm up" }, new string[] { "the printer prints", "the printer does not print" }, new string[] { "the crane turns", "the crane does not turn" }
        };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            bool groups = LevelKit.Turn(context, 2) == 0;
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                CaseInstance? c = groups ? Groups(context, level) : Rules(context, level);
                if (c != null) return c;
            }
            throw new InvalidOperationException("reasoning.evidence.follows: no suitable facts found.");
        }

        private static CaseInstance? Rules(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int[] size = _Rules[level - 2];
            string[][] e = random.Sample(_Events, size[0]).ToArray();
            int truth = random.Next(1 << size[0]);
            List<FactClause> facts = new List<FactClause>();
            HashSet<string> pairs = new HashSet<string>(StringComparer.Ordinal);
            while (facts.Count < size[1])
            {
                int[] p = random.Sample(Enumerable.Range(0, size[0]).ToList(), 3).Select(i => random.Next(3) == 0 ? ~i : i).ToArray();
                int kind = random.Next(level < 3 ? 2 : 5);
                FactClause f = kind == 0 ? new FactClause("If " + Say(e, p[0]) + ", " + Say(e, p[1]) + ".", ~p[0], p[1])
                    : kind == 1 ? new FactClause("If " + Say(e, p[0]) + " and " + Say(e, p[1]) + ", " + Say(e, p[2]) + ".", ~p[0], ~p[1], p[2])
                    : kind == 2 ? new FactClause("If " + Say(e, p[0]) + ", at least one of these two things is true: " + Say(e, p[1]) + "; " + Say(e, p[2]) + ".", ~p[0], p[1], p[2])
                    : kind == 3 ? new FactClause("At least one of these two things is true: " + Say(e, p[0]) + "; " + Say(e, p[1]) + ".", p[0], p[1])
                    : new FactClause("These two things are never both true: " + Say(e, p[0]) + "; " + Say(e, p[1]) + ".", ~p[0], ~p[1]);
                string about = String.Join(",", p.Take(kind == 1 || kind == 2 ? 3 : 2).Select(x => Math.Max(x, ~x)).OrderBy(x => x));
                if (f.Holds(truth) && pairs.Add(about)) facts.Add(f);
            }
            if (pairs.SelectMany(p => p.Split(',')).Distinct().Count() < size[0]) return null;
            List<int> given = random.Sample(Enumerable.Range(0, size[0]).ToList(), level < 4 ? 1 : 2).Select(i => FactClause.True(i, truth) ? i : ~i).ToList();
            List<int> worlds = Enumerable.Range(0, 1 << size[0]).Where(w => given.All(g => FactClause.True(g, w)) && facts.All(f => f.Holds(w))).ToList();
            List<int> all = Enumerable.Range(0, size[0]).Where(i => !given.Contains(i) && !given.Contains(~i)).SelectMany(i => new int[] { i, ~i }).ToList();
            List<int> follow = all.Where(p => worlds.All(w => FactClause.True(p, w))).ToList();
            List<int> open = all.Where(p => !follow.Contains(p) && !follow.Contains(~p)).ToList();
            // How far one gets by using one rule after another, and what needs two cases to be looked at.
            List<int> direct = new List<int>(given);
            int rounds = 0;
            while (true)
            {
                List<int> more = facts.Select(f => f.Left(direct.ToArray())).Where(l => l.Length == 1).Select(l => l[0]).Distinct().ToList();
                if (more.Count < 1) break;
                direct.AddRange(more);
                rounds++;
            }
            List<int> deep = follow.Where(p => !direct.Contains(p)).ToList();
            if (rounds < Math.Min(level - 1, 3) || (level > 3 && deep.Count < 1) || open.Count < 4) return null;
            int right = random.Range(2, size[2] - 3);
            if (follow.Count < right) return null;
            List<int> chosen = random.Sample(follow, right);
            if (level > 3 && !chosen.Any(deep.Contains)) chosen[0] = random.Pick(deep);
            if (chosen.Distinct().Count() < right) return null;
            List<int> wrong = random.Shuffle(open.Concat(follow.Where(p => !chosen.Contains(p)).Select(p => ~p)));
            // Of two opposite statements only one is offered.
            wrong = wrong.Where((p, i) => !wrong.Take(i).Contains(~p)).Take(size[2] - right).ToList();
            if (wrong.Count < size[2] - right || wrong.Count(open.Contains) < 2) return null;
            string intro = "These rules about a factory are true on every day:\n\n" + String.Join("\n", facts.Select(f => "- " + f.Text)) + "\n\nToday this is known: " + String.Join("; ", given.Select(g => Say(e, g))) + ".";
            return Make(context, level, intro, chosen.Select(p => Say(e, p)).ToList(), wrong.Select(p => Say(e, p)).ToList(), "conditionals", facts.Count);
        }

        private static CaseInstance? Groups(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int[] size = _Groups[level - 2];
            string[] r = random.Sample(EvidenceGenerator.Roles, size[0]).ToArray();
            string[] who = random.Sample(WordBank.Names, 2).ToArray();
            List<FactClause> facts = new List<FactClause>();
            HashSet<string> pairs = new HashSet<string>(StringComparer.Ordinal);
            while (facts.Count < size[1])
            {
                List<int> p = random.Sample(Enumerable.Range(0, size[0]).ToList(), 3);
                int kind = random.Next(level < 3 ? 3 : 5);
                if (!pairs.Add(Math.Min(p[0], p[1]) + "," + Math.Max(p[0], p[1]))) continue;
                facts.Add(kind < 2 ? new FactClause("Every " + r[p[0]] + " is also " + A(r[p[1]]) + ".", ~p[0], p[1])
                    : kind == 2 ? new FactClause("No " + r[p[0]] + " is " + A(r[p[1]]) + ".", ~p[0], ~p[1])
                    : kind == 3 ? new FactClause("Every " + r[p[0]] + " who is not " + A(r[p[1]]) + " is " + A(r[p[2]]) + ".", ~p[0], p[1], p[2])
                    : new FactClause("Nobody is " + A(r[p[0]]) + ", " + A(r[p[1]]) + " and " + A(r[p[2]]) + " at once.", ~p[0], ~p[1], ~p[2]));
            }
            // A kind of person is a set of roles.
            List<int> kinds = Enumerable.Range(0, 1 << size[0]).Where(k => facts.All(f => f.Holds(k))).ToList();
            if (Enumerable.Range(0, size[0]).Any(i => !kinds.Any(k => FactClause.True(i, k)))) return null;
            // Everyone we know to exist, with the kinds that they can be.
            List<List<int>> known = new List<List<int>>();
            List<string> told = new List<string>();
            List<string> stated = new List<string>();
            foreach (string name in who)
            {
                List<int> two = random.Sample(Enumerable.Range(0, size[0]).ToList(), 2);
                int second = random.Next(2) == 0 ? two[1] : ~two[1];
                known.Add(kinds.Where(k => FactClause.True(two[0], k) && FactClause.True(second, k)).ToList());
                stated.Add(name + " is " + A(r[two[0]]));
                stated.Add(name + " is " + (second < 0 ? "not " : "") + A(r[two[1]]));
                told.Add(name + " is " + A(r[two[0]]) + " and " + (second < 0 ? "not " : "") + A(r[two[1]]) + ".");
            }
            for (int i = 0; i < level - 1; i++)
            {
                List<int> two = random.Sample(Enumerable.Range(0, size[0]).ToList(), 2);
                int second = random.Next(2) == 0 ? two[1] : ~two[1];
                known.Add(kinds.Where(k => FactClause.True(two[0], k) && FactClause.True(second, k)).ToList());
                string s = Some(r, two[0], second);
                if (stated.Contains(s)) return null;
                stated.Add(s);
                told.Add(s + ".");
            }
            // Every role is in a fact, so that no statement is about something new.
            if (known.Any(k => k.Count < 1) || r.Any(x => !facts.Select(f => f.Text).Concat(told).Any(t => t.Contains(x, StringComparison.Ordinal)))) return null;
            List<string> yes = new List<string>();
            List<string> no = new List<string>();
            for (int a = 0; a < size[0]; a++)
            {
                for (int n = 0; n < who.Length; n++)
                {
                    Judge(yes, no, who[n] + " is " + A(r[a]), known[n].All(k => FactClause.True(a, k)));
                    Judge(yes, no, who[n] + " is not " + A(r[a]), known[n].All(k => !FactClause.True(a, k)));
                }
                for (int b = 0; b < size[0]; b++)
                {
                    if (a == b) continue;
                    Judge(yes, no, "Every " + r[a] + " is also " + A(r[b]), kinds.All(k => !FactClause.True(a, k) || FactClause.True(b, k)));
                    if (a < b) Judge(yes, no, "No " + r[a] + " is " + A(r[b]), kinds.All(k => !FactClause.True(a, k) || !FactClause.True(b, k)));
                    if (a < b) Judge(yes, no, Some(r, a, b), known.Any(w => w.All(k => FactClause.True(a, k) && FactClause.True(b, k))));
                    Judge(yes, no, Some(r, a, ~b), known.Any(w => w.All(k => FactClause.True(a, k) && !FactClause.True(b, k))));
                }
            }
            HashSet<string> plain = facts.Select(f => f.Text.TrimEnd('.')).Concat(stated).ToHashSet(StringComparer.Ordinal);
            yes = yes.Where(s => !plain.Contains(s) && !Mirrored(s, plain)).ToList();
            int right = random.Range(2, size[2] - 3);
            if (yes.Count < right + 1) return null;
            // Statements of all three kinds, so that the form does not tell which ones follow.
            List<string> chosen = random.Sample(yes, right);
            List<string> wrong = random.Sample(no, size[2] - right);
            if (chosen.Concat(wrong).Select(s => s.Split(' ')[0]).Distinct().Count() < 3 || !chosen.Any(s => s.Split(' ')[0] != chosen[0].Split(' ')[0])) return null;
            string intro = "These facts are about the people of one town. \"At least one\" means one or more. A fact with \"every\", \"no\" or \"nobody\" does not say that there is anybody it applies to.\n\n" + String.Join("\n", random.Shuffle(facts.Select(f => f.Text).Concat(told)).Select(f => "- " + f));
            return Make(context, level, intro, chosen, wrong, "categories", facts.Count + told.Count);
        }

        private static CaseInstance Make(GeneratorContext context, int level, string intro, List<string> right, List<string> wrong, string schema, int facts)
        {
            List<string> all = context.Random.Shuffle(right.Concat(wrong));
            List<string> letters = all.Select((s, i) => ((char)('A' + i)).ToString()).ToList();
            string key = String.Join(",", letters.Where((l, i) => right.Contains(all[i])));
            StringBuilder sb = new StringBuilder(intro).Append("\n\nWhich of these statements follow necessarily from the facts alone? More than one does, and not all do.\n\n");
            for (int i = 0; i < all.Count; i++) sb.Append(letters[i]).Append(". ").Append(Char.ToUpperInvariant(all[i][0])).Append(all[i].AsSpan(1)).Append(".\n");
            sb.Append("\nExplain briefly, then give the letters of all statements that follow on a final line in the form ANSWER: <letter>, <letter>, ...");
            CaseInstance ret = LevelKit.Answered(context, level, sb.ToString(), "The others can be false while all facts are true.\nANSWER: " + key.Replace(",", ", ", StringComparison.Ordinal), "set", key, String.Join(",", letters));
            ret.Parameters["schema"] = schema;
            ret.Parameters["facts"] = CaseKit.I(facts);
            return ret;
        }

        // The other way round, "no pilot is a baker" says the same.
        private static bool Mirrored(string statement, HashSet<string> plain)
        {
            foreach (string head in new string[] { "No ", "At least one " })
            {
                string[] parts = statement.StartsWith(head, StringComparison.Ordinal) ? statement.Substring(head.Length).Split(head == "No " ? " is " : " is also ") : Array.Empty<string>();
                if (parts.Length != 2) continue;
                string other = parts[1].Substring(parts[1].IndexOf(' ') + 1);
                if (plain.Contains(head + other + (head == "No " ? " is " : " is also ") + A(parts[0]))) return true;
            }
            return false;
        }

        private static void Judge(List<string> yes, List<string> no, string statement, bool follows)
        {
            (follows ? yes : no).Add(statement);
        }

        private static string Some(string[] roles, int a, int b)
        {
            return "At least one " + roles[a] + " is " + (b < 0 ? "not " + A(roles[~b]) : "also " + A(roles[b]));
        }

        private static string Say(string[][] events, int part)
        {
            return part >= 0 ? events[part][0] : events[~part][1];
        }

        private static string A(string role)
        {
            return ("aeiou".Contains(role[0], StringComparison.Ordinal) ? "an " : "a ") + role;
        }
    }
}
