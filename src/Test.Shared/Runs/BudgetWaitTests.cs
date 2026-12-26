namespace Test.Shared.Runs
{
    using System;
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
    using Waffle.Execution;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Requests that wait for room in a budget, because requests in flight hold more than they will use.
    /// </summary>
    public static class BudgetWaitTests
    {
        private const string _Suite = "Budgets-Waiting";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Waiting for room in a budget", new List<TestCaseDescriptor>
            {
                Case("Tokens", "A run that fits its token limit completes with every concurrency", TokensAsync),
                Case("Cost", "A run that fits its cost limit completes with every concurrency", CostAsync),
                Case("TooSmall", "A limit that is too small stops at the same place with every concurrency", TooSmallAsync),
                Case("Order", "Small requests do not pass a large one that waits", OrderAsync),
                Case("Cancel", "A request that waits can be canceled, and the next one moves up", CancelAsync),
                Case("CancelRun", "A run can be canceled while requests wait", CancelRunAsync),
                Case("Raised", "A higher limit wakes the requests that wait", RaisedAsync),
                Case("Failures", "Room given back by failures wakes the requests that wait", FailuresAsync),
                Case("SharedRuns", "Runs that share a budget wait for each other", SharedRunsAsync),
                Case("Nested", "An evaluation inside a request does not wait for that request", NestedAsync),
                Case("NestedRoom", "An evaluation inside a request runs when there is room besides it", NestedRoomAsync),
                Case("Performance", "Parallel measurements wait for room", PerformanceAsync),
                Case("Packs", "Parallel pack trials wait for room", PacksAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            // A deadlock must be a failure, not a test program that never ends.
            return new TestCaseDescriptor(_Suite, id, name, t => body(t).WaitAsync(TimeSpan.FromSeconds(60), t));
        }

        private static RecordingSubject Uses(long input, long output)
        {
            return new RecordingSubject(async (q, t) =>
            {
                await Task.Delay(2, t).ConfigureAwait(false);
                return new SubjectResponse { Content = "red", Usage = new TokenUsage { InputTokens = input, OutputTokens = output } };
            });
        }

        // 48 requests of 480 tokens, which each reserve about 2,000: 23,040 in all.
        private static EvaluationRequest Example(ISubject subject, int concurrency)
        {
            EvaluationRequest r = RunFixture.Request(subject);
            r.Variants = 16;
            r.Concurrency = concurrency;
            r.Sampling.MaxTokens = 2000;
            return r;
        }

        private static long Total(EvaluationReport r)
        {
            return r.Usage.InputTokens + r.Usage.OutputTokens;
        }

        private static async Task TokensAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 4, 32 })
            {
                EvaluationRequest q = Example(Uses(80, 400), concurrency);
                q.MaxTokensTotal = 25000;
                EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                CoreAssert.True(r.Complete && Total(r) == 23040, "concurrency " + concurrency + ": " + Total(r) + ", " + r.IncompleteReason);
            }
        }

        private static async Task CostAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 4, 32 })
            {
                EvaluationRequest q = Example(Uses(80, 400), concurrency);
                q.Pricing.InputPerMillionTokens = 1;
                q.Pricing.OutputPerMillionTokens = 1;
                q.MaxCostUsd = 0.025m;
                EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                CoreAssert.True(r.Complete && Total(r) == 23040, "concurrency " + concurrency + ": " + Total(r) + ", " + r.IncompleteReason);
            }
        }

        private static async Task TooSmallAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 4, 32 })
            {
                EvaluationRequest q = Example(Uses(80, 400), concurrency);
                q.MaxTokensTotal = 3000;
                EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
                CoreAssert.Equal(1440L, Total(r), "used with concurrency " + concurrency + ", " + r.IncompleteReason);
                CoreAssert.True(!r.Complete && !r.IncompleteReason!.Contains("in flight", StringComparison.Ordinal), r.IncompleteReason ?? "complete");
            }
        }

        private static async Task OrderAsync(CancellationToken token)
        {
            RunBudget b = new RunBudget(1000, null, null);
            BudgetReservation? held = await b.ReserveAsync(0, 600, false, token).ConfigureAwait(false);
            Task<BudgetReservation?> large = b.ReserveAsync(0, 900, false, token);
            List<Task<BudgetReservation?>> small = Enumerable.Range(0, 5).Select(i => b.ReserveAsync(0, 10, false, token)).ToList();
            CoreAssert.True(!large.IsCompleted && small.All(s => !s.IsCompleted), "all wait behind the large one");
            held!.Settle(0, 50);
            BudgetReservation? got = await large.ConfigureAwait(false);
            CoreAssert.True(got != null && got.Tokens == 900, "the large one is next");
            foreach (Task<BudgetReservation?> s in small) (await s.ConfigureAwait(false))!.Settle(0, 1);
            got!.Dispose();
            CoreAssert.True(b.InFlight == 0 && b.OutputTokens == 55 && !b.Exceeded, b.OutputTokens + " used");
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            RunBudget b = new RunBudget(1000, null, null);
            BudgetReservation? held = await b.ReserveAsync(0, 600, false, token).ConfigureAwait(false);
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<BudgetReservation?> large = b.ReserveAsync(0, 900, false, cts.Token);
                Task<BudgetReservation?> small = b.ReserveAsync(0, 10, false, token);
                CoreAssert.True(!large.IsCompleted && !small.IsCompleted, "both wait");
                cts.Cancel();
                CoreAssert.Throws<OperationCanceledException>(() => large.GetAwaiter().GetResult(), "canceled");
                CoreAssert.True(await small.ConfigureAwait(false) != null && b.Requests == 2, "the small one fits beside the first");
            }
            held!.Dispose();
            CoreAssert.True(b.InFlight == 1 && !b.Exceeded, "only the small one is left");
        }

        private static async Task CancelRunAsync(CancellationToken token)
        {
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                RecordingSubject stuck = new RecordingSubject(async (q, t) =>
                {
                    cts.CancelAfter(50);
                    await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                });
                EvaluationRequest q = Example(stuck, 8);
                q.MaxTokensTotal = 2500;
                EvaluationReport r = await RunFixture.RunAsync(q, cts.Token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.IncompleteReason!.StartsWith("canceled", StringComparison.Ordinal) && stuck.Received.Count == 1, stuck.Received.Count + " sent, " + r.IncompleteReason);
            }
        }

        private static async Task RaisedAsync(CancellationToken token)
        {
            SharedTokenBudget b = new SharedTokenBudget(100);
            ITokenReservation? held = await b.ReserveAsync(new TokenBudgetRequest { OutputTokens = 90 }, token).ConfigureAwait(false);
            Task<ITokenReservation?> next = b.ReserveAsync(new TokenBudgetRequest { OutputTokens = 90 }, token);
            CoreAssert.True(!next.IsCompleted, "waits");
            b.MaxTokens = 180;
            CoreAssert.True(await next.ConfigureAwait(false) != null && b.ReservedTokens == 180, "has room");
            next = b.ReserveAsync(new TokenBudgetRequest { OutputTokens = 1, CostUsd = 2 }, token);
            b.MaxTokens = null;
            CoreAssert.True(await next.ConfigureAwait(false) != null, "without a limit");
            held!.Dispose();
        }

        private static async Task FailuresAsync(CancellationToken token)
        {
            int n = 0;
            RecordingSubject flaky = new RecordingSubject(async (q, t) =>
            {
                await Task.Delay(1, t).ConfigureAwait(false);
                if (Interlocked.Increment(ref n) % 2 == 0) throw new Waffle.Exceptions.SubjectException("busy", 503, true);
                return RecordingSubject.Red();
            });
            EvaluationRequest q = Example(flaky, 8);
            q.MaxTokensTotal = 4000;
            q.MaxRetries = 20;
            EvaluationReport r = await RunFixture.RunAsync(q, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && r.Cases.SelectMany(c => c.Trials).All(t => t.Status == TrialStatusEnum.Graded), r.IncompleteReason ?? "a trial failed");
        }

        private static async Task SharedRunsAsync(CancellationToken token)
        {
            SharedTokenBudget shared = new SharedTokenBudget(50000);
            List<Task<EvaluationReport>> runs = new List<Task<EvaluationReport>>();
            for (int i = 0; i < 2; i++)
            {
                EvaluationRequest q = Example(Uses(80, 400), 32);
                q.TokenBudget = shared;
                runs.Add(RunFixture.RunAsync(q, token));
            }
            foreach (Task<EvaluationReport> run in runs)
            {
                EvaluationReport r = await run.ConfigureAwait(false);
                CoreAssert.True(r.Complete && Total(r) == 23040, Total(r) + ", " + r.IncompleteReason);
            }
            CoreAssert.True(shared.ReservedTokens == 0 && shared.InputTokens + shared.OutputTokens == 46080, "the budget saw all of it");
        }

        private static async Task<EvaluationReport> NestedRunAsync(SharedTokenBudget shared, List<EvaluationReport> inner, CancellationToken token)
        {
            RecordingSubject outer = new RecordingSubject(async (q, t) =>
            {
                EvaluationRequest own = Example(Uses(80, 400), 4);
                own.Variants = 1;
                own.TokenBudget = shared;
                EvaluationReport r = await RunFixture.RunAsync(own, t).ConfigureAwait(false);
                lock (inner) inner.Add(r);
                return RecordingSubject.Red();
            });
            EvaluationRequest q = Example(outer, 4);
            q.Variants = 2;
            q.TokenBudget = shared;
            return await RunFixture.RunAsync(q, token).ConfigureAwait(false);
        }

        private static async Task NestedAsync(CancellationToken token)
        {
            // Room for one request. The one outside holds it until the ones inside end, so they are refused at once.
            List<EvaluationReport> inner = new List<EvaluationReport>();
            EvaluationReport r = await NestedRunAsync(new SharedTokenBudget(2500), inner, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && inner.Count == 6, inner.Count + " inside, " + r.IncompleteReason);
            CoreAssert.True(inner.All(i => !i.Complete && i.Usage.Requests == 0 && i.IncompleteReason!.Contains("shared token budget", StringComparison.Ordinal)), inner[0].IncompleteReason ?? "complete");
        }

        private static async Task NestedRoomAsync(CancellationToken token)
        {
            List<EvaluationReport> inner = new List<EvaluationReport>();
            EvaluationReport r = await NestedRunAsync(new SharedTokenBudget(100000), inner, token).ConfigureAwait(false);
            CoreAssert.True(r.Complete && inner.Count == 6 && inner.All(i => i.Complete), r.IncompleteReason ?? "one inside was refused");
        }

        private static async Task PerformanceAsync(CancellationToken token)
        {
            MeasuredSubject subject = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2));
            PerformanceRequest q = new PerformanceRequest
            {
                Subject = subject,
                Seed = 7,
                Probes = new List<string> { PerformanceProbes.Concurrency },
                Settings = new RunSettings { WarmupIterations = 0, Repetitions = 5, RetryBaseDelayMs = 0 }
            };
            PerformanceResult free = await new PerformanceEvaluator().RunAsync(q, null, token).ConfigureAwait(false);
            long most = free.Samples.Max(s => (long)s.TargetInputTokens);
            q.TokenBudget = new SharedTokenBudget(free.Usage.InputTokens + free.Usage.OutputTokens + 2 * most + 5000);
            PerformanceResult r = await new PerformanceEvaluator().RunAsync(q, null, token).ConfigureAwait(false);
            CoreAssert.True(free.Complete && r.Complete && r.Samples.Count == free.Samples.Count, String.Join("; ", r.IncompleteReasons));
        }

        private static async Task PacksAsync(CancellationToken token)
        {
            FakeAgent agent = new FakeAgent(async (r, _, _) =>
            {
                await PackAssert.WriteAsync(r.Workspace!, "value.txt", "new\n").ConfigureAwait(false);
                return "done";
            });
            agent.Usage = new TokenUsage { InputTokens = 100, OutputTokens = 100 };
            TaskPack pack = new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}").Valid();
            PackEvaluationRequest q = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 10, Concurrency = 8, Limits = new RunLimits { MaxTokens = 3500 } } };
            PackEvaluation e = await new TaskPackEvaluator().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            CoreAssert.True(e.Complete && e.Packs[0].Passed == 10, e.Packs[0].Passed + " passed, " + e.StopReason);
        }
    }
}
