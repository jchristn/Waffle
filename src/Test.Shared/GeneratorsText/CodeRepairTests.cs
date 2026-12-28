namespace Test.Shared.GeneratorsText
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
    using Waffle.Generators.Code;
    using Waffle.Generators.Code.Locate;
    using Waffle.Generators.Code.Patch;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// code.patch, code.patch.none and code.locate: the programs do what the prompt says by a second implementation, and
    /// every case has one right answer. Also the small language that the programs are written in.
    /// </summary>
    public static class CodeRepairTests
    {
        private const string _Suite = "Generators-CodeRepair";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.repair programs and answers", new List<TestCaseDescriptor>
            {
                Case("SketchByHand", "Programs return the values worked out by hand and show the same in JavaScript", SketchByHand),
                Case("SketchRefuses", "What Python and JavaScript do differently, endless work and broken source are refused", SketchRefuses),
                Case("SketchGuards", "Null and lines outside the program are refused", SketchGuards),
                Case("PatchShapes", "Every patch function does what its sentence says, by a second implementation", PatchFunctions),
                Case("PatchSlips", "Every slip parses in both languages, changes one line, and most change a result", PatchSlips),
                new TestCaseDescriptor(_Suite, "PatchOneAnswer", "Exactly one patch, or none in the control, is right for 300 inputs, and one test breaks", PatchOneAnswerAsync),
                Case("LocateModules", "Every module follows its rule by a second implementation, and every slip breaks it", LocateModules),
                new TestCaseDescriptor(_Suite, "LocateOneAnswer", "The rules give the result the user expects, and only the planted line explains the wrong one", LocateOneAnswerAsync)
            });
        }

        private static void SketchByHand()
        {
            SketchProgram p = SketchProgram.FromText("def f(values, n):\r\n    total = 0\r\n    for i in range(1, len(values)):\r\n        if values[i] % 2 == 0 and not values[i] > n:\r\n            total += values[i] * (n - 1)\r\n        else:\r\n            total = -(-total // 2)\r\n    return total\r\n");
            CoreAssert.Equal(21L, p.Number("f", List(9, 4, 5, 6), 6L)!.Value - 19L, "4 * 5 = 20, halved 10, plus 30, minus 19");
            CoreAssert.Equal("function f(values, n) {|  let total = 0;|  for (let i = 1; i < values.length; i++) {|    if (values[i] % 2 === 0 && !(values[i] > n)) {|      total += values[i] * (n - 1);|    } else {|      total = -Math.floor(-total / 2);|    }|  }|  return total;|}",
                String.Join("|", p.Listing(CodeLanguageEnum.JavaScript).Lines), "JavaScript");
            CoreAssert.Equal(7, p.Listing(CodeLanguageEnum.JavaScript).LineOf(7), "line of the else branch");
            CoreAssert.Equal(10, p.Listing(CodeLanguageEnum.JavaScript).LineOf(8), "line of the return");
            SketchProgram text = SketchProgram.FromText("def g(text):\n    parts = []\n    for part in text.split(\";\"):\n        parts.append(int(part.strip()))\n    if parts == [1, 20]:\n        return \"x\" + str(max(parts[0], parts[1])).rjust(4, \"0\")\n    return str(min(abs(-3), 9))");
            CoreAssert.Equal("x0020", (string)text.Run("g", " 1 ; 20")!, "text functions");
            CoreAssert.Equal("3", (string)text.Run("g", "1;2")!, "other branch");
            CoreAssert.True(text.Listing(CodeLanguageEnum.JavaScript).Lines.Contains("  if (String(parts) === \"1,20\") {"), "lists are compared by their text");
            SketchProgram precedence = SketchProgram.FromText("def h(a, b):\n    return a - (b - 1) - a * (b + 2) // 3 % 5 + (a + b) // 2");
            CoreAssert.Equal(10L - 3 - 60 / 3 % 5 + 7, precedence.Number("h", 10L, 4L)!.Value, "precedence");
            CoreAssert.Equal("  return a - (b - 1) - Math.floor(a * (b + 2) / 3) % 5 + Math.floor((a + b) / 2);", precedence.Listing(CodeLanguageEnum.JavaScript).Lines[1], "brackets");
        }

        private static void SketchRefuses()
        {
            foreach (string body in new string[] { "return a[3]", "return a[0 - 1]", "return (0 - 5) % 3", "return 5 // 0", "return b", "return a + 1", "return a == 1", "return 9007199254740992 + 1", "return 4000000000 * 4000000000", "return int(\"1.5\")", "return other(a)", "return f(a)", "return \"a\".lower()", "for i in range(9000000):\n        c = i\n    return 1" })
                CoreAssert.Throws<SketchException>(() => SketchProgram.FromText("def f(a):\n    " + body).Run("f", List(1, 2)), body);
            foreach (string source in new string[] { "x = 1", "def f(a):", "def f(a):\nreturn 1", "def f(a):\n    if a:\n    return 1", "def f(a):\n    else:\n        return 1", "def f(a):\n    return (1", "def f(a):\n    return 1 1", "def f(a):\n    return 'x'", "def f(a):\n      return 1", "def f(a):\n    return", "def f(a:\n    return 1", "def f(a):\n    for i in range(1, 2, 3):\n        return 1" })
                CoreAssert.Throws<SketchException>(() => SketchProgram.FromText(source), source);
            CoreAssert.True(SketchProgram.FromText("def f(a):\n    a = 1").Run("f", 2L) == null, "a function without return gives nothing");
            CoreAssert.True(SketchProgram.FromText("def f(a):\n    a = 1").Number("f", 2L) == null, "and no number");
        }

        private static void SketchGuards()
        {
            SketchProgram p = SketchProgram.FromText("def f(a):\n    return a");
            CoreAssert.Throws<ArgumentNullException>(() => SketchProgram.FromText(null!), "source");
            CoreAssert.Throws<ArgumentNullException>(() => p.With(null!), "edit");
            CoreAssert.Throws<ArgumentNullException>(() => p.Run(null!), "name");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.With(new SketchEdit(3, "x")), "line after the end");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SketchEdit(0, "x"), "line 0");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.Insert(-1, "x"), "insert before the start");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.Insert(3, "x"), "insert after the end");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.Listing((CodeLanguageEnum)9), "language");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => p.Listing(CodeLanguageEnum.Python).LineOf(5), "unknown line");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SketchListing().Add("x", -1), "negative line");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SketchNode(SketchNodeEnum.Name, "x", 0, 0), "node line");
        }

        private static void PatchFunctions()
        {
            foreach (PatchShape shape in PatchShapes.All)
            {
                SketchProgram p = shape.Program("f");
                CoreAssert.Equal(0L, p.Number("f", List(), 3L)!.Value, shape.Id + " of an empty list");
                for (int i = 0; i < 600; i++)
                {
                    CodeInput input = shape.RandomInput(SeededRandom.From(i, shape.Id));
                    long limit = input.Argument!.Value;
                    CoreAssert.Equal(Purpose(shape.Id, input.Values, limit), p.Number("f", input.Values.Select(v => (object)v).ToList(), limit)!.Value, shape.Id + " " + input.Call("f"));
                }
            }
        }

        private static void PatchSlips()
        {
            foreach (PatchShape shape in PatchShapes.All)
            {
                SketchProgram good = shape.Program("f");
                List<CodeInput> inputs = Enumerable.Range(0, 200).Select(i => shape.RandomInput(SeededRandom.From(i, "slip", shape.Id))).ToList();
                int wrong = 0;
                foreach (SketchEdit e in shape.Edits)
                {
                    SketchProgram bad = good.With(e);
                    foreach (CodeLanguageEnum language in new CodeLanguageEnum[] { CodeLanguageEnum.Python, CodeLanguageEnum.JavaScript })
                    {
                        List<string> a = good.Listing(language).Lines;
                        List<string> b = bad.Listing(language).Lines;
                        CoreAssert.True(a.Count == b.Count && Enumerable.Range(0, a.Count).Count(i => a[i] != b[i]) == 1, shape.Id + ": " + e.Text + " changes one line of " + language);
                    }
                    if (inputs.Any(i => bad.Number("f", i.Values.Select(v => (object)v).ToList(), i.Argument!.Value) != Purpose(shape.Id, i.Values, i.Argument!.Value))) wrong++;
                }
                CoreAssert.True(wrong >= 8 && wrong >= shape.Edits.Count - 3, shape.Id + ": only " + wrong + " of " + shape.Edits.Count + " slips change a result");
            }
        }

        private static async Task PatchOneAnswerAsync(CancellationToken token)
        {
            int read = 0;
            foreach (string id in new string[] { "code.patch", "code.patch.none" })
            {
                foreach (CaseInstance c in await CodeTaskTests.CasesAsync(id, 160, 31, token).ConfigureAwait(false))
                {
                    string prompt = c.Sessions[0].Turns[0].User;
                    PatchShape shape = PatchShapes.All.Single(s => s.Id == c.Parameters["shape"]);
                    MatchCollection tests = Regex.Matches(prompt, @"^\d\. `\w+\(\[([\d, ]+)\], (\d+)\)` must return (\d+)\.(.*)$", RegexOptions.Multiline);
                    CoreAssert.Equal(4, tests.Count, c.CaseId + " tests");
                    foreach (Match t in tests) CoreAssert.Equal(Purpose(shape.Id, Numbers(t.Groups[1].Value), Number(t.Groups[2])), Number(t.Groups[3]), c.CaseId + " " + t.Value);
                    // The Python prompts can be run here as shown. JavaScript was compared with Node.js during development.
                    if (c.Parameters["language"] != "python") continue;
                    read++;
                    List<string> code = Block(prompt).Split('\n').Select(l => l.Substring(l.IndexOf('|', StringComparison.Ordinal) + 2)).ToList();
                    string name = Regex.Match(code[0], @"def (\w+)\(").Groups[1].Value;
                    List<List<string>> patched = new List<List<string>> { code };
                    foreach (Match m in Regex.Matches(prompt, @"^Patch [A-D]: (replace|insert after) line (\d+).*\n```python\n([^`]*)\n```", RegexOptions.Multiline))
                    {
                        List<string> lines = new List<string>(code);
                        int at = (int)Number(m.Groups[2]);
                        if (m.Groups[1].Value == "replace") lines.RemoveAt(--at);
                        lines.InsertRange(at, m.Groups[3].Value.Split('\n'));
                        patched.Add(lines);
                    }
                    CoreAssert.Equal(5, patched.Count, c.CaseId + " patches");
                    List<SketchProgram> programs = patched.Select(l => new SketchProgram(l)).ToList();
                    List<CodeInput> inputs = Enumerable.Range(0, 300).Select(i => shape.RandomInput(SeededRandom.From(i, "one", c.CaseId))).ToList();
                    foreach (Match t in tests) inputs.Add(new CodeInput { Values = Numbers(t.Groups[1].Value), Argument = Number(t.Groups[2]) });
                    string right = String.Concat(Enumerable.Range(1, 4).Where(k => inputs.All(i => Run(programs[k], name, i) == Purpose(shape.Id, i.Values, i.Argument!.Value))).Select(k => (char)('A' + k - 1)));
                    string breaks = String.Join(",", Enumerable.Range(1, 4).SelectMany(k => Enumerable.Range(0, 4).Where(t => Passes(programs[0], name, inputs[300 + t], tests[t]) && !Passes(programs[k], name, inputs[300 + t], tests[t]))).Select(t => t + 1));
                    CoreAssert.Equal(1, Enumerable.Range(0, 4).Count(t => !Passes(programs[0], name, inputs[300 + t], tests[t])), c.CaseId + " failing tests");
                    CoreAssert.True(c.Sessions[0].Turns[0].Reference.Text!.EndsWith("\nANSWER: " + (right.Length > 0 ? right : "NONE") + "\nBREAKS: " + breaks, StringComparison.Ordinal), c.CaseId + ": found " + right + " and " + breaks + "\n" + prompt);
                    CoreAssert.Equal(id == "code.patch" ? 1 : 0, right.Length, c.CaseId + " right patches");
                }
            }
            CoreAssert.True(read > 100, "Python prompts read: " + read);
        }

        private static void LocateModules()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, int> caught = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < 3000; i++)
            {
                LocatePipeline p = LocatePipelines.Random(SeededRandom.From(i, "modules"), i % 5 + 1);
                CoreAssert.True(p.Stages.Count == LocatePipelines.MinStages + 2 * (i % 5) && p.Stages.Count <= LocatePipelines.MaxStages, "number of modules");
                object value = p.Input;
                foreach (LocateStage s in p.Stages)
                {
                    object want = Rule(s, p.Id, value);
                    CoreAssert.Equal(Show(want), Show(s.Program.Run(s.Function, value)), s.File + ": " + s.Rule + " for " + Show(value));
                    seen.Add(s.File);
                    foreach (SketchEdit slip in s.Slips)
                    {
                        string key = p.Id + " " + s.File + " " + s.Slips.ToList().IndexOf(slip);
                        caught.TryAdd(key, 0);
                        if (Show(s.Program.With(slip).Run(s.Function, value)) != Show(want)) caught[key]++;
                    }
                    value = want;
                }
            }
            CoreAssert.True(LocatePipelines.Files.All(seen.Contains) && seen.Count == LocatePipelines.Files.Count, "all modules are used: " + String.Join(" ", seen));
            CoreAssert.True(caught.All(c => c.Value > 0), "slips that never break a rule: " + String.Join(", ", caught.Where(c => c.Value < 1).Select(c => c.Key)));
        }

        private static async Task LocateOneAnswerAsync(CancellationToken token)
        {
            int read = 0;
            foreach (CaseInstance c in await CodeTaskTests.CasesAsync("code.locate", 1000, 32, token).ConfigureAwait(false))
            {
                string prompt = c.Sessions[0].Turns[0].User;
                Match report = Regex.Match(prompt, "For `(.*?)` the program shows (\\S+)\\. By the rules it must be (\\S+)\\.\"");
                List<string> rules = Regex.Matches(prompt, @"^\d+\. (.*)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
                object value = report.Groups[1].Value;
                List<string> files = rules.Select(FileOf).ToList();
                for (int i = 0; i < rules.Count; i++) value = Rule(new LocateStage(files[i], rules[i], "def f(x):\n    return x"), c.Parameters["shape"], value);
                CoreAssert.Equal(report.Groups[3].Value, (string)value, c.CaseId + " by the rules");
                CoreAssert.True(report.Groups[2].Value != report.Groups[3].Value, c.CaseId + " shows a wrong result");
                if (c.Parameters["language"] != "python") continue;
                read++;
                // Run the modules as shown: all but one follow their rule on the way, and that one is the answer.
                Dictionary<string, SketchProgram> shown = new Dictionary<string, SketchProgram>(StringComparer.Ordinal);
                foreach (Match m in Regex.Matches(prompt, @"^(\w+)\.py\n```python\n([^`]*)\n```", RegexOptions.Multiline)) shown[m.Groups[1].Value] = new SketchProgram(m.Groups[2].Value.Split('\n').Select(l => l.Substring(l.IndexOf('|', StringComparison.Ordinal) + 2)));
                CoreAssert.Equal(rules.Count + 1, shown.Count, c.CaseId + " files");
                List<string> broken = new List<string>();
                object actual = report.Groups[1].Value;
                for (int i = 0; i < rules.Count; i++)
                {
                    SketchProgram program = shown[files[i]];
                    object next = program.Run(program.Lines[0].Split(' ', '(')[1], actual)!;
                    if (Show(next) != Show(Rule(new LocateStage(files[i], rules[i], "def f(x):\n    return x"), c.Parameters["shape"], actual))) broken.Add(files[i]);
                    actual = next;
                }
                CoreAssert.Equal(report.Groups[2].Value, (string)actual, c.CaseId + " as shown");
                CoreAssert.Equal(c.Parameters["file"], String.Join(",", broken), c.CaseId + " modules that break their rule");
            }
            CoreAssert.True(read > 100, "Python prompts read: " + read);
        }

        // The purpose of each patch function, written without looking at its source.
        private static long Purpose(string shape, List<long> v, long n)
        {
            switch (shape)
            {
                case "streak": return Enumerable.Range(0, v.Count + 1).SelectMany(a => Enumerable.Range(0, v.Count + 1 - a).Where(l => v.Skip(a).Take(l).All(x => x >= n))).DefaultIfEmpty(0).Max();
                case "steps": return v.Zip(v.Skip(1), (a, b) => b - a).Count(d => d >= n);
                case "tank":
                    long inside = 0;
                    long spilled = 0;
                    foreach (long x in v)
                    {
                        long fits = Math.Min(x, n - inside);
                        spilled += x - fits;
                        inside = inside + fits < 3 ? 0 : inside + fits - 3;
                    }
                    return spilled;
                case "runnerUp": return v.Where(x => x <= n).Distinct().OrderByDescending(x => x).Skip(1).FirstOrDefault();
                case "blocks": return v.Sum(x => (long)Math.Ceiling(x / (decimal)n) * n);
                case "reach": return Enumerable.Range(1, v.Count).FirstOrDefault(k => v.Take(k).Sum() >= n);
                case "walk": return v.Zip(v.Skip(1), (a, b) => Math.Min(Math.Max(a, b) - Math.Min(a, b), n)).Sum();
                case "repeats": return v.GroupBy(x => x).Count(g => g.Count() >= n);
                default: throw new InvalidOperationException("Unknown shape " + shape);
            }
        }

        // The file a rule belongs to, from its words.
        private static string FileOf(string rule)
        {
            string[][] words = new string[][]
            {
                new string[] { "such as `3 x 450", "parse" }, new string[] { "A stay is text", "parse" }, new string[] { "The input is the readings", "parse" }, new string[] { "pieces of an item are sold", "limits" }, new string[] { "one is free", "goods" },
                new string[] { "on the next day", "duration" }, new string[] { "per block", "fee" }, new string[] { "After 9999", "usage" }, new string[] { "units cost", "price" }, new string[] { "The part of the amount above", "club" }, new string[] { "Handling is", "handling" }, new string[] { "a deposit of", "deposit" }, new string[] { "equal parts", "instalment" }, new string[] { "% off", "discount" }, new string[] { "service charge", "service" },
                new string[] { "% tax", "tax" }, new string[] { "is cut to", "ceiling" }, new string[] { "multiple of 5", "rounding" }, new string[] { "shown in euros", "display" }
            };
            return words.First(w => rule.Contains(w[0], StringComparison.Ordinal))[1];
        }

        // Each rule of code.locate, written from its sentence with the numbers in it.
        private static object Rule(LocateStage stage, string kind, object value)
        {
            List<long> n = Regex.Matches(stage.Rule, @"\d+").Select(m => Int64.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
            switch (stage.File)
            {
                case "parse":
                    string text = (string)value;
                    if (kind == "shop") return Regex.Matches(text, @"(\d+) x (\d+)").Select(m => (object)List(Number(m.Groups[1]), Number(m.Groups[2]))).ToList();
                    if (kind == "meter") return Regex.Matches(text, @"\d+").Select(m => (object)Int64.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
                    return text.Split(" - ").Select(t => (object)(long)TimeSpan.ParseExact(t, @"hh\:mm", CultureInfo.InvariantCulture).TotalMinutes).ToList();
                case "limits": return ((List<object>)value).Select(i => (object)List(Math.Min((long)((List<object>)i)[0], n[0]), (long)((List<object>)i)[1])).ToList();
                case "goods":
                    long sum = 0;
                    foreach (object item in (List<object>)value)
                        for (long piece = 1; piece <= (long)((List<object>)item)[0]; piece++)
                            if (piece % n[0] != 0) sum += (long)((List<object>)item)[1];
                    return sum;
                case "duration":
                    List<object> times = (List<object>)value;
                    return ((long)times[1] - (long)times[0] + 24 * 60) % (24 * 60);
                case "fee":
                    long price = 0;
                    for (long begun = 0; begun < (long)value; begun += n[0]) price += begun == 0 ? n[1] : n[2];
                    return price;
                case "usage":
                    List<object> readings = (List<object>)value;
                    return readings.Zip(readings.Skip(1), (a, b) => ((long)b - (long)a + 10000) % 10000).Sum();
                case "price": return Enumerable.Range(1, (int)(long)value).Sum(u => u <= n[0] ? n[1] : n[2]);
                case "discount": return (long)value >= n[0] ? (long)value - (long)Math.Floor((long)value * n[1] / 100m) : value;
                case "club": return (long)value - (long)Math.Floor(Math.Max(0, (long)value - n[0]) * n[1] / 100m);
                case "handling": return (long)value + Math.Clamp((long)Math.Floor((long)value * n[0] / 100m), n[1], n[2]);
                case "deposit": return (long)value + Enumerable.Range(1, 1000).TakeWhile(k => k * n[0] <= (long)value).Sum(k => n[1]);
                case "instalment": return (long)Math.Ceiling((long)value / (decimal)n[0]) * n[0];
                case "service": return (long)value >= n[1] ? value : (long)value + n[0];
                case "tax": return (long)value + (long)Math.Round((long)value * n[0] / 100m, MidpointRounding.AwayFromZero);
                case "ceiling": return Math.Min((long)value, n[0]);
                case "rounding": return (long)Math.Round((long)value / 5m, MidpointRounding.AwayFromZero) * 5;
                case "display": return ((long)value / 100m).ToString("0.00", CultureInfo.InvariantCulture);
                default: throw new InvalidOperationException("Unknown module " + stage.File);
            }
        }

        private static bool Passes(SketchProgram program, string name, CodeInput input, Match test)
        {
            return Run(program, name, input) == Number(test.Groups[3]);
        }

        private static long? Run(SketchProgram program, string name, CodeInput input)
        {
            return program.Number(name, input.Values.Select(v => (object)v).ToList(), input.Argument!.Value);
        }

        private static string Block(string prompt)
        {
            return Regex.Match(prompt, @"```\w+\n([^`]*)\n```").Groups[1].Value;
        }

        private static List<long> Numbers(string text)
        {
            return text.Split(',').Select(t => Int64.Parse(t, CultureInfo.InvariantCulture)).ToList();
        }

        private static long Number(Group group)
        {
            return Int64.Parse(group.Value, CultureInfo.InvariantCulture);
        }

        private static List<object> List(params long[] values)
        {
            return values.Select(v => (object)v).ToList();
        }

        private static string Show(object? value)
        {
            return value is List<object> l ? "[" + String.Join(",", l.Select(Show)) + "]" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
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
