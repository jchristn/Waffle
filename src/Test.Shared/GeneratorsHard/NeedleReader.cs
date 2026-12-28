namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Answers the higher levels of the older context templates from their prompts alone.
    /// </summary>
    internal static class NeedleReader
    {
        internal static string Stock(string prompt)
        {
            Dictionary<string, long> holds = new Dictionary<string, long>(StringComparer.Ordinal);
            List<Match> open = Find(prompt, @"The (\w+) warehouse holds (\d+) crates(?: (more|fewer) than the (\w+) warehouse)?\.");
            int all = open.Count;
            while (open.Count > 0)
            {
                Match m = open.First(o => !o.Groups[3].Success || holds.ContainsKey(o.Groups[4].Value));
                long n = Int64.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                holds.Add(m.Groups[1].Value, !m.Groups[3].Success ? n : holds[m.Groups[4].Value] + (m.Groups[3].Value == "more" ? n : -n));
                open.Remove(m);
            }
            List<string> bases = Find(prompt, @"than the (\w+) warehouse\.").Select(m => m.Groups[1].Value).ToList();
            foreach (Match m in Find(prompt, @"The (\w+) warehouse was counted again: it holds (\d+) crates, not (\d+)\."))
            {
                if (holds[m.Groups[1].Value].ToString(CultureInfo.InvariantCulture) != m.Groups[3].Value) throw new InvalidOperationException("the new count does not fit: " + m.Value);
                // It would be open whether the old or the new count is meant.
                if (bases.Contains(m.Groups[1].Value)) throw new InvalidOperationException("another warehouse builds on a changed count: " + m.Value);
                holds[m.Groups[1].Value] = Int64.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            }
            foreach (Match m in Find(prompt, @"The (\w+) warehouse was closed"))
            {
                if (bases.Contains(m.Groups[1].Value)) throw new InvalidOperationException("another warehouse builds on a closed one: " + m.Value);
                holds[m.Groups[1].Value] = 0;
            }
            if (HardCases.One(prompt, @"do all (\d+) warehouses hold") != all.ToString(CultureInfo.InvariantCulture)) throw new InvalidOperationException("the number of warehouses is wrong");
            return holds.Values.Sum().ToString(CultureInfo.InvariantCulture);
        }

        // Goes back in time from the day that is asked for.
        internal static string Vault(string prompt)
        {
            const string day = @"(\w+ \d+, \d+)";
            HashSet<string> never = Find(prompt, @"The change of the code for the (\w+) vault on " + day + " was only planned; it was never made").Select(m => m.Groups[1].Value + m.Groups[2].Value).ToHashSet(StringComparer.Ordinal);
            List<string[]> changes = Find(prompt, "On " + day + @" the access code for the (\w+) vault was changed to (\w+)\.").Where(m => !never.Contains(m.Groups[2].Value + m.Groups[1].Value)).Select(m => new string[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, "" }).ToList();
            changes.AddRange(Find(prompt, "On " + day + @" the (\w+) vault got the code that the (\w+) vault had on that day\.").Select(m => new string[] { m.Groups[1].Value, m.Groups[2].Value, "", m.Groups[3].Value }));
            Match asked = Find(prompt, @"which access code did the (\w+) vault have on " + day).Single();
            string vault = asked.Groups[1].Value;
            DateTime at = Day(asked.Groups[2].Value);
            while (true)
            {
                string[] last = changes.Where(c => c[1] == vault && Day(c[0]) <= at).OrderBy(c => Day(c[0])).Last();
                if (last[2].Length > 0) return last[2];
                vault = last[3];
                at = Day(last[0]);
            }
        }

        internal static string Doors(string prompt)
        {
            List<string[]> list = HardCases.One(prompt, "instead: (.*?)\\.").Split(", ").Select(p => p.Split(" = ")).ToList();
            List<string> ret = new List<string>();
            foreach (string room in HardCases.One(prompt, "of these meeting rooms: (.*?)\\?").Replace(" and ", ", ", StringComparison.Ordinal).Split(", "))
            {
                List<Match> painted = Find(prompt, "The " + room + @" meeting room door was painted (?:again, this time )?(\w+)\.");
                if (painted.Count > 2 || (painted.Count == 2) != painted[^1].Value.Contains("again", StringComparison.Ordinal)) throw new InvalidOperationException("the " + room + " door is not clear");
                int place = list.FindIndex(p => p[0] == painted[^1].Groups[1].Value);
                if (prompt.Contains("The " + room + " meeting room door is made of metal.", StringComparison.Ordinal)) place = (place + 1) % list.Count;
                ret.Add(prompt.Contains("The " + room + " meeting room door is locked for good.", StringComparison.Ordinal) ? "closed" : list[place][1]);
            }
            return String.Join(", ", ret);
        }

        private static DateTime Day(string text)
        {
            return DateTime.ParseExact(text, "MMMM d, yyyy", CultureInfo.InvariantCulture);
        }

        private static List<Match> Find(string text, string pattern)
        {
            return Regex.Matches(text, pattern, RegexOptions.CultureInvariant, HardCases.Timeout).ToList();
        }
    }
}
