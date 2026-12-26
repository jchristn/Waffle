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
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The limits of a run count the judge, unless told not to: no request of it passes a limit, and no answer gets a wrong
    /// score because there was no room to judge it.
    /// </summary>
    public static class JudgeLimitTests
    {
        private const string _Suite = "JudgeLimits";
        // The fixture has 8 cases, two of them judged. The model uses 12 tokens for each, the judge 107 for a verdict.
        private const long _Model = 8 * 12;
        private const long _All = _Model + 2 * 107;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Limits that count the judge", new List<TestCaseDescriptor>
            {
                Case("Requests", "Every request limit holds for the model and the judge together, and a higher one finishes the run", RequestsAsync),
                Case("Tokens", "Every token limit holds with every concurrency, and a higher one finishes the run", TokensAsync),
                Case("Cost", "The judge counts toward a cost limit at its own prices", CostAsync),
                Case("Excluded", "With includeJudge false only the model counts, in a request and in a profile", ExcludedAsync),
                Case("PerPlace", "A limit follows the includeJudge of its place, and one given for the run replaces it", PerPlaceAsync),
                Case("Unpriced", "A cost limit warns about a judge without prices, whose tokens and requests still count", UnpricedAsync),
                Case("Messages", "A reached limit says whether the judge was counted, when there was one", MessagesAsync),
                Case("Named", "Judges named by a profile count, each at its own prices", NamedAsync),
                Case("Own", "A judge of the host that does not ask for room is counted after its verdict", OwnAsync),
                Case("Votes", "Every vote and every repeated request of a judge needs room", VotesAsync),
                Case("Limiter", "Trials and their judges do not wait for each other for ever", LimiterAsync),
                Case("Resumed", "What the judge used before counts after a resume", ResumedAsync),
                Case("Steps", "The steps after the cases get what the cases and their judge left", StepsAsync),
                Case("Plan", "The estimate has the judge apart, and the warning follows the setting", PlanAsync),
                Case("Packs", "A task without room for its judge is not graded, and runs again", PacksAsync),
                Case("PacksExcluded", "Packs leave the judge out when told to, and warn when it has no prices", PacksExcludedAsync),
                Case("Totals", "Results have the totals with the judge and without it", Totals)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            // A deadlock must be a failure, not a test program that never ends.
            return new TestCaseDescriptor(_Suite, id, name, t => body(t).WaitAsync(TimeSpan.FromSeconds(60), t));
        }

        private static void False(bool value, string what)
        {
            CoreAssert.True(!value, what);
        }

        private static bool Has(IEnumerable<ReportMessage>? messages, string code)
        {
            return messages != null && messages.Any(m => m.Code == code);
        }

        private static RecordingSubject Voter(string reply = "VERDICT: PASS\nEVIDENCE: fine")
        {
            return new RecordingSubject(async (q, t) =>
            {
                await Task.Delay(1, t).ConfigureAwait(false);
                return new SubjectResponse { Content = reply, Usage = new TokenUsage { InputTokens = 100, OutputTokens = 7 } };
            });
        }

        private static SubjectJudge Judge(RecordingSubject voter, decimal? price = null)
        {
            return new SubjectJudge(voter, new JudgeOptions { MaxTokens = 16, Pricing = new PricingSettings { InputPerMillionTokens = price, OutputPerMillionTokens = price } }) { RetryBaseDelayMs = 0 };
        }

        private static EvaluationRequest Request(IJudge? judge, string? profile = null, int concurrency = 1)
        {
            EvaluationRequest r = RunFixture.Request(new RecordingSubject(), profile);
            r.Judge = judge;
            r.Concurrency = concurrency;
            r.Sampling.MaxTokens = 16;
            return r;
        }

        // Every judged answer in the report has its verdict. One without counts as not run.
        private static void OnlyWholeTrials(EvaluationReport report, string what)
        {
            foreach (TrialResult t in RunFixture.Trials(report, "writing.j"))
                CoreAssert.True(t.Status == TrialStatusEnum.NotRun ? t.Checks.Count == 0 && t.Score == 0 : t.Checks.Count > 0 && t.Checks.All(c => c.Status == CheckStatusEnum.Passed), what + ": a judged answer without a verdict is in the report as " + t.Status + " " + String.Join(",", t.Checks.Select(c => c.Status)));
        }

        private static ReportMessage? Reached(EvaluationReport report)
        {
            return report.Messages?.FirstOrDefault(m => m.Code == ReportMessageCodes.BudgetReached);
        }

        // Runs with a limit, checks that it held, and finishes the run without one.
        private static async Task<EvaluationReport> HoldsAsync(Func<EvaluationRequest> request, Action<EvaluationRequest> limit, Func<UsageSummary, decimal?> used, decimal most, string what, CancellationToken token)
        {
            MemoryJournal journal = new MemoryJournal();
            EvaluationRequest r = request();
            limit(r);
            r.Journal = journal;
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True((used(report.Usage) ?? 0) <= most, what + ": " + used(report.Usage) + " used of " + most);
            OnlyWholeTrials(report, what);
            if (report.Complete) return report;
            ReportMessage? reached = Reached(report);
            CoreAssert.True(reached != null && reached.Parameters["judge"] == "included", what + ": " + report.IncompleteReason);
            EvaluationReport rest = await SuiteValidationTests.Evaluator().ResumeAsync(request(), journal, null, token).ConfigureAwait(false);
            CoreAssert.True(rest.Complete && rest.Overall.Score == 1 && rest.Cases.Sum(c => c.Trials.Count) == 8, what + ": after a resume " + rest.Overall.Score + " " + rest.IncompleteReason);
            OnlyWholeTrials(rest, what);
            return report;
        }

        private static async Task RequestsAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 8 })
            {
                for (int limit = 1; limit <= 11; limit++)
                {
                    EvaluationReport r = await HoldsAsync(() => Request(Judge(Voter()), null, concurrency), q => q.MaxRequests = limit, u => u.RequestsWithJudge, limit, limit + " requests, concurrency " + concurrency, token).ConfigureAwait(false);
                    CoreAssert.Equal(limit >= 10, r.Complete, limit + " requests complete the run, concurrency " + concurrency);
                }
            }
        }

        private static async Task TokensAsync(CancellationToken token)
        {
            foreach (int concurrency in new[] { 1, 4, 32 })
            {
                for (long limit = 40; limit <= 800; limit += 95)
                {
                    EvaluationReport r = await HoldsAsync(() => Request(Judge(Voter()), null, concurrency), q => q.MaxTokensTotal = limit, u => u.TokensWithJudge, limit, limit + " tokens, concurrency " + concurrency, token).ConfigureAwait(false);
                    // The estimate of a judge request is above what it uses, so a run needs some room beyond its real use.
                    if (limit > _All + 300) CoreAssert.True(r.Complete && r.Usage.TokensWithJudge == _All, limit + " tokens are enough: " + r.IncompleteReason);
                    if (limit < _All) False(r.Complete, limit + " tokens are too few");
                }
            }
        }

        private static async Task CostAsync(CancellationToken token)
        {
            // The model costs a dollar for a million tokens and the judge a thousand, so nearly all of the cost is the judge's.
            EvaluationRequest Priced(int concurrency)
            {
                EvaluationRequest r = Request(Judge(Voter(), 1000), null, concurrency);
                r.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
                return r;
            }
            decimal all = 0.000096m + 0.214m;
            foreach (int concurrency in new[] { 1, 8 })
            {
                foreach (decimal limit in new[] { 0.00005m, 0.05m, 0.1m, 0.2m, 0.9m })
                {
                    EvaluationReport r = await HoldsAsync(() => Priced(concurrency), q => q.MaxCostUsd = limit, u => u.CostUsdWithJudge, limit, limit + " USD, concurrency " + concurrency, token).ConfigureAwait(false);
                    CoreAssert.Equal(limit > all, r.Complete, limit + " USD complete the run: " + r.IncompleteReason);
                    if (r.Complete) CoreAssert.Equal(all, r.Usage.CostUsdWithJudge, "cost with the judge");
                }
            }
        }

        private static async Task ExcludedAsync(CancellationToken token)
        {
            foreach (bool profile in new[] { false, true })
            {
                RecordingSubject voter = Voter();
                EvaluationRequest r = Request(Judge(voter, 1000), profile ? "\"behavior\":{}" : null);
                if (profile) r.Profile = RunFixture.Profile("\"behavior\":{}", "\"limits\":{\"maxRequests\":8,\"maxTokens\":120,\"maxCostUsd\":0.001,\"includeJudge\":false},");
                else
                {
                    r.MaxRequests = 8;
                    r.MaxTokensTotal = 120;
                    r.MaxCostUsd = 0.001m;
                    r.LimitsIncludeJudge = false;
                }
                r.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(report.Complete && voter.Received.Count == 2 && report.Usage.Requests == 8, "limits that fit the model alone, profile " + profile + ": " + report.IncompleteReason);
                // The same limits stop a run that counts the judge.
                r = Request(Judge(Voter(), 1000));
                r.MaxRequests = 8;
                False((await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Complete, "8 requests with the judge");
            }
        }

        private static async Task PerPlaceAsync(CancellationToken token)
        {
            async Task<bool> CompleteAsync(string defaults, string step, Action<EvaluationRequest>? change = null)
            {
                EvaluationRequest r = Request(Judge(Voter()), "\"behavior\":{}");
                r.Profile = RunFixture.Profile("\"behavior\":{\"limits\":{" + step + "}}", "\"limits\":{" + defaults + "},");
                change?.Invoke(r);
                return (await RunFixture.RunAsync(r, token).ConfigureAwait(false)).Complete;
            }

            False(await CompleteAsync("\"maxRequests\":9", "\"maxRequests\":8,\"includeJudge\":false").ConfigureAwait(false), "the limit of the run counts the judge");
            CoreAssert.True(await CompleteAsync("\"maxRequests\":10", "\"maxRequests\":8,\"includeJudge\":false").ConfigureAwait(false), "that of the step does not");
            False(await CompleteAsync("\"maxRequests\":8,\"includeJudge\":false", "\"maxRequests\":9,\"includeJudge\":true").ConfigureAwait(false), "the other way round");
            CoreAssert.True(await CompleteAsync("\"maxRequests\":1", "\"maxRequests\":1", r => { r.MaxRequests = 8; r.LimitsIncludeJudge = false; }).ConfigureAwait(false), "both given for the run");
        }

        private static async Task UnpricedAsync(CancellationToken token)
        {
            EvaluationRequest Costly(decimal? price, bool? include)
            {
                EvaluationRequest r = Request(Judge(Voter(), price));
                r.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
                r.MaxCostUsd = 1;
                r.LimitsIncludeJudge = include;
                return r;
            }

            EvaluationReport report = await RunFixture.RunAsync(Costly(null, null), token).ConfigureAwait(false);
            ReportMessage warning = report.Messages!.Single(m => m.Code == ReportMessageCodes.JudgeUnpriced);
            CoreAssert.True(report.Complete && warning.Parameters["model"] == "recorded" && report.Warnings.Contains(warning.Text), "warning of the run: " + warning.Text);
            CoreAssert.True(report.Usage.CostUsdWithJudge == null && report.Usage.EstimatedCostUsd == 0.000096m, "an unknown cost does not hide the known one");
            EvaluationPlan plan = await SuiteValidationTests.Evaluator().PlanAsync(Costly(null, null), token).ConfigureAwait(false);
            CoreAssert.True(plan.Messages!.Any(m => m.Code == ReportMessageCodes.JudgeUnpriced) && plan.EstimatedJudgeCostUsd == null && plan.EstimatedJudgeRequests == 2, "warning of the plan");
            foreach (EvaluationRequest quiet in new[] { Costly(1, null), Costly(null, false) })
                False(Has((await RunFixture.RunAsync(quiet, token).ConfigureAwait(false)).Messages, ReportMessageCodes.JudgeUnpriced), "no warning when it does not matter");
            EvaluationRequest free = Costly(null, null);
            free.MaxCostUsd = null;
            False(Has((await RunFixture.RunAsync(free, token).ConfigureAwait(false)).Messages, ReportMessageCodes.JudgeUnpriced), "no cost limit, no warning");
            EvaluationRequest tight = Costly(null, null);
            tight.MaxRequests = 9;
            False((await RunFixture.RunAsync(tight, token).ConfigureAwait(false)).Complete, "requests of a judge without prices count");
        }

        private static async Task MessagesAsync(CancellationToken token)
        {
            foreach (bool? include in new bool?[] { null, true, false })
            {
                EvaluationRequest r = Request(Judge(Voter()));
                r.MaxRequests = 3;
                r.LimitsIncludeJudge = include;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                string expected = include == false ? "the judge not included" : "the judge included";
                CoreAssert.True(!report.Complete && report.IncompleteReason!.Contains(expected, StringComparison.Ordinal), include + ": " + report.IncompleteReason);
                CoreAssert.Equal(include == false ? "excluded" : "included", Reached(report)!.Parameters["judge"], "parameter");
            }
            EvaluationRequest alone = Request(null);
            alone.MaxRequests = 3;
            EvaluationReport none = await RunFixture.RunAsync(alone, token).ConfigureAwait(false);
            CoreAssert.True(!none.Complete && !none.IncompleteReason!.Contains("judge", StringComparison.Ordinal) && !Reached(none)!.Parameters.ContainsKey("judge"), "without a judge: " + none.IncompleteReason);
        }

        private static async Task NamedAsync(CancellationToken token)
        {
            const string profile = "\"behavior\":{},\"judging\":{\"dimensions\":{\"writing\":{\"judge\":\"strict\"}}}";
            EvaluationRequest Named(decimal? price)
            {
                EvaluationRequest r = Request(Judge(Voter(), 1), profile);
                r.Judges["strict"] = Judge(Voter(), price);
                r.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
                return r;
            }

            EvaluationReport cheap = await HoldsAsync(() => Named(1000), q => q.MaxCostUsd = 0.15m, u => u.CostUsdWithJudge, 0.15m, "a named judge", token).ConfigureAwait(false);
            False(cheap.Complete, "the prices of the named judge count, not those of the main one");
            EvaluationReport few = await HoldsAsync(() => Named(1000), q => q.MaxRequests = 9, u => u.RequestsWithJudge, 9, "requests of a named judge", token).ConfigureAwait(false);
            False(few.Complete, "requests of a named judge count");
            EvaluationRequest unpriced = Named(null);
            unpriced.MaxCostUsd = 1;
            EvaluationReport warned = await RunFixture.RunAsync(unpriced, token).ConfigureAwait(false);
            CoreAssert.True(warned.Complete && warned.Messages!.Count(m => m.Code == ReportMessageCodes.JudgeUnpriced) == 1, "the named judge has no prices");
        }

        private static async Task OwnAsync(CancellationToken token)
        {
            VotingJudge judge = new VotingJudge("P");
            EvaluationRequest r = Request(judge);
            r.MaxRequests = 10;
            EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            CoreAssert.True(report.Complete && judge.Requests == 2, "each verdict counts as a request: " + report.IncompleteReason);
            for (int limit = 1; limit < 10; limit++)
            {
                judge = new VotingJudge("P");
                r = Request(judge);
                r.MaxRequests = limit;
                report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(!report.Complete && report.Usage.Requests + judge.Requests <= limit, limit + ": " + report.Usage.Requests + " and " + judge.Requests);
                OnlyWholeTrials(report, "limit " + limit);
            }
        }

        private static async Task VotesAsync(CancellationToken token)
        {
            const string profile = "\"behavior\":{},\"judging\":{\"votes\":3}";
            // 8 of the model and 3 votes for each of 2 answers.
            for (int limit = 8; limit <= 14; limit++)
            {
                EvaluationReport r = await HoldsAsync(() => Request(Judge(Voter()), profile, 4), q => q.MaxRequests = limit, u => u.RequestsWithJudge, limit, "votes with " + limit, token).ConfigureAwait(false);
                CoreAssert.Equal(limit >= 14, r.Complete, "votes with " + limit);
            }
            // A judge whose replies have no verdict is asked again, and those requests need room too.
            RecordingSubject unsure = Voter("hm");
            EvaluationRequest q2 = Request(Judge(unsure));
            q2.MaxRequests = 9;
            EvaluationReport report = await RunFixture.RunAsync(q2, token).ConfigureAwait(false);
            CoreAssert.True(!report.Complete && report.Usage.Requests + unsure.Received.Count <= 9, "repeated requests: " + report.Usage.Requests + " and " + unsure.Received.Count);
        }

        private static async Task LimiterAsync(CancellationToken token)
        {
            foreach (int places in new[] { 1, 2 })
            {
                HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(places, places);
                EvaluationRequest r = Request(Judge(Voter()), "\"behavior\":{},\"judging\":{\"votes\":3}", 16);
                r.Variants = 9;
                r.Limiter = limiter;
                // Room for one request of the judge at a time, or for a few of the model.
                r.MaxTokensTotal = 9 * _Model / 2 + 27 * 107 + 400;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                CoreAssert.True(report.Complete, places + " places: " + report.IncompleteReason);
                CoreAssert.Equal(27L, report.Usage.JudgeRequests, "votes with " + places + " places");
            }
        }

        private static async Task ResumedAsync(CancellationToken token)
        {
            MemoryJournal full = new MemoryJournal();
            EvaluationRequest r = Request(Judge(Voter()));
            r.Journal = full;
            await RunFixture.RunAsync(r, token).ConfigureAwait(false);
            for (int keep = 1; keep < full.Lines.Count; keep++)
            {
                MemoryJournal cut = new MemoryJournal();
                cut.Lines.AddRange(full.Lines.Take(keep));
                List<RunJournalEntry> entries = await cut.ReadAsync(token).ConfigureAwait(false);
                // With every trial done there is nothing left to refuse.
                if (entries.Count(e => e.Kind == RunJournalEntryKindEnum.Trial) == 8) break;
                long before = entries.Count(e => e.Kind == RunJournalEntryKindEnum.Attempt) + entries.Sum(e => (long)(e.JudgeRequests ?? 0));
                EvaluationRequest again = Request(Judge(Voter()));
                again.MaxRequests = 9;
                EvaluationReport report = await SuiteValidationTests.Evaluator().ResumeAsync(again, cut, null, token).ConfigureAwait(false);
                // Nothing more is sent, also when the first part had used more than the new limit.
                CoreAssert.True(!report.Complete && report.Usage.RequestsWithJudge <= Math.Max(9, before), keep + ": " + report.Usage.RequestsWithJudge + " requests in both parts, " + report.IncompleteReason);
                OnlyWholeTrials(report, keep + " lines");
            }
        }

        private static async Task StepsAsync(CancellationToken token)
        {
            foreach (bool? include in new bool?[] { null, false })
            {
                EvaluationRequest r = Request(Judge(Voter()), "\"behavior\":{},\"performance\":{}");
                r.Performance = new PerformanceRequest { Settings = new RunSettings { WarmupIterations = 0, Repetitions = 1, InputTokens = new List<int> { 10 }, OutputTokens = 16, ConcurrencyLevels = new List<int> { 1 } } };
                r.LimitsCoverSteps = true;
                r.MaxRequests = 10;
                r.LimitsIncludeJudge = include;
                EvaluationReport report = await RunFixture.RunAsync(r, token).ConfigureAwait(false);
                // The cases use 8 requests and their judge 2. Only when the judge is left out is something left to measure with.
                CoreAssert.Equal(include == false ? 2L : 0L, report.Performance?.Usage.Requests ?? 0, "requests left for the measurements, judge " + include);
            }
        }

        private static async Task PlanAsync(CancellationToken token)
        {
            EvaluationRequest Planned(long limit, bool? include)
            {
                EvaluationRequest r = Request(Judge(Voter(), 1000));
                r.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
                r.MaxRequests = limit;
                r.LimitsIncludeJudge = include;
                return r;
            }

            WaffleEvaluator evaluator = SuiteValidationTests.Evaluator();
            EvaluationPlan plan = await evaluator.PlanAsync(Planned(9, null), token).ConfigureAwait(false);
            CoreAssert.True(plan.EstimatedRequests == 8 && plan.EstimatedJudgeRequests == 2 && plan.EstimatedJudgeInputTokens > 0 && plan.EstimatedJudgeOutputTokens > 0, "estimates: " + plan.EstimatedRequests + " " + plan.EstimatedJudgeRequests);
            CoreAssert.Equal((plan.EstimatedJudgeInputTokens + plan.EstimatedJudgeOutputTokens) / 1000m, plan.EstimatedJudgeCostUsd, "at the prices of the judge");
            ReportMessage tight = plan.Messages!.Single(m => m.Code == ReportMessageCodes.BudgetTight);
            CoreAssert.True(tight.Parameters["judge"] == "included" && tight.Parameters["requests"] == "10", tight.Text);
            False(Has((await evaluator.PlanAsync(Planned(9, false), token).ConfigureAwait(false)).Messages, ReportMessageCodes.BudgetTight), "9 are enough for the model");
            CoreAssert.Equal("excluded", (await evaluator.PlanAsync(Planned(7, false), token).ConfigureAwait(false)).Messages!.Single(m => m.Code == ReportMessageCodes.BudgetTight).Parameters["judge"], "7 are not");
            EvaluationPlan alone = await evaluator.PlanAsync(Request(null), token).ConfigureAwait(false);
            CoreAssert.True(alone.EstimatedJudgeRequests == 0 && alone.EstimatedJudgeCostUsd == null, "no judge, no estimate");
        }

        private static TaskPack Judged()
        {
            return new PackBuilder().Add("r.md", "Is it good?").Task("a", "{'type':'rubric','rubric':'r.md'}").Task("b", "{'type':'rubric','rubric':'r.md'}").Load();
        }

        private static FakeAgent Agent()
        {
            return new FakeAgent((q, n, t) => Task.FromResult("some work")) { Usage = new TokenUsage { InputTokens = 50, OutputTokens = 5 } };
        }

        private static async Task PacksAsync(CancellationToken token)
        {
            TaskPack pack = Judged();
            foreach (int concurrency in new[] { 1, 4 })
            {
                for (int limit = 1; limit <= 9; limit++)
                {
                    RecordingSubject voter = Voter();
                    TaskPackEvaluator evaluator = new TaskPackEvaluator { Judge = Judge(voter, 1000) };
                    PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 2, Concurrency = concurrency, Limits = new RunLimits { MaxRequests = limit } } };
                    string what = limit + " requests, concurrency " + concurrency;
                    PackEvaluation part = await evaluator.EvaluatePacksAsync(request, Agent(), token).ConfigureAwait(false);
                    List<TaskResult> trials = part.Packs[0].Tasks.SelectMany(t => t.Trials).ToList();
                    CoreAssert.True(part.RequestsWithJudge <= limit, what + ": " + part.Requests + " and " + part.JudgeRequests);
                    CoreAssert.Equal(limit >= 8, part.Complete, what + ": " + part.StopReason);
                    CoreAssert.True(trials.All(t => t.BudgetReached ? t.Outcome == TaskOutcomeEnum.NotGraded : t.Outcome == TaskOutcomeEnum.Passed), what + ": " + String.Join(",", trials.Select(t => t.Outcome)));
                    if (part.Complete) continue;
                    CoreAssert.True(part.StopReason!.EndsWith("the judge included", StringComparison.Ordinal), what + ": " + part.StopReason);
                    // Only the trials without a verdict run again, and what they used stays counted.
                    request.Settings.Limits = null;
                    request.Finished = trials;
                    FakeAgent agent = Agent();
                    PackEvaluation rest = await evaluator.EvaluatePacksAsync(request, agent, token).ConfigureAwait(false);
                    CoreAssert.True(rest.Complete && rest.Packs[0].Tasks.SelectMany(t => t.Trials).Count(t => t.Outcome == TaskOutcomeEnum.Passed) == 4, what + ", resumed: " + rest.StopReason);
                    CoreAssert.Equal(4L + trials.Count(t => t.BudgetReached), rest.Requests, what + ": requests of both parts");
                }
            }
        }

        private static async Task PacksExcludedAsync(CancellationToken token)
        {
            TaskPack pack = Judged();
            RunLimits limits = new RunLimits { MaxRequests = 4, IncludeJudge = false };
            PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { pack }, Settings = new RunSettings { Trials = 2, Limits = limits } };
            PackEvaluation all = await new TaskPackEvaluator { Judge = Judge(Voter()) }.EvaluatePacksAsync(request, Agent(), token).ConfigureAwait(false);
            CoreAssert.True(all.Complete && all.Requests == 4 && all.JudgeRequests == 4, "4 requests of the agent: " + all.StopReason);
            limits.MaxRequests = 3;
            PackEvaluation few = await new TaskPackEvaluator { Judge = Judge(Voter()) }.EvaluatePacksAsync(request, Agent(), token).ConfigureAwait(false);
            CoreAssert.True(!few.Complete && few.StopReason!.EndsWith("the judge not included", StringComparison.Ordinal), few.StopReason ?? "complete");
            request.Settings.Limits = new RunLimits { MaxCostUsd = 5 };
            request.Pricing = new PricingSettings { InputPerMillionTokens = 1, OutputPerMillionTokens = 1 };
            PackEvaluation unpriced = await new TaskPackEvaluator { Judge = Judge(Voter()) }.EvaluatePacksAsync(request, Agent(), token).ConfigureAwait(false);
            CoreAssert.True(unpriced.Complete && unpriced.Warnings.Any(w => w.Contains("price", StringComparison.Ordinal)), "a judge without prices: " + String.Join(" / ", unpriced.Warnings));
            CoreAssert.True(unpriced.CostUsd > 0 && unpriced.CostUsdWithJudge == null, "the cost of the agent stays known");
        }

        private static Task Totals(CancellationToken token)
        {
            UsageSummary u = new UsageSummary { InputTokens = 10, OutputTokens = 5, Requests = 3, EstimatedCostUsd = 1 };
            CoreAssert.Equal("15 15 3 1", String.Join(" ", u.TokensWithJudge, u.TokensWithoutJudge, u.RequestsWithJudge, u.CostUsdWithJudge), "no judge");
            u.JudgeRequests = 2;
            u.JudgeInputTokens = 100;
            u.JudgeOutputTokens = 7;
            CoreAssert.True(u.TokensWithJudge == 122 && u.TokensWithoutJudge == 15 && u.RequestsWithJudge == 5 && u.CostUsdWithJudge == null, "a judge without prices");
            u.JudgeCostUsd = 0.5m;
            CoreAssert.Equal(1.5m, u.CostUsdWithJudge, "both known");
            u.EstimatedCostUsd = null;
            CoreAssert.True(u.CostUsdWithJudge == null, "the cost of the model is not known");
            u.InputTokens = Int64.MaxValue;
            CoreAssert.Equal(Int64.MaxValue, u.TokensWithJudge, "no overflow");
            return Task.CompletedTask;
        }
    }
}
