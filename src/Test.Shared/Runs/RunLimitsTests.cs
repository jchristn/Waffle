namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Concurrency, rate limits, the shared limiter, pauses, time limits, usage limits and the measurements of each attempt.
    /// </summary>
    public static class RunLimitsTests
    {
        private const string _Suite = "RunLimits";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Limits, time and measurements of a run", new List<TestCaseDescriptor>
            {
                Case("ConcurrencyPerScope", "Each scope keeps to its own places and the run to its own", ConcurrencyPerScopeAsync),
                Case("NarrowDoesNotBlock", "A full narrow scope leaves the run's places to others", NarrowDoesNotBlockAsync),
                Case("NoDeadlock", "Many scopes with one place each finish", NoDeadlockAsync),
                Case("RatePerScope", "A request rate slows its own scope", RatePerScopeAsync),
                Case("SharedRate", "A rate for the whole run covers the subject and the judge", SharedRateAsync),
                Case("LimiterPlaces", "Subject and judge share the host's limiter, one place per attempt", LimiterPlacesAsync),
                Case("LimiterReleasedForRetry", "The place is free during a retry delay", LimiterReleasedForRetryAsync),
                Case("LimiterReleasedOnFailure", "No place stays taken after errors, cancellation or a time limit", LimiterReleasedOnFailureAsync),
                Case("Pause", "A pause holds the place between trials and is skipped after the last", PauseAsync),
                Case("AttemptTimeout", "An attempt that takes too long is a transient error and is retried", AttemptTimeoutAsync),
                Case("TrialTimeoutError", "A trial that takes too long is an error by default", TrialTimeoutErrorAsync),
                Case("TrialTimeoutFail", "With onTrialTimeout fail its checks fail and the run stays complete", TrialTimeoutFailAsync),
                Case("TrialTimeoutWaiting", "Waiting for a place does not use up the trial's time", TrialTimeoutWaitingAsync),
                Case("StepTimeout", "A step that reaches its limit stops the run, which is incomplete with the reason", StepTimeoutAsync),
                Case("RunTimeout", "A run that reaches its limit is incomplete with the reason", RunTimeoutAsync),
                Case("TimeoutUnused", "A finished run is complete even with short limits", TimeoutUnusedAsync),
                Case("RequestLimit", "Exactly the allowed number of requests is sent, retries included", RequestLimitAsync),
                Case("TokenLimits", "Run and step limits both apply, and a request limit replaces both", TokenLimitsAsync),
                Case("CostLimit", "A cost limit in a profile stops the run", CostLimitAsync),
                Case("Measurements", "Each trial is measured once, with every attempt, wait and retry", MeasurementsAsync),
                Case("MeasurementHandlerFailure", "An exception from the measurement handler does not disturb the run", MeasurementHandlerFailureAsync),
                Case("BudgetDirect", "RunBudget counts, refuses and restores", BudgetDirectAsync),
                Case("PolicyGuards", "Policies, measurements and pacers reject or clamp bad values", PolicyGuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static RecordingSubject Slow(int ms)
        {
            return new RecordingSubject(async (q, t) =>
            {
                await Task.Delay(ms, t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
        }

        private static async Task ConcurrencyPerScopeAsync(CancellationToken token)
        {
            RecordingSubject s = Slow(15);
            await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"variants\":8,\"concurrency\":5,\"dimensions\":{\"code\":{\"concurrency\":2}},\"templates\":{\"writing.a\":{\"concurrency\":1}}}"), token).ConfigureAwait(false);
            CoreAssert.Equal(1, s.Peak("writing.a"), "writing.a");
            CoreAssert.Equal(2, s.Peak("code.a"), "code.a");
            CoreAssert.True(s.Peak("all") <= 5 && s.Peak("all") >= 4, "all: " + s.Peak("all"));
            CoreAssert.Equal(24, s.Received.Count, "every trial ran");
            s = Slow(10);
            await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"variants\":8,\"concurrency\":2,\"dimensions\":{\"code\":{\"concurrency\":9}}}"), token).ConfigureAwait(false);
            CoreAssert.Equal(2, s.Peak("all"), "a narrower scope cannot exceed the run");
        }

        private static async Task NarrowDoesNotBlockAsync(CancellationToken token)
        {
            TaskCompletionSource others = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int done = 0;
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                // Dimensions run in catalog order, writing first. Its one trial waits until all code trials are done.
                if (RecordingSubject.TemplateOf(q) == "writing.a") await others.Task.WaitAsync(TimeSpan.FromSeconds(20), t).ConfigureAwait(false);
                else if (Interlocked.Increment(ref done) == 6) others.TrySetResult();
                return RecordingSubject.Red();
            });
            EvaluationReport r = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"variants\":6,\"concurrency\":2,\"templates\":{\"writing.a\":{\"concurrency\":1},\"writing.b\":{\"enabled\":false}}}"), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && RunFixture.Trials(r, "writing.a").All(t => t.Status == TrialStatusEnum.Graded), "all trials graded: " + r.IncompleteReason);

            // The same between a template and its dimension: queued writing.a trials must not hold the places of writing.
            TaskCompletionSource second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int b = 0;
            s = new RecordingSubject(async (q, t) =>
            {
                if (RecordingSubject.TemplateOf(q) == "writing.a") await second.Task.WaitAsync(TimeSpan.FromSeconds(20), t).ConfigureAwait(false);
                else if (RecordingSubject.TemplateOf(q) == "writing.b" && Interlocked.Increment(ref b) == 6) second.TrySetResult();
                return RecordingSubject.Red();
            });
            r = await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"variants\":6,\"concurrency\":20,\"dimensions\":{\"writing\":{\"concurrency\":2}},\"templates\":{\"writing.a\":{\"concurrency\":1}}}"), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && RunFixture.Trials(r, "writing.a").All(t => t.Status == TrialStatusEnum.Graded), "the template does not hold its dimension's places: " + r.IncompleteReason);
        }

        private static async Task NoDeadlockAsync(CancellationToken token)
        {
            RecordingSubject s = Slow(1);
            EvaluationRequest r = RunFixture.Request(s, "\"behavior\":{\"variants\":20,\"trials\":3,\"concurrency\":3,\"dimensions\":{\"writing\":{\"concurrency\":1},\"code\":{\"concurrency\":1}},\"subDimensions\":{\"writing.one\":{\"concurrency\":1},\"writing.two\":{\"concurrency\":1}},\"templates\":{\"writing.a\":{\"concurrency\":1},\"writing.b\":{\"concurrency\":1},\"code.a\":{\"concurrency\":1}}}");
            using (RecordingLimiter limiter = new RecordingLimiter(1))
            {
                r.Limiter = limiter;
                await RunFixture.RunAsync(r, token).WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                CoreAssert.True(s.Received.Count == 180 && s.Peak("all") == 1 && limiter.Held == 0, s.Received.Count + " requests, peak " + s.Peak("all"));
            }
        }

        private static async Task RatePerScopeAsync(CancellationToken token)
        {
            // 1200 per minute is one each 50 ms: six requests of code.a need at least 250 ms, the others none.
            RecordingSubject s = new RecordingSubject();
            List<TrialMeasurement> seen = new List<TrialMeasurement>();
            Stopwatch sw = Stopwatch.StartNew();
            await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"variants\":6,\"concurrency\":20,\"templates\":{\"code.a\":{\"requestsPerMinute\":1200}}}"), token, Collect(seen)).ConfigureAwait(false);
            CoreAssert.True(sw.ElapsedMilliseconds >= 240, "took " + sw.ElapsedMilliseconds + " ms");
            CoreAssert.True(seen.Where(m => m.Template == "code.a").Max(m => m.Attempts[0].RateLimitWaitMs) >= 200, "the last request of code.a waited");
            CoreAssert.True(seen.Where(m => m.Template != "code.a").All(m => m.Attempts[0].RateLimitWaitMs < 50), "the other templates did not");
        }

        private static async Task SharedRateAsync(CancellationToken token)
        {
            // Eight requests at one each 40 ms: 280 ms together, 120 ms if the judge had its own rate.
            RecordingSubject s = new RecordingSubject();
            EvaluationRequest r = RunFixture.Request(s);
            r.Profile = RunFixture.Profile("\"behavior\":{\"dimensions\":{\"code\":{\"enabled\":false}},\"templates\":{\"writing.a\":{\"enabled\":false},\"writing.b\":{\"enabled\":false}}}", "\"requestsPerMinute\":1500,");
            r.Variants = 4;
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red" }));
            r.Judge = new SubjectJudge(judge, new JudgeOptions());
            Stopwatch sw = Stopwatch.StartNew();
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(s.Received.Count == 4 && judge.Received.Count == 4 && report.Overall.Score == 1, "requests " + s.Received.Count + " and " + judge.Received.Count);
            CoreAssert.True(sw.ElapsedMilliseconds >= 265, "took " + sw.ElapsedMilliseconds + " ms");
        }

        private static async Task LimiterPlacesAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red" }));
            judge.Info.Endpoint = "http://judge.example/v1";
            EvaluationRequest r = RunFixture.Request(s);
            r.Judge = new SubjectJudge(judge, new JudgeOptions());
            r.RunId = "run-9";
            r.Labels["team"] = "a";
            using (RecordingLimiter limiter = new RecordingLimiter(2))
            {
                r.Limiter = limiter;
                await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.Equal(s.Received.Count, limiter.Asked.Count(a => a.Purpose == RequestPurposeEnum.Subject && a.Host == "model.example:8443"), "places for the subject");
                CoreAssert.Equal(judge.Received.Count, limiter.Asked.Count(a => a.Purpose == RequestPurposeEnum.Judge && a.Host == "judge.example:80"), "places for the judge");
                CoreAssert.True(judge.Received.Count == 2 && limiter.Asked.All(a => a.RunId == "run-9" && a.Labels["team"] == "a") && limiter.Held == 0, "run id and labels");
            }
        }

        private static async Task LimiterReleasedForRetryAsync(CancellationToken token)
        {
            using (RecordingLimiter limiter = new RecordingLimiter(1))
            {
                int heldWhileWaiting = -1;
                int n = 0;
                RecordingSubject s = new RecordingSubject((q, t) =>
                {
                    CoreAssert.Equal(1, limiter.Held, "places taken while sending");
                    if (Interlocked.Increment(ref n) == 1) throw new SubjectException("busy", 503, true);
                    return Task.FromResult(RecordingSubject.Red());
                });
                EvaluationRequest r = RunFixture.Request(s);
                r.Dimensions = new List<string> { "code" };
                r.Variants = 1;
                r.RetryBaseDelayMs = 200;
                r.Limiter = limiter;
                Task<EvaluationReport> run = RunFixture.RunAsync(r, token);
                while (Volatile.Read(ref n) < 1 && !run.IsCompleted) await Task.Delay(2, token).ConfigureAwait(false);
                await Task.Delay(40, token).ConfigureAwait(false);
                heldWhileWaiting = limiter.Held;
                EvaluationReport report = await run.ConfigureAwait(false);
                CoreAssert.True(report.Complete && heldWhileWaiting == 0 && limiter.Asked.Count == 2, "held " + heldWhileWaiting + ", asked " + limiter.Asked.Count);
            }
        }

        private static async Task LimiterReleasedOnFailureAsync(CancellationToken token)
        {
            using (RecordingLimiter limiter = new RecordingLimiter(3))
            {
                EvaluationRequest r = RunFixture.Request(new RecordingSubject((q, t) => throw new SubjectException("no", 400, false)));
                r.Limiter = limiter;
                await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.Equal(0, limiter.Held, "after errors");
                using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    r = RunFixture.Request(Slow(5000));
                    r.Limiter = limiter;
                    cts.CancelAfter(50);
                    EvaluationReport report = await RunFixture.RunAsync(r, cts.Token).ConfigureAwait(false);
                    CoreAssert.True(limiter.Held == 0 && !report.Complete && report.IncompleteReason!.StartsWith("canceled", StringComparison.Ordinal), "after cancellation");
                }
                r = RunFixture.Request(Slow(5000));
                r.Limiter = limiter;
                r.TrialTimeoutSeconds = 1;
                r.Concurrency = 6;
                await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.Equal(0, limiter.Held, "after a time limit");
            }
        }

        private static async Task PauseAsync(CancellationToken token)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject());
            r.Concurrency = 1;
            r.PauseBetweenTrialsMs = 60;
            Stopwatch sw = Stopwatch.StartNew();
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            long six = sw.ElapsedMilliseconds;
            CoreAssert.True(six >= 290 && six < 2000, "six trials with five pauses took " + six + " ms");
            r.Dimensions = new List<string> { "code" };
            r.Variants = 1;
            r.PauseBetweenTrialsMs = 5000;
            sw.Restart();
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(sw.ElapsedMilliseconds < 4000, "no pause after the only trial");
        }

        private static async Task AttemptTimeoutAsync(CancellationToken token)
        {
            int n = 0;
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                if (Interlocked.Increment(ref n) == 1) await Task.Delay(20000, t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
            EvaluationRequest r = RunFixture.Request(s);
            r.Dimensions = new List<string> { "code" };
            r.Variants = 1;
            r.AttemptTimeoutSeconds = 1;
            List<TrialMeasurement> seen = new List<TrialMeasurement>();
            EvaluationReport report = await RunFixture.RunAsync(r, token, Collect(seen)).ConfigureAwait(false);
            CoreAssert.True(report.Complete && report.Overall.Score == 1 && seen.Single().Attempts.Count == 2, "retried");
            AttemptMeasurement first = seen[0].Attempts[0];
            CoreAssert.True(first.Failure == SubjectFailureEnum.Timeout && first.Error!.Contains("1 seconds", StringComparison.Ordinal) && first.DurationMs >= 900, first.Error ?? "no error");
        }

        private static async Task<EvaluationReport> TimedOutAsync(string onTimeout, CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                if (RecordingSubject.TemplateOf(q) == "code.a") await Task.Delay(20000, t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
            return await RunFixture.RunAsync(RunFixture.Request(s, "\"behavior\":{\"dimensions\":{\"code\":{\"trialTimeoutSeconds\":1" + onTimeout + "}}}"), token).ConfigureAwait(false);
        }

        private static async Task TrialTimeoutErrorAsync(CancellationToken token)
        {
            EvaluationReport r = await TimedOutAsync("", token).ConfigureAwait(false);
            CoreAssert.True(RunFixture.Trials(r, "code.a").All(t => t.Status == TrialStatusEnum.Error && t.TimedOut && t.Error!.Contains("time limit of 1 seconds", StringComparison.Ordinal) && t.Requests == 1), "errors");
            CoreAssert.True(RunFixture.Trials(r, "writing.a").All(t => t.Status == TrialStatusEnum.Graded && !t.TimedOut), "the other trials");
            CoreAssert.True(!r.Complete && r.IncompleteReason!.Contains("2 of 6", StringComparison.Ordinal), r.IncompleteReason ?? "complete");
        }

        private static async Task TrialTimeoutFailAsync(CancellationToken token)
        {
            EvaluationReport r = await TimedOutAsync(",\"onTrialTimeout\":\"fail\"", token).ConfigureAwait(false);
            CoreAssert.True(RunFixture.Trials(r, "code.a").All(t => t.Status == TrialStatusEnum.Graded && t.TimedOut && t.Score == 0 && t.Error == null && t.Checks.Count == 1 && t.Checks[0].Status == CheckStatusEnum.Failed && t.Checks[0].Evidence!.Contains("time limit", StringComparison.Ordinal)), "failed");
            CoreAssert.True(r.Complete && r.Dimensions.Single(d => d.Id == "code").Score == 0 && r.Dimensions.Single(d => d.Id == "writing").Score == 1, "complete, and the failure counts");
        }

        private static async Task TrialTimeoutWaitingAsync(CancellationToken token)
        {
            using (RecordingLimiter limiter = new RecordingLimiter(1))
            {
                EvaluationRequest r = RunFixture.Request(Slow(400));
                r.Limiter = limiter;
                r.Concurrency = 6;
                r.TrialTimeoutSeconds = 1;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && report.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.Graded) == 6, "six trials of 400 ms, one at a time, all within one second each: " + report.IncompleteReason);
            }
        }

        private static async Task StepTimeoutAsync(CancellationToken token)
        {
            EvaluationReport r = await RunFixture.RunAsync(RunFixture.Request(Slow(450), "\"behavior\":{\"concurrency\":1,\"stepTimeoutSeconds\":1}"), token).ConfigureAwait(false);
            int left = r.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.NotRun);
            CoreAssert.True(!r.Complete && r.IncompleteReason == "the behavior step reached its time limit of 1 seconds with " + left + " trials left" && left >= 3 && left < 6, r.IncompleteReason + ", left " + left);
            CoreAssert.True(r.Cases.Any(c => c.Score == 1), "finished trials are scored");
        }

        private static async Task RunTimeoutAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(Slow(450));
            q.Concurrency = 1;
            q.RunTimeoutSeconds = 1;
            q.StepTimeoutSeconds = 500;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(!r.Complete && r.IncompleteReason!.StartsWith("the run reached its time limit of 1 seconds", StringComparison.Ordinal), r.IncompleteReason ?? "complete");
        }

        private static async Task TimeoutUnusedAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(new RecordingSubject());
            q.RunTimeoutSeconds = 30;
            q.StepTimeoutSeconds = 30;
            q.TrialTimeoutSeconds = 30;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && r.IncompleteReason == null, r.IncompleteReason ?? "");
        }

        private static async Task RequestLimitAsync(CancellationToken token)
        {
            foreach (int limit in new[] { 1, 3, 5 })
            {
                RecordingSubject s = new RecordingSubject();
                EvaluationRequest q = RunFixture.Request(s);
                q.MaxRequests = limit;
                EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                CoreAssert.Equal(limit, s.Received.Count, "requests sent");
                CoreAssert.True(!r.Complete && r.IncompleteReason == "budget cap reached (" + limit + " of " + limit + " requests)", r.IncompleteReason ?? "complete");
            }
            RecordingSubject exact = new RecordingSubject();
            EvaluationRequest enough = RunFixture.Request(exact);
            enough.MaxRequests = 6;
            CoreAssert.True((await RunFixture.RunAsync(enough, token).ConfigureAwait(false)).Complete, "six requests are enough for six trials");
            RecordingSubject busy = new RecordingSubject((q, t) => throw new SubjectException("busy", 503, true));
            enough = RunFixture.Request(busy);
            enough.MaxRequests = 4;
            await RunFixture.RunAsync(enough, token).ConfigureAwait(false);
            CoreAssert.Equal(4, busy.Received.Count, "retries count");
        }

        private static async Task TokenLimitsAsync(CancellationToken token)
        {
            // Every request uses 12 tokens.
            foreach (KeyValuePair<string, string> c in new Dictionary<string, string>
            {
                { "\"limits\":{\"maxTokens\":30},|", "36 of 30 tokens, run limit of the profile" },
                { "|\"limits\":{\"maxTokens\":20}", "24 of 20 tokens, behavior limit of the profile" },
                { "\"limits\":{\"maxTokens\":20},|\"limits\":{\"maxTokens\":50}", "24 of 20 tokens, run limit of the profile" }
            })
            {
                string[] parts = c.Key.Split('|');
                EvaluationRequest q = RunFixture.Request(new RecordingSubject());
                q.Profile = RunFixture.Profile("\"behavior\":{" + parts[1] + "}", parts[0]);
                q.Concurrency = 1;
                EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                CoreAssert.Equal("budget cap reached (" + c.Value + ")", r.IncompleteReason ?? "complete", c.Key);
            }
            EvaluationRequest own = RunFixture.Request(new RecordingSubject());
            own.Profile = RunFixture.Profile("\"behavior\":{\"limits\":{\"maxTokens\":13}}", "\"limits\":{\"maxTokens\":13},");
            own.MaxTokensTotal = 1000;
            CoreAssert.True((await RunFixture.RunAsync(own, token).ConfigureAwait(false)).Complete, "the request's limit replaces both");
        }

        private static async Task CostLimitAsync(CancellationToken token)
        {
            EvaluationRequest q = RunFixture.Request(new RecordingSubject());
            q.Profile = RunFixture.Profile("\"behavior\":{\"limits\":{\"maxCostUsd\":0.00002}}");
            q.Pricing.InputPerMillionTokens = 1;
            q.Concurrency = 1;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(!r.Complete && r.Usage.Requests == 2 && r.IncompleteReason!.Contains("behavior limit of the profile", StringComparison.Ordinal), r.Usage.Requests + " requests: " + r.IncompleteReason);
        }

        private static EvaluationEvents Collect(List<TrialMeasurement> into)
        {
            return new EvaluationEvents { TrialMeasured = m => { lock (into) into.Add(m); } };
        }

        private static async Task MeasurementsAsync(CancellationToken token)
        {
            int n = 0;
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                await Task.Delay(20, t).ConfigureAwait(false);
                if (Interlocked.Increment(ref n) == 1) throw new SubjectException("busy", 503, true) { Failure = SubjectFailureEnum.HttpStatus };
                SubjectResponse r = RecordingSubject.Red();
                r.FinishReason = "stop";
                r.ServedModel = "served";
                r.Exchange = new SubjectExchange();
                return r;
            });
            RecordingSubject judge = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red", Usage = new TokenUsage { InputTokens = 3, OutputTokens = 1 } }));
            EvaluationRequest q2 = RunFixture.Request(s, "\"judging\":{\"votes\":3}");
            q2.Dimensions = new List<string> { "writing.j", "code.a" };
            q2.Judge = new SubjectJudge(judge, new JudgeOptions());
            q2.Concurrency = 1;
            q2.RetryBaseDelayMs = 10;
            q2.RunId = "m";
            List<TrialMeasurement> seen = new List<TrialMeasurement>();
            EvaluationReport report = await RunFixture.RunAsync(q2, token, Collect(seen)).ConfigureAwait(false);
            CoreAssert.Equal(4, seen.Count, "one per trial");
            CoreAssert.Equal(5, seen.SelectMany(m => m.Attempts).Count(a => a.Purpose == RequestPurposeEnum.Subject), "subject attempts, one of them failed");
            CoreAssert.Equal(6, seen.SelectMany(m => m.Attempts).Count(a => a.Purpose == RequestPurposeEnum.Judge), "judge attempts, three votes for two cases");
            TrialMeasurement retried = seen.Single(m => m.Attempts.Any(a => a.Error != null));
            AttemptMeasurement failed = retried.Attempts[0];
            CoreAssert.True(failed.Number == 1 && failed.Failure == SubjectFailureEnum.HttpStatus && failed.RetryDelayMs > 0 && failed.InputTokens == 0 && retried.Attempts[1].Number == 2 && retried.Attempts[1].RetryDelayMs == 0, "retry chain");
            AttemptMeasurement good = retried.Attempts[1];
            CoreAssert.True(good.InputTokens == 10 && good.OutputTokens == 2 && good.FinishReason == "stop" && good.ServedModel == "served" && good.Exchange != null && good.DurationMs >= 10 && good.Error == null, "successful attempt");
            CoreAssert.True(seen.All(m => m.RunId == "m" && m.SubjectMs >= 10 && m.Result.Status == TrialStatusEnum.Graded && m.Transcript.Sessions.Count == 1 && m.StartedUtc >= m.QueuedUtc.AddMilliseconds(-5)), "trial fields");
            CoreAssert.True(seen.Max(m => m.PlaceWaitMs) >= 30, "with one place the later trials waited");
            TrialMeasurement judged = seen.First(m => m.Template == "writing.j");
            CoreAssert.Equal("0,1,2", String.Join(",", judged.Attempts.Where(a => a.Purpose == RequestPurposeEnum.Judge).Select(a => a.Round)), "votes are numbered");
            CoreAssert.True(judged.GradingMs > 0 && judged.Dimension == "writing" && judged.SubDimension == "writing.two" && judged.Trial == 1, "grading time and place");
            CoreAssert.True(report.Complete, report.IncompleteReason ?? "");
        }

        private static async Task MeasurementHandlerFailureAsync(CancellationToken token)
        {
            EvaluationReport r = await RunFixture.RunAsync(RunFixture.Request(new RecordingSubject()), token, new EvaluationEvents { TrialMeasured = m => throw new InvalidOperationException("handler") }).ConfigureAwait(false);
            CoreAssert.True(r.Complete && r.Overall.Score == 1, r.IncompleteReason ?? "");
        }

        private static Task BudgetDirectAsync(CancellationToken token)
        {
            RunBudget b = new RunBudget(100, null, null);
            CoreAssert.True(!b.Add(50, 49) && !b.Exceeded && b.Describe() == "", "below");
            CoreAssert.True(b.Add(1, 0) && b.Exceeded && b.Describe() == "100 of 100 tokens", "at the limit: " + b.Describe());
            b = new RunBudget(100, null, null);
            CoreAssert.True(b.Restore(60, 50, 7) && b.Requests == 7 && b.InputTokens == 60, "restore trips the limit");
            b = new RunBudget(null, null, null);
            CoreAssert.True(!b.Restore(-5, -5, -5) && b.InputTokens == 0 && b.Requests == 0, "negative counts are clamped");
            CoreAssert.True(b.TryRequest() && b.Requests == 1, "no limit");
            Parallel.For(0, 1000, i => b.TryRequest());
            CoreAssert.Equal(1001L, b.Requests, "requests counted from many threads");
            return Task.CompletedTask;
        }

        private static async Task PolicyGuardsAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestPolicy { MaxRetries = 21 }, "retries");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestPolicy { RetryBaseDelayMs = -1 }, "delay");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestPolicy { AttemptTimeoutSeconds = 0 }, "timeout");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RequestPolicy { Streaming = (StreamingModeEnum)7 }, "streaming");
            CoreAssert.Throws<ArgumentNullException>(() => new RequestPolicy().Apply(null!), "apply");
            CoreAssert.Throws<ArgumentNullException>(() => new RequestPacer(null!, null, new ConcurrencyRequest()), "rates");
            CoreAssert.Throws<ArgumentNullException>(() => new RequestPacer(new List<RateLimiter>(), null, null!), "place");
            CoreAssert.Throws<ArgumentException>(() => new RequestPacer(new List<RateLimiter> { null! }, null, new ConcurrencyRequest()), "null rate");
            AttemptMeasurement a = new AttemptMeasurement { DurationMs = Double.NaN, InputTokens = -4, Number = 0, RateLimitWaitMs = -1, LimiterWaitMs = Double.NegativeInfinity, RetryDelayMs = -1, Round = -1, Session = -1, Turn = -1, OutputTokens = -1 };
            CoreAssert.True(a.DurationMs == 0 && a.InputTokens == 0 && a.Number == 1 && a.RateLimitWaitMs == 0 && a.LimiterWaitMs == 0 && a.RetryDelayMs == 0 && a.Round == 0 && a.Session == 0 && a.Turn == 0 && a.OutputTokens == 0, "clamped");
            TrialMeasurement t = new TrialMeasurement { Attempts = null!, CaseId = null!, Result = null!, Transcript = null!, Trial = 0, GradingMs = -1, PlaceWaitMs = -1, SubjectMs = Double.NaN };
            CoreAssert.True(t.Attempts.Count == 0 && t.CaseId == "" && t.Result != null && t.Transcript != null && t.Trial == 1 && t.GradingMs == 0 && t.PlaceWaitMs == 0 && t.SubjectMs == 0, "null replaced");
            using (RecordingLimiter limiter = new RecordingLimiter(1))
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                RequestPacer pacer = new RequestPacer(new List<RateLimiter>(), limiter, new ConcurrencyRequest());
                using (IDisposable? held = await pacer.AdmitAsync(a, token).ConfigureAwait(false))
                {
                    cts.CancelAfter(30);
                    AttemptMeasurement waiting = new AttemptMeasurement();
                    try
                    {
                        await pacer.AdmitAsync(waiting, cts.Token).ConfigureAwait(false);
                        throw new InvalidOperationException("A second place was given.");
                    }
                    catch (OperationCanceledException)
                    {
                        CoreAssert.True(waiting.LimiterWaitMs >= 15, "the wait is measured when it is canceled: " + waiting.LimiterWaitMs);
                    }
                }
                CoreAssert.Equal(0, limiter.Held, "held");
            }
        }
    }
}
