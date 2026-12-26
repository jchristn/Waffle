namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Telemetry;

    /// <summary>
    /// Records a made-up run in the way the evaluator does: every kind of record, retries, a harness, judge votes, and
    /// trials that run at the same time.
    /// </summary>
    public static class TelemetryScript
    {
        /// <summary>
        /// Criterion the judge gets.
        /// </summary>
        public const string Criterion = "The answer is polite.";

        /// <summary>
        /// Record a run and complete the recorder.
        /// </summary>
        /// <param name="options">Options, or null.</param>
        /// <param name="sink">Sink.</param>
        /// <param name="cases">Cases, at least 1.</param>
        /// <param name="trials">Trials of each case, at least 1. Even trials fail.</param>
        /// <param name="note">Text put into answers, bodies and output.</param>
        /// <returns>Status.</returns>
        public static async Task<TelemetryStatus> RunAsync(TelemetryOptions? options, ITelemetrySink sink, int cases = 2, int trials = 2, string note = "note")
        {
            await using (TelemetryRecorder recorder = new TelemetryRecorder("run_test", options, sink))
            {
                RunMapper.Environment(recorder.Run.Record);
                RunMapper.Subject(recorder.Run.Record, Subject(), new ReportJudge { Model = "judge" });
                using (TelemetryScope<PhaseTelemetry> load = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Load, ItemsPlanned = 1, ItemsCompleted = 1 })) load.End();
                using (TelemetryScope<PhaseTelemetry> evaluate = recorder.Run.Begin(new PhaseTelemetry { Phase = TelemetryPhaseEnum.Evaluate }))
                {
                    List<Task> work = new List<Task>();
                    for (int c = 0; c < cases; c++)
                    {
                        CaseInstance instance = Case(c);
                        TelemetryScope<CaseTelemetry> scope = recorder.Run.Begin(CaseMapper.From(instance, null, trials, 1.5));
                        scope.EndAfter(trials);
                        for (int t = 1; t <= trials; t++)
                        {
                            int trial = t;
                            work.Add(Task.Run(() => TrialAsync(scope, instance, trial, note)));
                        }
                    }
                    await Task.WhenAll(work).ConfigureAwait(false);
                    evaluate.End();
                }
                TelemetryScope<PerformanceSampleTelemetry> sample = recorder.Run.Begin(new PerformanceSampleTelemetry { Probe = "latency", Workload = "short", Concurrency = 1, Exclusive = false, Warmup = false, Repetition = 1 });
                RequestMapper.Succeeded(sample.Record, Response("fast", note));
                sample.End();
                foreach (ScoringTelemetry s in ScoringMapper.From(Report())) recorder.Run.Write(s);
                recorder.Run.Event(TelemetryEventEnum.Warning, "a warning");
                recorder.Run.End();
                return await recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// A case with one session of one turn.
        /// </summary>
        /// <param name="index">Number used in the id.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Case(int index)
        {
            CaseInstance c = new CaseInstance { CaseId = "output.json.basic#" + index, TemplateId = "output.json.basic", Dimension = "output", SubDimension = "output.json", Variant = index };
            SessionScript s = new SessionScript { System = "Be brief." };
            s.Turns.Add(new TurnScript { User = "Say yes." });
            c.Sessions.Add(s);
            c.Graders.Add(Grader());
            return c;
        }

        /// <summary>
        /// A grader with a mechanical and a judged check.
        /// </summary>
        /// <returns>Grader.</returns>
        public static GraderSpec Grader()
        {
            GraderSpec g = new GraderSpec { Type = "rubric" };
            g.Checks.Add(new CheckSpec { Id = "yes", ExpectedText = "yes" });
            g.Checks.Add(new CheckSpec { Id = "polite", Criterion = Criterion, Required = false });
            return g;
        }

        /// <summary>
        /// A subject.
        /// </summary>
        /// <returns>Description.</returns>
        public static SubjectInfo Subject()
        {
            return new SubjectInfo { Access = AccessKindEnum.Api, Provider = "openai", Endpoint = "http://endpoint.test:8000/v1", Model = "model-a" };
        }

        /// <summary>
        /// A streamed response with measurements and bodies.
        /// </summary>
        /// <param name="text">Answer.</param>
        /// <param name="note">Text put into the bodies.</param>
        /// <returns>Response.</returns>
        public static SubjectResponse Response(string text, string note)
        {
            return new SubjectResponse { Content = text, ServedModel = "model-a-1", FinishReason = "stop", Usage = new TokenUsage { InputTokens = 100, OutputTokens = 20 }, Exchange = Exchange(note) };
        }

        /// <summary>
        /// Measurements with every property set.
        /// </summary>
        /// <param name="note">Text put into the bodies.</param>
        /// <returns>Measurements.</returns>
        public static SubjectExchange Exchange(string note)
        {
            return new SubjectExchange
            {
                StartedUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                Host = "endpoint.test:8000",
                HttpVersion = "2.0",
                StatusCode = 200,
                StreamRequested = true,
                Streamed = true,
                StreamRefused = true,
                ConnectionOpened = true,
                DnsMs = 1,
                ConnectMs = 2,
                TlsMs = 3,
                HeadersMs = 4,
                FirstByteMs = 5,
                FirstReasoningMs = 6,
                FirstTextMs = 7,
                FirstToolCallMs = 8,
                FirstOutputMs = 9,
                LastOutputMs = 109,
                TotalMs = 110,
                OutputParts = 12,
                GapMedianMs = 13,
                GapP95Ms = 14,
                GapMaxMs = 15,
                RequestBytes = 16,
                ResponseBytes = 17,
                ProviderRequestId = "req-1",
                ResponseHeaders = new Dictionary<string, string> { { "server", "test" }, { "x-ratelimit-remaining", "5" }, { "set-cookie", "never" } },
                RequestBody = "{\"ask\":\"" + note + "\"}",
                ResponseBody = "{\"answer\":\"" + note + "\"}",
                Parts = new List<StreamPart> { new StreamPart { OffsetMs = 9, Characters = 4 } }
            };
        }

        /// <summary>
        /// A small report.
        /// </summary>
        /// <returns>Report.</returns>
        public static EvaluationReport Report()
        {
            EvaluationReport r = new EvaluationReport();
            r.Overall.Score = 0.75;
            r.Overall.Low = 0.5;
            r.Overall.High = 0.9;
            DimensionResult d = new DimensionResult { Id = "output", Name = "Output", Score = 0.75, Low = 0.5, High = 0.9 };
            d.SubDimensions.Add(new SubDimensionResult { Id = "output.json", Score = 0.75, Low = 0.5, High = 0.9 });
            r.Dimensions.Add(d);
            r.Cases.Add(new CaseResult { CaseId = "output.json.basic#0", Dimension = "output", SubDimension = "output.json", Score = 0.75 });
            r.Cases.Add(new CaseResult { CaseId = "output.json.basic#1", Dimension = "output", SubDimension = "output.json", Status = "notApplicable", Reason = "needs tools" });
            return r;
        }

        private static async Task TrialAsync(TelemetryScope<CaseTelemetry> parent, CaseInstance c, int number, string note)
        {
            using (TelemetryScope<TrialTelemetry> trial = parent.Begin(new TrialTelemetry { Trial = number }))
            {
                using (trial.Stage(TelemetryStageEnum.Queued)) await Task.Yield();
                // The pause and the tool calls below state times of their own, and a trial is not shorter than its parts.
                await Task.Delay(40).ConfigureAwait(false);
                using (TelemetryScope<SessionTelemetry> session = trial.Begin(CaseMapper.From(c.Sessions[0], 0, new List<string> { "read" })))
                {
                    using (TelemetryScope<TurnTelemetry> turn = session.Begin(CaseMapper.Turn(c.Sessions[0].Turns[0].User, 0)))
                    {
                        await RequestAsync(RequestPurposeEnum.Subject, note, number == 1).ConfigureAwait(false);
                        ToolCall call = new ToolCall { Id = "call-1", Name = "read", ArgumentsJson = "{\"path\":\"a.txt\"}" };
                        turn.Write(RequestMapper.From(call, new ToolExecutionResult { Result = note, ExitCode = 0 }, 0, 2));
                        turn.Write(RequestMapper.From(call, new ToolExecutionResult { Result = note, IsError = true }, 1, 2));
                        await RequestAsync(RequestPurposeEnum.Subject, note, false).ConfigureAwait(false);
                        using (TelemetryScope<HarnessTelemetry> harness = turn.Begin(RequestMapper.Harness(new SubjectInfo { Access = AccessKindEnum.Harness, Harness = "codex", Model = "m" }, new EpisodeRequest { Prompt = "go" })))
                        {
                            harness.Write(new HarnessEventTelemetry { Index = 0, Type = "message", EventOffsetMs = 3, Bytes = note.Length, Body = note });
                            RequestMapper.Succeeded(harness.Record, new EpisodeResult { FinalMessage = note, ExitCode = 0 });
                            harness.End();
                        }
                        CaseMapper.Answered(turn.Record, note);
                        turn.End();
                    }
                    session.Write(new WorkspaceCommandTelemetry { Executable = "make", Arguments = new List<string> { "test" }, EnvironmentNames = new List<string> { "PATH" }, ExitCode = 0, DurationMs = 4, Stdout = note, Stderr = "", TimedOut = false });
                    foreach (FileChangeTelemetry f in FileChangeMapper.FromText(new Dictionary<string, string> { { "a.txt", "one\n" } }, new Dictionary<string, string> { { "a.txt", note + "\n" } })) session.Write(f);
                    session.End();
                }
                using (trial.Stage(TelemetryStageEnum.Grading)) await GradeAsync(trial, note, number % 2 == 1).ConfigureAwait(false);
                trial.Record.Outcome = number % 2 == 1 ? "graded" : "failed";
                trial.Record.Score = number % 2 == 1 ? 1 : 0;
                trial.End(number % 2 == 1 ? TelemetryStatusEnum.Ok : TelemetryStatusEnum.Failed);
            }
        }

        private static async Task GradeAsync(TelemetryScope trial, string note, bool pass)
        {
            GraderSpec spec = Grader();
            using (TelemetryGrading grading = trial.BeginGrading(spec))
            {
                await Task.WhenAll(Enumerable.Range(1, 3).Select(async i =>
                {
                    JudgeRequest request = new JudgeRequest { Criterion = Criterion, Response = note };
                    using (TelemetryScope<JudgeVoteTelemetry> vote = TelemetryScope.Current.BeginVote(CheckMapper.Vote(new ReportJudge { Model = "judge" }, request, "Prompt " + note)))
                    {
                        await RequestAsync(RequestPurposeEnum.Judge, note, false).ConfigureAwait(false);
                        CheckMapper.Decided(vote.Record, new JudgeVerdict { Passed = i != 3, Evidence = "polite", Raw = "PASS" }, null);
                        vote.End();
                    }
                })).ConfigureAwait(false);
                grading.Complete(new List<CheckResult>
                {
                    new CheckResult { Id = "yes", Status = pass ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Evidence = note },
                    new CheckResult { Id = "polite", Status = CheckStatusEnum.Passed, Judged = true, Required = false }
                }, note);
            }
        }

        private static async Task RequestAsync(RequestPurposeEnum purpose, string note, bool retry)
        {
            SubjectRequest ask = new SubjectRequest();
            ask.Messages.Add(new ChatMessage { Content = note });
            using (TelemetryScope<RequestTelemetry> request = TelemetryScope.Current.Begin(RequestMapper.From(ask, Subject(), purpose)))
            {
                // No request is both sent and refused; here the field only has to arrive.
                request.Record.RefusedBy = RequestRefusals.TokenBudget;
                if (retry)
                {
                    using (TelemetryScope<AttemptTelemetry> first = request.Begin(new AttemptTelemetry()))
                    {
                        SubjectException ex = new SubjectException("busy", 429, true, TimeSpan.FromMilliseconds(20)) { Failure = SubjectFailureEnum.HttpStatus, Exchange = Exchange(note) };
                        RequestMapper.Retried(first.Record, TimeSpan.FromMilliseconds(20));
                        first.Fail(ex);
                    }
                }
                using (TelemetryScope<AttemptTelemetry> attempt = request.Begin(new AttemptTelemetry { LimiterWaitMs = 0.5 }))
                {
                    await Task.Yield();
                    RequestMapper.Succeeded(attempt.Record, Response("yes", note));
                    attempt.End();
                }
                request.End();
            }
        }
    }
}
