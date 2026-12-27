namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Follows the steps of a state question from its text alone, with other data structures than the generator.
    /// </summary>
    internal static class StateReader
    {
        internal static string Solve(string prompt)
        {
            string[] steps = prompt.Split("in this order:\n\n")[1].Split("\n\n")[0].Split('\n').Select(s => s.Substring(s.IndexOf(' ') + 1)).ToArray();
            string start = prompt.Split("Then this happens")[0];
            string question = prompt.Split("\n\n")[^1];
            return prompt.StartsWith("These people", StringComparison.Ordinal) ? Queue(start, steps) : prompt.StartsWith("There are", StringComparison.Ordinal) ? Piles(start, steps, question) : prompt.StartsWith("At the start", StringComparison.Ordinal) ? Tokens(start, steps, question) : Access(start, steps, question);
        }

        private static string[]? Fit(string text, string pattern)
        {
            return HardCases.Groups(text, pattern);
        }

        private static InvalidOperationException Unknown(string step)
        {
            return new InvalidOperationException("unknown step: " + step);
        }

        // Every person has a number; a smaller one is further ahead.
        private static string Queue(string start, string[] steps)
        {
            List<string> people = HardCases.One(start, "from front to back: (.*)\\. $").Split(", ").ToList();
            Dictionary<string, double> at = people.ToDictionary(p => p, p => (double)people.IndexOf(p), StringComparer.Ordinal);
            foreach (string s in steps)
            {
                List<string> line = at.OrderBy(p => p.Value).Select(p => p.Key).ToList();
                foreach (string p in people) at[p] = line.IndexOf(p);
                string[]? g;
                if ((g = Fit(s, "(\\w+) and (\\w+) swap places\\.")) != null || ((g = Fit(s, "If (\\w+) stands anywhere ahead of (\\w+), the two swap places\\. Otherwise nothing happens\\.")) != null))
                {
                    if (s.StartsWith("If", StringComparison.Ordinal) && at[g[0]] > at[g[1]]) continue;
                    double kept = at[g[0]];
                    at[g[0]] = at[g[1]];
                    at[g[1]] = kept;
                }
                else if (s == "The person at the front goes to the back of the queue.") at[line[0]] = 1000;
                else if ((g = Fit(s, "(\\w+) leaves their place and stands directly behind (\\w+)\\.")) != null) at[g[0]] = at[g[1]] + 0.5;
                else if (s == "The first three people reverse their order.") at = at.ToDictionary(p => p.Key, p => p.Value < 3 ? 2 - p.Value : p.Value);
                else if (s == "The last person in the queue moves to the position directly behind the person at the front.") at[line[^1]] = 0.5;
                else throw Unknown(s);
            }
            return String.Join(", ", at.OrderBy(p => p.Value).Select(p => p.Key));
        }

        // Every pile is a text of words, bottom first.
        private static string Piles(string start, string[] steps, string question)
        {
            Dictionary<string, string> piles = start.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).ToDictionary(l => HardCases.One(l, "^- (\\w+) pile"), l => l.Split(": ")[1].Replace(",", "", StringComparison.Ordinal), StringComparer.Ordinal);
            string Top(string pile, int count)
            {
                string[] things = piles[pile].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                piles[pile] = String.Join(" ", things.SkipLast(count));
                return String.Join(" ", things.TakeLast(count));
            }
            void Put(string pile, string things)
            {
                piles[pile] = (piles[pile] + " " + things).Trim();
            }
            foreach (string s in steps)
            {
                string[]? g;
                if ((g = Fit(s, "The top thing of the (\\w+) pile is put on top of the (\\w+) pile\\.")) != null) Put(g[1], Top(g[0], 1));
                else if ((g = Fit(s, "The top two things of the (\\w+) pile are lifted together and put on the (\\w+) pile without changing their order\\.")) != null) Put(g[1], Top(g[0], 2));
                else if ((g = Fit(s, "The (\\w+) pile is turned upside down\\.")) != null) piles[g[0]] = String.Join(" ", Enumerable.Reverse(piles[g[0]].Split(' ')));
                else if ((g = Fit(s, "A new thing, an? (\\w+), is put on top of the (\\w+) pile\\.")) != null) Put(g[1], g[0]);
                else if ((g = Fit(s, "If the (\\w+) pile has more things than the (\\w+) pile, its top thing is put on top of the \\2 pile\\. Otherwise nothing happens\\.")) != null)
                {
                    if (piles[g[0]].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > piles[g[1]].Split(' ', StringSplitOptions.RemoveEmptyEntries).Length) Put(g[1], Top(g[0], 1));
                }
                else if ((g = Fit(s, "The bottom thing of the (\\w+) pile is pulled out and put on top of the (\\w+) pile\\.")) != null)
                {
                    string[] things = piles[g[0]].Split(' ');
                    piles[g[0]] = String.Join(" ", things.Skip(1));
                    Put(g[1], things[0]);
                }
                else throw Unknown(s);
            }
            return piles[HardCases.One(question, "What does the (\\w+) pile")].Replace(" ", ", ", StringComparison.Ordinal);
        }

        private static string Tokens(string start, string[] steps, string question)
        {
            Dictionary<string, long> has = System.Text.RegularExpressions.Regex.Matches(start, @"(\w+) has (\d+) tokens", System.Text.RegularExpressions.RegexOptions.CultureInvariant, HardCases.Timeout).ToDictionary(m => m.Groups[1].Value, m => HardCases.Numbers(m.Groups[2].Value)[0], StringComparer.Ordinal);
            foreach (string s in steps)
            {
                List<long> n = HardCases.Numbers(s);
                string[]? g;
                if ((g = Fit(s, "(\\w+) gives (\\w+) \\d+ tokens\\.")) != null) Move(has, g[0], g[1], n[0]);
                else if ((g = Fit(s, "(\\w+) gives half of their tokens to (\\w+)\\.")) != null) Move(has, g[0], g[1], has[g[0]] % 2 == 0 ? has[g[0]] / 2 : throw Unknown("half of an odd number"));
                else if ((g = Fit(s, "(\\w+) finds \\d+ more tokens\\.")) != null) has[g[0]] += n[0];
                else if ((g = Fit(s, "If (\\w+) has more tokens than (\\w+) now, \\1 gives \\2 \\d+ tokens\\. Otherwise \\2 gives \\1 \\d+ tokens\\.")) != null) Move(has, has[g[0]] > has[g[1]] ? g[0] : g[1], has[g[0]] > has[g[1]] ? g[1] : g[0], n[0]);
                else if ((g = Fit(s, "(\\w+) and (\\w+) trade all their tokens with each other\\.")) != null) Move(has, g[0], g[1], has[g[0]] - has[g[1]]);
                else throw Unknown(s);
                if (has.Values.Any(v => v < 0)) throw Unknown("nobody can give more than they have: " + s);
            }
            return has[HardCases.One(question, "How many tokens does (\\w+) have")].ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void Move(Dictionary<string, long> has, string from, string to, long count)
        {
            has[from] -= count;
            has[to] += count;
        }

        // Facts as texts: "person team", "team door" and suspended people.
        private static string Access(string start, string[] steps, string question)
        {
            HashSet<string> member = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> key = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> suspended = new HashSet<string>(StringComparer.Ordinal);
            foreach (string l in start.Split('\n').Where(l => l.StartsWith("- Team", StringComparison.Ordinal)))
            {
                string[] g = HardCases.Groups(l, "- Team (\\w+): members (\\w+) and (\\w+); holds the key of the (.+)")!;
                member.Add(g[1] + " " + g[0]);
                member.Add(g[2] + " " + g[0]);
                key.Add(g[0] + " " + g[3]);
            }
            foreach (string s in steps)
            {
                string[]? g;
                if ((g = Fit(s, "(\\w+) joins team (\\w+)\\.")) != null) member.Add(g[0] + " " + g[1]);
                else if ((g = Fit(s, "(\\w+) leaves team (\\w+)\\.")) != null) member.Remove(g[0] + " " + g[1]);
                else if ((g = Fit(s, "Team (\\w+) gets a key of the (.+)\\.")) != null) key.Add(g[0] + " " + g[1]);
                else if ((g = Fit(s, "Team (\\w+) gives back its key of the (.+)\\.")) != null) key.Remove(g[0] + " " + g[1]);
                else if ((g = Fit(s, "(\\w+) is suspended\\.")) != null) suspended.Add(g[0]);
                else if ((g = Fit(s, "The suspension of (\\w+) ends\\.")) != null) suspended.Remove(g[0]);
                else if ((g = Fit(s, "Teams (\\w+) and (\\w+) exchange all the keys they hold\\.")) != null) key = key.Select(k => k.Split(' ')[0] == g[0] ? g[1] + k.Substring(g[0].Length) : k.Split(' ')[0] == g[1] ? g[0] + k.Substring(g[1].Length) : k).ToHashSet(StringComparer.Ordinal);
                else if ((g = Fit(s, "Everyone who is in team (\\w+) now also joins team (\\w+)\\.")) != null) member.UnionWith(member.Where(m => m.Split(' ')[1] == g[0]).Select(m => m.Split(' ')[0] + " " + g[1]).ToList());
                else throw Unknown(s);
            }
            string door = HardCases.One(question, "Who can open the (.+) now\\?");
            return String.Join(", ", member.Where(m => key.Contains(m.Split(' ')[1] + " " + door)).Select(m => m.Split(' ')[0]).Where(p => !suspended.Contains(p)).Distinct().OrderBy(p => p, StringComparer.Ordinal));
        }
    }
}
