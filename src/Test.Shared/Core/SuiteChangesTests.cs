namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.KnownFlaw;
    using Test.Shared.Ranking;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Ranking;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Documents with changes of built-in tests: loading, hashes, errors, validation, replay and ranking.
    /// </summary>
    public static class SuiteChangesTests
    {
        private const string _Suite = "Suites-Changes";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Changes of built-in tests", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Replaces", "A changed test takes the place of the built-in one and the rest stays", ReplacesAsync),
                new TestCaseDescriptor(_Suite, "Hash", "The hash does not depend on how the changes are split, ordered or formatted", HashAsync),
                new TestCaseDescriptor(_Suite, "Refused", "Every mistake is refused with its reason and its place", RefusedAsync),
                new TestCaseDescriptor(_Suite, "BaseVersion", "Changes for another version of the suite give a warning", BaseVersionAsync),
                new TestCaseDescriptor(_Suite, "Validate", "Validation tests the changed tests only", ValidateAsync),
                new TestCaseDescriptor(_Suite, "Folder", "A folder with changes runs, is reported, and is replayed; without it the changed tests keep their grades", FolderAsync),
                new TestCaseDescriptor(_Suite, "Ranking", "Runs with changes are not ranked or pooled with others", RankingAsync),
                new TestCaseDescriptor(_Suite, "Compare", "A comparison says that the tests are not the same", CompareAsync),
                new TestCaseDescriptor(_Suite, "Report", "The report has the fields when something was changed, and only then", ReportAsync),
                new TestCaseDescriptor(_Suite, "Guards", "Setters clamp and refuse", GuardsAsync)
            });
        }

        /// <summary>
        /// A document with changes.
        /// </summary>
        /// <param name="suite">Suite id.</param>
        /// <param name="version">Base version.</param>
        /// <param name="templates">Changed templates.</param>
        /// <returns>JSON.</returns>
        public static string Text(string suite, int version, params CaseTemplate[] templates)
        {
            return JsonSerializer.Serialize(new SuiteChanges { Changes = 1, Suite = suite, BaseVersion = version, Templates = templates.ToList() }, WaffleJsonContext.Default.SuiteChanges);
        }

        private static async Task<LoadedSuites> LoadAsync(CancellationToken ct, params string[] documents)
        {
            EvaluationRequest request = new EvaluationRequest();
            InMemorySuiteSource source = new InMemorySuiteSource();
            for (int i = 0; i < documents.Length; i++) source.Add("changes-" + i + ".json", documents[i]);
            request.SuiteSources.Add(source);
            return await new WaffleEvaluator().LoadSuitesAsync(request, ct).ConfigureAwait(false);
        }

        private static string Bare(string more = "", string id = "output.json.bare", string sub = "output.json")
        {
            return "{ \"id\": \"" + id + "\", \"subDimension\": \"" + sub + "\", \"kind\": \"standard\", \"requires\": [ \"text\" ], \"generator\": \"outputJsonBare\"" + more + " }";
        }

        private static string Document(string templates, string suite = "output", string version = "4")
        {
            return "{ \"changes\": 1, \"suite\": \"" + suite + "\", \"baseVersion\": " + version + ", \"templates\": [ " + templates + " ] }";
        }

        private static async Task ReplacesAsync(CancellationToken ct)
        {
            LoadedSuites plain = await LoadAsync(ct).ConfigureAwait(false);
            LoadedSuites loaded = await LoadAsync(ct, Document(Bare(", \"cases\": [ " + OwnCaseTests.Own("mine") + " ]"))).ConfigureAwait(false);
            LoadedSuite output = loaded.Suites.Single(s => s.Suite.Id == "output");
            LoadedSuite before = plain.Suites.Single(s => s.Suite.Id == "output");
            CoreAssert.Equal(String.Join(",", before.Suite.Templates.Select(t => t.Id)), String.Join(",", output.Suite.Templates.Select(t => t.Id)), "the same tests in the same order");
            CoreAssert.Equal("mine", output.Suite.Templates.Single(t => t.Cases != null).Cases!.Single().Id, "with the own case");
            CoreAssert.Equal(before.Suite.Version, output.Suite.Version, "version");
            CoreAssert.True(before.Sha256 != output.Sha256 && output.ChangesHash != null && loaded.ChangesHash != null && plain.ChangesHash == null, "hashes");
            CoreAssert.Equal("output.json.bare", String.Join(",", output.ChangedTests), "changed tests");
            CoreAssert.Equal("embedded", output.Source, "source");
            CoreAssert.Equal(String.Join(",", plain.Suites.Where(s => s != before).Select(s => s.Sha256)), String.Join(",", loaded.Suites.Where(s => s != output).Select(s => s.Sha256)), "other suites");
            LoadedSuites again = await LoadAsync(ct).ConfigureAwait(false);
            CoreAssert.Equal(before.Sha256, again.Suites.Single(s => s.Suite.Id == "output").Sha256, "the next load has the original");

            loaded = await LoadAsync(ct, Document(Bare(", \"enabled\": false"))).ConfigureAwait(false);
            CoreAssert.True(!WaffleEvaluator.Select(loaded, new List<string> { "output" }).Templates.Contains("output.json.bare"), "a built-in test that is off");
            CoreAssert.Throws<WaffleConfigurationException>(() => WaffleEvaluator.Select(loaded, new List<string> { "output.json.bare" }), "asked for by name");
        }

        private static async Task HashAsync(CancellationToken ct)
        {
            string one = Bare(", \"without\": [ \"v1\" ]");
            string two = Bare(", \"description\": \"changed\"", "output.json.schema").Replace("outputJsonBare", "outputJsonSchema", StringComparison.Ordinal);
            Func<LoadedSuites, string> show = l => l.Suites.Single(s => s.Suite.Id == "output").Sha256 + " " + l.Suites.Single(s => s.Suite.Id == "output").ChangesHash + " " + l.ChangesHash;
            string together = show(await LoadAsync(ct, Document(one + ", " + two)).ConfigureAwait(false));
            CoreAssert.Equal(together, show(await LoadAsync(ct, Document(two + ", " + one)).ConfigureAwait(false)), "another order");
            CoreAssert.Equal(together, show(await LoadAsync(ct, Document(two), Document(one)).ConfigureAwait(false)), "two documents");
            CoreAssert.Equal(together, show(await LoadAsync(ct, Document(two), Document(one, "output", "2")).ConfigureAwait(false)), "another base version");
            CoreAssert.Equal(together, show(await LoadAsync(ct, "// note\n" + Document(one + ",\n\n" + two + ",").Replace(": ", " :\t", StringComparison.Ordinal)).ConfigureAwait(false)), "comments and white space");
            foreach (string other in new string[] { Document(one), Document(two), Document(one.Replace("v1", "v2", StringComparison.Ordinal) + ", " + two) })
                CoreAssert.True(together != show(await LoadAsync(ct, other).ConfigureAwait(false)), "other changes have another hash");
        }

        private static async Task RefusedAsync(CancellationToken ct)
        {
            Dictionary<string, string> faults = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { Document(Bare(), "outputs"), "changes the built-in suite 'outputs', which does not exist; the nearest one is 'output'" },
                { Document(Bare("", "output.json.bar")), "changes the test 'output.json.bar', which the built-in suite 'output' does not have; the nearest one is 'output.json.bare'" },
                { Document(Bare() + ", " + Bare()), "the test 'output.json.bare' is already changed in memory: changes-0.json" },
                { Document(Bare("", "output.json.bare", "output.other")), "must keep the subDimension 'output.json'" },
                { Document(Bare()).Replace("outputJsonBare", "outputGone", StringComparison.Ordinal), "memory: changes-0.json: template 'output.json.bare': unknown generator 'outputGone'" },
                { Document(""), "no templates" },
                { Document(Bare(), "output", "0"), "baseVersion is missing or below 1" },
                { Document(Bare()).Replace("\"changes\": 1", "\"changes\": 2", StringComparison.Ordinal), "changes must be 1 (found 2)" },
                { Document(Bare()).Replace("\"changes\": 1", "\"changes\": null", StringComparison.Ordinal), "the value at $.changes must be a number" },
                { Document(Bare()).Replace("\"suite\": \"output\",", "", StringComparison.Ordinal), "$.suite is required" },
                { Document(Bare()).Replace("\"baseVersion\"", "\"baseversion\"", StringComparison.Ordinal), "$.baseversion is not a known field; the nearest one is 'baseVersion'" },
                { Document(Bare(", \"case\": []")), "$.templates[0].case is not a known field; the nearest one is 'cases'" },
                { Document("null"), "changes-0.json" },
                { Document(Bare()).Replace("[ \"text\" ]", "3", StringComparison.Ordinal), "invalid JSON" },
                { "{ \"changes\": 1, \"templates\": ", "changes-0.json: invalid JSON" }
            };
            foreach (KeyValuePair<string, string> fault in faults)
            {
                SuiteValidationException refused = await Packs.PackAssert.ThrowsAsync<SuiteValidationException>(() => LoadAsync(ct, fault.Key), fault.Value).ConfigureAwait(false);
                CoreAssert.True(refused.Message.Contains(fault.Value, StringComparison.Ordinal), "'" + fault.Value + "' in: " + refused.Message);
            }
            EvaluationRequest alone = new EvaluationRequest { IncludeBuiltInSuites = false };
            alone.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", Document(Bare())));
            SuiteValidationException without = await Packs.PackAssert.ThrowsAsync<SuiteValidationException>(() => new WaffleEvaluator().LoadSuitesAsync(alone, ct), "without the built-in suites").ConfigureAwait(false);
            CoreAssert.True(without.Message.Contains("the built-in suites are not loaded", StringComparison.Ordinal), without.Message);
        }

        private static async Task BaseVersionAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await LoadAsync(ct, Document(Bare(), "output", "2")).ConfigureAwait(false);
            ReportMessage message = loaded.Messages.Single();
            CoreAssert.Equal("suiteChangesVersion output 2 3", message.Code + " " + message.Parameters["suite"] + " " + message.Parameters["from"] + " " + message.Parameters["to"], "message");
            EvaluationRequest request = FlawRunner.Request(new List<string> { "output.json.bare" }, 1, 1);
            request.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", Document(Bare(), "output", "2")));
            using (ScriptedSubject subject = new ScriptedSubject(r => new SubjectResponse { Content = "x" }))
            {
                request.Subject = subject;
                EvaluationReport report = await new WaffleEvaluator().RunAsync(request, null, ct).ConfigureAwait(false);
                CoreAssert.True(report.Warnings.Contains(message.Text) && report.Messages!.Any(m => m.Code == "suiteChangesVersion"), "warning of the report: " + String.Join("; ", report.Warnings));
            }
            CoreAssert.Equal(0, (await LoadAsync(ct, Document(Bare())).ConfigureAwait(false)).Messages.Count, "the present version");
        }

        private static async Task ValidateAsync(CancellationToken ct)
        {
            string own = OwnCaseTests.Own("mine");
            SuiteValidationResult good = await new WaffleEvaluator().ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", Document(Bare(", \"casesOnly\": true, \"cases\": [ " + own + " ]"), "output", "1")), ct).ConfigureAwait(false);
            CoreAssert.True(good.Valid && good.Suites == 1 && good.Templates == 1 && good.Cases == 1, good.Suites + " " + good.Templates + " " + good.Cases + " " + String.Join("; ", good.Errors));
            CoreAssert.True(good.Warnings.Any(w => w.Contains("made for version 1", StringComparison.Ordinal)), "the version: " + String.Join("; ", good.Warnings));
            SuiteValidationResult bad = await new WaffleEvaluator().ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", Document(Bare(", \"casesOnly\": true, \"cases\": [ " + own.Replace("ANSWER: mine", "ANSWER: yours", StringComparison.Ordinal) + " ]"))), ct).ConfigureAwait(false);
            CoreAssert.True(!bad.Valid && bad.Errors.Single().Contains("output.json.bare/c-mine", StringComparison.Ordinal), String.Join("; ", bad.Errors));
            SuiteValidationResult off = await new WaffleEvaluator().ValidateSuiteSourceAsync(new InMemorySuiteSource().Add("a.json", Document(Bare(", \"enabled\": false"))), ct).ConfigureAwait(false);
            CoreAssert.True(off.Valid && off.Templates == 1 && off.Cases == 0, "a test that is off: " + String.Join("; ", off.Errors));
        }

        private static string Scores(EvaluationReport report)
        {
            return String.Join(" ", report.Cases.Select(c => c.CaseId + "=" + c.Score));
        }

        private static async Task FolderAsync(CancellationToken ct)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-changes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, "changes.json");
                File.WriteAllText(file, Document(Bare(", \"casesOnly\": true, \"cases\": [ " + OwnCaseTests.Own("mine") + ", " + OwnCaseTests.Own("yours", "\"replaces\": \"v0\",") + " ]")));
                EvaluationRequest request = FlawRunner.Request(new List<string> { "output.json.bare", "output.json.schema" }, 2, 1);
                request.SuiteDirectories.Add(folder);
                request.Transcripts = TranscriptRetentionEnum.All;
                WaffleEvaluator ev = new WaffleEvaluator();
                EvaluationPlan plan = await ev.PlanAsync(request, ct).ConfigureAwait(false);
                EvaluationReport report;
                using (BehaviorSubject subject = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
                {
                    request.Subject = subject;
                    report = await ev.RunAsync(request, null, ct).ConfigureAwait(false);
                }
                CoreAssert.True(Scores(report).Contains("output.json.bare/c-mine=1 output.json.bare/v0=1", StringComparison.Ordinal), Scores(report));
                SuiteInfo info = report.Suites.Single(s => s.Id == "output");
                CoreAssert.Equal("output.json.bare " + folder + " embedded", String.Join(",", info.ChangedTests!) + " " + String.Join(",", info.ChangesSources!) + " " + info.Source, "report");
                EvaluationReport back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                // Scores come from the checks, so a case with failed ones was not graded again.
                foreach (CheckResult check in back.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks)) check.Status = CheckStatusEnum.Failed;
                EvaluationReport replay = await ev.ReplayAsync(back, null, ct).ConfigureAwait(false);
                CoreAssert.Equal(Scores(report), Scores(replay), "replayed with the folder");
                CoreAssert.True(!replay.Messages!.Any(m => m.Code.StartsWith("suite", StringComparison.Ordinal)), "no warning about suites: " + String.Join("; ", replay.Warnings));

                File.Delete(file);
                replay = await ev.ReplayAsync(back, null, ct).ConfigureAwait(false);
                CoreAssert.True(replay.Cases.Where(c => c.Template == "output.json.bare").All(c => c.Score == 0) && replay.Cases.Where(c => c.Template == "output.json.schema").All(c => c.Score == 1), "without the changes: " + Scores(replay));
                CoreAssert.Equal("output", replay.Messages!.Single(m => m.Code == "suiteChangesMissing").Parameters["suite"], "and says so");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static RankingRun Run(string model, int pass, string? changes)
        {
            RankingRun ret = RankingData.Run(model, new List<string> { "code" }, 9, 6, (d, t, c) => (t * 5 + c) % 12 < pass ? 1 : 0);
            foreach (SuiteInfo s in ret.Suites) s.ChangesHash = changes;
            return ret;
        }

        private static Task RankingAsync(CancellationToken ct)
        {
            RankingOptions options = new RankingOptions { Dimensions = new List<string> { "code" } };
            RankingResult mixed = ModelRanker.Rank(new List<RankingRun> { Run("a", 9, null), Run("b", 4, null), Run("c", 11, "x"), Run("d", 11, "y") }, options);
            foreach (string model in new string[] { "c", "d" })
            {
                RankedModel m = mixed.Models.Single(x => x.Model == model);
                CoreAssert.True(m.RankFrom == null && m.Reasons.Any(r => r.Code == RankingReasonCodes.SuitesDiffer), model + " is not ranked with the originals");
            }
            CoreAssert.True(mixed.Models.Count(m => m.RankFrom != null && m.PoolModels == 2) == 2, "the originals are ranked");
            CoreAssert.True(ModelRanker.Rank(new List<RankingRun> { Run("a", 9, "x"), Run("b", 4, "x") }, options).Models.All(m => m.RankFrom != null), "the same changes can be ranked");
            CoreAssert.Equal(0, TestQuality.Compute(new int[] { 1, 2, 3, 4, 5 }.Select(i => Run("m" + i, i * 2, i < 3 ? "x" : null)).ToList()).Count, "test quality does not pool them");
            CoreAssert.True(TestQuality.Compute(new int[] { 1, 2, 3, 4, 5 }.Select(i => Run("m" + i, i * 2, "x")).ToList()).Count > 0, "five models with the same changes");
            return Task.CompletedTask;
        }

        private static async Task CompareAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            List<EvaluationReport> reports = new List<EvaluationReport>();
            foreach (string? changes in new string?[] { null, Document(Bare(", \"description\": \"x\"")) })
            {
                EvaluationRequest request = FlawRunner.Request(new List<string> { "output.json.bare" }, 2, 1);
                if (changes != null) request.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", changes));
                using (ScriptedSubject subject = new ScriptedSubject(r => new SubjectResponse { Content = "{}" }))
                {
                    request.Subject = subject;
                    reports.Add(await ev.RunAsync(request, null, ct).ConfigureAwait(false));
                }
            }
            ComparisonReport compared = await ev.CompareAsync(reports[0], reports[1], null, ct).ConfigureAwait(false);
            CoreAssert.True(compared.Warnings.Any(w => w.Contains("output", StringComparison.Ordinal)), "warnings: " + String.Join("; ", compared.Warnings));
            compared = await ev.CompareAsync(reports[1], reports[1], null, ct).ConfigureAwait(false);
            CoreAssert.True(!compared.Warnings.Any(w => w.Contains("suite", StringComparison.OrdinalIgnoreCase)), "the same changes: " + String.Join("; ", compared.Warnings));
        }

        private static Task ReportAsync(CancellationToken ct)
        {
            EvaluationReport report = new EvaluationReport { RunId = "wfr_test" };
            report.Suites.Add(new SuiteInfo { Id = "a", Version = 2, Sha256 = "s", Source = "embedded" });
            string json = JsonReportWriter.Serialize(report);
            foreach (string field in new string[] { "changedTests", "changesHash", "changesSources" }) CoreAssert.True(!json.Contains(field, StringComparison.Ordinal), field + " is left out");
            CoreAssert.Equal("2 s", report.Suites[0].VersionKey(), "key");
            report.Suites[0].ChangedTests = new List<string> { "a.b" };
            report.Suites[0].ChangesHash = "h";
            report.Suites[0].ChangesSources = new List<string> { "f" };
            SuiteInfo back = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report)).Suites[0];
            CoreAssert.Equal("a.b h f 2 s h", back.ChangedTests![0] + " " + back.ChangesHash + " " + back.ChangesSources![0] + " " + back.VersionKey(), "round trip");
            return Task.CompletedTask;
        }

        private static Task GuardsAsync(CancellationToken ct)
        {
            SuiteChanges c = new SuiteChanges { Changes = -1, BaseVersion = -5, Suite = null!, Templates = null! };
            CoreAssert.True(c.Changes == 0 && c.BaseVersion == 0 && c.Suite == "" && c.Templates.Count == 0, "clamped");
            CoreAssert.Throws<ArgumentException>(() => new SuiteChanges { Templates = new List<CaseTemplate> { null! } }, "a null template");
            SuiteInfo info = new SuiteInfo { ChangedTests = new List<string>(), ChangesHash = " ", ChangesSources = null };
            CoreAssert.True(info.ChangedTests == null && info.ChangesHash == null && info.ChangesSources == null, "nothing changed is null");
            CoreAssert.Throws<ArgumentException>(() => new SuiteInfo { ChangedTests = new List<string> { null! } }, "a null id");
            CoreAssert.Throws<ArgumentException>(() => new LoadedSuites { Messages = new List<ReportMessage> { null! } }, "a null message");
            CoreAssert.Throws<ArgumentNullException>(() => SuiteLoader.ApplyChanges(null!, new List<string>()), "null suites");
            CoreAssert.Throws<ArgumentNullException>(() => SuiteLoader.ApplyChanges(new LoadedSuites(), null!), "null errors");
            return Task.CompletedTask;
        }
    }
}
