namespace Test.Shared.Fixes
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Generators.Grounding;
    using Waffle.Generators.Instructions;
    using Waffle.Generators.Text;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Suites;

    /// <summary>
    /// Regression tests for the library findings of the 2026-12-13 simulated user testing session
    /// (user-testing/2026-12-13-0.1.0.md). Each case names its finding.
    /// </summary>
    public static class UserTestingLibTests
    {
        private const string _Suite = "UserTesting-Lib";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "User testing fixes (library)", new List<TestCaseDescriptor>
            {
                Case("UT001-SeriesJoinsNames", "UT-001: a series of names joins as text, not a .NET type name", ct =>
                {
                    CoreAssert.Equal("Wes, Uma and Fay", CaseKit.Series(new List<string> { "Wes", "Uma", "Fay" }), "three names");
                    CoreAssert.Equal("a, b, c and d", CaseKit.Series(new string[] { "a", "b", "c", "d" }), "four names from an array");
                    return Task.CompletedTask;
                }),
                Case("UT001-NoTypeNamesInPrompts", "UT-001: no built-in case shows a .NET type name or an unexpanded placeholder", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    List<string> problems = new List<string>();
                    foreach (int seed in new[] { 1, 7, 2026 })
                    {
                        EvaluationPlan plan = await ev.PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "full" }, Variants = 3, Seed = seed, MaxContextTokens = 200000 }, ct).ConfigureAwait(false);
                        foreach (PlannedCase pc in plan.Cases)
                            foreach (string p in CaseTextLint.Check(pc.Case)) problems.Add(pc.Case.CaseId + ": " + p);
                    }
                    CoreAssert.True(problems.Count == 0, String.Join("\n", problems.Take(10)));
                    CaseInstance bad = new CaseInstance { CaseId = "x/v0" };
                    bad.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { new TurnScript { User = "People: System.Collections.Generic.List`1[System.String], 0, 2 and {{name}}" } } });
                    CoreAssert.Equal(2, CaseTextLint.Check(bad).Count, "lint finds the type name and the placeholder");
                }),
                Case("UT003-ToolsUnsupportedNotApplicable", "UT-003: a model that rejects tool calling makes tool cases not applicable, not errors", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    ScriptedSubject subject = new ScriptedSubject(r =>
                    {
                        if (r.Tools.Count > 0) throw new ToolsUnsupportedException("openai says the model does not support tool calling (HTTP 400): registry.ollama.ai/library/gemma3:4b does not support tools", 400);
                        return new SubjectResponse { Content = "ok" };
                    });
                    EvaluationRequest req = new EvaluationRequest { Subject = subject, Dimensions = new List<string> { "tools" }, Variants = 1, Trials = 1, Seed = 9, Concurrency = 1, RetryBaseDelayMs = 0 };
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    List<CaseResult> toolCases = report.Cases.Where(c => c.Template != "tools.unneeded").ToList();
                    CoreAssert.True(toolCases.Count > 0, "tool cases planned");
                    CoreAssert.True(toolCases.All(c => c.Status == "notApplicable"), "every tool case is not applicable: " + String.Join(", ", toolCases.Select(c => c.CaseId + "=" + c.Status)));
                    CoreAssert.True(toolCases.All(c => (c.Reason ?? "").Contains("tool calling", StringComparison.Ordinal)), "reason names tool calling: " + toolCases[0].Reason);
                    CoreAssert.True(report.Dimensions.Sum(d => d.Errors) == 0, "no errored trials");
                    CoreAssert.True(report.Complete, "run complete: " + report.IncompleteReason);
                    CoreAssert.True(report.Warnings.Any(w => w.Contains("does not support tool calling", StringComparison.Ordinal)), "run-level warning");
                    CoreAssert.True(subject.Requests <= 2, "stops sending tool requests after the first refusal (" + subject.Requests + " requests)");
                }),
                Case("UT003-ClassifiesProviderError", "UT-003: the OpenAI subject turns a 'does not support tools' 400 into ToolsUnsupportedException", async ct =>
                {
                    CoreAssert.True(ToolsUnsupportedException.Matches(400, "{\"error\":{\"message\":\"registry.ollama.ai/library/gemma3:4b does not support tools\"}}"), "ollama text");
                    CoreAssert.True(ToolsUnsupportedException.Matches(400, "Function calling is not enabled for this model"), "function calling text");
                    CoreAssert.True(!ToolsUnsupportedException.Matches(400, "max_tokens is too large"), "other 400s are not tool refusals");
                    CoreAssert.True(!ToolsUnsupportedException.Matches(500, "does not support tools"), "only client errors");
                    using (StubModelServer server = new StubModelServer(r => new StubReply { StatusCode = 400, RawBody = "{\"error\":{\"message\":\"registry.ollama.ai/library/gemma3:4b does not support tools\"}}" }))
                    using (OpenAiCompatibleSubject subject = new OpenAiCompatibleSubject(new ApiSubjectOptions { Endpoint = server.OpenAiEndpoint, Model = "gemma3:4b" }))
                    {
                        SubjectRequest sr = new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "hi" } } };
                        bool thrown = false;
                        try
                        {
                            await subject.SendAsync(sr, ct).ConfigureAwait(false);
                        }
                        catch (ToolsUnsupportedException)
                        {
                            thrown = true;
                        }
                        CoreAssert.True(thrown, "ToolsUnsupportedException");
                    }
                }),
                Case("UT005-JudgeEmptyReplyRetriesWithMoreRoom", "UT-005: an empty judge reply is retried with a larger budget", async ct =>
                {
                    List<int?> budgets = new List<int?>();
                    ScriptedSubject judgeModel = new ScriptedSubject(r =>
                    {
                        lock (budgets) budgets.Add(r.Sampling?.MaxTokens);
                        if ((r.Sampling?.MaxTokens ?? 0) <= 4096) return new SubjectResponse { Content = "" };
                        return new SubjectResponse { Content = "VERDICT: pass\nEVIDENCE: clear" };
                    });
                    using (SubjectJudge judge = new SubjectJudge(judgeModel, new JudgeOptions()))
                    {
                        judge.RetryBaseDelayMs = 0;
                        JudgeVerdict v = await judge.EvaluateAsync(new JudgeRequest { Criterion = "Is it clear?", Response = "Yes." }, ct).ConfigureAwait(false);
                        CoreAssert.True(v.Passed, "verdict after a larger budget");
                    }
                    CoreAssert.Equal(4096, budgets[0] ?? 0, "default budget");
                    CoreAssert.Equal(8192, budgets[1] ?? 0, "doubled budget");
                }),
                Case("UT005-JudgeFailureWarns", "UT-005: judge failures become a run-level warning", ct =>
                {
                    CaseResult c = new CaseResult { CaseId = "writing.clarity/v0", Dimension = "writing", SubDimension = "writing.clarity", Kind = "standard" };
                    TrialResult t = new TrialResult { Trial = 1, Status = TrialStatusEnum.Graded };
                    t.Checks.Add(new CheckResult { Id = "clear", GradedBy = "rubric", Status = CheckStatusEnum.NotGraded, Judged = true, Evidence = "judge error: The judge gave no verdict after 4 attempt(s): empty reply" });
                    c.Trials.Add(t);
                    EvaluationReport report = new EvaluationReport { RunId = "wfr_x" };
                    report.Cases.Add(c);
                    WaffleEvaluator.AddJudgeWarning(report);
                    CoreAssert.True(report.Warnings.Count == 1 && report.Warnings[0].Contains("judge failed on 1 of 1", StringComparison.Ordinal), "warning: " + String.Join(" | ", report.Warnings));
                    return Task.CompletedTask;
                }),
                Case("UT006-OneCaseIsNotSignificant", "UT-006: compare does not call a one-case difference significant", ct =>
                {
                    EvaluationReport a = GReports.Report(GReports.Many("output", "output.json", "standard", 1.0), "a");
                    EvaluationReport b = GReports.Report(GReports.Many("output", "output.json", "standard", 0.0), "b");
                    ComparisonReport cmp = ReportComparer.Compare(a, b, new ComparisonOptions());
                    CoreAssert.True(!cmp.Regression, "one case is not a regression");
                    CoreAssert.True(cmp.Dimensions.All(d => !d.Significant), "not significant");
                    double[] good = Enumerable.Repeat(1.0, 20).ToArray();
                    double[] bad = Enumerable.Repeat(0.25, 20).ToArray();
                    ComparisonReport big = ReportComparer.Compare(GReports.Report(GReports.Many("output", "output.json", "standard", good), "a"), GReports.Report(GReports.Many("output", "output.json", "standard", bad), "b"), new ComparisonOptions());
                    CoreAssert.True(big.Regression, "twenty consistent drops are a regression");
                    CoreAssert.True(Math.Abs(ReportComparer.SignTest(0, 6) - 0.03125) < 1e-9, "sign test 0 of 6");
                    CoreAssert.True(Math.Abs(ReportComparer.SignTest(1, 1) - 1.0) < 1e-9, "sign test 1 of 1");
                    return Task.CompletedTask;
                }),
                Case("UT006-IntervalsHaveWidth", "UT-006: few or identical cases give a real interval, not a point", ct =>
                {
                    EvaluationReport r = GReports.Report(GReports.Many("reasoning", "reasoning.trace", "standard", 1, 1, 1, 1, 1), "m");
                    DimensionResult d = r.Dimensions.First();
                    CoreAssert.True(d.Low != null && d.Low.Value < 0.9 && d.High == 1.0, "five passes give a Wilson interval, got [" + d.Low + ", " + d.High + "]");
                    List<double> values = new List<double> { 1, 0, 1, 0 };
                    ScoreInterval iv = BootstrapInterval.Compute(Enumerable.Range(0, 4).ToList(), i => "s" + i, sample => sample.Average(i => values[i]), 500, new Waffle.Hashing.SeededRandom(1));
                    CoreAssert.True(iv.Low != null && iv.High != null && iv.High.Value - iv.Low.Value > 0.1, "singleton strata are pooled");
                    return Task.CompletedTask;
                }),
                Case("UT009-StopsAfterIdenticalErrors", "UT-009: a run whose first trials all fail the same way stops early and says why", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    ScriptedSubject broken = new ScriptedSubject(r => throw new SubjectException("openai returned HTTP 404: model 'qwen3.8:27b' not found", 404, false));
                    EvaluationRequest req = new EvaluationRequest { Subject = broken, IncludeBuiltInSuites = false, Variants = 6, Trials = 2, Seed = 5, Concurrency = 1, RetryBaseDelayMs = 0 };
                    req.SuiteSources.Add(new InMemorySuiteSource().Add("writing/custom.json", SuiteValidationTests.ValidSuite));
                    req.Dimensions = new List<string> { "writing" };
                    EvaluationReport report = await ev.RunAsync(req, null, ct).ConfigureAwait(false);
                    CoreAssert.True(!report.Complete, "incomplete");
                    CoreAssert.True((report.IncompleteReason ?? "").Contains("stopped early", StringComparison.Ordinal) && report.IncompleteReason!.Contains("not found", StringComparison.Ordinal), "reason: " + report.IncompleteReason);
                    CoreAssert.True(broken.Requests <= 6, "stopped after a handful of requests, sent " + broken.Requests);
                    CoreAssert.True(report.Dimensions[0].Score == null, "a dimension with no graded trial has no score, not 0.00");
                    CoreAssert.True(report.Dimensions[0].Stability.TrialAgreement == null, "no trial agreement from errored trials");
                }),
                Case("UT010-NumericFactAcceptsUnits", "UT-010: a numeric memo fact is graded numerically, so '54 servers' matches 54", ct =>
                {
                    GraderSpec g = MemoQuestionGenerator.AnswerGrader(new MemoFact { Value = "54", Expected = new List<string> { "54" } });
                    CoreAssert.Equal("numeric", g.Type, "grader type");
                    CoreAssert.Equal(54.0, NumericGrader.ParseNumber("54 servers") ?? -1, "parse with unit");
                    CoreAssert.Equal("exactAnswer", MemoQuestionGenerator.AnswerGrader(new MemoFact { Value = "Kotlin", Expected = new List<string> { "Kotlin" } }).Type, "text facts stay exactAnswer");
                    return Task.CompletedTask;
                }),
                Case("UT011-StepReadsLastNumber", "UT-011: a step line with shown working is read by its last number", ct =>
                {
                    ProcedureStepsChecker checker = new ProcedureStepsChecker();
                    CheckerContext ctx = new CheckerContext
                    {
                        Check = new CheckSpec { Id = "steps", Args = new Dictionary<string, string> { ["expected"] = "10|102|106" } },
                        Response = "Here you go:\nStep 1: 3 + 7 = 10\nStep 2: 102\nStep 3: 102 + 4 = 106"
                    };
                    List<CheckResult> r = checker.Check(ctx);
                    CoreAssert.True(r.All(x => x.Status == CheckStatusEnum.Passed), String.Join("; ", r.Select(x => x.Id + ": " + x.Evidence)));
                    ctx.Response = "Step 1: 3 + 7 = 11\nStep 2: 102\nStep 3: 106";
                    CheckResult values = checker.Check(ctx).First(x => x.Id == "steps.values");
                    CoreAssert.True(values.Status == CheckStatusEnum.Failed && (values.Evidence ?? "").Contains("last number", StringComparison.Ordinal), "evidence: " + values.Evidence);
                    return Task.CompletedTask;
                }),
                Case("UT014-EmptyObjectIsNotAReport", "UT-014: '{}' and other non-reports are rejected", ct =>
                {
                    ReportFormatException e = CoreAssert.Throws<ReportFormatException>(() => JsonReportWriter.Deserialize("{}"), "empty object");
                    CoreAssert.True(e.Message.Contains("not a Waffle report", StringComparison.Ordinal), e.Message);
                    CoreAssert.Throws<ReportFormatException>(() => JsonReportWriter.Deserialize("[1,2]"), "array");
                    CoreAssert.Throws<ReportFormatException>(() => JsonReportWriter.Deserialize("{\"schemaVersion\":\"1.0\"}"), "no runId");
                    EvaluationReport ok = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(new EvaluationReport { RunId = "wfr_ok" }));
                    CoreAssert.Equal("wfr_ok", ok.RunId, "a real report still reads");
                    return Task.CompletedTask;
                }),
                Case("UT015-NumericPlaceholderMessage", "UT-015: a placeholder in a numeric field gets a message a suite author can act on", async ct =>
                {
                    string suite = SuiteValidationTests.ValidSuite.Replace(@"""value"": ""{{color}}"" }", @"""value"": ""{{color}}"", ""number"": ""{{n}}"" }", StringComparison.Ordinal);
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    string message = "";
                    try
                    {
                        await SuiteLoader.LoadAsync(new List<ISuiteSource> { new InMemorySuiteSource().Add("writing/custom.json", suite) }, ev.Generators, ev.Graders, ct).ConfigureAwait(false);
                    }
                    catch (SuiteValidationException ex)
                    {
                        message = ex.Message;
                    }
                    CoreAssert.True(message.Contains("must be a number", StringComparison.Ordinal) && message.Contains("placeholders", StringComparison.Ordinal), "message: " + message);
                    CoreAssert.True(!message.Contains("System.", StringComparison.Ordinal), "no .NET type names: " + message);
                }),
                Case("UT016-EmptyFolderIsNotValid", "UT-016: validating a folder that holds no suite fails", async ct =>
                {
                    string dir = Path.Combine(Path.GetTempPath(), "waffle-ut016-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    try
                    {
                        File.WriteAllText(Path.Combine(dir, "notes.txt"), "not a suite");
                        SuiteValidationResult r = await new WaffleEvaluator().ValidateSuitesAsync(dir, ct).ConfigureAwait(false);
                        CoreAssert.True(!r.Valid, "not valid");
                        CoreAssert.True(r.Errors.Any(e => e.Contains("No suite file found", StringComparison.Ordinal)), String.Join("; ", r.Errors));
                    }
                    finally
                    {
                        Directory.Delete(dir, true);
                    }
                }),
                Case("UT019-LiveScoreMatchesFinal", "UT-019: the live dimension score equals the final dimension score", async ct =>
                {
                    WaffleEvaluator ev = SuiteValidationTests.Evaluator();
                    int n = 0;
                    ScriptedSubject subject = new ScriptedSubject(r =>
                    {
                        int i = Interlocked.Increment(ref n);
                        return i % 3 == 0 ? new SubjectResponse { Content = "purple" } : Core.LibraryTests.EchoColor(r);
                    });
                    EvaluationRequest req = new EvaluationRequest { Subject = subject, IncludeBuiltInSuites = false, Variants = 6, Trials = 2, Seed = 5, Concurrency = 1, RetryBaseDelayMs = 0 };
                    req.SuiteSources.Add(new InMemorySuiteSource().Add("writing/custom.json", SuiteValidationTests.ValidSuite));
                    req.Dimensions = new List<string> { "writing" };
                    List<EvaluationProgress> seen = new List<EvaluationProgress>();
                    EvaluationReport report = await ev.RunAsync(req, new SyncProgress(p => { lock (seen) seen.Add(p); }), ct).ConfigureAwait(false);
                    double? live = seen.Last(p => p.Phase == EvaluationPhaseEnum.Running).Dimensions.First(d => d.Dimension == "writing").Score;
                    CoreAssert.True(live != null && report.Dimensions[0].Score != null && Math.Abs(live.Value - report.Dimensions[0].Score!.Value) < 1e-9,
                        "live " + live + " vs final " + report.Dimensions[0].Score);
                })
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}
