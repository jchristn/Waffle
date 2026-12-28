namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the questions about direct buses from the text alone.
    /// </summary>
    internal static class LinksReader
    {
        private static readonly string[] _Ignored = new string[] { "was planned, but it never ran", "was given up last year", "Somebody asked for a direct bus", "A walking path" };

        internal static string Solve(string prompt)
        {
            int end = prompt.IndexOf("The notes mention direct buses", StringComparison.Ordinal);
            HashSet<string> buses = Buses(prompt.Substring(0, end));
            string question = prompt.Substring(end);
            if (question.Contains("Somebody starts in", StringComparison.Ordinal)) return Walk(buses, question);
            string[] asked = HardCases.Groups(question, ".*Question: (?:which|from which) places (?:are|is) (?:\\w+ )?exactly (\\d+) direct buses away.*") ?? throw new InvalidOperationException("unknown question");
            int far = Int32.Parse(asked[0], CultureInfo.InvariantCulture);
            bool against = question.Contains("from which places is ", StringComparison.Ordinal);
            string home = HardCases.One(question, against ? "from which places is (\\w+) exactly" : "buses away from (\\w+)\\?");
            // Shorten the ways until nothing changes, bus by bus.
            Dictionary<string, int> near = new Dictionary<string, int>(StringComparer.Ordinal) { { home, 0 } };
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (string bus in buses)
                {
                    string[] ends = bus.Split('>');
                    string from = ends[against ? 1 : 0];
                    string to = ends[against ? 0 : 1];
                    if (!near.ContainsKey(from) || near.GetValueOrDefault(to, 1000) <= near[from] + 1) continue;
                    near[to] = near[from] + 1;
                    changed = true;
                }
            }
            return String.Join(", ", near.Where(p => p.Value == far).Select(p => p.Key).Order(StringComparer.Ordinal));
        }

        internal static HashSet<string> Buses(string notes)
        {
            HashSet<string> ret = new HashSet<string>(StringComparer.Ordinal);
            foreach (string s in Regex.Split(notes, @"(?<=\.)\s+", RegexOptions.CultureInvariant, HardCases.Timeout))
            {
                if (!Regex.IsMatch(s, "direct bus|walking path", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, HardCases.Timeout) || _Ignored.Any(i => s.Contains(i, StringComparison.Ordinal))) continue;
                string[]? g;
                if ((g = HardCases.Groups(s, "(?:A direct bus goes|Anyone in|One of the direct buses|From)(?: from)? (\\w+) (?:to|can take a direct bus to|ends in|there are direct buses to) ([\\w, ]+)\\.")) != null)
                    foreach (string to in g[1].Replace(" and ", ", ", StringComparison.Ordinal).Split(", ")) ret.Add(g[0] + ">" + to);
                else if ((g = HardCases.Groups(s, "(\\w+) can be reached from (\\w+) by direct bus\\.")) != null) ret.Add(g[1] + ">" + g[0]);
                else if ((g = HardCases.Groups(s, "Direct buses run between (\\w+) and (\\w+) in both directions\\.")) != null)
                {
                    ret.Add(g[0] + ">" + g[1]);
                    ret.Add(g[1] + ">" + g[0]);
                }
                else throw new InvalidOperationException("a sentence was not read: " + s);
            }
            return ret;
        }

        private static string Walk(HashSet<string> buses, string question)
        {
            string at = HardCases.One(question, "Somebody starts in (\\w+) and");
            int count = Int32.Parse(HardCases.One(question, "and takes (\\d+) direct buses"), CultureInfo.InvariantCulture);
            bool turns = question.Contains("last in the alphabet with every even one", StringComparison.Ordinal);
            string been = ">" + at + ">";
            for (int i = 1; i <= count; i++)
            {
                List<string> next = buses.Where(b => b.StartsWith(at + ">", StringComparison.Ordinal)).Select(b => b.Substring(at.Length + 1)).Where(p => !been.Contains(">" + p + ">", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
                at = turns && i % 2 == 0 ? next.Last() : next.First();
                been += at + ">";
            }
            return at;
        }
    }
}
