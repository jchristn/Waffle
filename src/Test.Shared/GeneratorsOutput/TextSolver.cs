namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using Waffle.Generators.Output.Data;

    /// <summary>
    /// Works out the texts, tables and rules of the other output templates from the text of the prompts alone.
    /// </summary>
    internal static class TextSolver
    {
        internal static string Ascii(string prompt)
        {
            string s = Between(prompt);
            bool ranges = prompt.Contains("becomes the word \"to\"", StringComparison.Ordinal);
            s = Regex.Replace(s, "[\u201c\u201d]", "\"");
            s = Regex.Replace(s, "[\u2018\u2019]", "'");
            s = s.Replace("\u2026", "...", StringComparison.Ordinal).Replace("\u2014", "--", StringComparison.Ordinal);
            if (ranges) s = Regex.Replace(s, "(?<=[0-9])\u2013(?=[0-9])", " to ");
            s = s.Replace("\u2013", "-", StringComparison.Ordinal);
            s = Regex.Replace(s, "\u20ac([0-9]+(?:\\.[0-9]+)?)", "$1 EUR");
            s = s.Replace("\u00b0C", "degrees C", StringComparison.Ordinal).Replace("\u00d7", "x", StringComparison.Ordinal);
            s = Regex.Replace(s, "(?<=[0-9])\u00bd", ".5").Replace("\u00bd", "0.5", StringComparison.Ordinal);
            s = Regex.Replace(s, @"[\p{L}]+", m =>
            {
                string w = m.Value;
                bool capitals = w == w.ToUpperInvariant();
                w = w.Replace("\u00e4", "ae", StringComparison.Ordinal).Replace("\u00f6", "oe", StringComparison.Ordinal).Replace("\u00fc", "ue", StringComparison.Ordinal).Replace("\u00df", "ss", StringComparison.Ordinal);
                w = w.Replace("\u00c4", capitals ? "AE" : "Ae", StringComparison.Ordinal).Replace("\u00d6", capitals ? "OE" : "Oe", StringComparison.Ordinal).Replace("\u00dc", capitals ? "UE" : "Ue", StringComparison.Ordinal);
                return Regex.Replace(w.Normalize(NormalizationForm.FormD), @"\p{Mn}", "");
            });
            s = Regex.Replace(s, @"(?m)^[^\x00-\x7f] ?", "");
            return Regex.Replace(s, @" ?[^\x00-\x7f]", "");
        }

        internal static string Edited(string prompt)
        {
            List<string> lines = Between(prompt).Split('\n').ToList();
            foreach (string rule in OutputCases.All(prompt, @"(?m)^\d\. (.*)$").Select(g => g[0]))
            {
                if (rule.StartsWith("Replace", StringComparison.Ordinal))
                {
                    string[] w = OutputCases.Groups(rule, "\"(\\w+)\" by \"(\\w+)\"(?: everywhere|, but only in the lines that name (.+))\\.$");
                    lines = lines.Select(l => w[2] == "" || l.Contains(w[2], StringComparison.Ordinal) ? l.Replace(w[0], w[1], StringComparison.Ordinal) : l).ToList();
                }
                else if (rule.StartsWith("Write the name", StringComparison.Ordinal))
                {
                    string[] w = OutputCases.Groups(rule, "^Write the name (.+) as \"(.+)\" everywhere");
                    lines = lines.Select(l => l.Replace(w[0], w[1], StringComparison.Ordinal)).ToList();
                }
                else if (rule.StartsWith("Move", StringComparison.Ordinal)) lines = lines.OrderBy(l => l.StartsWith("Route:", StringComparison.Ordinal) ? 1 : 0).ToList();
                else if (rule.StartsWith("After that", StringComparison.Ordinal)) lines = lines.Select((l, i) => (i + 1) + " \u00bb " + l).ToList();
                else if (rule.StartsWith("At the very end", StringComparison.Ordinal)) lines.Add(String.Join(" \u00b7 ", OutputCases.All(String.Join("\n", lines), "Route: (.+?) \u2192").Select(g => g[0])));
                else throw new InvalidOperationException("unknown rule " + rule);
            }
            return String.Join("\n", lines);
        }

        // The rows with null for a field that has to be empty without quotes.
        internal static List<List<string?>> Csv(string prompt)
        {
            string[] header = OutputCases.Groups(prompt, @"The header row is (.+)\.\n")[0].Split(prompt.Contains("with a semicolon", StringComparison.Ordinal) ? ';' : '|');
            List<List<string?>> rows = new List<List<string?>>();
            List<decimal> prices = new List<decimal>();
            bool comma = prompt.Contains("decimal comma", StringComparison.Ordinal);
            foreach (string record in Regex.Split(prompt, @"\n(?=Record \d+:\n)").Skip(1))
            {
                string note = OutputCases.Groups(record, @"note: <<<([\s\S]*?)>>>")[0];
                string rest = record.Substring(record.IndexOf(">>>", StringComparison.Ordinal));
                if (Regex.IsMatch(rest, @"in stock: 0(?:\n|$)")) continue;
                List<string?> row = new List<string?>();
                foreach (string h in header)
                {
                    if (h == "note") row.Add(note);
                    else if (h == "data") row.Add("{\"color\":\"" + Field(rest, "color") + "\",\"kg\":" + Field(rest, "weight").Split(' ')[0] + "}");
                    else if (h == "code") row.Add(Field(rest, h) == "no value" ? null : Field(rest, h) == "empty text" ? "" : Field(rest, h));
                    else if (h == "sizes") row.Add(String.Join(",", Field(rest, h).Split(" / ").Select(x => x.Contains('"') || x.Contains(',') ? "\"" + x.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : x)));
                    else row.Add(Field(h == "item" ? record : rest, h));
                }
                prices.Add(Decimal.Parse(row[^1]!, CultureInfo.InvariantCulture));
                if (comma) row[^1] = row[^1]!.Replace('.', ',');
                rows.Add(row);
            }
            if (prompt.Contains("Sort the others by price", StringComparison.Ordinal))
            {
                rows = Enumerable.Range(0, rows.Count).OrderByDescending(i => prices[i]).Select(i => rows[i]).ToList();
                List<string?> total = new List<string?>(new string?[header.Length]);
                total[0] = "total";
                total[^1] = prices.Sum().ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
                rows.Add(total);
            }
            rows.Insert(0, header.ToList<string?>());
            return rows;
        }

        internal static List<string> Drift(string prompt)
        {
            List<string> ret = new List<string>();
            string[] words = prompt.Split("Words: ")[1].Split(", ");
            bool alternate = prompt.Contains("odd number", StringComparison.Ordinal);
            bool padded = prompt.Contains("three digits", StringComparison.Ordinal);
            string mark = prompt.Contains("== 10 / 63 ==", StringComparison.Ordinal) ? "long" : prompt.Contains("== 10 ==", StringComparison.Ordinal) ? "short" : "";
            for (int i = 1; i <= words.Length; i++)
            {
                string w = words[i - 1];
                int form = alternate ? (i % 2 == 1 ? 5 : 7) : w.Length;
                string line = (padded ? i.ToString("000", CultureInfo.InvariantCulture) : i.ToString(CultureInfo.InvariantCulture)) + ". ";
                if (form <= 5) line += w.ToUpperInvariant() + " (" + w.Length + ")";
                else if (form == 6) line += CultureInfo.InvariantCulture.TextInfo.ToTitleCase(w) + " [" + w.Length + "]";
                else line += alternate ? w + " [" + w.Length + "]" : w + " {" + w.Length + "}";
                if (padded && Regex.IsMatch(w, "[aeiou]$")) line += " *";
                ret.Add(line);
                if (mark != "" && i % 10 == 0) ret.Add(mark == "long" ? "== " + i + " / " + String.Concat(words.Skip(i - 10).Take(10)).Length + " ==" : "== " + i + " ==");
            }
            return ret;
        }

        // The arguments of the sentencePlan check.
        internal static string Sentences(string prompt)
        {
            int count = Int32.Parse(OutputCases.Groups(prompt, @"in exactly (\d+) sentences")[0], CultureInfo.InvariantCulture);
            List<int> sizes = new List<int>();
            if (prompt.Contains("The first sentence has", StringComparison.Ordinal))
            {
                int first = Int32.Parse(OutputCases.Groups(prompt, @"The first sentence has exactly (\d+) words")[0], CultureInfo.InvariantCulture);
                while (sizes.Count < count) sizes.Add(first + sizes.Count);
            }
            else
            {
                string[] g = OutputCases.Groups(prompt, @"Sentences 1, 3, 5 and so on have exactly (\d+) words, and sentences 2, 4, 6 and so on exactly (\d+)\. The one exception is sentence (\d+), which has exactly (\d+) words");
                for (int i = 1; i <= count; i++) sizes.Add(Int32.Parse(i.ToString(CultureInfo.InvariantCulture) == g[2] ? g[3] : g[1 - i % 2], CultureInfo.InvariantCulture));
            }
            string ret = "words=" + String.Join(",", sizes);
            string[] contains = new string[count];
            foreach (string[] g in OutputCases.All(prompt, @"Sentence (\d+) contains the word ""(\w+)""")) contains[Int32.Parse(g[0], CultureInfo.InvariantCulture) - 1] = g[1];
            if (contains.Any(c => c != null)) ret += ";contains=" + String.Join(",", contains);
            List<string[]> spell = OutputCases.All(prompt, @"spell ([A-Z]+)\.");
            if (spell.Count > 0) ret += ";starts=" + spell[0][0];
            return ret + (prompt.Contains("do not occur", StringComparison.Ordinal) ? ";avoid=the,a,and" : "");
        }

        // The arguments of the bulletPlan check.
        internal static string Bullets(string prompt)
        {
            string ret = "count=" + OutputCases.Groups(prompt, @"List exactly (\d+) ")[0] + ";words=" + OutputCases.Groups(prompt, @"Every bullet has exactly (\d+) words")[0];
            if (prompt.Contains("alphabetical order", StringComparison.Ordinal)) ret += ";order=alphabetical";
            List<string[]> every = OutputCases.All(prompt, @"Every (?:second|third) bullet \(number (\d), \d and so on\) has exactly (\d) bullets below it");
            if (every.Count > 0) ret += ";subs=every:" + every[0][0] + ":" + every[0][1];
            List<string[]> letter = OutputCases.All(prompt, @"as its first word has the letter ""(\w)""");
            if (letter.Count > 0) ret += ";subs=letter:" + letter[0][0];
            List<string[]> most = OutputCases.All(prompt, @"at most (\d) words each");
            if (most.Count > 0) ret += ";subWords=" + most[0][0];
            if (prompt.Contains("No two bullets start with the same word", StringComparison.Ordinal)) ret += ";distinct=true;loud=" + OutputCases.Groups(prompt, @"The bullets number (\d+), ")[0];
            return ret;
        }

        // The blocks of the report, in the form of the markdownPlan check.
        internal static string Report(string prompt)
        {
            List<string[]> tasks = OutputCases.All(prompt, @"(?m)^- (.+); owner (.+); due (\S+); (\d+) hours; (done|not done)$");
            string title = OutputCases.Groups(prompt, @"first-level heading: (.+)\.\n")[0];
            List<string> b = new List<string> { Head(1, title) };
            if (prompt.Contains("second-level heading Tasks", StringComparison.Ordinal))
            {
                bool sorted = prompt.Contains("due first at the top", StringComparison.Ordinal);
                b.Add(Head(2, "Summary"));
                b.Add("{\"free\": 1}");
                b.Add(Head(2, "Tasks"));
                b.Add(Table(new string[][] { new string[] { "Task", "Owner", "Due", "Hours" } }.Concat((sorted ? tasks.OrderBy(t => t[2], StringComparer.Ordinal) : tasks.AsEnumerable()).Select(t => t.Take(4).ToArray()))));
                b.Add(Head(2, sorted ? "Checklist" : "Open"));
                b.Add(sorted ? "{\"tasks\": " + Row(tasks.Select(t => (t[4] == "done" ? "x " : "- ") + t[0])) + "}" : "{\"list\": " + Row(tasks.Where(t => t[4] != "done").Select(t => t[0])) + "}");
            }
            else
            {
                string today = prompt.Contains("is overdue", StringComparison.Ordinal) ? OutputCases.Groups(prompt, @"it was due before (\d{4}-\d\d-\d\d)")[0] : "";
                List<string> owners = tasks.Select(t => t[1]).Distinct(StringComparer.Ordinal).OrderBy(o => o, StringComparer.Ordinal).ToList();
                if (today != "")
                {
                    b.Add("{\"free\": 1}");
                    b.Add("{\"list\": " + Row(owners.Select(o => "[" + o + "](#" + o.ToLowerInvariant().Replace(" ", "-", StringComparison.Ordinal) + ")")) + "}");
                }
                else
                {
                    b.Add(Head(2, "Summary"));
                    b.Add("{\"free\": 1}");
                }
                List<string[]> sums = new List<string[]> { new string[] { "Owner", "Open", "Done" } };
                foreach (string o in owners)
                {
                    b.Add(Head(2, o));
                    foreach (string state in new string[] { "not done", "done" })
                    {
                        List<string> mine = tasks.Where(t => t[1] == o && t[4] == state).Select(t => (state == "not done" && String.CompareOrdinal(t[2], today) < 0 ? "**" + t[0] + "**" : t[0]) + " (" + t[3] + " h)").ToList();
                        if (mine.Count > 0) b.Add(Head(3, state == "done" ? "Done" : "Open"));
                        if (mine.Count > 0) b.Add("{\"list\": " + Row(mine) + "}");
                    }
                    sums.Add(new string[] { o, Hours(tasks.Where(t => t[1] == o && t[4] != "done")), Hours(tasks.Where(t => t[1] == o && t[4] == "done")) });
                }
                sums.Add(new string[] { "Total", Hours(tasks.Where(t => t[4] != "done")), Hours(tasks.Where(t => t[4] == "done")) });
                b.Add(Head(2, "Hours"));
                b.Add(Table(sums));
                if (today != "")
                {
                    string[] q = OutputCases.Groups(prompt, @"If (.+) has no overdue task, leave out this heading and the query\.\n([\s\S]+?;)\n");
                    if (tasks.Any(t => t[1] == q[0] && t[4] != "done" && String.CompareOrdinal(t[2], today) < 0))
                    {
                        b.Add(Head(2, "Query"));
                        b.Add("{\"code\": \"sql\", \"text\": " + DataNode.Quote(q[1]) + "}");
                    }
                }
            }
            return "[" + String.Join(", ", b) + "]";
        }

        private static string Hours(IEnumerable<string[]> tasks)
        {
            return tasks.Sum(t => Int32.Parse(t[3], CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
        }

        private static string Head(int level, string text)
        {
            return "{\"h\": " + level + ", \"text\": " + DataNode.Quote(text) + "}";
        }

        private static string Table(IEnumerable<string[]> rows)
        {
            return "{\"table\": [" + String.Join(", ", rows.Select(r => Row(r))) + "]}";
        }

        private static string Row(IEnumerable<string> cells)
        {
            return "[" + String.Join(", ", cells.Select(DataNode.Quote)) + "]";
        }

        private static string Field(string record, string name)
        {
            return OutputCases.Groups(record, @"\n  " + name + @": (.*)")[0];
        }

        private static string Between(string prompt)
        {
            int from = prompt.LastIndexOf("\n<<<\n", StringComparison.Ordinal) + 5;
            return prompt.Substring(from, prompt.LastIndexOf("\n>>>", StringComparison.Ordinal) - from);
        }
    }
}
