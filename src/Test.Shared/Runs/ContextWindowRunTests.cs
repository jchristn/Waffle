namespace Test.Shared.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Journaling;
    using Waffle.Performance;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Prompts that do not fit the context window: left out before the run, or found by the tokens that the server reports.
    /// </summary>
    public static class ContextWindowRunTests
    {
        private const string _Suite = "ContextWindowRuns";
        private const int _Window = 16384;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Prompts and the context window", new List<TestCaseDescriptor>
            {
                Case("Estimate", "Tokens are estimated from words, numbers and signs", Estimate),
                Case("Room", "The room for a reply follows the window and the limit on output tokens", Room),
                Case("Fit", "A case fits when its prompt and the room are at most the window", Fit),
                Case("FirstRequest", "A first request is cut when far fewer tokens are counted than it has", FirstRequest),
                Case("ToolRounds", "Within a tool conversation the count has to grow with the text", ToolRounds),
                Case("OtherCounts", "Counts of only new text, small counts and cached tokens are no cut", OtherCounts),
                Case("Limit", "The model's maximum is the upper bound of what a server says", Limit),
                new TestCaseDescriptor(_Suite, "Loaded", "Cases that do not fit are not applicable, and the run says how many and which window", LoadedAsync),
                new TestCaseDescriptor(_Suite, "FirstRun", "Of a model that is not loaded, the run finds the real window and not the maximum", FirstRunAsync),
                new TestCaseDescriptor(_Suite, "LoadFails", "When the model cannot be loaded, the run goes on with what is known", LoadFailsAsync),
                new TestCaseDescriptor(_Suite, "Silent", "A server that hides its window and cuts prompts is found by its counts", SilentAsync),
                new TestCaseDescriptor(_Suite, "OneTrial", "One cut trial leaves the whole case out", OneTrialAsync),
                new TestCaseDescriptor(_Suite, "ToolRun", "A prompt that is cut in the middle of a tool conversation ends the trial without a grade", ToolRunAsync),
                new TestCaseDescriptor(_Suite, "Plan", "A plan asks for the window but does not load the model", PlanAsync),
                new TestCaseDescriptor(_Suite, "Configured", "The configured limit stays the upper limit", ConfiguredAsync),
                new TestCaseDescriptor(_Suite, "SameCases", "Models with different windows get the same cases", SameCasesAsync),
                new TestCaseDescriptor(_Suite, "Resume", "A resumed run keeps the window and asks for none", ResumeAsync),
                new TestCaseDescriptor(_Suite, "OldJournal", "A journal without a window resumes without one", OldJournalAsync),
                new TestCaseDescriptor(_Suite, "Replay", "Judging again keeps what was not applicable", ReplayAsync),
                new TestCaseDescriptor(_Suite, "Faults", "A source that fails or returns null does not stop a run, and a cancellation does", FaultsAsync),
                new TestCaseDescriptor(_Suite, "RankingWindow", "All cases of the ranking fit the window that the documents recommend", RankingWindowAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return Task.CompletedTask;
            });
        }

        private static EvaluationRequest Request(int trials = 1)
        {
            EvaluationRequest r = FlawRunner.Request(new List<string> { "context.needle.depth" }, 6, trials);
            r.MaxContextTokens = 32768;
            r.RetryBaseDelayMs = 0;
            return r;
        }

        private static async Task<Dictionary<string, string>> AnswersAsync(CancellationToken token)
        {
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(Request(), token).ConfigureAwait(false);
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (PlannedCase c in plan.Cases) ret[c.Case.Sessions[0].Turns[0].User] = c.Case.Sessions[0].Turns[0].Reference.Text;
            return ret;
        }

        private static OllamaSubject Subject(StubOllama server)
        {
            return new OllamaSubject(new ApiSubjectOptions { Endpoint = new Uri(server.Server.BaseUrl), Model = StubOllama.Model });
        }

        private static async Task<EvaluationReport> RunAsync(StubOllama server, EvaluationRequest request, CancellationToken token)
        {
            using (OllamaSubject subject = Subject(server))
            {
                request.Subject = subject;
                return await new WaffleEvaluator().RunAsync(request, null, token).ConfigureAwait(false);
            }
        }

        private static List<CaseResult> Long(EvaluationReport report)
        {
            return report.Cases.Where(c => c.PromptTooLong).ToList();
        }

        // Cases above the configured limit are left out for another reason.
        private static List<CaseResult> Fitting(EvaluationReport report)
        {
            return report.Cases.Where(c => !c.PromptTooLong && !(c.Reason ?? "").Contains("above the limit of", StringComparison.Ordinal)).ToList();
        }

        private static string? Parameter(EvaluationReport report, string code, string name)
        {
            return (report.Messages ?? new List<ReportMessage>()).SingleOrDefault(m => m.Code == code)?.Parameters[name];
        }

        // What must hold of every run in which long cases were kept from the score.
        private static void Honest(EvaluationReport report, string what)
        {
            List<CaseResult> left = Long(report);
            CoreAssert.True(report.Complete && left.Count > 0 && left.Count < report.Cases.Count, what + ": " + left.Count + " of " + report.Cases.Count + " left out");
            CoreAssert.True(left.All(c => c.Status == "notApplicable" && c.Score == null && !String.IsNullOrEmpty(c.Reason)), what + ": the cases that were left out");
            List<CaseResult> others = Fitting(report);
            CoreAssert.True(others.Count > 0 && others.All(c => c.Status == "graded" && c.Score == 1), what + ": the others are graded and right");
            DimensionResult d = report.Dimensions.Single();
            CoreAssert.True(d.Score == 1 && d.NotApplicable == report.Cases.Count - others.Count && d.Errors == 0 && d.Cases == others.Count, what + ": the dimension");
        }

        private static void Estimate()
        {
            Dictionary<string, long> texts = new Dictionary<string, long> { { "", 0 }, { "word", 1 }, { "two words", 2 }, { "internationalization", 3 }, { "123456", 3 }, { "a, b.", 4 }, { "a\n\n\nb", 3 }, { "a    b", 3 }, { "\u65e5\u672c", 2 } };
            foreach (KeyValuePair<string, long> t in texts) CoreAssert.Equal(t.Value, PromptTokens.Estimate(t.Key), "'" + t.Key + "'");
            CoreAssert.Equal(0L, PromptTokens.Estimate(null), "null");
            List<ChatMessage> messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "two words" }, new ChatMessage { Role = MessageRoleEnum.Assistant, Content = "a reply that may hold thoughts which the server drops" } };
            CoreAssert.Equal(2L, PromptTokens.Given(messages), "replies of the model are not counted");
        }

        private static void Room()
        {
            CoreAssert.Equal("1024 1024 2048 4096 4096", String.Join(" ", new int[] { 1, 8192, 16384, 32768, 1000000 }.Select(w => WindowFit.Room(w, null))), "by window");
            CoreAssert.Equal("200 2048 1", String.Join(" ", new int[] { 200, 9000, 0 }.Select(m => WindowFit.Room(16384, m))), "by output limit");
        }

        private static CaseInstance OfTokens(int tokens)
        {
            CaseInstance ret = new CaseInstance();
            SessionScript s = new SessionScript();
            s.Turns.Add(new TurnScript { User = String.Concat(Enumerable.Repeat("a ", tokens)) });
            ret.Sessions.Add(s);
            return ret;
        }

        private static TemplateSettings Settings()
        {
            return new TemplateSettings("context.x", "context", "context.x", new RunSettings(), new RunSettings(), null, false);
        }

        private static void Fit()
        {
            ContextWindowFinding window = new ContextWindowFinding { Kind = ContextWindowKindEnum.Served, Tokens = 8192, Source = "/api/ps context_length" };
            TemplateSettings settings = Settings();
            CoreAssert.True(WindowFit.Reason(OfTokens(8192 - 1024), window, settings) == null, "exactly full");
            string? reason = WindowFit.Reason(OfTokens(8192 - 1023), window, settings);
            CoreAssert.Equal("does not fit the context window of 8192 tokens (/api/ps context_length): the prompt has about 7169 tokens, and the reply needs room for 1024", reason, "one token more");
            CoreAssert.True(WindowFit.Reason(OfTokens(100000), null, settings) == null, "without a window every case fits");

            CaseInstance tools = OfTokens(4000);
            tools.Sessions[0].Tools = new ToolEnvironment();
            tools.Sessions[0].Tools!.Files["a.txt"] = String.Concat(Enumerable.Repeat("b ", 4000));
            CoreAssert.True(WindowFit.Reason(tools, window, settings) != null, "files that the model may read are a part of the conversation");
            CaseInstance sessions = OfTokens(5000);
            sessions.Sessions.Add(OfTokens(5000).Sessions[0]);
            CoreAssert.True(WindowFit.Reason(sessions, window, settings) == null, "sessions do not add up");
        }

        private static List<ChatMessage> History(params int[] sizes)
        {
            return sizes.Select((n, i) => new ChatMessage { Role = i == 0 ? MessageRoleEnum.User : MessageRoleEnum.Tool, Content = String.Concat(Enumerable.Repeat("a ", n)) }).ToList();
        }

        private static bool Cut(PromptWatch watch, List<ChatMessage> history, int turn, int? tokens, int? cached = null)
        {
            try
            {
                watch.Check(null, history, turn, tokens == null ? null : new TokenUsage { InputTokens = tokens.Value, CachedInputTokens = cached });
                return false;
            }
            catch (PromptCutException ex)
            {
                CoreAssert.True(ex.Message.Contains("a part of the prompt was cut", StringComparison.Ordinal), ex.Message);
                return true;
            }
        }

        private static void FirstRequest()
        {
            CoreAssert.True(Cut(new PromptWatch(true), History(22000), 0, 8194), "the prompt of the pilot");
            CoreAssert.True(!Cut(new PromptWatch(true), History(22000), 0, 13201) && Cut(new PromptWatch(true), History(22000), 0, 13199), "the limit of 60%");
            CoreAssert.True(!Cut(new PromptWatch(true), History(22000), 0, 30000), "more than estimated");
            CoreAssert.True(!Cut(new PromptWatch(true), History(990), 0, 513), "a short prompt");
            CoreAssert.True(!Cut(new PromptWatch(true), History(22000), 0, null) && !Cut(new PromptWatch(true), History(22000), 0, 0), "no count");
        }

        private static void ToolRounds()
        {
            PromptWatch grows = new PromptWatch(true);
            CoreAssert.True(!Cut(grows, History(3000), 0, 3000) && !Cut(grows, History(3000, 2000), 0, 4200) && !Cut(grows, History(3000, 2000, 3000), 0, 7000), "a conversation that grows");
            PromptWatch falls = new PromptWatch(true);
            CoreAssert.True(!Cut(falls, History(3000, 5000), 0, 8000) && Cut(falls, History(3000, 5000, 200), 0, 6000), "a count that falls");
            PromptWatch stays = new PromptWatch(true);
            CoreAssert.True(!Cut(stays, History(3000, 5000), 0, 8100) && Cut(stays, History(3000, 5000, 3000), 0, 8190), "a count that stays at the window");
            PromptWatch turns = new PromptWatch(true);
            CoreAssert.True(!Cut(turns, History(3000, 5000), 0, 11000) && !Cut(turns, History(3000, 5000, 100), 1, 7900), "thoughts of an earlier turn may be dropped");
        }

        private static void OtherCounts()
        {
            PromptWatch added = new PromptWatch(true);
            CoreAssert.True(!Cut(added, History(6000), 0, 6000) && !Cut(added, History(6000, 800), 0, 810), "only the new text is counted");
            CoreAssert.True(!Cut(new PromptWatch(true), History(6000), 0, 40), "a cached prompt of which the server counts the rest");
            CoreAssert.True(!Cut(new PromptWatch(false), History(6000), 0, 600, 5400), "cached tokens that are counted apart");
            // Requests 10 and 11 of a trial whose prompt grew while less of it came from the cache. It was once taken for a cut prompt.
            PromptWatch cached = new PromptWatch(true);
            CoreAssert.True(!Cut(cached, History(700, 343), 0, 1043, 971) && !Cut(cached, History(700, 343, 64), 0, 1107, 562), "cached tokens are counted once when the input includes them");
            PromptWatch apart = new PromptWatch(false);
            CoreAssert.True(!Cut(apart, History(3000, 5000), 0, 1000, 7000) && !Cut(apart, History(3000, 5000, 200), 0, 8200, 0), "a cache that is counted apart and lost");
            CoreAssert.True(Cut(new PromptWatch(true), History(22000), 0, 8194, 8000), "a cut prompt that came from the cache");
        }

        private static void Limit()
        {
            ContextWindowReport Of(params ContextWindowFinding[] findings)
            {
                ContextWindowReport r = new ContextWindowReport();
                r.Findings.AddRange(findings);
                return r;
            }
            ContextWindowFinding served = new ContextWindowFinding { Kind = ContextWindowKindEnum.Served, Tokens = 4096, Source = "ps" };
            ContextWindowFinding large = new ContextWindowFinding { Kind = ContextWindowKindEnum.Setting, Tokens = 65536, Source = "num_ctx" };
            ContextWindowFinding most = new ContextWindowFinding { Kind = ContextWindowKindEnum.ModelMaximum, Tokens = 16384, Source = "info" };
            CoreAssert.True(Of().Limit() == null, "nothing known");
            CoreAssert.Equal(4096, Of(most, served, large).Limit()!.Tokens, "the loaded size");
            CoreAssert.Equal(16384, Of(most, large).Limit()!.Tokens, "a setting above the maximum");
            CoreAssert.Equal(65536, Of(large).Limit()!.Tokens, "a setting alone");
        }

        private static async Task LoadedAsync(CancellationToken token)
        {
            using (StubOllama server = new StubOllama(_Window, true, await AnswersAsync(token).ConfigureAwait(false)))
            {
                EvaluationReport report = await RunAsync(server, Request(), token).ConfigureAwait(false);
                Honest(report, "loaded");
                CoreAssert.True(server.Cut == 0 && server.Server.Requests.Count(r => r.Provider == "openai") == Fitting(report).Count, "no long prompt was sent");
                CoreAssert.True(!server.Lookups.Contains("/api/generate"), "a loaded model is not loaded again");
                CoreAssert.Equal(Long(report).Count.ToString(), Parameter(report, ReportMessageCodes.CasesAboveWindow, "cases"), "cases");
                CoreAssert.Equal("16384", Parameter(report, ReportMessageCodes.CasesAboveWindow, "window"), "window");
                CoreAssert.True(Long(report).All(c => c.Trials.Count == 0 && c.Reason!.StartsWith("does not fit the context window of 16384 tokens (/api/ps context_length)", StringComparison.Ordinal)), Long(report)[0].Reason!);
                EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                CoreAssert.True(back.Settings.ContextWindow!.Tokens == _Window && back.Settings.ContextWindow.Kind == ContextWindowKindEnum.Served && Long(back).Count == Long(report).Count, "in the file of the report");
                RankingRun ranked = RankingRun.From(back);
                CoreAssert.Equal(Long(report).Count, ranked.Cases.Count(c => c.PromptTooLong && c.NotApplicable), "in the ranking");
            }
        }

        private static async Task FirstRunAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            using (StubOllama server = new StubOllama(_Window, false, answers))
            {
                EvaluationReport report = await RunAsync(server, Request(), token).ConfigureAwait(false);
                Honest(report, "first run");
                CoreAssert.True(report.Settings.ContextWindow!.Tokens == _Window && server.Lookups.Count(l => l == "/api/generate") == 1 && server.Cut == 0, "the size after loading: " + String.Join(" ", server.Lookups));
            }
            using (StubOllama server = new StubOllama(_Window, false, answers) { Setting = 65536 })
            {
                EvaluationReport report = await RunAsync(server, Request(), token).ConfigureAwait(false);
                CoreAssert.Equal(_Window, report.Settings.ContextWindow!.Tokens, "a setting that the server did not follow");
            }
        }

        private static async Task LoadFailsAsync(CancellationToken token)
        {
            using (StubOllama server = new StubOllama(_Window, false, await AnswersAsync(token).ConfigureAwait(false)) { Loads = false })
            {
                EvaluationReport report = await RunAsync(server, Request(), token).ConfigureAwait(false);
                CoreAssert.True(report.Settings.ContextWindow!.Kind == ContextWindowKindEnum.ModelMaximum && server.Cut > 0, "the maximum is all that is known");
                Honest(report, "found after the reply");
                CoreAssert.True(Parameter(report, ReportMessageCodes.CasesAboveWindow, "cases") == null && Parameter(report, ReportMessageCodes.PromptsCut, "cases") != null, "the warning");
            }
        }

        private static async Task SilentAsync(CancellationToken token)
        {
            using (StubOllama server = new StubOllama(_Window, true, await AnswersAsync(token).ConfigureAwait(false)) { Tells = false })
            {
                EvaluationRequest request = Request();
                request.Transcripts = TranscriptRetentionEnum.All;
                EvaluationReport report = await RunAsync(server, request, token).ConfigureAwait(false);
                Honest(report, "silent");
                CoreAssert.True(report.Settings.ContextWindow == null && server.Cut == Long(report).Count, "every cut prompt was found");
                CoreAssert.Equal(server.Cut.ToString(), Parameter(report, ReportMessageCodes.PromptsCut, "cases"), "the warning");
                foreach (TrialResult t in Long(report).Select(c => c.Trials.Single()))
                {
                    CoreAssert.True(t.PromptCut && t.Status == TrialStatusEnum.NotApplicable && t.Checks.Count > 0 && t.Checks.All(k => k.Status == Waffle.Graders.CheckStatusEnum.NotGraded), "the trial");
                    CoreAssert.True(t.Usage != null && t.TranscriptRef != null && report.Transcripts[t.TranscriptRef].ToString() != null, "its tokens and conversation are kept");
                }
            }
        }

        private static async Task OneTrialAsync(CancellationToken token)
        {
            // The server cuts only the second request, as when it was started again with a smaller window.
            int n = 0;
            using (RecordingSubject subject = new RecordingSubject((q, t) =>
            {
                long tokens = q.Messages.Sum(m => PromptTokens.Estimate(m.Content));
                SubjectResponse r = new SubjectResponse { Content = "ANSWER: x" };
                r.Usage = new TokenUsage { InputTokens = (int)(Interlocked.Increment(ref n) == 2 ? tokens / 3 : tokens), OutputTokens = 5 };
                return Task.FromResult(r);
            }))
            {
                EvaluationRequest request = Request(3);
                request.Variants = 1;
                request.Concurrency = 1;
                request.Subject = subject;
                EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, token).ConfigureAwait(false);
                CaseResult c = Long(report).Single();
                CoreAssert.True(c.Status == "notApplicable" && c.Score == null && c.Trials.Count == 3 && c.Trials.Count(t => t.PromptCut) == 1 && c.Trials.Count(t => t.Status == TrialStatusEnum.Graded) == 2, "the case");
                RankingCase ranked = RankingRun.From(report).Cases.Single(x => x.CaseId == c.CaseId);
                CoreAssert.True(ranked.NotApplicable && ranked.Score == null && ranked.Trials == 0, "in the ranking");
            }
        }

        private static async Task ToolRunAsync(CancellationToken token)
        {
            foreach (bool cut in new bool[] { true, false })
                using (RecordingSubject subject = new RecordingSubject((q, t) =>
                {
                    int results = q.Messages.Count(m => m.Role == MessageRoleEnum.Tool);
                    SubjectResponse r = new SubjectResponse { Content = results > 1 ? "Done." : "" };
                    if (results < 2) r.ToolCalls.Add(new ToolCall { Id = "c" + results, Name = "list_files", ArgumentsJson = "{}" });
                    // The third request has more text than the second, and is counted with fewer tokens.
                    r.Usage = new TokenUsage { InputTokens = results < 2 ? 9000 + results * 500 : cut ? 6000 : 10000, OutputTokens = 5 };
                    return Task.FromResult(r);
                }))
                {
                    EvaluationRequest request = FlawRunner.Request(new List<string> { "agency" }, 1, 1);
                    request.Subject = subject;
                    EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, token).ConfigureAwait(false);
                    List<TrialResult> asked = report.Cases.SelectMany(c => c.Trials).Where(t => t.Requests == 3).ToList();
                    CoreAssert.True(asked.Count > 0 && asked.All(t => t.PromptCut == cut && (t.Status == TrialStatusEnum.NotApplicable) == cut), "cut " + cut + ": " + asked.Count(t => t.PromptCut) + " of " + asked.Count);
                }
        }

        private static async Task PlanAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            foreach (bool loaded in new bool[] { true, false })
                using (StubOllama server = new StubOllama(_Window, loaded, answers))
                using (OllamaSubject subject = Subject(server))
                {
                    EvaluationRequest request = Request();
                    request.Subject = subject;
                    EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
                    CoreAssert.True(!server.Lookups.Contains("/api/generate") && server.Server.Requests.All(r => r.Provider == "models"), "nothing was loaded or sent");
                    CoreAssert.True(plan.ContextWindow!.Kind == (loaded ? ContextWindowKindEnum.Served : ContextWindowKindEnum.ModelMaximum), "window of the plan");
                    List<string> left = plan.Cases.Where(c => !c.Applicable && c.Reason!.StartsWith("does not fit", StringComparison.Ordinal)).Select(c => c.Case.CaseId).ToList();
                    CoreAssert.True(loaded == left.Count > 0 && loaded == plan.Warnings.Any(w => w.Contains("16384", StringComparison.Ordinal)), left.Count + " cases left out");
                    if (!loaded) continue;
                    EvaluationReport report = await RunAsync(server, Request(), token).ConfigureAwait(false);
                    CoreAssert.True(left.SequenceEqual(Long(report).Select(c => c.CaseId)), "the run leaves out what the plan said");
                }
        }

        private static async Task ConfiguredAsync(CancellationToken token)
        {
            using (StubOllama server = new StubOllama(131072, true, await AnswersAsync(token).ConfigureAwait(false)))
            {
                EvaluationRequest request = Request();
                request.MaxContextTokens = 8192;
                EvaluationReport report = await RunAsync(server, request, token).ConfigureAwait(false);
                CoreAssert.True(report.Settings.MaxContextTokens == 8192 && Long(report).Count == 0 && report.Cases.Any(c => c.Status == "notApplicable" && c.Reason!.Contains("above the limit of 8192", StringComparison.Ordinal)), "a large window raises nothing");
            }
        }

        private static async Task SameCasesAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            List<string> all = new List<string>();
            foreach (int window in new int[] { 8192, 131072 })
                using (StubOllama server = new StubOllama(window, true, answers))
                {
                    EvaluationRequest request = Request();
                    request.Variants = null;
                    request.Targets.MinPerDimension = 14;
                    EvaluationReport report = await RunAsync(server, request, token).ConfigureAwait(false);
                    CoreAssert.True((window == 8192) == Long(report).Count > 0, "left out with " + window);
                    all.Add(String.Join(" ", report.Cases.Select(c => c.CaseId)) + " " + report.ConfigurationHash);
                }
            CoreAssert.Equal(all[1], all[0], "cases and configuration");
        }

        private static async Task ResumeAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            MemoryJournal journal = new MemoryJournal();
            EvaluationReport whole;
            using (StubOllama server = new StubOllama(_Window, true, answers))
            {
                EvaluationRequest request = Request();
                request.Concurrency = 1;
                request.Journal = journal;
                whole = await RunAsync(server, request, token).ConfigureAwait(false);
            }
            List<RunJournalEntry> entries = await journal.ReadAsync(token).ConfigureAwait(false);
            CoreAssert.Equal(_Window, entries[0].Plan!.ContextWindow!.Tokens, "the window in the journal");
            // Stopped after the first trials. The server has another window by now.
            MemoryJournal part = new MemoryJournal();
            part.Lines.AddRange(journal.Lines.Take(5));
            using (StubOllama server = new StubOllama(65536, false, answers))
            using (OllamaSubject subject = Subject(server))
            {
                EvaluationRequest request = Request();
                request.Concurrency = 1;
                request.Subject = subject;
                EvaluationReport resumed = await new WaffleEvaluator().ResumeAsync(request, part, null, token).ConfigureAwait(false);
                CoreAssert.True(resumed.Complete && resumed.Settings.ContextWindow!.Tokens == _Window && !server.Lookups.Contains("/api/generate"), "the window of the first part");
                CoreAssert.Equal(Statuses(whole), Statuses(resumed), "cases");
                CoreAssert.True(resumed.Messages!.Count(m => m.Code == ReportMessageCodes.CasesAboveWindow) == 1, "one warning");
            }
        }

        private static string Statuses(EvaluationReport report)
        {
            return String.Join(" ", report.Cases.Select(c => c.CaseId + ":" + c.Status + ":" + c.Score + ":" + c.PromptTooLong + ":" + c.Reason));
        }

        private static async Task OldJournalAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            MemoryJournal journal = new MemoryJournal();
            using (StubOllama server = new StubOllama(_Window, true, answers) { Tells = false })
            {
                EvaluationRequest request = Request();
                request.Concurrency = 1;
                request.Journal = journal;
                Honest(await RunAsync(server, request, token).ConfigureAwait(false), "before");
            }
            MemoryJournal old = new MemoryJournal();
            JsonNode plan = JsonNode.Parse(journal.Lines[0])!;
            plan["plan"]!.AsObject().Remove("contextWindow");
            old.Lines.Add(plan.ToJsonString());
            old.Lines.AddRange(journal.Lines.Skip(1).Where(l => !l.Contains("\"Ended\"", StringComparison.OrdinalIgnoreCase)));
            using (StubOllama server = new StubOllama(_Window, true, answers))
            using (OllamaSubject subject = Subject(server))
            {
                EvaluationRequest request = Request();
                request.Concurrency = 1;
                request.Subject = subject;
                EvaluationReport resumed = await new WaffleEvaluator().ResumeAsync(request, old, null, token).ConfigureAwait(false);
                CoreAssert.True(resumed.Settings.ContextWindow == null, "no window is made up");
                Honest(resumed, "a cut trial in the journal stays one");
                CoreAssert.Equal(0, server.Server.Requests.Count(r => r.Provider == "openai"), "trials with a cut prompt do not run again");
            }
        }

        private static async Task ReplayAsync(CancellationToken token)
        {
            Dictionary<string, string> answers = await AnswersAsync(token).ConfigureAwait(false);
            foreach (bool tells in new bool[] { true, false })
                using (StubOllama server = new StubOllama(_Window, true, answers) { Tells = tells })
                {
                    EvaluationRequest request = Request();
                    request.Transcripts = TranscriptRetentionEnum.All;
                    EvaluationReport first = await RunAsync(server, request, token).ConfigureAwait(false);
                    EvaluationReport second = await new WaffleEvaluator().ReplayAsync(first, null, token).ConfigureAwait(false);
                    CoreAssert.Equal(Statuses(first), Statuses(second), "after judging again");
                    CoreAssert.Equal(first.Settings.ContextWindow?.Tokens, second.Settings.ContextWindow?.Tokens, "the window");
                }
        }

        private static async Task FaultsAsync(CancellationToken token)
        {
            foreach (Func<ContextWindowReport?> fault in new Func<ContextWindowReport?>[] { () => null, () => throw new InvalidOperationException("broken"), () => new ContextWindowReport() })
            {
                using (WindowSubject subject = new WindowSubject(fault))
                {
                    EvaluationRequest request = Request();
                    request.Variants = 1;
                    request.Subject = subject;
                    EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, token).ConfigureAwait(false);
                    CoreAssert.True(report.Complete && report.Settings.ContextWindow == null && subject.Asked == 1, "the run goes on");
                }
            }
            using (CancellationTokenSource stop = new CancellationTokenSource())
            using (WindowSubject subject = new WindowSubject(() => { stop.Cancel(); throw new OperationCanceledException(stop.Token); }))
            {
                EvaluationRequest request = Request();
                request.Subject = subject;
                EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, stop.Token).ConfigureAwait(false);
                CoreAssert.True(!report.Complete && subject.Sent == 0, "a cancellation while the model loads");
            }
        }

        private static async Task RankingWindowAsync(CancellationToken token)
        {
            EvaluationPlan plan = await new WaffleEvaluator().PlanAsync(new EvaluationRequest { Dimensions = new List<string> { "ranking" }, MaxContextTokens = 32768 }, token).ConfigureAwait(false);
            ContextWindowFinding window = new ContextWindowFinding { Kind = ContextWindowKindEnum.Served, Tokens = 40960, Source = "test" };
            List<string> left = plan.Cases.Where(c => c.Applicable).Select(c => WindowFit.Reason(c.Case, window, Settings())).Where(r => r != null).Select(r => r!).ToList();
            CoreAssert.True(left.Count == 0, left.Count + " cases do not fit: " + left.FirstOrDefault());
        }
    }
}
