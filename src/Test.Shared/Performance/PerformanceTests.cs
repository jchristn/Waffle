namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// The performance evaluator with scripted measurements, so every number is exact.
    /// </summary>
    public static class PerformanceTests
    {
        private const string _Suite = "Performance";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Performance evaluator", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "DefaultPlan", "The default plan has the documented workloads and sends nothing", DefaultPlanAsync),
                new TestCaseDescriptor(_Suite, "PlanSelection", "Probes, enabled, context limits and duplicates shape the plan", PlanSelectionAsync),
                new TestCaseDescriptor(_Suite, "PlanErrors", "Invalid requests fail before anything is sent", PlanErrorsAsync),
                new TestCaseDescriptor(_Suite, "WarmupExcluded", "Warm-up samples are stored, marked and left out of every statistic", WarmupExcludedAsync),
                new TestCaseDescriptor(_Suite, "Rates", "Both rates match hand-computed values", RatesAsync),
                new TestCaseDescriptor(_Suite, "TokenSources", "Reported and estimated tokens are told apart, and the mark reaches the rates", TokenSourcesAsync),
                new TestCaseDescriptor(_Suite, "ProviderTokens", "Cached input and reasoning tokens are counted as each provider means them", ProviderTokensAsync),
                new TestCaseDescriptor(_Suite, "MissingValues", "Every null measurement has the right reason", MissingValuesAsync),
                new TestCaseDescriptor(_Suite, "Failures", "Failures are counted and stay out of the statistics", FailuresAsync),
                new TestCaseDescriptor(_Suite, "Retries", "Transient failures are retried with a new prompt, others are not", RetriesAsync),
                new TestCaseDescriptor(_Suite, "RetryAfter", "A retry waits as long as the server asks, without holding a lease", RetryAfterAsync),
                new TestCaseDescriptor(_Suite, "StopAfterFailures", "Repeated failures end a workload, or everything when nothing succeeded", StopAfterFailuresAsync),
                new TestCaseDescriptor(_Suite, "Limits", "Request, token and cost limits stop the measurement and mark it incomplete", LimitsAsync),
                new TestCaseDescriptor(_Suite, "ExactLimit", "A limit that is just enough leaves a complete result", ExactLimitAsync),
                new TestCaseDescriptor(_Suite, "Cancel", "Canceling returns the samples so far, marked incomplete", CancelAsync),
                new TestCaseDescriptor(_Suite, "StepTimeout", "The shorter of the step and run timeout ends the measurement", StepTimeoutAsync),
                new TestCaseDescriptor(_Suite, "SubjectException", "A subject's own cancellation is a failure; an unexpected error is not hidden", SubjectErrorsAsync),
                new TestCaseDescriptor(_Suite, "UniquePrefixes", "No two prompts of a run begin alike, retries and simultaneous clients included", UniquePrefixesAsync),
                new TestCaseDescriptor(_Suite, "PromptDeterminism", "The same seed gives the same prompts, another seed gives others", PromptDeterminismAsync),
                new TestCaseDescriptor(_Suite, "PromptSizes", "Prompts have the size asked for at every size", PromptSizesAsync),
                new TestCaseDescriptor(_Suite, "CachedWorkload", "Only the cached probe repeats a prompt, and it reports the difference", CachedWorkloadAsync),
                new TestCaseDescriptor(_Suite, "SettingsReachRequests", "Profile and explicit settings reach the requests with their origins", SettingsReachRequestsAsync),
                new TestCaseDescriptor(_Suite, "ConcurrencySetting", "A run-wide concurrency does not apply; one for the step does", ConcurrencySettingAsync),
                new TestCaseDescriptor(_Suite, "ExclusiveLeases", "Each attempt holds one exclusive lease; a simultaneous workload shares one", ExclusiveLeasesAsync),
                new TestCaseDescriptor(_Suite, "SharedHost", "Other work on the host never overlaps a timed request", SharedHostAsync),
                new TestCaseDescriptor(_Suite, "HeldBack", "Waits for other work on the host take the rates away and are named with a code", HeldBackAsync),
                new TestCaseDescriptor(_Suite, "RateLimit", "Requests keep to the rate, and the wait is not part of a latency", RateLimitAsync),
                new TestCaseDescriptor(_Suite, "ContextComparison", "The reported context is compared with the configured one", ContextComparisonAsync),
                new TestCaseDescriptor(_Suite, "ContextSkips", "Workloads that do not fit the reported context are skipped with a reason", ContextSkipsAsync),
                new TestCaseDescriptor(_Suite, "ContextAgain", "The context is asked for again once the model is loaded", ContextAgainAsync),
                new TestCaseDescriptor(_Suite, "TimeoutSuggestion", "Suggestions use the slowest first output and lowest rate of measured successes", TimeoutSuggestionAsync),
                new TestCaseDescriptor(_Suite, "UsageAndProgress", "Usage covers warm-up and retries, and progress reaches the plan", UsageAndProgressAsync),
                new TestCaseDescriptor(_Suite, "Json", "A result survives JSON unchanged, and other JSON is refused", JsonAsync),
                new TestCaseDescriptor(_Suite, "Redaction", "Secrets, user info and a redacted host never reach the result", RedactionAsync),
                new TestCaseDescriptor(_Suite, "Guards", "Settable properties reject null and out-of-range values and clamp measurements", GuardsAsync)
            });
        }

        private static PerformanceRequest Ask(ISubject subject, int warmup, int repetitions, params string[] probes)
        {
            return new PerformanceRequest
            {
                Subject = subject,
                Seed = 7,
                Probes = probes.Length > 0 ? probes.ToList() : null,
                Settings = new RunSettings { WarmupIterations = warmup, Repetitions = repetitions, RetryBaseDelayMs = 0 }
            };
        }

        private static Task<PerformanceResult> RunAsync(PerformanceRequest request, CancellationToken token)
        {
            return new PerformanceEvaluator().RunAsync(request, null, token);
        }

        private static async Task DefaultPlanAsync(CancellationToken token)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            PerformancePlan plan = new PerformanceEvaluator().Plan(new PerformanceRequest { Subject = subject, Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 10 } });
            string names = String.Join(" ", plan.Workloads.Select(w => w.Name + ":" + w.InputTokens + "x" + w.Concurrency + "=" + w.Requests));
            CoreAssert.Equal("latency/4000:4000x1=6 throughput/4000:4000x1=6 input-scaling/4000:4000x1=6 input-scaling/32000:32000x1=6 concurrency/1:4000x1=6 concurrency/2:4000x2=12 concurrency/4:4000x4=24", names, "workloads");
            CoreAssert.Equal("context-window latency throughput input-scaling concurrency", String.Join(" ", plan.Probes.Keys), "probes");
            CoreAssert.Equal(66L, plan.Requests, "requests");
            // 60 requests of 4,000 and 6 of 32,000.
            CoreAssert.Equal(432000L, plan.EstimatedInputTokens, "input");
            CoreAssert.Equal(66L * 256, plan.EstimatedOutputTokens, "output");
            CoreAssert.Equal((decimal?)0.60096m, plan.EstimatedCostUsd, "cost");
            CoreAssert.True(plan.Workloads.All(w => w.Settings.Values.Streaming == "auto"), "streaming is not auto");
            CoreAssert.Equal(0, subject.Requests.Count + subject.Discoveries, "requests sent while planning");
        }

        private static async Task PlanSelectionAsync(CancellationToken token)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            PerformanceEvaluator e = new PerformanceEvaluator();
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            PerformanceRequest r = Ask(subject, 0, 2, PerformanceProbes.InputScaling, PerformanceProbes.Concurrency);
            r.Settings!.InputTokens = new List<int> { 900, 300, 900, 600 };
            r.Settings.ConcurrencyLevels = new List<int> { 3, 1, 3 };
            CoreAssert.Equal("input-scaling/300 input-scaling/600 input-scaling/900 concurrency/1 concurrency/3", String.Join(" ", e.Plan(r).Workloads.Select(w => w.Name)), "sorted and distinct");
            CoreAssert.Equal(300, e.Plan(r).Workloads[4].InputTokens, "the concurrency probe uses the smallest input");

            r = Ask(subject, 1, 2, PerformanceProbes.InputScaling);
            r.Settings!.MaxContextTokens = 4256;
            PerformancePlan plan = e.Plan(r);
            CoreAssert.True(plan.Workloads[0].SkipReason == null && plan.Workloads[1].SkipReason!.Contains("32256", StringComparison.Ordinal), "4000 + 256 must just fit in 4256");
            CoreAssert.Equal(3L, plan.Requests, "skipped workloads send nothing");
            r.Settings.MaxContextTokens = 4255;
            CoreAssert.True(e.Plan(r).Workloads[0].SkipReason != null, "4000 + 256 must not fit in 4255");
            r.Settings.MaxContextTokens = null;
            r.Settings.InputTokens = new List<int> { 64000 };
            CoreAssert.True(e.Plan(r).Workloads[0].SkipReason == null, "the built-in context default must not veto a size that was asked for");
            r.Settings.MaxTokens = 100;
            CoreAssert.Equal(100, e.Plan(r).Workloads[0].OutputTokens, "maxTokens caps the output");

            RunProfile profile = new RunProfile();
            profile.Step(RunStepEnum.Performance).For(SettingScopeEnum.Probe, PerformanceProbes.Latency).Enabled = false;
            profile.Step(RunStepEnum.Performance).For(SettingScopeEnum.Probe, PerformanceProbes.Cached).Enabled = true;
            plan = e.Plan(new PerformanceRequest { Subject = subject, Profile = profile });
            CoreAssert.True(!plan.Probes.ContainsKey(PerformanceProbes.Latency) && plan.Probes.ContainsKey(PerformanceProbes.Cached), "enabled did not select");
            plan = e.Plan(new PerformanceRequest { Subject = subject, Profile = profile, Settings = new RunSettings { WarmupIterations = 0 } });
            CoreAssert.Equal("0 1", String.Join(" ", plan.Workloads.Where(w => w.Probe == PerformanceProbes.Cached).Select(w => w.WarmupIterations)), "the shared prompt needs a warm-up");
        }

        private static async Task PlanErrorsAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            RunProfile unknown = new RunProfile();
            unknown.Step(RunStepEnum.Performance).For(SettingScopeEnum.Probe, "speed").Repetitions = 3;
            RunProfile none = new RunProfile();
            none.Step(RunStepEnum.Performance).For(SettingScopeEnum.Probe, PerformanceProbes.Latency).Enabled = false;
            Dictionary<string, PerformanceRequest> bad = new Dictionary<string, PerformanceRequest>
            {
                { "Subject", new PerformanceRequest() },
                { "steps.performance.probes.speed", new PerformanceRequest { Subject = subject, Profile = unknown } },
                { "disabled", new PerformanceRequest { Subject = subject, Profile = none, Probes = new List<string> { PerformanceProbes.Latency } } },
                { "prices", new PerformanceRequest { Subject = subject, Settings = new RunSettings { Limits = new RunLimits { MaxCostUsd = 1 } } } },
                { "RequestMinimumSeconds", new PerformanceRequest { Subject = subject, TimeoutSuggestions = new TimeoutSuggestionSettings { RequestMinimumSeconds = 9000 } } }
            };
            foreach (KeyValuePair<string, PerformanceRequest> b in bad)
            {
                WaffleConfigurationException ex = CoreAssert.Throws<WaffleConfigurationException>(() => new PerformanceEvaluator().Plan(b.Value), b.Key);
                CoreAssert.True(ex.Message.Contains(b.Key, StringComparison.Ordinal), "message: " + ex.Message);
                bool threw = false;
                try
                {
                    await RunAsync(b.Value, token).ConfigureAwait(false);
                }
                catch (WaffleConfigurationException)
                {
                    threw = true;
                }
                CoreAssert.True(threw, "RunAsync accepted " + b.Key);
            }
            CoreAssert.Throws<ArgumentNullException>(() => new PerformanceEvaluator().Plan(null!), "null request");
            CoreAssert.Equal(0, subject.Requests.Count, "requests sent");
        }

        private static async Task WarmupExcludedAsync(CancellationToken token)
        {
            // Two slow warm-ups, then first outputs of 100, 200, 300 and 600.
            double[] first = new double[] { 9000, 8000, 100, 200, 300, 600 };
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(first[n], first[n] + 1000));
            PerformanceResult r = await RunAsync(Ask(subject, 2, 4, PerformanceProbes.Latency), token).ConfigureAwait(false);
            PerformanceWorkload w = r.Workloads.Single();
            CoreAssert.True(r.Complete && w.Complete && r.IncompleteReasons.Count == 0, "not complete");
            CoreAssert.Equal("4 4 0 2", w.Requests + " " + w.Succeeded + " " + w.Failed + " " + w.WarmupRequests, "counts");
            CoreAssert.Equal(4, w.FirstOutput.Count, "statistics include the warm-up");
            PerformanceMathTests.Near(100, w.FirstOutput.Minimum, "minimum");
            PerformanceMathTests.Near(250, w.FirstOutput.Median, "median");
            PerformanceMathTests.Near(300, w.FirstOutput.Mean, "mean");
            PerformanceMathTests.Near(600, w.FirstOutput.Maximum, "maximum");
            // Squared deviations 40000 + 10000 + 0 + 90000 over 3.
            PerformanceMathTests.Near(Math.Sqrt(140000.0 / 3), w.FirstOutput.StandardDeviation, "deviation");
            PerformanceMathTests.Near(62.5, w.Headers.Median, "headers");
            PerformanceMathTests.Near(125, w.FirstByte.Median, "first byte");
            PerformanceMathTests.Near(1250, w.LastOutput.Median, "last output");
            PerformanceMathTests.Near(1260, w.Total.Median, "total");
            CoreAssert.Equal("True True False False False False", String.Join(" ", r.Samples.Select(s => s.Warmup)), "stored samples");
            CoreAssert.Equal((double?)9000, r.Samples[0].FirstOutputMs, "the warm-up keeps its values");
            CoreAssert.True(r.Timeouts.SlowestFirstOutputMs == 600, "the warm-up reached the timeout suggestion");
        }

        private static async Task RatesAsync(CancellationToken token)
        {
            // 101 tokens: 100 after the first, over 2 s, is 50/s. 101 over 2.51 s end to end.
            PerformanceResult r = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(500, 2500)), 0, 3, PerformanceProbes.Throughput), token).ConfigureAwait(false);
            PerformanceWorkload w = r.Workloads.Single();
            PerformanceMathTests.Near(50, w.OutputRate.Median, "rate after first output");
            PerformanceMathTests.Near(101 / 2.51, w.EndToEndRate.Median, "rate end to end");
            CoreAssert.Equal("tokens/s", w.OutputRate.Unit, "unit");
            CoreAssert.True(w.RequestsPerSecond == null && w.Missing["requestsPerSecond"].Contains("concurrency probe", StringComparison.Ordinal), "a sequential workload has no requests per second");

            foreach (double window in new double[] { 0, 9.9 })
            {
                w = (await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(500, 500 + window)), 0, 1, PerformanceProbes.Throughput), token).ConfigureAwait(false)).Workloads.Single();
                CoreAssert.True(w.OutputRate.Median == null && w.EndToEndRate.Median != null, "a window of " + window + " ms gave a rate");
                CoreAssert.Equal("the output arrived all at once", w.OutputRate.Missing["median"], "reason");
            }
            PerformanceRequest any = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(500, 505)), 0, 1, PerformanceProbes.Throughput);
            any.MinimumRateWindowMs = 5;
            PerformanceMathTests.Near(20000, (await RunAsync(any, token).ConfigureAwait(false)).Workloads.Single().OutputRate.Median, "a window at the minimum");
        }

        private static async Task TokenSourcesAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n =>
            {
                SubjectResponse s = MeasuredSubject.Reply(100, 1100);
                s.Content = new string('x', 804);
                if (n == 1) s.Usage = null;
                if (n == 2) s.Usage = new TokenUsage();
                return s;
            });
            PerformanceResult r = await RunAsync(Ask(subject, 0, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.Equal("Reported Estimated Estimated", String.Join(" ", r.Samples.Select(s => s.OutputTokensSource)), "output sources");
            CoreAssert.Equal("Reported Estimated Estimated", String.Join(" ", r.Samples.Select(s => s.InputTokensSource)), "input sources");
            CoreAssert.Equal("101 201 201", String.Join(" ", r.Samples.Select(s => s.OutputTokens)), "output tokens");
            CoreAssert.Equal("4000 4000 4000", String.Join(" ", r.Samples.Select(s => s.InputTokens)), "input tokens");
            PerformanceWorkload w = r.Workloads.Single();
            CoreAssert.True(w.OutputRate.Estimated && w.EndToEndRate.Estimated && w.OutputTokens.Estimated && w.InputTokens.Estimated && !w.FirstOutput.Estimated, "marks");
            CoreAssert.True(r.Usage.Estimated && r.Warnings.Any(t => t.Contains("estimates", StringComparison.Ordinal)), "the usage or warning lacks the mark");

            r = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)), 0, 2, PerformanceProbes.Latency), token).ConfigureAwait(false);
            w = r.Workloads.Single();
            CoreAssert.True(!w.OutputRate.Estimated && !w.InputTokens.Estimated && !r.Usage.Estimated && r.Warnings.Count == 0, "reported tokens carry the mark");
        }

        private static async Task<PerformanceSample> OneAsync(ISubject? counts, Action<SubjectResponse> change, CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n =>
            {
                SubjectResponse s = MeasuredSubject.Reply(100, 1100);
                change(s);
                return s;
            });
            // The provider's name decides nothing.
            subject.Info.Provider = "anthropic";
            if (counts != null)
            {
                subject.Info.Provider = "mine";
                subject.Capabilities.InputIncludesCached = counts.Capabilities.InputIncludesCached;
                subject.Capabilities.OutputIncludesReasoning = counts.Capabilities.OutputIncludesReasoning;
            }
            return (await RunAsync(Ask(subject, 0, 1, PerformanceProbes.Latency), token).ConfigureAwait(false)).Samples.Single();
        }

        private static async Task ProviderTokensAsync(CancellationToken token)
        {
            ApiSubjectOptions o = new ApiSubjectOptions { Model = "m", Endpoint = new Uri("http://localhost:1") };
            using (AnthropicSubject anthropicSubject = new AnthropicSubject(o))
            using (GeminiSubject geminiSubject = new GeminiSubject(o))
            using (OpenAiCompatibleSubject openAiSubject = new OpenAiCompatibleSubject(o))
            using (OpenAiCompatibleSubject apart = new OpenAiCompatibleSubject(o))
            {
                CoreAssert.True(geminiSubject.Capabilities.OutputIncludesReasoning, "gemini adds thoughts to the output itself");
                apart.Capabilities.OutputIncludesReasoning = false;
                await ProviderTokensAsync(anthropicSubject, apart, openAiSubject, token).ConfigureAwait(false);
            }
        }

        private static async Task ProviderTokensAsync(ISubject anthropicCounts, ISubject apartCounts, ISubject openAiCounts, CancellationToken token)
        {
            TokenUsage usage = new TokenUsage { InputTokens = 100, OutputTokens = 101, CachedInputTokens = 3000, CacheWriteTokens = 50, ReasoningTokens = 60 };
            CoreAssert.Equal((long?)3150, (await OneAsync(anthropicCounts, s => s.Usage = usage, token).ConfigureAwait(false)).InputTokens, "anthropic counts cached input apart");
            CoreAssert.Equal((long?)100, (await OneAsync(null, s => s.Usage = usage, token).ConfigureAwait(false)).InputTokens, "a subject that says nothing includes cached input");
            CoreAssert.Equal((long?)101, (await OneAsync(anthropicCounts, s => s.Usage = usage, token).ConfigureAwait(false)).OutputTokens, "anthropic includes reasoning");
            CoreAssert.Equal((long?)100, (await OneAsync(apartCounts, s => s.Usage = usage, token).ConfigureAwait(false)).InputTokens, "cached input is included");
            CoreAssert.Equal((long?)100, (await OneAsync(openAiCounts, s => s.Usage = usage, token).ConfigureAwait(false)).InputTokens, "openai includes cached input");

            // 60 of 101 tokens were reasoning that was never streamed: 40 after the first over 1 s.
            PerformanceSample hidden = await OneAsync(openAiCounts, s => s.Usage = usage, token).ConfigureAwait(false);
            PerformanceMathTests.Near(40, hidden.OutputTokensPerSecond, "hidden reasoning");
            CoreAssert.Equal((long?)101, hidden.OutputTokens, "output with reasoning");
            PerformanceSample shown = await OneAsync(openAiCounts, s => { s.Usage = usage; s.Exchange!.FirstReasoningMs = 100; }, token).ConfigureAwait(false);
            PerformanceMathTests.Near(100, shown.OutputTokensPerSecond, "streamed reasoning");
            // A subject that reports 101 answer tokens and 60 reasoning tokens apart.
            PerformanceSample added = await OneAsync(apartCounts, s => s.Usage = usage, token).ConfigureAwait(false);
            CoreAssert.Equal((long?)161, added.OutputTokens, "output with reasoning added");
            PerformanceMathTests.Near(100, added.OutputTokensPerSecond, "reasoning reported apart");
        }

        private static async Task MissingValuesAsync(CancellationToken token)
        {
            PerformanceSample s = await OneAsync(null, r => r.Exchange = null, token).ConfigureAwait(false);
            foreach (string name in new string[] { "headersMs", "firstByteMs", "firstOutputMs", "lastOutputMs", "outputTokensPerSecond" }) CoreAssert.Equal("the subject does not measure it", s.Missing[name], name);
            CoreAssert.True(s.TotalMs != null && s.HeadersMs == null && s.FirstOutputMs == null, "without an exchange only the total is known");
            CoreAssert.Equal("not reported by the endpoint", s.Missing["cachedInputTokens"], "cached tokens");
            CoreAssert.Equal("not reported by the endpoint", s.Missing["reasoningTokens"], "reasoning tokens");

            s = await OneAsync(null, r => r.Exchange = new SubjectExchange { StreamRequested = true, HeadersMs = 5, FirstByteMs = 6, TotalMs = 2020 }, token).ConfigureAwait(false);
            CoreAssert.Equal("the endpoint did not stream", s.Missing["firstOutputMs"], "ignored stream");
            CoreAssert.Equal("the endpoint did not stream", s.Missing["outputTokensPerSecond"], "rate without a stream");
            PerformanceMathTests.Near(50, s.EndToEndTokensPerSecond, "end to end");
            s = await OneAsync(null, r => r.Exchange = new SubjectExchange { StreamRefused = true, TotalMs = 1000 }, token).ConfigureAwait(false);
            CoreAssert.Equal("the endpoint refused streaming", s.Missing["firstOutputMs"], "refused stream");
            CoreAssert.Equal("no body arrived", s.Missing["headersMs"], "headers");
            s = await OneAsync(null, r => r.Exchange = new SubjectExchange { StreamRequested = true, Streamed = true, TotalMs = 1000 }, token).ConfigureAwait(false);
            CoreAssert.Equal("the response contained no output", s.Missing["firstOutputMs"], "empty stream");
            s = await OneAsync(null, r => { r.Content = ""; r.Usage = new TokenUsage { InputTokens = 5 }; }, token).ConfigureAwait(false);
            CoreAssert.True(s.OutputTokens == 0 && s.EndToEndTokensPerSecond == null && s.Missing["endToEndTokensPerSecond"] == "the response contained no output", "no tokens");
            s = await OneAsync(null, r => r.Usage = new TokenUsage { InputTokens = 5, OutputTokens = 1 }, token).ConfigureAwait(false);
            CoreAssert.Equal("fewer than two output tokens were streamed", s.Missing["outputTokensPerSecond"], "one token");

            PerformanceRequest off = Ask(new MeasuredSubject(n => new SubjectResponse { Content = "x", Exchange = new SubjectExchange { TotalMs = 10 } }), 0, 2, PerformanceProbes.Latency);
            off.Settings!.Streaming = "off";
            PerformanceResult result = await RunAsync(off, token).ConfigureAwait(false);
            CoreAssert.Equal("streaming was off", result.Workloads[0].FirstOutput.Missing["median"], "statistic reason");
            CoreAssert.True(result.Warnings.Any(w => w.Contains("streaming was off", StringComparison.Ordinal)), "warning");
            CoreAssert.Equal("measured only by the concurrency probe", result.Workloads[0].Missing["totalOutputTokensPerSecond"], "aggregate");
        }

        private static SubjectException Failure(bool transient, SubjectFailureEnum kind)
        {
            return new SubjectException("scripted failure", 500, transient) { Failure = kind, Exchange = new SubjectExchange { StatusCode = 500, HeadersMs = 1, TotalMs = 99999 } };
        }

        private static async Task FailuresAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => n == 1 ? throw Failure(false, SubjectFailureEnum.HttpStatus) : n == 3 ? throw Failure(false, SubjectFailureEnum.Timeout) : MeasuredSubject.Reply(100, 1100));
            PerformanceResult r = await RunAsync(Ask(subject, 0, 5, PerformanceProbes.Latency), token).ConfigureAwait(false);
            PerformanceWorkload w = r.Workloads.Single();
            CoreAssert.Equal("5 3 2 0", w.Requests + " " + w.Succeeded + " " + w.Failed + " " + w.Retries, "counts");
            PerformanceMathTests.Near(0.4, w.FailureRate, "failure rate");
            CoreAssert.Equal("HttpStatus=1 Timeout=1", String.Join(" ", w.Failures.Select(f => f.Key + "=" + f.Value)), "kinds");
            CoreAssert.True(w.Total.Count == 3 && w.Total.Maximum == 1110 && w.Headers.Minimum == 25, "a failure reached the statistics");
            CoreAssert.True(w.Complete && r.Complete, "single failures leave the workload complete");
            PerformanceSample failed = r.Samples[1];
            CoreAssert.True(!failed.Succeeded && failed.Error == "scripted failure" && failed.TotalMs == 99999 && failed.OutputTokens == null && failed.InputTokensSource == null, "failed sample");
            foreach (string name in new string[] { "firstByteMs", "firstOutputMs", "lastOutputMs", "inputTokens", "outputTokens", "cachedInputTokens", "reasoningTokens", "outputTokensPerSecond", "endToEndTokensPerSecond" })
                CoreAssert.Equal("the request failed", failed.Missing[name], name);
            CoreAssert.True(r.Warnings.Any(t => t.Contains("timed out", StringComparison.Ordinal)) && r.Timeouts.SlowestFirstOutputMs == 100, "timeout advice");
        }

        private static async Task RetriesAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => n < 2 ? throw Failure(true, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100));
            PerformanceRequest ask = Ask(subject, 0, 2, PerformanceProbes.Latency);
            ask.Settings!.MaxRetries = 2;
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.Equal("0.1 0.2 0.3 1.1", String.Join(" ", r.Samples.Select(s => s.Iteration + "." + s.Attempt)), "attempts");
            CoreAssert.Equal("True True False False", String.Join(" ", r.Samples.Select(s => s.Retried)), "retried");
            PerformanceWorkload w = r.Workloads.Single();
            CoreAssert.Equal("4 2 2 2", w.Requests + " " + w.Succeeded + " " + w.Failed + " " + w.Retries, "counts");
            CoreAssert.Equal(4, subject.Prompts.Select(p => p.Substring(0, 32)).Distinct().Count(), "a retry repeated its prompt");

            subject = new MeasuredSubject(n => n == 1 ? throw Failure(false, SubjectFailureEnum.HttpStatus) : MeasuredSubject.Reply(100, 1100));
            r = await RunAsync(Ask(subject, 0, 2, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.Equal(2, r.Samples.Count, "a permanent failure was retried");

            subject = new MeasuredSubject(n => n < 3 ? throw Failure(true, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100));
            ask = Ask(subject, 0, 2, PerformanceProbes.Latency);
            ask.Settings!.MaxRetries = 2;
            r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.Equal("0.1 0.2 0.3 1.1", String.Join(" ", r.Samples.Select(s => s.Iteration + "." + s.Attempt)), "attempts after the last retry");
        }

        private static async Task RetryAfterAsync(CancellationToken token)
        {
            RecordingLimiter limiter = new RecordingLimiter();
            int heldDuringSend = 0;
            MeasuredSubject subject = new MeasuredSubject(n =>
            {
                heldDuringSend = Math.Max(heldDuringSend, limiter.Held);
                return n == 0 ? throw new SubjectException("busy", 429, true, TimeSpan.FromMilliseconds(400)) : MeasuredSubject.Reply(100, 1100);
            });
            PerformanceRequest ask = Ask(subject, 0, 1, PerformanceProbes.Latency);
            ask.Limiter = limiter;
            ask.TimeProvider = new EarlyClock();
            Task<PerformanceResult> run = RunAsync(ask, token);
            bool free = false;
            while (!run.IsCompleted)
            {
                if (subject.Requests.Count == 1 && limiter.Held == 0) free = true;
                await Task.Delay(5, token).ConfigureAwait(false);
            }
            PerformanceResult r = await run.ConfigureAwait(false);
            CoreAssert.True(r.Samples[1].StartOffsetMs - r.Samples[0].EndOffsetMs >= 399, "waited " + (r.Samples[1].StartOffsetMs - r.Samples[0].EndOffsetMs));
            CoreAssert.True(r.Samples[1].WaitMs < 395, "the retry delay was counted as limiter wait");
            CoreAssert.True(free && heldDuringSend == 1 && limiter.Leases.Count == 2, "the lease was held during the retry delay");
        }

        private static async Task StopAfterFailuresAsync(CancellationToken token)
        {
            MeasuredSubject dead = new MeasuredSubject(n => throw Failure(false, SubjectFailureEnum.Connection));
            PerformanceResult r = await RunAsync(Ask(dead, 1, 5, PerformanceProbes.Latency, PerformanceProbes.Throughput), token).ConfigureAwait(false);
            CoreAssert.Equal(3, dead.Requests.Count, "requests to a dead endpoint");
            CoreAssert.True(!r.Complete && r.IncompleteReasons.Count == 1 && r.IncompleteReasons[0].Contains("nothing succeeded", StringComparison.Ordinal), "reasons: " + String.Join("; ", r.IncompleteReasons));
            CoreAssert.True(r.Workloads.Count == 2 && r.Workloads.All(w => !w.Complete && w.IncompleteReason != null), "workloads");
            CoreAssert.Equal("no request succeeded", r.Workloads[0].Total.Missing["median"], "reason with failures");
            CoreAssert.Equal("no measured request was sent", r.Workloads[1].Total.Missing["median"], "reason without requests");
            CoreAssert.True(r.Timeouts.RequestSeconds == null && r.Timeouts.Reason != null, "a suggestion without data");

            MeasuredSubject later = new MeasuredSubject(n => n >= 2 && n < 5 ? throw Failure(false, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100));
            r = await RunAsync(Ask(later, 0, 8, PerformanceProbes.Latency, PerformanceProbes.Throughput), token).ConfigureAwait(false);
            CoreAssert.Equal(5 + 8, later.Requests.Count, "only the failing workload stops");
            CoreAssert.True(!r.Complete && !r.Workloads[0].Complete && r.Workloads[1].Complete, "completeness");
            CoreAssert.True(r.IncompleteReasons.Single().StartsWith("latency/4000: stopped after 3 failed", StringComparison.Ordinal), r.IncompleteReasons[0]);

            dead = new MeasuredSubject(n => throw Failure(false, SubjectFailureEnum.Connection));
            PerformanceRequest never = Ask(dead, 0, 6, PerformanceProbes.Latency);
            never.StopAfterFailures = 0;
            r = await RunAsync(never, token).ConfigureAwait(false);
            CoreAssert.True(dead.Requests.Count == 6 && !r.Complete && r.IncompleteReasons[0].Contains("no request succeeded", StringComparison.Ordinal), "0 must never stop early");
        }

        private static async Task LimitsAsync(CancellationToken token)
        {
            // Each response uses 4,000 + 101 tokens and costs 0.004 + 0.00101. It may use 4,000 + 256 and cost 0.004 + 0.00256.
            PricingSettings prices = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 10 };
            Dictionary<RunLimits, int> limits = new Dictionary<RunLimits, int>
            {
                { new RunLimits { MaxRequests = 3 }, 3 },
                { new RunLimits { MaxTokens = 2 * 4101 + 4256 }, 3 },
                { new RunLimits { MaxTokens = 2 * 4101 + 4255 }, 2 },
                { new RunLimits { MaxTokens = 4255 }, 0 },
                { new RunLimits { MaxCostUsd = 0.01658m }, 3 },
                { new RunLimits { MaxCostUsd = 0.01657m }, 2 },
                { new RunLimits { MaxCostUsd = 0m }, 0 }
            };
            foreach (KeyValuePair<RunLimits, int> limit in limits)
            {
                MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
                PerformanceRequest ask = Ask(subject, 1, 5, PerformanceProbes.Latency, PerformanceProbes.Throughput);
                ask.Settings!.Limits = limit.Key;
                ask.Pricing = prices;
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                CoreAssert.Equal(limit.Value, subject.Requests.Count, "requests under " + String.Join("; ", r.IncompleteReasons));
                CoreAssert.True(!r.Complete && r.IncompleteReasons.Single().StartsWith("limits.", StringComparison.Ordinal), "reason");
                CoreAssert.True(r.Usage.Requests == limit.Value && r.Workloads.All(w => !w.Complete), "usage");
            }

            MeasuredSubject many = new MeasuredSubject(async (n, r, t) =>
            {
                await Task.Delay(5, t).ConfigureAwait(false);
                return MeasuredSubject.Reply(100, 1100);
            });
            PerformanceRequest together = Ask(many, 0, 50, PerformanceProbes.Concurrency);
            together.Settings!.ConcurrencyLevels = new List<int> { 16 };
            together.Settings.Limits = new RunLimits { MaxRequests = 37 };
            PerformanceResult result = await RunAsync(together, token).ConfigureAwait(false);
            CoreAssert.True(many.Requests.Count == 37 && result.Workloads[0].Succeeded == 37, "simultaneous clients passed the limit: " + many.Requests.Count);
        }

        private static async Task ExactLimitAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            PerformanceRequest ask = Ask(subject, 1, 5, PerformanceProbes.Latency);
            ask.Settings!.Limits = new RunLimits { MaxRequests = 6, MaxTokens = 5 * 4101 + 4256 };
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && subject.Requests.Count == 6, "reasons: " + String.Join("; ", r.IncompleteReasons));

            // One request short: the warm-up must not stand in for the measured iteration that is missing.
            ask.Settings.Limits = new RunLimits { MaxRequests = 5 };
            r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(!r.Complete && !r.Workloads[0].Complete && r.Workloads[0].Succeeded == 4, "a workload that lacks one iteration looks complete");
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
                {
                    if (n == 3)
                    {
                        cts.Cancel();
                        await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    }
                    return MeasuredSubject.Reply(100, 1100);
                });
                PerformanceResult r = await RunAsync(Ask(subject, 1, 5, PerformanceProbes.Latency, PerformanceProbes.Throughput), cts.Token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.IncompleteReasons.Single() == "canceled", "reasons: " + String.Join("; ", r.IncompleteReasons));
                CoreAssert.True(r.Samples.Count == 3 && r.Workloads[0].Succeeded == 2 && r.Workloads[0].Interrupted == 1 && r.Workloads[0].Failed == 0, "partial samples");
                CoreAssert.True(r.Workloads[0].FirstOutput.Median == 100 && r.Timeouts.RequestSeconds != null, "partial statistics");
                CoreAssert.True(r.Workloads.Count == 2 && r.Workloads[1].IncompleteReason == "canceled", "the workload that never ran");
                CoreAssert.Equal(4, subject.Requests.Count, "requests after canceling");
                PerformanceJson.Deserialize(PerformanceJson.Serialize(r));

                subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
                r = await RunAsync(Ask(subject, 1, 5), cts.Token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && subject.Requests.Count == 0 && subject.Discoveries == 0 && r.Workloads.Count == 7, "a token that was already canceled");
            }

            // Canceling while waiting for the limiter leaves no lease and no place in its queue.
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(4, 4);
            MeasuredSubject waiting = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            waiting.Info.Endpoint = "http://model.test/v1";
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "model.test:80" }, token).ConfigureAwait(false))
            {
                PerformanceRequest ask = Ask(waiting, 0, 1, PerformanceProbes.Latency);
                ask.Limiter = limiter;
                Task<PerformanceResult> run = RunAsync(ask, cts.Token);
                while (limiter.Waiting < 1) await Task.Delay(5, token).ConfigureAwait(false);
                cts.Cancel();
                PerformanceResult r = await run.ConfigureAwait(false);
                CoreAssert.True(!r.Complete && waiting.Requests.Count == 0 && limiter.Waiting == 0 && r.Workloads[0].Interrupted == 0, "canceled in the queue");
            }
            CoreAssert.Equal(0, limiter.Active, "leases left");
        }

        private static async Task StepTimeoutAsync(CancellationToken token)
        {
            foreach (string which in new string[] { "stepTimeoutSeconds", "runTimeoutSeconds" })
            {
                MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
                {
                    if (n >= 2) await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return MeasuredSubject.Reply(100, 1100);
                });
                PerformanceRequest ask = Ask(subject, 0, 5, PerformanceProbes.Latency);
                ask.Settings!.StepTimeoutSeconds = which == "stepTimeoutSeconds" ? 1 : 500;
                ask.Settings.RunTimeoutSeconds = which == "stepTimeoutSeconds" ? 500 : 1;
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                CoreAssert.Equal(which + " of 1 reached", r.IncompleteReasons.Single(), "reason");
                CoreAssert.True(r.DurationMs >= 990 && r.Workloads[0].Succeeded == 2 && r.Workloads[0].Failed == 0 && r.Workloads[0].Interrupted == 1, "partial result after " + r.DurationMs);
            }
        }

        private static async Task SubjectErrorsAsync(CancellationToken token)
        {
            MeasuredSubject gaveUp = new MeasuredSubject(n => n == 0 ? throw new TaskCanceledException("own timeout") : MeasuredSubject.Reply(100, 1100));
            PerformanceResult r = await RunAsync(Ask(gaveUp, 0, 1, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && r.Samples.Count == 2 && r.Samples[0].Failure == SubjectFailureEnum.Timeout, "the subject's own cancellation");

            bool thrown = false;
            try
            {
                await RunAsync(Ask(new MeasuredSubject(n => throw new InvalidOperationException("bug")), 0, 1, PerformanceProbes.Latency), token).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex)
            {
                thrown = ex.Message == "bug";
            }
            CoreAssert.True(thrown, "a bug in the subject was hidden");
        }

        private static async Task UniquePrefixesAsync(CancellationToken token)
        {
            int n = 0;
            MeasuredSubject subject = new MeasuredSubject(i => Interlocked.Increment(ref n) % 5 == 0 ? throw Failure(true, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100));
            PerformanceResult r = await RunAsync(Ask(subject, 2, 4), token).ConfigureAwait(false);
            List<string> prompts = subject.Prompts;
            CoreAssert.True(prompts.Count > 66 && r.Samples.Count == prompts.Count, "prompts " + prompts.Count);
            // 8 characters are at most a few tokens, less than any cache keeps.
            foreach (int length in new int[] { 32, 8 }) CoreAssert.Equal(prompts.Count, prompts.Select(p => p.Substring(0, length)).Distinct().Count(), "distinct beginnings of " + length + " characters");
            CoreAssert.True(subject.Requests.All(q => q.System == null && q.Messages.Count == 1 && q.Tools.Count == 0), "something precedes the prefix");
            // The filler differs too, for servers that reuse text further in.
            List<string> lines = prompts.SelectMany(p => p.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Take(20)).ToList();
            CoreAssert.True(lines.Distinct().Count() > lines.Count * 0.99, "the filler repeats");
        }

        private static async Task PromptDeterminismAsync(CancellationToken token)
        {
            List<HashSet<string>> runs = new List<HashSet<string>>();
            foreach (int seed in new int[] { 7, 7, 8 })
            {
                MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
                {
                    // Arrival order differs between runs, and must not change the prompts.
                    await Task.Delay(n * 7 % 11, t).ConfigureAwait(false);
                    return MeasuredSubject.Reply(100, 1100);
                });
                PerformanceRequest ask = Ask(subject, 1, 3);
                ask.Seed = seed;
                PerformanceResult result = await RunAsync(ask, token).ConfigureAwait(false);
                CoreAssert.Equal(seed, result.Seed, "recorded seed");
                runs.Add(subject.Prompts.ToHashSet(StringComparer.Ordinal));
            }
            CoreAssert.True(runs[0].SetEquals(runs[1]), "the same seed gave other prompts");
            CoreAssert.True(!runs[0].Overlaps(runs[2]), "another seed gave the same prompt");
            // Pinned, so that a change to the generator is noticed.
            CoreAssert.Equal("35a2d29bea7c5f06a218b28e34164056", PerformancePrompts.Unique(1, "a", 200, 10).Substring(0, 32), "first prompt");

            PerformanceRequest drawn = Ask(new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)), 0, 1, PerformanceProbes.Latency);
            drawn.Seed = null;
            int a = (await RunAsync(drawn, token).ConfigureAwait(false)).Seed;
            int b = (await RunAsync(drawn, token).ConfigureAwait(false)).Seed;
            CoreAssert.True(a != b, "two runs drew the same seed");
        }

        private static async Task PromptSizesAsync(CancellationToken token)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            foreach (int size in new int[] { 200, 201, 1000, 4000, 32000, 200000 })
            {
                CoreAssert.Equal(size * 4 - 16, PerformancePrompts.Unique(3, "k", size, 256).Length, "unique " + size);
                CoreAssert.Equal(size * 4 - 16, PerformancePrompts.Shared(3, "w", "k", size, 256).Length, "shared " + size);
            }
            string small = PerformancePrompts.Unique(3, "k", 1, 1);
            CoreAssert.True(small.Length < 400 && small.Contains("Write a plain story", StringComparison.Ordinal), "smallest prompt " + small.Length);
            CoreAssert.True(PerformancePrompts.Unique(3, "k", 500, 777).Contains("at least 777 words", StringComparison.Ordinal), "output size");
            foreach (int bad in new int[] { 0, -1, 2000001 })
            {
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => PerformancePrompts.Unique(1, "k", bad, 1), "input " + bad);
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => PerformancePrompts.Shared(1, "w", "k", 1, bad), "output " + bad);
            }
            CoreAssert.Throws<ArgumentException>(() => PerformancePrompts.Unique(1, " ", 10, 1), "blank key");
            CoreAssert.Throws<ArgumentNullException>(() => PerformancePrompts.Shared(1, "w", null!, 10, 1), "null key");
        }

        private static async Task CachedWorkloadAsync(CancellationToken token)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            MeasuredSubject? subject = null;
            subject = new MeasuredSubject((n, q, t) =>
            {
                bool hit;
                lock (seen) hit = !seen.Add(q.Messages[0].Content.Substring(0, 4000));
                SubjectResponse s = MeasuredSubject.Reply(hit ? 200 : 1000, 3000);
                s.Usage!.CachedInputTokens = hit ? 3900 : 0;
                return Task.FromResult(s);
            });
            PerformanceResult r = await RunAsync(Ask(subject, 1, 4, PerformanceProbes.Cached), token).ConfigureAwait(false);
            CoreAssert.Equal("cached/cold cached/warm", String.Join(" ", r.Workloads.Select(w => w.Name)), "workloads");
            CoreAssert.True(!r.Workloads[0].SharedPrompt && r.Workloads[1].SharedPrompt, "marks");
            CacheBenefit c = r.Cache!;
            CoreAssert.Equal("first output 1000 200 800 0.2 3900", c.Basis + " " + c.ColdMedianMs + " " + c.WarmMedianMs + " " + c.SavedMs + " " + c.Ratio!.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + c.MedianCachedInputTokens, "benefit");
            CoreAssert.Equal(10, subject.Prompts.Distinct().Count(), "a whole prompt was repeated, which a response cache could answer");

            r = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(n < 5 ? 100 : 300, 1100)), 1, 4, PerformanceProbes.Cached), token).ConfigureAwait(false);
            CoreAssert.True(r.Cache!.SavedMs == -200 && r.Cache.MedianCachedInputTokens == null && r.Cache.Missing["medianCachedInputTokens"].Length > 0, "a slower shared prompt must show as negative");
            r = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)), 1, 1, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.True(r.Cache == null && r.ContextWindow == null, "probes that were not selected");
        }

        private static async Task SettingsReachRequestsAsync(CancellationToken token)
        {
            RunProfile profile = RunProfileJson.Parse("{\"schemaVersion\":\"1.0\",\"name\":\"p\",\"defaults\":{\"temperature\":0.5,\"attemptTimeoutSeconds\":90},"
                + "\"steps\":{\"performance\":{\"repetitions\":2,\"warmupIterations\":0,\"streaming\":\"on\",\"probes\":{\"throughput\":{\"repetitions\":3,\"outputTokens\":99}}}}}");
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            PerformanceRequest ask = new PerformanceRequest
            {
                Subject = subject,
                Profile = profile,
                Probes = new List<string> { PerformanceProbes.Latency, PerformanceProbes.Throughput },
                Settings = new RunSettings { Temperature = 0.25, TopP = 0.5, ReasoningEffort = "low", SamplingSeed = 11, FirstOutputTimeoutSeconds = 12, IdleTimeoutSeconds = 13, CaptureContent = true, Repetitions = 1 }
            };
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            // The explicit value replaces the step's, and the probe's own value stays.
            CoreAssert.Equal("1 3", String.Join(" ", r.Workloads.Select(w => w.Requests)), "repetitions");
            CoreAssert.Equal("256 99 99 99", String.Join(" ", subject.Requests.Select(q => q.Sampling.MaxTokens)), "output tokens");
            SubjectRequest q0 = subject.Requests[0];
            CoreAssert.Equal("0.25 0.5 low 11 90 12 13 On True", FormattableString.Invariant($"{q0.Sampling.Temperature} {q0.Sampling.TopP} {q0.Sampling.ReasoningEffort} {q0.Sampling.Seed} {q0.AttemptTimeoutSeconds} {q0.FirstOutputTimeoutSeconds} {q0.IdleTimeoutSeconds} {q0.Streaming} {q0.CaptureContent}"), "request");
            CoreAssert.Equal("1 request", Setting(r, "latency", "repetitions"), "explicit origin");
            CoreAssert.Equal("3 probe throughput", Setting(r, "throughput", "repetitions"), "probe origin");
            CoreAssert.Equal("on step performance", Setting(r, "latency", "streaming"), "step origin");
            CoreAssert.Equal("4000, 32000 default", Setting(r, "latency", "inputTokens"), "default origin");

            subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            r = await RunAsync(Ask(subject, 0, 1, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.True(subject.Requests[0].Streaming == StreamingModeEnum.Auto && !subject.Requests[0].CaptureContent && subject.Requests[0].Sampling.Temperature == null, "defaults");
            CoreAssert.Equal("auto default", Setting(r, "latency", "streaming"), "the step streams by default");
            PerformanceRequest full = Ask(subject, 0, 1, PerformanceProbes.Latency);
            full.Settings!.TelemetryLevel = "full";
            await RunAsync(full, token).ConfigureAwait(false);
            CoreAssert.True(subject.Requests[1].CaptureContent, "the full level keeps bodies");
        }

        private static string Setting(PerformanceResult r, string probe, string name)
        {
            PerformanceSettingValue v = r.Settings.Single(s => s.Probe == probe && s.Name == name);
            return v.Value + " " + v.Origin;
        }

        private static async Task ConcurrencySettingAsync(CancellationToken token)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100));
            RunProfile profile = new RunProfile();
            profile.Defaults.Concurrency = 8;
            PerformanceRequest ask = new PerformanceRequest { Subject = subject, Profile = profile, Probes = new List<string> { PerformanceProbes.Latency, PerformanceProbes.Concurrency } };
            PerformancePlan plan = new PerformanceEvaluator().Plan(ask);
            CoreAssert.Equal("1 1 2 4", String.Join(" ", plan.Workloads.Select(w => w.Concurrency)), "the run's concurrency distorts latency");
            profile.Step(RunStepEnum.Performance).Settings.Concurrency = 3;
            plan = new PerformanceEvaluator().Plan(ask);
            CoreAssert.Equal("3 1 2 4", String.Join(" ", plan.Workloads.Select(w => w.Concurrency)), "the step's concurrency");
        }

        private static async Task ExclusiveLeasesAsync(CancellationToken token)
        {
            RecordingLimiter limiter = new RecordingLimiter();
            int wrong = 0;
            MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
            {
                if (limiter.Held != 1) Interlocked.Increment(ref wrong);
                await Task.Delay(2, t).ConfigureAwait(false);
                return n == 1 ? throw Failure(true, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100);
            });
            subject.Info.Endpoint = "https://Models.Test/v1";
            PerformanceRequest ask = Ask(subject, 1, 2, PerformanceProbes.ContextWindow, PerformanceProbes.Latency, PerformanceProbes.Concurrency);
            ask.Limiter = limiter;
            ask.RunId = "run_1";
            ask.Labels = new Dictionary<string, string> { { "team", "a" } };
            ask.Settings!.ConcurrencyLevels = new List<int> { 4 };
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && wrong == 0 && limiter.Held == 0, "leases held while sending: " + wrong);
            // One plain lease for each context question, four attempts of the latency probe, and one for all of concurrency.
            CoreAssert.Equal("False True True True True True False", String.Join(" ", limiter.Leases.Select(l => l.Exclusive)), "leases");
            CoreAssert.True(limiter.Leases.All(l => l.Host == "models.test:443" && l.Purpose == RequestPurposeEnum.Performance && l.RunId == "run_1" && l.Labels["team"] == "a"), "lease details");
            CoreAssert.Equal("run_1", r.RunId, "run id");
        }

        private static async Task SharedHostAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(8, 8);
            int others = 0;
            int overlaps = 0;
            MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    if (Volatile.Read(ref others) > 0) Interlocked.Increment(ref overlaps);
                    await Task.Delay(1, t).ConfigureAwait(false);
                }
                return MeasuredSubject.Reply(100, 1100);
            });
            subject.Info.Endpoint = "http://model.test/v1";
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                int served = 0;
                List<Task> traffic = Enumerable.Range(0, 4).Select(i => Task.Run(async () =>
                {
                    while (!stop.IsCancellationRequested)
                    {
                        using (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "model.test:80" }, token).ConfigureAwait(false))
                        {
                            Interlocked.Increment(ref others);
                            await Task.Delay(1, token).ConfigureAwait(false);
                            Interlocked.Decrement(ref others);
                            Interlocked.Increment(ref served);
                        }
                    }
                }, token)).ToList();
                PerformanceRequest ask = Ask(subject, 1, 5, PerformanceProbes.Latency, PerformanceProbes.Concurrency);
                ask.Limiter = limiter;
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                stop.Cancel();
                await Task.WhenAll(traffic).ConfigureAwait(false);
                CoreAssert.True(r.Complete && overlaps == 0, "overlaps " + overlaps);
                CoreAssert.True(served > 0 && subject.Requests.Count == 6 * 8, "the other work never ran");
            }
        }

        private static async Task<PerformanceResult> BesideAsync(int levels, bool busy, LimiterScopeEnum scope, CancellationToken token, string? group = null, string? otherGroup = null)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(8, 8);
            MeasuredSubject subject = new MeasuredSubject(async (n, r, t) =>
            {
                await Task.Delay(2, t).ConfigureAwait(false);
                return MeasuredSubject.Reply(100, 1100);
            });
            subject.Info.Endpoint = "http://model.test/v1";
            PerformanceRequest ask = Ask(subject, 0, 4, PerformanceProbes.Concurrency);
            ask.Settings!.ConcurrencyLevels = new List<int> { levels };
            ask.Limiter = group == null ? limiter : new RunnerGatedLimiter(new RunnerPauseGate(), limiter, "run_mine", group);
            ask.LimiterScope = scope;
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                IDisposable? first = busy ? await limiter.AcquireAsync(new ConcurrencyRequest { Host = "model.test:80", RunId = "run_other", Group = otherGroup }, token).ConfigureAwait(false) : null;
                Task other = !busy ? Task.CompletedTask : Task.Run(async () =>
                {
                    // Another run with one request after the other, each of 40 ms.
                    while (!stop.IsCancellationRequested)
                    {
                        Task<IDisposable> next = limiter.AcquireAsync(new ConcurrencyRequest { Host = "model.test:80", RunId = "run_other", Group = otherGroup }, token);
                        await Task.Delay(40, token).ConfigureAwait(false);
                        first?.Dispose();
                        first = await next.ConfigureAwait(false);
                    }
                    first?.Dispose();
                }, token);
                PerformanceResult ret = await RunAsync(ask, token).ConfigureAwait(false);
                stop.Cancel();
                await other.ConfigureAwait(false);
                return ret;
            }
        }

        private static async Task HeldBackAsync(CancellationToken token)
        {
            PerformanceResult r = await BesideAsync(1, true, LimiterScopeEnum.Request, token).ConfigureAwait(false);
            PerformanceWorkload w = r.Workloads[0];
            CoreAssert.True(r.Complete && w.RequestsPerSecond == null && w.TotalOutputTokensPerSecond == null, "a rate that counts the waits");
            CoreAssert.Equal("requests waited for other work on the host", w.Missing["requestsPerSecond"], "reason");
            // The subject tells its own times, and nothing may be added to them.
            CoreAssert.Equal(1110.0, w.Total.Median, "the waits are part of the latency");
            ReportMessage warning = r.Messages!.Single(m => m.Code == ReportMessageCodes.MeasurementShared);
            CoreAssert.True(r.Warnings.Contains(warning.Text) && warning.Parameters["workloads"] == "1" && Int32.Parse(warning.Parameters["waitMs"], CultureInfo.InvariantCulture) >= 60, "warning: " + warning.Text + " " + warning.Parameters["waitMs"]);

            // Simultaneous clients wait once, before the first of them, so their rate holds.
            r = await BesideAsync(3, true, LimiterScopeEnum.Request, token).ConfigureAwait(false);
            CoreAssert.True(r.Workloads[0].RequestsPerSecond > 0, "a rate after the wait");
            CoreAssert.Equal("0", r.Messages!.Single(m => m.Code == ReportMessageCodes.MeasurementShared).Parameters["workloads"], "the wait is told all the same");
            r = await BesideAsync(1, true, LimiterScopeEnum.Run, token).ConfigureAwait(false);
            CoreAssert.True(r.Workloads[0].RequestsPerSecond > 0 && r.Messages!.Any(m => m.Code == ReportMessageCodes.MeasurementShared), "one place for the whole measurement");

            // A run is only named to one of the same group. All others get the same words, so that they learn nothing.
            foreach (LimiterScopeEnum scope in new LimiterScopeEnum[] { LimiterScopeEnum.Request, LimiterScopeEnum.Run })
            {
                foreach (string?[] groups in new string?[][] { new string?[] { "t1", "t1" }, new string?[] { "t1", "t2" }, new string?[] { "t1", null }, new string?[] { null, "t1" }, new string?[] { null, null } })
                {
                    r = await BesideAsync(1, true, scope, token, groups[0], groups[1]).ConfigureAwait(false);
                    warning = r.Messages!.Single(m => m.Code == ReportMessageCodes.MeasurementShared);
                    bool same = groups[0] != null && groups[0] == groups[1];
                    string what = scope + " " + groups[0] + " beside " + groups[1];
                    CoreAssert.Equal(same ? "run_other" : null, warning.Parameters.GetValueOrDefault("runs"), what);
                    CoreAssert.Equal(same ? "runs,waitMs,workloads" : "waitMs,workloads", String.Join(",", warning.Parameters.Keys.Order(StringComparer.Ordinal)), "parameters, " + what);
                    CoreAssert.Equal(same, warning.Text.Contains("The other work included run_other.", StringComparison.Ordinal), "text, " + what);
                    CoreAssert.Equal(same, String.Join(" ", r.Warnings.Concat(r.IncompleteReasons).Concat(r.Messages!.SelectMany(m => m.Parameters.Values)).Concat(r.Workloads.SelectMany(w => w.Missing.Values))).Contains("run_other", StringComparison.Ordinal), "the whole result, " + what);
                }
            }

            foreach (int clients in new int[] { 1, 3 })
            {
                r = await BesideAsync(clients, false, LimiterScopeEnum.Request, token).ConfigureAwait(false);
                CoreAssert.True(r.Workloads[0].RequestsPerSecond > 0 && r.Warnings.Count == 0, "alone on the host, " + clients + " clients: " + String.Join(" ", r.Warnings));
            }
        }

        private static async Task RateLimitAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => new SubjectResponse { Content = "x" });
            PerformanceRequest ask = Ask(subject, 0, 5, PerformanceProbes.Concurrency);
            ask.Settings!.ConcurrencyLevels = new List<int> { 1 };
            ask.Settings.RequestsPerMinute = 600;
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            // 600 a minute is one each 100 ms: four waits.
            CoreAssert.True(r.DurationMs >= 385, "five requests took only " + r.DurationMs);
            CoreAssert.True(r.Samples.Sum(s => s.WaitMs) >= 300, "waits were not recorded: " + r.Samples.Sum(s => s.WaitMs));
            CoreAssert.True(r.Workloads[0].Total.Median < 80, "the wait is part of the latency: " + r.Workloads[0].Total.Median);
            CoreAssert.Equal("a rate limit or pause held requests back", r.Workloads[0].Missing["requestsPerSecond"], "a paced rate");

            ask = Ask(subject, 0, 4, PerformanceProbes.Latency);
            ask.Settings!.PauseBetweenTrialsMs = 60;
            r = await RunAsync(ask, token).ConfigureAwait(false);
            for (int i = 1; i < 4; i++) CoreAssert.True(r.Samples[i].StartOffsetMs - r.Samples[i - 1].EndOffsetMs >= 55, "no pause before sample " + i);
        }

        private static ContextWindowReport Reported(int tokens, ContextWindowKindEnum kind)
        {
            return new ContextWindowReport { Findings = new List<ContextWindowFinding> { new ContextWindowFinding { Source = "/test", Kind = kind, Tokens = tokens } } };
        }

        private static async Task ContextComparisonAsync(CancellationToken token)
        {
            foreach (int tokens in new int[] { 8191, 8192, 8193 })
            {
                MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)) { Context = n => Reported(tokens, ContextWindowKindEnum.Served) };
                PerformanceRequest ask = Ask(subject, 0, 1, PerformanceProbes.ContextWindow);
                ask.Settings!.MaxContextTokens = 8192;
                PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
                ContextWindowResult c = r.ContextWindow!;
                CoreAssert.Equal(tokens < 8192 ? ContextComparisonEnum.ReportedSmaller : tokens == 8192 ? ContextComparisonEnum.Equal : ContextComparisonEnum.ReportedLarger, c.Comparison, "comparison at " + tokens);
                CoreAssert.True(c.ConfiguredTokens == 8192 && c.ConfiguredOrigin == "request" && c.ReportedTokens == tokens && c.ReportedSource == "/test" && c.Reason == null, "details");
                CoreAssert.Equal(tokens < 8192, r.Warnings.Any(w => w.Contains("less than the configured", StringComparison.Ordinal)), "warning at " + tokens);
                CoreAssert.True(r.Complete && subject.Requests.Count == 0, "the probe alone sends no model request");
            }
            PerformanceResult none = await RunAsync(Ask(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), 0, 1, PerformanceProbes.ContextWindow), token).ConfigureAwait(false);
            CoreAssert.True(none.ContextWindow!.Comparison == ContextComparisonEnum.NotReported && none.ContextWindow.Reason == "nothing to report" && none.ContextWindow.ConfiguredOrigin == "default" && none.Complete, "nothing reported");
            none = await RunAsync(Ask(new ScriptedSubject(r => new SubjectResponse { Content = "x" }), 0, 1, PerformanceProbes.ContextWindow), token).ConfigureAwait(false);
            CoreAssert.True(none.ContextWindow!.Reason!.Contains("not supported", StringComparison.Ordinal), "a subject that cannot ask: " + none.ContextWindow.Reason);

            ContextWindowReport mixed = Reported(1000, ContextWindowKindEnum.ModelMaximum);
            mixed.Findings.AddRange(Reported(9000, ContextWindowKindEnum.Served).Findings);
            mixed.Findings.AddRange(Reported(8000, ContextWindowKindEnum.Served).Findings);
            mixed.Findings.AddRange(Reported(500, ContextWindowKindEnum.Setting).Findings);
            CoreAssert.Equal(8000, mixed.Effective()!.Tokens, "the smallest served limit is the one to rely on");
        }

        private static async Task ContextSkipsAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)) { Context = n => Reported(8192, ContextWindowKindEnum.Served) };
            PerformanceResult r = await RunAsync(Ask(subject, 0, 2, PerformanceProbes.ContextWindow, PerformanceProbes.InputScaling), token).ConfigureAwait(false);
            PerformanceWorkload skipped = r.Workloads.Single(w => w.TargetInputTokens == 32000);
            CoreAssert.True(subject.Requests.Count == 2 && r.Complete && !skipped.Complete && skipped.SkipReason!.Contains("8192", StringComparison.Ordinal), "skip reason: " + skipped.SkipReason);
            CoreAssert.True(skipped.Total.Missing["median"] == "the workload was skipped" && r.Warnings.Any(w => w.StartsWith("input-scaling/32000 was skipped", StringComparison.Ordinal)), "warning");
            subject.Context = n => Reported(100, ContextWindowKindEnum.ModelMaximum);
            r = await RunAsync(Ask(subject, 0, 2, PerformanceProbes.ContextWindow, PerformanceProbes.InputScaling), token).ConfigureAwait(false);
            CoreAssert.True(!r.Complete && r.IncompleteReasons.Single() == "every workload was skipped", "a result without any measurement must not look complete");
        }

        private static async Task ContextAgainAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(100, 1100)) { Context = n => Reported(n == 0 ? 131072 : 4999, n == 0 ? ContextWindowKindEnum.ModelMaximum : ContextWindowKindEnum.Served) };
            PerformanceResult r = await RunAsync(Ask(subject, 0, 1, PerformanceProbes.ContextWindow, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.True(subject.Discoveries == 2 && r.ContextWindow!.ReportedTokens == 4999 && r.ContextWindow.ReportedKind == ContextWindowKindEnum.Served, "the served limit was not read after loading");
            subject.Context = n => Reported(8000, ContextWindowKindEnum.Served);
            await RunAsync(Ask(subject, 0, 1, PerformanceProbes.ContextWindow, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.Equal(3, subject.Discoveries, "a served limit needs no second question");
        }

        private static async Task TimeoutSuggestionAsync(CancellationToken token)
        {
            // Slowest first output 20 s; lowest rate 100 tokens over 2.5 s = 40/s. The vector 20000 and 40 gives 190/40/120.
            MeasuredSubject subject = new MeasuredSubject(n => n == 0 ? MeasuredSubject.Reply(90000, 190000) : n == 1 ? MeasuredSubject.Reply(20000, 21000) : MeasuredSubject.Reply(100, 2600));
            PerformanceResult r = await RunAsync(Ask(subject, 1, 3, PerformanceProbes.Latency), token).ConfigureAwait(false);
            CoreAssert.Equal("190 40 120 3 False False", r.Timeouts.RequestSeconds + " " + r.Timeouts.InactivitySeconds + " " + r.Timeouts.StallSeconds + " " + r.Timeouts.Samples + " " + r.Timeouts.FirstOutputFromTotal + " " + r.Timeouts.RateEstimated, "suggestion");
            CoreAssert.True(r.Timeouts.SlowestFirstOutputMs == 20000 && r.Timeouts.LowestOutputTokensPerSecond == 40, "inputs");

            // Without a stream: total time 4 s and 100 tokens over it.
            subject = new MeasuredSubject(n => new SubjectResponse { Content = "x", Usage = new TokenUsage { InputTokens = 1, OutputTokens = 100 }, Exchange = new SubjectExchange { TotalMs = 4000 } });
            PerformanceRequest ask = Ask(subject, 0, 1, PerformanceProbes.Latency);
            ask.TimeoutSuggestions.AnswerTokens = 1000;
            r = await RunAsync(ask, token).ConfigureAwait(false);
            CoreAssert.True(r.Timeouts.FirstOutputFromTotal && r.Timeouts.SlowestFirstOutputMs == 4000 && r.Timeouts.LowestOutputTokensPerSecond == 25 && r.Timeouts.RequestSeconds == 68, "without a stream: " + r.Timeouts.RequestSeconds);
        }

        private static async Task UsageAndProgressAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => n == 2 ? throw Failure(true, SubjectFailureEnum.Connection) : MeasuredSubject.Reply(100, 1100));
            PerformanceRequest ask = Ask(subject, 1, 3, PerformanceProbes.Latency, PerformanceProbes.Throughput);
            ask.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 10 };
            List<PerformanceProgress> seen = new List<PerformanceProgress>();
            PerformanceResult r = await new PerformanceEvaluator().RunAsync(ask, new SyncPerformanceProgress(p => seen.Add(p)), token).ConfigureAwait(false);
            CoreAssert.True(r.Usage.Requests == 9 && r.Usage.InputTokens == 32000 && r.Usage.OutputTokens == 808 && r.Usage.CostUsd == 0.04008m, "usage " + r.Usage.Requests + " " + r.Usage.InputTokens + " " + r.Usage.OutputTokens + " " + r.Usage.CostUsd);
            CoreAssert.Equal("0 1 2 2 3 4 4 5 6 7 8", String.Join(" ", seen.Select(p => p.Completed)), "completed");
            CoreAssert.True(seen.All(p => p.Planned == 8) && seen.Count(p => p.Sample == null) == 2 && seen[0].Sample == null && seen[0].Workload.StartsWith("latency", StringComparison.Ordinal) && seen[6].Sample == null && seen.Any(p => p.Sample != null && p.Sample.Retried), "progress details");
            CoreAssert.True(r.ServedModel == "measured-1" && r.Model == "measured" && r.StartedUtc.Kind == DateTimeKind.Utc && r.DurationMs > 0, "identity");
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => n == 3 ? throw Failure(false, SubjectFailureEnum.HttpStatus) : MeasuredSubject.Reply(100, 1100)) { Context = n => Reported(8192, ContextWindowKindEnum.Served) };
            PerformanceRequest ask = Ask(subject, 1, 3, PerformanceProbes.All.ToArray());
            ask.Pricing = new PricingSettings { InputPerMillionTokens = 1 };
            PerformanceResult r = await RunAsync(ask, token).ConfigureAwait(false);
            string json = PerformanceJson.Serialize(r);
            PerformanceResult back = PerformanceJson.Deserialize(json);
            CoreAssert.Equal(json, PerformanceJson.Serialize(back), "round trip");
            CoreAssert.True(back.Samples.Count == r.Samples.Count && back.Workloads[0].FirstOutput.Median == 100 && back.ContextWindow!.Comparison == ContextComparisonEnum.ReportedSmaller, "values");
            foreach (string text in new string[] { "\"schemaVersion\": \"1.0\"", "\"probe\": \"input-scaling\"", "\"failure\": \"HttpStatus\"", "\"outputTokensSource\": \"Reported\"", "\"p95\": \"needs 20 samples, has 3\"", "\"warmup\": true" })
                CoreAssert.True(json.Contains(text, StringComparison.Ordinal), "missing in JSON: " + text);
            foreach (string bad in new string[] { "", "[]", "{", "null", "{\"schemaVersion\":\"1.0\"}", "{\"schemaVersion\":\"2.0\",\"workloads\":[]}", "{\"schemaVersion\":1,\"workloads\":[]}", "{\"schemaVersion\":\"1.0\",\"workloads\":null}", "{\"schemaVersion\":\"1.0\",\"workloads\":[{\"probe\":\"speed\"}]}" })
                CoreAssert.Throws<ReportFormatException>(() => PerformanceJson.Deserialize(bad), "accepted " + bad);
            CoreAssert.Throws<ArgumentNullException>(() => PerformanceJson.Deserialize(null!), "null");
            CoreAssert.Equal(0, PerformanceJson.Deserialize("{\"schemaVersion\":\"1.0\",\"workloads\":[],\"seed\":-5}").Seed, "a negative number is clamped");
        }

        private static async Task RedactionAsync(CancellationToken token)
        {
            foreach (bool redact in new bool[] { false, true })
            {
                MeasuredSubject subject = new MeasuredSubject(n =>
                {
                    if (n == 1) throw new SubjectException("refused by models.internal with canary-token", 401, false);
                    SubjectResponse s = MeasuredSubject.Reply(100, 1100);
                    s.Exchange!.Host = "models.internal:8443";
                    return s;
                });
                subject.Info.Endpoint = "https://user:hunter22@models.internal:8443/v1?key=hunter22";
                PerformanceRequest ask = Ask(subject, 0, 3, PerformanceProbes.Latency);
                ask.SecretValues = new List<string> { "canary-token" };
                ask.RedactEndpoint = redact;
                string json = PerformanceJson.Serialize(await RunAsync(ask, token).ConfigureAwait(false));
                CoreAssert.True(!json.Contains("canary-token", StringComparison.Ordinal) && json.Contains("refused by", StringComparison.Ordinal), "secret in the result");
                CoreAssert.True(!json.Contains("hunter22", StringComparison.Ordinal), "credentials of the URL in the result, redact " + redact);
                CoreAssert.Equal(!redact, json.Contains("models.internal", StringComparison.Ordinal), "host in the result, redact " + redact);
            }
        }

        private static async Task GuardsAsync(CancellationToken token)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            PerformanceRequest r = new PerformanceRequest();
            foreach (Action bad in new Action[]
            {
                () => r.Pricing = null!, () => r.Labels = null!, () => r.SecretValues = null!, () => r.TimeoutSuggestions = null!, () => r.TimeProvider = null!,
                () => new PerformanceResult().Workloads = null!, () => new PerformanceResult().Timeouts = null!, () => new PerformanceResult().Usage = null!, () => new PerformanceResult().Samples = null!,
                () => new PerformanceWorkload().FirstOutput = null!, () => new PerformanceWorkload().Name = null!, () => new PerformanceSample().Missing = null!, () => new PerformanceSample().Probe = null!,
                () => new PlannedWorkload().Settings = null!, () => new PerformancePlan().Workloads = null!, () => new MetricStatistics().Unit = null!, () => new ContextWindowReport().Findings = null!,
                () => new ContextWindowFinding().Source = null!, () => new TimeoutSuggestion().Settings = null!, () => new CacheBenefit().Basis = null!, () => new PerformanceSettingValue().Name = null!
            }) CoreAssert.Throws<ArgumentNullException>(bad, "null");
            foreach (Action bad in new Action[]
            {
                () => r.Probes = new List<string>(), () => r.Probes = new List<string> { "speed" }, () => r.Probes = new List<string> { " " }, () => r.SecretValues = new List<string> { null! },
                () => new PerformanceSample().Probe = "speed", () => new PlannedWorkload().Name = " ", () => new PerformanceResult().SchemaVersion = "", () => new PerformanceResult().Workloads = new List<PerformanceWorkload> { null! }
            }) CoreAssert.Throws<ArgumentException>(bad, "invalid text or list");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Seed = -1, "seed");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new ContextWindowFinding().Kind = (ContextWindowKindEnum)9, "kind");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PerformanceSample().Failure = (SubjectFailureEnum)99, "failure");
            foreach (Action bad in new Action[]
            {
                () => r.StopAfterFailures = -1, () => r.StopAfterFailures = 10001, () => r.MinimumRateWindowMs = -0.1, () => r.MinimumRateWindowMs = Double.NaN, () => r.MinimumRateWindowMs = 60001,
                () => new PlannedWorkload().Concurrency = 0, () => new PlannedWorkload().Concurrency = 1025, () => new PlannedWorkload().Repetitions = 0, () => new PlannedWorkload().WarmupIterations = 101, () => new PlannedWorkload().InputTokens = 0,
                () => new TimeoutSuggestionSettings().AnswerTokens = 0, () => new TimeoutSuggestionSettings().StallMultiplier = -1, () => new TimeoutSuggestionSettings().GenerationMultiplier = Double.NaN, () => new TimeoutSuggestionSettings().RequestMaximumSeconds = 604801
            }) CoreAssert.Throws<WaffleConfigurationException>(bad, "out of range");

            PerformanceSample s = new PerformanceSample { TotalMs = -1, FirstOutputMs = Double.NaN, InputTokens = -5, Attempt = 0, WaitMs = Double.PositiveInfinity };
            CoreAssert.True(s.TotalMs == 0 && s.FirstOutputMs == null && s.InputTokens == 0 && s.Attempt == 1 && s.WaitMs == 0, "sample clamps");
            CoreAssert.True(new PerformanceWorkload { FailureRate = 7 }.FailureRate == 1 && new PerformanceWorkload { Failed = -1 }.Failed == 0 && new ContextWindowFinding { Tokens = -4 }.Tokens == 1, "result clamps");
            CoreAssert.True(new CacheBenefit { SavedMs = Double.NaN }.SavedMs == null && new CacheBenefit { SavedMs = -3 }.SavedMs == -3, "saved time may be negative but not NaN");
            List<string> probes = new List<string> { PerformanceProbes.Latency };
            r.Probes = probes;
            probes.Add("speed");
            CoreAssert.Equal(1, r.Probes!.Count, "the list was not copied");
        }
    }
}
