namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// When a measurement gives up on an endpoint, and the codes of the reasons why something was not measured.
    /// </summary>
    public static class PerformanceStopTests
    {
        private const string _Suite = "Performance-Stops";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Reasons why a measurement stops", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Refused", "A refused connection ends the measurement after three attempts", t => RealAsync("http://127.0.0.1:" + ClosedPort() + "/v1", t)),
                new TestCaseDescriptor(_Suite, "UnknownHost", "A host that is not known ends the measurement after three attempts", t => RealAsync("http://waffle-test.invalid/v1", t)),
                new TestCaseDescriptor(_Suite, "SingleFailure", "One or two refused connections do not end it", SingleAsync),
                new TestCaseDescriptor(_Suite, "BrokenConnection", "A connection that breaks or a slow endpoint uses its retries", BrokenAsync),
                new TestCaseDescriptor(_Suite, "Restart", "An endpoint that answered before gets two iterations with their retries", RestartAsync),
                new TestCaseDescriptor(_Suite, "Simultaneous", "Requests that are refused at the same time count once", SimultaneousAsync),
                new TestCaseDescriptor(_Suite, "Never", "Zero never stops for this reason", NeverAsync),
                new TestCaseDescriptor(_Suite, "Codes", "Every reason has a code with its values", CodesAsync),
                new TestCaseDescriptor(_Suite, "ContextCodes", "Every reason for a missing context size has a code with its values, without secrets", ContextCodesAsync),
                new TestCaseDescriptor(_Suite, "ContextContent", "Removing content removes the error of the context lookup from the reason and its code", ContextContentAsync),
                new TestCaseDescriptor(_Suite, "TimeoutCodes", "Missing and doubtful timeout suggestions have a code", TimeoutCodesAsync),
                new TestCaseDescriptor(_Suite, "WarningCodes", "Every warning of a measurement has a code with its values", WarningCodesAsync),
                new TestCaseDescriptor(_Suite, "Content", "Removing content removes errors from the coded reasons", ContentAsync),
                new TestCaseDescriptor(_Suite, "Estimate", "The plan warns when the estimate is near or above a limit", EstimateAsync)
            });
        }

        private static int ClosedPort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int ret = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return ret;
        }

        private static PerformanceRequest Ask(ISubject subject, int repetitions, params string[] probes)
        {
            return new PerformanceRequest
            {
                Subject = subject, Seed = 7, Probes = probes.Length > 0 ? probes.ToList() : new List<string> { PerformanceProbes.Latency },
                Settings = new RunSettings { WarmupIterations = 0, Repetitions = repetitions, RetryBaseDelayMs = 0, MaxRetries = 4 }
            };
        }

        private static SubjectException Down(bool unreachable)
        {
            return new SubjectException("scripted failure", null, true) { Failure = SubjectFailureEnum.Connection, Unreachable = unreachable };
        }

        private static Task<PerformanceResult> RunAsync(PerformanceRequest request, CancellationToken token)
        {
            return new PerformanceEvaluator().RunAsync(request, null, token);
        }

        private static ReportMessage Of(PerformanceResult result, string code)
        {
            ReportMessage? ret = result.Messages?.FirstOrDefault(m => m.Code == code);
            return ret ?? throw new InvalidOperationException(code + " is missing among " + String.Join(", ", (result.Messages ?? new List<ReportMessage>()).Select(m => m.Code)) + "; reasons: " + String.Join("; ", result.IncompleteReasons));
        }

        private static async Task RealAsync(string endpoint, CancellationToken token)
        {
            using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Model = "m", Endpoint = new Uri(endpoint), TimeoutSeconds = 20 }))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 5, PerformanceProbes.Latency, PerformanceProbes.Throughput), token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.Samples.Count == 3 && r.Usage.Requests == 3, r.Samples.Count + " attempts, " + String.Join("; ", r.IncompleteReasons));
                CoreAssert.Equal("3", Of(r, "endpointNotReached").Parameters["attempts"], "attempts");
                CoreAssert.True(r.IncompleteReasons.Single().StartsWith("the endpoint cannot be reached, so measuring stopped after 3 attempts: ", StringComparison.Ordinal), r.IncompleteReasons[0]);
                CoreAssert.True(r.Workloads.All(w => w.IncompleteReason == r.IncompleteReasons[0]), "both workloads say so");
            }
        }

        private static async Task<PerformanceResult> LookupAsync(ContextWindowReport report, CancellationToken token)
        {
            PerformanceRequest ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)) { Context = n => report }, 1, PerformanceProbes.ContextWindow);
            ask.SecretValues.Add("canary-secret");
            return await RunAsync(ask, token).ConfigureAwait(false);
        }

        private static async Task<ContextWindowReport> DiscoverAsync(Exception? failure, CancellationToken token)
        {
            return await new ContextWindowDiscovery(new Uri("http://host.invalid/v1"), "m-1", (uri, body, t) => failure == null ? Task.FromResult(System.Text.Json.JsonDocument.Parse("{}")) : Task.FromException<System.Text.Json.JsonDocument>(failure)).RunAsync(token).ConfigureAwait(false);
        }

        private static async Task ContextCodesAsync(CancellationToken token)
        {
            Dictionary<string, Exception?> cases = new Dictionary<string, Exception?>
            {
                { "contextNotReported model=m-1", null },
                { "contextNotReached error=down canary-secret", new SubjectException("down canary-secret", null, true) { Failure = SubjectFailureEnum.Connection } },
                { "contextNotReached error=no route", new System.Net.Http.HttpRequestException("no route") },
                { "contextNoAnswer seconds=10", new OperationCanceledException() }
            };
            foreach (KeyValuePair<string, Exception?> c in cases)
            {
                ContextWindowReport report = await DiscoverAsync(c.Value, token).ConfigureAwait(false);
                CoreAssert.Equal(c.Key, report.Message!.Code + " " + String.Join(",", report.Message.Parameters.Select(p => p.Key + "=" + p.Value)), "code of the lookup");
                CoreAssert.Equal(report.Reason, report.Message.Text, "the text of the code is the reason");
                PerformanceResult r = await LookupAsync(report, token).ConfigureAwait(false);
                ReportMessage found = Of(r, report.Message.Code);
                CoreAssert.True(found.Text == r.ContextWindow!.Reason && r.Messages!.Count(m => m.Text == found.Text) == 1, "one code for the reason of the result: " + r.ContextWindow.Reason);
                CoreAssert.True(!(found.Text + String.Join(" ", found.Parameters.Values)).Contains("canary-secret", StringComparison.Ordinal), "a secret in " + found.Text);
                CoreAssert.Equal(c.Key.Contains("canary-secret", StringComparison.Ordinal), report.Reason!.Contains("canary-secret", StringComparison.Ordinal), "the report of the subject stays as it is");
            }

            PerformanceResult harness = await RunAsync(Ask(new ScriptedSubject(q => new SubjectResponse { Content = "x" }), 1, PerformanceProbes.ContextWindow), token).ConfigureAwait(false);
            CoreAssert.True(Of(harness, "contextNotSupported").Text == harness.ContextWindow!.Reason && Of(harness, "contextNotSupported").Parameters["provider"].Length > 0, "a subject that cannot be asked");
            PerformanceResult silent = await LookupAsync(new ContextWindowReport(), token).ConfigureAwait(false);
            CoreAssert.True(Of(silent, "contextNotReported").Text == silent.ContextWindow!.Reason && Of(silent, "contextNotReported").Parameters["model"].Length < 1, "a report without a reason");
            PerformanceResult own = await LookupAsync(new ContextWindowReport { Reason = "words of a host" }, token).ConfigureAwait(false);
            CoreAssert.True(own.ContextWindow!.Reason == "words of a host" && !(own.Messages ?? new List<ReportMessage>()).Any(m => m.Text == own.ContextWindow.Reason), "text without a code stays text");
            ReportMessage other = new ReportMessage("contextNoAnswer", "another sentence");
            own = await LookupAsync(new ContextWindowReport { Reason = "words of a host", Message = other }, token).ConfigureAwait(false);
            CoreAssert.True(own.ContextWindow!.Reason == "words of a host" && !(own.Messages ?? new List<ReportMessage>()).Any(m => m.Code == "contextNoAnswer"), "a code for another sentence does not count");

            ContextWindowReport small = new ContextWindowReport();
            small.Findings.Add(new ContextWindowFinding { Source = "/test", Kind = ContextWindowKindEnum.Served, Tokens = 4096 });
            PerformanceRequest ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)) { Context = n => small }, 1, PerformanceProbes.ContextWindow);
            ask.Settings!.MaxContextTokens = 8192;
            PerformanceResult less = await RunAsync(ask, token).ConfigureAwait(false);
            ReportMessage warning = Of(less, "contextReportedSmaller");
            CoreAssert.True(less.ContextWindow!.Reason == null && less.Warnings.Contains(warning.Text) && warning.Parameters["reported"] == "4096" && warning.Parameters["configured"] == "8192", warning.Text);
        }

        private static async Task ContextContentAsync(CancellationToken token)
        {
            ContextWindowReport report = await DiscoverAsync(new System.Net.Http.HttpRequestException("private words"), token).ConfigureAwait(false);
            PerformanceResult r = await LookupAsync(report, token).ConfigureAwait(false);
            CoreAssert.True(r.ContextWindow!.Reason!.Contains("private words", StringComparison.Ordinal) && r.Samples.Count == 0, "the error is there without any sample");
            PerformanceContent.Remove(r);
            CoreAssert.Equal("the endpoint could not be reached: removed", r.ContextWindow.Reason, "reason");
            CoreAssert.True(Of(r, "contextNotReached").Text == r.ContextWindow.Reason && Of(r, "contextNotReached").Parameters["error"] == "removed", "code");
        }

        private static async Task TimeoutCodesAsync(CancellationToken token)
        {
            PerformanceResult none = await RunAsync(Ask(new MeasuredSubject(n => throw Down(false)), 3), token).ConfigureAwait(false);
            CoreAssert.True(none.Timeouts.RequestSeconds == null && Of(none, "timeoutsNoSuccess").Text == none.Timeouts.Reason, "no suggestion: " + none.Timeouts.Reason);
            PerformanceRequest once = Ask(new MeasuredSubject(n => n == 0 ? throw new SubjectException("slow", null, false) { Failure = SubjectFailureEnum.Timeout } : MeasuredSubject.Reply(1, 2)), 3);
            PerformanceResult some = await RunAsync(once, token).ConfigureAwait(false);
            CoreAssert.True(some.Timeouts.RequestSeconds > 0 && some.Timeouts.Reason == null && some.Warnings.Contains(Of(some, "timeoutsMaybeShort").Text), "a doubtful suggestion: " + String.Join("; ", some.Warnings));
            PerformanceResult good = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 3), token).ConfigureAwait(false);
            CoreAssert.True(good.Timeouts.RequestSeconds > 0 && good.Messages == null, "nothing to say about a good one");
        }

        private static async Task WarningCodesAsync(CancellationToken token)
        {
            foreach (string code in new string[] { "firstOutputStreamingOff", "firstOutputNotStreamed", "firstOutputNotMeasured" })
            {
                MeasuredSubject subject = new MeasuredSubject(n => new SubjectResponse
                {
                    Content = "x", Usage = new TokenUsage { InputTokens = 5 },
                    Exchange = code == "firstOutputNotMeasured" ? null : new SubjectExchange { TotalMs = 5, StreamRequested = true }
                });
                subject.Capabilities.SamplingSeed = false;
                PerformanceRequest ask = Ask(subject, 2);
                ask.Settings!.SamplingSeed = 7;
                ask.Settings.Streaming = code == "firstOutputStreamingOff" ? "off" : "on";
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                CoreAssert.True(Of(r, code).Text.StartsWith("No first-output times: ", StringComparison.Ordinal), Of(r, code).Text);
                Of(r, "outputTokensEstimated");
                CoreAssert.Equal("measured", Of(r, "samplingSeedUnsupported").Parameters["model"], "the model of the seed");
                ReportMessage size = Of(r, "inputSizeDiffers");
                PerformanceWorkload w = r.Workloads.Single();
                CoreAssert.Equal(w.Name + " " + w.TargetInputTokens + " 5", size.Parameters["workload"] + " " + size.Parameters["target"] + " " + size.Parameters["counted"], size.Text);
                CoreAssert.True(r.Warnings.All(t => r.Messages!.Count(m => m.Text == t) == 1), "a warning without a code: " + String.Join("; ", r.Warnings));
            }
        }

        private static async Task SingleAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => n < 2 ? throw Down(true) : MeasuredSubject.Reply(1, 2));
            PerformanceResult r = await RunAsync(Ask(subject, 5), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && subject.Requests.Count == 7 && r.Messages == null, String.Join("; ", r.IncompleteReasons));
        }

        private static async Task BrokenAsync(CancellationToken token)
        {
            MeasuredSubject broken = new MeasuredSubject(n => throw Down(false));
            PerformanceResult r = await RunAsync(Ask(broken, 5), token).ConfigureAwait(false);
            CoreAssert.Equal(15, broken.Requests.Count, "three iterations with four retries each");
            CoreAssert.Equal("3", Of(r, "measurementNothingSucceeded").Parameters["failures"], "failures");

            MeasuredSubject slow = new MeasuredSubject(n => n < 4 ? throw new SubjectException("slow", null, true) { Failure = SubjectFailureEnum.Timeout } : MeasuredSubject.Reply(1, 2));
            r = await RunAsync(Ask(slow, 5), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete, String.Join("; ", r.IncompleteReasons));
        }

        private static async Task RestartAsync(CancellationToken token)
        {
            MeasuredSubject back = new MeasuredSubject(n => n >= 1 && n < 9 ? throw Down(true) : MeasuredSubject.Reply(1, 2));
            PerformanceResult r = await RunAsync(Ask(back, 5), token).ConfigureAwait(false);
            CoreAssert.True(back.Requests.Count == 12 && r.Messages == null, back.Requests.Count + " requests, it came back in time: " + String.Join("; ", r.IncompleteReasons));

            MeasuredSubject gone = new MeasuredSubject(n => n >= 1 ? throw Down(true) : MeasuredSubject.Reply(1, 2));
            r = await RunAsync(Ask(gone, 5, PerformanceProbes.Latency, PerformanceProbes.Throughput), token).ConfigureAwait(false);
            CoreAssert.Equal(11, gone.Requests.Count, "two iterations with four retries each");
            CoreAssert.Equal("10", Of(r, "endpointNotReached").Parameters["attempts"], "attempts");
        }

        private static async Task SimultaneousAsync(CancellationToken token)
        {
            Barrier all = new Barrier(4);
            MeasuredSubject subject = new MeasuredSubject(n =>
            {
                if (n >= 4) return MeasuredSubject.Reply(1, 2);
                all.SignalAndWait(TimeSpan.FromSeconds(20), token);
                throw Down(true);
            });
            PerformanceRequest ask = Ask(subject, 2, PerformanceProbes.Concurrency);
            ask.Settings!.ConcurrencyLevels = new List<int> { 4 };
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete, "four at once are one failure: " + String.Join("; ", r.IncompleteReasons));
        }

        private static async Task NeverAsync(CancellationToken token)
        {
            MeasuredSubject dead = new MeasuredSubject(n => throw Down(true));
            PerformanceRequest ask = Ask(dead, 5);
            ask.StopAfterUnreachable = 0;
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(dead.Requests.Count == 15 && Of(r, "measurementNothingSucceeded").Parameters["error"] == "scripted failure", dead.Requests.Count + " requests");
            CoreAssert.Throws<WaffleConfigurationException>(() => ask.StopAfterUnreachable = -1, "below");
            CoreAssert.Throws<WaffleConfigurationException>(() => ask.StopAfterUnreachable = 10001, "above");
        }

        private static async Task CodesAsync(CancellationToken token)
        {
            // Skipped: too many at once, and too large for the settings and for the endpoint.
            PerformanceRequest ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 1, PerformanceProbes.Concurrency);
            ask.MaxConcurrency = 1;
            PerformancePlan plan = new PerformanceEvaluator().Plan(ask);
            CoreAssert.True(plan.Workloads.Count(w => w.SkipMessage != null) == 2 && plan.Workloads.All(w => w.SkipMessage?.Text == w.SkipReason), "the plan has the codes");
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            List<ReportMessage> above = r.Messages!.Where(m => m.Code == "workloadAboveConcurrency").ToList();
            CoreAssert.Equal(4, above.Count, "each workload and each warning");
            CoreAssert.True(above.All(m => m.Parameters["limit"] == "1") && above.Count(m => m.Parameters.ContainsKey("workload")) == 2, "values");
            CoreAssert.True(r.Warnings.Concat(r.Workloads.Where(w => w.SkipReason != null).Select(w => w.SkipReason!)).All(t => r.Messages!.Any(m => m.Text == t)), "every sentence has a code");

            ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 1);
            ask.Settings!.MaxContextTokens = 1024;
            r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.Equal("1024", Of(r, "workloadAboveMaxContext").Parameters["limit"], "own limit");
            CoreAssert.Equal("every workload was skipped", Of(r, "workloadsAllSkipped").Text, "all skipped");

            MeasuredSubject small = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)) { Context = n => new ContextWindowReport { Findings = new List<ContextWindowFinding> { new ContextWindowFinding { Tokens = 100, Source = "test", Kind = ContextWindowKindEnum.Served } } } };
            r = await RunAsync(Ask(small, 1, PerformanceProbes.ContextWindow, PerformanceProbes.Latency), token).ConfigureAwait(false);
            ReportMessage endpoint = Of(r, "workloadAboveEndpointContext");
            CoreAssert.Equal("100,test", endpoint.Parameters["limit"] + "," + endpoint.Parameters["source"], "limit of the endpoint");

            // Stopped: canceled, out of time, out of budget.
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                MeasuredSubject stops = new MeasuredSubject(n =>
                {
                    if (n == 1) cts.Cancel();
                    return MeasuredSubject.Reply(1, 2);
                });
                r = await RunAsync(Ask(stops, 5), cts.Token).ConfigureAwait(false);
                CoreAssert.Equal("canceled", Of(r, "measurementCanceled").Text, "canceled");
            }
            ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 5);
            ask.Settings!.Limits = new RunLimits { MaxRequests = 2 };
            ReportMessage budget = Of(await RunAsync(ask, token).ConfigureAwait(false), "budgetReached");
            CoreAssert.Equal("2,2", budget.Parameters["requests"] + "," + budget.Parameters["maxRequests"], "budget");

            MeasuredSubject fails = new MeasuredSubject(n => n < 2 ? MeasuredSubject.Reply(1, 2) : throw new SubjectException("bad", 400, false));
            r = await RunAsync(Ask(fails, 8), token).ConfigureAwait(false);
            CoreAssert.True(r.Messages!.Count(m => m.Code == "workloadFailuresInARow" && m.Parameters["failures"] == "3") == 2, "the workload and the list");
            CoreAssert.True(r.IncompleteReasons.Single() == r.Messages!.Single(m => m.Parameters.ContainsKey("workload")).Text, r.IncompleteReasons[0]);

            PerformanceResult back = PerformanceJson.Deserialize(PerformanceJson.Serialize(r));
            CoreAssert.True(back.Messages!.Count == r.Messages!.Count && back.Messages[0].Code == r.Messages[0].Code, "round trip");
            CoreAssert.Throws<ArgumentException>(() => r.Messages = new List<ReportMessage> { null! }, "null in the messages");
        }

        private static async Task ContentAsync(CancellationToken token)
        {
            PerformanceResult r = await RunAsync(Ask(new MeasuredSubject(n => throw Down(true)), 5), token).ConfigureAwait(false);
            PerformanceContent.Remove(r);
            CoreAssert.True(!PerformanceJson.Serialize(r).Contains("scripted failure", StringComparison.Ordinal), "the error is gone");
            CoreAssert.True(Of(r, "endpointNotReached").Text == r.IncompleteReasons[0] && Of(r, "endpointNotReached").Parameters["error"] == PerformanceContent.Removed, "text and code still belong together");
        }

        private static Task EstimateAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // Five requests of 4,000 and 256 tokens: 21,280.
            foreach (KeyValuePair<long, string> limit in new Dictionary<long, string> { { 26601, "" }, { 26600, "near" }, { 21281, "near" }, { 21280, "above" }, { 10, "above" } })
            {
                PerformanceRequest ask = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 5);
                ask.Settings!.Limits = new RunLimits { MaxTokens = limit.Key };
                List<ReportMessage> warnings = new PerformanceEvaluator().Plan(ask).Warnings;
                CoreAssert.Equal(limit.Value.Length > 0 ? 1 : 0, warnings.Count, "warnings for " + limit.Key);
                if (warnings.Count > 0) CoreAssert.True(warnings[0].Code == "budgetTight" && warnings[0].Parameters["tokens"] == "21280" && warnings[0].Text.StartsWith("the estimate is " + limit.Value + " a limit", StringComparison.Ordinal), warnings[0].Text);
            }
            return Task.CompletedTask;
        }
    }
}
