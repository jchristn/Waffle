namespace Test.Shared.Runs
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
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Votes, named judges and judging settings per scope.
    /// </summary>
    public static class JudgeVoteTests
    {
        private const string _Suite = "JudgeVotes";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Judge votes and named judges", new List<TestCaseDescriptor>
            {
                Case("Decide", "Majority and unanimous decide every mix of passes, failures and errors", DecideAsync),
                Case("OneVote", "One vote looks exactly like a single judge call", OneVoteAsync),
                Case("VotesStored", "Every vote and the agreement are stored on the check", VotesStoredAsync),
                Case("VotesPerScope", "Votes and policy differ by scope, and a request value replaces the step value", VotesPerScopeAsync),
                Case("NamedJudges", "A profile chooses judges by name for its scopes", NamedJudgesAsync),
                Case("MissingJudge", "An unknown judge name stops a run and warns in a plan", MissingJudgeAsync),
                Case("JudgingOff", "Judging can be turned off for a scope", JudgingOffAsync),
                Case("JudgingRequests", "Judging sampling, timeouts and streaming reach the judge, and the request's sampling does not", JudgingRequestsAsync),
                Case("JudgeRetries", "Judging retries replace the judge's own only when given", JudgeRetriesAsync),
                Case("JudgeNoSampling", "A judge model that takes no temperature gets none, for every vote", JudgeNoSamplingAsync),
                Case("Kappa", "Confidence uses the weakest judge", KappaAsync),
                Case("Guards", "Panels and votes reject bad values", GuardsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static List<JudgeVote> Votes(string letters)
        {
            return letters.Select(l => new JudgeVote { Passed = l == 'E' ? null : l == 'P', Error = l == 'E' ? "e" : null }).ToList();
        }

        private static Task DecideAsync(CancellationToken token)
        {
            // Votes, majority, unanimous, agreement.
            string[] table =
            {
                "P|P|P|1", "F|F|F|1", "E|-|-|-", "PPP|P|P|1", "PPF|P|F|0.6666666666666666", "PFF|F|F|0.6666666666666666", "FFF|F|F|1", "PPE|P|-|1", "PEE|-|-|1", "FFE|F|F|1", "PFE|-|F|0.5", "EEE|-|-|-",
                "FEE|-|F|1", "PPPFF|P|F|0.6", "PPPEE|P|-|1", "PPFFE|-|F|0.5", "PPFEE|-|F|0.6666666666666666"
            };
            foreach (string row in table)
            {
                string[] c = row.Split('|');
                CoreAssert.Equal(c[1], Letter(JudgePanel.Decide(Votes(c[0]), "majority")), c[0] + " majority");
                CoreAssert.Equal(c[2], Letter(JudgePanel.Decide(Votes(c[0]), "unanimous")), c[0] + " unanimous");
                double? agreement = JudgePanel.Agreement(Votes(c[0]));
                CoreAssert.Equal(c[3], agreement == null ? "-" : agreement.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture), c[0] + " agreement");
            }
            return Task.CompletedTask;
        }

        private static string Letter(bool? verdict)
        {
            return verdict == null ? "-" : verdict.Value ? "P" : "F";
        }

        private static async Task<EvaluationReport> JudgedAsync(IJudge judge, string judging, CancellationToken token, Action<EvaluationRequest>? change = null)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), "\"judging\":{" + judging + "}");
            r.Judge = judge;
            change?.Invoke(r);
            return await RunFixture.RunAsync(r, token).ConfigureAwait(false);
        }

        private static CheckResult Check(EvaluationReport r)
        {
            return RunFixture.Trials(r, "writing.j")[0].Checks.Single();
        }

        private static async Task OneVoteAsync(CancellationToken token)
        {
            CheckResult pass = Check(await JudgedAsync(new VotingJudge("P"), "", token).ConfigureAwait(false));
            CoreAssert.True(pass.Status == CheckStatusEnum.Passed && pass.Judged && pass.Evidence == "P-evidence-0" && pass.Votes == null && pass.VoteAgreement == null && pass.GradedBy == "rubric", "pass");
            CheckResult error = Check(await JudgedAsync(new VotingJudge("E"), "", token).ConfigureAwait(false));
            CoreAssert.True(error.Status == CheckStatusEnum.NotGraded && error.Evidence == "judge error: no verdict 0" && error.Votes == null, error.Evidence ?? "");
        }

        private static async Task VotesStoredAsync(CancellationToken token)
        {
            VotingJudge judge = new VotingJudge("PFP");
            EvaluationReport r = await JudgedAsync(judge, "\"votes\":3", token).ConfigureAwait(false);
            CheckResult c = Check(r);
            CoreAssert.True(c.Status == CheckStatusEnum.Passed && c.Evidence == "P-evidence-0" && Math.Abs(c.VoteAgreement!.Value - 2 / 3.0) < 1e-12, c.Evidence ?? "");
            CoreAssert.Equal("True:P-evidence-0,False:F-evidence-1,True:P-evidence-2", String.Join(",", c.Votes!.Select(v => v.Passed + ":" + v.Evidence)), "votes");
            CoreAssert.True(judge.Requests == 6 && r.Usage.JudgeRequests == 6, "three requests for each of two cases");
            CheckResult strict = Check(await JudgedAsync(new VotingJudge("PFP"), "\"votes\":3,\"votePolicy\":\"unanimous\"", token).ConfigureAwait(false));
            CoreAssert.True(strict.Status == CheckStatusEnum.Failed && strict.Evidence == "F-evidence-1", "unanimous fails with the evidence of the failing vote");
            EvaluationReport open = await JudgedAsync(new VotingJudge("PEE"), "\"votes\":3", token).ConfigureAwait(false);
            CoreAssert.True(Check(open).Status == CheckStatusEnum.NotGraded && Check(open).Evidence!.StartsWith("judge error: 2 of 3 votes failed", StringComparison.Ordinal) && Check(open).Votes!.Count == 3, Check(open).Evidence ?? "");
            CoreAssert.True(open.Warnings.Any(w => w.StartsWith("The judge failed on 2 of 2", StringComparison.Ordinal)), "the report warns");
            EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(r));
            CoreAssert.True(Check(back).Votes!.Count == 3 && Check(back).VoteAgreement == c.VoteAgreement, "votes survive a round trip");
            CoreAssert.True(MarkdownReportWriter.Render(r).Contains("2 checks judged more than once, mean agreement 0.67", StringComparison.Ordinal), "Markdown");
        }

        private static async Task VotesPerScopeAsync(CancellationToken token)
        {
            string profile = "\"votes\":3,\"templates\":{\"writing.j\":{\"votes\":5,\"votePolicy\":\"unanimous\"}}";
            CheckResult c = Check(await JudgedAsync(new VotingJudge("PPPPF"), profile, token, r => r.Votes = 7).ConfigureAwait(false));
            CoreAssert.True(c.Votes!.Count == 5 && c.Status == CheckStatusEnum.Failed, "the template wins over the request");
            c = Check(await JudgedAsync(new VotingJudge("PPPPF"), "\"votes\":3", token, r => { r.Votes = 5; r.VotePolicy = "unanimous"; }).ConfigureAwait(false));
            CoreAssert.True(c.Votes!.Count == 5 && c.Status == CheckStatusEnum.Failed, "the request wins over the step");
        }

        private static async Task NamedJudgesAsync(CancellationToken token)
        {
            VotingJudge usual = new VotingJudge("F", "usual");
            VotingJudge strong = new VotingJudge("P", "strong");
            EvaluationReport r = await JudgedAsync(usual, "\"dimensions\":{\"writing\":{\"judge\":\"big\"}}", token, q => { q.Judges["big"] = strong; q.Judges["spare"] = new VotingJudge("F", "spare"); }).ConfigureAwait(false);
            CoreAssert.True(strong.Requests == 2 && usual.Requests == 0 && Check(r).Status == CheckStatusEnum.Passed, "the named judge graded");
            CoreAssert.True(String.Join(",", r.Judges!.Select(j => j.Name + ":" + j.Model).OrderBy(j => j, StringComparer.Ordinal)) == ":usual,big:strong" && r.Judge!.Model == "usual" && r.Judge.Name == null, "the report lists the judge of each selected template");
            CoreAssert.True(strong.Info.Name == null, "the judge's own information is unchanged");
            EvaluationReport only = await JudgedAsync(null!, "\"judge\":\"big\"", token, q => q.Judges["big"] = strong).ConfigureAwait(false);
            CoreAssert.True(only.Judge!.Name == "big" && Check(only).Status == CheckStatusEnum.Passed, "a named judge alone is enough");
            CoreAssert.True(only.ConfigurationHash != r.ConfigurationHash, "the choice of judge is part of the hash");
        }

        private static async Task MissingJudgeAsync(CancellationToken token)
        {
            RecordingSubject s = new RecordingSubject();
            EvaluationRequest r = RunFixture.Request(s, "\"judging\":{\"templates\":{\"writing.j\":{\"judge\":\"big\"}}}");
            await RunFixture.RefusedAsync(() => RunFixture.RunAsync(r, token), "Judges", "big").ConfigureAwait(false);
            CoreAssert.Equal(0, s.Received.Count, "requests");
            EvaluationPlan plan = await SuiteValidationTests.Evaluator().PlanAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(plan.Warnings.Any(w => w.Contains("big", StringComparison.Ordinal)) && plan.Cases.Where(c => c.Case.TemplateId == "writing.j").All(c => c.Applicable), "the plan counts the judged cases");
        }

        private static async Task JudgingOffAsync(CancellationToken token)
        {
            VotingJudge judge = new VotingJudge("P");
            EvaluationReport r = await JudgedAsync(judge, "\"subDimensions\":{\"writing.two\":{\"enabled\":false}}", token).ConfigureAwait(false);
            CoreAssert.True(judge.Requests == 0 && r.Cases.Where(c => c.Template == "writing.j").All(c => c.Status == "notApplicable" && c.Reason!.Contains("judge", StringComparison.Ordinal)), "judged-only cases do not apply");
            CoreAssert.True(r.Complete && r.Cases.Count(c => c.Score == 1) == 6, "the others run");
        }

        private static async Task JudgingRequestsAsync(CancellationToken token)
        {
            RecordingSubject model = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red" }));
            model.Capabilities.AttemptTimeout = true;
            await JudgedAsync(new SubjectJudge(model, new JudgeOptions()), "\"streaming\":\"on\",\"attemptTimeoutSeconds\":44,\"idleTimeoutSeconds\":5,\"maxTokens\":99,\"topP\":0.5,\"samplingSeed\":8", token,
                r => r.Sampling = new SamplingSettings { Temperature = 0.9, MaxTokens = 7 }).ConfigureAwait(false);
            CoreAssert.True(model.Received.Count == 2 && model.Received.All(q => q.Streaming == StreamingModeEnum.On && q.AttemptTimeoutSeconds == 44 && q.IdleTimeoutSeconds == 5 && q.Sampling.MaxTokens == 99 && q.Sampling.TopP == 0.5 && q.Sampling.Seed == 8 && q.Sampling.Temperature == 0),
                "judging values, and temperature 0 from the judge itself");
            model.Received.Clear();
            await JudgedAsync(new SubjectJudge(model, new JudgeOptions { MaxTokens = 321 }), "\"temperature\":0.3", token, r => r.Streaming = StreamingModeEnum.Auto).ConfigureAwait(false);
            CoreAssert.True(model.Received.All(q => q.Sampling.Temperature == 0.3 && q.Sampling.MaxTokens == 321 && q.Streaming == StreamingModeEnum.Auto && q.AttemptTimeoutSeconds == null), "the judge's options apply where judging gives nothing");
        }

        private static async Task JudgeRetriesAsync(CancellationToken token)
        {
            foreach (KeyValuePair<string, int> c in new Dictionary<string, int> { { "", 3 }, { "\"maxRetries\":0", 1 }, { "\"maxRetries\":4,\"retryBaseDelayMs\":1", 5 } })
            {
                RecordingSubject busy = new RecordingSubject((q, t) => throw new SubjectException("busy", 503, true));
                EvaluationReport r = await JudgedAsync(new SubjectJudge(busy, new JudgeOptions { MaxRetries = 2 }) { RetryBaseDelayMs = 0 }, c.Key, token, q => { q.Variants = 1; q.MaxRetries = 9; }).ConfigureAwait(false);
                CoreAssert.Equal(c.Value, busy.Received.Count, "attempts with '" + c.Key + "'");
                CoreAssert.True(Check(r).Status == CheckStatusEnum.NotGraded, "not graded");
            }
        }

        private static async Task JudgeNoSamplingAsync(CancellationToken token)
        {
            RecordingSubject model = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: red" }));
            model.Capabilities.Sampling = false;
            await JudgedAsync(new SubjectJudge(model, new JudgeOptions()), "\"votes\":3", token).ConfigureAwait(false);
            CoreAssert.True(model.Received.Count == 6 && model.Received.All(q => q.Sampling.Temperature == null), "no temperature in any vote");
            model.Received.Clear();
            await JudgedAsync(new SubjectJudge(model, new JudgeOptions()), "\"votes\":3,\"temperature\":0.2", token).ConfigureAwait(false);
            CoreAssert.True(model.Received.All(q => q.Sampling.Temperature == 0.2), "a temperature the user gives is sent");
        }

        private static async Task KappaAsync(CancellationToken token)
        {
            string profile = "\"templates\":{\"writing.j\":{\"judge\":\"b\"}}";
            foreach (double kappa in new[] { 0.9, 0.2 })
            {
                EvaluationReport r = await JudgedAsync(new VotingJudge("P", "a", 0.9), profile, token, q => q.Judges["b"] = new VotingJudge("P", "b", kappa)).ConfigureAwait(false);
                bool weak = r.Dimensions.Single(d => d.Id == "writing").Confidence.Reasons.Any(x => x.Contains("kappa", StringComparison.Ordinal));
                CoreAssert.Equal(kappa < 0.6, weak, "a judge with kappa " + kappa + " lowers confidence");
            }
        }

        private static async Task GuardsAsync(CancellationToken token)
        {
            foreach (int bad in new[] { 0, 2, 16, 17, -1 }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => new JudgePanel { Votes = bad }, "votes " + bad);
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new JudgePanel { VotePolicy = "most" }, "policy");
            CoreAssert.Throws<ArgumentNullException>(() => new JudgePanel { VotePolicy = null! }, "null policy");
            CoreAssert.Throws<ArgumentNullException>(() => JudgePanel.Decide(null!, "majority"), "null votes");
            CoreAssert.Throws<ArgumentNullException>(() => JudgePanel.Agreement(null!), "null votes");
            CoreAssert.True(new CheckResult { VoteAgreement = 4 }.VoteAgreement == 1, "agreement is clamped");
            CoreAssert.True(new JudgeRequest { Vote = -3 }.Vote == 0, "vote is clamped");
            try
            {
                await new JudgePanel().GradeAsync(new Waffle.Cases.CheckSpec(), "rubric", "c", "x", "y", token).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("no judge", StringComparison.Ordinal))
            {
                return;
            }
            throw new InvalidOperationException("A panel without a judge must refuse to grade.");
        }
    }
}
