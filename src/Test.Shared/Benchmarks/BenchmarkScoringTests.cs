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
    using Waffle.Benchmarks.Data;
    using Waffle.Benchmarks.Tasks;
    using Waffle.Benchmarks.Text;

    /// <summary>
    /// Prompts, answer rules and checkers of the public benchmarks, against values of the official implementations.
    /// </summary>
    public static class BenchmarkScoringTests
    {
        private const string _Suite = "Benchmark-Scoring";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Benchmarks.Scoring", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "IfEval", "Every IFEval instruction gives the verdict of the official code", t => Run(IfEval)),
                new TestCaseDescriptor(_Suite, "Random", "The random numbers are those of Python with the same seed", t => Run(Random)),
                new TestCaseDescriptor(_Suite, "Sentences", "Sentences end where Punkt ends them", t => Run(Sentences)),
                new TestCaseDescriptor(_Suite, "Json", "JSON is valid when Python reads it", t => Run(Json)),
                new TestCaseDescriptor(_Suite, "MmluProPrompt", "The MMLU-Pro prompt has five examples of the category in the official format", MmluProPromptAsync),
                new TestCaseDescriptor(_Suite, "MmluProAnswer", "The MMLU-Pro answer rules apply in the official order", t => Run(MmluProAnswer)),
                new TestCaseDescriptor(_Suite, "Gsm8k", "GSM8K reads the answer line first and accepts every way to write a number", Gsm8kAsync),
                new TestCaseDescriptor(_Suite, "Gpqa", "GPQA shuffles the options the same way each time and reads the answer line", GpqaAsync),
                new TestCaseDescriptor(_Suite, "Parquet", "A damaged Parquet file ends in one kind of exception", t => Run(DamagedParquet)),
                new TestCaseDescriptor(_Suite, "Csv", "Quotes, line breaks and wrong rows of a CSV file", t => Run(Csv)),
                new TestCaseDescriptor(_Suite, "Sample", "A sample is fixed and gives each category its share", SampleAsync),
                new TestCaseDescriptor(_Suite, "Metrics", "Metrics have the intervals of Wilson, also the mean of categories", t => Run(Metrics))
            });
        }

        private static Task Run(Action test)
        {
            test();
            return Task.CompletedTask;
        }

        private static void IfEval()
        {
            IfEvalChecker checker = new IfEvalChecker(BenchmarkFixtures.Splitter(), BenchmarkFixtures.Detector());
            foreach (string[] c in IfEvalCases.All)
            {
                using (JsonDocument arguments = JsonDocument.Parse(c[1]))
                {
                    string verdict = checker.Strict(c[0], arguments.RootElement, c[2]) ? "both" : "none";
                    bool loose = checker.Loose(c[0], arguments.RootElement, c[2]);
                    CoreAssert.True(loose || verdict == "none", "Strict without loose: " + c[0] + " of " + c[2]);
                    CoreAssert.Equal(c[3], loose && verdict == "none" ? "loose" : verdict, c[0] + " " + c[1] + " of '" + c[2] + "'");
                }
            }
            CoreAssert.Equal(25, IfEvalCases.All.Select(c => c[0]).Distinct(StringComparer.Ordinal).Count(), "Instructions with cases");
        }

        // The values are printed by Python 3.12 after random.Random(0).
        private static void Random()
        {
            PythonRandom random = new PythonRandom(0);
            CoreAssert.Equal(0.8444218515250481, random.NextDouble(), "First number");
            CoreAssert.Equal(0.7579544029403025, random.NextDouble(), "Second number");
            CoreAssert.Equal(0.420571580830845, random.NextDouble(), "Third number");
            CoreAssert.True(Math.Abs(random.NextGauss() - -0.06700651572905797) < 1e-15 && Math.Abs(random.NextGauss() - 1.1947466787499987) < 1e-15, "Normal numbers");
            CoreAssert.Equal("6 4 7 5 9 3 8 2", String.Join(' ', Enumerable.Range(0, 8).Select(i => random.NextIndex(10))), "Indexes");
        }

        private static void Sentences()
        {
            PunktSplitter splitter = BenchmarkFixtures.Splitter();
            CoreAssert.Equal("Dr. Moss came.|He left (at 5 p.m.).|Did he? Yes!", String.Join('|', splitter.Sentences("Dr. Moss came. He left (at 5 p.m.). Did he? Yes!").Take(2)) + "|" + String.Join(' ', splitter.Sentences("Dr. Moss came. He left (at 5 p.m.). Did he? Yes!").Skip(2)), "Sentences");
            CoreAssert.Equal("Do|n't|stop|,|he|said|.", String.Join('|', splitter.Words("Don't stop, he said.")), "Words");
        }

        private static void Json()
        {
            foreach (string good in new string[] { "{}", "NaN", "-Infinity", "\"\\ud800\"", " [1.5e3, null] ", "{\"a\": 1, \"a\": 2}" }) CoreAssert.True(PythonJson.IsValid(good), "Valid in Python: " + good);
            foreach (string bad in new string[] { "", "{\"a\": 1,}", "01", "1.", "\"\t\"", "[] x", "{'a': 1}", "+1" }) CoreAssert.True(!PythonJson.IsValid(bad), "Invalid in Python: " + bad);
        }

        private static async Task MmluProPromptAsync(CancellationToken token)
        {
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(new MmluProTask(), BenchmarkCatalog.MmluPro, 5, token).ConfigureAwait(false);
            CoreAssert.Equal(30, items.Count, "Items");
            BenchmarkItem item = items[21];
            CoreAssert.Equal("121 tides B", item.Id + " " + item.Category + " " + item.Expected, "Item");
            CoreAssert.True(item.Prompt.StartsWith("The following are multiple choice questions (with answers) about tides. Think step by step and then finish your answer with \"the answer is (X)\" where X is the correct letter choice.\n\n\n\nQuestion:\nExample 1 about tides: what is 0 plus one?\nOptions:\nA. 0\nB. 1\nC. 2\nD. 3\nAnswer: Let's think step by step. 0 plus one is 1. The answer is (B).\n\nQuestion:\nExample 2 about tides", StringComparison.Ordinal), "Start of the prompt: " + item.Prompt);
            CoreAssert.True(item.Prompt.EndsWith("The answer is (B).\n\nQuestion:\nA rope of 21 meters \u00e9 is cut in half. How long is each part, in tides?\nOptions:\nA. 10.0 m\nB. 10.5 m\nC. 11.0 m\nD. 11.5 m\nAnswer: Let's think step by step.", StringComparison.Ordinal), "End of the prompt: " + item.Prompt);
            CoreAssert.Equal(6, item.Prompt.Split("Question:\n").Length - 1, "Five examples and the question");
            CoreAssert.True(!item.Prompt.Contains("N/A", StringComparison.Ordinal) && !item.Prompt.Contains("knots", StringComparison.Ordinal), "No empty option and no other category.");
            List<BenchmarkItem> none = await BenchmarkFixtures.ItemsAsync(new MmluProTask(), BenchmarkCatalog.MmluPro, 0, token).ConfigureAwait(false);
            CoreAssert.True(!none[0].Prompt.Contains("Example", StringComparison.Ordinal), "No examples without shots.");
        }

        private static void MmluProAnswer()
        {
            string[][] cases = new string[][]
            {
                new string[] { "So the answer is (C).", "C", "statement" },
                new string[] { "The answer is C", "C", "statement" },
                new string[] { "The answer is (A). No, the answer is (B).", "A", "statement" },
                new string[] { "The answer is **(D)**.\nAnswer: E", "E", "answerLine" },
                new string[] { "answer:\n F", "F", "answerLine" },
                new string[] { "Option B fails. That leaves $\\boxed{G}$.", "G", "lastLetter" },
                new string[] { "A) no\nJ) yes\nK) no", "J", "lastLetter" },
                new string[] { "It is Beta.", "", "" },
                new string[] { "", "", "" }
            };
            foreach (string[] c in cases)
            {
                BenchmarkItemResult r = new BenchmarkItemResult { Extracted = "Z", ExtractedBy = "old" };
                new MmluProTask().Score(new BenchmarkItem("1", "c", "p", "C"), c[0], r);
                CoreAssert.Equal(c[1] + " " + c[2] + " " + (c[1] == "C"), r.Extracted + " " + r.ExtractedBy + " " + r.Correct, "Answer in '" + c[0] + "'");
            }
        }

        private static async Task Gsm8kAsync(CancellationToken token)
        {
            Gsm8kTask task = new Gsm8kTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.Gsm8k, 0, token).ConfigureAwait(false);
            CoreAssert.Equal("40 1040", items[39].Id + " " + items[39].Expected, "The last item");
            CoreAssert.True(items[0].Prompt.StartsWith("Solve this math problem.", StringComparison.Ordinal) && items[0].Prompt.EndsWith("after \"Answer:\".\n\nA pier has 1 posts and gets 1000 more. How many posts are there?", StringComparison.Ordinal), "Prompt: " + items[0].Prompt);
            string[][] cases = new string[][]
            {
                new string[] { "1 + 1000 = 1001\nAnswer: 1001", "answerLine", "True" },
                new string[] { "Answer: $1,001.00", "answerLine", "True" },
                new string[] { "**Answer:** 1001 posts.", "answerLine", "True" },
                new string[] { "Answer: 7\nWait.\nAnswer: 1001.", "answerLine", "True" },
                new string[] { "Answer: 1002", "answerLine", "False" },
                new string[] { "So it is \\boxed{1,001}, for all 3 piers.", "boxed", "True" },
                new string[] { "That makes 1001 posts.", "lastNumber", "True" },
                new string[] { "That makes 1001 posts after 5 days.", "lastNumber", "False" },
                new string[] { "I cannot say.", "", "False" }
            };
            foreach (string[] c in cases)
            {
                BenchmarkItemResult r = new BenchmarkItemResult();
                task.Score(items[0], c[0], r);
                CoreAssert.Equal(c[1] + " " + c[2], r.ExtractedBy + " " + r.Correct, "Answer in '" + c[0] + "'");
            }
        }

        private static async Task GpqaAsync(CancellationToken token)
        {
            GpqaTask task = new GpqaTask();
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.GpqaDiamond, 0, token).ConfigureAwait(false);
            List<BenchmarkItem> again = await BenchmarkFixtures.ItemsAsync(task, BenchmarkCatalog.GpqaDiamond, 0, token).ConfigureAwait(false);
            CoreAssert.Equal(String.Join('\n', items.Select(i => i.Prompt)), String.Join('\n', again.Select(i => i.Prompt)), "The same order each time");
            CoreAssert.True(items.Select(i => i.Expected).Distinct().Count() > 1, "The correct option moves.");
            foreach (BenchmarkItem item in items) CoreAssert.True(item.Prompt.Contains("\n" + item.Expected + ") right" + item.Id.Substring(3), StringComparison.Ordinal), "The key names the correct option: " + item.Prompt);
            foreach (string reply in new string[] { "Hm.\nAnswer: " + items[0].Expected, "ANSWER : $" + items[0].Expected!.ToLowerInvariant() + "$" })
            {
                BenchmarkItemResult r = new BenchmarkItemResult();
                task.Score(items[0], reply, r);
                CoreAssert.True(r.Correct, "Correct: " + reply);
            }
            BenchmarkItemResult missing = new BenchmarkItemResult();
            task.Score(items[0], "It is " + items[0].Expected, missing);
            CoreAssert.True(!missing.Correct && missing.Extracted == null, "No answer line");
        }

        private static void DamagedParquet()
        {
            byte[] good = ParquetFixtures.Test;
            CoreAssert.Equal(30, ParquetReader.Read(good)["question"].Count, "Rows");
            for (int i = 0; i < good.Length; i += 7)
            {
                byte[] bad = (byte[])good.Clone();
                bad[i] ^= 0xFF;
                Attempt(bad);
                Attempt(good.AsSpan(0, i).ToArray());
            }
        }

        // Damaged content may still be readable, but nothing else may be thrown.
        private static void Attempt(byte[] content)
        {
            try
            {
                ParquetReader.Read(content);
            }
            catch (InvalidDataException)
            {
            }
        }

        private static void Csv()
        {
            List<Dictionary<string, string>> rows = CsvReader.Read("\uFEFFa,b\r\n\"x, \"\"y\"\"\nz\",\r\n1,2");
            CoreAssert.Equal("x, \"y\"\nz||1|2", String.Join('|', rows.SelectMany(r => new string[] { r["a"], r["b"] })), "Values");
            CoreAssert.Throws<InvalidDataException>(() => CsvReader.Read("a,b\n1\n"), "A short row");
            CoreAssert.Throws<InvalidDataException>(() => CsvReader.Read("a\n\"1\n"), "An open quote");
        }

        private static async Task SampleAsync(CancellationToken token)
        {
            List<BenchmarkItem> items = await BenchmarkFixtures.ItemsAsync(new MmluProTask(), BenchmarkCatalog.MmluPro, 0, token).ConfigureAwait(false);
            List<BenchmarkItem> sample = BenchmarkSampler.Draw(items, 10, 7);
            CoreAssert.Equal("10 7", sample.Count + " " + sample.Count(i => i.Category == "knots"), "Size, and the share of knots, 6.67 rounded by the largest remainder");
            CoreAssert.Equal(String.Join(' ', sample.Select(i => i.Id)), String.Join(' ', BenchmarkSampler.Draw(items, 10, 7).Select(i => i.Id)), "The same seed");
            CoreAssert.True(!sample.Select(i => i.Id).SequenceEqual(BenchmarkSampler.Draw(items, 10, 8).Select(i => i.Id)), "Another seed");
            CoreAssert.Equal(30, BenchmarkSampler.Draw(items, 31, 7).Count, "More than there are");
            CoreAssert.True(sample.Select(i => items.IndexOf(i)).SequenceEqual(sample.Select(i => items.IndexOf(i)).Order()), "The order of the data set stays.");
        }

        private static void Metrics()
        {
            // Wilson, 80 of 100: 0.7112 to 0.8666.
            BenchmarkMetric share = BenchmarkMetrics.Share("s", "d", 80, 100);
            CoreAssert.True(Math.Abs(share.Low!.Value - 0.7112) < 0.0001 && Math.Abs(share.High!.Value - 0.8666) < 0.0001, "Interval " + share.Low + " to " + share.High);
            List<BenchmarkItemResult> items = Enumerable.Range(0, 100).Select(i => new BenchmarkItemResult { Id = "i" + i, Category = i < 90 ? "large" : "small", Correct = i < 90 ? i % 10 != 0 : i % 2 == 0 }).ToList();
            BenchmarkMetric macro = BenchmarkMetrics.Macro(items);
            CoreAssert.True(Math.Abs(macro.Accuracy - 0.7) < 1e-9, "Mean of 0.9 and 0.5: " + macro.Accuracy);
            // Standard error: half of the root of 0.9*0.1/90 + 0.5*0.5/10, which is 0.0806.
            double half = (macro.High!.Value - macro.Low!.Value) / 2;
            CoreAssert.True(half > 0.12 && half < 0.18, "Half width near 1.96 times 0.08: " + half);
            CoreAssert.Equal(0, BenchmarkMetrics.Macro(new List<BenchmarkItemResult>()).Total, "No items");
        }
    }
}
