namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Performance;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Token and cost budgets that are checked before a request is sent, for one run and shared by several.
    /// </summary>
    public static class BudgetTests
    {
        private const string _Suite = "Budgets";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Budgets checked before sending", new List<TestCaseDescriptor>
            {
                Case("NeverPassed", "A run whose requests keep to their maximum never passes its limit", NeverPassedAsync),
                Case("InFlight", "Requests in flight count, and the next one waits until they give room back", InFlightAsync),
                Case("RequestsInFlight", "Reaching the request limit does not cancel requests in flight", RequestsInFlightAsync),
                Case("ExactFit", "A limit that fits every request exactly lets the run complete", ExactFitAsync),
                Case("Underestimated", "A request that uses more than reserved is counted in full and stops the run", UnderestimatedAsync),
                Case("NoMaximum", "Without a maximum output an estimate is reserved, then the largest output so far", NoMaximumAsync),
                Case("Episodes", "An episode reserves at least what the largest one before it used", EpisodesAsync),
                Case("Cost", "Cost is reserved at the prices given", CostAsync),
                Case("Direct", "RunBudget reserves, settles, releases and clamps", DirectAsync),
                Case("DirectParallel", "Reservations from many threads never pass the limit", DirectParallelAsync),
                Case("FailuresGiveBack", "Failed, retried and canceled requests give their reservation back", FailuresAsync),
                Case("Shared", "SharedTokenBudget reserves, settles and changes its limits", SharedAsync),
                Case("SharedGuards", "Shared budgets and their requests reject bad values", SharedGuardsAsync),
                Case("SharedParallel", "A shared budget holds from many threads", SharedParallelAsync),
                Case("SeveralEvaluators", "One budget covers behavior, performance and pack runs at once", SeveralEvaluatorsAsync),
                Case("SharedContext", "A shared budget is told the run, purpose, labels and cost", SharedContextAsync),
                Case("SharedFailure", "An exception from a shared budget surfaces", SharedFailureAsync),
                Case("NoBudget", "Without a limit nothing is refused", NoBudgetAsync),
                Case("Capability", "A subject says which output limit it sends by itself", CapabilityAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            // A request that waits for ever must be a failure, not a test program that never ends.
            return new TestCaseDescriptor(_Suite, id, name, t => body(t).WaitAsync(TimeSpan.FromSeconds(60), t));
        }

        private static RecordingSubject Uses(long input, long output, int delayMs = 0)
        {
            return new RecordingSubject(async (q, t) =>
            {
                if (delayMs > 0) await Task.Delay(delayMs, t).ConfigureAwait(false);
                return new SubjectResponse { Content = "red", Usage = new TokenUsage { InputTokens = input, OutputTokens = output } };
            });
        }

        private static EvaluationRequest Request(ISubject subject, long? tokens, int? maxOutput, int variants = 10)
        {
            EvaluationRequest r = RunFixture.Request(subject);
            r.Variants = variants;
            r.MaxTokensTotal = tokens;
            r.Sampling.MaxTokens = maxOutput;
            return r;
        }

        private static long Total(EvaluationReport r)
        {
            return r.Usage.InputTokens + r.Usage.OutputTokens;
        }

        private static async Task NeverPassedAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 3, 16 })
            {
                foreach (long limit in new long[] { 1, 107, 108, 400, 1000 })
                {
                    RecordingSubject s = Uses(8, 100, 1);
                    EvaluationRequest q = Request(s, limit, 100);
                    q.Concurrency = concurrency;
                    EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                    string what = "limit " + limit + " with " + concurrency + ": " + Total(r) + " used, " + r.IncompleteReason;
                    CoreAssert.True(Total(r) <= limit, what);
                    CoreAssert.True(!r.Complete && r.IncompleteReason!.StartsWith("budget cap reached (" + Total(r) + " of " + limit + " tokens", StringComparison.Ordinal), what);
                    CoreAssert.Equal(s.Received.Count * 108L, Total(r), "every request that was sent is counted, " + what);
                    CoreAssert.Equal(s.Received.Count, r.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.Graded), "and graded, " + what);
                }
            }
        }

        private static async Task InFlightAsync(CancellationToken token)
        {
            TaskCompletionSource<bool> open = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            RecordingSubject s = new RecordingSubject(async (q, t) =>
            {
                await open.Task.WaitAsync(t).ConfigureAwait(false);
                return RecordingSubject.Red();
            });
            EvaluationRequest r = Request(s, 2500, 1000);
            r.Concurrency = 8;
            Task<EvaluationReport> run = RunFixture.RunAsync(r, token);
            await WaitAsync(() => s.Received.Count >= 2, token).ConfigureAwait(false);
            await Task.Delay(100, token).ConfigureAwait(false);
            CoreAssert.Equal(2, s.Received.Count, "requests that fit side by side");
            CoreAssert.True(!run.IsCompleted, "the run waits for what is in flight");
            open.SetResult(true);
            EvaluationReport report = await run.ConfigureAwait(false);
            CoreAssert.True(report.Complete, report.IncompleteReason ?? "");
            CoreAssert.Equal("30,360", s.Received.Count + "," + Total(report), "all of them fit after each other");
        }

        private static async Task RequestsInFlightAsync(CancellationToken token)
        {
            RecordingSubject s = Uses(1, 1, 50);
            EvaluationRequest q = Request(s, null, null);
            q.MaxRequests = 5;
            q.Concurrency = 8;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal("5,5", s.Received.Count + "," + r.Cases.SelectMany(c => c.Trials).Count(t => t.Status == TrialStatusEnum.Graded), "sent and graded");
            CoreAssert.Equal("budget cap reached (5 of 5 requests)", r.IncompleteReason ?? "complete", "reason");
        }

        private static async Task ExactFitAsync(CancellationToken token)
        {
            // Six requests that reserve and use 100 input-free output tokens; the limit must be one more, because reaching it stops the run.
            RecordingSubject s = Uses(0, 100);
            EvaluationRequest q = Request(s, 5 * 100 + 200, 100, 2);
            q.Concurrency = 1;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && Total(r) == 600, r.IncompleteReason ?? Total(r).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static async Task UnderestimatedAsync(CancellationToken token)
        {
            RecordingSubject s = Uses(5000, 10);
            EvaluationRequest q = Request(s, 1000, 10);
            q.Concurrency = 1;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal("1,budget cap reached (5010 of 1000 tokens)", s.Received.Count + "," + r.IncompleteReason, "one request passed it");
        }

        private static async Task NoMaximumAsync(CancellationToken token)
        {
            RecordingSubject none = Uses(1, 1);
            EvaluationReport r = await RunFixture.RunAsync(Request(none, RunBudget.DefaultOutputTokens, null), token).ConfigureAwait(false);
            CoreAssert.Equal(0, none.Received.Count, "the estimate and the prompt do not fit");
            CoreAssert.True(r.IncompleteReason!.Contains("the next request could use", StringComparison.Ordinal), r.IncompleteReason!);

            // The first uses 3,000 of 5,000. The next is expected to use as much, so it does not fit; 1,024 would have.
            RecordingSubject large = Uses(0, 3000);
            EvaluationRequest q = Request(large, 5000, null);
            q.Concurrency = 1;
            r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal("1,3000", large.Received.Count + "," + Total(r), "the largest output so far is reserved");
        }

        private static async Task EpisodesAsync(CancellationToken token)
        {
            foreach (int? own in new int?[] { null, 50 })
            {
                FakeAgent agent = Agent();
                agent.Usage = new TokenUsage { InputTokens = 30000, OutputTokens = 2000 };
                PackEvaluationRequest q = Packs(new RunSettings { Trials = 5, Concurrency = 1, Limits = new RunLimits { MaxTokens = 95000 } });
                q.Sampling.MaxTokens = own;
                PackEvaluation e = await new TaskPackEvaluator().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
                CoreAssert.Equal("2,64000", agent.Calls + "," + (e.InputTokens + e.OutputTokens), "a third would pass 95,000");
                CoreAssert.True(!e.Complete && e.StopReason!.Contains("could use 32000", StringComparison.Ordinal), e.StopReason ?? "");
                CoreAssert.Equal(2, e.Packs[0].Passed, "what ran is kept");
            }
        }

        private static async Task CostAsync(CancellationToken token)
        {
            RecordingSubject s = Uses(0, 100);
            EvaluationRequest q = Request(s, null, 100);
            q.Concurrency = 1;
            q.Pricing.OutputPerMillionTokens = 10;
            q.MaxCostUsd = 0.0035m;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal(3, s.Received.Count, "a fourth would cost $0.004 in all");
            CoreAssert.Equal("budget cap reached ($0.003 of $0.0035, the next request could cost $0.001)", r.IncompleteReason ?? "", "reason");

            RecordingSubject free = Uses(0, 100);
            q = Request(free, null, 100);
            q.Pricing.OutputPerMillionTokens = 10;
            q.MaxCostUsd = 0;
            await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.Equal(0, free.Received.Count, "a budget of nothing sends nothing");
        }

        private static async Task DirectAsync(CancellationToken token)
        {
            RunBudget b = new RunBudget(1000, null, null);
            BudgetReservation? first = await b.ReserveAsync(100, 300, false, token).ConfigureAwait(false);
            CoreAssert.True(first != null && first.Tokens == 400 && b.InFlight == 1 && b.Requests == 1 && b.InputTokens == 0, "reserved, not used");
            BudgetReservation? second = await b.ReserveAsync(-5, 600, false, token).ConfigureAwait(false);
            CoreAssert.True(second != null && second.Tokens == 600, "exactly the rest, with a negative estimate as 0");
            second!.Dispose();
            second.Dispose();
            second.Settle(500, 500);
            CoreAssert.True(b.InFlight == 1 && b.InputTokens == 0, "given back once, and a late settle changes nothing");
            first!.Settle(-1, 40);
            first.Settle(100, 100);
            first.Dispose();
            CoreAssert.True(b.InFlight == 0 && b.InputTokens == 0 && b.OutputTokens == 40 && !b.Exceeded, "settled once, clamped");
            CoreAssert.True(await b.ReserveAsync(0, 961, false, token).ConfigureAwait(false) == null, "one too many");
            CoreAssert.Equal("40 of 1000 tokens, the next request could use 961", b.Describe(), "text");
            CoreAssert.True(b.Exceeded && b.Requests == 2 && await b.ReserveAsync(0, 1, false, token).ConfigureAwait(false) == null, "a refusal is final, so a run ends the same way however its requests are ordered");

            b = new RunBudget(null, null, null);
            using (BudgetReservation? free = await b.ReserveAsync(Int64.MaxValue, Int64.MaxValue, true, token).ConfigureAwait(false)) CoreAssert.True(free!.Tokens == Int64.MaxValue, "no limit");
            CoreAssert.True(!b.Exceeded && b.InFlight == 0, "nothing tripped");

            b = new RunBudget(null, 0.01m, new PricingSettings { InputPerMillionTokens = 1000 });
            BudgetReservation? all = await b.ReserveAsync(10, 5, false, token).ConfigureAwait(false);
            Task<BudgetReservation?> next = b.ReserveAsync(1, 5, false, token);
            CoreAssert.True(all != null && !next.IsCompleted && !b.Exceeded, "cost in flight counts, and the next request waits for it");
            all!.Settle(10, 0);
            CoreAssert.True(await next.ConfigureAwait(false) == null && b.Exceeded, "nothing came back");

            // A tiny spend is not shown as nothing.
            b = new RunBudget(null, 0.01m, new PricingSettings { InputPerMillionTokens = 0.01m });
            BudgetReservation? tiny = await b.ReserveAsync(3, 0, false, token).ConfigureAwait(false);
            tiny!.Settle(3, 0);
            CoreAssert.True(await b.ReserveAsync(5000000, 0, false, token).ConfigureAwait(false) == null, "far too much");
            CoreAssert.True(b.Describe().StartsWith("less than $0.000001 of $0.01", StringComparison.Ordinal), b.Describe());

            b = new RunBudget(100, null, null);
            b.Restore(90, 0, 3);
            CoreAssert.True(await b.ReserveAsync(0, 11, false, token).ConfigureAwait(false) == null, "restored use counts");
        }

        private static async Task DirectParallelAsync(CancellationToken token)
        {
            RunBudget b = new RunBudget(50000, null, null);
            int granted = 0;
            await Task.WhenAll(Enumerable.Range(0, 32).Select(n => Task.Run(async () =>
            {
                for (int i = 0; i < 200; i++)
                {
                    using (BudgetReservation? r = await b.ReserveAsync(10, 90, false, token).ConfigureAwait(false))
                    {
                        if (r == null) return;
                        Interlocked.Increment(ref granted);
                        if (i % 10 == 0) continue;
                        r.Settle(10, i % 91);
                    }
                }
            }, token))).ConfigureAwait(false);
            CoreAssert.True(b.InputTokens + b.OutputTokens <= 50000 && b.Exceeded && b.InFlight == 0 && b.Requests == granted, b.Describe() + " after " + granted);
        }

        private static async Task FailuresAsync(CancellationToken token)
        {
            SharedTokenBudget shared = new SharedTokenBudget(100000);
            int n = 0;
            RecordingSubject flaky = new RecordingSubject((q, t) => (Interlocked.Increment(ref n) % 3) switch
            {
                0 => throw new SubjectException("busy", 503, true),
                1 => throw new SubjectException("bad", 400, false),
                _ => Task.FromResult(RecordingSubject.Red())
            });
            EvaluationRequest q = Request(flaky, 100000, 20);
            q.TokenBudget = shared;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(shared.ReservedTokens == 0 && shared.InputTokens == r.Usage.InputTokens && shared.OutputTokens == r.Usage.OutputTokens && Total(r) > 0, "after errors: " + shared.ReservedTokens);

            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                RecordingSubject stuck = new RecordingSubject(async (x, t) =>
                {
                    cts.CancelAfter(20);
                    await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                });
                q = Request(stuck, null, 20);
                q.TokenBudget = shared;
                r = await RunFixture.RunAsync(q, cts.Token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.IncompleteReason!.StartsWith("canceled", StringComparison.Ordinal) && shared.ReservedTokens == 0, "after canceling: " + shared.ReservedTokens);
            }
        }

        private static async Task SharedAsync(CancellationToken token)
        {
            SharedTokenBudget b = new SharedTokenBudget(100, 1m);
            TokenBudgetRequest ask = new TokenBudgetRequest { InputTokens = 40, OutputTokens = 20, CostUsd = 0.6m };
            ITokenReservation? a = await b.ReserveAsync(ask, token).ConfigureAwait(false);
            ask.InputTokens = 1;
            ask.OutputTokens = 1;
            CoreAssert.True(a != null && b.ReservedTokens == 60 && b.ReservedCostUsd == 0.6m && b.CostUsd == 0, "reserved");
            Task<ITokenReservation?> dear = b.ReserveAsync(ask, token);
            CoreAssert.True(!dear.IsCompleted, "the cost would be 1.2, so it waits");
            ask.CostUsd = null;
            Task<ITokenReservation?> behind = b.ReserveAsync(ask, token);
            CoreAssert.True(!behind.IsCompleted && b.ReservedTokens == 60, "nobody overtakes");
            a!.Settle(30, 5, 0.25m);
            a.Settle(30, 5, 0.25m);
            a.Dispose();
            ITokenReservation? second = await dear.ConfigureAwait(false);
            ITokenReservation? free = await behind.ConfigureAwait(false);
            CoreAssert.True(second != null && free != null && b.ReservedTokens == 4 && b.ReservedCostUsd == 0.6m, "both have room now, and without a cost only tokens count");
            second!.Dispose();
            free!.Dispose();
            free.Settle(9, 9, 9);
            CoreAssert.True(b.ReservedTokens == 0 && b.ReservedCostUsd == 0 && b.InputTokens == 30 && b.OutputTokens == 5 && b.CostUsd == 0.25m, "settled once, although the request object changed");
            ask.InputTokens = 65;
            ask.OutputTokens = 1;
            CoreAssert.True(await b.ReserveAsync(ask, token).ConfigureAwait(false) == null, "35 + 66");
            b.MaxTokens = 101;
            using (ITokenReservation? raised = await b.ReserveAsync(ask, token).ConfigureAwait(false)) CoreAssert.True(raised != null, "a refusal is not final: the limit was raised");
            b.MaxTokens = 0;
            b.MaxCostUsd = null;
            CoreAssert.True(b.MaxTokens == 0 && b.MaxCostUsd == null && await b.ReserveAsync(new TokenBudgetRequest { OutputTokens = 1 }, token).ConfigureAwait(false) == null, "lowered below the use");
            b.MaxTokens = null;
            CoreAssert.True(await b.ReserveAsync(new TokenBudgetRequest { InputTokens = Int64.MaxValue, OutputTokens = Int64.MaxValue }, token).ConfigureAwait(false) != null && b.ReservedTokens == Int64.MaxValue, "no limit, no overflow");
        }

        private static async Task SharedGuardsAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SharedTokenBudget(-1), "tokens");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SharedTokenBudget(null, -0.01m), "cost");
            SharedTokenBudget b = new SharedTokenBudget(5);
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => b.MaxTokens = -1, "tokens setter");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => b.MaxCostUsd = -1, "cost setter");
            CoreAssert.True(b.MaxTokens == 5, "kept");
            CoreAssert.Throws<ArgumentNullException>(() => b.ReserveAsync(null!, token), "request");
            CoreAssert.Throws<OperationCanceledException>(() => b.ReserveAsync(new TokenBudgetRequest(), new CancellationToken(true)), "canceled");
            TokenBudgetRequest r = new TokenBudgetRequest();
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.InputTokens = -1, "input");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.OutputTokens = -1, "output");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.CostUsd = -1, "cost");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => r.Purpose = (RequestPurposeEnum)99, "purpose");
            CoreAssert.Throws<ArgumentNullException>(() => r.Labels = null!, "labels");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new SubjectCapabilities { DefaultMaxOutputTokens = 0 }, "capability");
            using (ITokenReservation? held = await b.ReserveAsync(new TokenBudgetRequest { OutputTokens = 1 }, token).ConfigureAwait(false)) held!.Settle(-4, -4, -4);
            CoreAssert.True(b.InputTokens == 0 && b.OutputTokens == 0 && b.CostUsd == 0, "negative use is clamped");
        }

        private static async Task SharedParallelAsync(CancellationToken token)
        {
            SharedTokenBudget b = new SharedTokenBudget(20000);
            long used = 0;
            await Task.WhenAll(Enumerable.Range(0, 32).Select(n => Task.Run(async () =>
            {
                for (int i = 0; i < 300; i++)
                {
                    using (ITokenReservation? r = await b.ReserveAsync(new TokenBudgetRequest { InputTokens = 50, OutputTokens = 50 }, token).ConfigureAwait(false))
                    {
                        CoreAssert.True(b.InputTokens + b.OutputTokens + b.ReservedTokens <= 20000 + 100 * 32, "far over the limit");
                        if (r == null || i % 7 == 0) continue;
                        r.Settle(50, n, null);
                        Interlocked.Add(ref used, 50 + n);
                    }
                }
            }, token))).ConfigureAwait(false);
            CoreAssert.True(b.InputTokens + b.OutputTokens == used && used <= 20000 && used > 19000 && b.ReservedTokens == 0, used + " used");
        }

        private static FakeAgent Agent()
        {
            return new FakeAgent(async (r, _, _) =>
            {
                await PackAssert.WriteAsync(r.Workspace!, "value.txt", "new\n").ConfigureAwait(false);
                return "done";
            });
        }

        private static PackEvaluationRequest Packs(RunSettings settings)
        {
            TaskPack pack = new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}").Valid();
            return new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = settings };
        }

        private static PerformanceRequest Performance(ISubject subject)
        {
            return new PerformanceRequest
            {
                Subject = subject,
                Seed = 7,
                RunId = "perf",
                Probes = new List<string> { PerformanceProbes.Latency },
                Settings = new RunSettings { WarmupIterations = 0, Repetitions = 20, RetryBaseDelayMs = 0 }
            };
        }

        private static async Task SeveralEvaluatorsAsync(CancellationToken token)
        {
            SharedTokenBudget shared = new SharedTokenBudget(60000);
            MeasuredSubject measured = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2));
            PerformanceRequest perf = Performance(measured);
            perf.TokenBudget = shared;
            RecordingSubject answers = Uses(8, 400, 1);
            EvaluationRequest behavior = Request(answers, null, 400, 20);
            behavior.TokenBudget = shared;
            FakeAgent agent = Agent();
            agent.Usage = new TokenUsage { InputTokens = 800, OutputTokens = 200 };
            PackEvaluationRequest packs = Packs(new RunSettings { Trials = 50, Concurrency = 2 });
            packs.TokenBudget = shared;

            Task<EvaluationReport> one = RunFixture.RunAsync(behavior, token);
            Task<PerformanceResult> two = new PerformanceEvaluator().RunAsync(perf, null, token);
            Task<PackEvaluation> three = new TaskPackEvaluator().EvaluatePacksAsync(packs, agent, token);
            EvaluationReport r = await one.ConfigureAwait(false);
            PerformanceResult p = await two.ConfigureAwait(false);
            PackEvaluation e = await three.ConfigureAwait(false);
            long sum = Total(r) + p.Usage.InputTokens + p.Usage.OutputTokens + e.InputTokens + e.OutputTokens;
            CoreAssert.Equal(sum, shared.InputTokens + shared.OutputTokens, "the budget saw all of it");
            CoreAssert.True(sum <= 60000 && shared.ReservedTokens == 0, sum + " used, " + shared.ReservedTokens + " still reserved");
            CoreAssert.True(!r.Complete || !p.Complete || !e.Complete, "somebody was refused");
            List<string> reasons = new List<string> { r.IncompleteReason ?? "", String.Join(";", p.IncompleteReasons), e.StopReason ?? "" };
            CoreAssert.True(reasons.Any(x => x.Contains("shared token budget", StringComparison.Ordinal)), String.Join(" | ", reasons));

            // Each alone, with a budget that is already spent.
            shared.MaxTokens = 0;
            int before = answers.Received.Count + measured.Requests.Count + agent.Calls;
            r = await RunFixture.RunAsync(behavior, token).ConfigureAwait(false);
            p = await new PerformanceEvaluator().RunAsync(perf, null, token).ConfigureAwait(false);
            e = await new TaskPackEvaluator().EvaluatePacksAsync(packs, agent, token).ConfigureAwait(false);
            CoreAssert.Equal(before, answers.Received.Count + measured.Requests.Count + agent.Calls, "nothing was sent");
            CoreAssert.True(r.IncompleteReason!.Contains("shared token budget", StringComparison.Ordinal) && p.IncompleteReasons[0].Contains("shared token budget", StringComparison.Ordinal) && e.StopReason!.Contains("shared token budget", StringComparison.Ordinal),
                r.IncompleteReason + " | " + p.IncompleteReasons[0] + " | " + e.StopReason);
            CoreAssert.True(r.Usage.Requests == 0 && p.Usage.Requests == 0 && e.Requests == 0, "refused requests are not counted");
        }

        private sealed class Recorder : ITokenBudget
        {
            private readonly Func<TokenBudgetRequest, Task<ITokenReservation?>> _Answer;

            internal ConcurrentQueue<TokenBudgetRequest> Asked { get; } = new ConcurrentQueue<TokenBudgetRequest>();

            internal Recorder(Func<TokenBudgetRequest, Task<ITokenReservation?>> answer)
            {
                _Answer = answer;
            }

            public async Task<ITokenReservation?> ReserveAsync(TokenBudgetRequest request, CancellationToken token)
            {
                Asked.Enqueue(request);
                await Task.Yield();
                return await _Answer(request).ConfigureAwait(false);
            }
        }

        private static async Task SharedContextAsync(CancellationToken token)
        {
            SharedTokenBudget open = new SharedTokenBudget(null);
            Recorder seen = new Recorder(r => open.ReserveAsync(r, token));
            EvaluationRequest q = Request(new RecordingSubject(), null, 77, 1);
            q.RunId = "run-1";
            q.Labels["team"] = "blue";
            q.Pricing.OutputPerMillionTokens = 10;
            q.TokenBudget = seen;
            CoreAssert.True((await RunFixture.RunAsync(q, token).ConfigureAwait(false)).Complete, "an asynchronous budget works");
            CoreAssert.True(seen.Asked.Count == 3 && seen.Asked.All(a => a.RunId == "run-1" && a.Labels["team"] == "blue" && a.Purpose == RequestPurposeEnum.Subject && a.OutputTokens == 77 && a.InputTokens > 0 && a.CostUsd == 0.00077m), "behavior: " + seen.Asked.Count);
            CoreAssert.Equal(3 * 0.00002m, open.CostUsd, "settled cost");

            seen = new Recorder(r => open.ReserveAsync(r, token));
            PerformanceRequest perf = Performance(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)));
            perf.Labels = new Dictionary<string, string> { { "team", "red" } };
            perf.TokenBudget = seen;
            await new PerformanceEvaluator().RunAsync(perf, null, token).ConfigureAwait(false);
            CoreAssert.True(seen.Asked.Count == 20 && seen.Asked.All(a => a.RunId == "perf" && a.Labels["team"] == "red" && a.Purpose == RequestPurposeEnum.Performance && a.CostUsd == null), "performance: " + seen.Asked.Count);
        }

        private static async Task SharedFailureAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            EvaluationRequest q = Request(s, null, 5);
            q.TokenBudget = new Recorder(r => throw new InvalidOperationException("the budget store is away"));
            try
            {
                await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex)
            {
                CoreAssert.True(ex.Message.Contains("store is away", StringComparison.Ordinal) && s.Received.Count == 0, ex.Message);
                return;
            }
            throw new InvalidOperationException("The failure was hidden.");
        }

        private static async Task NoBudgetAsync(CancellationToken token)
        {
            RecordingSubject s = Uses(1000000000, 1000000000);
            EvaluationReport r = await RunFixture.RunAsync(Request(s, null, null), token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && s.Received.Count == 30, r.IncompleteReason ?? "");
        }

        private static async Task CapabilityAsync(CancellationToken token)
        {
            using (AnthropicSubject a = new AnthropicSubject(new ApiSubjectOptions { Model = "claude-x", ApiKey = "k", DefaultMaxTokens = 777 })) CoreAssert.Equal((int?)777, a.Capabilities.DefaultMaxOutputTokens, "sends one");
            RecordingSubject s = Uses(0, 1);
            CoreAssert.Equal((int?)null, s.Capabilities.DefaultMaxOutputTokens, "default");
            s.Capabilities.DefaultMaxOutputTokens = 5000;
            await RunFixture.RunAsync(Request(s, 5000, null), token).ConfigureAwait(false);
            CoreAssert.Equal(0, s.Received.Count, "the subject's own limit is reserved");
        }

        private static async Task WaitAsync(Func<bool> ready, CancellationToken token)
        {
            for (int i = 0; i < 500 && !ready(); i++) await Task.Delay(10, token).ConfigureAwait(false);
            CoreAssert.True(ready(), "waited too long");
        }
    }
}
