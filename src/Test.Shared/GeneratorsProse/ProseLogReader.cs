namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Reads the logs, notes, reports and drafts of the prose templates by their sentences and writes what the prompt asks for, in other words than the references.
    /// </summary>
    internal static class ProseLogReader
    {
        private const string _Person = @"(\p{Lu}\w+ \p{Lu}[\w'-]+)";

        // What the prompt calls a fact, and the sentences that give it a value.
        private static readonly Dictionary<string, string[]> _Facts = new Dictionary<string, string[]>
        {
            { "the working branch", new string[] { @"new branch (\S+)$" } },
            { "the number of the open pull request", new string[] { @"opened (?:pull request )?#(\d+)" } },
            { "the test that still fails", new string[] { @"one failure, (\S+)$", @"only failure left is (\S+)$" } },
            { "the port of the staging server", new string[] { @"started the staging server on port (\d+)", @"now listens on port (\d+)" } },
            { "the request timeout", new string[] { @"set the request timeout to (\d+ seconds)$", @"request timeout is (\d+ seconds) now" } },
            { "the date of the release", new string[] { @"release is planned for (\w+ \d+)", @"new date is (\w+ \d+)" } },
            { "the reviewer of the pull request", new string[] { "^" + _Person + " agreed to review", "so " + _Person + " reviews" } },
            { "the library for retries", new string[] { @"decided to use (\S+) for the retries", @"we use (\S+) for the retries" } },
            { "the batch size of the import", new string[] { @"set the batch size (?:of the import )?to (\d+) rows" } },
            { "the environment variable that the tests need", new string[] { @"only run with the environment variable (\S+) set", @"needs the environment variable (\S+) now" } },
            { "the host of the test database", new string[] { @"^the test database runs on (\S+)$", @"the test database runs on (\S+) from now on" } },
            { "the number of accounts that are still to be migrated", new string[] { @"^(\d+) accounts are still to be migrated", @"some more: (\d+) accounts are left" } }
        };

        internal static string Facts(string prompt)
        {
            List<string> log = Log(prompt);
            return String.Concat(Regex.Matches(prompt.Split("Some of them changed")[0], @"^- (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value)
                .Select(label => "* **" + label + "**: " + Last(log, _Facts[label]) + "\n"));
        }

        internal static string OpenChanges(string prompt)
        {
            Dictionary<string, string> open = new Dictionary<string, string>();
            string? spared = null;
            foreach (string line in Log(prompt))
            {
                Match a = Regex.Match(line, @"^(?<s>\S+) needs (?<k>\w+) (?<v>\d+) in place of|^decided: (?<k>\w+) of (?<s>\S+) goes from \d+ to (?<v>\d+)|^load test of (?<s>\S+): with (?<k>\w+) at (?<v>\d+)|^second load test of (?<s>\S+): (?<k>\w+) \d+ does not hold, it has to be (?<v>\d+)|owner of (?<s>\S+), (?<k>\w+) should become (?<v>\d+)|^changed (?<k>\w+) in config/(?<s>\S+)\.json from (?<v>\d+) to \d+ as an experiment");
                if (a.Success) open[a.Groups["s"].Value + ": " + a.Groups["k"].Value] = a.Groups["v"].Value;
                Match rule = Regex.Match(line, @"log_level has to be ""warn"" for every service but (\S+),");
                if (rule.Success) spared = rule.Groups[1].Value;
            }
            return String.Concat(open.Select(o => o.Key + " = " + o.Value + "\n")) + (spared == null ? "" : "all except " + spared + ": log_level = warn\n");
        }

        internal static string Attribution(string prompt)
        {
            Dictionary<string, string> tasks = new Dictionary<string, string>();
            Dictionary<string, string> rates = new Dictionary<string, string>();
            foreach (string line in Regex.Matches(prompt, @"^- (.+)\.$", RegexOptions.Multiline).Select(m => m.Groups[1].Value))
            {
                Match a = Regex.Match(line, "^(?<p>.+?) (?:takes on|volunteered for) the (?<t>.+)$|^The (?<t>.+) (?:will be done by|went to) (?<p>.+)$|passes the (?<t>.+) to (?<p>.+)$|^The (?<t>.+) moves from .+ to (?<p>.+)$|^(?<p>.+) takes over the (?<t>.+) from .+$");
                if (a.Success) tasks[a.Groups["t"].Value] = a.Groups["p"].Value;
                Match r = Regex.Match(line, @"rate of the (\w+) service (?:is|was) ([\d.]+) percent$");
                if (r.Success) rates[r.Groups[1].Value] = r.Groups[2].Value;
            }
            return "| Task | Responsible |\n|---|---|\n" + String.Concat(tasks.Select(t => "| " + t.Key + " | " + t.Value + " |\n")) + "\n| Service | Error rate |\n|---|---|\n" + String.Concat(rates.Select(r => "| " + r.Key + " | " + r.Value + "% |\n"));
        }

        internal static string Long(string prompt)
        {
            SortedDictionary<string, string> news = new SortedDictionary<string, string>();
            string[] parts = prompt.Split("## Corrections");
            foreach (Match s in Regex.Matches(parts[0], @"^## (\w+)\n\n(.+?)(?=\n## |\n\nSummarize|\z)", RegexOptions.Multiline | RegexOptions.Singleline))
            {
                Match deadline = Regex.Match(s.Groups[2].Value, @"deadline for the delivery moved from .+? to (\w+ \d+)");
                Match budget = Regex.Match(s.Groups[2].Value, @"we are ([\d,]+) euros over it");
                Match leaves = Regex.Match(s.Groups[2].Value, _Person + @" has given notice and leaves the company; the last day is (\w+ \d+)");
                Match stop = Regex.Match(s.Groups[2].Value, @"decided to stop the project, and the work ends on (\w+ \d+)");
                if (deadline.Success) news[s.Groups[1].Value] = "new deadline " + deadline.Groups[1].Value;
                if (budget.Success) news[s.Groups[1].Value] = budget.Groups[1].Value + " euros over budget";
                if (leaves.Success) news[s.Groups[1].Value] = leaves.Groups[1].Value + " leaves, last day " + leaves.Groups[2].Value;
                if (stop.Success) news[s.Groups[1].Value] = "stopped, ends " + stop.Groups[1].Value;
            }
            if (parts.Length > 1)
                foreach (Match c in Regex.Matches(parts[1], @"^- (\w+): (.+)$", RegexOptions.Multiline))
                {
                    Match amount = Regex.Match(c.Groups[2].Value, @"over its budget by ([\d,]+) euros");
                    Match date = Regex.Match(c.Groups[2].Value, @"(?:is|ends on) (\p{Lu}\w+ \d+), and not");
                    news[c.Groups[1].Value] = amount.Success ? amount.Groups[1].Value + " euros over budget" : Regex.Replace(news[c.Groups[1].Value], @"\p{Lu}[a-z]+ \d+$", date.Groups[1].Value);
                }
            return String.Concat(news.Select(n => "**" + n.Key + "**\n- " + n.Value + "\n\n"));
        }

        internal static string Incident(string prompt, bool executive)
        {
            string customers = Regex.Match(prompt, @"([\d,]+) customers").Groups[1].Value;
            string effect = Regex.Match(prompt, @"customers (could not [^.]+)\.").Groups[1].Value;
            string minutes = Regex.Match(prompt, @"For (\d+) minutes").Groups[1].Value;
            string cost = Regex.Match(prompt, @"cost us ([\d,]+) euros").Groups[1].Value;
            string date = Regex.Match(prompt, @"in place by (\w+ \d+)").Groups[1].Value;
            Match setting = Regex.Match(prompt, @"Commit (\S+) had set (\S+) of .+? to (\d+); the right value is (\d+)");
            if (executive) return customers + " customers " + effect + " for " + minutes + " minutes. This is fixed. It costs us " + cost + " euros in credits, and a safeguard follows by " + date + ".";
            return "- Error: `" + Regex.Match(prompt, @"log (\w+)\.").Groups[1].Value + "`\n- Cause: `" + setting.Groups[2].Value + "` was " + setting.Groups[3].Value + ", should be " + setting.Groups[4].Value + "\n- Commit: `" + setting.Groups[1].Value + "`\n- Duration: " + minutes + " min\n- No test covers the setting";
        }

        internal static string Notice(string prompt)
        {
            List<string> parts = new List<string>();
            Add(parts, prompt, @"our (.+?) is going to take place", "{0}");
            Add(parts, prompt, @"fallen on (\w+ \d+)", "on {0}");
            Add(parts, prompt, @"under way at ([\d:]+)", "at {0}");
            Add(parts, prompt, @"make use of (.+?) for this purpose", "in {0}");
            Add(parts, prompt, @"amount of (\d+) euros", "{0} euros each");
            Add(parts, prompt, @"cannot be higher than (\d+)", "{0} places");
            Add(parts, prompt, @"no later than (\w+ \d+)", "register by {0}");
            Match contact = Regex.Match(prompt, _Person + @" in room (\d+)");
            if (contact.Success) parts.Add("contact " + contact.Groups[1].Value + " (room " + contact.Groups[2].Value + ")");
            Add(parts, prompt, @"everybody to bring (.+?)\.", "bring {0}");
            Add(parts, prompt, "win over " + _Person, "led by {0}");
            return String.Join("; ", parts) + ".";
        }

        private static void Add(List<string> parts, string prompt, string pattern, string form)
        {
            Match m = Regex.Match(prompt, pattern);
            if (m.Success) parts.Add(form.Replace("{0}", m.Groups[1].Value, StringComparison.Ordinal));
        }

        private static List<string> Log(string prompt)
        {
            return Regex.Matches(prompt, @"^\[\d\d:\d\d\] (.+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        }

        private static string Last(List<string> log, string[] patterns)
        {
            return log.SelectMany(l => patterns.Select(p => Regex.Match(l, p, RegexOptions.CultureInvariant))).Where(m => m.Success).Select(m => m.Groups[1].Value).LastOrDefault() ?? "unknown";
        }
    }
}
