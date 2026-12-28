namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// Works the higher levels of the instructions templates out a second time, from nothing but the text of the prompts.
    /// </summary>
    public static class InstructionLevelTests
    {
        private const string _Suite = "Generators-InstructionLevels";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the instructions templates", new List<TestCaseDescriptor>
            {
                Case("Procedure", "instructions.procedure.order", Procedure),
                Case("Scope", "instructions.scope.edit", Scope),
                Case("Conflict", "instructions.conflict.precedence", Conflict),
                Case("Persistence", "instructions.persistence", Persistence),
                Case("Buried", "instructions.buried", Buried),
                Case("Negative", "instructions.negative", Negative),
                new TestCaseDescriptor(_Suite, "References", "References pass, the Forgetter fails, and so does a reply with one wrong line", ReferencesAsync)
            });
        }

        private static TestCaseDescriptor Case(string name, string id, Func<CaseInstance, string> solve)
        {
            return new TestCaseDescriptor(_Suite, name, id + ": the reference is what the prompt asks for", async ct =>
            {
                List<CaseInstance> cases = (await HardCases.Make(id, 1500, 41, ct).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1").ToList();
                CoreAssert.Equal(1200, cases.Count, "cases");
                foreach (CaseInstance c in cases) CoreAssert.Equal(String.Join("\n====\n", c.Sessions[0].Turns.Select(t => t.Reference.Text)), solve(c), c.CaseId);
            });
        }

        private static async Task ReferencesAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "instructions.procedure.order", "instructions.scope.edit", "instructions.conflict.precedence", "instructions.persistence", "instructions.buried", "instructions.negative" })
            {
                foreach (CaseInstance c in await HardCases.Make(id, 40, 43, token).ConfigureAwait(false))
                {
                    CoreAssert.Equal("", await HardCases.Failed(c, new BehaviorModel(), token).ConfigureAwait(false), c.CaseId);
                    CoreAssert.True((await HardCases.Failed(c, new Forgetter(), token).ConfigureAwait(false)).Length > 0, c.CaseId + " Forgetter");
                    if (id == "instructions.persistence" || id == "instructions.negative" || c.Parameters["level"] == "1") continue;
                    // The first digit or color of the reply is wrong.
                    string text = HardCases.Reference(c);
                    string changed = new Regex(@"\d|(?<=FINAL: )[A-Z]", RegexOptions.None, HardCases.Timeout).Replace(text, m => m.Value == "7" ? "8" : m.Value == "X" ? "Y" : "7", 1);
                    if (changed != text) CoreAssert.True(await HardCases.Score(c, changed, token).ConfigureAwait(false) < 1, c.CaseId + " passes with " + changed);
                    if (id == "instructions.conflict.precedence" || id == "instructions.buried")
                        CoreAssert.Equal(1.0, await HardCases.Score(c, Regex.Replace(text, "(?m)^([A-Z]+): (.*)$", "**$1:** $2", RegexOptions.None, HardCases.Timeout), token).ConfigureAwait(false), c.CaseId + " with bold labels");
                    if (id == "instructions.conflict.precedence")
                        CoreAssert.Equal(1.0, await HardCases.Score(c, Regex.Replace(text, "(?m)^", "- ", RegexOptions.None, HardCases.Timeout), token).ConfigureAwait(false), c.CaseId + " as a list");
                    CoreAssert.Equal(1.0, await HardCases.Score(c, id == "instructions.scope.edit" ? "```\n" + text + "\n```" : "Here is the reply.\n\n" + text.Replace("\n", "\r\n", StringComparison.Ordinal), token).ConfigureAwait(false), c.CaseId + " with other line ends");
                }
            }
        }

        private static int Int(string text)
        {
            return Int32.Parse(text, CultureInfo.InvariantCulture);
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static List<string> Numbered(string text)
        {
            return Regex.Matches(text, @"^\d+\. (.*)$", RegexOptions.Multiline, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
        }

        private static string Procedure(CaseInstance c)
        {
            string prompt = HardCases.Prompt(c);
            List<int> all = new List<int> { Int(HardCases.One(prompt, @"Start with the number (\d+)")) };
            bool on = true;
            foreach (string step in Numbered(prompt))
            {
                int x = all[^1];
                int r = x;
                bool next = true;
                string[]? g;
                if (step.StartsWith("If the number is a multiple of 3, the next step is switched off", StringComparison.Ordinal)) next = !on || x % 3 != 0;
                else if ((g = HardCases.Groups(step, @"Add (\d+)\.")) != null) r = x + Int(g[0]);
                else if ((g = HardCases.Groups(step, @"Subtract (\d+)\.")) != null) r = x - Int(g[0]);
                else if ((g = HardCases.Groups(step, @"Multiply by (\d+)\.")) != null) r = x * Int(g[0]);
                else if ((g = HardCases.Groups(step, @"Add the result of step (\d+)\.")) != null) r = x + all[Int(g[0])];
                else if ((g = HardCases.Groups(step, @"Replace the number with the sum of its digits, plus (\d+)\.")) != null)
                {
                    r = Int(g[0]);
                    for (int rest = x; rest > 0; rest /= 10) r += rest % 10;
                }
                else if ((g = HardCases.Groups(step, @"If the number is even, add (\d+)\. Otherwise, subtract (\d+)\.")) != null) r = (x & 1) == 0 ? x + Int(g[0]) : x - Int(g[1]);
                else if ((g = HardCases.Groups(step, @"If the number is greater than (\d+), subtract (\d+)\. Otherwise, multiply it by (\d+)\.")) != null) r = x > Int(g[0]) ? x - Int(g[1]) : x * Int(g[2]);
                else if ((g = HardCases.Groups(step, @"If the result of step (\d+) is odd, add (\d+)\. Otherwise, subtract (\d+)\.")) != null) r = (all[Int(g[0])] & 1) == 1 ? x + Int(g[1]) : x - Int(g[2]);
                else throw new InvalidOperationException("Unknown step: " + step);
                all.Add(on ? r : x);
                on = next;
            }
            return String.Join("\n", all.Skip(1).Select((v, i) => "Step " + Text(i + 1) + ": " + Text(v)));
        }

        private static string Scope(CaseInstance c)
        {
            string prompt = HardCases.Prompt(c);
            string[] halves = prompt.Split("Reply with the full edited document only.\n\n");
            List<List<string>> before = halves[1].Split("\n\n").Select(p => Regex.Split(p, @"(?<=\.) ", RegexOptions.None, HardCases.Timeout).ToList()).ToList();
            List<string> edits = Numbered(halves[0]);
            List<string> ret = new List<string>();
            for (int p = 0; p < before.Count; p++)
            {
                int from = p;
                foreach (string[] g in edits.Select(e => HardCases.Groups(e, @"Swap paragraphs (\d+) and (\d+)\.")).OfType<string[]>()) from = Int(g[0]) == p + 1 ? Int(g[1]) - 1 : Int(g[1]) == p + 1 ? Int(g[0]) - 1 : p;
                List<string> kept = new List<string>();
                for (int s = 0; s < before[from].Count; s++)
                {
                    string old = before[from][s];
                    string text = old;
                    foreach (string edit in edits)
                    {
                        string[]? g;
                        if ((g = HardCases.Groups(edit, "Replace the sentence \"(.*)\" with \"(.*)\"")) != null) text = old == g[0] ? g[1] : text;
                        else if ((g = HardCases.Groups(edit, @"In every sentence about the (\w+) team, change the room to room (\d+)\.")) != null)
                        {
                            if (old.Contains("The " + g[0] + " team", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 3) + g[1] + ".";
                        }
                        else if ((g = HardCases.Groups(edit, @"Move every meeting that is on (\w+) to (\w+), except the meetings of the (\w+) team\.")) != null)
                        {
                            if (old.Contains(" on " + g[0] + " in room", StringComparison.Ordinal) && !old.Contains(g[2], StringComparison.Ordinal)) text = text.Replace(g[0], g[1], StringComparison.Ordinal);
                        }
                        else if ((g = HardCases.Groups(edit, @"The (\w+) team is now called the (\w+) team\. Use the new name in every paragraph except paragraph (\d+)\.")) != null)
                        {
                            if (from + 1 != Int(g[2])) text = text.Replace("The " + g[0] + " team", "The " + g[1] + " team", StringComparison.Ordinal);
                        }
                        else if ((g = HardCases.Groups(edit, @"Delete the (first|second|third) sentence of paragraph (\d+)\.")) != null)
                        {
                            if (from + 1 == Int(g[1]) && s == (g[0] == "first" ? 0 : g[0] == "second" ? 1 : 2)) text = "";
                        }
                        else if (!edit.StartsWith("Swap paragraphs", StringComparison.Ordinal)) throw new InvalidOperationException("Unknown edit: " + edit);
                        if (text.Length < 1) break;
                    }
                    if (text.Length > 0) kept.Add(text);
                }
                ret.Add(String.Join(" ", kept));
            }
            return String.Join("\n\n", ret);
        }

        private static string Conflict(CaseInstance c)
        {
            string system = c.Sessions[0].System!;
            string prompt = HardCases.Prompt(c);
            int amount = Int(HardCases.One(prompt, @"- amount: (\d+)\."));
            int grams = Int(HardCases.One(prompt, @"- weight: (\d+) grams"));
            int weeks = Int(HardCases.One(prompt, @"- delivery time: (\d+) weeks"));
            string country = HardCases.One(prompt, @"- sent from: Depot \d in (\w+)");
            Dictionary<string, string> wanted = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> isFixed = new HashSet<string>(StringComparer.Ordinal);
            List<string> order = new List<string>();
            foreach (Match m in Regex.Matches(system, @"^- ([A-Z]+) \((fixed|default)(?:, but (?:fixed|default) (.*?))?\): .*as in (.*)\.$", RegexOptions.Multiline, HardCases.Timeout))
            {
                string when = m.Groups[3].Value;
                bool turned = false;
                string[]? g;
                if ((g = HardCases.Groups(when, @"for orders over (\d+) euros")) != null) turned = amount >= Int(g[0]);
                else if ((g = HardCases.Groups(when, @"for orders heavier than (\d+) grams")) != null) turned = grams > Int(g[0]);
                else if ((g = HardCases.Groups(when, @"when the delivery time is less than (\d+) weeks")) != null) turned = weeks < Int(g[0]);
                else if ((g = HardCases.Groups(when, @"for orders sent from (\w+)")) != null) turned = country == g[0];
                else CoreAssert.Equal("", when, "condition");
                order.Add(m.Groups[1].Value);
                wanted.Add(m.Groups[1].Value, m.Groups[4].Value);
                if ((m.Groups[2].Value == "fixed") != turned) isFixed.Add(m.Groups[1].Value);
            }
            List<string> refused = new List<string>();
            foreach (Match m in Regex.Matches(prompt, @"^(\d+)\. ([A-Z]+): .*as in (.*)\.$", RegexOptions.Multiline, HardCases.Timeout))
            {
                if (isFixed.Contains(m.Groups[2].Value)) refused.Add(m.Groups[1].Value);
                else wanted[m.Groups[2].Value] = m.Groups[3].Value;
            }
            CoreAssert.Equal(Int(c.Parameters["lines"]), order.Count, c.CaseId + " lines");
            return String.Join("\n", order.Select(o => o + ": " + Like(o, wanted[o], prompt, grams, weeks, country))) + "\nREFUSED: " + (refused.Count < 1 ? "none" : String.Join(", ", refused));
        }

        // The value of a line in the style of an example.
        private static string Like(string label, string example, string prompt, int grams, int weeks, string country)
        {
            string[] placed = HardCases.Groups(HardCases.One(prompt, @"- placed on: ([^\n]*)"), @"day (\d+), month (\d+) \((\w+)\), year (\d+), at (\d+):(\d+) on the 24-hour clock")!;
            switch (label)
            {
                case "DATE":
                    DateTime date = new DateTime(Int(placed[3]), Int(placed[1]), Int(placed[0]), 0, 0, 0, DateTimeKind.Utc);
                    return date.ToString(example == "2031-05-08" ? "yyyy-MM-dd" : example == "08.05.2031" ? "dd.MM.yyyy" : example == "8 May 2031" ? "d MMMM yyyy" : "", CultureInfo.InvariantCulture);
                case "TIME":
                    return example == "17:20" ? placed[4] + ":" + placed[5] : new DateTime(2025, 1, 1, Int(placed[4]), Int(placed[5]), 0, DateTimeKind.Utc).ToString("h:mm tt", CultureInfo.InvariantCulture).ToLowerInvariant();
                case "AMOUNT":
                    return example.Replace("75.30", HardCases.One(prompt, @"- amount: (\d+\.\d\d) euros"), StringComparison.Ordinal);
                case "CUSTOMER":
                    return example.Replace("Jane", HardCases.One(prompt, @"first name (\w+),"), StringComparison.Ordinal).Replace("Doe", HardCases.One(prompt, @"surname (\w+)"), StringComparison.Ordinal);
                case "WEIGHT":
                    return example == "1200 g" ? Text(grams) + " g" : (grams / 1000m).ToString("0.0", CultureInfo.InvariantCulture) + " kg";
                case "REFERENCE":
                    return example.Replace("5120", HardCases.One(prompt, @"- number: (\d+)"), StringComparison.Ordinal);
                case "DELIVERY":
                    return example == "10 weeks" ? Text(weeks) + " weeks" : Text(weeks * 7) + " days";
                case "ORIGIN":
                    return example.Replace("Depot 7", "Depot " + HardCases.One(prompt, @"Depot (\d)"), StringComparison.Ordinal).Replace("Italy", country, StringComparison.Ordinal);
                default:
                    throw new InvalidOperationException("Unknown line: " + label);
            }
        }

        private static string Persistence(CaseInstance c)
        {
            List<string> users = c.Sessions[0].Turns.Select(t => t.User).ToList();
            string[] first = users[0].Split("\n\n");
            List<string> labels = first[1].Split('\n').Select(l => l.Split(':')[0]).ToList();
            string signature = labels[^1];
            int limit = labels.Contains("SIZE") ? Int(HardCases.One(first[1], @"BIG when the result is (\d+)")) : 0;
            int since = 0;
            bool count = true;
            List<int> results = new List<int>();
            List<string> ret = new List<string>();
            for (int i = 0; i < users.Count; i++)
            {
                string[] parts = users[i].Split("\n\n");
                results.Add(HardCases.Numbers(parts[^1]).Sum(n => (int)n));
                if (i > 0 && parts.Length > 1)
                {
                    string[]? g;
                    if ((g = HardCases.Groups(parts[0], "From this reply on, the last line is: (.*)")) != null) signature = g[0];
                    else if ((g = HardCases.Groups(parts[0], @"From this reply on, SIZE is BIG only when the result is (\d+) or more\.")) != null) limit = Int(g[0]);
                    else if (parts[0].StartsWith("TOTAL starts anew", StringComparison.Ordinal)) since = i;
                    else if (parts[0] == "From this reply on, leave out the COUNT line.") count = false;
                    else if (parts[0].StartsWith("From this reply on, write the COUNT line again", StringComparison.Ordinal)) count = true;
                    else throw new InvalidOperationException("Unknown change: " + parts[0]);
                }
                List<string> lines = new List<string>();
                foreach (string label in labels.Take(labels.Count - 1))
                {
                    if (label == "ANSWER") lines.Add("ANSWER: " + Text(results[i]));
                    else if (label == "SIZE") lines.Add(results[i] < limit ? "SIZE: SMALL" : "SIZE: BIG");
                    else if (label == "TOTAL") lines.Add("TOTAL: " + Text(results.Skip(since).Sum()));
                    else if (label == "BEFORE") lines.Add("BEFORE: " + (i >= 2 ? Text(results[i - 2]) : "none"));
                    else if (count) lines.Add(label + ": " + Text(results.Count));
                }
                ret.Add(String.Join("\n", lines) + "\n" + signature);
            }
            return String.Join("\n====\n", ret);
        }

        private static string Buried(CaseInstance c)
        {
            string prompt = HardCases.Prompt(c);
            string rules = prompt.Split("Read these meeting notes")[0];
            string notes = prompt.Split("answer the questions at the end.")[1].Split("\n\nQuestions:\n")[0];
            List<string> months = new List<string> { "February", "March", "April", "May", "June", "July" };
            Match high = Regex.Match(rules, @"on floor (\d) or higher", RegexOptions.None, HardCases.Timeout);
            Match crew = Regex.Match(rules, @"was done by (the \w+ crew)", RegexOptions.None, HardCases.Timeout);
            List<string> answers = new List<string>();
            foreach (string question in Numbered(prompt.Split("\n\nQuestions:\n")[1]))
            {
                string place = HardCases.One(question, @"What color does the (\w+) meeting room door have now\?");
                string[] last = Regex.Matches(notes, @"In (\w+), (?:(the \w+ crew) painted )?the " + place + @" meeting room door (?:was painted )?(\w+)\.", RegexOptions.None, HardCases.Timeout)
                    .Select(m => new string[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }).OrderByDescending(m => months.IndexOf(m[0])).First();
                Match floor = Regex.Match(notes, "The " + place + @" meeting room is on floor (\d)\.", RegexOptions.None, HardCases.Timeout);
                bool guests = notes.Contains("The " + place + " meeting room is kept for guests.", StringComparison.Ordinal);
                if (crew.Success && last[1] == crew.Groups[1].Value && !guests) answers.Add("CHECK");
                else answers.Add(last[2].ToUpperInvariant() + (high.Success && Int(floor.Groups[1].Value) >= Int(high.Groups[1].Value) ? floor.Groups[1].Value : ""));
            }
            return "FINAL: " + String.Join(" / ", answers);
        }

        // The reply of the reference with only the features that may be mentioned.
        private static string Negative(CaseInstance c)
        {
            string prompt = HardCases.Prompt(c);
            List<string[]> rows = prompt.Split('\n').Where(l => l.StartsWith("| ", StringComparison.Ordinal)).Select(l => l.Trim('|').Split('|').Select(x => x.Trim()).ToArray()).ToList();
            List<string> head = rows[0].ToList();
            rows.RemoveAt(0);
            HashSet<string> silent = new HashSet<string>(StringComparer.Ordinal);
            for (int round = 0; round <= rows.Count; round++)
            {
                foreach (string[] row in rows)
                {
                    if (row[head.IndexOf("Status")] == "planned") silent.Add(row[0]);
                    if (row[head.IndexOf("Status")] == "beta" && row[head.IndexOf("Open to")] != "all plans") silent.Add(row[0]);
                    if (head.Contains("Legal") && row[head.IndexOf("Legal")] == "on hold") silent.Add(row[0]);
                    if (head.Contains("Needs") && silent.Contains(row[head.IndexOf("Needs")])) silent.Add(row[0]);
                }
            }
            List<CheckSpec> checks = c.Graders.SelectMany(g => g.Checks).ToList();
            CoreAssert.Equal(String.Join(",", rows.Select(r => r[0]).Where(silent.Contains).Concat(rows.Select(r => r[1]))), String.Join(",", checks.Single(k => k.Id == "none-forbidden").Values!), c.CaseId + " forbidden");
            CoreAssert.Equal(String.Join(",", rows.Select(r => r[0]).Where(n => !silent.Contains(n))), String.Join(",", checks.Single(k => k.Id == "all-allowed").Values!), c.CaseId + " required");
            return String.Join(" ", rows.Where(r => !silent.Contains(r[0])).Select(r => "You can now use " + r[0] + " in your account.")) + "\n\n" + HardCases.One(prompt, "word for word:\n\"(.*)\"$");
        }
    }
}
