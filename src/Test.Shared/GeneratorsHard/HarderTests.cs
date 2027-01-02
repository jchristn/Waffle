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
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The templates whose levels were made harder after a pilot in which every strong model solved them: the levels are spread evenly
    /// over the variants, the first four variants reach from easy to hard, and a later level has more of what makes the task hard.
    /// </summary>
    public static class HarderTests
    {
        private const string _Suite = "Generators-Harder";

        // Template, and what grows with the level: the name of a parameter, "prompt" for the length of the prompt, or a pattern that is counted in the prompt.
        private static readonly string[][] _Growth = new string[][]
        {
            new string[] { "code.trace", "prompt" }, new string[] { "code.bug", "lines" }, new string[] { "code.bug.none", "lines" }, new string[] { "code.locate", "modules" }, new string[] { "code.blocks", "changes" },
            new string[] { "code.program", "steps" }, new string[] { "code.algorithm", "prompt" }, new string[] { "code.execution.output", "functions*numbers" }, new string[] { "code.execution.input", "functions*numbers" },
            new string[] { "reasoning.deduction.grid", "clues" }, new string[] { "reasoning.constraints.schedule", "tasks" }, new string[] { "reasoning.evidence.follows", "prompt" }, new string[] { "reasoning.trace.procedure", "prompt" }, new string[] { "reasoning.temporal", "prompt" },
            new string[] { "reasoning.arithmetic.multistep", "prompt" }, new string[] { "reasoning.contest.math", "prompt" }, new string[] { "reasoning.story.changes", "events" }, new string[] { "reasoning.state.procedure", "steps" }, new string[] { "reasoning.sufficiency.twins", "prompt" },
            new string[] { "context.needle.multi", "facts" }, new string[] { "context.distractor", "entries" }, new string[] { "context.instruction.far", "doors" }, new string[] { "context.rules.handbook", "rules*requests" },
            new string[] { "instructions.procedure.order", "steps" }, new string[] { "instructions.scope.edit", "edits" }, new string[] { "instructions.conflict.precedence", "lines*wishes" }, new string[] { "instructions.persistence", "lines*changes" }, new string[] { "instructions.buried", "rules*questions" }, new string[] { "instructions.negative", "features*rules" },
            new string[] { "review.detection.json", "files" }, new string[] { "review.detection.prose", "seeds*files" }, new string[] { "review.detection.clean", "files" }, new string[] { "review.verdict.defective", "files" }, new string[] { "review.verdict.clean", "files" },
            new string[] { "code.security.detect", "functions" }, new string[] { "code.security.safe", "functions" }, new string[] { "code.security.fix", "prompt" }, new string[] { "code.async.order", "prompt" }, new string[] { "code.types.nullability", "prompt" }, new string[] { "code.types.sound", "prompt" }, new string[] { "code.logs.correlate", "lines" },
            new string[] { "review.security.defective", "seeds*files" }, new string[] { "review.fix.patch", "prompt" }, new string[] { "review.fix.none", "prompt" },
            new string[] { "policy.deny", "periodRules" }, new string[] { "policy.allow", "periodRules" }, new string[] { "policy.change", "wishes*conditions" }, new string[] { "policy.batch", "applications" },
            new string[] { "agency.pipeline", "rules*files" }, new string[] { "agency.long", "rules" }, new string[] { "agency.recover", "refusals" }, new string[] { "agency.diagnose", "faults*trace" },
            new string[] { "tools.sequential", "calls" }, new string[] { "tools.error.recovery", "problems" }, new string[] { "tools.large.result", "hops" }, new string[] { "tools.choice", "steps" }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Harder levels", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Spread", "Levels come equally often, and the first four variants have easy and hard ones", async ct =>
                {
                    foreach (string id in _Growth.Select(g => g[0]).Append("code.complexity").Append("code.regex"))
                    {
                        List<int> levels = (await HardCases.Make(id, 20, 6, ct).ConfigureAwait(false)).Select(Level).ToList();
                        foreach (IGrouping<int, int> g in levels.GroupBy(l => l)) CoreAssert.Equal(levels.Count / 5, g.Count(), id + " level " + g.Key);
                        CoreAssert.Equal(5, levels.Distinct().Count(), id + " levels");
                        CoreAssert.True(levels.Take(levels.Count / 5).Min() <= 2 && levels.Take(levels.Count / 5).Max() == 5, id + " starts with levels " + String.Join(" ", levels.Take(4)));
                    }
                }),
                new TestCaseDescriptor(_Suite, "Growth", "Later levels have more of what makes the task hard", async ct =>
                {
                    foreach (string[] growth in _Growth)
                    {
                        List<double> means = (await HardCases.Make(growth[0], 150, 8, ct).ConfigureAwait(false)).Where(c => growth[1] != "lines" || Level(c) > 1).GroupBy(Level).OrderBy(g => g.Key).Select(g => g.Average(c => Amount(c, growth[1]))).ToList();
                        CoreAssert.True(means.Zip(means.Skip(1)).All(p => p.First < p.Second), growth[0] + " " + growth[1] + " by level: " + String.Join(" ", means.Select(m => m.ToString("0.0", CultureInfo.InvariantCulture))));
                    }
                }),
                new TestCaseDescriptor(_Suite, "Patterns", "The rules of code.regex, read from the prompt, say the same as the reference pattern for every short text", PatternsAsync),
                new TestCaseDescriptor(_Suite, "BugPrograms", "The functions of the longer programs do what their sentences say, all but the one with the bug", BugProgramsAsync)
            });
        }

        private static int Level(CaseInstance c)
        {
            return Int32.Parse(c.Parameters["level"], CultureInfo.InvariantCulture);
        }

        private static double Amount(CaseInstance c, string what)
        {
            if (what == "prompt") return HardCases.Prompt(c).Length;
            return what.Split('*').Select(w => Double.Parse(c.Parameters[w], CultureInfo.InvariantCulture)).Aggregate(1.0, (a, b) => a * b);
        }

        private static async Task PatternsAsync(CancellationToken token)
        {
            foreach (CaseInstance c in (await HardCases.Make("code.regex", 1000, 13, token).ConfigureAwait(false)).Where(c => Level(c) > 2))
            {
                string prompt = HardCases.Prompt(c);
                Match head = Regex.Match(prompt, @"every text of (\d+) to (\d+) letters that has only the letters (\w), (\w) and (\w)", RegexOptions.None, HardCases.Timeout);
                string letters = head.Groups[3].Value + head.Groups[4].Value + head.Groups[5].Value;
                List<string> rules = Regex.Matches(prompt.Split("Strings that must match")[0], "^- (.*)$", RegexOptions.Multiline, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
                CoreAssert.Equal(Level(c), rules.Count, c.CaseId + " rules");
                Regex pattern = new Regex("^(?:" + HardCases.One(HardCases.Reference(c), "ANSWER: `(.*)`") + ")$", RegexOptions.CultureInvariant, HardCases.Timeout);
                int least = Int32.Parse(head.Groups[1].Value, CultureInfo.InvariantCulture);
                List<string> texts = new List<string> { "" };
                for (int length = 1; length <= 6; length++)
                {
                    texts = texts.SelectMany(t => letters.Select(l => t + l)).ToList();
                    if (length < least - 1) continue;
                    foreach (string t in texts) CoreAssert.Equal(length >= least && rules.All(r => Meets(r, t)), pattern.IsMatch(t), c.CaseId + " " + t + " for " + pattern);
                }
                Dictionary<string, string> args = HardCases.Check(c).Args!;
                int most = Int32.Parse(head.Groups[2].Value, CultureInfo.InvariantCulture);
                foreach (string t in args["positives"].Split('\n')) CoreAssert.True(t.Length >= least && t.Length <= most && t.All(letters.Contains) && rules.All(r => Meets(r, t)), c.CaseId + " must match " + t);
                foreach (string t in args["negatives"].Split('\n')) CoreAssert.True(t.Length < least || t.Length > most || !t.All(letters.Contains) || !rules.All(r => Meets(r, t)), c.CaseId + " must not match " + t);
            }
        }

        // A rule of a text, read from its sentence, with loops instead of patterns.
        private static bool Meets(string rule, string text)
        {
            string[] words = rule.TrimEnd('.').Split(' ');
            if (rule.StartsWith("The number of", StringComparison.Ordinal)) return text.Split(words[3][0]).Length % 2 == 1;
            if (rule.StartsWith("It has exactly", StringComparison.Ordinal)) return text.Split(words[^1][0]).Length == (words[3] == "one" ? 2 : 3);
            if (rule.Contains("followed directly by", StringComparison.Ordinal)) return !Enumerable.Range(1, text.Length - 1).Any(i => text[i - 1] == words[1][0] && text[i] == words[^1][0]);
            if (rule.StartsWith("The first and the last", StringComparison.Ordinal)) return text[0] == text[text.Length - 1];
            if (rule.Contains("from the end", StringComparison.Ordinal)) return new string(text.Reverse().ToArray())[words[1] == "second" ? 1 : words[1] == "third" ? 2 : 3] == words[^1][0];
            if (rule.StartsWith("After every", StringComparison.Ordinal)) return Enumerable.Range(0, text.Length).All(i => text[i] != words[2].TrimEnd(',')[0] || text.Substring(i + 1).Contains(words[5][0], StringComparison.Ordinal));
            if (rule.StartsWith("No letter", StringComparison.Ordinal)) return Enumerable.Range(1, text.Length - 1).All(i => text[i - 1] != text[i]);
            char a = words[5][0];
            char b = words[10].TrimEnd(',')[0];
            string order = new string(text.Where(l => l == a || l == b).ToArray());
            return order.Contains(b, StringComparison.Ordinal) && order[0] == a;
        }

        private static async Task BugProgramsAsync(CancellationToken token)
        {
            int read = 0;
            foreach (string id in new string[] { "code.bug", "code.bug.none" })
            {
                foreach (CaseInstance c in (await HardCases.Make(id, 1000, 14, token).ConfigureAwait(false)).Where(c => Level(c) > 1))
                {
                    string prompt = HardCases.Prompt(c);
                    Match test = Regex.Match(prompt, @"Test: `\w+\(\[(.*?)\]\)` should return (\d+), but it returns (\d+)\.", RegexOptions.None, HardCases.Timeout);
                    List<string> order = Regex.Matches(HardCases.One(prompt, @"` calls (.*?) in this order"), "`(\\w+)`", RegexOptions.None, HardCases.Timeout).Select(m => m.Groups[1].Value).ToList();
                    List<long> values = test.Groups[1].Value.Split(',').Select(v => Int64.Parse(v, CultureInfo.InvariantCulture)).ToList();
                    foreach (string f in order) values = BugFunctions.Apply(f, HardCases.One(prompt, @"(?m)^- `" + f + @"\(xs\)` ([^\n]*)"), values);
                    CoreAssert.Equal(test.Groups[id == "code.bug" ? 2 : 3].Value, values[0].ToString(CultureInfo.InvariantCulture), c.CaseId + " by the sentences");
                    if (id != "code.bug" || c.Parameters["language"] != "python") continue;
                    read++;
                    // Run function by function as printed: all but one do what their sentence says for the values that reach them.
                    string code = Regex.Replace(HardCases.One(prompt, "```python\\n(.*?)\\n```"), @"(?m)^\s*\d+ \| ", "", RegexOptions.None, HardCases.Timeout);
                    values = test.Groups[1].Value.Split(',').Select(v => Int64.Parse(v, CultureInfo.InvariantCulture)).ToList();
                    List<string> broken = new List<string>();
                    foreach (string f in order)
                    {
                        List<long> want = BugFunctions.Apply(f, HardCases.One(prompt, @"(?m)^- `" + f + @"\(xs\)` ([^\n]*)"), values);
                        List<long> got = HardCases.Numbers(Waffle.Generators.Code.Script.ScriptHost.Run(code, f, "[[" + String.Join(",", values) + "]]"));
                        if (!want.SequenceEqual(got)) broken.Add(f);
                        values = got;
                    }
                    CoreAssert.Equal(test.Groups[3].Value, values[0].ToString(CultureInfo.InvariantCulture), c.CaseId + " as printed");
                    CoreAssert.Equal(c.Parameters["shape"], String.Join(" ", broken), c.CaseId + " functions that break their sentence");
                }
            }
            CoreAssert.True(read > 200, "Python programs read: " + read);
        }
    }
}
