namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Command;

    /// <summary>
    /// What a request says about where it belongs, and that it gives nothing away.
    /// </summary>
    public static class RequestContextTests
    {
        private const string _Suite = "RequestContext";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Request context", new List<TestCaseDescriptor>
            {
                Case("Evaluation", "Requests of an evaluation carry run, case, trial and labels that match the report", EvaluationAsync),
                Case("NothingGivenAway", "No context of a built-in case names its suite, template, dimension, kind or answer", NothingGivenAwayAsync),
                Case("Judge", "Judge requests carry the judged trial with the purpose Judge", JudgeAsync),
                Case("JudgeAlone", "A judge that is asked directly still says what it is", JudgeAloneAsync),
                Case("Performance", "Performance requests say which are warm-up and which workload they belong to", PerformanceAsync),
                Case("Packs", "Episodes and the judge of a pack run carry the task and trial, retries included", PacksAsync),
                Case("NotSent", "Built-in API subjects send the same bytes with and without a context", NotSentAsync),
                new TestCaseDescriptor(_Suite, "NotSentToCommand", "A command gets no context", NotSentToCommandAsync, null, PackBuilder.NeedsShell),
                Case("Values", "Values are checked and copied", ValuesAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static string Text(RequestContext? c)
        {
            return c == null ? "none" : String.Join("|", c.Purpose, c.Warmup, c.RunId, c.CaseKey, c.Trial, String.Join(",", c.Labels.Select(l => l.Key + "=" + l.Value)));
        }

        private static async Task EvaluationAsync(CancellationToken token)
        {
            RecordingSubject subject = new RecordingSubject();
            EvaluationRequest r = RunFixture.Request(subject);
            r.Trials = 3;
            r.RunId = "run-1";
            r.Labels["team"] = "blue";
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            List<string> expected = report.Cases.SelectMany(c => c.Trials.Where(t => t.Status != TrialStatusEnum.NotRun).Select(t => "Subject|False|run-1|" + RequestContext.KeyOf(report.RunId, c.CaseId) + "|" + t.Trial + "|team=blue")).OrderBy(t => t, StringComparer.Ordinal).ToList();
            CoreAssert.True(expected.Count >= 18, "trials: " + expected.Count);
            CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", subject.Received.Select(q => Text(q.Context)).OrderBy(t => t, StringComparer.Ordinal)), "contexts");
            CoreAssert.Equal(expected.Count / 3, subject.Received.Select(q => q.Context!.CaseKey).Distinct().Count(), "a key per case");

            r = RunFixture.Request(subject);
            subject.Received.Clear();
            report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.RunId.Length > 0 && subject.Received.All(q => q.Context!.RunId == report.RunId && q.Context.Labels.Count == 0), "an id that Waffle made");
        }

        private static async Task NothingGivenAwayAsync(CancellationToken token)
        {
            Dictionary<string, string> prompts = new Dictionary<string, string>(StringComparer.Ordinal);
            List<RequestContext?> seen = new List<RequestContext?>();
            object gate = new object();
            RecordingSubject subject = new RecordingSubject((q, t) =>
            {
                lock (gate) seen.Add(q.Context);
                return Task.FromResult(RecordingSubject.Red());
            });
            WaffleEvaluator e = new WaffleEvaluator();
            EvaluationReport report = await e.RunAsync(new EvaluationRequest { Subject = subject, Seed = 3, Trials = 1, Concurrency = 8 }, null, token).ConfigureAwait(false);
            Dictionary<string, CaseResult> cases = report.Cases.GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => RequestContext.KeyOf(report.RunId, g.Key), g => g.First(), StringComparer.Ordinal);
            CoreAssert.True(seen.Count > 100 && seen.All(c => c != null), "requests: " + seen.Count);
            foreach (RequestContext? c in seen)
            {
                CaseResult found = cases[c!.CaseKey!];
                CoreAssert.True(c.Purpose == RequestPurposeEnum.Subject && !c.Warmup && c.Labels.Count == 0 && found.Trials.Any(t => t.Trial == c.Trial), Text(c));
                // The flag of a warm-up request says "False", which is also a word in the names of some tests.
                string text = Text(c).Replace("|" + c.Warmup + "|", "|", StringComparison.Ordinal).Replace(report.RunId, "", StringComparison.Ordinal);
                foreach (string part in found.CaseId.Split('/', '.').Append(found.Dimension).Append("trap").Append("control"))
                    CoreAssert.True(part.Length < 4 || !text.Contains(part, StringComparison.OrdinalIgnoreCase), found.CaseId + ": " + part + " is in " + text);
            }
        }

        private static async Task JudgeAsync(CancellationToken token)
        {
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "EVIDENCE: fine\nVERDICT: pass" }));
            using (SubjectJudge j = new SubjectJudge(judge, null))
            {
                EvaluationRequest r = RunFixture.Request(new RecordingSubject());
                r.Judge = j;
                r.RunId = "run-2";
                r.Trials = 2;
                r.Labels["team"] = "red";
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                List<string> expected = report.Cases.Where(c => c.CaseId.StartsWith("writing.j", StringComparison.Ordinal)).SelectMany(c => c.Trials.Select(t => "Judge|False|run-2|" + RequestContext.KeyOf("run-2", c.CaseId) + "|" + t.Trial + "|team=red")).OrderBy(t => t, StringComparer.Ordinal).ToList();
                CoreAssert.True(expected.Count >= 4, "judged trials: " + expected.Count);
                CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", judge.Received.Select(q => Text(q.Context)).OrderBy(t => t, StringComparer.Ordinal)), "contexts");
            }
        }

        private static async Task JudgeAloneAsync(CancellationToken token)
        {
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: fail" }));
            using (SubjectJudge j = new SubjectJudge(judge, null))
                await j.EvaluateAsync(new JudgeRequest { Criterion = "c", Response = "r" }, token).ConfigureAwait(false);
            CoreAssert.Equal("Judge|False||||", Text(judge.Received.Single().Context), "context");
        }

        private static async Task PerformanceAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2));
            PerformanceRequest r = new PerformanceRequest
            {
                Subject = subject, Seed = 7, RunId = "run-3", Probes = new List<string> { PerformanceProbes.Latency, PerformanceProbes.Throughput }, Labels = new Dictionary<string, string> { { "a", "b" } },
                Settings = new RunSettings { WarmupIterations = 1, Repetitions = 2, RetryBaseDelayMs = 0 }
            };
            PerformanceResult result = await new PerformanceEvaluator().RunAsync(r, null, token).ConfigureAwait(false);
            List<string> expected = result.Samples.Select(s => "Performance|" + s.Warmup + "|run-3|" + RequestContext.KeyOf("run-3", s.Workload) + "|" + s.Iteration + "|a=b").OrderBy(t => t, StringComparer.Ordinal).ToList();
            CoreAssert.True(result.Samples.Count(s => s.Warmup) == 2 && result.Samples.Count == 6, "samples: " + result.Samples.Count);
            CoreAssert.Equal(String.Join("\n", expected), String.Join("\n", subject.Requests.Select(q => Text(q.Context)).OrderBy(t => t, StringComparer.Ordinal)), "contexts");
        }

        private static async Task PacksAsync(CancellationToken token)
        {
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: pass" }));
            List<string> seen = new List<string>();
            FakeAgent agent = new FakeAgent((q, n, t) =>
            {
                lock (seen) seen.Add(Text(q.Context));
                if (n == 1) throw new Waffle.Exceptions.SubjectException("busy", null, true);
                return Task.FromResult("done");
            });
            using (SubjectJudge j = new SubjectJudge(judge, null))
            {
                TaskPack pack = new PackBuilder().Add("r.md", "Be good.").Task("t", "{'type':'rubric','rubric':'r.md'}").Valid();
                PackEvaluationRequest r = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, RunId = "run-4", Labels = new Dictionary<string, string> { { "a", "b" } }, Settings = new RunSettings { Trials = 2, Concurrency = 1, MaxRetries = 1, RetryBaseDelayMs = 0 } };
                PackEvaluation e = await new TaskPackEvaluator { Judge = j }.EvaluatePacksAsync(r, agent, token).ConfigureAwait(false);
                CoreAssert.Equal(2, e.Packs[0].Passed, "passed");
            }
            string key = RequestContext.KeyOf("run-4", "small/t");
            CoreAssert.Equal(String.Join("\n", new[] { 0, 0, 1 }.Select(t => "Subject|False|run-4|" + key + "|" + t + "|a=b")), String.Join("\n", seen), "episodes");
            CoreAssert.Equal(String.Join("\n", new[] { 0, 1 }.Select(t => "Judge|False|run-4|" + key + "|" + t + "|a=b")), String.Join("\n", judge.Received.Select(q => Text(q.Context))), "judge");
        }

        private static RequestContext Marked()
        {
            return new RequestContext { Purpose = RequestPurposeEnum.Judge, Warmup = true, RunId = "mark-run", CaseKey = "mark-case", Trial = 77001, Labels = new Dictionary<string, string> { { "mark-name", "mark-value" } } };
        }

        private sealed class Wire : HttpMessageHandler, IHttpTransport
        {
            internal List<string> Sent { get; } = new List<string>();

            public HttpMessageHandler GetHandler(Uri endpoint)
            {
                return this;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Sent.Add(request + "\n" + (request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false)));
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"x\"}}],\"content\":[{\"type\":\"text\",\"text\":\"x\"}],\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"x\"}]}}]}", System.Text.Encoding.UTF8, "application/json")
                };
            }
        }

        private static async Task NotSentAsync(CancellationToken token)
        {
            foreach (string provider in new[] { "openai", "ollama", "anthropic", "gemini" })
            {
                using (Wire wire = new Wire())
                {
                    ApiSubjectOptions o = new ApiSubjectOptions { Model = "m", Endpoint = new Uri("http://localhost:1"), Transport = wire };
                    using (ApiSubjectBase s = provider == "openai" ? new OpenAiCompatibleSubject(o) : provider == "ollama" ? new OllamaSubject(o) : provider == "anthropic" ? new AnthropicSubject(o) : new GeminiSubject(o))
                    {
                        foreach (RequestContext? c in new RequestContext?[] { null, Marked() })
                            await s.SendAsync(new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "hi" } }, Context = c }, token).ConfigureAwait(false);
                    }
                    CoreAssert.True(wire.Sent.Count == 2 && wire.Sent[0].Contains("hi", StringComparison.Ordinal), provider + " was called");
                    CoreAssert.Equal(wire.Sent[0], wire.Sent[1], provider + " sends the same");
                }
            }
        }

        private static async Task NotSentToCommandAsync(CancellationToken token)
        {
            using (CommandSubject s = new CommandSubject(new CommandSubjectOptions { Command = "sh", Arguments = new List<string> { "-c", "cat; env; echo \"$0 $*\"" }, Model = "m" }))
            {
                SubjectResponse r = await s.SendAsync(new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "hi there" } }, Context = Marked() }, token).ConfigureAwait(false);
                CoreAssert.True(r.Content.Contains("hi there", StringComparison.Ordinal), "the command ran");
                CoreAssert.True(!r.Content.Contains("mark-", StringComparison.Ordinal) && !r.Content.Contains("77001", StringComparison.Ordinal), r.Content);
            }
        }

        private static Task ValuesAsync(CancellationToken token)
        {
            RequestContext d = new RequestContext();
            CoreAssert.Equal("Subject|False||||", Text(d), "defaults");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestContext { Trial = -1 }, "trial");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestContext { Purpose = (RequestPurposeEnum)99 }, "purpose");
            CoreAssert.Throws<ArgumentNullException>(() => new RequestContext { Labels = null! }, "labels");
            Dictionary<string, string> labels = new Dictionary<string, string> { { "a", "b" } };
            RequestContext c = new RequestContext { Labels = labels, Trial = 0 };
            labels["a"] = "c";
            CoreAssert.Equal("b", c.Labels["a"], "labels are copied");
            CoreAssert.Throws<ArgumentNullException>(() => RequestContext.KeyOf("r", null!), "null case");
            string key = RequestContext.KeyOf("r", "c");
            CoreAssert.True(key.Length == 29 && key == RequestContext.KeyOf("r", "c") && key != RequestContext.KeyOf("s", "c") && key != RequestContext.KeyOf("r", "d") && RequestContext.KeyOf(null, "c") == RequestContext.KeyOf("", "c"), "keys: " + key);
            CoreAssert.True(new SubjectRequest().Context == null && new EpisodeRequest().Context == null && new JudgeRequest().Origin == null, "none by default");
            return Task.CompletedTask;
        }
    }
}
