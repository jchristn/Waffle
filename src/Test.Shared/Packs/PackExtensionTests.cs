namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Workspaces;

    /// <summary>
    /// Verdict readers and output schemas that a host registers, and the converter that keeps their names.
    /// </summary>
    public static class PackExtensionTests
    {
        private const string _Suite = "PackExtensions";
        private const string _Extra = "'verdicts':['PASS','NEEDS_WORK','FAIL'],";
        private const string _Review = "{'type':'seededSet','findingSections':['Findings'],'expectedVerdicts':['FAIL'],'verdictReader':'signal','seeded':[{'id':'loop','keywords':['off by one']}]}";
        private const string _Plan = "{'type':'rubric','rubric':'r.md','outputSchemaName':'plan'}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Pack parts a host registers", new List<TestCaseDescriptor>
            {
                Case("Reader", "A registered reader decides the verdict and which lines can be findings", ReaderAsync),
                Case("ReaderWords", "A word the pack does not know is reported as the reader gave it", ReaderWordsAsync),
                Case("KnownVerdict", "An unexpected verdict is reported as that verdict, an unclear one with what was said", KnownVerdictAsync),
                Case("Schema", "A registered schema stops an output of the wrong form before the judge", SchemaAsync),
                Case("JsonSchema", "A JSON Schema can be registered", JsonSchemaAsync),
                Case("Unregistered", "A missing part is couldNotRun before the agent works, in runs, grading and validation", UnregisteredAsync),
                Case("Throws", "A part that throws is not the subject's failure", ThrowsAsync),
                Case("Empty", "An empty output fails without asking the host's code", EmptyAsync),
                Case("Register", "Names and values are checked, and a name is taken once", RegisterAsync),
                Case("Manifest", "The manifest refuses wrong names and combinations", ManifestAsync),
                Case("Convert", "The converter keeps a schema name, every verdict and the reader's name", ConvertAsync),
                Case("ConvertPlain", "Without options a conversion declares what the manifest names", ConvertPlainAsync),
                Case("OutputOnly", "Output is graded without a workspace, with the same result", OutputOnlyAsync),
                Case("OutputNeedsWorkspace", "A task whose grader reads files is couldNotRun without a workspace", OutputNeedsWorkspaceAsync),
                Case("Describe", "A prompt is built without writing a file, the same as when preparing", DescribeAsync),
                Case("Setters", "Setters check their values", SettersAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        /// <summary>
        /// Reads lines such as "@@ fail", which are not findings.
        /// </summary>
        private sealed class SignalReader : IPackVerdictReader
        {
            internal int Calls { get; private set; }

            internal Func<PackVerdictReading?>? Instead { get; set; }

            internal string Words { get; private set; } = "";

            public PackVerdictReading Read(string output, IReadOnlyList<string> verdicts)
            {
                Calls++;
                Words = String.Join(",", verdicts);
                if (Instead != null) return Instead()!;
                string[] lines = output.Split('\n');
                return new PackVerdictReading
                {
                    Verdict = lines.LastOrDefault(l => l.StartsWith("@@", StringComparison.Ordinal))?.Substring(2),
                    Findings = String.Join('\n', lines.Where(l => !l.StartsWith("@@", StringComparison.Ordinal)))
                };
            }
        }

        /// <summary>
        /// Wants a first line that says PLAN.
        /// </summary>
        private sealed class PlanSchema : IPackOutputSchema
        {
            internal int Calls { get; private set; }

            internal Exception? Throw { get; set; }

            public string? FindProblem(string output)
            {
                Calls++;
                if (Throw != null) throw Throw;
                return output.StartsWith("PLAN", StringComparison.Ordinal) ? null : "it does not start with PLAN";
            }
        }

        private sealed class CountingJudge : IJudge
        {
            internal int Calls { get; private set; }

            public ReportJudge Info { get; } = new ReportJudge { Model = "counting" };

            public long Requests
            {
                get { return Calls; }
            }

            public Task<JudgeVerdict> EvaluateAsync(JudgeRequest request, CancellationToken token)
            {
                Calls++;
                return Task.FromResult(new JudgeVerdict { Passed = true, Evidence = "fine" });
            }
        }

        private static TaskPack Pack()
        {
            return new PackBuilder { Extra = _Extra }.Add("r.md", "Be good.").Add("good.md", "## Findings\n1. off by one\n@@ fail\n").Add("plan.md", "PLAN\n")
                .Task("review", _Review, ",'reference':{'output':'good.md'}").Task("plan", _Plan, ",'reference':{'output':'plan.md'}").Valid();
        }

        private static async Task<TaskResult> GradeAsync(TaskPackEvaluator evaluator, TaskPack pack, string task, string output, CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false)) return await evaluator.GradeTaskAsync(pack, task, w, output, token).ConfigureAwait(false);
        }

        private static async Task ReaderAsync(CancellationToken token)
        {
            SignalReader reader = new SignalReader();
            TaskPackEvaluator e = new TaskPackEvaluator();
            e.RegisterVerdictReader("signal", reader);
            TaskResult r = await GradeAsync(e, Pack(), "review", "## Findings\n@@ start\n1. off by one\n@@ fail\n", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, r);
            CoreAssert.Equal("FAIL,1,0", r.Verdict + "," + r.FindingCount + "," + r.FalsePositiveCount, "verdict in the pack's spelling, findings, false ones");
            CoreAssert.Equal("off by one", r.Matched.Single().Text.Substring(3), "the signal is not part of the finding");
            CoreAssert.Equal("PASS,NEEDS_WORK,FAIL", reader.Words, "the reader gets the pack's words");
            r = await GradeAsync(e, Pack(), "review", "## Findings\n1. off by one\n\nVERDICT: FAIL\n", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            PackAssert.Contains(r.Reason, "the verdict is missing", "the usual line means nothing here");
            reader.Instead = () => new PackVerdictReading { Verdict = "FAIL" };
            r = await GradeAsync(e, Pack(), "review", "## Findings\n1. off by one\n", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, r);
        }

        private static async Task ReaderWordsAsync(CancellationToken token)
        {
            SignalReader reader = new SignalReader { Instead = () => new PackVerdictReading { Verdict = " Abstain " } };
            TaskPackEvaluator e = new TaskPackEvaluator();
            e.RegisterVerdictReader("signal", reader);
            TaskResult r = await GradeAsync(e, Pack(), "review", "## Findings\n1. off by one", token).ConfigureAwait(false);
            CoreAssert.Equal("Abstain", r.Verdict, "verdict");
            CoreAssert.Equal("the verdict is Abstain, not FAIL", r.Reason, "reason");
            reader.Instead = () => new PackVerdictReading { Verdict = "needs work" };
            CoreAssert.Equal("NEEDS_WORK", (await GradeAsync(e, Pack(), "review", "x", token).ConfigureAwait(false)).Verdict, "same word, other spelling");
        }

        private static async Task KnownVerdictAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder { Extra = _Extra }.Task("t", "{'type':'seededSet','expectedVerdicts':['FAIL']}").Valid();
            foreach (string[] test in new[]
            {
                new[] { "VERDICT: PASS", "PASS", "the verdict is PASS, not FAIL" },
                new[] { "VERDICT: needs-work", "NEEDS_WORK", "the verdict is NEEDS_WORK, not FAIL" },
                new[] { "VERDICT: maybe", "", "the verdict is unclear (maybe), not FAIL" },
                new[] { "VERDICT: PASS\nVERDICT: FAIL", "", "the verdict is unclear (PASS, FAIL), not FAIL" },
                new[] { "VERDICT:", "", "the verdict is missing, not FAIL" },
                new[] { "no verdict", "", "the verdict is missing, not FAIL" }
            })
            {
                TaskResult r = await GradeAsync(new TaskPackEvaluator(), pack, "t", test[0], token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
                CoreAssert.Equal(test[1] + "|" + test[2], r.Verdict + "|" + r.Reason, test[0]);
            }
        }

        private static async Task SchemaAsync(CancellationToken token)
        {
            CountingJudge judge = new CountingJudge();
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = judge };
            e.RegisterOutputSchema("plan", new PlanSchema());
            TaskResult r = await GradeAsync(e, Pack(), "plan", "a plan", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            CoreAssert.Equal("the output does not meet plan: it does not start with PLAN,0,0", r.Reason + "," + r.Score + "," + judge.Calls, "reason, score, judge calls");
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(e, Pack(), "plan", "PLAN a", token).ConfigureAwait(false));
            CoreAssert.Equal(1, judge.Calls, "the judge read the good one");
            e.Judge = null;
            r = await GradeAsync(e, Pack(), "plan", "PLAN a", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.NotGraded, r);
            PackAssert.Contains(r.Summary, "meets the output schema", "summary");
        }

        private static async Task JsonSchemaAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = new CountingJudge() };
            e.RegisterOutputSchema("plan", new JsonPackOutputSchema("{\"type\":\"object\",\"required\":[\"steps\"]}"));
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(e, Pack(), "plan", "Here:\n```json\n{\"steps\":[]}\n```", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(e, Pack(), "plan", "{\"step\":1}", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(e, Pack(), "plan", "no JSON", token).ConfigureAwait(false));
            foreach (string bad in new[] { " ", "{", "[]", "{\"type\":\"thing\"}", "{\"patternProperties\":{}}" })
                CoreAssert.Throws<ArgumentException>(() => new JsonPackOutputSchema(bad), bad);
            CoreAssert.Throws<ArgumentException>(() => new JsonPackOutputSchema(null!), "null");
            CoreAssert.Throws<ArgumentNullException>(() => new JsonPackOutputSchema("{}").FindProblem(null!), "null output");
        }

        private static async Task UnregisteredAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator { AllowCommands = true, Judge = new CountingJudge() };
            foreach (string task in new[] { "review", "plan" })
            {
                string part = task == "review" ? "verdict reader 'signal'" : "output schema 'plan'";
                TaskResult r = await GradeAsync(e, Pack(), task, "PLAN", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                CoreAssert.True(r.Reason == "the " + part + " is not registered here" && r.Score == null, r.Reason);
                IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false)) PackAssert.Contains((await e.PrepareTaskAsync(Pack(), task, w, token).ConfigureAwait(false)).Problem, part, "prepare");
            }
            FakeAgent agent = new FakeAgent((r, n, t) => Task.FromResult("PLAN"));
            PackEvaluationRequest q = new PackEvaluationRequest { Packs = new List<TaskPack> { Pack() }, Settings = new RunSettings { Trials = 2 } };
            PackEvaluation run = await e.EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            CoreAssert.True(run.Packs[0].CouldNotRun == 4 && agent.Calls == 0, "no agent is started: " + agent.Calls);
            PackValidationResult v = await e.ValidatePackAsync(Pack(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(v.Valid && !v.Complete && v.Tasks.All(t => t.CouldNotRun != null), "valid, not complete: " + String.Join("; ", v.Problems));
            e.RegisterOutputSchema("plan", new PlanSchema());
            e.RegisterVerdictReader("signal", new SignalReader());
            v = await e.ValidatePackAsync(Pack(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(v.Valid && v.Complete, "complete once registered: " + String.Join("; ", v.Problems));
        }

        private static async Task ThrowsAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = new CountingJudge() };
            SignalReader reader = new SignalReader { Instead = () => throw new FormatException("odd") };
            PlanSchema schema = new PlanSchema { Throw = new NotSupportedException("odd") };
            e.RegisterVerdictReader("signal", reader);
            e.RegisterOutputSchema("plan", schema);
            foreach (string task in new[] { "review", "plan" })
            {
                TaskResult r = await GradeAsync(e, Pack(), task, "PLAN", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                CoreAssert.True(r.Reason.EndsWith("failed: odd", StringComparison.Ordinal) && r.Score == null && !r.SubjectError, r.Reason);
            }
            reader.Instead = () => null;
            PackAssert.Contains((await GradeAsync(e, Pack(), "review", "x", token).ConfigureAwait(false)).Reason, "returned nothing", "null reading");
            schema.Throw = new OperationCanceledException();
            await PackAssert.ThrowsAsync<OperationCanceledException>(() => GradeAsync(e, Pack(), "plan", "x", token), "cancellation passes").ConfigureAwait(false);
        }

        private static async Task EmptyAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator();
            SignalReader reader = new SignalReader();
            PlanSchema schema = new PlanSchema();
            e.RegisterVerdictReader("signal", reader);
            e.RegisterOutputSchema("plan", schema);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(e, Pack(), "review", " \n", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(e, Pack(), "plan", "", token).ConfigureAwait(false));
            CoreAssert.Equal(0, reader.Calls + schema.Calls, "calls");
        }

        private static Task RegisterAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator();
            foreach (string? name in new string?[] { null, "", " ", "1a", "a b", "a.b", "-a", new string('a', 65) })
            {
                CoreAssert.Throws<ArgumentException>(() => e.RegisterVerdictReader(name!, new SignalReader()), "reader " + name);
                CoreAssert.Throws<ArgumentException>(() => e.RegisterOutputSchema(name!, new PlanSchema()), "schema " + name);
            }
            CoreAssert.Throws<ArgumentNullException>(() => e.RegisterVerdictReader("a", null!), "null reader");
            CoreAssert.Throws<ArgumentNullException>(() => e.RegisterOutputSchema("a", null!), "null schema");
            e.RegisterVerdictReader(new string('a', 64), new SignalReader());
            e.RegisterVerdictReader("a", new SignalReader());
            e.RegisterVerdictReader("A", new SignalReader());
            e.RegisterOutputSchema("a", new PlanSchema());
            CoreAssert.Throws<ArgumentException>(() => e.RegisterVerdictReader("a", new SignalReader()), "taken");
            CoreAssert.Throws<ArgumentException>(() => e.RegisterOutputSchema("a", new PlanSchema()), "taken");
            return Task.CompletedTask;
        }

        private static Task ManifestAsync(CancellationToken token)
        {
            Refused("{'type':'seededSet','expectedVerdicts':['FAIL'],'verdictReader':'a b'}", "$.tasks[0].grader.verdictReader", "must be a word");
            Refused("{'type':'seededSet','expectedVerdicts':['FAIL'],'verdictReader':1}", "$.tasks[0].grader.verdictReader", "text");
            Refused("{'type':'seededSet','expectedVerdicts':['FAIL'],'verdictReader':'a','verdictTag':'V'}", "$.tasks[0].grader.verdictTag", "no effect");
            Refused("{'type':'rubric','rubric':'r.md','verdictReader':'a'}", "$.tasks[0].grader.verdictReader", "not a known field");
            Refused("{'type':'rubric','rubric':'r.md','outputSchemaName':'a/b'}", "$.tasks[0].grader.outputSchemaName", "must be a word");
            Refused("{'type':'rubric','rubric':'r.md','outputSchemaName':'a','outputSchema':{}}", "$.tasks[0].grader.outputSchemaName", "cannot be combined");
            Refused("{'type':'seededSet','expectedVerdicts':['FAIL'],'outputSchemaName':'a'}", "$.tasks[0].grader.outputSchemaName", "not a known field");
            CoreAssert.Equal("signal,plan", Pack().Manifest.Tasks[0].Grader.VerdictReader + "," + Pack().Manifest.Tasks[1].Grader.OutputSchemaName, "read");
            return Task.CompletedTask;
        }

        private static void Refused(string grader, string path, string message)
        {
            TaskPack pack = new PackBuilder { Extra = _Extra }.Add("r.md", "x").Task("t", grader).Load();
            CoreAssert.True(pack.Problems.Any(p => p.Path == path && p.Message.Contains(message, StringComparison.Ordinal)), grader + ": " + String.Join("; ", pack.Problems));
        }

        private static async Task<PackConversionResult> ConvertAsync(IWorkspace w, string manifest, PackConversionOptions? options, CancellationToken token)
        {
            await PackAssert.WriteAsync(w, "in/old-pack.json", PackBuilder.Json(manifest)).ConfigureAwait(false);
            await PackAssert.WriteAsync(w, "in/fixture/a.txt", "a").ConfigureAwait(false);
            await PackAssert.WriteAsync(w, "in/r.md", "rubric").ConfigureAwait(false);
            string source = Path.Combine(w.LocalPath!, "in");
            string target = Path.Combine(w.LocalPath!, "out");
            return options == null ? await TaskPackConverter.ConvertAsync(source, target, token).ConfigureAwait(false) : await TaskPackConverter.ConvertAsync(source, target, options, token).ConfigureAwait(false);
        }

        private static string Old(string more)
        {
            return "{'id':'old','name':'Old','version':1," + more + "'fixture':{'path':'fixture','DefaultBranch':'main'},'tasks':["
                + "{'id':'a','title':'A','prompt':'p','grader':{'type':'SeededSet','expectedVerdicts':['Fail']}},{'id':'b','title':'B','prompt':'p','grader':{'type':'Rubric','rubric':'r.md','schema':'the-plan'}}]}";
        }

        private static async Task ConvertAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                PackConversionResult r = await ConvertAsync(w, Old("'verdicts':['Pass','Hold'],"), new PackConversionOptions { Verdicts = new List<string> { "PASS", "FAIL", "NEEDS_WORK" }, VerdictReader = "signal" }, token).ConfigureAwait(false);
                TaskPack pack = await TaskPackLoader.LoadAsync(r.Directory, token).ConfigureAwait(false);
                CoreAssert.True(pack.IsValid, String.Join("; ", pack.Problems));
                CoreAssert.Equal("FAIL,Hold,NEEDS_WORK,PASS", String.Join(",", pack.Manifest.Verdicts), "every verdict once");
                CoreAssert.Equal("the-plan", pack.Manifest.Tasks[1].Grader.OutputSchemaName, "schema name");
                CoreAssert.Equal("signal", pack.Manifest.Tasks[0].Grader.VerdictReader, "reader");
                CoreAssert.Equal("$.fixture.DefaultBranch,True", String.Join(";", r.Unmapped.Select(u => u.Path + "," + u.Ignored)), "the branch is left out on purpose");
                TaskPackEvaluator e = new TaskPackEvaluator();
                e.RegisterVerdictReader("signal", new SignalReader());
                PackAssert.Contains((await GradeAsync(e, pack, "a", "@@ pass", token).ConfigureAwait(false)).Reason, "the verdict is PASS, not Fail", "a verdict that no task expects is still known");
            }
        }

        private static async Task ConvertPlainAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                PackConversionResult r = await ConvertAsync(w, Old(""), null, token).ConfigureAwait(false);
                TaskPack pack = await TaskPackLoader.LoadAsync(r.Directory, token).ConfigureAwait(false);
                CoreAssert.Equal("Fail,", String.Join(",", pack.Manifest.Verdicts) + "," + pack.Manifest.Tasks[0].Grader.VerdictReader, "verdicts, reader");
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => TaskPackConverter.ConvertAsync("a", "b", null!, token), "null options").ConfigureAwait(false);
            }
            IWorkspace x = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (x.ConfigureAwait(false))
            {
                PackConversionResult r = await ConvertAsync(x, Old("").Replace("the-plan", "the plan", StringComparison.Ordinal), null, token).ConfigureAwait(false);
                CoreAssert.True(r.Problems.Any(p => p.Path == "$.tasks[1].grader.outputSchemaName"), "a name that cannot be registered is a problem");
            }
        }

        private static async Task OutputOnlyAsync(CancellationToken token)
        {
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = new CountingJudge() };
            foreach (string task in new[] { "review", "plan" }) PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, await e.GradeOutputAsync(Pack(), task, "PLAN", token).ConfigureAwait(false));
            e.RegisterVerdictReader("signal", new SignalReader());
            e.RegisterOutputSchema("plan", new PlanSchema());
            foreach (string task in new[] { "review", "plan" })
            {
                foreach (string? output in new string?[] { "PLAN a", "## Findings\n1. off by one\n2. odd\n@@ fail", "## Findings\n1. off by one\n@@ fail", "", null })
                {
                    TaskResult alone = await e.GradeOutputAsync(Pack(), task, output, token).ConfigureAwait(false);
                    TaskResult with = await GradeAsync(e, Pack(), task, output!, token).ConfigureAwait(false);
                    alone.GradingMs = with.GradingMs = 0;
                    CoreAssert.Equal(JsonSerializer.Serialize(with, PackJsonContext.Default.TaskResult), JsonSerializer.Serialize(alone, PackJsonContext.Default.TaskResult), task + " " + output);
                }
            }
            using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                await stop.CancelAsync().ConfigureAwait(false);
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => e.GradeOutputAsync(Pack(), "plan", "x", stop.Token), "canceled").ConfigureAwait(false);
            }
            await PackAssert.ThrowsAsync<ArgumentNullException>(() => e.GradeOutputAsync(null!, "plan", "x", token), "null pack").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => e.GradeOutputAsync(Pack(), "none", "x", token), "no such task").ConfigureAwait(false);
        }

        private static async Task OutputNeedsWorkspaceAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("r.md", "x").Task("a", "{'type':'command','commands':[{'executable':'x'}]}").Task("b", "{'type':'mutation','commands':[{'executable':'x'}],'mutants':[{'id':'m','file':'value.txt','find':'old','replace':'n'}]}")
                .Task("c", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'fixture/value.txt'}]}").Task("d", "{'type':'rubric','rubric':'r.md'}").Task("e", "{'type':'seededSet','seeded':[{'id':'s','keywords':['k']}]}").Valid();
            CoreAssert.Equal("a,b,c", String.Join(",", pack.Manifest.Tasks.Where(t => t.NeedsWorkspace).Select(t => t.Id)), "tasks that need one");
            foreach (PackTask task in pack.Manifest.Tasks.Where(t => t.NeedsWorkspace))
            {
                TaskResult r = await new TaskPackEvaluator().GradeOutputAsync(pack, task.Id, "done", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                CoreAssert.True(r.Score == null && r.Summary == "needs a workspace" && r.Output == "done", task.Id);
            }
        }

        private static string Text(PreparedTask t)
        {
            return String.Join("|", t.Pack, t.Task, t.ContentHash, t.System, t.Prompt, String.Join(",", t.Labels), t.TimeoutSeconds, t.Problem);
        }

        private static async Task DescribeAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("notes.md", "Read me.").Task("t", "{'type':'command','commands':[{'executable':'x'}]}", ",'system':'Be brief.','attachments':['notes.md'],'labels':{'role':'coder'},'timeoutSeconds':9").Valid();
            PreparedTask d = new TaskPackEvaluator().DescribeTask(pack, "t");
            CoreAssert.True(d.Prompt.Contains("Do t.", StringComparison.Ordinal) && d.Prompt.Contains("Read me.", StringComparison.Ordinal), d.Prompt);
            CoreAssert.Equal("Be brief.,coder,9,small,t," + pack.ContentHash, d.System + "," + d.Labels["role"] + "," + d.TimeoutSeconds + "," + d.Pack + "," + d.Task + "," + d.ContentHash, "fields");
            CoreAssert.True(!d.ToolchainChecked && d.Problem == null, "nothing was checked");
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false)) CoreAssert.Equal(Text(await new TaskPackEvaluator().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false)), Text(d), "the same as prepared");
            PackAssert.Contains(new TaskPackEvaluator().DescribeTask(Pack(), "plan").Problem, "'plan' is not registered", "problem");
            CoreAssert.Throws<ArgumentNullException>(() => new TaskPackEvaluator().DescribeTask(null!, "t"), "null pack");
            CoreAssert.Throws<WaffleConfigurationException>(() => new TaskPackEvaluator().DescribeTask(pack, "none"), "no such task");
        }

        private static Task SettersAsync(CancellationToken token)
        {
            CoreAssert.Throws<ArgumentException>(() => new PackGrader().VerdictReader = " ", "reader");
            CoreAssert.Throws<ArgumentException>(() => new PackGrader().OutputSchemaName = "", "schema name");
            CoreAssert.Throws<ArgumentException>(() => new PackConversionOptions().VerdictReader = "", "option reader");
            CoreAssert.Throws<ArgumentException>(() => new PackConversionOptions().Verdicts = null!, "null verdicts");
            CoreAssert.Throws<ArgumentException>(() => new PackConversionOptions().Verdicts = new List<string> { null! }, "a null verdict");
            CoreAssert.True(new PackGrader { VerdictReader = null, OutputSchemaName = null }.VerdictReader == null && new PackConversionOptions { VerdictReader = null }.VerdictReader == null, "null is none");
            CoreAssert.True(new PackVerdictReading { Verdict = "  " }.Verdict == null && new PackVerdictReading().Findings == null, "a blank verdict is none");
            return Task.CompletedTask;
        }
    }
}
