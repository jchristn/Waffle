namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Library API cases with an in-memory subject and a custom grader.
    /// </summary>
    public static class LibraryTests
    {
        private const string _Suite = "Library";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Library API", new List<TestCaseDescriptor>
            {
                Case("RunWithInMemorySubject", "A run with an in-memory subject and a custom grader scores and reports", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    EvaluationRequest req = Request(new ScriptedSubject(EchoColor));
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    CoreAssert.True(report.Complete, "complete: " + report.IncompleteReason);
                    CoreAssert.Equal(1, report.Dimensions.Count, "dimensions");
                    CoreAssert.Equal(1.0, report.Dimensions[0].Score ?? -1, "score");
                    CoreAssert.Equal(6, report.Cases.Count, "cases");
                    CoreAssert.True(report.Cases.All(c => c.Trials.Count == 2), "two trials each");
                    CoreAssert.True(report.RunId.StartsWith("wfr_", StringComparison.Ordinal), "run id prefix");
                    CoreAssert.Equal(16, report.ConfigurationHash.Length, "configuration hash");
                }),
                Case("ProgressInOrder", "Progress starts planning, counts up and ends done", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    List<EvaluationProgress> seen = new List<EvaluationProgress>();
                    SyncProgress progress = new SyncProgress(p => { lock (seen) seen.Add(p); });
                    await ev.RunAsync(Request(new ScriptedSubject(EchoColor)), progress, ct).ConfigureAwait(false);
                    CoreAssert.Equal(EvaluationPhaseEnum.Planning, seen.First().Phase, "first phase");
                    CoreAssert.Equal(EvaluationPhaseEnum.Done, seen.Last().Phase, "last phase");
                    CoreAssert.Equal(12, seen.Last().CompletedTrials, "completed trials");
                    int max = 0;
                    foreach (EvaluationProgress p in seen.Where(x => x.Phase == EvaluationPhaseEnum.Running))
                    {
                        CoreAssert.True(p.CompletedTrials >= 0 && p.CompletedTrials <= 12, "completed in range");
                        max = Math.Max(max, p.CompletedTrials);
                    }
                    CoreAssert.Equal(12, max, "progress reaches the total");
                }),
                Case("CancellationPartialReport", "Cancellation returns a partial report marked incomplete", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        int n = 0;
                        ScriptedSubject slow = new ScriptedSubject(r =>
                        {
                            if (Interlocked.Increment(ref n) == 3) cts.Cancel();
                            return EchoColor(r);
                        });
                        EvaluationRequest req = Request(slow);
                        req.Concurrency = 1;
                        EvaluationReport report = await ev.RunAsync(req, null, cts.Token).ConfigureAwait(false);
                        CoreAssert.True(!report.Complete, "report must be incomplete");
                        CoreAssert.True(report.Cases.SelectMany(c => c.Trials).Any(t => t.Status == TrialStatusEnum.NotRun), "some trials not run");
                    }
                }),
                Case("ErrorsCountAndIncomplete", "Errored trials count as zero and make the run incomplete", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    ScriptedSubject broken = new ScriptedSubject(r => throw new Waffle.Exceptions.SubjectException("HTTP 500", 500, true));
                    EvaluationRequest req = Request(broken);
                    req.MaxRetries = 1;
                    req.RetryBaseDelayMs = 0;
                    req.StopAfterIdenticalErrors = 0;
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    CoreAssert.True(!report.Complete, "incomplete");
                    CoreAssert.True(report.IncompleteReason!.Contains("errored"), "reason: " + report.IncompleteReason);
                    CoreAssert.Equal(12, report.Dimensions[0].Errors, "errors");
                }),
                Case("ConcurrentTrialsDoNotMix", "Concurrent trials keep their own transcripts", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    EvaluationRequest req = Request(new ScriptedSubject(r => { Thread.Sleep(5); return EchoColor(r); }));
                    req.Concurrency = 8;
                    req.Transcripts = TranscriptRetentionEnum.All;
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    foreach (CaseResult c in report.Cases)
                    {
                        foreach (TrialResult t in c.Trials)
                        {
                            TranscriptRecord rec = report.Transcripts[t.TranscriptRef!];
                            CoreAssert.Equal(c.CaseId, rec.CaseId, "transcript case id");
                            string prompt = rec.Transcript.Sessions[0].Messages.First(m => m.Role == MessageRoleEnum.User).Content;
                            CoreAssert.True(prompt.Contains(c.Parameters["color"]), "transcript prompt matches the case");
                        }
                    }
                }),
                Case("CustomGraderRegistration", "A custom grader registered in code grades checks", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    EvaluationReport report = await ev.RunAsync(Request(new ScriptedSubject(r => new SubjectResponse { Content = "purple" })), null, ct).ConfigureAwait(false);
                    CoreAssert.Equal(0.0, report.Dimensions[0].Score ?? -1, "wrong answers score 0");
                    CoreAssert.True(report.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks).All(k => k.GradedBy == "keyword"), "graded by the custom grader");
                }),
                Case("SecretsScrubbed", "Secret values echoed by the subject never reach the report", async ct =>
                {
                    const string secret = "sk-library-secret-42";
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    EvaluationRequest req = Request(new ScriptedSubject(r => new SubjectResponse { Content = "my key is " + secret }));
                    req.SecretValues.Add(secret);
                    req.Transcripts = TranscriptRetentionEnum.All;
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    string json = JsonReportWriter.Serialize(report);
                    CoreAssert.True(json.Contains("my key is", StringComparison.Ordinal), "transcripts retained");
                    CoreAssert.True(!json.Contains(secret, StringComparison.Ordinal), "secret leaked into the JSON report");
                    CoreAssert.True(!MarkdownReportWriter.Render(report).Contains(secret, StringComparison.Ordinal), "secret leaked into the Markdown report");
                })
            });
        }

        /// <summary>
        /// Reply with the color named in the prompt.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Response.</returns>
        public static SubjectResponse EchoColor(SubjectRequest request)
        {
            string prompt = request.Messages.Last(m => m.Role == MessageRoleEnum.User).Content;
            string color = new[] { "red", "green", "blue" }.First(c => prompt.Contains(c, StringComparison.Ordinal));
            return new SubjectResponse { Content = color, Usage = new TokenUsage { InputTokens = 5, OutputTokens = 1 } };
        }

        private static EvaluationRequest Request(ISubject subject)
        {
            EvaluationRequest req = new EvaluationRequest { Subject = subject, IncludeBuiltInSuites = false, Variants = 6, Trials = 2, Seed = 5, RetryBaseDelayMs = 0 };
            req.SuiteSources.Add(new InMemorySuiteSource().Add("writing/custom.json", SuiteValidationTests.ValidSuite));
            req.Dimensions = new List<string> { "writing" };
            return req;
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}
