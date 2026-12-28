namespace Test.Shared.Benchmarks
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Benchmarks;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Downloads, runs, journals, results and comparisons of public benchmarks, with own data and models that follow a script.
    /// </summary>
    public static class BenchmarkRunTests
    {
        private const string _Suite = "Benchmark-Run";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Benchmarks.Run", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Download", "A file is kept only with the pinned content, and fetched once", t => InFolderAsync(DownloadAsync, t)),
                new TestCaseDescriptor(_Suite, "IfEval", "An IFEval run scores strict and loose, by prompt and by instruction", t => InFolderAsync(IfEvalAsync, t)),
                new TestCaseDescriptor(_Suite, "Sample", "An MMLU-Pro run draws its sample and reports both means", t => InFolderAsync(SampleAsync, t)),
                new TestCaseDescriptor(_Suite, "Resume", "A run continues from its journal, and refuses the journal of another run", t => InFolderAsync(ResumeAsync, t)),
                new TestCaseDescriptor(_Suite, "Failures", "Failed requests are not scored, make the run incomplete and end it when they go on", t => InFolderAsync(FailuresAsync, t)),
                new TestCaseDescriptor(_Suite, "Repeat", "Exactly the failed items are asked again, and only then is the result compared", t => InFolderAsync(RepeatAsync, t)),
                new TestCaseDescriptor(_Suite, "Truncated", "Cut-off and empty replies are scored as they are, and counted", t => InFolderAsync(TruncatedAsync, t)),
                new TestCaseDescriptor(_Suite, "Window", "Items that do not fit the context window are left out, before or after the request", t => InFolderAsync(WindowAsync, t)),
                new TestCaseDescriptor(_Suite, "Limits", "A token limit and a cancel end the run with what it has", t => InFolderAsync(LimitsAsync, t)),
                new TestCaseDescriptor(_Suite, "Gpqa", "GPQA takes only the file of the user, and keeps no question and no reply", t => InFolderAsync(GpqaAsync, t)),
                new TestCaseDescriptor(_Suite, "Json", "A result survives a round trip, can be scored again, and hides its address", t => InFolderAsync(JsonAsync, t)),
                new TestCaseDescriptor(_Suite, "Agreement", "The rule for agreement, at its limits", t => Run(Agreement)),
                new TestCaseDescriptor(_Suite, "Published", "Every published score names a benchmark, a metric and a source", t => Run(Published)),
                new TestCaseDescriptor(_Suite, "Catalog", "Every benchmark states its source, license and citation, and its files are pinned", t => Run(Catalog))
            });
        }

        private static Task Run(Action test)
        {
            test();
            return Task.CompletedTask;
        }

        private static async Task InFolderAsync(Func<string, CancellationToken, Task> test, CancellationToken token)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-benchmark-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                await test(folder, token).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task<BenchmarkRequest> RequestAsync(string id, string folder, Func<SubjectRequest, SubjectResponse> reply, CancellationToken token)
        {
            return new BenchmarkRequest { Benchmark = await BenchmarkFixtures.InstallAsync(id, folder, token).ConfigureAwait(false), Subject = new ScriptedSubject(reply), DataDirectory = folder, RetryBaseDelayMs = 0, Concurrency = 1 };
        }

        private static SubjectResponse Text(string content)
        {
            return new SubjectResponse { Content = content, FinishReason = "stop", Usage = new TokenUsage { InputTokens = 10, OutputTokens = 5 } };
        }

        private static int Posts(SubjectRequest request)
        {
            return Int32.Parse(Regex.Match(request.Messages[^1].Content!, "has ([0-9]+) posts").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static async Task<TException> FailsAsync<TException>(Func<Task> action, string part) where TException : Exception
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (TException ex)
            {
                CoreAssert.True(ex.Message.Contains(part, StringComparison.OrdinalIgnoreCase), "'" + part + "' expected in: " + ex.Message);
                return ex;
            }
            throw new InvalidOperationException("No " + typeof(TException).Name + " with '" + part + "'.");
        }

        private static async Task DownloadAsync(string folder, CancellationToken token)
        {
            Dictionary<string, byte[]> served = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            BenchmarkDefinition benchmark = BenchmarkFixtures.Definition(BenchmarkCatalog.MmluPro, served);
            FixtureTransport transport = new FixtureTransport(served);
            BenchmarkStore store = new BenchmarkStore(folder, transport);
            await FailsAsync<WaffleException>(() => store.ReadAsync(benchmark, benchmark.Files[0], token), "waffle benchmark download mmlu-pro").ConfigureAwait(false);
            CoreAssert.Equal(2, (await store.DownloadAsync(benchmark, token).ConfigureAwait(false)).Count, "Downloaded files");
            CoreAssert.Equal(0, (await store.DownloadAsync(benchmark, token).ConfigureAwait(false)).Count, "Files of the second download");
            CoreAssert.Equal(2, transport.Requests, "Requests");
            string path = store.PathOf(benchmark, benchmark.Files[0]);
            await File.AppendAllTextAsync(path, "x", token).ConfigureAwait(false);
            await FailsAsync<WaffleException>(() => store.ReadAsync(benchmark, benchmark.Files[0], token), "damaged").ConfigureAwait(false);
            CoreAssert.Equal(1, (await store.DownloadAsync(benchmark, token).ConfigureAwait(false)).Count, "The damaged file is fetched again");

            served[benchmark.Files[0].Url!] = new byte[] { 1, 2, 3 };
            File.Delete(path);
            await FailsAsync<WaffleException>(() => store.DownloadAsync(benchmark, token), "not the expected one").ConfigureAwait(false);
            CoreAssert.True(!File.Exists(path) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 0, "Nothing is kept of a wrong file.");
            served.Clear();
            await FailsAsync<WaffleException>(() => store.DownloadAsync(benchmark, token), "404").ConfigureAwait(false);
            await FailsAsync<WaffleException>(() => store.DownloadAsync(BenchmarkCatalog.Find(BenchmarkCatalog.GpqaDiamond)!, token), "accept its terms").ConfigureAwait(false);
        }

        private static async Task IfEvalAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.IfEval, folder, r =>
            {
                CoreAssert.Equal(1, r.Messages.Count, "Only the prompt is sent");
                string prompt = r.Messages[0].Content!;
                if (prompt.Contains("commas", StringComparison.Ordinal)) return Text("Sure, here:\nBoats lie at the pier.");
                return prompt.Contains("German", StringComparison.Ordinal) ? Text("Das Boot und der Hund sind nicht in dem kleinen Haus, weil es regnet.") : Text("Boats lie there. It rains.");
            }, token).ConfigureAwait(false);
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.True(result.Complete, "Complete: " + result.StopReason);
            CoreAssert.Equal("promptStrict 1/3, promptLoose 2/3, instructionStrict 2/4, instructionLoose 3/4, meanOfFour /3", String.Join(", ", result.Metrics.Select(m => m.Name + " " + m.Correct + "/" + m.Total)), "Metrics");
            CoreAssert.True(Math.Abs(result.Metrics[4].Accuracy - (1 / 3.0 + 2 / 3.0 + 0.5 + 0.75) / 4) < 1e-9, "Mean of four");
            CoreAssert.Equal("language:response_language True, keywords:frequency False", String.Join(", ", result.Items[1].Checks!.Select(c => c.Id + " " + c.Strict)), "Checks of the second prompt");
            CoreAssert.Equal(0, result.NotExtracted, "IFEval has no answers to find");
        }

        private static async Task SampleAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.MmluPro, folder, r => Text("The answer is (A)."), token).ConfigureAwait(false);
            request.Sample = 9;
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("9 9 6", result.Planned + " " + result.Settings.Sample + " " + result.Items.Count(i => i.Category == "knots"), "The sample");
            CoreAssert.Equal(20260601, result.Settings.SampleSeed, "The pinned seed");
            CoreAssert.Equal(5, result.Settings.Shots, "Examples");
            CoreAssert.Equal(result.Items.Count(i => i.Expected == "A"), result.Metrics[0].Correct, "Correct answers");
            CoreAssert.Equal("macroAccuracy", result.Metrics[1].Name, "Second metric");
            request.All = true;
            result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.True(result.Planned == 30 && result.Settings.Sample == null && result.Settings.SampleSeed == null, "All items");
            request.Benchmark = BenchmarkCatalog.Find(BenchmarkCatalog.Gsm8k);
            request.Shots = 2;
            await FailsAsync<WaffleConfigurationException>(() => new BenchmarkRunner().RunAsync(request, null, token), "no worked examples").ConfigureAwait(false);
        }

        private static async Task ResumeAsync(string folder, CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                int asked = 0;
                BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r =>
                {
                    if (++asked == 12) stop.Cancel();
                    return Text("Answer: " + (1000 + Posts(r)));
                }, token).ConfigureAwait(false);
                request.JournalPath = Path.Combine(folder, "sub", "journal");
                BenchmarkResult first = await new BenchmarkRunner().RunAsync(request, null, stop.Token).ConfigureAwait(false);
                CoreAssert.True(!first.Complete && first.Answered >= 11 && first.Answered < 40 && first.StopReason != null, "Stopped after " + first.Answered);
                // Half a line, as a crash leaves it.
                await File.AppendAllTextAsync(request.JournalPath, "{\"id\": \"40\", \"corr", token).ConfigureAwait(false);
                asked = 100;
                request.Concurrency = 4;
                BenchmarkResult second = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
                CoreAssert.True(second.Complete && second.Metrics[0].Correct == 40, "The second run is complete.");
                CoreAssert.Equal(40 - first.Answered, asked - 100, "Only the rest is asked");
                asked = 100;
                await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
                CoreAssert.Equal(100, asked, "Nothing is asked after the end");
                request.Sampling.Temperature = 0.5;
                await FailsAsync<WaffleException>(() => new BenchmarkRunner().RunAsync(request, null, token), "belongs to a run").ConfigureAwait(false);
            }
        }

        private static async Task FailuresAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r =>
            {
                if (Posts(r) == 3) throw new SubjectException("refused", 400);
                return Text("Answer: " + (1000 + Posts(r)));
            }, token).ConfigureAwait(false);
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("False 39 1 39/39", result.Complete + " " + result.Answered + " " + result.Errors + " " + result.Metrics[0].Correct + "/" + result.Metrics[0].Total, "One failure");
            CoreAssert.Equal("refused", result.Items[2].Error, "The error");

            ScriptedSubject down = new ScriptedSubject(r => throw new SubjectException("down", 400));
            request.Subject = down;
            request.StopAfterFailures = 5;
            result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.True(down.Requests >= 5 && down.Requests < 8 && result.StopReason!.Contains("5 items failed in a row", StringComparison.Ordinal), "Ended after " + down.Requests + ": " + result.StopReason);
        }

        private static async Task RepeatAsync(string folder, CancellationToken token)
        {
            bool broken = true;
            List<int> asked = new List<int>();
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r =>
            {
                asked.Add(Posts(r));
                if (broken && Posts(r) % 5 == 0) throw new SubjectException("timed out");
                return Text("Answer: " + (1000 + Posts(r)));
            }, token).ConfigureAwait(false);
            request.JournalPath = Path.Combine(folder, "journal");
            PublishedScore published = new PublishedScore { Id = "own", Benchmark = BenchmarkCatalog.Gsm8k, Metric = "accuracy", Value = 1 };
            BenchmarkResult first = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("False 8 0 32", first.Complete + " " + first.Errors + " " + first.Repeated + " " + first.Metrics[0].Total, "Eight failed items, which are not scored");
            CoreAssert.Equal(BenchmarkAgreementEnum.NotComparable, BenchmarkComparer.Compare(first, published).Agreement, "Before the repeat");
            broken = false;
            asked.Clear();
            BenchmarkResult second = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("5 10 15 20 25 30 35 40", String.Join(' ', asked.Order()), "Items that are asked again");
            CoreAssert.Equal("True 0 8 40/40", second.Complete + " " + second.Errors + " " + second.Repeated + " " + second.Metrics[0].Correct + "/" + second.Metrics[0].Total, "After the repeat");
            CoreAssert.Equal(BenchmarkAgreementEnum.Agrees, BenchmarkComparer.Compare(second, published).Agreement, "After the repeat");
        }

        private static async Task TruncatedAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r => Posts(r) == 1 ? new SubjectResponse { Content = "We add", FinishReason = "length" } : Posts(r) == 2 ? new SubjectResponse { Content = "", FinishReason = "stop" } : Text("Answer: " + (1000 + Posts(r))), token).ConfigureAwait(false);
            request.MaxRetries = 0;
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("1 1 2 38/40", result.Truncated + " " + result.Empty + " " + result.NotExtracted + " " + result.Metrics[0].Correct + "/" + result.Metrics[0].Total, "Counts");
        }

        private static async Task WindowAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r => Text(""), token).ConfigureAwait(false);
            ScriptedWindowSubject small = new ScriptedWindowSubject(1, r => Text("Answer: " + (1000 + Posts(r))));
            request.Subject = small;
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("0 40 0 0 True", small.Requests + " " + result.LeftOut + " " + result.Answered + " " + result.Errors + " " + result.Complete, "Nothing fits, so nothing is asked");
            CoreAssert.True(result.Items[0].LeftOut!.Contains("does not fit the context window of 1 tokens", StringComparison.Ordinal), "Reason: " + result.Items[0].LeftOut);

            // The estimate says that all fit. The endpoint counts more for one of them.
            ScriptedWindowSubject full = new ScriptedWindowSubject(8000, r => new SubjectResponse { Content = "Answer: " + (1000 + Posts(r)), FinishReason = "stop", Usage = new TokenUsage { InputTokens = Posts(r) == 3 ? 8000 : 100, OutputTokens = 5 } });
            request.Subject = full;
            request.JournalPath = Path.Combine(folder, "journal");
            result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("40 1 39 39/39 True", full.Requests + " " + result.LeftOut + " " + result.Answered + " " + result.Metrics[0].Correct + "/" + result.Metrics[0].Total + " " + result.Complete, "One was cut");
            CoreAssert.True(result.Items.Single(i => i.LeftOut != null).Response == null, "The reply to a cut prompt is not kept.");
            BenchmarkComparison compared = BenchmarkComparer.Compare(result, PublishedScores.All.First(p => p.Metric == "accuracy"));
            CoreAssert.True(compared.Agreement == BenchmarkAgreementEnum.NotComparable && compared.Notes.Any(n => n.Contains("1 items did not fit", StringComparison.Ordinal)), "Not comparable: " + String.Join(" / ", compared.Notes));
            result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.Equal("40 1 39", full.Requests + " " + result.LeftOut + " " + result.Answered, "The journal keeps what was left out");
        }

        private static async Task LimitsAsync(string folder, CancellationToken token)
        {
            BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r => Text("Answer: 1"), token).ConfigureAwait(false);
            request.MaxTotalTokens = 100;
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.True(!result.Complete && result.Items.Count < 10 && result.StopReason == "The token limit was reached.", "Stopped by the limit: " + result.Items.Count + ", " + result.StopReason);
        }

        private static async Task GpqaAsync(string folder, CancellationToken token)
        {
            string file = Path.Combine(folder, "mine.csv");
            await File.WriteAllBytesAsync(file, BenchmarkFixtures.Content(BenchmarkCatalog.GpqaDiamond, BenchmarkCatalog.GpqaFile), token).ConfigureAwait(false);
            BenchmarkRequest request = new BenchmarkRequest { Benchmark = BenchmarkCatalog.Find(BenchmarkCatalog.GpqaDiamond), Subject = new ScriptedSubject(r => Text("The secret rope is right.\nAnswer: A")), JournalPath = Path.Combine(folder, "journal") };
            await FailsAsync<WaffleConfigurationException>(() => new BenchmarkRunner().RunAsync(request, null, token), "accept the terms").ConfigureAwait(false);
            request.DatasetFile = file;
            BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
            CoreAssert.True(result.Complete && result.Planned == 6 && result.Items.All(i => i.Extracted == "A"), "Six answers");
            CoreAssert.Equal("supplied by the user", result.Files[0].Revision, "Origin of the file");
            foreach (string text in new string[] { BenchmarkJson.Serialize(result), await File.ReadAllTextAsync(request.JournalPath!, token).ConfigureAwait(false) })
                CoreAssert.True(!text.Contains("secret", StringComparison.OrdinalIgnoreCase) && !text.Contains("right1", StringComparison.Ordinal), "No question and no reply: " + text);
            await FailsAsync<WaffleException>(() => new BenchmarkRunner().RescoreAsync(result, request.Benchmark!, null, token), "keep no replies").ConfigureAwait(false);
            await File.WriteAllTextAsync(file, "Question,Correct Answer\nThe secret?,yes\n", token).ConfigureAwait(false);
            request.JournalPath = null;
            WaffleException ex = await FailsAsync<WaffleException>(() => new BenchmarkRunner().RunAsync(request, null, token), "Incorrect Answer 1").ConfigureAwait(false);
            CoreAssert.True(!ex.Message.Contains("secret", StringComparison.Ordinal), "The message holds no question.");
        }

        private static async Task JsonAsync(string folder, CancellationToken token)
        {
            using (StubModelServer server = new StubModelServer(r => new StubReply { Content = "Answer: 1001", Usage = new TokenUsage { InputTokens = 7, OutputTokens = 3 }, ServedModel = "served" }))
            using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Model = "m", Endpoint = server.OpenAiEndpoint }))
            {
                BenchmarkRequest request = await RequestAsync(BenchmarkCatalog.Gsm8k, folder, r => Text(""), token).ConfigureAwait(false);
                request.Subject = subject;
                request.Sample = 8;
                request.RedactEndpoint = true;
                request.Sampling = new SamplingSettings { Temperature = 0, MaxTokens = 77 };
                BenchmarkResult result = await new BenchmarkRunner().RunAsync(request, null, token).ConfigureAwait(false);
                string json = BenchmarkJson.Serialize(result);
                CoreAssert.True(!json.Contains("127.0.0.1", StringComparison.Ordinal) && !json.Contains("localhost", StringComparison.Ordinal), "No address: " + json);
                BenchmarkResult read = BenchmarkJson.Deserialize(json);
                CoreAssert.Equal(json, BenchmarkJson.Serialize(read), "Round trip");
                CoreAssert.Equal("m served 8 77 7 3", read.Model + " " + read.ServedModel + " " + read.Items.Count + " " + read.Settings.Sampling.MaxTokens + " " + read.Items[0].InputTokens + " " + read.Items[0].OutputTokens, "Fields");
                CoreAssert.True(server.Requests.Where(r => r.RawBody.Contains("\"messages\"", StringComparison.Ordinal)).All(r => r.RawBody.Contains("\"max_tokens\":77", StringComparison.Ordinal)), "The output limit is sent.");
                read.Items[0].Response = "Answer: " + read.Items[0].Expected;
                read.Items[1].Response = "None";
                await new BenchmarkRunner().RescoreAsync(read, request.Benchmark!, folder, token).ConfigureAwait(false);
                CoreAssert.True(read.Items[0].Correct && !read.Items[1].Correct && read.NotExtracted == 1, "Scored again");
            }
            foreach (string bad in new string[] { "", "[]", "{}", "{\"schemaVersion\": \"2.0\", \"benchmark\": \"x\"}", "{\"schemaVersion\": \"1.0\", \"benchmark\": \"x\", \"planned\": \"many\"}", "{\"schemaVersion\": \"1.0\", \"benchmark\": \"x\", \"items\": [null]}" })
                CoreAssert.Throws<ReportFormatException>(() => BenchmarkJson.Deserialize(bad), "Not a result: " + bad);
        }

        private static void Agreement()
        {
            PublishedScore published = new PublishedScore { Id = "own", Benchmark = "gsm8k", Metric = "accuracy", MetricStated = true, Value = 0.7 };
            BenchmarkResult result = new BenchmarkResult { Benchmark = "gsm8k", Model = "m", Complete = true, Planned = 100, Answered = 100, Metrics = new List<BenchmarkMetric> { new BenchmarkMetric { Name = "accuracy", Accuracy = 0.8, Low = 0.72, High = 0.86, Total = 100 } } };
            foreach (KeyValuePair<double, BenchmarkAgreementEnum> c in new Dictionary<double, BenchmarkAgreementEnum> { [0.7001] = BenchmarkAgreementEnum.Agrees, [0.6999] = BenchmarkAgreementEnum.Deviates, [0.8799] = BenchmarkAgreementEnum.Agrees, [0.8801] = BenchmarkAgreementEnum.Deviates, [0.8] = BenchmarkAgreementEnum.Agrees })
            {
                published.Value = c.Key;
                CoreAssert.Equal(c.Value, BenchmarkComparer.Compare(result, published).Agreement, "Published " + c.Key);
            }
            CoreAssert.Equal(0, BenchmarkComparer.Compare(result, published).Notes.Count, "No notes without a difference");
            published.ReasoningEffort = "high";
            CoreAssert.Equal(BenchmarkAgreementEnum.NotComparable, BenchmarkComparer.Compare(result, published).Agreement, "Another reasoning effort");
            result.Settings.Sampling.ReasoningEffort = "high";
            result.Complete = false;
            CoreAssert.Equal(BenchmarkAgreementEnum.NotComparable, BenchmarkComparer.Compare(result, published).Agreement, "An incomplete run");
            result.Complete = true;
            published.Metric = "macroAccuracy";
            CoreAssert.Equal(BenchmarkAgreementEnum.NotComparable, BenchmarkComparer.Compare(result, published).Agreement, "No such metric");
            result.Benchmark = BenchmarkCatalog.IfEval;
            CoreAssert.True(BenchmarkComparer.Compare(result, "phi4:14b").First().Published.Official && BenchmarkComparer.Compare(result).Count == 0, "Scores are found by the name of the model.");
        }

        private static void Published()
        {
            string[] metrics = new string[] { "accuracy", "macroAccuracy", "promptStrict", "promptLoose", "instructionStrict", "instructionLoose", "meanOfFour" };
            CoreAssert.Equal(PublishedScores.All.Count, PublishedScores.All.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count(), "Different names");
            foreach (PublishedScore p in PublishedScores.All)
                CoreAssert.True(BenchmarkCatalog.Find(p.Benchmark) != null && metrics.Contains(p.Metric) && p.Value > 0.1 && p.Value < 1 && p.Source.StartsWith("https://", StringComparison.Ordinal) && p.Place.Length > 0 && p.Prompt.Length > 0 && p.Precision.Length > 0 && p.Names.Count > 0, "Incomplete: " + p.Id);
        }

        private static void Catalog()
        {
            foreach (BenchmarkDefinition b in BenchmarkCatalog.All())
            {
                CoreAssert.True(b.License.Length > 0 && b.LicenseUrl.StartsWith("https://", StringComparison.Ordinal) && Regex.IsMatch(b.Citation, @"\([0-9]{4}\)") && b.Homepage.StartsWith("https://", StringComparison.Ordinal), "Origin of " + b.Id);
                foreach (BenchmarkFile f in b.Files)
                    CoreAssert.True(b.Confidential ? f.Url == null : f.Url!.StartsWith("https://", StringComparison.Ordinal) && Regex.IsMatch(f.Sha256, "^[0-9a-f]{64}$") && f.Url.Contains(f.Revision, StringComparison.Ordinal), "Pinned file " + f.Name);
            }
        }
    }
}
