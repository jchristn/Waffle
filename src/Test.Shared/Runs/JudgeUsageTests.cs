namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Configuration;
    using Waffle.Execution;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// What a judge used is named beside what the model used, in every run, and nothing is lost when a run is cut off.
    /// </summary>
    public static class JudgeUsageTests
    {
        private const string _Suite = "JudgeUsage";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Usage of judges", new List<TestCaseDescriptor>
            {
                Case("Counted", "The tokens and the cost of a judge are named, and the fields of the model stay as they were", CountedAsync),
                Case("Unknown", "Without prices the cost of a judge is unknown, without a judge everything is, and a retry counts", UnknownAsync),
                Case("Estimated", "Tokens of a judge that reports none are estimated and said to be", EstimatedAsync),
                Case("Resumed", "A run that is cut off anywhere and resumed counts every request and token once", ResumedAsync),
                Case("Votes", "Votes of a trial that is cut off while it is graded stay counted", VotesAsync),
                Case("Packs", "Judged tasks count what the judge used, also those from before", PacksAsync),
                Case("PartialPacks", "A cancelled pack evaluation returns what finished when asked to", PartialPacksAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static RecordingSubject Voter(Action<int>? sent = null, bool usage = true)
        {
            int n = 0;
            return new RecordingSubject((q, t) =>
            {
                int now = Interlocked.Increment(ref n);
                sent?.Invoke(now);
                t.ThrowIfCancellationRequested();
                return Task.FromResult(new SubjectResponse { Content = "VERDICT: PASS\nEVIDENCE: fine", Usage = usage ? new TokenUsage { InputTokens = 100, OutputTokens = 7 } : null });
            });
        }

        private static SubjectJudge Judge(RecordingSubject voter, decimal? price = null)
        {
            return new SubjectJudge(voter, new JudgeOptions { Pricing = new PricingSettings { InputPerMillionTokens = price, OutputPerMillionTokens = price } }) { RetryBaseDelayMs = 0 };
        }

        private static EvaluationRequest Request(IJudge? judge, string? profile = null)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), profile);
            r.Judge = judge;
            r.Concurrency = 1;
            return r;
        }

        private static async Task CountedAsync(CancellationToken token)
        {
            EvaluationRequest plain = Request(null);
            plain.Pricing.InputPerMillionTokens = 5;
            UsageSummary without = (await RunFixture.RunAsync(plain, token).ConfigureAwait(false)).Usage;
            RecordingSubject voter = Voter();
            EvaluationRequest r = Request(Judge(voter, 1000));
            r.Pricing.InputPerMillionTokens = 5;
            UsageSummary with = (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Usage;
            int asked = voter.Received.Count;
            CoreAssert.True(asked > 0 && with.JudgeRequests == asked && with.JudgeInputTokens == asked * 100 && with.JudgeOutputTokens == asked * 7 && !with.JudgeTokensEstimated, "judge: " + with.JudgeRequests + " " + with.JudgeInputTokens + " " + with.JudgeOutputTokens);
            CoreAssert.Equal(asked * 0.107m, with.JudgeCostUsd, "cost of the judge");
            // Judged cases do not run without a judge, so the model is asked more often with one. Its fields hold only its own use.
            CoreAssert.True(with.InputTokens == with.Requests * 10 && with.EstimatedCostUsd == with.InputTokens * 5 / 1000000m && without.InputTokens == without.Requests * 10, "the model: " + with.InputTokens + " " + with.EstimatedCostUsd);
            CoreAssert.True(without.JudgeInputTokens == null && without.JudgeCostUsd == null, "no judge");
        }

        private static async Task UnknownAsync(CancellationToken token)
        {
            UsageSummary usage = (await RunFixture.RunAsync(Request(Judge(Voter())), token).ConfigureAwait(false)).Usage;
            CoreAssert.True(usage.JudgeInputTokens > 0 && usage.JudgeCostUsd == null, "an unknown price is not zero: " + usage.JudgeCostUsd);
            int n = 0;
            RecordingSubject unsure = new RecordingSubject((q, t) => Task.FromResult(new SubjectResponse { Content = Interlocked.Increment(ref n) % 2 == 1 ? "hm" : "VERDICT: PASS\nEVIDENCE: fine", Usage = new TokenUsage { InputTokens = 3, OutputTokens = 1 } }));
            usage = (await RunFixture.RunAsync(Request(Judge(unsure, 1)), token).ConfigureAwait(false)).Usage;
            CoreAssert.True(n > 1 && usage.JudgeRequests == n && usage.JudgeInputTokens == n * 3, "replies without a verdict were paid for: " + n + " " + usage.JudgeInputTokens);
            // A judge of the host that measures nothing.
            usage = (await RunFixture.RunAsync(Request(new VotingJudge("P")), token).ConfigureAwait(false)).Usage;
            CoreAssert.True(usage.JudgeRequests > 0 && usage.JudgeInputTokens == null && usage.JudgeOutputTokens == null && usage.JudgeCostUsd == null, "not measured");
        }

        private static async Task EstimatedAsync(CancellationToken token)
        {
            UsageSummary usage = (await RunFixture.RunAsync(Request(Judge(Voter(null, false), 1)), token).ConfigureAwait(false)).Usage;
            CoreAssert.True(usage.JudgeInputTokens > usage.JudgeRequests * 20 && usage.JudgeOutputTokens > 0 && usage.JudgeTokensEstimated && !usage.TokensEstimated && usage.JudgeCostUsd > 0, "estimated: " + usage.JudgeInputTokens + " " + usage.JudgeTokensEstimated);
        }

        private static async Task ResumedAsync(CancellationToken token)
        {
            MemoryJournal full = new MemoryJournal();
            EvaluationRequest r = Request(Judge(Voter(), 1000));
            r.Journal = full;
            UsageSummary whole = (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Usage;
            for (int keep = 1; keep <= full.Lines.Count; keep++)
            {
                MemoryJournal cut = new MemoryJournal();
                cut.Lines.AddRange(full.Lines.Take(keep));
                UsageSummary usage = (await SuiteValidationTests.Evaluator().ResumeAsync(Request(Judge(Voter(), 1000)), cut, null, token).ConfigureAwait(false)).Usage;
                CoreAssert.True(usage.Requests >= whole.Requests && usage.InputTokens == usage.Requests * 10, keep + ": a request that ran again is counted with its tokens: " + usage.Requests + " " + usage.InputTokens);
                CoreAssert.True(usage.JudgeRequests >= whole.JudgeRequests && usage.JudgeInputTokens == usage.JudgeRequests * 100 && usage.JudgeCostUsd == usage.JudgeRequests * 0.107m, keep + ": judge " + usage.JudgeRequests + " " + usage.JudgeInputTokens + " " + usage.JudgeCostUsd);
            }
        }

        private static async Task VotesAsync(CancellationToken token)
        {
            const string profile = "\"behavior\":{},\"judging\":{\"votes\":3}";
            MemoryJournal journal = new MemoryJournal();
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EvaluationRequest r = Request(Judge(Voter(n => { if (n == 2) stop.Cancel(); })), profile);
                r.Journal = journal;
                CoreAssert.True(!(await RunFixture.RunAsync(r, stop.Token).ConfigureAwait(false)).Complete, "cancelled between two votes");
            }
            RunJournalEntry entry = (await journal.ReadAsync(token).ConfigureAwait(false)).Single(e => e.Kind == RunJournalEntryKindEnum.Judging);
            CoreAssert.True(entry.JudgeRequests == 1 && entry.JudgeInputTokens == 100 && entry.CaseId != null && entry.Trial > 0, "the first vote is in the journal");
            RecordingSubject voter = Voter();
            UsageSummary usage = (await SuiteValidationTests.Evaluator().ResumeAsync(Request(Judge(voter), profile), journal, null, token).ConfigureAwait(false)).Usage;
            CoreAssert.Equal(voter.Received.Count + 1, usage.JudgeRequests, "requests of both parts");
            CoreAssert.Equal(usage.JudgeRequests * 100, usage.JudgeInputTokens, "tokens of both parts");
        }

        private static TaskPack Judged()
        {
            return new PackBuilder().Add("r.md", "Is it good?").Task("a", "{'type':'rubric','rubric':'r.md'}").Task("b", "{'type':'rubric','rubric':'r.md'}").Load();
        }

        private static async Task PacksAsync(CancellationToken token)
        {
            TaskPack pack = Judged();
            RecordingSubject voter = Voter();
            TaskPackEvaluator evaluator = new TaskPackEvaluator { Judge = Judge(voter, 1000) };
            PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 2 } };
            FakeAgent agent = new FakeAgent((q, n, t) => Task.FromResult("some work"));
            PackEvaluation whole = await evaluator.EvaluatePacksAsync(request, agent, token).ConfigureAwait(false);
            CoreAssert.Equal("4 400 28 0.428 False True", String.Join(" ", whole.JudgeRequests, whole.JudgeInputTokens, whole.JudgeOutputTokens, whole.JudgeCostUsd, whole.JudgeTokensEstimated, whole.TokensEstimated), "judge of the tasks");
            CoreAssert.True(whole.InputTokens > 0 && whole.InputTokens < 400 && whole.CostUsd == null, "the agent's own tokens: " + whole.InputTokens);
            request.Finished = whole.Packs[0].Tasks.SelectMany(t => t.Trials).Take(3).ToList();
            PackEvaluation again = await evaluator.EvaluatePacksAsync(request, agent, token).ConfigureAwait(false);
            CoreAssert.True(voter.Received.Count == 5 && again.JudgeRequests == 4 && again.JudgeInputTokens == 400 && again.JudgeCostUsd == 0.428m, "tasks from before: " + again.JudgeRequests + " " + again.JudgeInputTokens);
        }

        private static async Task PartialPacksAsync(CancellationToken token)
        {
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                TaskPack pack = Judged();
                TaskPackEvaluator evaluator = new TaskPackEvaluator { Judge = Judge(Voter()) };
                FakeAgent agent = new FakeAgent(async (q, n, t) =>
                {
                    if (n == 3)
                    {
                        await stop.CancelAsync().ConfigureAwait(false);
                        t.ThrowIfCancellationRequested();
                    }
                    return "some work";
                }) { Usage = new TokenUsage { InputTokens = 50, OutputTokens = 5 } };
                PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 2, Concurrency = 1 }, ReturnsPartialResult = true };
                PackEvaluation part = await evaluator.EvaluatePacksAsync(request, agent, stop.Token).ConfigureAwait(false);
                CoreAssert.Equal("False 2 100 200 4", String.Join(" ", part.Complete, part.Packs[0].Tasks.Sum(t => t.Trials.Count), part.InputTokens, part.JudgeInputTokens, part.PlannedTrials), "what finished");
                CoreAssert.True(!String.IsNullOrEmpty(part.StopReason), "a reason");
                // Cancelled before it began, with trials from before.
                request.Finished = part.Packs[0].Tasks.SelectMany(t => t.Trials).ToList();
                CoreAssert.Equal(100L, (await evaluator.EvaluatePacksAsync(request, agent, stop.Token).ConfigureAwait(false)).InputTokens, "nothing new, nothing lost");
                request.ReturnsPartialResult = false;
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => evaluator.EvaluatePacksAsync(request, agent, stop.Token), "throws by default").ConfigureAwait(false);
            }
        }
    }
}
