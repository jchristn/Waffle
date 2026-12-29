namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Command;
    using Waffle.Suites;

    /// <summary>
    /// Smaller parts for hosts: context discovery with their own client, validation of a suite source, the seed capability and
    /// a failure with both a retry delay and a cause.
    /// </summary>
    public static class HostSurfaceTests
    {
        private const string _Suite = "HostSurface";
        private const string _Seed = "The sampling seed is not sent to ";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Parts for hosts", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "TrialSeeds", "Every trial of a case gets its own sampling seed", TrialSeedsAsync),
                new TestCaseDescriptor(_Suite, "Discovery", "Context discovery works with a host's own client", DiscoveryAsync),
                new TestCaseDescriptor(_Suite, "DiscoveryFailures", "A missing route is passed over, an unreachable host ends the search and other failures escape", DiscoveryFailuresAsync),
                new TestCaseDescriptor(_Suite, "DiscoveryReuse", "One discovery can be used again and at the same time", DiscoveryReuseAsync),
                new TestCaseDescriptor(_Suite, "DiscoveryGuards", "Discovery checks its arguments", DiscoveryGuardsAsync),
                new TestCaseDescriptor(_Suite, "ValidateSource", "A suite source is validated like a folder", ValidateSourceAsync),
                new TestCaseDescriptor(_Suite, "SeedCapability", "Built-in subjects say whether they send a seed, and that is what they do", SeedCapabilityAsync),
                new TestCaseDescriptor(_Suite, "SeedWarnings", "A seed that is set and not sent gives one warning in every kind of run", SeedWarningsAsync),
                new TestCaseDescriptor(_Suite, "RetryAfterAndCause", "A failure can have a retry delay and an inner exception", RetryAfterAndCauseAsync)
            });
        }

        private static ContextWindowDiscovery Discovery(List<string> seen, Func<string, string?, JsonDocument> reply, string endpoint = "http://host:81/api/v1/?key=x")
        {
            return new ContextWindowDiscovery(new Uri(endpoint), "m", (url, body, t) =>
            {
                lock (seen) seen.Add((body == null ? "GET " : "POST ") + url.AbsoluteUri);
                return Task.FromResult(reply(url.AbsolutePath, body));
            });
        }

        private static async Task DiscoveryAsync(CancellationToken token)
        {
            List<string> seen = new List<string>();
            ContextWindowReport r = await Discovery(seen, (p, b) => JsonDocument.Parse("{\"data\":[{\"id\":\"m\",\"max_model_len\":4096}]}")).RunAsync(token).ConfigureAwait(false);
            CoreAssert.Equal("GET http://host:81/api/v1/models", String.Join(" ", seen), "requests");
            CoreAssert.True(r.Effective()!.Tokens == 4096 && r.Effective()!.Kind == ContextWindowKindEnum.Served && r.Reason == null, "finding");

            seen.Clear();
            string? asked = null;
            r = await Discovery(seen, (p, b) =>
            {
                if (p == "/api/show") asked = b;
                return JsonDocument.Parse(p == "/api/show" ? "{\"parameters\":\"num_ctx 2048\"}" : p == "/api/ps" ? "{\"models\":[{\"name\":\"m:latest\",\"context_length\":1024}]}" : "{}");
            }).RunAsync(token).ConfigureAwait(false);
            CoreAssert.Equal("GET http://host:81/api/v1/models POST http://host:81/api/show GET http://host:81/api/ps", String.Join(" ", seen), "requests to the other server");
            CoreAssert.Equal("{\"model\":\"m\"}", asked, "body");
            CoreAssert.Equal(1024, r.Effective()!.Tokens, "loaded size");
        }

        private static async Task DiscoveryFailuresAsync(CancellationToken token)
        {
            Exception[] passed = new Exception[]
            {
                new SubjectException("no", 404), new SubjectException("bad") { Failure = SubjectFailureEnum.MalformedResponse },
                new HttpRequestException("no", null, HttpStatusCode.NotFound), new JsonException("html")
            };
            foreach (Exception e in passed)
            {
                List<string> seen = new List<string>();
                ContextWindowReport r = await Discovery(seen, (p, b) => p == "/info" ? JsonDocument.Parse("{\"model_id\":\"m\",\"max_total_tokens\":512}") : throw e).RunAsync(token).ConfigureAwait(false);
                CoreAssert.True(seen.Count == 5 && r.Effective()?.Tokens == 512, e.GetType().Name + " ended the search after " + seen.Count);
                r = await Discovery(seen, (p, b) => throw e).RunAsync(token).ConfigureAwait(false);
                CoreAssert.Equal("the endpoint does not report a context size for m", r.Reason, "reason");
            }
            foreach (string body in new[] { "[]", "null", "3", "\"x\"" })
                CoreAssert.True((await Discovery(new List<string>(), (p, b) => JsonDocument.Parse(body)).RunAsync(token).ConfigureAwait(false)).Findings.Count == 0, "JSON " + body);
            CoreAssert.True((await Discovery(new List<string>(), (p, b) => null!).RunAsync(token).ConfigureAwait(false)).Reason != null, "no document");

            foreach (Exception e in new Exception[] { new SubjectException("down") { Failure = SubjectFailureEnum.Connection }, new SubjectException("down") { Failure = SubjectFailureEnum.Timeout }, new HttpRequestException("down") })
            {
                List<string> seen = new List<string>();
                ContextWindowReport r = await Discovery(seen, (p, b) => throw e).RunAsync(token).ConfigureAwait(false);
                CoreAssert.True(seen.Count == 1 && r.Reason == "the endpoint could not be reached: down", seen.Count + " " + r.Reason);
            }
            await PackAssert.ThrowsAsync<InvalidOperationException>(() => Discovery(new List<string>(), (p, b) => throw new InvalidOperationException()).RunAsync(token), "other failure").ConfigureAwait(false);

            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                ContextWindowDiscovery d = new ContextWindowDiscovery(new Uri("http://h/v1"), "m", async (u, b, t) =>
                {
                    cts.Cancel();
                    await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return JsonDocument.Parse("{}");
                });
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => d.RunAsync(cts.Token), "canceled").ConfigureAwait(false);
            }
        }

        private static async Task DiscoveryReuseAsync(CancellationToken token)
        {
            bool down = true;
            ContextWindowDiscovery d = Discovery(new List<string>(), (p, b) => down ? throw new HttpRequestException("down") : JsonDocument.Parse("{\"data\":[{\"id\":\"m\",\"max_model_len\":4096}]}"));
            CoreAssert.True((await d.RunAsync(token).ConfigureAwait(false)).Reason != null, "down");
            down = false;
            ContextWindowReport[] all = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() => d.RunAsync(token), token))).ConfigureAwait(false);
            CoreAssert.True(all.All(r => r.Reason == null && r.Findings.Count == 1), "reports are mixed up");
        }

        private static Task DiscoveryGuardsAsync(CancellationToken token)
        {
            Func<Uri, string?, CancellationToken, Task<JsonDocument>> f = (u, b, t) => Task.FromResult(JsonDocument.Parse("{}"));
            CoreAssert.Throws<ArgumentNullException>(() => new ContextWindowDiscovery(null!, "m", f), "endpoint");
            CoreAssert.Throws<ArgumentNullException>(() => new ContextWindowDiscovery(new Uri("http://h"), null!, f), "model");
            CoreAssert.Throws<ArgumentException>(() => new ContextWindowDiscovery(new Uri("http://h"), " ", f), "empty model");
            CoreAssert.Throws<ArgumentNullException>(() => new ContextWindowDiscovery(new Uri("http://h"), "m", null!), "fetch");
            CoreAssert.Throws<ArgumentException>(() => new ContextWindowDiscovery(new Uri("v1", UriKind.Relative), "m", f), "relative");
            CoreAssert.Throws<ArgumentException>(() => new ContextWindowDiscovery(new Uri("file:///v1"), "m", f), "scheme");
            return Task.CompletedTask;
        }

        private sealed class NamedSource : ISuiteSource
        {
            internal List<SuiteDocument> Documents { get; } = new List<SuiteDocument>();

            public string Name { get; init; } = "mine";

            public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(Documents);
            }
        }

        private static async Task ValidateSourceAsync(CancellationToken token)
        {
            WaffleEvaluator e = SuiteValidationTests.Evaluator();
            SuiteValidationResult r = await e.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("writing/w.json", RunFixture.Writing).Add("code/c.json", RunFixture.Code), token).ConfigureAwait(false);
            CoreAssert.True(r.Valid && r.Errors.Count == 0 && r.Suites == 2 && r.Templates == 4 && r.Cases > 0, "valid: " + r.Suites + " " + r.Templates + " " + r.Cases + " " + String.Join("; ", r.Errors));

            r = await e.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("code/c.json", RunFixture.Code.Replace("\"reference\":\"red\"", "\"reference\":\"blue\"", StringComparison.Ordinal)), token).ConfigureAwait(false);
            CoreAssert.True(!r.Valid && r.Errors.Any(x => x.Contains("code.a", StringComparison.Ordinal)), "a reference that fails its own check");

            r = await e.ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("code/c.json", "{"), token).ConfigureAwait(false);
            CoreAssert.True(!r.Valid && r.Errors.Single().Contains("code/c.json", StringComparison.Ordinal), "broken JSON");

            r = await e.ValidateSuiteSourceAsync(new NamedSource(), token).ConfigureAwait(false);
            CoreAssert.True(!r.Valid && r.Errors.Single().StartsWith("The source 'mine' holds no suite.", StringComparison.Ordinal), "empty source");

            List<SuiteDocument> builtIn = await new EmbeddedSuiteSource().ReadAllAsync(token).ConfigureAwait(false);
            NamedSource copy = new NamedSource();
            copy.Documents.Add(builtIn.First(d => d.Content.Contains("\"templates\"", StringComparison.Ordinal)));
            r = await e.ValidateSuiteSourceAsync(copy, token).ConfigureAwait(false);
            CoreAssert.True(!r.Valid, "an id that a built-in suite has already");

            await PackAssert.ThrowsAsync<ArgumentNullException>(() => e.ValidateSuiteSourceAsync(null!, token), "null").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<ArgumentException>(() => e.ValidateSuiteSourceAsync(new NamedSource { Name = "embedded" }, token), "reserved name").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<OperationCanceledException>(() => e.ValidateSuiteSourceAsync(new NamedSource(), new CancellationToken(true)), "canceled").ConfigureAwait(false);
        }

        private static Task SeedCapabilityAsync(CancellationToken token)
        {
            SubjectRequest ask = new SubjectRequest { Sampling = new SamplingSettings { Seed = 424242 } };
            ApiSubjectOptions o = new ApiSubjectOptions { Model = "m", Endpoint = new Uri("http://localhost:1") };
            using (OpenAiCompatibleSubject openai = new OpenAiCompatibleSubject(o))
            using (AnthropicSubject anthropic = new AnthropicSubject(o))
            using (GeminiSubject gemini = new GeminiSubject(o))
            using (CommandSubject command = new CommandSubject(new CommandSubjectOptions { Command = "x" }))
            {
                CoreAssert.True(openai.Capabilities.SamplingSeed && openai.BuildBody(ask).Contains("424242", StringComparison.Ordinal), "openai");
                CoreAssert.True(!anthropic.Capabilities.SamplingSeed && !anthropic.BuildBody(ask).Contains("424242", StringComparison.Ordinal), "anthropic");
                CoreAssert.True(gemini.Capabilities.SamplingSeed && gemini.BuildBody(ask).Contains("424242", StringComparison.Ordinal), "gemini");
                CoreAssert.True(!command.Capabilities.SamplingSeed, "command");
            }
            CoreAssert.True(new SubjectCapabilities().SamplingSeed, "default");
            return Task.CompletedTask;
        }

        private static async Task TrialSeedsAsync(CancellationToken token)
        {
            foreach (int? seed in new int?[] { null, 5, -1, Int32.MinValue, Int32.MaxValue - 1, Int32.MaxValue })
            {
                RecordingSubject subject = new RecordingSubject();
                EvaluationRequest r = RunFixture.Request(subject);
                r.Trials = 3;
                r.Sampling.Seed = seed;
                r.Sampling.MaxTokens = 77;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(report.Cases.Any(c => c.Trials.Count == 3), "three trials ran");
                CoreAssert.True(subject.Received.All(q => q.Sampling.MaxTokens == 77), "the other settings stay");
                List<int?> sent = subject.Received.Select(q => q.Sampling.Seed).Distinct().ToList();
                if (seed == null)
                {
                    CoreAssert.True(sent.Count == 1 && sent[0] == null, "no seed is made up");
                    continue;
                }
                CoreAssert.True(sent.Count == 3 && sent.Contains(seed), "every trial has its own seed and the first one the given: " + String.Join(" ", sent));
                CoreAssert.True(sent.All(s => Math.Abs((long)s!.Value - seed.Value) <= 2), "counted from the given seed: " + String.Join(" ", sent));
                CoreAssert.True(report.Subject.Sampling.Seed == seed, "the report shows the given seed");
            }
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SamplingSettings { Seed = 1 }.ForTrial(0), "trial 0");
        }

        private static async Task SeedWarningsAsync(CancellationToken token)
        {
            foreach (bool honored in new[] { true, false })
            {
                foreach (int? seed in new int?[] { null, 5 })
                {
                    int expected = !honored && seed != null ? 1 : 0;
                    string which = "honored " + honored + ", seed " + seed;

                    RecordingSubject subject = new RecordingSubject();
                    subject.Capabilities.SamplingSeed = honored;
                    EvaluationRequest r = RunFixture.Request(subject);
                    r.Sampling.Seed = seed;
                    EvaluationReport seeded = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                    CoreAssert.Equal(expected, seeded.Warnings.Count(w => w.StartsWith(_Seed + "recorded", StringComparison.Ordinal)), "evaluation, " + which);
                    CoreAssert.Equal(expected, (seeded.Messages ?? new List<ReportMessage>()).Count(m => m.Code == ReportMessageCodes.SamplingSeedUnsupported && m.Parameters["model"] == "recorded" && seeded.Warnings.Contains(m.Text)), "the code of the warning, " + which);
                    CoreAssert.Equal(expected, (await SuiteValidationTests.Evaluator().PlanAsync(r, token).ConfigureAwait(false)).Warnings.Count(w => w.StartsWith(_Seed, StringComparison.Ordinal)), "plan, " + which);
                    if (seed != null) CoreAssert.True(subject.Received.All(q => q.Sampling.Seed == seed), "the subject still gets the seed");

                    MeasuredSubject measured = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2));
                    measured.Capabilities.SamplingSeed = honored;
                    PerformanceRequest p = new PerformanceRequest { Subject = measured, Seed = 7, Probes = new List<string> { PerformanceProbes.Latency }, Settings = new RunSettings { WarmupIterations = 0, Repetitions = 1, SamplingSeed = seed } };
                    CoreAssert.Equal(expected, (await new PerformanceEvaluator().RunAsync(p, null, token).ConfigureAwait(false)).Warnings.Count(w => w.StartsWith(_Seed, StringComparison.Ordinal)), "performance, " + which);

                    FakeAgent agent = new FakeAgent((q, n, t) => Task.FromResult("done"));
                    agent.Capabilities.SamplingSeed = honored;
                    PackEvaluationRequest k = new PackEvaluationRequest { Packs = new List<TaskPack> { new PackBuilder { Extra = "'verdicts':['PASS','FAIL']," }.Task("t", "{'type':'seededSet','expectedVerdicts':['FAIL']}").Valid() }, Sampling = new SamplingSettings { Seed = seed } };
                    CoreAssert.Equal(expected, (await new TaskPackEvaluator().EvaluatePacksAsync(k, agent, token).ConfigureAwait(false)).Warnings.Count(w => w.StartsWith(_Seed, StringComparison.Ordinal)), "packs, " + which);

                    RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: pass" }));
                    judge.Capabilities.SamplingSeed = honored;
                    using (SubjectJudge j = new SubjectJudge(judge, null))
                    {
                        r = RunFixture.Request(new RecordingSubject(), "\"judging\":{" + (seed == null ? "" : "\"samplingSeed\":5") + "}");
                        r.Judge = j;
                        CoreAssert.Equal(expected, (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Warnings.Count(w => w.StartsWith(_Seed + "judge recorded", StringComparison.Ordinal)), "judge, " + which);
                    }
                }
            }
        }

        private static async Task RetryAfterAndCauseAsync(CancellationToken token)
        {
            TimeoutException cause = new TimeoutException("slow");
            SubjectException e = new SubjectException("busy", cause, 429, true, TimeSpan.FromMilliseconds(30));
            CoreAssert.True(e.InnerException == cause && e.StatusCode == 429 && e.IsTransient && e.RetryAfter == TimeSpan.FromMilliseconds(30) && e.Message == "busy", "values");
            CoreAssert.True(new SubjectException("m", cause).RetryAfter == null && new SubjectException("m", cause, null, false, null).RetryAfter == null, "no delay");
            CoreAssert.True(new SubjectException("m", cause, null, true, TimeSpan.FromSeconds(-1)).RetryAfter == TimeSpan.Zero && new SubjectException("m", null, true, TimeSpan.FromSeconds(-1)).RetryAfter == TimeSpan.Zero, "a delay in the past");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => e.Failure = (SubjectFailureEnum)99, "failure");

            int calls = 0;
            RecordingSubject subject = new RecordingSubject((q, t) => Interlocked.Increment(ref calls) == 1 ? throw new SubjectException("busy", cause, 429, true, TimeSpan.FromMilliseconds(300)) : Task.FromResult(RecordingSubject.Red()));
            EvaluationRequest r = RunFixture.Request(subject);
            r.Dimensions = new List<string> { "code" };
            r.Variants = 1;
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(calls == 2 && sw.ElapsedMilliseconds >= 300, "calls " + calls + " in " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
