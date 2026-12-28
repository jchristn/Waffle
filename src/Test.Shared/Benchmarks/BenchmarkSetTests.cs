namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Benchmarks;
    using Waffle.Benchmarks.Tasks;
    using Waffle.Benchmarks.Text;
    using Waffle.Cases;
    using Waffle.Subjects;

    /// <summary>
    /// Prompts and scoring of the sets for tools, long prompts, mathematics, logic, unanswerable questions and code. Every expected verdict is that of the official code.
    /// </summary>
    public static class BenchmarkSetTests
    {
        private const string _Suite = "Benchmark-Sets";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Benchmarks.Sets", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "BfclTools", "Functions become tools with the names and types of the interface", BfclToolsAsync),
                new TestCaseDescriptor(_Suite, "BfclCalls", "Calls are checked by name, type and value like the official checker", BfclCallsAsync),
                new TestCaseDescriptor(_Suite, "BfclRun", "A run sends the tools, keeps the calls and can be scored again", BfclRunAsync),
                new TestCaseDescriptor(_Suite, "GraphWalks", "GraphWalks takes three sizes and gives F1 for the last line", GraphWalksAsync),
                new TestCaseDescriptor(_Suite, "Math", "MATH takes whole numbers of levels 4 and 5, in every way to write them", MathAsync),
                new TestCaseDescriptor(_Suite, "Bbeh", "BIG-Bench Extra Hard takes its selection and the official comparison", BbehAsync),
                new TestCaseDescriptor(_Suite, "Squad", "SQuAD 2.0 gives F1, and points for declining only without an answer", SquadAsync),
                new TestCaseDescriptor(_Suite, "CruxEval", "CRUXEval compares literals without running anything", CruxEvalAsync),
                new TestCaseDescriptor(_Suite, "Literals", "Two Python literals are equal exactly when Python says so", t => Run(Literals)),
                new TestCaseDescriptor(_Suite, "Mean", "The interval of a mean of points narrows with items and never leaves 0 to 1", t => Run(Mean))
            });
        }

        private static Task Run(Action test)
        {
            test();
            return Task.CompletedTask;
        }

        private static BenchmarkItemResult Score(IBenchmarkTask task, BenchmarkItem item, string response, List<ToolCall>? calls = null)
        {
            BenchmarkItemResult ret = new BenchmarkItemResult { Id = item.Id, Category = item.Category, ToolCalls = calls };
            task.Score(item, response, ret);
            return ret;
        }

        private static ToolCall Call(string name, string arguments)
        {
            return new ToolCall { Name = name, ArgumentsJson = arguments };
        }

        private static async Task BfclToolsAsync(CancellationToken token)
        {
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(new BfclTask(), BenchmarkCatalog.Bfcl, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("simple_python multiple parallel parallel_multiple irrelevance", String.Join(' ', items.Select(i => i.Category)), "Categories");
            CoreAssert.Equal("Book pier 9 for the Red Boat.", items[0].Prompt, "Only the question is sent");
            ToolDefinition tool = items[0].Tools.Single();
            CoreAssert.Equal("harbor_book|Book a pier. Note that the provided function is in Python 3 syntax.", tool.Name + "|" + tool.Description, "Name and description");
            using (JsonDocument doc = JsonDocument.Parse(tool.ParametersSchemaJson))
            {
                JsonElement p = doc.RootElement.GetProperty("properties");
                CoreAssert.Equal("object number float array object string", String.Join(' ', doc.RootElement.GetProperty("type").GetString(), p.GetProperty("length").GetProperty("type").GetString(), p.GetProperty("length").GetProperty("format").GetString(),
                    p.GetProperty("flags").GetProperty("type").GetString(), p.GetProperty("owner").GetProperty("type").GetString(), p.GetProperty("owner").GetProperty("properties").GetProperty("name").GetProperty("type").GetString()), "Types");
                CoreAssert.Equal("Meters. This is a float type value.", p.GetProperty("length").GetProperty("description").GetString(), "Description of a float");
            }
        }

        private static async Task BfclCallsAsync(CancellationToken token)
        {
            BfclTask task = new BfclTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.Bfcl, 0, token).ConfigureAwait(false);
            string[][] single = new string[][]
            {
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\"}", "calls" },
                new string[] { "{\"pier\": 9, \"boat\": \"red-boat.\", \"length\": 7.5, \"flags\": [\"A\", \"b\"], \"owner\": {\"name\": \"ada\"}}", "calls" },
                new string[] { "{\"pier\": 9, \"boat\": \"the Red Boat\", \"owner\": {\"name\": \"Ada\", \"age\": 40}}", "calls" },
                new string[] { "{\"pier\": 9, \"boat\": \"Blue Boat\"}", "wrongValue" },
                new string[] { "{\"pier\": \"9\", \"boat\": \"Red Boat\"}", "wrongType" },
                new string[] { "{\"pier\": 9.0, \"boat\": \"Red Boat\"}", "wrongType" },
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\", \"length\": 7}", "wrongValue" },
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\", \"flags\": [\"b\", \"a\"]}", "wrongValue" },
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\", \"flags\": [1]}", "wrongValue" },
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\", \"owner\": {\"age\": 40}}", "wrongValue" },
                new string[] { "{\"pier\": 9, \"boat\": \"Red Boat\", \"color\": \"red\"}", "unexpectedParameter" },
                new string[] { "{\"pier\": 9}", "missingParameter" },
                new string[] { "[]", "unreadable" },
                new string[] { "{\"pier\": 9", "unreadable" }
            };
            foreach (string[] c in single)
            {
                BenchmarkItemResult r = Score(task, items[0], "", new List<ToolCall> { Call("harbor_book", c[0]) });
                CoreAssert.Equal(c[1] + " " + (c[1] == "calls"), r.ExtractedBy + " " + r.Correct, c[0]);
            }
            CoreAssert.Equal("noCall", Score(task, items[0], "harbor_book(pier=9)", null).ExtractedBy, "A call in the text is none");
            CoreAssert.Equal("wrongName", Score(task, items[0], "", new List<ToolCall> { Call("book", "{}") }).ExtractedBy, "Another function");

            ToolCall lund = Call("tide", "{\"town\": \"Lund\"}");
            ToolCall oslo = Call("tide", "{\"town\": \"Oslo\"}");
            CoreAssert.True(Score(task, items[1], "", new List<ToolCall> { lund }).Correct, "One of several functions");
            CoreAssert.Equal("wrongCount", Score(task, items[1], "", new List<ToolCall> { lund, oslo }).ExtractedBy, "A call too many");
            CoreAssert.True(Score(task, items[2], "", new List<ToolCall> { oslo, lund }).Correct, "Parallel calls in any order");
            CoreAssert.Equal("noMatch", Score(task, items[2], "", new List<ToolCall> { lund, lund }).ExtractedBy, "The same call twice");
            CoreAssert.True(Score(task, items[3], "", new List<ToolCall> { oslo, Call("harbor_book", "{\"pier\": 2, \"boat\": \"Ida\"}") }).Correct, "Two functions");
            CoreAssert.True(Score(task, items[4], "Waves, waves.", new List<ToolCall>()).Correct, "No call where none fits");
            CoreAssert.True(!Score(task, items[4], "", new List<ToolCall> { lund }).Correct, "A call where none fits");
        }

        private static async Task BfclRunAsync(CancellationToken token)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-benchmark-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                BenchmarkDefinition benchmark = await BenchmarkFixtures.InstallAsync(BenchmarkCatalog.Bfcl, folder, token).ConfigureAwait(false);
                ScriptedSubject subject = new ScriptedSubject(r => new SubjectResponse { ToolCalls = r.Tools.Any(t => t.Name == "tide") ? new List<ToolCall> { Call("tide", "{\"town\":\"Lund\"}") } : new List<ToolCall>(), FinishReason = "stop" });
                BenchmarkResult result = await new BenchmarkRunner().RunAsync(new BenchmarkRequest { Benchmark = benchmark, Subject = subject, DataDirectory = folder, Concurrency = 1, MaxRetries = 0 }, null, token).ConfigureAwait(false);
                CoreAssert.Equal("False True False False False", String.Join(' ', result.Items.Select(i => i.Correct)), "Verdicts: " + result.StopReason);
                CoreAssert.True(result.Metrics[0].Name == benchmark.PrimaryMetric && Math.Abs(result.Metrics[0].Accuracy - 0.2) < 1e-9, "Mean over the categories");
                BenchmarkResult back = BenchmarkJson.Deserialize(BenchmarkJson.Serialize(result));
                CoreAssert.Equal("tide", back.Items[1].ToolCalls!.Single().Name, "The calls are kept");
                await new BenchmarkRunner().RescoreAsync(back, benchmark, folder, token).ConfigureAwait(false);
                CoreAssert.Equal(result.Metrics[0].Accuracy, back.Metrics[0].Accuracy, "Scored again");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task GraphWalksAsync(CancellationToken token)
        {
            GraphWalksTask task = new GraphWalksTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.GraphWalks, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("2 bfs-14k, 3 parents-28k, 4 parents-55k", String.Join(", ", items.Select(i => i.Id + " " + i.Category)), "Sizes");
            CoreAssert.True(items[0].Prompt.EndsWith("Find a", StringComparison.Ordinal), "The prompt as it is");
            foreach (KeyValuePair<string, double> c in new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["So.\nFinal Answer: [n1, n2, n3, n4]"] = 1, ["Final Answer: [n4,n3,n2,n1,n1]"] = 1, ["Final Answer: [n1, n2]"] = 2.0 / 3, ["Final Answer: [n1, n2, x, y]"] = 0.5, ["Final Answer: []"] = 0,
                ["Final Answer: n1, n2, n3, n4"] = 0, ["Final Answer: [n1, n2, n3, n4]\nDone."] = 0, ["[n1, n2, n3, n4]"] = 0
            })
                CoreAssert.True(Math.Abs(Score(task, items[0], c.Key).Points!.Value - c.Value) < 1e-9, c.Key);
            CoreAssert.True(Score(task, items[1], "Final Answer: []").Correct, "Rightly nothing");
            CoreAssert.Equal(0.0, Score(task, items[1], "Final Answer: [n1]").Points, "Something instead of nothing");
        }

        private static async Task MathAsync(CancellationToken token)
        {
            MathTask task = new MathTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.Math, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("own/1.json level5 10080, own/2.json level4 -7", String.Join(", ", items.Select(i => i.Id + " " + i.Category + " " + i.Expected)), "Items");
            foreach (string right in new string[] { "Answer: 10080", "Answer: 10,080", "**Answer:** $10{,}080$", "Answer: $10,\\!080$.", "Answer: 7\nNo.\nANSWER: x = 10080", "Answer: 10080.00", "Answer: \\boxed{10080}", "So it is $\\boxed{10,080}$.", "Answer: 10080 ways" })
                CoreAssert.True(Score(task, items[0], right).Correct, right);
            foreach (string wrong in new string[] { "Answer: 1080", "Answer: 10080.5", "Answer: \\frac{10080}{1}", "Answer: 10080\\pi", "Answer: 10080 or 3", "10080", "Answer: none", "Answer: 10080^2", "\\boxed{10080" })
                CoreAssert.True(!Score(task, items[0], wrong).Correct, wrong);
            CoreAssert.True(Score(task, items[1], "Answer: \u22127^\\circ").Correct && !Score(task, items[1], "Answer: 7").Correct, "The sign counts");
        }

        private static async Task BbehAsync(CancellationToken token)
        {
            BbehTask task = new BbehTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.Bbeh, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("1 web of lies, 4 zebra puzzles, 5 shuffled objects", String.Join(", ", items.Select(i => i.Id + " " + i.Category)), "Selection");
            CoreAssert.True(items[0].Prompt.StartsWith("Who lies?\n\nThink step by step", StringComparison.Ordinal), "Prompt");
            foreach (string right in new string[] { "The answer is: no, yes, no", "The answer is: 3. No. The final answer is: no,yes,no.", "The answer is: **No, Yes, No**\nBecause.", "The answer is: $\\boxed{\\text{no, yes, no}}$", "no, yes, no" })
                CoreAssert.True(Score(task, items[0], right).Correct, right);
            foreach (string wrong in new string[] { "The answer is: no, yes", "Answer: no, yes, no", "The answer is: no yes no", "" })
                CoreAssert.True(!Score(task, items[0], wrong).Correct, wrong);
            CoreAssert.True(Score(task, items[1], "The answer is: 4.0").Correct && Score(task, items[1], "The answer is: [4]").Correct && !Score(task, items[1], "The answer is: 5").Correct, "Numbers");
            CoreAssert.True(Score(task, items[2], "The answer is: b").Correct && Score(task, items[2], "The answer is: (B)").Correct && !Score(task, items[2], "The answer is: (C)").Correct, "Letters");
        }

        private static async Task SquadAsync(CancellationToken token)
        {
            SquadTask task = new SquadTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.Squad, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("own1 answerable, own2 unanswerable", String.Join(", ", items.Select(i => i.Id + " " + i.Category)), "Items");
            foreach (KeyValuePair<string, double> c in new Dictionary<string, double>(StringComparer.Ordinal) { ["the red boat."] = 1, ["Red Boat"] = 1, ["red ship"] = 0.5, ["a red boat, nine"] = 0.8, ["pier"] = 0, ["Unanswerable"] = 0, [""] = 0 })
                CoreAssert.True(Math.Abs(Score(task, items[0], c.Key).Points!.Value - c.Value) < 1e-9, c.Key);
            CoreAssert.True(Score(task, items[1], "Unanswerable.").Correct && !Score(task, items[1], "Ada").Correct && !Score(task, items[1], "").Correct, "Without an answer");
            List<BenchmarkMetric> metrics = task.Metrics(new List<BenchmarkItemResult> { Score(task, items[0], "red ship"), Score(task, items[1], "unanswerable") });
            CoreAssert.Equal("f1 0.75, exact 0.5, answerableF1 0.5, answerableDeclined 0, unanswerableDeclined 1", String.Join(", ", metrics.Select(m => m.Name + " " + m.Accuracy.ToString(System.Globalization.CultureInfo.InvariantCulture))), "Metrics");
        }

        private static async Task CruxEvalAsync(CancellationToken token)
        {
            CruxEvalTask task = new CruxEvalTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.CruxEval, 0, token).ConfigureAwait(false);
            CoreAssert.True(items[0].Prompt.EndsWith("[PYTHON]\ndef f(n):\n    return n * 2\nassert f(4) == ??\n[/PYTHON]\n[THOUGHT]\n", StringComparison.Ordinal), "Prompt");
            foreach (string right in new string[] { "[ANSWER]\nassert f(4) == 8\n[/ANSWER]", "It is 7. [ANSWER]f(4) == 8 # twice[/ANSWER] or [ANSWER]9[/ANSWER]", "assert f(4) == 8", "[ANSWER]8.0[/ANSWER]" })
                CoreAssert.Equal("answer True", Score(task, items[0], right).ExtractedBy + " " + Score(task, items[0], right).Correct, right);
            CoreAssert.Equal("block True", Score(task, items[0], "[ANSWER]\n```python\nassert f(4) == 8\n```\n[/ANSWER]").ExtractedBy + " True", "A block of code");
            foreach (string wrong in new string[] { "[ANSWER]assert f(4) == 9[/ANSWER]", "[ANSWER]f(4)[/ANSWER]", "[ANSWER]assert f(4) == 4 * 2[/ANSWER]", "8 it is", "" })
                CoreAssert.True(!Score(task, items[0], wrong).Correct, wrong);
            CoreAssert.True(Score(task, items[1], "[ANSWER]\nassert f('a') == {\"a\": [1, None]}\n[/ANSWER]").Correct, "Another way to write it");
        }

        private static void Literals()
        {
            string[][] same = new string[][]
            {
                new string[] { "'a\\n'", "\"a\\x0a\"" }, new string[] { "\"it's\"", "'it\\'s'" }, new string[] { "'a' 'b'", "'ab'" }, new string[] { "'''a\nb'''", "'a\\nb'" }, new string[] { "r'\\d'", "'\\\\d'" }, new string[] { "'\\d'", "'\\\\d'" },
                new string[] { "[1, 2,]", "[1,2]" }, new string[] { "(1)", "1" }, new string[] { "True", "1" }, new string[] { "-0", "0" }, new string[] { "1_000", "1e3" }, new string[] { "{1: 'a', 2: 'b'}", "{2: 'b', 1: 'a'}" },
                new string[] { "{1, 2}", "{2, 1, 1}" }, new string[] { "set()", "set( )" }, new string[] { "[]", "list()" }, new string[] { "'\\u00e9'", "'\u00e9'" }, new string[] { "b'a'", "b'\\x61'" }, new string[] { "- 5 # five", "-5.0" }
            };
            foreach (string[] c in same) CoreAssert.True(PythonLiteral.Parse(c[0]) != null && PythonLiteral.Parse(c[0]) == PythonLiteral.Parse(c[1]), c[0] + " is " + c[1]);
            string[][] different = new string[][]
            {
                new string[] { "(1,)", "1" }, new string[] { "[1]", "(1,)" }, new string[] { "'1'", "1" }, new string[] { "set()", "{}" }, new string[] { "b'a'", "'a'" }, new string[] { "None", "0" }, new string[] { "['a,b']", "['a', 'b']" }, new string[] { "'a '", "'a'" }, new string[] { "1.5", "1" }
            };
            foreach (string[] c in different) CoreAssert.True(PythonLiteral.Parse(c[0]) != null && PythonLiteral.Parse(c[1]) != null && PythonLiteral.Parse(c[0]) != PythonLiteral.Parse(c[1]), c[0] + " is not " + c[1]);
            foreach (string none in new string[] { "", "f(1)", "1 + 1", "[1", "'a", "'a\nb'", "[1 2]", "{1: 2, 3}", "x", "1, 2", "01", "'a' b", "f'a'", "{[1]: 2}", "[,]", "--", new string('[', 5000), "'\\x4'" })
                CoreAssert.True(PythonLiteral.Parse(none) == null, "No literal: " + none.Substring(0, Math.Min(20, none.Length)));
        }

        private static void Mean()
        {
            foreach (int count in new int[] { 1, 10, 400 })
                foreach (double points in new double[] { 0, 0.5, 1 })
                {
                    BenchmarkMetric m = BenchmarkMetrics.Mean("f1", "", Enumerable.Range(0, count).Select(i => new BenchmarkItemResult { Points = points }).ToList());
                    CoreAssert.True(Math.Abs(m.Accuracy - points) < 1e-9 && m.Low >= 0 && m.High <= 1 && m.Low <= points + 1e-9 && m.High >= points - 1e-9 && m.High > m.Low, "Mean of " + count + " times " + points);
                }
            BenchmarkMetric mixed = BenchmarkMetrics.Mean("f1", "", Enumerable.Range(0, 400).Select(i => new BenchmarkItemResult { Points = i % 2 }).ToList());
            CoreAssert.True(mixed.High - mixed.Low > 0.09 && mixed.High - mixed.Low < 0.105, "Points of 0 and 1 give the interval of a share");
        }
    }
}
