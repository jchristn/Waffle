namespace Test.Shared.Hosting
{
    using System;
    using System.Collections.Generic;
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
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// One lease for a whole run, and leases that say whether exclusive use was honored.
    /// </summary>
    public static class LimiterScopeTests
    {
        private const string _Suite = "LimiterScope";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Leases for whole runs", new List<TestCaseDescriptor>
            {
                Case("EvaluationAtOne", "A run with judge, retries and eight places finishes at a limit of 1 with one lease", EvaluationAtOneAsync),
                Case("PerformanceAtOne", "A measurement with simultaneous clients does too, with an exclusive lease", PerformanceAtOneAsync),
                Case("PacksAtOne", "A pack run does too", PacksAtOneAsync),
                Case("NobodyBetween", "Runs of every kind that share a limit of 1 do not mix", NobodyBetweenAsync),
                Case("RequestScopeMixes", "With a lease for each request they do", RequestScopeMixesAsync),
                Case("CancelWhileWaiting", "Canceling a run that waits for its lease sends nothing and leaks nothing", CancelWhileWaitingAsync),
                Case("TimeWhileWaiting", "Time limits end a run that waits for its lease", TimeWhileWaitingAsync),
                Case("ReleasedOnError", "An unexpected error gives the lease back", ReleasedOnErrorAsync),
                Case("NothingToRun", "A run with nothing to send does not ask for a lease", NothingToRunAsync),
                Case("ExclusiveHonored", "A measurement warns when the limiter could not keep the host free", ExclusiveHonoredAsync),
                Case("LeaseValues", "Leases say whether they are exclusive, and defaults and guards hold", LeaseValuesAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static async Task<T> Soon<T>(Task<T> task, CancellationToken token)
        {
            // A deadlock must fail the test, not hang it.
            return await task.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
        }

        private static EvaluationRequest Evaluation(ISubject subject, IConcurrencyLimiter limiter, LimiterScopeEnum scope)
        {
            EvaluationRequest r = RunFixture.Request(subject);
            r.Variants = 5;
            r.Concurrency = 8;
            r.Limiter = limiter;
            r.LimiterScope = scope;
            return r;
        }

        private static PerformanceRequest Measurement(ISubject subject, IConcurrencyLimiter limiter, LimiterScopeEnum scope)
        {
            return new PerformanceRequest
            {
                Subject = subject,
                Seed = 7,
                Probes = new List<string> { PerformanceProbes.ContextWindow, PerformanceProbes.Latency, PerformanceProbes.Concurrency },
                Settings = new RunSettings { WarmupIterations = 1, Repetitions = 2, RetryBaseDelayMs = 0, ConcurrencyLevels = new List<int> { 1, 4 } },
                Limiter = limiter,
                LimiterScope = scope
            };
        }

        private static PackEvaluationRequest Pack(IConcurrencyLimiter limiter, LimiterScopeEnum scope)
        {
            TaskPack pack = new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}").Valid();
            return new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 6, Concurrency = 3, MaxRetries = 2, RetryBaseDelayMs = 1 }, Limiter = limiter, LimiterScope = scope };
        }

        private static async Task EvaluationAtOneAsync(CancellationToken token)
        {
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                int n = 0;
                int wrong = 0;
                RecordingSubject s = new RecordingSubject(async (q, t) =>
                {
                    if (limiter.Held != 1) Interlocked.Increment(ref wrong);
                    await Task.Delay(1, t).ConfigureAwait(false);
                    if (Interlocked.Increment(ref n) % 4 == 1) throw new SubjectException("busy", 503, true);
                    return RecordingSubject.Red();
                });
                RecordingSubject judge = new RecordingSubject((q, t) =>
                {
                    if (limiter.Held != 1) Interlocked.Increment(ref wrong);
                    return Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red" });
                });
                EvaluationRequest r = Evaluation(s, limiter, LimiterScopeEnum.Run);
                r.Judge = new SubjectJudge(judge, new JudgeOptions());
                r.RunId = "whole";
                r.Labels["team"] = "a";
                EvaluationReport report = await Soon(RunFixture.RunAsync(r, token), token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && judge.Received.Count == 5 && s.Received.Count > 20, report.IncompleteReason + " " + s.Received.Count + " " + judge.Received.Count);
                CoreAssert.True(s.Peak("all") > 1, "the run keeps its own concurrency inside the lease");
                ConcurrencyRequest asked = limiter.Asked.Single();
                CoreAssert.True(asked.Scope == LimiterScopeEnum.Run && asked.Purpose == RequestPurposeEnum.Subject && asked.Host == "model.example:8443" && asked.RunId == "whole" && asked.Labels["team"] == "a" && !asked.Exclusive, "what was asked for");
                CoreAssert.True(wrong == 0 && limiter.Held == 0, wrong + " requests without the lease, held after: " + limiter.Held);
            }
        }

        private static async Task PerformanceAtOneAsync(CancellationToken token)
        {
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                int wrong = 0;
                MeasuredSubject s = new MeasuredSubject(async (n, q, t) =>
                {
                    if (limiter.Held != 1) Interlocked.Increment(ref wrong);
                    await Task.Delay(1, t).ConfigureAwait(false);
                    return MeasuredSubject.Reply(1, 2);
                });
                PerformanceResult r = await Soon(new PerformanceEvaluator().RunAsync(Measurement(s, limiter, LimiterScopeEnum.Run), null, token), token).ConfigureAwait(false);
                CoreAssert.True(r.Complete, String.Join("; ", r.IncompleteReasons));
                ConcurrencyRequest asked = limiter.Asked.Single();
                CoreAssert.True(asked.Exclusive && asked.Scope == LimiterScopeEnum.Run && asked.Purpose == RequestPurposeEnum.Performance && wrong == 0 && limiter.Held == 0, wrong + " without the lease");
            }
        }

        private static async Task PacksAtOneAsync(CancellationToken token)
        {
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                int wrong = 0;
                FakeAgent agent = new FakeAgent(async (q, call, t) =>
                {
                    if (limiter.Held != 1) Interlocked.Increment(ref wrong);
                    await Task.Delay(5, t).ConfigureAwait(false);
                    if (call == 2) throw new SubjectException("busy", 503, true);
                    await PackAssert.WriteAsync(q.Workspace!, "value.txt", "new\n").ConfigureAwait(false);
                    return "";
                });
                PackEvaluationRequest r = Pack(limiter, LimiterScopeEnum.Run);
                r.RunId = "packs-1";
                r.Labels = new Dictionary<string, string> { { "team", "b" } };
                PackEvaluation e = await Soon(new TaskPackEvaluator().EvaluatePacksAsync(r, agent, token), token).ConfigureAwait(false);
                CoreAssert.True(e.Complete && e.Packs[0].Passed == 6 && agent.Calls == 7 && agent.MostRunning > 1, e.StopReason + " " + agent.Calls);
                ConcurrencyRequest asked = limiter.Asked.Single();
                CoreAssert.True(asked.Scope == LimiterScopeEnum.Run && asked.RunId == "packs-1" && asked.Labels["team"] == "b" && wrong == 0 && limiter.Held == 0, wrong + " without the lease");

                r = Pack(limiter, LimiterScopeEnum.Request);
                r.RunId = "packs-2";
                r.Labels = new Dictionary<string, string> { { "team", "b" } };
                limiter.Asked.Clear();
                agent = new FakeAgent((q, c, t) => Task.FromResult(""));
                await Soon(new TaskPackEvaluator().EvaluatePacksAsync(r, agent, token), token).ConfigureAwait(false);
                CoreAssert.True(limiter.Asked.Count == 6 && limiter.Asked.All(a => a.Scope == LimiterScopeEnum.Request && a.RunId == "packs-2" && a.Labels["team"] == "b"), "one for each episode: " + limiter.Asked.Count);
            }
        }

        // Runs three kinds of work at once and returns the order in which their requests started, one letter each.
        private static async Task<string> TogetherAsync(LimiterScopeEnum scope, CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            List<char> order = new List<char>();
            Func<char, CancellationToken, Task> note = async (c, t) =>
            {
                lock (order) order.Add(c);
                await Task.Delay(3, t).ConfigureAwait(false);
            };
            List<Task> runs = new List<Task>();
            foreach (char c in "AB")
            {
                RecordingSubject s = new RecordingSubject(async (q, t) =>
                {
                    await note(c, t).ConfigureAwait(false);
                    return RecordingSubject.Red();
                });
                runs.Add(RunFixture.RunAsync(Evaluation(s, limiter, scope), token));
            }
            MeasuredSubject m = new MeasuredSubject(async (n, q, t) =>
            {
                await note('P', t).ConfigureAwait(false);
                return MeasuredSubject.Reply(1, 2);
            });
            runs.Add(new PerformanceEvaluator().RunAsync(Measurement(m, limiter, scope), null, token));
            FakeAgent agent = new FakeAgent(async (q, c, t) =>
            {
                await note('K', t).ConfigureAwait(false);
                return "";
            });
            runs.Add(new TaskPackEvaluator().EvaluatePacksAsync(Pack(limiter, scope), agent, token));
            await Task.WhenAll(runs).WaitAsync(TimeSpan.FromSeconds(60), token).ConfigureAwait(false);
            CoreAssert.True(limiter.Active == 0 && limiter.Waiting == 0, "leases left");
            return new string(order.ToArray());
        }

        private static int Blocks(string order)
        {
            int blocks = 1;
            for (int i = 1; i < order.Length; i++) if (order[i] != order[i - 1]) blocks++;
            return blocks;
        }

        private static async Task NobodyBetweenAsync(CancellationToken token)
        {
            for (int i = 0; i < 5; i++)
            {
                string order = await TogetherAsync(LimiterScopeEnum.Run, token).ConfigureAwait(false);
                CoreAssert.True(order.Distinct().Count() == 4 && Blocks(order) == 4, "a run was interrupted: " + order);
            }
        }

        private static async Task RequestScopeMixesAsync(CancellationToken token)
        {
            string order = await TogetherAsync(LimiterScopeEnum.Request, token).ConfigureAwait(false);
            CoreAssert.True(order.Distinct().Count() == 4 && Blocks(order) > 4, "requests should take turns: " + order);
        }

        private static async Task CancelWhileWaitingAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            RecordingSubject s = new RecordingSubject();
            MeasuredSubject m = new MeasuredSubject(n => MeasuredSubject.Reply(1, 2));
            FakeAgent agent = new FakeAgent((q, c, t) => Task.FromResult(""));
            using (IDisposable held = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "other" }, token).ConfigureAwait(false))
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<EvaluationReport> one = RunFixture.RunAsync(Evaluation(s, limiter, LimiterScopeEnum.Run), cts.Token);
                Task<PerformanceResult> two = new PerformanceEvaluator().RunAsync(Measurement(m, limiter, LimiterScopeEnum.Run), null, cts.Token);
                Task<PackEvaluation> three = new TaskPackEvaluator().EvaluatePacksAsync(Pack(limiter, LimiterScopeEnum.Run), agent, cts.Token);
                for (int i = 0; i < 1000 && limiter.Waiting < 3; i++) await Task.Delay(5, token).ConfigureAwait(false);
                CoreAssert.Equal(3, limiter.Waiting, "all wait");
                await cts.CancelAsync().ConfigureAwait(false);
                EvaluationReport r = await Soon(one, token).ConfigureAwait(false);
                CoreAssert.True(!r.Complete && r.IncompleteReason!.StartsWith("canceled", StringComparison.Ordinal), r.IncompleteReason ?? "");
                PerformanceResult p = await Soon(two, token).ConfigureAwait(false);
                CoreAssert.True(!p.Complete && p.IncompleteReasons.Contains("canceled"), String.Join("; ", p.IncompleteReasons));
                bool thrown = false;
                try
                {
                    await Soon(three, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    thrown = true;
                }
                CoreAssert.True(thrown, "packs throw when canceled");
            }
            CoreAssert.True(s.Received.Count == 0 && m.Requests.Count == 0 && m.Discoveries == 0 && agent.Calls == 0 && limiter.Active == 0 && limiter.Waiting == 0, "something was sent or leaked");
        }

        private static async Task TimeWhileWaitingAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            using (IDisposable held = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "other" }, token).ConfigureAwait(false))
            {
                EvaluationRequest r = Evaluation(new RecordingSubject(), limiter, LimiterScopeEnum.Run);
                r.StepTimeoutSeconds = 1;
                EvaluationReport report = await Soon(RunFixture.RunAsync(r, token), token).ConfigureAwait(false);
                CoreAssert.True(!report.Complete && report.IncompleteReason!.Contains("time limit of 1 seconds", StringComparison.Ordinal), report.IncompleteReason ?? "");

                PerformanceRequest p = Measurement(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), limiter, LimiterScopeEnum.Run);
                p.Settings!.StepTimeoutSeconds = 1;
                PerformanceResult result = await Soon(new PerformanceEvaluator().RunAsync(p, null, token), token).ConfigureAwait(false);
                CoreAssert.True(!result.Complete && result.IncompleteReasons[0].StartsWith("stepTimeoutSeconds", StringComparison.Ordinal), String.Join("; ", result.IncompleteReasons));

                PackEvaluationRequest k = Pack(limiter, LimiterScopeEnum.Run);
                k.Settings!.StepTimeoutSeconds = 1;
                PackEvaluation e = await Soon(new TaskPackEvaluator().EvaluatePacksAsync(k, new FakeAgent((q, c, t) => Task.FromResult("")), token), token).ConfigureAwait(false);
                CoreAssert.True(!e.Complete && e.StopReason!.Contains("1 seconds", StringComparison.Ordinal), e.StopReason ?? "");
            }
            CoreAssert.True(limiter.Active == 0 && limiter.Waiting == 0, "leaked");
        }

        private static async Task ReleasedOnErrorAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            Func<Task>[] runs =
            {
                () => RunFixture.RunAsync(Evaluation(new RecordingSubject((q, t) => throw new InvalidOperationException("bug")), limiter, LimiterScopeEnum.Run), token),
                () => new PerformanceEvaluator().RunAsync(Measurement(new MeasuredSubject(n => throw new InvalidOperationException("bug")), limiter, LimiterScopeEnum.Run), null, token),
                () => new TaskPackEvaluator().EvaluatePacksAsync(Pack(limiter, LimiterScopeEnum.Run), new FakeAgent((q, c, t) => throw new InvalidOperationException("bug")), token)
            };
            foreach (Func<Task> run in runs)
            {
                bool thrown = false;
                try
                {
                    await run().WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                }
                catch (InvalidOperationException)
                {
                    thrown = true;
                }
                CoreAssert.True(thrown && limiter.Active == 0, "active: " + limiter.Active);
            }
        }

        private static async Task NothingToRunAsync(CancellationToken token)
        {
            using (Runs.RecordingLimiter limiter = new Runs.RecordingLimiter(1))
            {
                MemoryJournal journal = new MemoryJournal();
                EvaluationRequest r = Evaluation(new RecordingSubject(), limiter, LimiterScopeEnum.Run);
                r.Journal = journal;
                await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.Equal(1, limiter.Asked.Count, "first run");
                EvaluationReport report = await Core.SuiteValidationTests.Evaluator().ResumeAsync(Evaluation(new RecordingSubject(), limiter, LimiterScopeEnum.Run), journal, null, token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && limiter.Asked.Count == 1, "a finished run asked again");
                PackEvaluationRequest none = Pack(limiter, LimiterScopeEnum.Run);
                none.Settings!.Enabled = false;
                await new TaskPackEvaluator().EvaluatePacksAsync(none, new FakeAgent((q, c, t) => Task.FromResult("")), token).ConfigureAwait(false);
                CoreAssert.Equal(1, limiter.Asked.Count, "a pack run without tasks asked");
            }
        }

        private sealed class HonestLimiter : IConcurrencyLimiter
        {
            private readonly Func<IDisposable> _Lease;

            internal HonestLimiter(Func<IDisposable> lease)
            {
                _Lease = lease;
            }

            public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
            {
                return Task.FromResult(_Lease());
            }
        }

        private static async Task ExclusiveHonoredAsync(CancellationToken token)
        {
            Dictionary<IConcurrencyLimiter, bool> warns = new Dictionary<IConcurrencyLimiter, bool>
            {
                { new HonestLimiter(() => new ConcurrencyLease(() => { }, false)), true },
                { new HonestLimiter(() => new ConcurrencyLease(() => { }, true)), false },
                { new HonestLimiter(() => new ConcurrencyLease(() => { })), false },
                { new HonestLimiter(() => new CancellationTokenSource()), false },
                { new HostConcurrencyLimiter(2, 2), false }
            };
            foreach (LimiterScopeEnum scope in new[] { LimiterScopeEnum.Request, LimiterScopeEnum.Run })
            {
                foreach (KeyValuePair<IConcurrencyLimiter, bool> c in warns)
                {
                    PerformanceResult r = await new PerformanceEvaluator().RunAsync(Measurement(new MeasuredSubject(n => MeasuredSubject.Reply(1, 2)), c.Key, scope), null, token).ConfigureAwait(false);
                    CoreAssert.Equal(c.Value ? 1 : 0, r.Warnings.Count(w => w.Contains("other work", StringComparison.Ordinal)), scope + ": " + String.Join("; ", r.Warnings));
                }
            }
        }

        private static async Task LeaseValuesAsync(CancellationToken token)
        {
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(4, 4);
            using (IDisposable shared = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "a" }, token).ConfigureAwait(false))
            using (IDisposable alone = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "b", Exclusive = true }, token).ConfigureAwait(false))
            {
                CoreAssert.True(((IConcurrencyLease)shared).Exclusive == false && ((IConcurrencyLease)alone).Exclusive == true, "built-in limiter");
            }
            using (ConcurrencyLease unknown = new ConcurrencyLease(() => { })) CoreAssert.True(unknown.Exclusive == null, "unknown by default");
            CoreAssert.True(new EvaluationRequest().LimiterScope == LimiterScopeEnum.Request && new PerformanceRequest().LimiterScope == LimiterScopeEnum.Request
                && new PackEvaluationRequest().LimiterScope == LimiterScopeEnum.Request && new ConcurrencyRequest().Scope == LimiterScopeEnum.Request, "defaults");
            LimiterScopeEnum bad = (LimiterScopeEnum)7;
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new EvaluationRequest { LimiterScope = bad }, "evaluation");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PerformanceRequest { LimiterScope = bad }, "performance");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new PackEvaluationRequest { LimiterScope = bad }, "packs");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new ConcurrencyRequest { Scope = bad }, "request");
            CoreAssert.Throws<ArgumentNullException>(() => new PackEvaluationRequest { Labels = null! }, "labels");
        }
    }
}
