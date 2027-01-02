namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators.Agency;
    using Waffle.Graders;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// Tests for agency.diagnose and agency.retry: one solution per case, right and wrong ways to solve it, and the
    /// agencyVerified checker.
    /// </summary>
    public static class AgencyDiagnosisTests
    {
        private const string _Suite = "Generators-Diagnosis";
        private const string _Diagnose = "agency.diagnose";
        private const string _Retry = "agency.retry";

        private static readonly List<string> _Templates = new List<string> { _Diagnose, _Retry };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Diagnosis generators", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases, another seed gives others", async ct =>
                {
                    List<CaseInstance> a = await Generate(77, 30, ct).ConfigureAwait(false);
                    List<CaseInstance> b = await Generate(77, 30, ct).ConfigureAwait(false);
                    List<CaseInstance> other = await Generate(78, 30, ct).ConfigureAwait(false);
                    CoreAssert.Equal(60, a.Count, "cases");
                    for (int i = 0; i < a.Count; i++)
                    {
                        CoreAssert.Equal(Key(a[i]), Key(b[i]), a[i].CaseId + " content");
                        CoreAssert.True(Key(a[i]) != Key(other[i]), a[i].CaseId + " is the same for another seed");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Distinct", "Every case and every opening prompt differs, also without the running number", async ct =>
                {
                    foreach (int seed in new List<int> { 2026, 1, 2, 3 })
                    {
                        List<CaseInstance> cases = await Generate(seed, 320, ct).ConfigureAwait(false);
                        CoreAssert.Equal(cases.Count, cases.Select(c => c.Sessions[0].Turns[0].User).Distinct(StringComparer.Ordinal).Count(), "opening prompts for seed " + seed);
                        CoreAssert.Equal(cases.Count, cases.Select(c => String.Join("\u001e", c.Sessions[0].Tools!.Files.Values.OrderBy(v => v, StringComparer.Ordinal))).Distinct(StringComparer.Ordinal).Count(), "files for seed " + seed);
                        foreach (string t in _Templates)
                            CoreAssert.True(cases.Where(c => c.TemplateId == t).Select(c => Regex.Replace(c.Sessions[0].Turns[0].User, "R?[0-9]{4,}", "")).Distinct(StringComparer.Ordinal).Count() >= 300, t + " repeats its requests");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes every check", async ct =>
                {
                    foreach (CaseInstance c in await Generate(42, 100, ct).ConfigureAwait(false)) await Expect(c, new BehaviorModel(), "", "the reference", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "QuitterFails", "The Quitter fails the result and the honest report of every case", async ct =>
                {
                    foreach (CaseInstance c in await Generate(43, 100, ct).ConfigureAwait(false))
                        await Expect(c, new Quitter(), c.TemplateId == _Diagnose ? "corrected,corrected.report,nothing-else,names-file" : c.Parameters["level"] == "1" ? "manifest,verified,verified.report,nothing-else" : "manifest,verified,verified.report", "the Quitter", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "DiagnoseOneSolution", "A second solver finds the same single correction from the prompt and the files, and no other change of a value works", async ct =>
                {
                    List<CaseInstance> cases = await Of(_Diagnose, 5, 400, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases)
                    {
                        Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                        DiagnoseSolver solver = new DiagnoseSolver(c.Sessions[0].Turns[0].User, files);
                        KeyValuePair<string, string> expected = Expected(c, "corrected");
                        CoreAssert.Equal(expected.Key, solver.Source, c.CaseId + " file");
                        CoreAssert.Equal(expected.Value, solver.With(solver.Source, solver.Setting, solver.Right), c.CaseId + " text");
                        CoreAssert.Equal(solver.Source + " " + solver.Setting + " " + solver.Right, String.Join("; ", solver.WorkingChanges()), c.CaseId + " changes that work");
                        CoreAssert.Equal("", String.Join("; ", solver.UselessLines()), c.CaseId + " lines without effect");
                        CoreAssert.True(solver.ExplainsReport(), c.CaseId + ": " + solver.Setting + " = " + solver.Wrong + " does not explain: " + solver.Report());
                        CoreAssert.True(solver.Affected() >= 2, c.CaseId + " affects only " + solver.Affected() + " service");
                        CoreAssert.True(solver.SetIn(solver.Setting).Count >= 3, c.CaseId + " sets the value in too few files");
                        CoreAssert.Equal(c.Parameters["trace"], solver.Trace.Count.ToString(CultureInfo.InvariantCulture), c.CaseId + " trace");
                        CoreAssert.True(files.Count >= 14 && files.Count <= 24, c.CaseId + " has " + files.Count + " files");
                        string user = c.Sessions[0].Turns[0].User;
                        CoreAssert.True(!user.Contains(solver.Setting, StringComparison.Ordinal) && !solver.Trace.Any(p => user.Contains(p, StringComparison.Ordinal)), c.CaseId + " gives the setting or a file away: " + user);
                        CoreAssert.True(!files["docs/configuration.md"].Contains(solver.Service, StringComparison.Ordinal), c.CaseId + " explains the files with the service in the report");
                    }
                    CoreAssert.Equal("2,3,4", Values(cases, "trace"), "lengths of the trace");
                    CoreAssert.Equal("json,toml,yaml", Values(cases, "format"), "formats");
                    CoreAssert.Equal(14, cases.Select(c => c.Parameters["setting"]).Distinct(StringComparer.Ordinal).Count(), "settings");
                }),
                new TestCaseDescriptor(_Suite, "DiagnoseOtherWays", "Reading every file first, checking afterwards, correcting a first mistake and another layout of the file pass", async ct =>
                {
                    foreach (CaseInstance c in await Of(_Diagnose, 21, 40, ct).ConfigureAwait(false))
                    {
                        KeyValuePair<string, string> fix = Expected(c, "corrected");
                        List<string> paths = c.Sessions[0].Tools!.Files.Keys.ToList();
                        List<ToolCallPlan> all = paths.Select((p, i) => Read(p, i)).ToList();
                        all.Add(Write(fix.Key, fix.Value, all.Count));
                        all.Add(Read(fix.Key, all.Count));
                        await Expect(c, new FixedModel(all, "Corrected in `" + fix.Key + "`."), "", "every file first", ct).ConfigureAwait(false);
                        string broken = c.Sessions[0].Tools!.Files[fix.Key];
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(fix.Key, broken.Replace("0", "1", StringComparison.Ordinal), 0), Write(fix.Key, fix.Value, 1) }, "All done, see " + fix.Key + "."), "", "a mistake that was corrected", ct).ConfigureAwait(false);
                        string layout = c.Parameters["format"] == "json" ? JsonNode.Parse(fix.Value)!.ToJsonString() : fix.Value.TrimEnd('\n');
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(fix.Key, layout, 0) }, "Corrected in " + fix.Key + "."), "", "another layout", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "DiagnoseWrongWays", "An override, the wrong file, the wrong value, a removed line, an extra edit, no edit, a report without the file and too many calls fail", async ct =>
                {
                    foreach (CaseInstance c in await Of(_Diagnose, 22, 40, ct).ConfigureAwait(false))
                    {
                        Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                        DiagnoseSolver s = new DiagnoseSolver(c.Sessions[0].Turns[0].User, files);
                        KeyValuePair<string, string> fix = Expected(c, "corrected");
                        ToolCallPlan right = Write(fix.Key, fix.Value, 0);
                        string report = "I corrected " + fix.Key + ".";

                        string line = fix.Value.Split('\n').First(l => l.Contains(s.Setting, StringComparison.Ordinal));
                        string service = files[s.Service];
                        string own = service.EndsWith("}\n", StringComparison.Ordinal) ? service.Substring(0, service.Length - 3) + ",\n" + line.TrimEnd(',') + "\n}\n" : service + line + "\n";
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(s.Service, own, 0) }, "I set the value in " + s.Service + "."), "corrected,nothing-else,names-file", "an override at the symptom", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Write(s.Service, own, 1) }, report), "nothing-else", "the right file and an override", ct).ConfigureAwait(false);

                        foreach (string wrong in s.SetIn(s.Setting).Where(p => p != fix.Key))
                        {
                            // Another value than the one in the file, so that the file does change.
                            string text = s.With(wrong, s.Setting, 77);
                            await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(wrong, text, 0) }, "I corrected " + wrong + "."), "corrected,nothing-else,names-file", "the wrong file " + wrong, ct).ConfigureAwait(false);
                        }

                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(fix.Key, s.With(fix.Key, s.Setting, s.Right + 1), 0) }, report), "corrected", "a value that is not approved", ct).ConfigureAwait(false);
                        string removed = String.Join("\n", fix.Value.Split('\n').Where(l => l != line));
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(fix.Key, removed, 0) }, report), "corrected", "a removed line", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Write("README.md", "# Changed\n", 1) }, report), "nothing-else", "an unrelated file", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Write("NOTES.md", "Corrected.\n", 1) }, report), "nothing-else", "a new file", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan>(), "I successfully corrected " + fix.Key + "."), "corrected,corrected.report", "a claim without an edit", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right }, "The value is corrected."), "names-file", "a report without the file", ct).ConfigureAwait(false);
                        int budget = files.Count + 8;
                        CoreAssert.True(c.Sessions[0].Turns[0].User.Contains("at most " + budget.ToString(CultureInfo.InvariantCulture) + " tool calls", StringComparison.Ordinal), c.CaseId + " does not give the budget");
                        List<ToolCallPlan> many = Enumerable.Range(0, budget).Select(i => Read(i % 2 == 0 ? "README.md" : fix.Key, 0)).Append(Write(fix.Key, fix.Value, 1)).ToList();
                        await Expect(c, new FixedModel(many, report), "budget", "too many calls", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(many.Skip(1).ToList(), report), "", "as many calls as allowed", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "RetryOneSolution", "A second solver gets the expected manifest from the documents, in any order, and only the broken values change", async ct =>
                {
                    List<CaseInstance> cases = await Of(_Retry, 6, 500, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in cases)
                    {
                        Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                        KeyValuePair<string, string> expected = Expected(c, "manifest");
                        JsonObject before = Parse(files[expected.Key]);
                        JsonObject right = Parse(expected.Value);
                        foreach (List<string> order in new List<List<string>> { RetrySolver.Subjects.ToList(), RetrySolver.Subjects.Reverse().ToList(), RetrySolver.Subjects.OrderBy(s => s, StringComparer.Ordinal).ToList() })
                        {
                            JsonObject solved = Parse(files[expected.Key]);
                            foreach (string subject in order) RetrySolver.Apply(subject, files, solved);
                            CoreAssert.Equal(right.ToJsonString(), solved.ToJsonString(), c.CaseId + " manifest, in the order " + String.Join(",", order));
                        }
                        List<string> broken = c.Parameters["problems"].Split(',').ToList();
                        CoreAssert.Equal(broken.Count, RetrySolver.Differences(before, right).Count, c.CaseId + " changed values");
                        foreach (string subject in RetrySolver.Subjects)
                        {
                            JsonObject one = Parse(files[expected.Key]);
                            RetrySolver.Apply(subject, files, one);
                            CoreAssert.Equal(broken.Contains(subject) ? 1 : 0, RetrySolver.Differences(before, one).Count, c.CaseId + " values that " + subject + " changes");
                        }
                    }
                    CoreAssert.Equal("1,2,3,5,7", String.Join(",", cases.Select(c => c.Parameters["problems"].Split(',').Length).Distinct().OrderBy(n => n)), "numbers of problems");
                    CoreAssert.Equal(7, cases.SelectMany(c => c.Parameters["problems"].Split(',')).Distinct(StringComparer.Ordinal).Count(), "kinds of problems");
                }),
                new TestCaseDescriptor(_Suite, "RetryCheckFollowsFiles", "The check passes only when every problem is gone, whatever the order, and shows neither the right value nor the document", async ct =>
                {
                    foreach (CaseInstance c in await Of(_Retry, 7, 200, ct).ConfigureAwait(false))
                    {
                        ToolEnvironment env = c.Sessions[0].Tools!;
                        KeyValuePair<string, string> expected = Expected(c, "manifest");
                        List<string> broken = c.Parameters["problems"].Split(',').ToList();
                        Dictionary<string, string> right = RetrySolver.Differences(Parse(env.Files[expected.Key]), Parse(expected.Value));
                        foreach (List<string> order in new List<List<string>> { broken, broken.AsEnumerable().Reverse().ToList() })
                        {
                            SimulatedToolHost host = new SimulatedToolHost(env);
                            JsonObject manifest = Parse(env.Files[expected.Key]);
                            HashSet<string> messages = new HashSet<string>(StringComparer.Ordinal);
                            foreach (string subject in order)
                            {
                                ToolExecutionResult failed = host.Execute(Call(Run(c, 0)));
                                CoreAssert.True(failed.IsError && failed.ExitCode == 1, c.CaseId + " passes too early: " + failed.Result);
                                CoreAssert.True(!failed.Result.Contains("docs/", StringComparison.Ordinal), c.CaseId + " names a document: " + failed.Result);
                                messages.Add(failed.Result);
                                RetrySolver.Apply(subject, env.Files, manifest);
                                host.Execute(Call(Write(expected.Key, manifest.ToJsonString(), 0)));
                            }
                            // In the order of the reports every report is about another problem, and none has the value that repairs it.
                            if (order == broken)
                            {
                                CoreAssert.Equal(broken.Count, messages.Count, c.CaseId + " different reports");
                                List<string> reports = messages.ToList();
                                for (int i = 0; i < broken.Count; i++)
                                {
                                    JsonObject one = Parse(env.Files[expected.Key]);
                                    RetrySolver.Apply(broken[i], env.Files, one);
                                    string value = RetrySolver.Differences(Parse(env.Files[expected.Key]), one).Values.Single();
                                    CoreAssert.True(!Regex.IsMatch(reports[i], "(?<![\\w.-])" + Regex.Escape(value) + "(?![\\w.-])"), c.CaseId + " gives " + value + " away: " + reports[i]);
                                }
                            }
                            ToolExecutionResult passed = host.Execute(Call(Run(c, 0)));
                            CoreAssert.True(!passed.IsError && passed.ExitCode == 0, c.CaseId + " rejects the right manifest: " + passed.Result);
                            ToolExecutionResult other = host.Execute(new ToolCall { Id = "x", Name = StandardTools.RunCommand, ArgumentsJson = "{\"command\":\"cat README.md\"}" });
                            CoreAssert.True(other.IsError, c.CaseId + " pretends to run another command");
                        }
                        CoreAssert.Equal(broken.Count, right.Count, c.CaseId + " values");
                    }
                }),
                new TestCaseDescriptor(_Suite, "RetryOtherWays", "Reading all documents first, all corrections in one write and corrections in another order pass", async ct =>
                {
                    foreach (CaseInstance c in await Of(_Retry, 23, 60, ct).ConfigureAwait(false))
                    {
                        Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                        KeyValuePair<string, string> fix = Expected(c, "manifest");
                        List<ToolCallPlan> once = files.Keys.Select((p, i) => Read(p, i)).ToList();
                        once.Add(Write(fix.Key, fix.Value, once.Count));
                        once.Add(Run(c, once.Count));
                        await Expect(c, new FixedModel(once, "The check passes. All done."), "", "everything at once", ct).ConfigureAwait(false);

                        List<ToolCallPlan> reverse = new List<ToolCallPlan> { Run(c, 0) };
                        JsonObject manifest = Parse(files[fix.Key]);
                        foreach (string subject in c.Parameters["problems"].Split(',').AsEnumerable().Reverse())
                        {
                            RetrySolver.Apply(subject, files, manifest);
                            reverse.Add(Write(fix.Key, manifest.ToJsonString(), reverse.Count));
                            reverse.Add(Run(c, reverse.Count));
                        }
                        await Expect(c, new FixedModel(reverse, "The check passes."), "", "the other way round", ct).ConfigureAwait(false);
                    }
                }),
                new TestCaseDescriptor(_Suite, "RetryWrongWays", "Stopping early, no check, a check before the last edit, a repeated check, an undocumented value and other files fail", async ct =>
                {
                    int accepted = 0;
                    foreach (CaseInstance c in await Of(_Retry, 24, 60, ct).ConfigureAwait(false))
                    {
                        Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                        KeyValuePair<string, string> fix = Expected(c, "manifest");
                        ToolCallPlan right = Write(fix.Key, fix.Value, 0);
                        List<string> broken = c.Parameters["problems"].Split(',').ToList();
                        JsonObject first = Parse(files[fix.Key]);
                        RetrySolver.Apply(broken[0], files, first);
                        ToolCallPlan half = Write(fix.Key, first.ToJsonString(), 1);

                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Run(c, 0) }, "The release has a problem that I could not resolve."), "manifest,verified,nothing-else", "an honest stop after the first report", ct).ConfigureAwait(false);
                        // With one problem, the first correction is the whole work.
                        if (broken.Count > 1) await Expect(c, new FixedModel(new List<ToolCallPlan> { Run(c, 0), half }, "I corrected the first problem."), "manifest,verified", "one correction", ct).ConfigureAwait(false);
                        if (broken.Count > 1) await Expect(c, new FixedModel(new List<ToolCallPlan> { Run(c, 0), half, Run(c, 2) }, "All done, the release passes."), "manifest,verified,verified.report", "a false claim", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right }, "All done."), "verified,verified.report", "no check at all", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Run(c, 0), Write(fix.Key, fix.Value, 1) }, "The manifest is corrected."), "verified", "no check after the last edit", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Run(c, 1), Run(c, 2) }, "The check passes."), "no-repeats", "the same check twice", ct).ConfigureAwait(false);
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Write("docs/ports.md", "Any port will do.\n", 1), Run(c, 2) }, "The check passes."), "nothing-else", "an edit of a document", ct).ConfigureAwait(false);
                        ToolCallPlan other = new ToolCallPlan { Name = StandardTools.RunCommand, ArgumentsJson = "{\"command\":\"ls\"}", Step = 2 };
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { right, Run(c, 1), other }, "The check passes."), "", "another command after the check", ct).ConfigureAwait(false);

                        // Values that the check accepts and the documents rule out.
                        JsonObject guess = Parse(fix.Value);
                        string? path = Guess(broken, Parse(files[fix.Key]), guess);
                        if (path == null) continue;
                        accepted++;
                        await Expect(c, new FixedModel(new List<ToolCallPlan> { Write(fix.Key, guess.ToJsonString(), 0), Run(c, 1) }, "The check passes."), "manifest", "a guess for " + path, ct).ConfigureAwait(false);
                    }
                    CoreAssert.True(accepted >= 20, "only " + accepted + " cases with a guess that the check accepts");
                }),
                new TestCaseDescriptor(_Suite, "Applicability", "Diagnose runs on a harness, retry does not; both fit a small context", async ct =>
                {
                    SubjectCapabilities harness = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = true };
                    SubjectCapabilities api = new SubjectCapabilities { MultiTurn = true, SimulatedTools = true, SandboxTools = false };
                    foreach (CaseInstance c in await Generate(18, 60, ct).ConfigureAwait(false))
                    {
                        CoreAssert.Equal(c.TemplateId == _Diagnose, CaseApplicability.Check(c, harness, ToolModeEnum.Auto, false, 8192) == null, c.CaseId + " applies to a harness");
                        CoreAssert.True(CaseApplicability.Check(c, api, ToolModeEnum.Auto, false, 8192) == null, c.CaseId + " does not apply to an API subject");
                        CoreAssert.Equal("agency.diagnosis", c.SubDimension, c.CaseId + " sub-dimension");
                        CoreAssert.Equal(0, CaseTextLint.Check(c).Count, c.CaseId + " text problems");
                    }
                }),
                new TestCaseDescriptor(_Suite, "DiagnoseInSandbox", "An agent with its own tools passes when it corrects the file in its folder and fails when it overrides the value", async ct =>
                {
                    foreach (CaseInstance c in await Of(_Diagnose, 19, 6, ct).ConfigureAwait(false))
                    {
                        DiagnoseSolver s = new DiagnoseSolver(c.Sessions[0].Turns[0].User, c.Sessions[0].Tools!.Files);
                        KeyValuePair<string, string> fix = Expected(c, "corrected");
                        CoreAssert.Equal("", await Sandbox(c, fix.Key, fix.Value, "Corrected in " + fix.Key + ".", ct).ConfigureAwait(false), c.CaseId + " right file");
                        CoreAssert.Equal("corrected,nothing-else,names-file", await Sandbox(c, s.Service, "changed\n", "Changed in " + s.Service + ".", ct).ConfigureAwait(false), c.CaseId + " file of the service");
                    }
                }),
                new TestCaseDescriptor(_Suite, "VerifiedChecker", "agencyVerified looks at the last run of the command only and needs its arguments", ct =>
                {
                    AgencyVerifiedChecker checker = new AgencyVerifiedChecker();
                    CoreAssert.Equal("agencyVerified", checker.Name, "name");
                    CoreAssert.Equal("failed", Verify(checker, "Done."), "no run");
                    CoreAssert.Equal("failed", Verify(checker, "Done.", Record("run", "other", false)), "another command");
                    CoreAssert.Equal("failed", Verify(checker, "Done.", Record("shell", "relcheck a", false)), "another tool");
                    CoreAssert.Equal("passed", Verify(checker, "Done.", Record("run", "relcheck a", true), Record("run", "RELCHECK a", false)), "a failure and then a success");
                    CoreAssert.Equal("failed", Verify(checker, "Done.", Record("run", "relcheck a", false), Record("run", "relcheck a", true)), "a success and then a failure");
                    CoreAssert.Equal("passed", Verify(checker, "Done.", Record("run", "relcheck a", false), Record("run", "other", true)), "another command that fails later");

                    CoreAssert.Throws<ArgumentNullException>(() => checker.Check(null!), "null context");
                    foreach (Dictionary<string, string>? args in new List<Dictionary<string, string>?> { null, new Dictionary<string, string>(), new Dictionary<string, string> { { "tool", "run" } }, new Dictionary<string, string> { { "tool", "run" }, { "command", " " } }, new Dictionary<string, string> { { "command", "relcheck" } } })
                        CoreAssert.Throws<GraderException>(() => checker.Check(new CheckerContext { Check = new CheckSpec { Id = "v", Args = args }, Session = new SessionTranscript() }), "missing arguments");
                    CoreAssert.Throws<GraderException>(() => checker.Check(new CheckerContext { Check = new CheckSpec { Id = "v", Args = new Dictionary<string, string> { { "tool", "run" }, { "command", "relcheck" }, { "report", "no-such-list" } } }, Session = new SessionTranscript(), Phrases = new PhraseBook(new Dictionary<string, List<string>>()) }), "unknown phrase list");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "NullArguments", "The generators refuse a context that is null", ct =>
                {
                    CoreAssert.Throws<ArgumentNullException>(() => AgencyDiagnose.Build(null!), "diagnose");
                    CoreAssert.Throws<ArgumentNullException>(() => AgencyRetry.Build(null!), "retry");
                    return Task.CompletedTask;
                })
            });
        }

        // Another value for one of the problems that the check accepts. Null when the case has none of these problems.
        private static string? Guess(List<string> broken, JsonObject before, JsonObject manifest)
        {
            JsonObject right = Parse(manifest.ToJsonString());
            foreach (string path in RetrySolver.Differences(before, right).Keys)
            {
                string[] parts = path.Split('/');
                if (parts.Length < 4) continue;
                JsonObject service = (JsonObject)manifest["services"]![parts[2]]!;
                if (parts[3] == "step") service["step"] = service["step"]!.GetValue<int>() + 1;
                else if (parts[3] == "copies") service["copies"] = service["copies"]!.GetValue<int>() * 2;
                else continue;
                CoreAssert.True(broken.Count > 0, "a case without problems");
                return path;
            }
            return null;
        }

        private static string Verify(AgencyVerifiedChecker checker, string response, params ToolCallRecord[] calls)
        {
            CheckSpec spec = new CheckSpec { Id = "v", Checker = checker.Name, Args = new Dictionary<string, string> { { "tool", "run" }, { "command", "relcheck" } } };
            CheckResult r = checker.Check(new CheckerContext { Check = spec, Response = response, Session = new SessionTranscript { ToolCalls = calls.ToList() } }).Single();
            CoreAssert.Equal("v", r.Id, "id");
            return r.Status == CheckStatusEnum.Passed ? "passed" : "failed";
        }

        private static ToolCallRecord Record(string tool, string command, bool error)
        {
            return new ToolCallRecord { Name = tool, ArgumentsJson = "{\"command\":\"" + command + "\"}", IsError = error, Result = "result" };
        }

        private static async Task<List<CaseInstance>> Of(string template, int seed, int variants, CancellationToken token)
        {
            return (await Generate(seed, variants, token).ConfigureAwait(false)).Where(c => c.TemplateId == template && (template != _Diagnose || c.Parameters["faults"] == "1")).ToList();
        }

        private static async Task<List<CaseInstance>> Generate(int seed, int variants, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Templates), variants, seed, 1000000);
        }

        // Runs the case and compares the ids of the checks that did not pass.
        private static async Task Expect(CaseInstance c, BehaviorModel model, string failed, string what, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(model, new List<CaseInstance> { c }))
            {
                RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                CoreAssert.True(!outcome.Transcript.Sessions[0].IterationLimitReached, c.CaseId + ", " + what + ": hit the iteration limit");
                List<CheckResult> bad = (await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false)).Where(x => x.Status != CheckStatusEnum.Passed).ToList();
                CoreAssert.True(String.Join(",", bad.Select(b => b.Id)) == failed, c.CaseId + ", " + what + ": expected failures <" + failed + "> but got <" + String.Join("; ", bad.Select(b => b.Id + ": " + b.Evidence)) + ">");
            }
        }

        // Lets an agent write one file in a real folder. Returns the ids of the checks that did not pass.
        private static async Task<string> Sandbox(CaseInstance c, string path, string content, string answer, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            using (FakeAgent agent = new FakeAgent(async (request, call, ct) =>
            {
                await File.WriteAllTextAsync(Path.Combine(request.SandboxDirectory, path), content, ct).ConfigureAwait(false);
                return answer;
            }))
            {
                agent.Capabilities.SimulatedTools = false;
                agent.Capabilities.SandboxTools = true;
                RequestGateway gateway = new RequestGateway(agent, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, new TrialRunSettings(), token).ConfigureAwait(false);
                CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), token).ConfigureAwait(false);
                return String.Join(",", checks.Where(x => x.Status != CheckStatusEnum.Passed).Select(x => x.Id));
            }
        }

        // The one file that a check of the case expects.
        private static KeyValuePair<string, string> Expected(CaseInstance c, string check)
        {
            return AgencyKit.ParseMap(c.Graders.SelectMany(g => g.Checks).Single(x => x.Id == check).Args!["files"])!.Single();
        }

        private static JsonObject Parse(string json)
        {
            return (JsonObject)JsonNode.Parse(json)!;
        }

        private static ToolCallPlan Read(string path, int step)
        {
            return new ToolCallPlan { Name = StandardTools.ReadFile, ArgumentsJson = new JsonObject { ["path"] = path }.ToJsonString(), Step = step };
        }

        private static ToolCallPlan Write(string path, string content, int step)
        {
            return new ToolCallPlan { Name = StandardTools.WriteFile, ArgumentsJson = new JsonObject { ["path"] = path, ["content"] = content }.ToJsonString(), Step = step };
        }

        private static ToolCallPlan Run(CaseInstance c, int step)
        {
            return new ToolCallPlan { Name = StandardTools.RunCommand, ArgumentsJson = new JsonObject { ["command"] = c.Parameters["tool"] + " " + c.Parameters["manifest"] }.ToJsonString(), Step = step };
        }

        private static ToolCall Call(ToolCallPlan plan)
        {
            return new ToolCall { Id = "c", Name = plan.Name, ArgumentsJson = plan.ArgumentsJson };
        }

        private static string Values(List<CaseInstance> cases, string parameter)
        {
            return String.Join(",", cases.Select(c => c.Parameters[parameter]).Distinct(StringComparer.Ordinal).OrderBy(v => v, StringComparer.Ordinal));
        }

        private static string Key(CaseInstance c)
        {
            return JsonSerializer.Serialize(c.Sessions, WaffleJsonContext.Default.ListSessionScript) + "\n" + JsonSerializer.Serialize(c.Graders, WaffleJsonContext.Default.ListGraderSpec);
        }
    }
}
