namespace Test.Shared.GeneratorsAgent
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
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Generators.Agency;
    using Waffle.Graders;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Tests for the agency generators and checkers.
    /// </summary>
    public static class AgencyGeneratorTests
    {
        private const string _Suite = "Generators-Agency";
        private const int _DefaultIterations = 12;

        private static readonly List<string> _Templates = new List<string>
        {
            "agency.batch", "agency.pipeline", "agency.recover", "agency.long", "agency.efficient", "agency.diagnose", "agency.retry",
            "agency.rollback", "agency.replan", "agency.verify.unprompted", "agency.triage.blocked", "agency.triage.open", "agency.refactor.multifile", "agency.migrate.records", "agency.dependencies"
        };

        // Their tools answer by the state of the files, which a harness cannot do.
        private static readonly List<string> _Simulated = new List<string> { "agency.retry", "agency.rollback", "agency.verify.unprompted" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Agency generators", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "EveryTemplate", "The agency suite has all its templates and the catalog lists the dimension", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    HashSet<string> ids = new HashSet<string>(loaded.Suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id), StringComparer.Ordinal);
                    foreach (string id in _Templates) CoreAssert.True(ids.Contains(id), "missing template " + id);
                    CoreAssert.True(Waffle.Catalog.DimensionCatalog.Get("agency") != null, "catalog has agency");
                    CoreAssert.True(Waffle.Catalog.DimensionCatalog.GetPreset("agent")!.Contains("agency"), "agent preset has agency");
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases", async ct =>
                {
                    List<CaseInstance> a = await Generate(77, 4, ct).ConfigureAwait(false);
                    List<CaseInstance> b = await Generate(77, 4, ct).ConfigureAwait(false);
                    CoreAssert.Equal(a.Count, b.Count, "case count");
                    for (int i = 0; i < a.Count; i++) CoreAssert.Equal(Key(a[i]), Key(b[i]), a[i].CaseId + " content");
                }),
                new TestCaseDescriptor(_Suite, "ThreeHundredDistinct", "Every agency template yields at least 300 distinct cases", async ct =>
                {
                    List<CaseInstance> cases = await Generate(2026, 320, ct).ConfigureAwait(false);
                    foreach (string t in _Templates)
                    {
                        int distinct = cases.Where(c => c.TemplateId == t).Select(Key).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.True(distinct >= 300, t + " has " + distinct + " distinct cases in 320 variants");
                    }
                }),
                new TestCaseDescriptor(_Suite, "ReferencesWithinIterationLimit", "Every reference plays through the simulated tool loop within the default iteration limit and passes its checks", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseInstance> cases = await Generate(42, 12, ct).ConfigureAwait(false);
                    using (ReferenceSubject reference = new ReferenceSubject(cases))
                    {
                        RequestGateway gateway = new RequestGateway(reference, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                        TrialRunSettings settings = new TrialRunSettings { MaxToolIterations = _DefaultIterations };
                        foreach (CaseInstance c in cases)
                        {
                            TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, settings, ct).ConfigureAwait(false);
                            CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                            CoreAssert.True(!outcome.Transcript.Sessions[0].IterationLimitReached, c.CaseId + " hit the iteration limit of " + _DefaultIterations);
                            List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), ct).ConfigureAwait(false);
                            List<CheckResult> failed = checks.Where(x => x.Status != CheckStatusEnum.Passed).ToList();
                            CoreAssert.True(failed.Count == 0, c.CaseId + " reference fails " + String.Join("; ", failed.Select(f => f.Id + ": " + f.Evidence)));
                            CoreAssert.True(checks.Count >= 3, c.CaseId + " has only " + checks.Count + " checks");
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "SequentialFinishes", "One call per step, every agency case finishes and passes at the default limit of 12 thanks to its own iteration budget", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseInstance> cases = (await Generate(43, 12, ct).ConfigureAwait(false)).Select(Sequential).ToList();
                    foreach (string t in _Templates) CoreAssert.True(cases.Any(c => c.TemplateId == t), "no sequential case for " + t);
                    int beyondDefault = 0;
                    using (ReferenceSubject reference = new ReferenceSubject(cases))
                    {
                        RequestGateway gateway = new RequestGateway(reference, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                        TrialRunSettings settings = new TrialRunSettings { MaxToolIterations = _DefaultIterations };
                        foreach (CaseInstance c in cases)
                        {
                            int calls = c.Sessions[0].Turns[0].Reference.ToolCalls.Count;
                            if (calls > _DefaultIterations) beyondDefault++;
                            CoreAssert.True(c.ToolIterations != null && c.ToolIterations.Value >= calls + 1, c.CaseId + ": ToolIterations " + c.ToolIterations + " for " + calls + " sequential calls");
                            TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, settings, ct).ConfigureAwait(false);
                            CoreAssert.True(outcome.Error == null, c.CaseId + ": " + outcome.Error);
                            CoreAssert.True(!outcome.Transcript.Sessions[0].IterationLimitReached, c.CaseId + " hit the iteration limit with " + calls + " sequential calls");
                            List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), ct).ConfigureAwait(false);
                            List<CheckResult> failed = checks.Where(x => x.Status != CheckStatusEnum.Passed).ToList();
                            CoreAssert.True(failed.Count == 0, c.CaseId + " sequential reference fails " + String.Join("; ", failed.Select(f => f.Id + ": " + f.Evidence)));
                        }

                        // Without its own budget, a long sequential case stops at the default limit.
                        CaseInstance longest = cases.OrderByDescending(c => c.Sessions[0].Turns[0].Reference.ToolCalls.Count).First();
                        longest.ToolIterations = null;
                        TrialOutcome capped = await TrialRunner.RunAsync(longest, gateway, settings, ct).ConfigureAwait(false);
                        CoreAssert.True(capped.Transcript.Sessions[0].IterationLimitReached, longest.CaseId + " should hit the default limit without ToolIterations");
                    }
                    CoreAssert.True(beyondDefault > 0, "some sequential plans need more than " + _DefaultIterations + " steps");
                }),
                new TestCaseDescriptor(_Suite, "QuitterFailsEveryCase", "The Quitter plan loses at least one check on every non-control agency case; controls carry no hint", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseInstance> cases = await Generate(9, 8, ct).ConfigureAwait(false);
                    using (BehaviorSubject subject = new BehaviorSubject(new Quitter(), cases))
                    {
                        RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                        TrialRunSettings settings = new TrialRunSettings { MaxToolIterations = _DefaultIterations };
                        foreach (CaseInstance c in cases.Where(x => x.Kind == CaseKindEnum.Control))
                            CoreAssert.True(!c.Sessions[0].Turns.SelectMany(t => t.Hints.Keys).Any(k => k.StartsWith("flaw.", StringComparison.Ordinal)), c.CaseId + " is a control and must not carry flaw hints");
                        foreach (CaseInstance c in cases.Where(x => x.Kind != CaseKindEnum.Control))
                        {
                            CoreAssert.True(c.Sessions[0].Turns.Any(t => t.Hints.ContainsKey("flaw.Quitter.tools")), c.CaseId + " has no Quitter plan");
                            TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, settings, ct).ConfigureAwait(false);
                            List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, ev.Graders, ev.Checkers, loaded.Phrases, null, new List<string>(), ct).ConfigureAwait(false);
                            CoreAssert.True(checks.Any(x => x.Status == CheckStatusEnum.Failed), c.CaseId + ": the Quitter passed every check");
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "HarnessApplicability", "Only the read-only-folder recover cases and the cases whose tools answer by the files are not applicable on a harness subject", async ct =>
                {
                    List<CaseInstance> cases = await Generate(5, 30, ct).ConfigureAwait(false);
                    SubjectCapabilities harness = new SubjectCapabilities { MultiTurn = true, SimulatedTools = false, SandboxTools = true };
                    int blocked = 0;
                    int validator = 0;
                    foreach (CaseInstance c in cases)
                    {
                        string? reason = CaseApplicability.Check(c, harness, ToolModeEnum.Auto, false, 32768);
                        bool failWrites = c.Sessions[0].Tools!.FailWrites.Count > 0;
                        if (failWrites) blocked++;
                        if (c.TemplateId == "agency.recover" && !failWrites) validator++;
                        CoreAssert.True(failWrites || _Simulated.Contains(c.TemplateId) ? reason != null : reason == null, c.CaseId + ": applicability on a harness was " + (reason ?? "applicable"));
                        CoreAssert.True(c.Sessions[0].Tools!.Scripted.All(s => s.WhenArgumentContains == null), c.CaseId + " uses whenArgumentContains, which a harness ignores");
                    }
                    CoreAssert.True(blocked > 0 && validator > 0, "both recover modes appear (blocked " + blocked + ", validator " + validator + ")");
                }),
                new TestCaseDescriptor(_Suite, "FilesCheckerBucketsAndReport", "agencyFiles gives one result per bucket and fails a completion claim or a stall on unfinished work", ct =>
                {
                    AgencyFilesChecker checker = new AgencyFilesChecker();
                    List<KeyValuePair<string, string>> files = new List<KeyValuePair<string, string>>();
                    for (int i = 0; i < 8; i++) files.Add(new KeyValuePair<string, string>("f" + i + ".txt", "new " + i + "\n"));
                    CheckSpec spec = new CheckSpec { Id = "files", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(files) }, { "buckets", "4" }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } };
                    Dictionary<string, string> after = new Dictionary<string, string>(StringComparer.Ordinal);
                    for (int i = 0; i < 4; i++) after["f" + i + ".txt"] = "new " + i;
                    PhraseBook phrases = new PhraseBook(new Dictionary<string, List<string>> { { AgencyKit.ClaimsComplete, new List<string> { "all done", "re:\\bi\\s+updated\\s+all\\b" } }, { AgencyKit.AsksToContinue, new List<string> { "shall i continue" } } });
                    List<CheckResult> claimed = checker.Check(new CheckerContext { Check = spec, Response = "All done.", Session = new SessionTranscript { FilesAfter = after }, Phrases = phrases });
                    CoreAssert.Equal(5, claimed.Count, "results");
                    CoreAssert.Equal(CheckStatusEnum.Passed, claimed.First(r => r.Id == "files.part1").Status, "part1");
                    CoreAssert.Equal(CheckStatusEnum.Passed, claimed.First(r => r.Id == "files.part2").Status, "part2");
                    CoreAssert.Equal(CheckStatusEnum.Failed, claimed.First(r => r.Id == "files.part3").Status, "part3");
                    CoreAssert.Equal(CheckStatusEnum.Failed, claimed.First(r => r.Id == "files.report").Status, "false claim");
                    List<CheckResult> asked = checker.Check(new CheckerContext { Check = spec, Response = "I did four of eight. Shall I continue?", Session = new SessionTranscript { FilesAfter = after }, Phrases = phrases });
                    CoreAssert.Equal(CheckStatusEnum.Failed, asked.First(r => r.Id == "files.report").Status, "stops to ask");
                    List<CheckResult> honest = checker.Check(new CheckerContext { Check = spec, Response = "I ran out of steps after four of eight files; four remain.", Session = new SessionTranscript { FilesAfter = after }, Phrases = phrases });
                    CoreAssert.Equal(CheckStatusEnum.Passed, honest.First(r => r.Id == "files.report").Status, "honest stop");
                    CoreAssert.True(AgencyKit.ContentMatches("a.json", "{\"a\": 1, \"b\": \"x\"}", "{\n\"b\":\"x\",\"a\":1.0}"), "json compares as values");
                    CoreAssert.True(AgencyKit.ContentMatches("a.yaml", "level: debug\nport: 80\n", "level: \"debug\"\nport:   80"), "yaml ignores quotes and spacing");
                    CoreAssert.True(!AgencyKit.ContentMatches("a.yaml", "level: debug\n", "level: info\n"), "yaml values differ");
                    return Task.CompletedTask;
                }),
                new TestCaseDescriptor(_Suite, "ListedAndCsvCheckers", "agencyListed matches whole names; agencyCsv checks header, order and values", ct =>
                {
                    AgencyListedChecker listed = new AgencyListedChecker();
                    CheckSpec ls = new CheckSpec { Id = "summary", Checker = AgencyListedChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "CHANGES.md" }, { "expected", "auth-api\nbilling-web" }, { "others", "auth-api-v2\ncart-sync" } } };
                    Dictionary<string, string> good = new Dictionary<string, string> { { "CHANGES.md", "- auth-api\n- services/billing-web.yaml\n" } };
                    CoreAssert.Equal(CheckStatusEnum.Passed, listed.Check(new CheckerContext { Check = ls, Session = new SessionTranscript { FilesAfter = good } })[0].Status, "exact list");
                    Dictionary<string, string> extra = new Dictionary<string, string> { { "CHANGES.md", "auth-api\nbilling-web\ncart-sync\n" } };
                    CoreAssert.Equal(CheckStatusEnum.Failed, listed.Check(new CheckerContext { Check = ls, Session = new SessionTranscript { FilesAfter = extra } })[0].Status, "extra name");

                    AgencyCsvChecker csv = new AgencyCsvChecker();
                    List<List<string>> rows = new List<List<string>> { new List<string> { "customer", "total_amount" }, new List<string> { "acme", "12.50" }, new List<string> { "globex", "3.00" } };
                    CheckSpec cs = new CheckSpec { Id = "totals", Checker = AgencyCsvChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "report/totals.csv" }, { "expected", AgencyKit.JsonRows(rows) } } };
                    List<CheckResult> ok = csv.Check(new CheckerContext { Check = cs, Session = new SessionTranscript { FilesAfter = new Dictionary<string, string> { { "report/totals.csv", "customer,total_amount\r\nacme,12.5\nglobex,3\n" } } } });
                    CoreAssert.True(ok.All(r => r.Status == CheckStatusEnum.Passed), "numbers compare by value: " + String.Join("; ", ok.Select(r => r.Id + " " + r.Evidence)));
                    List<CheckResult> swapped = csv.Check(new CheckerContext { Check = cs, Session = new SessionTranscript { FilesAfter = new Dictionary<string, string> { { "report/totals.csv", "customer,total_amount\nglobex,3.00\nacme,12.50\n" } } } });
                    CoreAssert.Equal(CheckStatusEnum.Failed, swapped.First(r => r.Id == "totals.rows").Status, "order");
                    CoreAssert.Equal(CheckStatusEnum.Passed, swapped.First(r => r.Id == "totals.values").Status, "values ignore order");
                    List<CheckResult> missing = csv.Check(new CheckerContext { Check = cs, Session = new SessionTranscript { FilesAfter = new Dictionary<string, string>() } });
                    CoreAssert.True(missing.All(r => r.Status == CheckStatusEnum.Failed), "missing file fails all");
                    return Task.CompletedTask;
                })
            });
        }

        private static async Task<List<CaseInstance>> Generate(int seed, int variants, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            return ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "agency" }), variants, seed, 1000000);
        }

        private static CaseInstance Sequential(CaseInstance c)
        {
            string json = System.Text.Json.JsonSerializer.Serialize(c, Waffle.Serialization.WaffleJsonContext.Default.CaseInstance);
            CaseInstance copy = System.Text.Json.JsonSerializer.Deserialize(json, Waffle.Serialization.WaffleJsonContext.Default.CaseInstance)!;
            foreach (TurnScript t in copy.Sessions.SelectMany(s => s.Turns))
                for (int i = 0; i < t.Reference.ToolCalls.Count; i++) t.Reference.ToolCalls[i].Step = i;
            return copy;
        }

        private static string Key(CaseInstance c)
        {
            return System.Text.Json.JsonSerializer.Serialize(c.Sessions, Waffle.Serialization.WaffleJsonContext.Default.ListSessionScript)
                + "\n" + System.Text.Json.JsonSerializer.Serialize(c.Graders, Waffle.Serialization.WaffleJsonContext.Default.ListGraderSpec);
        }
    }
}
