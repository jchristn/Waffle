namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Hosting;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Performance measurements over real loopback connections with scripted delays. Lower bounds are strict, because a
    /// response cannot arrive before it is sent; upper bounds are loose, because a busy computer adds time.
    /// </summary>
    public static class PerformanceTimingTests
    {
        private const string _Suite = "PerformanceTiming";
        // Timers may fire up to one tick early.
        private const double _Tick = 16;
        private const double _Slack = 3000;
        private static readonly string[] _Providers = new string[] { "openai", "anthropic", "gemini" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (string p in _Providers)
            {
                string provider = p;
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Stream", provider + ": every time and rate matches the scripted delays", ct => StreamAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Complete", provider + ": a non-streaming endpoint has a total time and no first output", ct => CompleteAsync(provider, ct)));
                cases.Add(new TestCaseDescriptor(_Suite, provider + "Refusal", provider + ": an endpoint that refuses to stream is measured without a stream", ct => RefusalAsync(provider, ct)));
            }
            cases.Add(new TestCaseDescriptor(_Suite, "Concurrency", "Simultaneous requests overlap, and the shared rate matches the script", ConcurrencyAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "InputScaling", "A server that is slower for longer prompts shows it", InputScalingAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "BrokenConnection", "A broken stream is a failure that is retried and left out of the times", BrokenConnectionAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "RateLimited", "HTTP 429 is counted as a failure and retried", RateLimitedAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Timeouts", "Attempt, first output and idle timeouts end the request they describe", TimeoutsAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "CancelInFlight", "Canceling in the middle of a stream returns at once with the samples so far", CancelInFlightAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Unreachable", "A closed port stops the measurement after three attempts", UnreachableAsync));
            return new TestSuiteDescriptor(_Suite, "Performance over loopback with scripted delays", cases);
        }

        private static ApiSubjectBase Subject(string provider, string baseUrl)
        {
            ApiSubjectOptions o = new ApiSubjectOptions { Endpoint = new Uri(baseUrl + "/v1"), Model = "m" };
            if (provider == "anthropic") return new AnthropicSubject(o);
            return provider == "gemini" ? new GeminiSubject(o) : new OpenAiCompatibleSubject(o);
        }

        private static PerformanceRequest Ask(ISubject subject, int warmup, int repetitions, string probe)
        {
            return new PerformanceRequest
            {
                Subject = subject,
                Seed = 5,
                Probes = new List<string> { probe },
                Settings = new RunSettings { WarmupIterations = warmup, Repetitions = repetitions, InputTokens = new List<int> { 1000 }, OutputTokens = 41, RetryBaseDelayMs = 0 }
            };
        }

        private static Task<PerformanceResult> RunAsync(PerformanceRequest request, CancellationToken token)
        {
            return new PerformanceEvaluator().RunAsync(request, null, token);
        }

        private static void Between(double least, double? actual, string what)
        {
            CoreAssert.True(actual >= least - _Tick && actual <= least + _Slack, what + " was " + actual + ", expected " + least + " or a little more");
        }

        private static async Task StreamAsync(string provider, CancellationToken token)
        {
            // Headers after 80 ms, first output 120 ms later, then 4 more parts 100 ms apart, then 60 ms to the end. The
            // warm-up is slower than everything else.
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Stream(provider, r.Index == 0 ? 900 : 80, 120, 100, 5, 60)))
            using (ApiSubjectBase subject = Subject(provider, server.BaseUrl))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 1, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
                CoreAssert.True(r.Complete && server.Requests.Count == 4 && server.Requests.All(q => q.AsksToStream()), "requests " + server.Requests.Count);
                PerformanceWorkload w = r.Workloads.Single();
                Between(80, w.Headers.Minimum, "headers");
                Between(200, w.FirstOutput.Minimum, "first output");
                Between(600, w.LastOutput.Minimum, "last output");
                Between(660, w.Total.Minimum, "total");
                CoreAssert.True(w.Headers.Median <= w.FirstByte.Median && w.FirstByte.Median <= w.FirstOutput.Median && w.FirstOutput.Median < w.LastOutput.Median && w.LastOutput.Median < w.Total.Median, "times out of order");
                // The first part can be read late on a busy computer, which shortens the window, so 400 ms is no lower bound for
                // it. The rate must be exactly 40 tokens over the window that was measured.
                foreach (PerformanceSample s in r.Samples) PerformanceMathTests.Near(40 / ((s.LastOutputMs!.Value - s.FirstOutputMs!.Value) / 1000), s.OutputTokensPerSecond, "rate of a sample");
                CoreAssert.True(w.OutputRate.Minimum >= 40 / 3.4, "rate " + w.OutputRate.Minimum);
                // 41 tokens over at least 660 ms.
                CoreAssert.True(w.EndToEndRate.Maximum <= 41 / 0.655 && w.EndToEndRate.Minimum >= 41 / 3.66, "end to end " + w.EndToEndRate.Minimum + " to " + w.EndToEndRate.Maximum);
                CoreAssert.True(r.Samples[0].Warmup && r.Samples[0].HeadersMs >= 900 - _Tick, "the warm-up sample: " + r.Samples[0].HeadersMs);
                CoreAssert.True(r.Samples.All(s => s.Exchange!.Streamed && s.OutputTokens == 41 && s.InputTokens == 1000 && s.OutputTokensSource == TokenCountSourceEnum.Reported), "samples");
                CoreAssert.True(r.Samples[0].Exchange!.ConnectionOpened == true && r.Samples.Skip(1).All(s => s.Exchange!.ConnectionOpened == false), "measured requests should reuse the connection of the warm-up");
                CoreAssert.True(r.Provider == provider && r.ServedModel == "m-1", "identity");
                CoreAssert.True(r.Timeouts.SlowestFirstOutputMs == w.FirstOutput.Maximum && r.Timeouts.LowestOutputTokensPerSecond == w.OutputRate.Minimum, "timeout inputs");
            }
        }

        private static async Task CompleteAsync(string provider, CancellationToken token)
        {
            foreach (string streaming in new string[] { "auto", "off" })
            {
                using (PacedModelServer server = new PacedModelServer(r => PacedReply.Complete(provider, 150)))
                using (ApiSubjectBase subject = Subject(provider, server.BaseUrl))
                {
                    PerformanceRequest ask = Ask(subject, 0, 2, PerformanceProbes.Throughput);
                    ask.Settings!.Streaming = streaming;
                    PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                    PerformanceWorkload w = r.Workloads.Single();
                    Between(150, w.Headers.Minimum, "headers");
                    Between(150, w.Total.Minimum, "total");
                    string reason = streaming == "off" ? "streaming was off" : "the endpoint did not stream";
                    CoreAssert.True(w.FirstOutput.Count == 0 && w.FirstOutput.Median == null && w.FirstOutput.Missing["median"] == reason, "first output reason: " + w.FirstOutput.Missing["median"]);
                    CoreAssert.True(w.OutputRate.Count == 0 && w.OutputRate.Missing["median"] == reason, "rate reason");
                    CoreAssert.True(w.EndToEndRate.Median <= 41 / 0.145 && r.Complete, "end to end " + w.EndToEndRate.Median);
                    CoreAssert.Equal(streaming == "auto", server.Requests.All(q => q.AsksToStream()), "stream option with " + streaming);
                    CoreAssert.True(r.Timeouts.FirstOutputFromTotal && r.Timeouts.SlowestFirstOutputMs == w.Total.Maximum, "timeouts without a first output");
                }
            }
        }

        private static async Task RefusalAsync(string provider, CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r => r.AsksToStream() ? PacedReply.Json(400, "{\"error\":{\"message\":\"stream is not supported\"}}", 300) : PacedReply.Complete(provider, 50)))
            using (ApiSubjectBase subject = Subject(provider, server.BaseUrl))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 0, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
                PerformanceWorkload w = r.Workloads.Single();
                CoreAssert.True(server.Requests.Count == 4 && w.Succeeded == 3 && w.Failed == 0, "requests " + server.Requests.Count);
                CoreAssert.True(r.Samples.All(s => s.Missing["firstOutputMs"] == "the endpoint refused streaming"), "reasons");
                CoreAssert.True(r.Samples[0].TotalMs < r.Samples[0].EndOffsetMs - r.Samples[0].StartOffsetMs - 200, "the refused request is part of the time");
            }
        }

        private static async Task ConcurrencyAsync(CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Stream("openai", 0, 200, 50, 5, 0)))
            using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
            {
                PerformanceRequest ask = Ask(subject, 1, 3, PerformanceProbes.Concurrency);
                ask.Settings!.ConcurrencyLevels = new List<int> { 1, 4 };
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                PerformanceWorkload one = r.Workloads[0];
                PerformanceWorkload four = r.Workloads[1];
                CoreAssert.True(r.Complete && one.Succeeded == 3 && four.Succeeded == 12 && four.WarmupRequests == 4 && server.Requests.Count == 20, "counts");
                CoreAssert.True(one.PeakInFlight == 1 && four.PeakInFlight == 4 && server.Peak == 4, "peaks " + one.PeakInFlight + " " + four.PeakInFlight + " " + server.Peak);
                // Each request takes at least 400 ms, so three rounds take at least 1.2 s for one client or for four.
                Between(1200, one.DurationMs, "duration of one client");
                Between(1200, four.DurationMs, "duration of four clients");
                CoreAssert.True(one.RequestsPerSecond <= 3 / 1.185 && four.RequestsPerSecond <= 12 / 1.185, "requests per second " + one.RequestsPerSecond + " " + four.RequestsPerSecond);
                CoreAssert.True(four.RequestsPerSecond > one.RequestsPerSecond && four.TotalOutputTokensPerSecond > one.TotalOutputTokensPerSecond, "four clients were not faster together");
                PerformanceMathTests.Near(12 * 41 / (four.DurationMs!.Value / 1000), four.TotalOutputTokensPerSecond, "tokens per second of all clients");
                CoreAssert.True(four.Missing.Count == 0 && !four.TokensEstimated, "missing values");
                CoreAssert.Equal(20, server.Requests.Select(q => q.Body).Distinct().Count(), "distinct prompts on the wire");
            }
        }

        private static async Task InputScalingAsync(CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Stream("openai", 0, r.Body.Length > 10000 ? 400 : 50, 10, 5, 0)))
            using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
            {
                PerformanceRequest ask = Ask(subject, 0, 2, PerformanceProbes.InputScaling);
                ask.Settings!.InputTokens = new List<int> { 500, 5000 };
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                Between(50, r.Workloads[0].FirstOutput.Minimum, "short prompt");
                Between(400, r.Workloads[1].FirstOutput.Minimum, "long prompt");
                CoreAssert.True(r.Workloads[1].FirstOutput.Minimum > r.Workloads[0].FirstOutput.Minimum, "the long prompt was not slower");
                CoreAssert.True(server.Requests[2].Body.Length > 19000 && server.Requests[0].Body.Length < 3000, "prompt sizes on the wire");
                // The server counts 1,000 tokens for both, which is far from either target.
                CoreAssert.Equal(2, r.Warnings.Count(w => w.Contains("the endpoint counted 1000", StringComparison.Ordinal)), "size warnings");
            }
        }

        private static async Task BrokenConnectionAsync(CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r =>
            {
                PacedReply reply = PacedReply.Stream("openai", 0, 20, 20, 5, 0);
                if (r.Index == 1) reply.Chunks.Insert(2, new ScriptedChunk(Array.Empty<byte>(), 700, true));
                return reply;
            }))
            using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 0, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
                PerformanceWorkload w = r.Workloads.Single();
                CoreAssert.Equal("4 3 1 1", w.Requests + " " + w.Succeeded + " " + w.Failed + " " + w.Retries, "counts");
                PerformanceSample failed = r.Samples.Single(s => !s.Succeeded);
                CoreAssert.True(failed.Failure == SubjectFailureEnum.Connection && failed.FirstOutputMs != null && failed.TotalMs >= 700 - _Tick && failed.OutputTokens == null, "failed sample " + failed.Failure + " after " + failed.TotalMs);
                CoreAssert.True(w.Total.Count == 3 && w.FirstOutput.Count == 3 && r.Complete, "the broken stream reached the statistics");
            }
        }

        private static async Task RateLimitedAsync(CancellationToken token)
        {
            using (PacedModelServer server = new PacedModelServer(r => r.Index % 2 == 0 ? PacedReply.Json(429, "{\"error\":{\"message\":\"slow down\"}}") : PacedReply.Stream("openai", 0, 20, 20, 3, 0)))
            using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 0, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
                PerformanceWorkload w = r.Workloads.Single();
                CoreAssert.Equal("6 3 3 3 3", w.Requests + " " + w.Succeeded + " " + w.Failed + " " + w.Retries + " " + w.Failures["HttpStatus"], "counts");
                CoreAssert.True(r.Samples[0].Exchange!.StatusCode == 429 && r.Complete, "status");
            }
        }

        private static async Task TimeoutsAsync(CancellationToken token)
        {
            foreach (SubjectFailureEnum expected in new SubjectFailureEnum[] { SubjectFailureEnum.Timeout, SubjectFailureEnum.FirstOutputTimeout, SubjectFailureEnum.IdleTimeout })
            {
                using (PacedModelServer server = new PacedModelServer(r =>
                {
                    if (r.Index > 0) return PacedReply.Stream("openai", 0, 10, 10, 3, 0);
                    PacedReply slow = PacedReply.Stream("openai", 0, 10, 10, 3, 0);
                    slow.Chunks.Insert(expected == SubjectFailureEnum.FirstOutputTimeout ? 0 : 2, ScriptedChunk.Text(": wait\n\n", -1));
                    return slow;
                }))
                using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
                {
                    PerformanceRequest ask = Ask(subject, 0, 1, PerformanceProbes.Latency);
                    ask.Settings!.AttemptTimeoutSeconds = expected == SubjectFailureEnum.Timeout ? 1 : 60;
                    ask.Settings.FirstOutputTimeoutSeconds = expected == SubjectFailureEnum.FirstOutputTimeout ? 1 : 60;
                    ask.Settings.IdleTimeoutSeconds = expected == SubjectFailureEnum.IdleTimeout ? 1 : 60;
                    PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                    CoreAssert.True(r.Samples.Count == 2 && r.Samples[0].Failure == expected && r.Samples[1].Succeeded, expected + ": " + r.Samples[0].Failure);
                    Between(1000, r.Samples[0].TotalMs, expected + " total");
                    CoreAssert.True(r.Workloads[0].Total.Maximum == r.Samples[1].TotalMs && r.Warnings.Any(w => w.Contains("timed out", StringComparison.Ordinal)), "statistics");
                }
            }
        }

        private static async Task CancelInFlightAsync(CancellationToken token)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (PacedModelServer server = new PacedModelServer(r =>
            {
                PacedReply reply = PacedReply.Stream("openai", 0, 10, 10, 3, 0);
                if (r.Index == 2)
                {
                    reply.Chunks.Insert(2, ScriptedChunk.Text(": wait\n\n", -1));
                    cts.CancelAfter(100);
                }
                return reply;
            }))
            using (ApiSubjectBase subject = Subject("openai", server.BaseUrl))
            {
                PerformanceResult r = await RunAsync(Ask(subject, 0, 5, PerformanceProbes.Latency), cts.Token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.IncompleteReasons.Single() == "canceled", "reasons: " + String.Join("; ", r.IncompleteReasons));
                CoreAssert.True(r.Workloads[0].Succeeded == 2 && r.Workloads[0].Failed == 0 && r.Workloads[0].Interrupted == 1 && r.DurationMs < 20000, "partial result after " + r.DurationMs);
            }
        }

        private static async Task UnreachableAsync(CancellationToken token)
        {
            string closed;
            using (PacedModelServer server = new PacedModelServer(r => PacedReply.Json(200, "{}"))) closed = server.BaseUrl;
            using (ApiSubjectBase subject = Subject("openai", closed))
            {
                PerformanceRequest ask = new PerformanceRequest { Subject = subject, Settings = new RunSettings { MaxRetries = 1, RetryBaseDelayMs = 0 } };
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.Samples.Count == 3 && r.Messages!.Any(m => m.Code == ReportMessageCodes.EndpointNotReached) && r.Samples.All(s => s.Failure == SubjectFailureEnum.Connection && s.HeadersMs == null), "samples " + r.Samples.Count);
                CoreAssert.True(r.ContextWindow!.Reason!.StartsWith("the endpoint could not be reached", StringComparison.Ordinal), "context reason: " + r.ContextWindow.Reason);
            }
        }
    }
}
