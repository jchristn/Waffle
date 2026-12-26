namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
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
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// Records of budgets, limiters and leases, and pausing a run that holds one lease.
    /// </summary>
    public static class HostTelemetryTests
    {
        private const string _Suite = "HostTelemetry";
        private static readonly string[] _Kinds = { "evaluation", "performance", "packs" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Records of budgets and leases", new List<TestCaseDescriptor>
            {
                Case("Refused", "A request without room gives one limit record with the reason, in every kind of run", RefusedAsync),
                Case("RefusedRequest", "A request that was not sent is recorded as canceled without an attempt", RefusedRequestAsync),
                Case("Reservations", "Reservations are given back when an episode fails, times out, is canceled or loses its workspace", ReservationsAsync),
                Case("NotExclusive", "Exclusive use that was not honored is recorded once, alone and as a step", NotExclusiveAsync),
                Case("RequestWait", "A pack attempt asks the limiter once and records its wait", RequestWaitAsync),
                Case("RunWait", "The wait for the lease of a run is in its phase", RunWaitAsync),
                Case("Steps", "The steps of an evaluation use its lease scope and its shared budget", StepsAsync),
                Case("Pause", "A run with one lease can be paused, and time does not count meanwhile", PauseAsync),
                Case("PauseEverywhere", "Measurements and packs with one lease ask it before each request", PauseEverywhereAsync),
                Case("GatedLimiter", "The gated limiter passes scope, labels and exclusive on, and never takes a second place", GatedLimiterAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static TaskPack Pack()
        {
            return new PackBuilder { Extra = "'verdicts':['PASS','FAIL']," }.Task("t", "{'type':'seededSet','expectedVerdicts':['FAIL']}").Valid();
        }

        private static FakeAgent Agent(Func<int, CancellationToken, Task<string>>? work = null)
        {
            FakeAgent ret = new FakeAgent((q, n, t) => work == null ? Task.FromResult("VERDICT: FAIL") : work(n, t));
            ret.Usage = new TokenUsage { InputTokens = 10, OutputTokens = 2 };
            return ret;
        }

        // Runs one kind and gives back why it stopped, or null for a complete run.
        private static async Task<string?> RunAsync(string kind, ITelemetrySink? sink, RunLimits? limits, PricingSettings? pricing, ITokenBudget? shared, IConcurrencyLimiter? limiter, LimiterScopeEnum scope, CancellationToken token)
        {
            if (kind == "evaluation")
            {
                EvaluationRequest r = RunFixture.Request(new RecordingSubject());
                r.Concurrency = 1;
                r.Sampling.MaxTokens = 50;
                if (limits != null) r.Profile = null;
                r.MaxTokensTotal = limits?.MaxTokens;
                r.MaxCostUsd = limits?.MaxCostUsd;
                if (pricing != null) r.Pricing = pricing;
                r.TokenBudget = shared;
                r.TelemetrySink = sink;
                r.Limiter = limiter;
                r.LimiterScope = scope;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                return report.Complete ? null : report.IncompleteReason;
            }
            if (kind == "performance")
            {
                PerformanceRequest r = new PerformanceRequest
                {
                    Subject = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), Seed = 7, Probes = new List<string> { PerformanceProbes.Latency }, TokenBudget = shared, TelemetrySink = sink, Limiter = limiter, LimiterScope = scope,
                    Settings = new RunSettings { WarmupIterations = 0, Repetitions = 4, RetryBaseDelayMs = 0, InputTokens = new List<int> { 100 }, OutputTokens = 50, Limits = limits }
                };
                if (pricing != null) r.Pricing = pricing;
                PerformanceResult result = await new PerformanceEvaluator().RunAsync(r, null, token).ConfigureAwait(false);
                return result.Complete ? null : String.Join("; ", result.IncompleteReasons);
            }
            using (FakeAgent agent = Agent())
            {
                PackEvaluationRequest r = new PackEvaluationRequest
                {
                    Packs = new List<TaskPack> { Pack() }, Settings = new RunSettings { Trials = 4, Concurrency = 1, RetryBaseDelayMs = 0, Limits = limits }, Pricing = pricing, TokenBudget = shared, TelemetrySink = sink, Limiter = limiter, LimiterScope = scope
                };
                r.Sampling.MaxTokens = 50;
                PackEvaluation result = await new TaskPackEvaluator().EvaluatePacksAsync(r, agent, token).ConfigureAwait(false);
                return result.Complete ? null : result.StopReason;
            }
        }

        private static List<EventTelemetry> Events(MemoryTelemetrySink sink, TelemetryEventEnum type)
        {
            return TelemetryAssert.Final<EventTelemetry>(sink.Records()).Where(e => e.EventType == type).ToList();
        }

        private static async Task RefusedAsync(CancellationToken token)
        {
            foreach (string kind in _Kinds)
            {
                foreach (string limit in new[] { "limits.maxTokens", "limits.maxCostUsd", "tokenBudget" })
                {
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    // Below what one request may use, so that nothing at all is used when it is refused.
                    RunLimits? limits = limit == "limits.maxTokens" ? new RunLimits { MaxTokens = 40 } : limit == "limits.maxCostUsd" ? new RunLimits { MaxCostUsd = 0.00001m } : null;
                    PricingSettings? pricing = limit == "limits.maxCostUsd" ? new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 } : null;
                    SharedTokenBudget? shared = limit == "tokenBudget" ? new SharedTokenBudget(40) : null;
                    string what = kind + ", " + limit;
                    string? stopped = await RunAsync(kind, sink, limits, pricing, shared, null, LimiterScopeEnum.Request, token).ConfigureAwait(false);
                    CoreAssert.True(stopped != null, what + " did not stop");
                    TelemetryAssert.Tree(sink.Records());
                    List<EventTelemetry> found = Events(sink, TelemetryEventEnum.Limit);
                    CoreAssert.Equal(limit, String.Join(",", found.Select(e => e.Limit)), what);
                    string refused = limit == "tokenBudget" ? "the shared token budget has no room for " : limit == "limits.maxCostUsd" ? "the next request could cost $" : "the next request could use ";
                    CoreAssert.True(found[0].Attributes!["refused"].StartsWith(refused, StringComparison.Ordinal), what + ": " + found[0].Attributes!["refused"]);
                    CoreAssert.True(found[0].Attributes!["used"].StartsWith('0'), what + " used " + found[0].Attributes!["used"]);
                    CoreAssert.True(found[0].Message!.Contains(refused, StringComparison.Ordinal) && stopped!.Contains(refused, StringComparison.Ordinal), what + ": " + found[0].Message + " / " + stopped);
                    CoreAssert.Equal(1, TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).Count(p => p.LimitsReached != null && p.LimitsReached.SequenceEqual(new[] { limit })), what + ", phase");
                }
            }
        }

        private static async Task RefusedRequestAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await RunAsync("evaluation", sink, new RunLimits { MaxTokens = 40 }, null, null, null, LimiterScopeEnum.Request, token).ConfigureAwait(false);
            RequestTelemetry request = TelemetryAssert.Final<RequestTelemetry>(sink.Records()).Single();
            CoreAssert.True(request.Status == TelemetryStatusEnum.Canceled && TelemetryAssert.Final<AttemptTelemetry>(sink.Records()).Count == 0, "status " + request.Status);
            CoreAssert.Equal(RequestRefusals.MaxTokens, request.RefusedBy, "refused by");
            CoreAssert.True(Events(sink, TelemetryEventEnum.Limit).Single().Attributes!["refused"].StartsWith("the next request could use ", StringComparison.Ordinal), "reason");

            sink = new MemoryTelemetrySink();
            await RunAsync("evaluation", sink, null, null, new SharedTokenBudget(40), null, LimiterScopeEnum.Request, token).ConfigureAwait(false);
            CoreAssert.Equal(RequestRefusals.TokenBudget, TelemetryAssert.Final<RequestTelemetry>(sink.Records()).Single().RefusedBy, "refused by the shared budget");

            sink = new MemoryTelemetrySink();
            try
            {
                await RunAsync("evaluation", sink, null, null, null, new RefusingLimiter(), LimiterScopeEnum.Request, token).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // The exception of a host may end the run; the record is what counts here.
            }
            List<RequestTelemetry> turnedAway = TelemetryAssert.Final<RequestTelemetry>(sink.Records());
            CoreAssert.True(turnedAway.Count > 0 && turnedAway.All(q => q.RefusedBy == RequestRefusals.Limiter), "refused by the limiter: " + String.Join(",", turnedAway.Select(q => q.RefusedBy)));

            sink = new MemoryTelemetrySink();
            await RunAsync("evaluation", sink, null, null, null, null, LimiterScopeEnum.Request, token).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<RequestTelemetry>(sink.Records()).All(q => q.RefusedBy == null && q.Missing!["refusedBy"] == TelemetryMissingEnum.NotApplicable), "a request that was sent");
        }

        private sealed class RefusingLimiter : IConcurrencyLimiter
        {
            public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
            {
                throw new InvalidOperationException("No places are given out.");
            }
        }

        private static async Task ReservationsAsync(CancellationToken token)
        {
            foreach (string how in new[] { "ok", "error", "timeout", "canceled", "workspace", "crash" })
            {
                SharedTokenBudget shared = new SharedTokenBudget(1000000);
                using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                using (FakeAgent agent = Agent(async (n, t) =>
                {
                    CoreAssert.True(shared.ReservedTokens > 0, "nothing is reserved while the agent works");
                    if (how == "error") throw new SubjectException("no", 503, true);
                    if (how == "workspace") throw new WorkspaceUnavailableException("away");
                    if (how == "crash") throw new InvalidOperationException("bug");
                    if (how == "canceled") cts.Cancel();
                    if (how == "timeout" || how == "canceled") await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                    return "VERDICT: FAIL";
                }))
                {
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    PackEvaluationRequest r = new PackEvaluationRequest { Packs = new List<TaskPack> { Pack() }, TokenBudget = shared, TelemetrySink = sink, Settings = new RunSettings { Trials = 1, MaxRetries = 1, RetryBaseDelayMs = 0, AttemptTimeoutSeconds = how == "timeout" ? 1 : null } };
                    try
                    {
                        await new TaskPackEvaluator().EvaluatePacksAsync(r, agent, cts.Token).ConfigureAwait(false);
                        CoreAssert.True(how != "canceled" && how != "crash", how + " should have thrown");
                    }
                    catch (Exception ex) when ((ex is OperationCanceledException && how == "canceled") || (ex is InvalidOperationException && how == "crash"))
                    {
                    }
                    CoreAssert.Equal(0L, shared.ReservedTokens, how + ", reserved");
                    CoreAssert.Equal(how == "ok" ? 12L : 0L, shared.InputTokens + shared.OutputTokens, how + ", used");
                    TelemetryAssert.Tree(sink.Records());
                    List<AttemptTelemetry> attempts = TelemetryAssert.Final<AttemptTelemetry>(sink.Records());
                    CoreAssert.True(attempts.Count == (how == "error" ? 2 : 1) && attempts.All(a => (a.Status == TelemetryStatusEnum.Ok) == (how == "ok")), how + ", attempts " + String.Join(",", attempts.Select(a => a.Status)));
                }
            }
        }

        private sealed class SharingLimiter : IConcurrencyLimiter
        {
            public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
            {
                return Task.FromResult<IDisposable>(new ConcurrencyLease(() => { }, false));
            }
        }

        private static async Task NotExclusiveAsync(CancellationToken token)
        {
            foreach (LimiterScopeEnum scope in Enum.GetValues<LimiterScopeEnum>())
            {
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                await RunAsync("performance", sink, null, null, null, new SharingLimiter(), scope, token).ConfigureAwait(false);
                CoreAssert.Equal(1, Events(sink, TelemetryEventEnum.Warning).Count(e => e.Message!.StartsWith("The limiter could not keep other work off", StringComparison.Ordinal)), "alone, " + scope);
                CoreAssert.True(TelemetryAssert.Final<PerformanceSampleTelemetry>(sink.Records()) is { Count: > 0 } samples && samples.All(s => s.Exclusive == false), "samples, " + scope);

                sink = new MemoryTelemetrySink();
                EvaluationRequest r = Whole(new SharingLimiter(), scope, null);
                r.TelemetrySink = sink;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(report.Performance != null && report.Packs != null, "steps: " + String.Join("; ", report.Warnings));
                CoreAssert.Equal(1, Events(sink, TelemetryEventEnum.Warning).Count(e => e.Message!.StartsWith("The limiter could not keep other work off", StringComparison.Ordinal)), "as a step, " + scope);
            }
        }

        private static EvaluationRequest Whole(IConcurrencyLimiter limiter, LimiterScopeEnum scope, ITokenBudget? shared)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), "\"behavior\":{},\"performance\":{\"warmupIterations\":0,\"repetitions\":1,\"inputTokens\":[100],\"outputTokens\":50},\"packs\":{}");
            r.Performance = new PerformanceRequest { Subject = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), Seed = 7, Probes = new List<string> { PerformanceProbes.Latency } };
            r.Packs = new PackStepRequest { Packs = new List<TaskPack> { Pack() }, Subject = Agent() };
            r.Limiter = limiter;
            r.LimiterScope = scope;
            r.TokenBudget = shared;
            return r;
        }

        private static async Task RequestWaitAsync(CancellationToken token)
        {
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                IDisposable other = await limiter.AcquireAsync(new ConcurrencyRequest(), token).ConfigureAwait(false);
                Task<string?> run = RunAsync("packs", sink, null, null, null, limiter, LimiterScopeEnum.Request, token);
                await Task.Delay(300, token).ConfigureAwait(false);
                other.Dispose();
                CoreAssert.Equal(null, await run.ConfigureAwait(false), "stopped");
                List<AttemptTelemetry> attempts = TelemetryAssert.Final<AttemptTelemetry>(sink.Records());
                CoreAssert.True(attempts.Count == 4 && limiter.Asked.Count == 5 && limiter.Held == 0, "attempts " + attempts.Count + ", asked " + limiter.Asked.Count);
                CoreAssert.True(attempts.Count(a => a.LimiterWaitMs > 50) == 1 && attempts.All(a => a.LimiterWaitMs != null && a.RateLimitWaitMs != null), "waits " + String.Join(",", attempts.Select(a => a.LimiterWaitMs)));
            }
        }

        private static async Task RunWaitAsync(CancellationToken token)
        {
            foreach (string kind in _Kinds)
            {
                using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
                {
                    MemoryTelemetrySink sink = new MemoryTelemetrySink();
                    IDisposable other = await limiter.AcquireAsync(new ConcurrencyRequest(), token).ConfigureAwait(false);
                    Task<string?> run = RunAsync(kind, sink, null, null, null, limiter, LimiterScopeEnum.Run, token);
                    Stopwatch watch = Stopwatch.StartNew();
                    while (limiter.Asked.Count < 2 && watch.ElapsedMilliseconds < 20000) await Task.Delay(5, token).ConfigureAwait(false);
                    await Task.Delay(300, token).ConfigureAwait(false);
                    other.Dispose();
                    CoreAssert.Equal(null, await run.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false), kind + " stopped");
                    CoreAssert.True(limiter.Asked.Count == 2 && limiter.Held == 0, kind + " asked " + limiter.Asked.Count);
                    TelemetryPhaseEnum phase = kind == "evaluation" ? TelemetryPhaseEnum.Evaluate : kind == "packs" ? TelemetryPhaseEnum.Packs : TelemetryPhaseEnum.Performance;
                    PhaseTelemetry found = TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).Single(p => p.Phase == phase);
                    CoreAssert.True(found.QueuedMs >= 280, kind + " waited " + found.QueuedMs);
                }
            }
        }

        private static async Task StepsAsync(CancellationToken token)
        {
            foreach (LimiterScopeEnum scope in Enum.GetValues<LimiterScopeEnum>())
            {
                using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
                {
                    SharedTokenBudget shared = new SharedTokenBudget(10000000);
                    EvaluationRequest r = Whole(limiter, scope, shared);
                    r.Labels["team"] = "a";
                    EvaluationReport report = await RunFixture.RunAsync(r, token).WaitAsync(TimeSpan.FromSeconds(60), token).ConfigureAwait(false);
                    CoreAssert.True(report.Performance != null && report.Performance.Complete && report.Packs != null && report.Packs.Complete, "steps: " + String.Join("; ", report.Warnings));
                    if (scope == LimiterScopeEnum.Run) CoreAssert.Equal("Subject False,Performance True,Subject False", String.Join(",", limiter.Asked.Select(a => a.Purpose + " " + a.Exclusive)), "a lease for each step");
                    CoreAssert.True(limiter.Asked.All(a => a.Scope == scope && a.Labels["team"] == "a" && a.RunId == report.RunId) && limiter.Held == 0, "scope " + scope);
                    CoreAssert.Equal(report.Usage.InputTokens + report.Performance!.Usage.InputTokens + report.Packs!.InputTokens, shared.InputTokens, "shared budget");
                    CoreAssert.Equal(0L, shared.ReservedTokens, "reserved");
                }
            }
        }

        private static Task PauseAsync(CancellationToken token)
        {
            return PausedRunAsync((gate, shared) => new RunnerGatedLimiter(gate, shared, "r1"), token);
        }

        /// <summary>
        /// Pause and resume runs with one lease for each request and with one for the whole run.
        /// </summary>
        /// <param name="wrap">Makes the limiter of a run from its pause gate and the shared limiter. Not null.</param>
        /// <param name="token">Token.</param>
        /// <returns>Task.</returns>
        public static async Task PausedRunAsync(Func<RunnerPauseGate, IConcurrencyLimiter, IConcurrencyLimiter> wrap, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(wrap);
            foreach (LimiterScopeEnum scope in Enum.GetValues<LimiterScopeEnum>())
            {
                using (Runs.RecordingLimiter shared = new Runs.RecordingLimiter(1))
                {
                    RunnerPauseGate gate = new RunnerPauseGate();
                    int sent = 0;
                    TaskCompletionSource idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    RecordingSubject subject = new RecordingSubject(async (q, t) =>
                    {
                        if (Interlocked.Increment(ref sent) == 3) gate.Pause(() => idle.TrySetResult());
                        await Task.Delay(5, t).ConfigureAwait(false);
                        return RecordingSubject.Red();
                    });
                    EvaluationRequest r = RunFixture.Request(subject);
                    r.Variants = 5;
                    r.Concurrency = 3;
                    r.TrialTimeoutSeconds = 1;
                    r.RunId = "r1";
                    r.Limiter = wrap(gate, shared);
                    r.LimiterScope = scope;
                    // The judge takes its places itself, as the one of task packs does, and must not wait for the run's own lease.
                    using (RunnerLimitedSubject limited = new RunnerLimitedSubject(new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: pass" })), r.Limiter, RequestPurposeEnum.Judge))
                    using (SubjectJudge judge = new SubjectJudge(limited, null))
                    {
                        if (scope == LimiterScopeEnum.Run) r.Judge = judge;
                        WaffleEvaluator e = SuiteValidationTests.Evaluator();
                        e.Events.TrialStarted = x => gate.BeginTrial();
                        Task<EvaluationReport> run = e.RunAsync(r, new Ending(gate), token);
                        await idle.Task.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                        int before = Volatile.Read(ref sent);
                        // Longer than a trial may take.
                        await Task.Delay(1300, token).ConfigureAwait(false);
                        CoreAssert.True(before == Volatile.Read(ref sent) && before <= 5 && !run.IsCompleted && gate.Active == 0, scope + ": sent " + before + ", then " + sent);
                        CoreAssert.Equal(scope == LimiterScopeEnum.Run ? 1 : 0, shared.Held, scope + ", places while paused");
                        gate.Resume();
                        EvaluationReport report = await run.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                        CoreAssert.True(report.Complete && report.Cases.SelectMany(c => c.Trials).All(t => t.Status == TrialStatusEnum.Graded), scope + ": " + report.IncompleteReason);
                        CoreAssert.True(shared.Held == 0 && sent > before && shared.Asked.All(a => a.RunId == "r1" && a.Scope == scope), scope + ", after");
                        if (scope == LimiterScopeEnum.Run) CoreAssert.Equal(1, shared.Asked.Count, "leases");
                    }
                }
            }
        }

        private sealed class Ending : IProgress<EvaluationProgress>
        {
            private readonly RunnerPauseGate _Gate;

            internal Ending(RunnerPauseGate gate)
            {
                _Gate = gate;
            }

            public void Report(EvaluationProgress value)
            {
                _Gate.EndTrial();
            }
        }

        private sealed class AskedLease : IConcurrencyLimiter, IRunLease
        {
            internal List<ConcurrencyRequest> Entered { get; } = new List<ConcurrencyRequest>();

            internal int Leases { get; private set; } = 0;

            internal SemaphoreSlim Open { get; } = new SemaphoreSlim(0);

            public bool? Exclusive { get; } = true;

            public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
            {
                Leases++;
                return Task.FromResult<IDisposable>(this);
            }

            public async Task EnterAsync(ConcurrencyRequest request, CancellationToken token)
            {
                lock (Entered) Entered.Add(request);
                await Open.WaitAsync(token).ConfigureAwait(false);
                Open.Release();
            }

            public void Dispose()
            {
            }
        }

        private static async Task PauseEverywhereAsync(CancellationToken token)
        {
            foreach (string kind in _Kinds)
            {
                AskedLease lease = new AskedLease();
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                using (lease.Open)
                {
                    Task<string?> run = RunAsync(kind, sink, null, null, null, lease, LimiterScopeEnum.Run, token);
                    await Task.Delay(200, token).ConfigureAwait(false);
                    CoreAssert.True(!run.IsCompleted, kind + " did not wait");
                    lock (lease.Entered) CoreAssert.Equal(1, lease.Entered.Count, kind + " asked before the first request");
                    lease.Open.Release();
                    CoreAssert.Equal(null, await run.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false), kind + " stopped");
                    int expected = TelemetryAssert.Final<AttemptTelemetry>(sink.Records()).Count;
                    CoreAssert.True(lease.Leases == 1 && expected > 3 && lease.Entered.Count == expected && lease.Entered.All(q => q.Scope == LimiterScopeEnum.Request), kind + ": " + lease.Leases + " leases, " + lease.Entered.Count + " requests");

                    // A run that is held back can be canceled.
                    lease = new AskedLease();
                    using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        run = RunAsync(kind, null, null, null, null, lease, LimiterScopeEnum.Run, cts.Token);
                        await Task.Delay(50, token).ConfigureAwait(false);
                        cts.Cancel();
                        try
                        {
                            CoreAssert.True(await run.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false) != null, kind + " is complete");
                        }
                        catch (OperationCanceledException) when (kind == "packs")
                        {
                        }
                    }
                }
            }
        }

        private static async Task GatedLimiterAsync(CancellationToken token)
        {
            RunnerPauseGate gate = new RunnerPauseGate();
            foreach (bool? exclusive in new bool?[] { true, false, null })
            {
                foreach (string? id in new[] { "r1", null })
                {
                    FlagLimiter shared = new FlagLimiter(exclusive);
                    RunnerGatedLimiter limiter = new RunnerGatedLimiter(gate, shared, id);
                    Dictionary<string, string> labels = new Dictionary<string, string> { { "a", "b" } };
                    ConcurrencyRequest ask = new ConcurrencyRequest { Host = "h", Purpose = RequestPurposeEnum.Performance, RunId = "own", Exclusive = true, Labels = labels };
                    IDisposable one = await limiter.AcquireAsync(ask, token).ConfigureAwait(false);
                    CoreAssert.Equal(exclusive, (one as IConcurrencyLease)?.Exclusive, "exclusive of a request");
                    one.Dispose();
                    ask.Scope = LimiterScopeEnum.Run;
                    IDisposable run = await limiter.AcquireAsync(ask, token).ConfigureAwait(false);
                    CoreAssert.True(run is IRunLease, "a run lease can be held back");
                    CoreAssert.Equal(exclusive, ((IConcurrencyLease)run).Exclusive, "exclusive of a run");
                    CoreAssert.True(shared.Asked.Count == 2 && shared.Asked.All(q => q.Exclusive && q.Host == "h" && q.Purpose == RequestPurposeEnum.Performance && q.Labels["a"] == "b" && q.RunId == (id ?? "own")) && shared.Asked[1].Scope == LimiterScopeEnum.Run, "what was passed on");
                    (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "h" }, token).ConfigureAwait(false)).Dispose();
                    CoreAssert.Equal(2, shared.Asked.Count, "a request inside the lease took a second place");
                    run.Dispose();
                    run.Dispose();
                    CoreAssert.Equal(2, shared.Released, "released");
                    (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "h" }, token).ConfigureAwait(false)).Dispose();
                    CoreAssert.Equal(3, shared.Asked.Count, "after the lease");
                    await PackAssert.ThrowsAsync<ArgumentNullException>(() => ((IRunLease)run).EnterAsync(null!, token), "null request").ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<ArgumentNullException>(() => limiter.AcquireAsync(null!, token), "null request").ConfigureAwait(false);
                    using (RunnerLimitedSubject subject = new RunnerLimitedSubject(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), limiter, RequestPurposeEnum.Judge))
                        await subject.SendAsync(new SubjectRequest { Context = new RequestContext { RunId = "of the request", Labels = labels } }, token).ConfigureAwait(false);
                    CoreAssert.True(shared.Asked[3].Purpose == RequestPurposeEnum.Judge && shared.Asked[3].Labels["a"] == "b" && shared.Asked[3].RunId == (id ?? "of the request"), "what the judge asked for");
                }
            }
        }

        private sealed class FlagLimiter : IConcurrencyLimiter
        {
            private readonly bool? _Exclusive;

            internal List<ConcurrencyRequest> Asked { get; } = new List<ConcurrencyRequest>();

            internal int Released { get; private set; } = 0;

            internal FlagLimiter(bool? exclusive)
            {
                _Exclusive = exclusive;
            }

            public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
            {
                Asked.Add(request);
                return Task.FromResult<IDisposable>(new ConcurrencyLease(() => Released++, _Exclusive));
            }
        }
    }
}
