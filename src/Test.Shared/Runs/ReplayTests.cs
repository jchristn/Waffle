namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Judging stored conversations again: what can be graded, what cannot, and what it took.
    /// </summary>
    public static class ReplayTests
    {
        private const string _Suite = "Replay";

        /// <summary>
        /// Replay.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Judging again", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "LeftOut", "Judged checks of a run without a judge are graded, and cases without a reply are counted", LeftOutAsync),
                new TestCaseDescriptor(_Suite, "Usage", "A replay states the requests and tokens of the judge, and keeps the usage of the original", UsageAsync),
                new TestCaseDescriptor(_Suite, "NoJudge", "Without a judge a replay warns of nothing and asks nobody", NoJudgeAsync),
                new TestCaseDescriptor(_Suite, "Problems", "Each reason why nothing can be judged again is found", ProblemsAsync),
                new TestCaseDescriptor(_Suite, "Steps", "A replay does not repeat measurements or tasks", StepsAsync),
                new TestCaseDescriptor(_Suite, "Values", "Counts below zero become zero and null becomes empty", ct => { Values(); return Task.CompletedTask; })
            });
        }

        private static async Task<EvaluationReport> RunAsync(List<string> selection, IJudge? judge, TranscriptRetentionEnum keep, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest request = FlawRunner.Request(selection, 2, 1);
            request.Judge = judge;
            request.Transcripts = keep;
            EvaluationPlan plan = await ev.PlanAsync(request, token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
            {
                request.Subject = subject;
                return await ev.RunAsync(request, null, token).ConfigureAwait(false);
            }
        }

        private static List<string> Judged()
        {
            return new List<string> { "summarization.faithful", "writing.clarity" };
        }

        private static List<CheckResult> Rubrics(EvaluationReport report)
        {
            return report.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks).Where(k => k.GradedBy == "rubric").ToList();
        }

        private static async Task LeftOutAsync(CancellationToken token)
        {
            // writing.b has a keyword check and a judged one, writing.j only a judged one.
            string mixed = RunFixture.Writing;
            int at = mixed.IndexOf("\"graders\":[", mixed.IndexOf("\"id\":\"writing.b\"", StringComparison.Ordinal), StringComparison.Ordinal) + "\"graders\":[".Length;
            mixed = mixed.Insert(at, "{\"type\":\"rubric\",\"checks\":[{\"id\":\"polite\",\"criterion\":\"The answer is polite.\"}]},");
            InMemorySuiteSource suites = new InMemorySuiteSource().Add("writing/w.json", mixed);
            EvaluationRequest request = RunFixture.Request(new RecordingSubject((r, t) => Task.FromResult(new SubjectResponse { Content = "red" })));
            request.Dimensions = new List<string> { "writing" };
            request.SuiteSources.Clear();
            request.SuiteSources.Add(suites);
            request.Transcripts = TranscriptRetentionEnum.All;
            EvaluationReport report = await RunFixture.RunAsync(request, token).ConfigureAwait(false);
            int left = report.Cases.Count(c => c.Status == "notApplicable");
            CoreAssert.True(left == 2 && Rubrics(report).Count == 2 && Rubrics(report).All(k => k.Status == CheckStatusEnum.NotGraded), "the run left checks and cases out");
            CoreAssert.Equal(null, ReplayProblems.Of(report), "there is something to judge");
            VotingJudge judge = new VotingJudge("F");
            EvaluationReport replay = await SuiteValidationTests.Evaluator().ReplayAsync(report, judge, new List<ISuiteSource> { suites }, token).ConfigureAwait(false);
            CoreAssert.True(Rubrics(replay).Count == 2 && Rubrics(replay).All(k => k.Status == CheckStatusEnum.Failed && k.Judged), "every judged check with a reply has a grade now");
            CoreAssert.True(replay.Overall.Score < report.Overall.Score, "the new grades count");
            CoreAssert.Equal(2L, replay.Replay!.JudgeRequests, "requests");
            CoreAssert.Equal(left, replay.Replay.CasesWithoutReply, "cases without a reply");
            ReportMessage warning = replay.Messages!.Single(m => m.Code == ReportMessageCodes.ReplayLeftOut);
            CoreAssert.True(warning.Parameters["cases"] == "2" && replay.Warnings.Contains(warning.Text), "the warning says how many");
            CoreAssert.Equal(null, report.Replay, "the original is no replay");
        }

        private static async Task UsageAsync(CancellationToken token)
        {
            EvaluationReport report = await RunAsync(Judged(), new VotingJudge("P"), TranscriptRetentionEnum.All, token).ConfigureAwait(false);
            using (ScriptedSubject model = new ScriptedSubject(r => new SubjectResponse { Content = "EVIDENCE: fine\nVERDICT: PASS", Usage = new TokenUsage { InputTokens = 100, OutputTokens = 7 } }))
            using (SubjectJudge judge = new SubjectJudge(model, new JudgeOptions()))
            {
                // Requests from before the replay are not part of it.
                await judge.EvaluateAsync(new JudgeRequest { Criterion = "a", Response = "b" }, token).ConfigureAwait(false);
                EvaluationReport replay = await new WaffleEvaluator().ReplayAsync(report, judge, token).ConfigureAwait(false);
                int asked = model.Requests - 1;
                CoreAssert.True(asked > 0, "the judge was asked");
                CoreAssert.Equal(asked + " " + asked * 100 + " " + asked * 7, replay.Replay!.JudgeRequests + " " + replay.Replay.JudgeInputTokens + " " + replay.Replay.JudgeOutputTokens, "what the judge used");
                CoreAssert.True(replay.Replay.RunId == report.RunId && !replay.Replay.TokensEstimated, "the original");
                CoreAssert.Equal(report.Usage.InputTokens + " " + report.Usage.Requests, replay.Usage.InputTokens + " " + replay.Usage.Requests, "the usage of a report keeps its meaning");
                CoreAssert.Equal(0, replay.Replay.CasesWithoutReply, "nothing was left out");
                CoreAssert.True(replay.Messages!.All(m => m.Code != ReportMessageCodes.ReplayLeftOut), "no warning");
                EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(replay));
                CoreAssert.Equal(replay.Replay.JudgeInputTokens, back.Replay!.JudgeInputTokens, "JSON");
            }
        }

        private static async Task NoJudgeAsync(CancellationToken token)
        {
            EvaluationReport report = await RunAsync(Judged(), null, TranscriptRetentionEnum.All, token).ConfigureAwait(false);
            EvaluationReport replay = await new WaffleEvaluator().ReplayAsync(report, null, token).ConfigureAwait(false);
            CoreAssert.True(replay.Replay!.JudgeRequests == 0 && replay.Replay.CasesWithoutReply == 0 && replay.Messages!.All(m => m.Code != ReportMessageCodes.ReplayLeftOut), "only the graders changed");
            CoreAssert.Equal(report.Overall.Score, replay.Overall.Score, "score");
        }

        private static async Task ProblemsAsync(CancellationToken token)
        {
            CoreAssert.Equal(ReplayProblems.NoReport, ReplayProblems.Of(null), "no report");
            CoreAssert.Equal(ReplayProblems.NoCases, ReplayProblems.Of(new EvaluationReport()), "no cases, as after task packs or measurements only");
            EvaluationReport alone = await RunAsync(new List<string> { "writing" }, null, TranscriptRetentionEnum.All, token).ConfigureAwait(false);
            CoreAssert.True(alone.Transcripts.Count > 0 && alone.Cases.Any(c => c.Status == "notApplicable"), "a run with conversations, but none for a judge");
            CoreAssert.Equal(ReplayProblems.JudgedLeftOut, ReplayProblems.Of(alone), "cases for a judge were never sent");
            alone.Cases.RemoveAll(c => c.Status == "notApplicable");
            CoreAssert.Equal(ReplayProblems.NothingJudged, ReplayProblems.Of(alone), "no case for a judge at all");
            alone.Transcripts.Clear();
            CoreAssert.Equal(ReplayProblems.NoConversations, ReplayProblems.Of(alone), "nothing was kept");
            EvaluationReport whole = await RunAsync(Judged(), new VotingJudge("P"), TranscriptRetentionEnum.All, token).ConfigureAwait(false);
            CoreAssert.Equal(null, ReplayProblems.Of(whole), "a judged run");
            whole.Transcripts.Remove(whole.Cases.SelectMany(c => c.Trials).First(t => t.TranscriptRef != null).TranscriptRef!);
            CoreAssert.Equal(ReplayProblems.ConversationsIncomplete, ReplayProblems.Of(whole), "one conversation is gone");
            EvaluationReport failed = await RunAsync(Judged(), new VotingJudge("F"), TranscriptRetentionEnum.Failed, token).ConfigureAwait(false);
            CoreAssert.True(failed.Transcripts.Count > 0, "failed trials keep theirs");
            CoreAssert.Equal(ReplayProblems.ConversationsIncomplete, ReplayProblems.Of(failed), "only failed trials were kept");
            CoreAssert.Equal(6, ReplayProblems.All.Distinct().Count(), "reasons");
        }

        private static async Task StepsAsync(CancellationToken token)
        {
            EvaluationReport report = await RunAsync(Judged(), null, TranscriptRetentionEnum.All, token).ConfigureAwait(false);
            report.Performance = new PerformanceResult();
            EvaluationReport replay = await new WaffleEvaluator().ReplayAsync(report, new VotingJudge("P"), token).ConfigureAwait(false);
            CoreAssert.True(replay.Performance == null && replay.Packs == null && report.Performance != null, "measurements stay with the run that made them");
        }

        private static void Values()
        {
            ReplayInfo r = new ReplayInfo { RunId = null!, JudgeRequests = -1, JudgeInputTokens = -1, JudgeOutputTokens = -1, CasesWithoutReply = -1 };
            CoreAssert.True(r.RunId == "" && r.JudgeRequests == 0 && r.JudgeInputTokens == 0 && r.JudgeOutputTokens == 0 && r.CasesWithoutReply == 0, "values");
        }
    }
}
