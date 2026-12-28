namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Code.Algorithm;
    using Waffle.Generators.Code.Steps;
    using Waffle.Graders;
    using Waffle.Hashing;

    /// <summary>
    /// code.program with the stepProgram checker, and code.algorithm: hidden results and answers agree with a second
    /// solution written from the prompt, and hostile programs end quickly with a clear result.
    /// </summary>
    public static class CodeProgrammingTests
    {
        private const string _Suite = "Generators-CodeProgramming";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.program, the stepProgram checker and code.algorithm", new List<TestCaseDescriptor>
            {
                Case("Operations", "Every operation gives the table worked out by hand", Operations),
                Case("Formatting", "Programs pass in a fence, without one, with comments, trailing commas and text around", Formatting),
                Case("BrokenPrograms", "Every broken program fails with a message that names the problem", BrokenPrograms),
                Case("Hostile", "Deep nesting, huge numbers, endless joins and long programs end quickly with a clear result", Hostile),
                Case("Limits", "Each limit stops a run, and limits outside their range are refused", Limits),
                Case("BadChecks", "A check with missing or broken arguments is refused", BadChecks),
                Case("Guards", "Null and out of range arguments are refused", Guards),
                new TestCaseDescriptor(_Suite, "ProgramTasks", "The expected tables agree with a second solution of every task, and the example is the shown one", ProgramTasksAsync),
                new TestCaseDescriptor(_Suite, "ProgramSlips", "The hidden tables catch every program with one slip", ProgramSlipsAsync),
                new TestCaseDescriptor(_Suite, "AlgorithmBruteForce", "Every algorithm answer agrees with trying all possibilities", AlgorithmBruteForceAsync),
                Case("AlgorithmFamilies", "Every family gives problems that its shortcuts get wrong, for many seeds", AlgorithmFamilies)
            });
        }

        private static void Operations()
        {
            Expect("1,b,4|3,a,4", "[{\"step\":\"k\",\"field\":\"n\",\"is\":\">=\",\"value\":4}]", "n");
            Expect("2,a,2|3,a,4", "[{\"step\":\"k\",\"field\":\"key\",\"is\":\"==\",\"value\":\"a\"}]", "text");
            Expect("1,b,4|3,a,4", "[{\"step\":\"k\",\"field\":\"n\",\"is\":\"!=\",\"column\":\"id\"}]", "another column");
            Expect("2,a,2", "[{\"step\":\"k\",\"field\":\"n\",\"is\":\"<=\",\"column\":\"id\"}]", "column at the limit");
            Expect("2,a,2|1,b,4|3,a,4", "[{\"step\":\"s\",\"by\":\"n\",\"order\":\"up\"}]", "a sort keeps the order of equal rows");
            Expect("1,b,4|3,a,4|2,a,2", "[{\"step\":\"s\",\"by\":\"n\",\"order\":\"down\"}]", "also downwards");
            Expect("1,b,4", "[{\"step\":\"t\",\"count\":1}]", "take");
            Expect("", "[{\"step\":\"t\",\"count\":0}]", "take none");
            Expect("1,b,4|2,a,2|3,a,4", "[{\"step\":\"t\",\"count\":99}]", "take more than there are");
            Expect("1,b,10|2,a,5.5|3,a,10", "[{\"step\":\"d\",\"make\":\"n\",\"left\":\"n\",\"sign\":\"*\",\"right\":2.25},{\"step\":\"d\",\"make\":\"n\",\"left\":\"n\",\"sign\":\"+\",\"right\":1}]", "derive replaces a column");
            Expect("b,4|a,6", "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"n\",\"using\":\"sum\",\"of\":\"n\"}]", "sum");
            Expect("b,1|a,2", "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"n\",\"using\":\"count\"}]", "count");
            Expect("b,4|a,4", "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"n\",\"using\":\"max\",\"of\":\"n\"}]", "max");
            Expect("b,1|a,2", "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"n\",\"using\":\"min\",\"of\":\"id\"}]", "min");
            Expect("2,a,2,7|3,a,4,7", "[{\"step\":\"j\",\"table\":\"side\",\"by\":\"key\"}]", "join drops rows without a match");
        }

        private static void Formatting()
        {
            const string program = "[{\"step\": \"k\", \"field\": \"n\", \"is\": \">\", \"value\": 3}]";
            foreach (string reply in new string[] { program, "```json\n" + program + "\n```", "```\n" + program + "\n```\nIt keeps two rows.", "First idea:\n```json\n[{\"step\":\"t\",\"count\":1}]\n```\nBetter:\n~~~\n" + program + "\n~~~", "The program is\n" + program + "\nand that is all.", "```json\r\n" + program.Replace(",", ",\r\n", StringComparison.Ordinal) + "\r\n```", "[\n  // rows above 3\n  " + program.Substring(1, program.Length - 2) + ",\n]", program.Replace("3}", "3.0}", StringComparison.Ordinal) })
                CoreAssert.Equal("pPP", Marks(Check(reply)), reply);
            CoreAssert.Equal("pFF", Marks(Check("[]")), "an empty program is a program, but a wrong one");
            CoreAssert.Equal("pPF", Marks(Check("[{\"step\":\"k\",\"field\":\"key\",\"is\":\"==\",\"value\":\"a\"}]")), "a program for the example only");
        }

        private static void BrokenPrograms()
        {
            foreach (string[] p in new string[][]
            {
                new string[] { "", "no JSON array" }, new string[] { "I would sort the rows.", "no JSON array" }, new string[] { "{\"step\":\"t\",\"count\":1}", "no JSON array" }, new string[] { "[{\"step\":\"t\",\"count\":1}", "not valid JSON" },
                new string[] { "[{'step':'t'}]", "not valid JSON" }, new string[] { "[1]", "step 1: not a JSON object" }, new string[] { "[{}]", "\"step\" is missing" }, new string[] { "[{\"step\":\"keep\"}]", "no operation 'keep'" },
                new string[] { "[{\"step\":\"t\",\"count\":1},{\"step\":\"t\"}]", "step 2: the key \"count\" is missing" }, new string[] { "[{\"step\":\"t\",\"count\":-1}]", "whole number" }, new string[] { "[{\"step\":\"t\",\"count\":1.5}]", "whole number" }, new string[] { "[{\"step\":\"t\",\"count\":\"2\"}]", "whole number" },
                new string[] { "[{\"step\":\"t\",\"count\":null}]", "text or a number" }, new string[] { "[{\"step\":\"t\",\"count\":1,\"x\":1}]", "no key 'x'" }, new string[] { "[{\"step\":\"k\",\"field\":\"n\",\"is\":\"=\",\"value\":1}]", "must be one of" },
                new string[] { "[{\"step\":\"k\",\"field\":\"n\",\"is\":\">\"}]", "either" }, new string[] { "[{\"step\":\"k\",\"field\":\"n\",\"is\":\">\",\"value\":1,\"column\":\"n\"}]", "either" }, new string[] { "[{\"step\":\"s\",\"by\":\"n\",\"order\":\"asc\"}]", "must be one of up down" },
                new string[] { "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"m\",\"using\":\"sum\"}]", "\"of\" is missing" }, new string[] { "[{\"step\":\"d\",\"make\":\"m\",\"left\":\"n\",\"sign\":\"/\",\"right\":2}]", "must be one of" }, new string[] { "[{\"step\":\"s\",\"by\":\"\",\"order\":\"up\"}]", "not empty" },
                new string[] { "[{\"step\":\"s\",\"by\":\"\\ud800\",\"order\":\"up\"}]", "" }
            })
            {
                List<CheckResult> r = Check(p[0]);
                CoreAssert.True(Marks(r) == "fFF" && r[0].Evidence!.Contains(p[1], StringComparison.Ordinal), p[0] + ": " + Marks(r) + " " + r[0].Evidence);
            }
            foreach (string[] p in new string[][]
            {
                new string[] { "[{\"step\":\"s\",\"by\":\"m\",\"order\":\"up\"}]", "step 1: there is no column 'm'" }, new string[] { "[{\"step\":\"k\",\"field\":\"key\",\"is\":\">\",\"value\":3}]", "cannot be compared" }, new string[] { "[{\"step\":\"d\",\"make\":\"m\",\"left\":\"key\",\"sign\":\"+\",\"right\":1}]", "is not a number" },
                new string[] { "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"m\",\"using\":\"sum\",\"of\":\"key\"}]", "is not a number" }, new string[] { "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"key\",\"using\":\"count\"}]", "another name" }, new string[] { "[{\"step\":\"j\",\"table\":\"none\",\"by\":\"key\"}]", "no table 'none'" },
                new string[] { "[{\"step\":\"g\",\"by\":\"key\",\"make\":\"m\",\"using\":\"count\"}]", "no column 'id'" }
            })
            {
                List<CheckResult> r = Check(p[0]);
                CoreAssert.True(Marks(r) == "pFF" && r[1].Evidence!.Contains(p[1], StringComparison.Ordinal), p[0] + ": " + Marks(r) + " " + r[1].Evidence);
            }
        }

        private static void Hostile()
        {
            Stopwatch time = Stopwatch.StartNew();
            string join = "{\"step\":\"j\",\"table\":\"main\",\"by\":\"key\"}";
            string grow = "{\"step\":\"d\",\"make\":\"n\",\"left\":\"n\",\"sign\":\"*\",\"right\":\"n\"}";
            string[][] programs = new string[][]
            {
                new string[] { new string('[', 100000), "" }, new string[] { "[" + new string('[', 5000) + new string(']', 5000) + "]", "not valid JSON" }, new string[] { "[" + String.Concat(Enumerable.Repeat("{\"a\":", 3000)) + "1" + new string('}', 3000) + "]", "not valid JSON" },
                new string[] { "[{\"step\":\"t\",\"count\":1e400}]", "too large" }, new string[] { "[{\"step\":\"t\",\"count\":99999999999}]", "whole number" }, new string[] { "[{\"step\":\"k\",\"field\":\"n\",\"is\":\">\",\"value\":" + new string('9', 5000) + "}]", "too large" },
                new string[] { "[" + String.Join(",", Enumerable.Repeat("{\"step\":\"t\",\"count\":1}", 41)) + "]", "more than 40 steps" }, new string[] { "[" + new string(' ', 30000) + "]", "longer than 20000" }, new string[] { "[{\"step\":\"" + new string('a', 300) + "\"}]", "longer than 200" },
                new string[] { "[" + String.Join(",", Enumerable.Repeat(join, 40)) + "]", "more than 2000 rows" }, new string[] { "[" + String.Join(",", Enumerable.Repeat(grow, 40)) + "]", "larger than" },
                new string[] { "[" + String.Join(",", Enumerable.Range(0, 40).Select(i => "{\"step\":\"d\",\"make\":\"c" + i + "\",\"left\":1,\"sign\":\"+\",\"right\":1}")) + "]", "more than 40 columns" }
            };
            // Four rows with the same key: every join with itself makes four times as many rows.
            StepTable same = new StepTable(new string[] { "id", "key", "n" });
            for (int i = 1; i <= 4; i++) same.Add(i, "a", 9);
            StepCase grows = new StepCase(new StepTable(new string[] { "id" }));
            grows.Tables["main"] = same;
            Dictionary<string, string> repeated = Args();
            repeated["cases"] = StepCaseFile.Write(new List<StepCase> { grows, grows });
            foreach (string[] p in programs)
            {
                Stopwatch one = Stopwatch.StartNew();
                List<CheckResult> r = Check(p[0], repeated);
                CoreAssert.True(Marks(r).EndsWith("FF", StringComparison.Ordinal) && r[1].Evidence!.Contains(p[1], StringComparison.Ordinal), p[1] + ": " + Marks(r) + " " + r[1].Evidence);
                CoreAssert.True(one.Elapsed < TimeSpan.FromSeconds(3), p[1] + " took " + one.Elapsed);
            }
            CoreAssert.True(Marks(Check(String.Concat(Enumerable.Repeat("```\n[\n", 50000)))).EndsWith("FF", StringComparison.Ordinal), "many fences");
            CoreAssert.True(time.Elapsed < TimeSpan.FromSeconds(10), "took " + time.Elapsed);
        }

        private static void Limits()
        {
            Dictionary<string, StepTable> tables = Tables();
            StepInstruction join = new StepInstruction { Kind = StepKindEnum.Join, Other = "main", Field = "key" };
            StepInstruction sort = new StepInstruction { Kind = StepKindEnum.Sort, Field = "n", Operator = "up" };
            Stops(new StepLimits { MaxSteps = 1 }, "more than 1 steps", sort, sort);
            Stops(new StepLimits { MaxRows = 4 }, "more than 4 rows", join);
            Stops(new StepLimits { MaxWork = 50 }, "too much work", sort, sort);
            Stops(new StepLimits { MaxTime = TimeSpan.FromTicks(1) }, "longer than", Enumerable.Repeat(sort, 40).ToArray());
            Stops(new StepLimits { MaxColumns = 3 }, "more than 3 columns", new StepInstruction { Kind = StepKindEnum.Derive, Field = "m", Operator = "+" });
            foreach (int bad in new int[] { Int32.MinValue, -1, 0, Int32.MaxValue })
            {
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxSteps = bad }, "steps");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxRows = bad }, "rows");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxColumns = bad }, "columns");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxWork = bad }, "work");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxTextLength = bad }, "text");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxProgramLength = bad }, "program");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepLimits { MaxTime = TimeSpan.FromMinutes(bad == Int32.MaxValue ? 2 : Math.Max(bad, -5)) }, "time");
            }

            void Stops(StepLimits limits, string message, params StepInstruction[] steps)
            {
                StepProgramException e = CoreAssert.Throws<StepProgramException>(() => new StepProgramRunner(limits).Run(steps, tables, "main"), message);
                CoreAssert.True(e.Message.Contains(message, StringComparison.Ordinal), message + ": " + e.Message);
            }
        }

        private static void BadChecks()
        {
            foreach (string name in new string[] { "names", "start", "cases" })
            {
                foreach (string? value in new string?[] { null, "", name == "names" ? "a,b,c" : name == "cases" ? "[]" : "" })
                {
                    Dictionary<string, string> args = Args();
                    if (value == null) args.Remove(name);
                    else args[name] = value;
                    CoreAssert.Throws<GraderException>(() => Check("[]", args), name + " = " + value);
                }
            }
            foreach (string cases in new string[] { "{", "{}", "[1,2]", "[{\"tables\":{}}]", "[{\"tables\":{},\"expected\":{\"columns\":[\"a\"],\"rows\":[[1,2]]}}]", "[{\"tables\":{},\"expected\":{\"columns\":[\"a\"],\"rows\":[[true]]}}]" })
            {
                Dictionary<string, string> args = Args();
                args["cases"] = cases;
                CoreAssert.Throws<GraderException>(() => Check("[]", args), cases);
            }
            Dictionary<string, string> same = Args();
            same["names"] = "k,d,s,t,g,k";
            CoreAssert.Throws<GraderException>(() => Check("[]", same), "the same name twice");
        }

        private static void Guards()
        {
            CoreAssert.Throws<ArgumentNullException>(() => new StepProgramChecker().Check(null!), "context");
            CoreAssert.Throws<ArgumentNullException>(() => new StepProgramRunner(null!), "limits");
            CoreAssert.Throws<ArgumentNullException>(() => new StepProgramRunner(new StepLimits()).Run(null!, Tables(), "main"), "steps");
            CoreAssert.Throws<ArgumentNullException>(() => new StepProgramRunner(new StepLimits()).Run(new List<StepInstruction>(), null!, "main"), "tables");
            CoreAssert.Throws<ArgumentNullException>(() => new StepValue(null!), "text");
            CoreAssert.Throws<ArgumentNullException>(() => StepProgramReader.Find(null!), "reply");
            CoreAssert.Throws<ArgumentException>(() => new StepTable(new string[] { "a" }).Add(1, 2), "too many values");
            CoreAssert.Throws<ArgumentException>(() => new StepTable(new string[] { "a" }).Add(1.5), "wrong type");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepInstruction { Count = -1 }, "count");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepInstruction { Kind = (StepKindEnum)77 }, "kind");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new StepInstruction().WithCount(-1), "changed count");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => StepTasks.Build(new SeededRandom(1), StepTasks.Domains[0], StepTasks.Count), "family");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => StepTasks.Tables(new SeededRandom(1), StepTasks.Domains[0], 101), "rows");
            CoreAssert.Throws<ArgumentException>(() => new AlgorithmProblem("a", "b", "c"), "no shortcut");
            foreach (IAlgorithmFamily family in CodeAlgorithmGenerator.Families) CoreAssert.Throws<ArgumentNullException>(() => family.Build(null!, 1), family.Id);
        }

        private static async Task ProgramTasksAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await CodeTaskTests.CasesAsync("code.program", 1000, 51, token).ConfigureAwait(false))
            {
                string prompt = c.Sessions[0].Turns[0].User;
                Dictionary<string, string> args = c.Graders[0].Checks[0].Args!;
                List<StepCase> cases = StepCaseFile.Read(args["cases"]);
                CoreAssert.Equal(CodeProgramGenerator.HiddenCases + 1, cases.Count, c.CaseId + " tables");
                CoreAssert.True(prompt.Contains("Result:\n```\n" + cases[0].Expected.ToText() + "```", StringComparison.Ordinal) && cases[0].Tables.All(t => prompt.Contains(t.Key + ":\n```\n" + t.Value.ToText() + "```", StringComparison.Ordinal)), c.CaseId + " shows the example");
                CoreAssert.True(args["names"].Split(',').All(n => Regex.Matches(prompt, "\"step\": \"" + n + "\"").Count == 1), c.CaseId + " explains every operation once");
                CoreAssert.Equal(0, cases[1].Tables[args["start"]].Rows.Count, c.CaseId + " has an empty table");
                string task = Regex.Match(prompt, "The task: (.*)").Groups[1].Value;
                foreach (StepCase k in cases) CoreAssert.Equal(Solve(c.Parameters["family"], task, k.Tables[args["start"]], k.Tables.Single(t => t.Key != args["start"]).Value), String.Join("|", k.Expected.Rows.Select(r => String.Join(",", r.Select(v => v.Show())))), c.CaseId + " " + task);
            }
        }

        private static async Task ProgramSlipsAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await CodeTaskTests.CasesAsync("code.program", 100, 52, token).ConfigureAwait(false))
            {
                Dictionary<string, string> args = c.Graders[0].Checks[0].Args!;
                Dictionary<StepKindEnum, string> names = Enum.GetValues<StepKindEnum>().ToDictionary(k => k, k => args["names"].Split(',')[(int)k]);
                List<StepInstruction> steps = StepProgramReader.Read(StepProgramReader.Find(c.Sessions[0].Turns[0].Reference.Text!)!, names, new StepLimits());
                List<List<StepInstruction>> slips = new StepTask("x", "x", new string[0], steps.ToArray()).Slips();
                CoreAssert.True(slips.Count >= steps.Count, c.CaseId + " slips");
                foreach (List<StepInstruction> slip in slips)
                {
                    List<CheckResult> r = Check(StepInstruction.Write(slip, names), args);
                    CoreAssert.True(r[2].Status == CheckStatusEnum.Failed, c.CaseId + " accepts\n" + StepInstruction.Write(slip, names));
                }
            }
        }

        private static async Task AlgorithmBruteForceAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await CodeTaskTests.CasesAsync("code.algorithm", 1000, 61, token).ConfigureAwait(false))
            {
                string prompt = c.Sessions[0].Turns[0].User;
                string answer = c.Graders[0].Checks[0].Expected![0];
                CoreAssert.Equal(BruteForce(c.Parameters["family"], prompt), answer, c.CaseId + "\n" + prompt);
            }
        }

        private static void AlgorithmFamilies()
        {
            CoreAssert.Equal("blocks shelf route order packing rooms", String.Join(" ", CodeAlgorithmGenerator.Families.Select(f => f.Id)), "families");
            foreach (IAlgorithmFamily family in CodeAlgorithmGenerator.Families)
            {
                List<AlgorithmProblem> problems = Enumerable.Range(0, 300).Select(i => family.Build(SeededRandom.From(i, "family", family.Id), i % 5 + 1)).ToList();
                int usable = problems.Count(p => !p.Shortcuts.Contains(p.Answer));
                CoreAssert.True(usable >= 15, family.Id + ": only " + usable + " of 300 problems need the rule");
                CoreAssert.True(problems.Where(p => !p.Shortcuts.Contains(p.Answer)).Select(p => p.Answer).Distinct().Count() >= 4, family.Id + " has few different answers");
            }
        }

        // Every task of code.program, solved from the numbers in its text.
        private static string Solve(string family, string task, StepTable main, StepTable side)
        {
            List<int> n = Regex.Matches(task, @"\d+").Select(m => Int32.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
            Dictionary<string, decimal> goal = side.Rows.ToDictionary(r => r[0].Text!, r => r[1].Number);
            Dictionary<string, decimal> least = side.Rows.ToDictionary(r => r[0].Text!, r => r[2].Number);
            IEnumerable<string> lines;
            switch (family)
            {
                case "topTotals":
                    lines = main.Rows.Where(r => r[2].Number >= n[0]).GroupBy(r => r[1].Text!).Select(g => new KeyValuePair<string, decimal>(g.Key, g.Sum(r => r[2].Number * r[3].Number))).OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Take(n[1]).Select(g => g.Key + "," + g.Value.ToString(CultureInfo.InvariantCulture));
                    break;
                case "belowGoal":
                    lines = goal.Where(g => main.Rows.Any(r => r[1].Text == g.Key)).Select(g => new KeyValuePair<string, decimal>(g.Key, g.Value - main.Rows.Where(r => r[1].Text == g.Key).Sum(r => r[2].Number * r[3].Number))).Where(g => g.Value > 0).OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "," + g.Value.ToString(CultureInfo.InvariantCulture));
                    break;
                case "amongLargest":
                    lines = main.Rows.OrderByDescending(r => r[2].Number * r[3].Number * 1000 - r[0].Number).Take(n[0]).GroupBy(r => r[1].Text!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "," + g.Count());
                    break;
                case "frequent":
                    lines = main.Rows.Where(r => r[3].Number > n[0]).GroupBy(r => r[1].Text!).Where(g => g.Count() >= n[1]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + "," + g.Count());
                    break;
                case "tooSmall":
                    lines = main.Rows.Where(r => least.ContainsKey(r[1].Text!) && r[2].Number < least[r[1].Text!]).OrderByDescending(r => (least[r[1].Text!] - r[2].Number) * 1000 - r[0].Number).Take(n[0]).Select(r => r[0].Show() + "," + (least[r[1].Text!] - r[2].Number).ToString(CultureInfo.InvariantCulture));
                    break;
                case "lowestPeak":
                    lines = main.Rows.Where(r => r[2].Number <= n[0]).GroupBy(r => r[1].Text!).OrderBy(g => g.Max(r => r[3].Number)).ThenBy(g => g.Key, StringComparer.Ordinal).Take(n[1]).Select(g => g.Key + "," + g.Max(r => r[3].Number).ToString(CultureInfo.InvariantCulture));
                    break;
                case "bandTotals":
                    lines = Totals(main.Rows.Where(r => r[2].Number >= n[0] && r[3].Number < n[1]), r => r[2].Number * r[3].Number).Where(g => g.Value > n[2]).OrderBy(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Select(Line);
                    break;
                case "surplus":
                    lines = Totals(main.Rows.Where(r => least.ContainsKey(r[1].Text!) && r[2].Number >= least[r[1].Text!]), r => r[2].Number * r[3].Number).Select(g => new KeyValuePair<string, decimal>(g.Key, g.Value - goal[g.Key])).Where(g => g.Value > 0).OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Take(n[0]).Select(Line);
                    break;
                case "peakPoints":
                    lines = main.Rows.OrderByDescending(r => r[2].Number * r[3].Number * 1000 - r[0].Number).Take(n[0]).Where(r => r[2].Number >= n[1] && least.ContainsKey(r[1].Text!)).GroupBy(r => r[1].Text!).Select(g => new KeyValuePair<string, decimal>(g.Key, least[g.Key] * g.Max(r => r[3].Number))).OrderBy(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Take(n[2]).Select(Line);
                    break;
                case "marginScore":
                    lines = Totals(main.Rows.Where(r => least.ContainsKey(r[1].Text!) && r[2].Number * r[3].Number - least[r[1].Text!] > n[0]).OrderByDescending(r => (r[2].Number * r[3].Number - least[r[1].Text!]) * 1000 - r[0].Number).Take(n[1]), r => r[2].Number * r[3].Number - least[r[1].Text!])
                        .Where(g => g.Value < goal[g.Key]).Select(g => new KeyValuePair<string, decimal>(g.Key, n[2] * (goal[g.Key] - g.Value) + g.Value)).OrderByDescending(g => g.Value).ThenBy(g => g.Key, StringComparer.Ordinal).Take(n[3]).Select(Line);
                    break;
                case "commonCounts":
                    lines = main.Rows.OrderBy(r => r[2].Number * r[3].Number * 1000 + r[0].Number).Take(n[0]).Where(r => r[3].Number <= n[1]).GroupBy(r => r[1].Text!).Where(g => least.ContainsKey(g.Key) && g.Count() <= least[g.Key]).GroupBy(g => g.Count()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key + "," + g.Count());
                    break;
                default:
                    throw new InvalidOperationException("Unknown family " + family);
            }
            return String.Join("|", lines);
        }

        private static IEnumerable<KeyValuePair<string, decimal>> Totals(IEnumerable<StepValue[]> rows, Func<StepValue[], decimal> value)
        {
            return rows.GroupBy(r => r[1].Text!).Select(g => new KeyValuePair<string, decimal>(g.Key, g.Sum(value)));
        }

        private static string Line(KeyValuePair<string, decimal> row)
        {
            return row.Key + "," + row.Value.ToString(CultureInfo.InvariantCulture);
        }

        // Every problem of code.algorithm, solved from its text by trying all possibilities or by following it literally.
        private static string BruteForce(string family, string prompt)
        {
            switch (family)
            {
                case "blocks":
                    List<int[]> runs = Regex.Matches(prompt, @"^- (\d+) to (\d+)$", RegexOptions.Multiline).Select(m => new int[] { Int(m, 1), Int(m, 2) }).ToList();
                    int pause = Int(Regex.Match(prompt, @"shorter than (\d+) minutes"), 1);
                    int start = Int(Regex.Match(prompt, @"Each block costs (\d+)"), 1);
                    // Join groups until no two belong together.
                    List<List<int[]>> blocks = runs.Select(r => new List<int[]> { r }).ToList();
                    for (bool joined = true; joined;)
                    {
                        joined = false;
                        for (int a = 0; a < blocks.Count && !joined; a++)
                        {
                            for (int b = a + 1; b < blocks.Count && !joined; b++)
                            {
                                if (!blocks[a].Any(x => blocks[b].Any(y => Math.Max(x[0], y[0]) - Math.Min(x[1], y[1]) < pause))) continue;
                                blocks[a].AddRange(blocks[b]);
                                blocks.RemoveAt(b);
                                joined = true;
                            }
                        }
                    }
                    return blocks.Sum(b => start + b.Max(r => r[1]) - b.Min(r => r[0])).ToString(CultureInfo.InvariantCulture);
                case "shelf":
                    int places = Int(Regex.Match(prompt, @"with (\d+) places"), 1);
                    string[] requests = Regex.Match(prompt, @"^[A-Z]( [A-Z])+$", RegexOptions.Multiline).Value.Split(' ');
                    string[] reserved = Regex.Match(prompt, @"Reserved books \(([^)]*)\)").Groups[1].Value.Split(", ");
                    HashSet<string> shelf = new HashSet<string>();
                    int fetches = 0;
                    for (int i = 0; i < requests.Length; i++)
                    {
                        if (shelf.Contains(requests[i])) continue;
                        fetches++;
                        int now = i;
                        if (shelf.Count == places) shelf.Remove(shelf.Except(reserved).MinBy(b => Array.LastIndexOf(requests, b, now))!);
                        shelf.Add(requests[i]);
                    }
                    return fetches.ToString(CultureInfo.InvariantCulture);
                case "route":
                    List<Match> links = Regex.Matches(prompt, @"^- (\w+) - (\w+): (\w+), (\d+)$", RegexOptions.Multiline).ToList();
                    Match ends = Regex.Match(prompt, @"cheapest route from (\w+) to (\w+)");
                    return Routes(links, ends.Groups[1].Value, ends.Groups[2].Value, "", new List<string> { ends.Groups[1].Value }, Int(Regex.Match(prompt, @"on the way costs (\d+) extra"), 1)).ToString(CultureInfo.InvariantCulture);
                case "order":
                    List<Match> tasks = Regex.Matches(prompt, @"^- ([A-Z]): (\d) hours?(?:, after (.*))?$", RegexOptions.Multiline).ToList();
                    List<string> done = new List<string>();
                    while (done.Count < tasks.Count)
                    {
                        List<Match> ready = tasks.Where(t => !done.Contains(t.Groups[1].Value) && (!t.Groups[3].Success || t.Groups[3].Value.Split(" and ").All(done.Contains))).ToList();
                        int shortest = ready.Min(t => Int(t, 2));
                        done.Add(ready.Where(t => Int(t, 2) == shortest).Select(t => t.Groups[1].Value).Max(StringComparer.Ordinal)!);
                    }
                    return String.Join(" ", done);
                case "packing":
                    List<Match> things = Regex.Matches(prompt, @"^- \w+: (\d+) kg, value (\d+)(, fragile)?$", RegexOptions.Multiline).ToList();
                    int limit = Int(Regex.Match(prompt, @"carries (\d+) kg"), 1);
                    int fragile = Int(Regex.Match(prompt, @"at most (\d+) fragile"), 1);
                    return Enumerable.Range(0, 1 << things.Count).Select(set => things.Where((t, i) => (set >> i & 1) > 0).ToList())
                        .Where(b => b.Sum(t => Int(t, 1)) <= limit && b.Count(t => t.Groups[3].Success) <= fragile).Max(b => b.Sum(t => Int(t, 2))).ToString(CultureInfo.InvariantCulture);
                case "rooms":
                    List<Match> meetings = Regex.Matches(prompt, @"^- (\d\d):(\d\d) to (\d\d):(\d\d), (.*)$", RegexOptions.Multiline).ToList();
                    return Rooms(meetings, 0, new List<Match>(), Int(Regex.Match(prompt, @"cleaned for (\d+) minutes"), 1), meetings.Count).ToString(CultureInfo.InvariantCulture);
                default:
                    throw new InvalidOperationException("Unknown family " + family);
            }
        }

        private static int Routes(List<Match> links, string at, string end, string kind, List<string> seen, int change)
        {
            if (at == end) return 0;
            int best = 1000000;
            foreach (Match l in links)
            {
                string next = l.Groups[1].Value == at ? l.Groups[2].Value : l.Groups[2].Value == at ? l.Groups[1].Value : "";
                if (next.Length < 1 || seen.Contains(next)) continue;
                int cost = Int(l, 4) + (kind.Length > 0 && kind != l.Groups[3].Value ? change : 0);
                best = Math.Min(best, cost + Routes(links, next, end, l.Groups[3].Value, seen.Append(next).ToList(), change));
            }
            return best;
        }

        // Puts each meeting, by start, into every room that is ready for it and into a new one. "last" has the last meeting
        // of each room.
        private static int Rooms(List<Match> meetings, int index, List<Match> last, int clean, int best)
        {
            if (last.Count >= best) return best;
            if (index == meetings.Count) return last.Count;
            Match m = meetings[index];
            for (int r = 0; r <= last.Count; r++)
            {
                if (r < last.Count && Int(m, 1) * 60 + Int(m, 2) < Int(last[r], 3) * 60 + Int(last[r], 4) + (m.Groups[5].Value == last[r].Groups[5].Value ? 0 : clean)) continue;
                List<Match> next = new List<Match>(last);
                if (r < last.Count) next[r] = m;
                else next.Add(m);
                best = Math.Min(best, Rooms(meetings, index + 1, next, clean, best));
            }
            return best;
        }

        private static int Int(Match match, int group)
        {
            return Int32.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        }

        private static Dictionary<string, StepTable> Tables()
        {
            StepTable main = new StepTable(new string[] { "id", "key", "n" });
            main.Add(1, "b", 4);
            main.Add(2, "a", 2);
            main.Add(3, "a", 4);
            StepTable side = new StepTable(new string[] { "key", "goal" });
            side.Add("a", 7);
            side.Add("c", 9);
            return new Dictionary<string, StepTable> { ["main"] = main, ["side"] = side };
        }

        private static void Expect(string rows, string program, string what)
        {
            Dictionary<StepKindEnum, string> names = Enum.GetValues<StepKindEnum>().ToDictionary(k => k, k => "kdstgj".Substring((int)k, 1));
            StepTable got = new StepProgramRunner(new StepLimits()).Run(StepProgramReader.Read(program, names, new StepLimits()), Tables(), "main");
            CoreAssert.Equal(rows, String.Join("|", got.Rows.Select(r => String.Join(",", r.Select(v => v.Show())))), what);
        }

        // The task is to keep the rows with n above 3. In the example those are the rows with the key a.
        private static Dictionary<string, string> Args()
        {
            List<StepCase> cases = new List<StepCase>();
            for (int i = 0; i < 2; i++)
            {
                StepTable main = new StepTable(new string[] { "id", "key", "n" });
                main.Add(1, i == 0 ? "a" : "b", 4);
                main.Add(2, i == 0 ? "b" : "a", 2);
                StepTable expected = new StepTable(new string[] { "id", "n" });
                expected.Add(1, 4);
                StepCase c = new StepCase(expected);
                c.Tables["main"] = main;
                cases.Add(c);
            }
            return new Dictionary<string, string> { ["names"] = "k,d,s,t,g,j", ["start"] = "main", ["cases"] = StepCaseFile.Write(cases) };
        }

        private static List<CheckResult> Check(string reply)
        {
            return Check(reply, Args());
        }

        private static List<CheckResult> Check(string reply, Dictionary<string, string> args)
        {
            return new StepProgramChecker().Check(new CheckerContext { Check = new CheckSpec { Id = "p", Checker = StepProgramChecker.CheckerName, Args = args }, Response = reply });
        }

        // P and F for passed and failed; small letters for results that do not count.
        private static string Marks(List<CheckResult> results)
        {
            return String.Concat(results.Select(r => r.Status == CheckStatusEnum.Passed ? (r.Required ? "P" : "p") : r.Required ? "F" : "f"));
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }
    }
}
