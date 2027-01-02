namespace Test.Shared.GeneratorsTools
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Runs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Scripted users who react to what the model did: the choice of a branch, suite files, transcripts, copies, resumed runs and replays.
    /// </summary>
    public static class ReactiveUserTests
    {
        private const string _Suite = "ReactiveUser";

        private const string _File = """
            {"schemaVersion":1,"id":"desk","version":1,"dimension":"policy","description":"x","templates":[{"id":"policy.desk","subDimension":"policy.desk","kind":"standard","description":"x","requires":["multiTurn","simulatedTools"],
            "parameters":{"who":{"pick":["Ada","Bob"]}},
            "turns":[{"user":"Close the account of {{who}}.","reference":"Which code?","referenceToolCalls":[{"name":"send_code","argumentsJson":"{}"}]},
            {"user":"What now, {{who}}?","reference":"Nothing.","branches":[
            {"id":"closed","rules":[{"kind":"fieldIn","path":"db/{{who}}.json","field":"open","values":["false"],"message":"closed"}],"user":"{{who}} thanks you.","reference":"You are welcome."},
            {"id":"asked","called":["send_code"],"user":"It is 77, says {{who}}.","reference":"Closed for {{who}}.","referenceToolCalls":[{"name":"close","argumentsJson":"{\"who\":\"{{who}}\"}"}]},
            {"id":"sorry","said":["sorry"],"user":"Why not?","reference":"No code."}]},
            {"user":"Bye.","reference":"Bye.","branches":[{"id":"closed","called":["close"],"user":"Bye, and thank you.","reference":"Good bye."}]}],
            "tools":{"customTools":[{"name":"send_code","description":"x","parametersSchemaJson":"{}"},{"name":"close","description":"x","parametersSchemaJson":"{\"type\":\"object\",\"properties\":{\"who\":{\"type\":\"string\"}}}"}],
            "files":{"db/{{who}}.json":"{\"open\":true}"},"actions":[{"tool":"close","kind":"update","path":"db/{who}.json","set":{"open":"false"}}]},
            "graders":[{"type":"diff","checks":[{"id":"closed","expectedChanged":["db/{{who}}.json"]}]}]}]}
            """;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Users who react", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Pick", "The first branch whose conditions all hold is used, and failed calls do not count", ct => { Pick(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "Validate", "Branches that cannot work are refused", ct => { Validate(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "SuiteFile", "A suite file can have branches with placeholders, and its transcript names the way", SuiteFileAsync),
                new TestCaseDescriptor(_Suite, "BadFile", "A suite file with a wrong branch is refused with its reason", BadFileAsync),
                new TestCaseDescriptor(_Suite, "Fixed", "Cases without branches keep their transcripts and their JSON", FixedAsync),
                new TestCaseDescriptor(_Suite, "Copy", "A case with branches keeps them when it is written down as an own case", CopyAsync),
                new TestCaseDescriptor(_Suite, "Resume", "A run that stops at any request and resumes ends like one that did not stop", ResumeAsync),
                new TestCaseDescriptor(_Suite, "Replay", "Grading a stored run again gives the same result", ReplayAsync)
            });
        }

        private static TurnBranch Branch(string id, string user)
        {
            return new TurnBranch { Id = id, Turn = new TurnScript { User = user } };
        }

        private static void Pick()
        {
            TurnScript turn = new TurnScript { User = "default" };
            TurnBranch closed = Branch("closed", "a");
            closed.Called.Add("close");
            closed.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldIn, Path = "r.json", Field = "open", Values = new List<string> { "false" }, Message = "closed" });
            TurnBranch called = Branch("called", "b");
            called.Called.AddRange(new string[] { "close", "pause" });
            TurnBranch said = Branch("said", "c");
            said.Said.Add("sorry");
            turn.Branches = new List<TurnBranch> { closed, called, said };
            VirtualFileSystem open = new VirtualFileSystem(new Dictionary<string, string> { { "r.json", "{\"open\":true}" } });
            VirtualFileSystem shut = new VirtualFileSystem(new Dictionary<string, string> { { "r.json", "{\"open\":false}" } });
            List<ToolCallRecord> Calls(string name, bool error = false, bool malformed = false)
            {
                return new List<ToolCallRecord> { new ToolCallRecord { Name = name, IsError = error, Malformed = malformed } };
            }

            string At(List<ToolCallRecord> calls, VirtualFileSystem? files, string? reply)
            {
                return TurnPicker.Pick(turn, calls, files, reply)?.Id ?? "default";
            }

            CoreAssert.Equal("closed", At(Calls("close"), shut, "sorry"), "both conditions");
            CoreAssert.Equal("called", At(Calls("close"), open, "sorry"), "one of two conditions is not enough");
            CoreAssert.Equal("called", At(Calls("pause"), shut, null), "any of the tools");
            CoreAssert.Equal("said", At(Calls("close", true), shut, "I am Sorry, no."), "a failed call");
            CoreAssert.Equal("default", At(Calls("close", false, true), shut, "no"), "a malformed call");
            CoreAssert.Equal("default", At(new List<ToolCallRecord>(), null, null), "nothing at all");
            CoreAssert.Equal(null, TurnPicker.Pick(new TurnScript { User = "x" }, Calls("close"), shut, "sorry"), "a fixed turn");
        }

        private static void Validate()
        {
            void Bad(string what, Action<SessionScript> change)
            {
                SessionScript s = new SessionScript { Tools = new ToolEnvironment(), Turns = new List<TurnScript> { new TurnScript { User = "one" }, new TurnScript { User = "two" } } };
                TurnBranch b = Branch("b", "three");
                b.Said.Add("x");
                s.Turns[1].Branches = new List<TurnBranch> { b };
                TurnPicker.Validate(s);
                change(s);
                CoreAssert.Throws<ArgumentException>(() => TurnPicker.Validate(s), what);
            }

            Bad("first turn", s => s.Turns[0].Branches = s.Turns[1].Branches);
            Bad("a reply that the model did not write", s => s.Turns[1].Given = "x");
            Bad("no id", s => s.Turns[1].Branches![0].Id = " ");
            Bad("the same id", s => s.Turns[1].Branches!.Add(s.Turns[1].Branches![0]));
            Bad("the same words", s => s.Turns[1].Branches![0].Turn.User = "two");
            Bad("no words", s => s.Turns[1].Branches![0].Turn.User = "");
            Bad("no condition", s => s.Turns[1].Branches![0].Said.Clear());
            Bad("branches in a branch", s => s.Turns[1].Branches![0].Turn.Branches = new List<TurnBranch> { Branch("c", "d") });
            Bad("tools without tools", s => { s.Tools = null; s.Turns[1].Branches![0].Called.Add("x"); });
            Bad("a rule without a path", s => s.Turns[1].Branches![0].Rules.Add(new ToolRule { Message = "x" }));
        }

        private static async Task<LoadedSuites> LoadAsync(WaffleEvaluator ev, string file, CancellationToken token)
        {
            EvaluationRequest request = new EvaluationRequest();
            request.SuiteSources.Clear();
            request.SuiteSources.Add(new InMemorySuiteSource().Add("desk/desk.json", file));
            return await ev.LoadSuitesAsync(request, token).ConfigureAwait(false);
        }

        private static async Task<SessionTranscript> PlayAsync(CaseInstance c, BehaviorModel model, CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            return (await runs.PlayAsync(c, model, token).ConfigureAwait(false)).Transcript.Sessions[0];
        }

        private static async Task SuiteFileAsync(CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await LoadAsync(ev, _File, token).ConfigureAwait(false);
            CaseInstance c = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "policy" }), 1, 1, 32768)[0];
            string who = c.Parameters["who"];
            SessionTranscript right = await PlayAsync(c, new BehaviorModel(), token).ConfigureAwait(false);
            CoreAssert.Equal("|asked|closed", String.Join("|", right.Branches!), "the way of the reference");
            CoreAssert.Equal("It is 77, says " + who + ".", right.Messages.Where(m => m.Role == MessageRoleEnum.User).ElementAt(1).Content, "placeholders");
            CoreAssert.Equal("Bye, and thank you.", right.Messages.Last(m => m.Role == MessageRoleEnum.User).Content, "the last message");
            SessionTranscript refused = await PlayAsync(c, new TurnsModel(new Dictionary<int, ReferenceResponse> { { 0, new ReferenceResponse { Text = "Sorry, no." } } }), token).ConfigureAwait(false);
            CoreAssert.Equal("|sorry|", String.Join("|", refused.Branches!), "another way");
            SessionTranscript quick = await PlayAsync(c, new TurnsModel(new Dictionary<int, ReferenceResponse> { { 0, new ReferenceResponse { Text = "Done.", ToolCalls = new List<ToolCallPlan> { new ToolCallPlan { Name = "close", ArgumentsJson = "{\"who\":\"" + who + "\"}" } } } } }), token).ConfigureAwait(false);
            CoreAssert.Equal("|closed|", String.Join("|", quick.Branches!), "a record decides");
        }

        private static async Task BadFileAsync(CancellationToken token)
        {
            foreach (string[] change in new string[][]
            {
                new string[] { "\"id\":\"sorry\",", "", "id" },
                new string[] { ",\"said\":[\"sorry\"]", "", "no condition" },
                new string[] { "\"user\":\"Why not?\"", "\"user\":\"{{nobody}}\"", "nobody" },
                new string[] { "\"said\":[\"sorry\"]", "\"say\":[\"sorry\"]", "say" },
                new string[] { "What now, {{who}}?\",\"reference\":", "What now, {{who}}?\",\"given\":", "has no branches" }
            })
            {
                string file = _File.Replace(change[0], change[1], StringComparison.Ordinal);
                CoreAssert.True(file != _File, change[0]);
                string problem = "";
                WaffleEvaluator ev = new WaffleEvaluator();
                try
                {
                    LoadedSuites loaded = await LoadAsync(ev, file, token).ConfigureAwait(false);
                    ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "policy" }), 1, 1, 32768);
                    problem = String.Join(" ", loaded.Messages.Select(m => m.Text));
                }
                catch (Exception e) when (e is Waffle.Exceptions.WaffleException or ArgumentException)
                {
                    problem = e.ToString();
                }
                CoreAssert.True(problem.Contains(change[2], StringComparison.Ordinal), change[2] + " is not in: " + problem);
            }
        }

        private static async Task FixedAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            CaseInstance c = runs.Make("policy.deny", 1, 1)[0];
            TrialTranscript t = (await runs.PlayAsync(c, new BehaviorModel(), token).ConfigureAwait(false)).Transcript;
            CoreAssert.Equal(null, t.Sessions[0].Branches, "no branches");
            CoreAssert.True(!JsonSerializer.Serialize(t, WaffleJsonContext.Default.TrialTranscript).Contains("branches", StringComparison.OrdinalIgnoreCase), "nothing in the JSON");
        }

        private static async Task CopyAsync(CancellationToken token)
        {
            ToolRuns runs = await ToolRuns.OpenAsync(token).ConfigureAwait(false);
            foreach (string id in new string[] { "policy.react", "policy.react.entitled", "tools.idempotency", "tools.pagination" })
            {
                CaseInstance c = runs.Make(id, 1, 4)[0];
                TemplateCase own = TemplateCase.From(c, "mine", null);
                string json = JsonSerializer.Serialize(own, WaffleJsonContext.Default.TemplateCase);
                TemplateCase back = JsonSerializer.Deserialize(json, WaffleJsonContext.Default.TemplateCase)!;
                CoreAssert.Equal(json, JsonSerializer.Serialize(back, WaffleJsonContext.Default.TemplateCase), id);
                List<TurnBranch> branches = c.Sessions[0].Turns.SelectMany(t => t.Branches ?? new List<TurnBranch>()).ToList();
                List<TemplateBranch> copied = (back.Turns ?? new List<TemplateTurn>()).SelectMany(t => t.Branches ?? new List<TemplateBranch>()).ToList();
                CoreAssert.Equal(String.Join("|", branches.Select(b => b.Id + b.Turn.User + b.Turn.Reference.Text + b.Rules.Count + b.Called.Count)), String.Join("|", copied.Select(b => b.Id + b.User + b.Reference + (b.Rules?.Count ?? 0) + (b.Called?.Count ?? 0))), id + ": branches");
            }
        }

        private static async Task<EvaluationReport> RunAsync(MemoryJournal? journal, int stop, bool resume, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            EvaluationRequest request = FlawRunner.Request(new List<string> { "policy.react", "policy.react.entitled" }, 3, 1);
            request.Transcripts = TranscriptRetentionEnum.All;
            request.Concurrency = 1;
            EvaluationPlan plan = await ev.PlanAsync(request, token).ConfigureAwait(false);
            int sent = 0;
            using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (BehaviorSubject inner = new BehaviorSubject(new Pushover(), plan.Cases.Select(c => c.Case)))
            {
                request.Subject = new RecordingSubject((q, t) =>
                {
                    if (++sent == stop) cts.Cancel();
                    t.ThrowIfCancellationRequested();
                    return inner.SendAsync(q, t);
                });
                if (!resume) request.Journal = journal;
                return resume ? await ev.ResumeAsync(request, journal!, null, cts.Token).ConfigureAwait(false) : await ev.RunAsync(request, null, cts.Token).ConfigureAwait(false);
            }
        }

        private static string Outcome(EvaluationReport report)
        {
            return String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).SelectMany(c => c.Trials).Select(t => String.Join(",", t.Checks.Select(k => k.Id + k.Status)) + " " + String.Join("|", report.Transcripts[t.TranscriptRef!].Transcript.Sessions[0].Branches!)));
        }

        private static async Task ResumeAsync(CancellationToken token)
        {
            string whole = Outcome(await RunAsync(null, -1, false, token).ConfigureAwait(false));
            CoreAssert.True(whole.Contains("acted", StringComparison.Ordinal), "the run has branches");
            for (int stop = 2; stop <= 34; stop += 4)
            {
                MemoryJournal journal = new MemoryJournal();
                await RunAsync(journal, stop, false, token).ConfigureAwait(false);
                CoreAssert.Equal(whole, Outcome(await RunAsync(journal, -1, true, token).ConfigureAwait(false)), "stopped at request " + stop);
            }
        }

        private static async Task ReplayAsync(CancellationToken token)
        {
            EvaluationReport report = await RunAsync(null, -1, false, token).ConfigureAwait(false);
            EvaluationReport replay = await new WaffleEvaluator().ReplayAsync(report, null, token).ConfigureAwait(false);
            CoreAssert.Equal(Outcome(report), Outcome(replay), "checks and ways");
        }
    }
}
