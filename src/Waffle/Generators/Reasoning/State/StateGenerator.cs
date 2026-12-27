namespace Waffle.Generators.Reasoning.State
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
    /// reasoning.state.procedure: a numbered list of operations on a queue, on piles, on numbers of tokens or on who may
    /// open a door, and a question about the end. The generator carries out the operations. Levels 1 to 5 have 6, 12, 20,
    /// 32 and 48 of them, on more things, and from level 3 on some depend on the state.
    /// </summary>
    public class StateGenerator : ICaseGenerator
    {
        private static readonly int[] _Steps = new int[] { 6, 12, 20, 32, 48 };
        private static readonly string[] _Things = new string[] { "coin", "lamp", "brush", "stone", "ribbon", "clock", "spoon", "mask", "globe", "drum", "kite", "vase", "whistle", "ladle", "compass", "magnet", "dice", "bell", "marble", "locket" };
        private static readonly string[] _Teams = new string[] { "Alpha", "Bravo", "Delta", "Sigma", "Omega" };
        private static readonly string[] _Doors = new string[] { "archive", "cellar", "garage", "studio" };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningState"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Steps.Length);
            int kind = LevelKit.Turn(context, 4);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                StateProblem? p = kind == 0 ? Queue(context.Random, level) : kind == 1 ? Piles(context.Random, level) : kind == 2 ? Tokens(context.Random, level) : Access(context.Random, level);
                if (p == null) continue;
                string form = p.Kind == "number" ? "number on a final line in the form ANSWER: <number>." : "answer on a final line in the form ANSWER: <first>, <second>, ...";
                CaseInstance c = LevelKit.Answered(context, level, p.Text + " Work it out, then give the " + form, "ANSWER: " + p.Expected.Replace(",", ", ", StringComparison.Ordinal), p.Kind, p.Expected, p.Options);
                c.Parameters["scenario"] = new string[] { "queue", "piles", "tokens", "access" }[kind];
                c.Parameters["steps"] = CaseKit.I(_Steps[level - 1]);
                CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + p.Slip);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.state.procedure: no list of operations found.");
        }

        private static string Numbered(List<string> steps)
        {
            StringBuilder sb = new StringBuilder("\n\n");
            for (int i = 0; i < steps.Count; i++) sb.Append(i + 1).Append(". ").Append(steps[i]).Append('\n');
            return sb.Append('\n').ToString();
        }

        private static StateProblem? Queue(SeededRandom random, int level)
        {
            List<string> line = random.Sample(WordBank.Names, 4 + level);
            string text = "These people stand in a queue, from front to back: " + String.Join(", ", line) + ". Then this happens, in this order:";
            string options = String.Join(",", line.OrderBy(n => n, StringComparer.Ordinal));
            List<string> steps = new List<string>();
            List<string> before = line;
            while (steps.Count < _Steps[level - 1])
            {
                before = new List<string>(line);
                List<string> two = random.Sample(line, 2);
                int a = line.IndexOf(two[0]);
                int b = line.IndexOf(two[1]);
                switch (random.Next(level < 3 ? 4 : 6))
                {
                    case 0:
                        steps.Add(two[0] + " and " + two[1] + " swap places.");
                        Swap(line, a, b);
                        break;
                    case 1:
                        steps.Add("The person at the front goes to the back of the queue.");
                        line.Add(line[0]);
                        line.RemoveAt(0);
                        break;
                    case 2:
                        steps.Add(two[0] + " leaves their place and stands directly behind " + two[1] + ".");
                        line.Remove(two[0]);
                        line.Insert(line.IndexOf(two[1]) + 1, two[0]);
                        break;
                    case 3:
                        steps.Add("The first three people reverse their order.");
                        line.Reverse(0, 3);
                        break;
                    case 4:
                        steps.Add("If " + two[0] + " stands anywhere ahead of " + two[1] + ", the two swap places. Otherwise nothing happens.");
                        if (a < b) Swap(line, a, b);
                        break;
                    default:
                        steps.Add("The last person in the queue moves to the position directly behind the person at the front.");
                        line.Insert(1, line[^1]);
                        line.RemoveAt(line.Count - 1);
                        break;
                }
            }
            if (before.SequenceEqual(line)) return null;
            return new StateProblem(text + Numbered(steps) + "What is the order of the queue now, from front to back?", "sequence", String.Join(",", line), String.Join(", ", before), options);
        }

        private static void Swap(List<string> line, int a, int b)
        {
            string kept = line[a];
            line[a] = line[b];
            line[b] = kept;
        }

        private static StateProblem? Piles(SeededRandom random, int level)
        {
            string[] names = new string[] { "red", "blue", "green", "yellow" }.Take(level < 3 ? 3 : 4).ToArray();
            List<string> things = random.Sample(_Things, _Things.Length);
            string options = String.Join(",", things.OrderBy(t => t, StringComparer.Ordinal));
            Dictionary<string, List<string>> piles = names.ToDictionary(n => n, n => new List<string>());
            int used = 0;
            foreach (string n in names)
                for (int i = 0; i < 2 + level / 2; i++) piles[n].Add(things[used++]);
            StringBuilder sb = new StringBuilder("There are ").Append(names.Length == 3 ? "three" : "four").Append(" piles of things. From bottom to top they hold:\n\n");
            foreach (string n in names) sb.Append("- ").Append(n).Append(" pile: ").Append(String.Join(", ", piles[n])).Append('\n');
            sb.Append("\nThen this happens, in this order:");
            List<string> steps = new List<string>();
            Dictionary<string, List<string>> before = piles;
            while (steps.Count < _Steps[level - 1])
            {
                before = piles.ToDictionary(p => p.Key, p => new List<string>(p.Value));
                List<string> two = random.Sample(names, 2);
                List<string> from = piles[two[0]];
                List<string> to = piles[two[1]];
                switch (random.Next(level < 3 ? 5 : 7))
                {
                    case 0:
                    case 1:
                        if (from.Count < 1) continue;
                        steps.Add("The top thing of the " + two[0] + " pile is put on top of the " + two[1] + " pile.");
                        to.Add(from[^1]);
                        from.RemoveAt(from.Count - 1);
                        break;
                    case 2:
                        if (from.Count < 2) continue;
                        steps.Add("The top two things of the " + two[0] + " pile are lifted together and put on the " + two[1] + " pile without changing their order.");
                        to.AddRange(from.GetRange(from.Count - 2, 2));
                        from.RemoveRange(from.Count - 2, 2);
                        break;
                    case 3:
                        if (from.Count < 3) continue;
                        steps.Add("The " + two[0] + " pile is turned upside down.");
                        from.Reverse();
                        break;
                    case 4:
                        if (used >= things.Count) continue;
                        steps.Add("A new thing, a " + things[used] + ", is put on top of the " + two[0] + " pile.");
                        from.Add(things[used++]);
                        break;
                    case 5:
                        if (from.Count < 1 || to.Count < 1) continue;
                        steps.Add("If the " + two[0] + " pile has more things than the " + two[1] + " pile, its top thing is put on top of the " + two[1] + " pile. Otherwise nothing happens.");
                        if (from.Count <= to.Count) break;
                        to.Add(from[^1]);
                        from.RemoveAt(from.Count - 1);
                        break;
                    default:
                        if (from.Count < 2) continue;
                        steps.Add("The bottom thing of the " + two[0] + " pile is pulled out and put on top of the " + two[1] + " pile.");
                        to.Add(from[0]);
                        from.RemoveAt(0);
                        break;
                }
            }
            List<string> asked = names.Where(n => piles[n].Count >= 3 && !before[n].SequenceEqual(piles[n])).ToList();
            if (asked.Count < 1) return null;
            string pile = asked[0];
            string slip = before[pile].Count > 0 ? String.Join(", ", before[pile]) : things[0];
            return new StateProblem(sb + Numbered(steps) + "What does the " + pile + " pile hold now, from bottom to top?", "sequence", String.Join(",", piles[pile]), slip, options);
        }

        private static StateProblem? Tokens(SeededRandom random, int level)
        {
            List<string> people = random.Sample(WordBank.Names, level < 3 ? 3 : level < 5 ? 4 : 5);
            Dictionary<string, int> has = people.ToDictionary(p => p, p => random.Range(12, 40));
            string text = "At the start " + CaseKit.Series(people.Select(p => p + " has " + has[p] + " tokens").ToList()) + ". Then this happens, in this order:";
            List<string> steps = new List<string>();
            Dictionary<string, int> before = has;
            while (steps.Count < _Steps[level - 1])
            {
                Dictionary<string, int> kept = new Dictionary<string, int>(has);
                List<string> two = random.Sample(people, 2);
                string a = two[0];
                string b = two[1];
                int n = random.Range(2, 9);
                switch (random.Next(level < 3 ? 4 : 6))
                {
                    case 0:
                    case 1:
                        if (has[a] < n) continue;
                        steps.Add(a + " gives " + b + " " + n + " tokens.");
                        has[a] -= n;
                        has[b] += n;
                        break;
                    case 2:
                        if (has[a] < 4 || has[a] % 2 != 0) continue;
                        steps.Add(a + " gives half of their tokens to " + b + ".");
                        has[b] += has[a] / 2;
                        has[a] /= 2;
                        break;
                    case 3:
                        if (has[a] > 60) continue;
                        steps.Add(a + " finds " + n + " more tokens.");
                        has[a] += n;
                        break;
                    case 4:
                        if (has[a] < n || has[b] < n || has[a] == has[b]) continue;
                        steps.Add("If " + a + " has more tokens than " + b + " now, " + a + " gives " + b + " " + n + " tokens. Otherwise " + b + " gives " + a + " " + n + " tokens.");
                        int sign = has[a] > has[b] ? 1 : -1;
                        has[a] -= sign * n;
                        has[b] += sign * n;
                        break;
                    default:
                        if (has[a] == has[b]) continue;
                        steps.Add(a + " and " + b + " trade all their tokens with each other.");
                        int all = has[a];
                        has[a] = has[b];
                        has[b] = all;
                        break;
                }
                before = kept;
            }
            string asked = people.FirstOrDefault(p => before[p] != has[p]) ?? people[0];
            return new StateProblem(text + Numbered(steps) + "How many tokens does " + asked + " have now?", "number", CaseKit.I(has[asked]), CaseKit.I(before[asked]), null);
        }

        private static StateProblem? Access(SeededRandom random, int level)
        {
            List<string> people = random.Sample(WordBank.Names, 4 + level / 2 + level / 4);
            string[] teams = _Teams.Take(level < 3 ? 3 : level < 5 ? 4 : 5).ToArray();
            string[] doors = _Doors.Take(level < 3 ? 2 : level < 5 ? 3 : 4).ToArray();
            Dictionary<string, HashSet<string>> members = teams.ToDictionary(t => t, t => random.Sample(people, 2).ToHashSet(StringComparer.Ordinal));
            Dictionary<string, HashSet<string>> keys = teams.ToDictionary(t => t, t => random.Sample(doors, 1).ToHashSet(StringComparer.Ordinal));
            HashSet<string> suspended = new HashSet<string>(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder("A person can open a door when at least one team that they belong to holds the key of that door, and they are not suspended. A person can belong to several teams, and several teams can hold a key of the same door.\n\nAt the start nobody is suspended.\n");
            foreach (string t in teams) sb.Append("- Team ").Append(t).Append(": members ").Append(String.Join(" and ", members[t])).Append("; holds the key of the ").Append(keys[t].First()).Append('\n');
            sb.Append("\nThen this happens, in this order:");
            List<string> steps = new List<string>();
            Dictionary<string, List<string>> before = new Dictionary<string, List<string>>();
            while (steps.Count < _Steps[level - 1])
            {
                Dictionary<string, List<string>> open = doors.ToDictionary(d => d, d => Allowed(people, teams, members, keys, suspended, d));
                string p = random.Pick(people);
                List<string> two = random.Sample(teams, 2);
                string d = random.Pick(doors);
                switch (random.Next(level < 3 ? 6 : 8))
                {
                    case 0:
                        if (!members[two[0]].Add(p)) continue;
                        steps.Add(p + " joins team " + two[0] + ".");
                        break;
                    case 1:
                        if (!members[two[0]].Remove(p)) continue;
                        steps.Add(p + " leaves team " + two[0] + ".");
                        break;
                    case 2:
                        if (!keys[two[0]].Add(d)) continue;
                        steps.Add("Team " + two[0] + " gets a key of the " + d + ".");
                        break;
                    case 3:
                        if (!keys[two[0]].Remove(d)) continue;
                        steps.Add("Team " + two[0] + " gives back its key of the " + d + ".");
                        break;
                    case 4:
                        if (suspended.Count > people.Count / 3 || !suspended.Add(p)) continue;
                        steps.Add(p + " is suspended.");
                        break;
                    case 5:
                        if (!suspended.Remove(p)) continue;
                        steps.Add("The suspension of " + p + " ends.");
                        break;
                    case 6:
                        if (keys[two[0]].SetEquals(keys[two[1]])) continue;
                        steps.Add("Teams " + two[0] + " and " + two[1] + " exchange all the keys they hold.");
                        HashSet<string> held = keys[two[0]];
                        keys[two[0]] = keys[two[1]];
                        keys[two[1]] = held;
                        break;
                    default:
                        if (random.Next(3) > 0 || members[two[0]].Count < 1 || members[two[0]].IsSubsetOf(members[two[1]])) continue;
                        steps.Add("Everyone who is in team " + two[0] + " now also joins team " + two[1] + ".");
                        members[two[1]].UnionWith(members[two[0]]);
                        break;
                }
                before = open;
            }
            // Ask about a door that the last step touched, open to some people and not to all.
            foreach (string d in doors)
            {
                List<string> now = Allowed(people, teams, members, keys, suspended, d);
                if (now.Count < 2 || now.Count >= people.Count || before[d].Count < 1 || before[d].SequenceEqual(now)) continue;
                return new StateProblem(sb + Numbered(steps) + "Who can open the " + d + " now? Name all of them.", "set", String.Join(",", now), String.Join(", ", before[d]), String.Join(",", people.OrderBy(n => n, StringComparer.Ordinal)));
            }
            return null;
        }

        private static List<string> Allowed(List<string> people, string[] teams, Dictionary<string, HashSet<string>> members, Dictionary<string, HashSet<string>> keys, HashSet<string> suspended, string door)
        {
            return people.Where(p => !suspended.Contains(p) && teams.Any(t => members[t].Contains(p) && keys[t].Contains(door))).OrderBy(p => p, StringComparer.Ordinal).ToList();
        }
    }
}
