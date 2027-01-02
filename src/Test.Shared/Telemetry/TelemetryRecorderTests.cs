namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Telemetry;

    /// <summary>
    /// The recorder builds a complete, ordered tree with stable ids, adds up totals and honors levels and retention.
    /// </summary>
    public static class TelemetryRecorderTests
    {
        private const string _Suite = "Telemetry-Recorder";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Tree", "A run with every kind of record is a complete tree", TreeAsync),
                new TestCaseDescriptor(_Suite, "StableIds", "The same work gets the same ids in every run", StableIdsAsync),
                new TestCaseDescriptor(_Suite, "Totals", "Totals of runs, trials, turns and requests match the records below", TotalsAsync),
                new TestCaseDescriptor(_Suite, "Concurrency", "Hundreds of trials at once stay in order with their parents", ConcurrencyAsync),
                new TestCaseDescriptor(_Suite, "Retention", "By default only failed trials keep their content", RetentionAsync),
                new TestCaseDescriptor(_Suite, "ContentSwitch", "Content off leaves sizes and hashes at every level", ContentSwitchAsync),
                new TestCaseDescriptor(_Suite, "Endpoint", "Endpoint hosts are removed on request", EndpointAsync),
                new TestCaseDescriptor(_Suite, "HeldOrder", "A turn that waits for the outcome of its trial still comes before its session", HeldOrderAsync),
                new TestCaseDescriptor(_Suite, "Votes", "Votes land below their check with agreement", VotesAsync),
                new TestCaseDescriptor(_Suite, "Retries", "A repeated attempt has its error, delay and event", RetriesAsync),
                new TestCaseDescriptor(_Suite, "Body", "A request body is stored once", BodyAsync),
                new TestCaseDescriptor(_Suite, "Canceled", "Work an exception passes through is canceled, timed out or an error", CanceledAsync),
                new TestCaseDescriptor(_Suite, "UngradedCheck", "Checks without a result are not lost", UngradedCheckAsync),
                new TestCaseDescriptor(_Suite, "Misplaced", "A record in the wrong place adds a warning and is kept", MisplacedAsync),
                new TestCaseDescriptor(_Suite, "Late", "Work that begins after its parent ended goes to the next open parent", LateAsync),
                new TestCaseDescriptor(_Suite, "Detached", "Without a recorder every call is accepted and does nothing", DetachedAsync),
                new TestCaseDescriptor(_Suite, "NoSink", "Without a sink nothing is stored and nothing is lost", NoSinkAsync),
                new TestCaseDescriptor(_Suite, "Parts", "A resumed run does not reuse ids", PartsAsync),
                new TestCaseDescriptor(_Suite, "Duplicates", "The same case twice gets two ids", DuplicatesAsync),
                new TestCaseDescriptor(_Suite, "Performance", "A performance sample is counted once, with or without attempts below it", PerformanceAsync),
                new TestCaseDescriptor(_Suite, "Clock", "Offsets follow the given clock", ClockAsync),
                new TestCaseDescriptor(_Suite, "BadInput", "Null and unknown arguments are refused", BadInputAsync)
            };
            foreach (TelemetryLevelEnum level in Enum.GetValues<TelemetryLevelEnum>())
                cases.Add(new TestCaseDescriptor(_Suite, "Level" + level, "Level " + level + " has its records and keeps the tree", ct => LevelAsync(level)));
            return new TestSuiteDescriptor(_Suite, "Telemetry recorder", cases);
        }

        private static async Task<List<TelemetryRecord>> PlayAsync(TelemetryOptions? options = null, int cases = 2, int trials = 2)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            TelemetryStatus status = await TelemetryScript.RunAsync(options, sink, cases, trials).ConfigureAwait(false);
            CoreAssert.True(status.TelemetryComplete && status.Warnings.Count == 0, "not complete: " + String.Join("; ", status.Warnings));
            CoreAssert.True(sink.Completed, "the sink was not completed");
            List<TelemetryRecord> records = sink.Records();
            CoreAssert.Equal(status.Recorded, (long)records.Count, "records delivered");
            TelemetryAssert.Tree(records);
            return records;
        }

        private static async Task TreeAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full }).ConfigureAwait(false);
            foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>()) CoreAssert.True(records.Any(r => r.Kind == kind), "no " + kind + " record");
            CoreAssert.True(records[0] is RunTelemetry && records[0].Status == TelemetryStatusEnum.Running, "the run does not come first");
            CoreAssert.True(records[records.Count - 1] is RunTelemetry last && last.Status == TelemetryStatusEnum.Ok, "the run does not come last");
            CoreAssert.True(((RunTelemetry)records[0]).RequestedModel == "model-a", "the first run record does not say what is run");
            for (int i = 0; i < records.Count; i++) CoreAssert.Equal((long)i + 1, records[i].Sequence, "sequence");
            foreach (TelemetryRecord r in records.Where(r => r.Kind == TelemetryRecordKindEnum.Attempt))
                CoreAssert.True(r.CaseId != null && r.Trial != null, r.Id + " does not know its case and trial");
            foreach (AttemptTelemetry a in TelemetryAssert.Final<AttemptTelemetry>(records))
                CoreAssert.True(!records.OfType<RequestTelemetry>().Any(r => r.Id == a.ParentId && r.OffsetMs > a.OffsetMs), a.Id + " starts before its request");
        }

        private static async Task StableIdsAsync(CancellationToken token)
        {
            TelemetryOptions full = new TelemetryOptions { Level = TelemetryLevelEnum.Full };
            List<string> a = (await PlayAsync(full, 3, 3).ConfigureAwait(false)).Select(r => r.Id).Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList();
            List<string> b = (await PlayAsync(full, 3, 3).ConfigureAwait(false)).Select(r => r.Id).Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList();
            CoreAssert.True(a.SequenceEqual(b), "ids differ: " + String.Join(", ", a.Except(b).Concat(b.Except(a)).Take(5)));
            foreach (string id in new string[] { "phase:evaluate", "case:output.json.basic#0/t2/s0/u0/r1/a2", "case:output.json.basic#0/t2/check:polite/v1/r1/a1", "case:output.json.basic#0/t1/s0/u0/harness1/e0", "score:output" })
                CoreAssert.True(id.Contains("t2/s0/u0/r1/a2", StringComparison.Ordinal) ? !a.Contains(id) : a.Contains(id), "id " + id);
        }

        private static async Task TotalsAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 10 } }).ConfigureAwait(false);
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(records).Single();
            CoreAssert.Equal(2L, run.Cases, "cases");
            CoreAssert.Equal(4L, run.Trials, "trials");
            CoreAssert.Equal(2L, run.TrialsPassed, "passed");
            CoreAssert.Equal(2L, run.TrialsFailed, "failed");
            CoreAssert.Equal(0L, run.TrialsErrored, "errors");
            CoreAssert.Equal(4L, run.Turns, "turns");
            CoreAssert.Equal(8L, run.Requests, "requests");
            CoreAssert.Equal(12L, run.JudgeRequests, "judge requests");
            CoreAssert.Equal(23L, run.Attempts, "attempts, with one retry in each first trial and the performance sample");
            CoreAssert.Equal(2L, run.Retries, "retries");
            CoreAssert.Equal(8L, run.ToolCalls, "tool calls");
            CoreAssert.Equal(8L, run.Checks, "checks");
            CoreAssert.Equal(2L, run.ChecksFailed, "failed checks");
            CoreAssert.Equal(12L, run.JudgeVotes, "votes");
            CoreAssert.Equal(800L + 100L, run.InputTokens, "input tokens of the subject, with the performance sample");
            CoreAssert.Equal(1200L, run.JudgeInputTokens, "input tokens of the judge");
            CoreAssert.Equal(run.InputTokens * 1m / 1000000 + run.OutputTokens * 10m / 1000000, run.CostUsd, "cost");
            CoreAssert.True(run.PeakConcurrency >= 1 && run.PeakConcurrency <= 20, "peak concurrency " + run.PeakConcurrency);
            CoreAssert.Equal("model-a-1", run.ServedModel, "served model");

            TrialTelemetry trial = TelemetryAssert.Final<TrialTelemetry>(records).First(t => t.Trial == 1);
            CoreAssert.Equal(3L, trial.Attempts, "attempts of a trial, without the judge");
            CoreAssert.Equal(1L, trial.Retries, "retries of a trial");
            CoreAssert.Equal(200L, trial.InputTokens, "input tokens of a trial");
            CoreAssert.Equal(0L, trial.ContextGrowthTokens, "context growth");
            CoreAssert.Equal(4.0, trial.ToolMs, "tool time");
            CoreAssert.Equal(4.0, trial.WorkspaceMs, "workspace time");
            CoreAssert.True(trial.QueueMs != null && trial.GradingMs > 0, "stages were not timed");
            CoreAssert.Equal(TelemetryMissingEnum.NotRecorded, trial.Missing!["setupMs"], "reason for the setup time");
            TurnTelemetry turn = TelemetryAssert.Final<TurnTelemetry>(records).First();
            CoreAssert.Equal(2L, turn.ToolSteps, "tool steps");
            CoreAssert.Equal(2L, turn.ToolCalls, "tool calls of a turn");
            List<long?> repeated = TelemetryAssert.Final<ToolCallTelemetry>(records).Where(t => t.ParentId == turn.Id).Select(t => t.RepeatedCalls).ToList();
            CoreAssert.True(repeated.SequenceEqual(new long?[] { 0, 1 }), "repeated calls: " + String.Join(",", repeated));
            RequestTelemetry request = TelemetryAssert.Final<RequestTelemetry>(records).First(r => r.Purpose == RequestPurposeEnum.Subject);
            CoreAssert.True(request.FinishReason == "stop" && request.ServedModel == "model-a-1" && request.TotalTokens == 120, "the request does not have the totals of its attempts");
            AttemptTelemetry attempt = TelemetryAssert.Final<AttemptTelemetry>(records).First(a => a.ErrorClass == null);
            CoreAssert.Equal(200.0, attempt.OutputTokensPerSecond, "20 tokens in 100 ms");
            CoreAssert.True(Math.Abs(attempt.EndToEndTokensPerSecond!.Value - 20 / 0.110) < 0.001, "end to end rate");
            CoreAssert.Equal(TelemetryMissingEnum.NotReportedByProvider, attempt.Missing!["reasoningTokens"], "reason for reasoning tokens");
        }

        private static async Task ConcurrencyAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(null, 100, 5).ConfigureAwait(false);
            CoreAssert.Equal(500, TelemetryAssert.Final<TrialTelemetry>(records).Count, "trials");
            CoreAssert.Equal(100, TelemetryAssert.Final<CaseTelemetry>(records).Count, "cases ended by their last trial");
            CoreAssert.Equal(records.Count(r => r.Status != TelemetryStatusEnum.Running), records.Where(r => r.Status != TelemetryStatusEnum.Running).Select(r => r.Id).Distinct().Count(), "distinct ids");
            foreach (TelemetryRecord r in records.Where(r => r.CaseId != null && r.Kind != TelemetryRecordKindEnum.Case))
                CoreAssert.True(r.Id.StartsWith("case:" + r.CaseId + "/t" + r.Trial, StringComparison.Ordinal), r.Id + " belongs to " + r.CaseId + " trial " + r.Trial);
        }

        private static async Task RetentionAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync().ConfigureAwait(false);
            foreach (TurnTelemetry t in TelemetryAssert.Final<TurnTelemetry>(records))
            {
                if (t.Trial == 2) CoreAssert.Equal("note", t.FinalText, "answer of a failed trial");
                else CoreAssert.True(t.FinalText == null && t.Missing!["finalText"] == TelemetryMissingEnum.NotRetained, "a passed trial kept its answer");
                CoreAssert.Equal(4L, t.Content!["finalText"].Bytes, "size of the answer");
            }
            foreach (AttemptTelemetry a in TelemetryAssert.Final<AttemptTelemetry>(records)) CoreAssert.True(a.ResponseBody == null && a.Missing!["responseBody"] == TelemetryMissingEnum.CaptureLevel, "a body was kept at the standard level");
            records = await PlayAsync(new TelemetryOptions { Transcripts = TranscriptRetentionEnum.All }).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<TurnTelemetry>(records).All(t => t.FinalText == "note"), "All did not keep every answer");
            records = await PlayAsync(new TelemetryOptions { Transcripts = TranscriptRetentionEnum.None }).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<TurnTelemetry>(records).All(t => t.FinalText == null), "None kept an answer");
            records = await PlayAsync(new TelemetryOptions { CaptureContent = true }).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<AttemptTelemetry>(records).All(a => a.ResponseBody != null), "content on did not keep the bodies");
        }

        private static async Task LevelAsync(TelemetryLevelEnum level)
        {
            List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Level = level }).ConfigureAwait(false);
            foreach (TelemetryRecordKindEnum kind in Enum.GetValues<TelemetryRecordKindEnum>())
            {
                bool wanted = TelemetryCatalog.Kind(kind).Level <= level;
                CoreAssert.Equal(wanted, records.Any(r => r.Kind == kind), level + " has " + kind);
            }
            foreach (TelemetryRecord r in records)
                foreach (TelemetryField f in TelemetryCatalog.Fields(r.Kind))
                    if (f.Level > level) CoreAssert.True(TelemetryAccess.Get(r, f.Name) == null, r.Kind + "." + f.Name + " is above " + level);
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(records).Single();
            CoreAssert.True(run.Attempts == 23 && run.ToolCalls == 8 && run.JudgeVotes == 12, "the totals depend on the level");
            if (level == TelemetryLevelEnum.Full) CoreAssert.True(TelemetryAssert.Final<AttemptTelemetry>(records).All(a => a.ResponseBody != null && a.Parts != null), "bodies or stream timing are absent at the full level");
        }

        private static async Task ContentSwitchAsync(CancellationToken token)
        {
            foreach (TelemetryLevelEnum level in Enum.GetValues<TelemetryLevelEnum>())
            {
                List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Level = level, CaptureContent = false }).ConfigureAwait(false);
                foreach (TelemetryRecord r in records)
                    foreach (TelemetryField f in TelemetryCatalog.Fields(r.Kind).Where(f => f.Sensitivity == TelemetrySensitivityEnum.Content))
                        CoreAssert.True(TelemetryAccess.Get(r, f.Name) == null, r.Kind + "." + f.Name + " was kept at " + level);
                if (level == TelemetryLevelEnum.Summary) continue;
                AttemptTelemetry a = TelemetryAssert.Final<AttemptTelemetry>(records).First();
                CoreAssert.Equal(64, a.Content!["responseBody"].Sha256.Length, "hash");
                CoreAssert.Equal(TelemetryMissingEnum.CaptureDisabled, a.Missing!["responseBody"], "reason");
                CoreAssert.True(a.ResponseBytes == 17 && a.FirstOutputMs == 9, "measurements were lost");
            }
            CoreAssert.True(!new TelemetryOptions { Level = TelemetryLevelEnum.Full, CaptureContent = false }.WantsBodies && new TelemetryOptions { Level = TelemetryLevelEnum.Full }.WantsBodies && !new TelemetryOptions().WantsBodies, "WantsBodies");
        }

        private static async Task EndpointAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full, RedactEndpoint = true }).ConfigureAwait(false);
            CoreAssert.True(!records.Any(r => TelemetryJson.ToText(r).Contains("endpoint.test", StringComparison.Ordinal)), "the endpoint is in the trace");
            CoreAssert.Equal(TelemetryMissingEnum.Redacted, TelemetryAssert.Final<RunTelemetry>(records).Single().Missing!["endpointHost"], "reason");
            records = await PlayAsync().ConfigureAwait(false);
            CoreAssert.Equal("endpoint.test:8000", TelemetryAssert.Final<AttemptTelemetry>(records).First().EndpointHost, "endpoint");
        }

        private static async Task HeldOrderAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                TelemetryScope<CaseTelemetry> c = recorder.Run.Begin(new CaseTelemetry { CaseId = "c" });
                foreach (TelemetryStatusEnum end in new TelemetryStatusEnum[] { TelemetryStatusEnum.Ok, TelemetryStatusEnum.Failed })
                {
                    using (TelemetryScope<TrialTelemetry> t = c.Begin(new TrialTelemetry { Trial = end == TelemetryStatusEnum.Ok ? 1 : 2 }))
                    {
                        using (TelemetryScope<SessionTelemetry> s = t.Begin(new SessionTelemetry { Index = 0 }))
                        {
                            using (TelemetryScope<TurnTelemetry> u = s.Begin(CaseMapper.Turn("question", 0)))
                            {
                                u.Event(TelemetryEventEnum.Pause, null);
                                u.End();
                            }
                            s.End();
                        }
                        t.End(end);
                    }
                }
                c.End();
                recorder.Run.End();
            }
            TelemetryAssert.Tree(sink.Records());
            CoreAssert.True(TelemetryAssert.Final<TurnTelemetry>(sink.Records()).Single(t => t.Trial == 2).UserText == "question", "the failed trial lost its text");
        }

        private static async Task VotesAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync().ConfigureAwait(false);
            foreach (JudgeVoteTelemetry v in TelemetryAssert.Final<JudgeVoteTelemetry>(records))
            {
                CoreAssert.True(v.ParentId!.EndsWith("/check:polite", StringComparison.Ordinal), v.Id + " is below " + v.ParentId);
                CoreAssert.Equal(v.Passed, v.AgreesWithResult, "agreement with a passed check");
                CoreAssert.Equal(1L, v.Attempts, "requests of a vote");
            }
            foreach (CheckTelemetry c in TelemetryAssert.Final<CheckTelemetry>(records))
            {
                bool judged = c.CheckId == "polite";
                CoreAssert.Equal(judged ? 3L : 0L, c.Votes, "votes of " + c.CheckId);
                CoreAssert.True(judged ? Math.Abs(c.Agreement!.Value - 2.0 / 3) < 1e-9 : c.Agreement == null, "agreement " + c.Agreement);
                CoreAssert.True(c.ChecksInCall == 2 && c.DurationMs > 0, "the grader call was not timed");
                CoreAssert.Equal(judged || c.Trial == 1 ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Failed, c.Status, "status");
                if (!judged && c.Trial == 2) CoreAssert.True(c.Expected == "yes" && c.Observed == "note" && c.MatchedPositions!.Single().Length == 4 && c.Definition!.Contains("expectedText", StringComparison.Ordinal), "details of a failed check");
            }
        }

        private static async Task RetriesAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(null, 1, 1).ConfigureAwait(false);
            AttemptTelemetry a = TelemetryAssert.Final<AttemptTelemetry>(records).Single(x => x.ErrorClass != null);
            CoreAssert.True(a.Status == TelemetryStatusEnum.Error && a.RetryDecision == TelemetryRetryEnum.Retried && a.RetryDelayMs == 20 && a.RetryAfterMs == 20 && a.Transient == true && a.Error == "busy", "details of the failed attempt");
            CoreAssert.Equal(TelemetryMissingEnum.NoResponse, a.Missing!["inputTokens"], "reason for tokens");
            EventTelemetry e = TelemetryAssert.Final<EventTelemetry>(records).Single(x => x.EventType == TelemetryEventEnum.Retry);
            CoreAssert.True(e.ParentId == a.ParentId && e.DelayMs == 20 && e.Message == "busy", "the retry event");
            CoreAssert.Equal(2L, TelemetryAssert.Final<AttemptTelemetry>(records).Single(x => x.ParentId == a.ParentId && x.Id != a.Id).Number, "number of the second attempt");
        }

        private static async Task BodyAsync(CancellationToken token)
        {
            List<TelemetryRecord> records = await PlayAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full }, 1, 1).ConfigureAwait(false);
            CoreAssert.True(TelemetryAssert.Final<RequestTelemetry>(records).All(r => r.RequestBody == "{\"ask\":\"note\"}"), "a request has no body");
            CoreAssert.True(TelemetryAssert.Final<AttemptTelemetry>(records).All(a => a.RequestBody == null && a.Missing!["requestBody"] == TelemetryMissingEnum.OnRequest), "an attempt repeats the body");

            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full }, sink))
            {
                using (TelemetryScope<RequestTelemetry> request = recorder.Run.Begin(new RequestTelemetry()))
                {
                    foreach (string body in new string[] { "stream", "plain" })
                        using (TelemetryScope<AttemptTelemetry> a = request.Begin(new AttemptTelemetry { RequestBody = body })) a.End();
                    request.End();
                }
            }
            List<AttemptTelemetry> two = TelemetryAssert.Final<AttemptTelemetry>(sink.Records());
            CoreAssert.True(two[0].RequestBody == null && two[1].RequestBody == "plain", "a different second body was lost");
        }

        private static async Task CanceledAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                TelemetryScope<CaseTelemetry> c = recorder.Run.Begin(new CaseTelemetry { CaseId = "c" });
                try
                {
                    using (TelemetryScope<TrialTelemetry> t = c.Begin(new TrialTelemetry { Trial = 1 }))
                    using (t.Begin(new SessionTelemetry { Index = 0 })) throw new OperationCanceledException();
                }
                catch (OperationCanceledException)
                {
                    CoreAssert.True(ReferenceEquals(TelemetryScope.Current, c), "the place in the tree was not restored");
                }
                foreach (Exception ex in new Exception[] { new TimeoutException("slow"), new InvalidOperationException("odd"), new SubjectException("idle") { Failure = SubjectFailureEnum.IdleTimeout } })
                    using (TelemetryScope<TrialTelemetry> t = c.Begin(new TrialTelemetry())) t.Fail(ex);
            }
            List<TelemetryRecord> records = sink.Records();
            CoreAssert.Equal(TelemetryStatusEnum.Canceled, TelemetryAssert.Final<SessionTelemetry>(records).Single().Status, "session");
            CoreAssert.True(TelemetryAssert.Final<TrialTelemetry>(records).Select(t => t.Status).SequenceEqual(new TelemetryStatusEnum[] { TelemetryStatusEnum.Canceled, TelemetryStatusEnum.TimedOut, TelemetryStatusEnum.Error, TelemetryStatusEnum.TimedOut }), "trials");
            CoreAssert.Equal("odd", TelemetryAssert.Final<TrialTelemetry>(records)[2].Error, "error");
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(records).Single();
            CoreAssert.True(run.Status == TelemetryStatusEnum.Canceled && run.TrialsErrored == 3 && run.TrialsSkipped == 1, "run");
        }

        private static async Task UngradedCheckAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                using (TelemetryGrading g = recorder.Run.BeginGrading(TelemetryScript.Grader()))
                    g.Complete(new List<CheckResult> { new CheckResult { Id = "yes", Status = CheckStatusEnum.Passed }, new CheckResult { Id = "extra", Status = CheckStatusEnum.Failed } }, null);
                using (recorder.Run.BeginGrading(TelemetryScript.Grader())) { }
                recorder.Run.End();
            }
            List<CheckTelemetry> checks = TelemetryAssert.Final<CheckTelemetry>(sink.Records());
            CoreAssert.Equal(TelemetryStatusEnum.NotGraded, checks.First(c => c.CheckId == "polite").Status, "check without a result");
            CoreAssert.Equal(TelemetryStatusEnum.Failed, checks.Single(c => c.CheckId == "extra").Status, "result without a check");
            CoreAssert.Equal(2, checks.Count(c => c.Status == TelemetryStatusEnum.Canceled), "checks of a grader that threw");

            // A check that reports its parts is not recorded beside them, also when another check of the grader keeps its name.
            sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                using (TelemetryGrading g = recorder.Run.BeginGrading(TelemetryScript.Grader()))
                    g.Complete(new List<CheckResult> { new CheckResult { Id = "yes", Status = CheckStatusEnum.Passed }, new CheckResult { Id = "polite.start", Status = CheckStatusEnum.Passed }, new CheckResult { Id = "polite.end", Status = CheckStatusEnum.Failed } }, null);
                recorder.Run.End();
            }
            CoreAssert.Equal("polite.end,polite.start,yes", String.Join(",", TelemetryAssert.Final<CheckTelemetry>(sink.Records()).Select(c => c.CheckId).OrderBy(c => c, StringComparer.Ordinal)), "checks with parts");
        }

        private static async Task MisplacedAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink);
            recorder.Run.Write(new TurnTelemetry { Index = 0 });
            TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            CoreAssert.True(status.Warnings.Any(w => w.Contains("Turn", StringComparison.Ordinal)), "no warning");
            CoreAssert.Equal(1, TelemetryAssert.Final<TurnTelemetry>(sink.Records()).Count, "the record");
            CoreAssert.True(status.TelemetryComplete, "a misplaced record counts as lost");
        }

        private static async Task LateAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                TelemetryScope<PhaseTelemetry> phase = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Plan });
                await Task.Run(() => phase.End(), token).ConfigureAwait(false);
                TelemetryScope.Current.Event(TelemetryEventEnum.Warning, "after the phase");
                phase.End(TelemetryStatusEnum.Failed);
                recorder.Run.End();
                recorder.Run.Event(TelemetryEventEnum.Warning, "after the run");
            }
            List<TelemetryRecord> records = sink.Records();
            CoreAssert.Equal("r", TelemetryAssert.Final<EventTelemetry>(records).First().ParentId, "parent");
            CoreAssert.Equal(TelemetryStatusEnum.Ok, TelemetryAssert.Final<PhaseTelemetry>(records).Single().Status, "the first end counts");
        }

        private static async Task DetachedAsync(CancellationToken token)
        {
            Task work;
            using (ExecutionContext.SuppressFlow())
            {
                work = Task.Run(() =>
                {
                    TelemetryScope none = TelemetryScope.Current;
                    CoreAssert.True(!none.Recording && !none.WantsBodies, "there is a recorder");
                    using (TelemetryScope<RequestTelemetry> r = none.Begin(new RequestTelemetry { Messages = 3 }))
                    {
                        CoreAssert.Equal(3L, r.Record.Messages, "record");
                        r.Event(TelemetryEventEnum.Pause, null);
                        r.Write(new ToolCallTelemetry());
                        using (r.Stage(TelemetryStageEnum.Setup)) r.AddStage(TelemetryStageEnum.Tool, 5);
                        r.EndAfter(1);
                        r.Fail(new TimeoutException());
                        r.End();
                    }
                    using (TelemetryGrading g = none.BeginGrading(TelemetryScript.Grader())) g.Complete(new List<CheckResult>());
                    using (none.BeginVote(new JudgeVoteTelemetry())) { }
                    CoreAssert.True(ReferenceEquals(none, TelemetryScope.Current), "the place changed");
                });
            }
            await work.ConfigureAwait(false);
        }

        private static async Task NoSinkAsync(CancellationToken token)
        {
            TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Level = TelemetryLevelEnum.Full }, null);
            CoreAssert.True(!recorder.WantsBodies, "bodies are asked for without a sink");
            using (TelemetryScope<PhaseTelemetry> p = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Load })) p.End();
            TelemetryStatus status = await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            CoreAssert.True(status.TelemetryComplete && status.Recorded == 0 && status.Warnings.Count == 0, "status");
        }

        private static async Task PartsAsync(CancellationToken token)
        {
            List<string> first = (await PlayAsync().ConfigureAwait(false)).Where(r => r.Kind != TelemetryRecordKindEnum.Run).Select(r => r.Id).ToList();
            List<TelemetryRecord> second = await PlayAsync(new TelemetryOptions { Part = 1 }).ConfigureAwait(false);
            CoreAssert.True(!second.Any(r => first.Contains(r.Id)), "an id was used again");
            CoreAssert.True(second.Any(r => r.Id == "case:output.json.basic#0~p1/t1"), "form of the id");
        }

        private static async Task DuplicatesAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                for (int i = 0; i < 3; i++) recorder.Run.Write(new CaseTelemetry { CaseId = "same" });
                recorder.Run.End();
            }
            CoreAssert.True(TelemetryAssert.Final<CaseTelemetry>(sink.Records()).Select(c => c.Id).SequenceEqual(new string[] { "case:same", "case:same~2", "case:same~3" }), "ids");
            TelemetryAssert.Tree(sink.Records());
        }

        private static async Task PerformanceAsync(CancellationToken token)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, sink))
            {
                using (TelemetryScope<PerformanceSampleTelemetry> alone = recorder.Run.Begin(new PerformanceSampleTelemetry { Probe = "p" }))
                {
                    RequestMapper.Succeeded(alone.Record, TelemetryScript.Response("a", "n"));
                    alone.End();
                }
                using (TelemetryScope<PerformanceSampleTelemetry> outer = recorder.Run.Begin(new PerformanceSampleTelemetry { Probe = "p" }))
                {
                    using (TelemetryScope<RequestTelemetry> r = outer.Begin(new RequestTelemetry { Purpose = RequestPurposeEnum.Performance }))
                    {
                        using (TelemetryScope<AttemptTelemetry> a = r.Begin(new AttemptTelemetry()))
                        {
                            RequestMapper.Succeeded(a.Record, TelemetryScript.Response("a", "n"));
                            a.End();
                        }
                        r.End();
                    }
                    RequestMapper.Succeeded(outer.Record, TelemetryScript.Response("a", "n"));
                    outer.End();
                }
                recorder.Run.End();
            }
            RunTelemetry run = TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single();
            CoreAssert.True(run.Attempts == 2 && run.InputTokens == 200, "attempts " + run.Attempts + ", tokens " + run.InputTokens);
            TelemetryAssert.Tree(sink.Records());
        }

        private static async Task ClockAsync(CancellationToken token)
        {
            ManualClock clock = new ManualClock();
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", new TelemetryOptions { Clock = clock }, sink))
            {
                clock.Advance(100);
                TelemetryScope<PhaseTelemetry> p = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Load });
                clock.Advance(50);
                p.Write(new EventTelemetry { EventType = TelemetryEventEnum.Pause, DurationMs = 30 });
                p.End();
                clock.Advance(5);
                recorder.Run.End();
            }
            PhaseTelemetry phase = TelemetryAssert.Final<PhaseTelemetry>(sink.Records()).Single();
            CoreAssert.True(phase.OffsetMs == 100 && phase.DurationMs == 50 && phase.StartUtc == clock.Start.AddMilliseconds(100).UtcDateTime, "phase at " + phase.OffsetMs + " for " + phase.DurationMs);
            CoreAssert.Equal(120.0, TelemetryAssert.Final<EventTelemetry>(sink.Records()).Single().OffsetMs, "start of finished work");
            CoreAssert.Equal(155.0, TelemetryAssert.Final<RunTelemetry>(sink.Records()).Single().DurationMs, "run");
        }

        private static async Task BadInputAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentNullException>(() => new TelemetryRecorder(null!, null, null), "null run id");
            CoreAssert.Throws<ArgumentException>(() => new TelemetryRecorder(" ", null, null), "blank run id");
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, null))
            {
                CoreAssert.Throws<ArgumentNullException>(() => recorder.Run.Begin<PhaseTelemetry>(null!), "null record");
                CoreAssert.Throws<ArgumentNullException>(() => recorder.Run.Write(null!), "null record");
                CoreAssert.Throws<ArgumentNullException>(() => recorder.Run.Fail(null!), "null exception");
                CoreAssert.Throws<ArgumentNullException>(() => recorder.Run.BeginGrading(null!), "null grader");
                CoreAssert.Throws<ArgumentNullException>(() => recorder.Run.BeginVote(null!), "null vote");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => recorder.Run.End((TelemetryStatusEnum)99), "unknown status");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => recorder.Run.Stage((TelemetryStageEnum)99), "unknown stage");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => recorder.Run.Event((TelemetryEventEnum)99, null), "unknown event");
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => recorder.Run.EndAfter(0), "no children");
            }
        }
    }
}
