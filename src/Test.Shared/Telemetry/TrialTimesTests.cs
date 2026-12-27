namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Performance;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The time of a trial is divided into parts that add up, and waiting inside Waffle is never time of the model.
    /// </summary>
    public static class TrialTimesTests
    {
        private const string _Suite = "Telemetry-TrialTimes";

        /// <summary>
        /// Telemetry-TrialTimes.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Parts of the time of a trial", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Divided", "Waits, pauses, first output, generating and tools each get their own time", DividedAsync),
                new TestCaseDescriptor(_Suite, "NotStreamed", "A response that was not streamed is not divided, and the reason is given", NotStreamedAsync),
                new TestCaseDescriptor(_Suite, "Mixed", "Streamed and other responses of one trial are kept apart", MixedAsync),
                new TestCaseDescriptor(_Suite, "NoRequest", "A trial without a request has no time of the model", NoRequestAsync),
                new TestCaseDescriptor(_Suite, "HostRequests", "Requests that a host records without attempts count, those that never left do not", HostRequestsAsync),
                new TestCaseDescriptor(_Suite, "Judge", "Requests of the judge are part of grading only", JudgeAsync),
                new TestCaseDescriptor(_Suite, "CutShort", "Parts longer than the trial are cut, the pauses first", CutShortAsync),
                new TestCaseDescriptor(_Suite, "NoDuration", "A trial without a duration has no rest", NoDurationAsync),
                new TestCaseDescriptor(_Suite, "Crowded", "Trials that share one place state the wait as waiting, not as time of the model", CrowdedAsync),
                new TestCaseDescriptor(_Suite, "Pauses", "Pauses between attempts are not time of the model", PausesAsync),
                new TestCaseDescriptor(_Suite, "ToolRounds", "Rounds of tools count from the first call of the turn, although an agent program numbers its calls over the whole trial", ToolRoundsAsync)
            });
        }

        private static async Task<TrialTelemetry> TrialAsync(double? durationMs, Action<TelemetryScope<TrialTelemetry>> work)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                using (TelemetryScope<CaseTelemetry> c = recorder.Run.Begin(new CaseTelemetry { CaseId = "a#0" }))
                using (TelemetryScope<TrialTelemetry> trial = c.Begin(new TrialTelemetry { Trial = 1, DurationMs = durationMs }))
                {
                    work(trial);
                    trial.End();
                    c.End();
                }
                recorder.Run.End();
            }
            return TelemetryAssert.Final<TrialTelemetry>(sink.Records()).Single();
        }

        private static void Request(TelemetryScope parent, RequestPurposeEnum purpose, params AttemptTelemetry[] attempts)
        {
            using (TelemetryScope<RequestTelemetry> request = parent.Begin(new RequestTelemetry { Purpose = purpose }))
            {
                foreach (AttemptTelemetry a in attempts) request.Write(a);
                request.End();
            }
        }

        private static AttemptTelemetry Streamed(double first, double total)
        {
            return new AttemptTelemetry { DurationMs = total, TotalMs = total, FirstOutputMs = first, Streamed = true };
        }

        private static AttemptTelemetry Whole(double total)
        {
            AttemptTelemetry a = new AttemptTelemetry { DurationMs = total, TotalMs = total, Streamed = false };
            a.SetMissing(TelemetryMissingEnum.EndpointDidNotStream, "firstOutputMs");
            return a;
        }

        private static void Is(double? expected, double? actual, string what)
        {
            CoreAssert.True(expected == null ? actual == null : actual != null && Math.Abs(expected.Value - actual.Value) < 0.001, what + ": expected " + expected + ", was " + actual);
        }

        private static async Task DividedAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(1000, s =>
            {
                s.AddStage(TelemetryStageEnum.Queued, 100);
                s.AddStage(TelemetryStageEnum.Setup, 10);
                AttemptTelemetry failed = Streamed(20, 50);
                failed.LimiterWaitMs = 30;
                failed.RateLimitWaitMs = 5;
                failed.RetryDecision = TelemetryRetryEnum.Retried;
                failed.RetryDelayMs = 200;
                AttemptTelemetry good = Streamed(40, 100);
                good.LimiterWaitMs = 15;
                Request(s, RequestPurposeEnum.Subject, failed, good);
                s.Write(new ToolCallTelemetry { Name = "read", DurationMs = 25 });
                s.Write(new WorkspaceCommandTelemetry { Executable = "make", DurationMs = 24 });
                s.AddStage(TelemetryStageEnum.Grading, 60);
                s.AddStage(TelemetryStageEnum.Cleanup, 7);
            }).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(100, t.QueueMs, "queue");
            Is(10, t.SetupMs, "setup");
            Is(50, t.RequestWaitMs, "waiting before requests");
            Is(200, t.RetryWaitMs, "waiting between attempts");
            Is(60, t.FirstOutputWaitMs, "first output");
            Is(90, t.GeneratingMs, "generating");
            Is(0, t.ResponseMs, "not divided");
            Is(150, t.ModelMs, "model");
            Is(25, t.ToolMs, "tools");
            Is(24, t.WorkspaceMs, "commands");
            Is(60, t.GradingMs, "grading");
            Is(7, t.CleanupMs, "cleanup");
            Is(398, t.OtherMs, "rest");
        }

        private static async Task ToolRoundsAsync(CancellationToken token)
        {
            foreach (long first in new long[] { 0, 5 })
            {
                TurnTelemetry turn = new TurnTelemetry();
                await TrialAsync(1000, s =>
                {
                    using (TelemetryScope<TurnTelemetry> told = s.Begin(turn))
                    {
                        // Two calls in one round, then a second round.
                        foreach (long step in new long[] { first, first, first + 1 }) told.Write(new ToolCallTelemetry { Name = "read", Step = step, DurationMs = 1 });
                    }
                }).ConfigureAwait(false);
                CoreAssert.Equal((long?)2, turn.ToolSteps, "rounds from step " + first);
                CoreAssert.Equal((long?)3, turn.ToolCalls, "calls from step " + first);
            }
        }

        private static async Task NotStreamedAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(500, s => Request(s, RequestPurposeEnum.Subject, Whole(300))).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(300, t.ModelMs, "model");
            Is(300, t.ResponseMs, "not divided");
            Is(null, t.FirstOutputWaitMs, "first output");
            Is(null, t.GeneratingMs, "generating");
            CoreAssert.True(t.Missing!["firstOutputWaitMs"] == TelemetryMissingEnum.EndpointDidNotStream && t.Missing["generatingMs"] == TelemetryMissingEnum.EndpointDidNotStream, "reason");
        }

        private static async Task MixedAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(500, s => Request(s, RequestPurposeEnum.Subject, Whole(100), Streamed(500, 80))).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(100, t.ResponseMs, "not divided");
            Is(80, t.FirstOutputWaitMs, "a first output cannot come after the end");
            Is(0, t.GeneratingMs, "generating");
        }

        private static async Task NoRequestAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(5, s => { }).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(0, t.ModelMs, "model");
            Is(5, t.OtherMs, "rest");
            CoreAssert.Equal(TelemetryMissingEnum.NotApplicable, t.Missing!["generatingMs"], "reason");
        }

        private static async Task HostRequestsAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(500, s =>
            {
                s.Write(new RequestTelemetry { DurationMs = 40 });
                s.Write(new RequestTelemetry { DurationMs = 70, Status = TelemetryStatusEnum.Canceled });
                s.Write(new RequestTelemetry { DurationMs = 90, Status = TelemetryStatusEnum.Error, RefusedBy = RequestRefusals.Limiter });
            }).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(40, t.ModelMs, "model");
            CoreAssert.Equal(TelemetryMissingEnum.NotMeasuredBySubject, t.Missing!["firstOutputWaitMs"], "reason");
        }

        private static async Task JudgeAsync(CancellationToken token)
        {
            TrialTelemetry t = await TrialAsync(500, s =>
            {
                AttemptTelemetry judged = Streamed(10, 100);
                judged.LimiterWaitMs = 50;
                Request(s, RequestPurposeEnum.Judge, judged);
                s.AddStage(TelemetryStageEnum.Grading, 160);
            }).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(0, t.ModelMs, "model");
            Is(0, t.RequestWaitMs, "waiting");
            Is(160, t.GradingMs, "grading");
        }

        private static async Task CutShortAsync(CancellationToken token)
        {
            AttemptTelemetry Failed()
            {
                AttemptTelemetry a = Whole(60);
                a.RetryDecision = TelemetryRetryEnum.Retried;
                a.RetryDelayMs = 30000;
                a.LimiterWaitMs = 20;
                return a;
            }
            TrialTelemetry t = await TrialAsync(100, s => Request(s, RequestPurposeEnum.Subject, Failed())).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(20, t.RetryWaitMs, "pause");
            Is(20, t.RequestWaitMs, "waiting");
            Is(60, t.ModelMs, "model");
            Is(0, t.OtherMs, "rest");
            t = await TrialAsync(10, s =>
            {
                Request(s, RequestPurposeEnum.Subject, Failed(), Streamed(30, 90));
                foreach (TelemetryStageEnum stage in Enum.GetValues<TelemetryStageEnum>()) s.AddStage(stage, 40);
            }).ConfigureAwait(false);
            TelemetryAssert.Times(t);
            Is(10, t.QueueMs, "what is cut last");
        }

        private static async Task NoDurationAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                recorder.Run.Write(new TrialTelemetry { Trial = 1, ModelMs = 8 });
                recorder.Run.End();
            }
            TrialTelemetry t = TelemetryAssert.Final<TrialTelemetry>(sink.Records()).Single();
            Is(null, t.OtherMs, "rest");
            Is(8, t.ResponseMs, "not divided");
            CoreAssert.Equal(TelemetryMissingEnum.NotRecorded, t.Missing!["otherMs"], "reason");
        }

        private static async Task CrowdedAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            int answering = 0;
            using (RecordingSubject subject = new RecordingSubject(async (r, t) =>
            {
                Interlocked.Increment(ref answering);
                await Task.Delay(60, t).ConfigureAwait(false);
                return new SubjectResponse { Content = "red" };
            }))
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.Concurrency = 4;
                request.Limiter = new HostConcurrencyLimiter(1, 1);
                request.TelemetrySink = sink;
                await RunFixture.RunAsync(request, token).ConfigureAwait(false);
            }
            List<TrialTelemetry> trials = TelemetryAssert.Final<TrialTelemetry>(sink.Records());
            List<AttemptTelemetry> attempts = TelemetryAssert.Final<AttemptTelemetry>(sink.Records());
            CoreAssert.True(trials.Count >= 4 && answering == attempts.Count, "trials");
            foreach (TrialTelemetry t in trials)
            {
                TelemetryAssert.Times(t);
                List<AttemptTelemetry> mine = attempts.Where(a => a.CaseId == t.CaseId && a.Trial == t.Trial).ToList();
                Is(mine.Sum(a => a.DurationMs ?? 0), t.ModelMs, "model of " + t.CaseId);
                Is(mine.Sum(a => (a.LimiterWaitMs ?? 0) + (a.RateLimitWaitMs ?? 0)), t.RequestWaitMs, "waiting of " + t.CaseId);
            }
            // With one place and four trials at a time, most of them wait for at least one answer to another.
            CoreAssert.True(trials.Count(t => t.RequestWaitMs > 50) >= 2, "nobody waited: " + String.Join(", ", trials.Select(t => t.RequestWaitMs)));
            List<TurnTelemetry> turns = TelemetryAssert.Final<TurnTelemetry>(sink.Records());
            Is(attempts.Sum(a => a.DurationMs ?? 0), turns.Sum(t => t.ModelMs ?? 0), "model of the turns");
        }

        private static async Task PausesAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            int calls = 0;
            using (RecordingSubject subject = new RecordingSubject((r, t) =>
            {
                if (Interlocked.Increment(ref calls) == 1) throw new SubjectException("busy", 503, true, TimeSpan.FromMilliseconds(150));
                return Task.FromResult(new SubjectResponse { Content = "red" });
            }))
            {
                EvaluationRequest request = RunFixture.Request(subject);
                request.TelemetrySink = sink;
                await RunFixture.RunAsync(request, token).ConfigureAwait(false);
            }
            TrialTelemetry paused = TelemetryAssert.Final<TrialTelemetry>(sink.Records()).Single(t => t.Retries > 0);
            TelemetryAssert.Times(paused);
            Is(150, paused.RetryWaitMs, "pause");
            CoreAssert.True(paused.ModelMs < 100, "the pause counts as time of the model: " + paused.ModelMs);
        }
    }
}
