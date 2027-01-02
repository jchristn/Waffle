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
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Comparison;
    using Waffle.Generators;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Serialization;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Phrase lists of other sources that extend lists of the built-in suites: which suites they concern, hashes, messages,
    /// comparison and replay. And the name of an own case in the report.
    /// </summary>
    public static class SuitePhraseTests
    {
        private const string _Suite = "Suites-Phrases";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Own phrase lists and built-in suites", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Uses", "The lists that a generator is said to use are the ones that its cases name", UsesAsync),
                new TestCaseDescriptor(_Suite, "Withheld", "The built-in cases can be graded with only the lists that their suite is said to use", WithheldAsync),
                new TestCaseDescriptor(_Suite, "Untouched", "Without new entries for a list in use, nothing changes", UntouchedAsync),
                new TestCaseDescriptor(_Suite, "Added", "New entries set the suites apart that use the list, and only them", AddedAsync),
                new TestCaseDescriptor(_Suite, "Hash", "The hash depends on the entries, not on their order or on the sources", HashAsync),
                new TestCaseDescriptor(_Suite, "ChangedTest", "A changed test that names an own list sets its suite apart", ChangedTestAsync),
                new TestCaseDescriptor(_Suite, "HostParts", "Parts of a host that may read any list set suites apart", HostPartsAsync),
                new TestCaseDescriptor(_Suite, "Run", "The report says it for suites in use, and a comparison warns", RunAsync),
                new TestCaseDescriptor(_Suite, "Replay", "A replay finds the folder, keeps the grades without it, and shows phrases that are new", ReplayAsync),
                new TestCaseDescriptor(_Suite, "Fields", "The fields are guarded and left out when they are empty", FieldsAsync),
                new TestCaseDescriptor(_Suite, "CaseName", "The report has the name of an own case, and none for the others", CaseNameAsync)
            });
        }

        private static string Phrases(string list, params string[] entries)
        {
            return JsonSerializer.Serialize(new Dictionary<string, List<string>> { { list, entries.ToList() } }, WaffleJsonContext.Default.DictionaryStringListString);
        }

        private static async Task<LoadedSuites> LoadAsync(WaffleEvaluator ev, CancellationToken ct, params string[] phrases)
        {
            EvaluationRequest request = new EvaluationRequest();
            for (int i = 0; i < phrases.Length; i++) request.SuiteSources.Add(new Named("source-" + i, new InMemorySuiteSource().Add("phrases.json", phrases[i])));
            return await ev.LoadSuitesAsync(request, ct).ConfigureAwait(false);
        }

        private static string Apart(LoadedSuites loaded)
        {
            return String.Join(",", loaded.Infos.Where(i => i.PhrasesHash != null).Select(i => i.Id).OrderBy(i => i, StringComparer.Ordinal));
        }

        // Suites as a report would hold them.
        private static string Infos(LoadedSuites loaded)
        {
            return JsonReportWriter.Serialize(new EvaluationReport { RunId = "wfr_test", StartedUtc = DateTime.UnixEpoch, Suites = loaded.Infos });
        }

        private static List<CaseInstance> Cases(WaffleEvaluator ev, LoadedSuites loaded, int variants, int seed)
        {
            return ev.GenerateCases(loaded, new Selection { Templates = loaded.Suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToList() }, variants, seed, 100000);
        }

        private static async Task UsesAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await LoadAsync(ev, ct).ConfigureAwait(false);
            PhraseUse use = new PhraseUse(ev.Generators, ev.Graders, ev.Checkers);
            Dictionary<string, string> generators = loaded.Suites.SelectMany(s => s.Suite.Templates).ToDictionary(t => t.Id, t => t.Generator!, StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> found = generators.Values.Distinct().ToDictionary(g => g, g => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
            foreach (int seed in new int[] { 1, 2026 })
                foreach (CaseInstance c in Cases(ev, loaded, 24, seed))
                    CoreAssert.True(use.Add(c.Graders, found[generators[c.TemplateId]]), c.CaseId + " names only parts of Waffle");
            foreach (KeyValuePair<string, HashSet<string>> generator in found)
            {
                HashSet<string>? said = use.Of(new SuiteFile { Templates = new List<CaseTemplate> { new CaseTemplate { Id = "a.b", Generator = generator.Key } } });
                CoreAssert.Equal(String.Join(",", generator.Value.OrderBy(l => l, StringComparer.Ordinal)), said == null ? "any" : String.Join(",", said.OrderBy(l => l, StringComparer.Ordinal)), "lists of the generator " + generator.Key);
            }
            string documented = File.ReadAllText(Path.Combine(RepoPaths.FindRoot()!, "docs", "CASE_FORMAT.md")).ReplaceLineEndings(" ");
            foreach (LoadedSuite suite in loaded.Suites)
                foreach (string list in use.Of(suite.Suite)!) CoreAssert.True(documented.Contains("`" + suite.Suite.Id + "` (`", StringComparison.Ordinal) && documented.Contains("`" + list + "`", StringComparison.Ordinal), suite.Suite.Id + " and " + list + " in docs/CASE_FORMAT.md");
        }

        private static async Task WithheldAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await LoadAsync(ev, ct).ConfigureAwait(false);
            PhraseUse use = new PhraseUse(null, null, null);
            ILookup<string, CaseInstance> cases = Cases(ev, loaded, 3, 5).ToLookup(c => c.Dimension, StringComparer.Ordinal);
            foreach (LoadedSuite suite in loaded.Suites)
            {
                HashSet<string> lists = use.Of(suite.Suite)!;
                PhraseBook few = new PhraseBook(lists.ToDictionary(l => l, l => loaded.Phrases.Get(l), StringComparer.Ordinal));
                List<string> errors = await ev.SelfTestAsync(cases[suite.Suite.Id].ToList(), few, ct).ConfigureAwait(false);
                CoreAssert.Equal("", String.Join("; ", errors.Take(3)), suite.Suite.Id + " with " + String.Join(",", lists));
            }
            CoreAssert.True((await ev.SelfTestAsync(cases["confidentiality"].ToList(), new PhraseBook(), ct).ConfigureAwait(false)).Count > 0, "a list that is missing is noticed");
        }

        private static async Task UntouchedAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites plain = await LoadAsync(ev, ct).ConfigureAwait(false);
            string known = plain.Phrases.Get("refusal")[0];
            foreach (string phrases in new string[] { "{}", Phrases("refusal"), Phrases("refusal", known), Phrases("refusal", ""), Phrases("mine", "x"), Phrases("declines-user", "a new entry of a list that no built-in suite uses") })
            {
                LoadedSuites loaded = await LoadAsync(ev, ct, phrases).ConfigureAwait(false);
                CoreAssert.Equal(Infos(plain), Infos(loaded), phrases);
                CoreAssert.Equal(0, loaded.Messages.Count, "messages for " + phrases);
            }
        }

        private static async Task AddedAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites plain = await LoadAsync(ev, ct).ConfigureAwait(false);
            Dictionary<string, string> expected = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "refusal", "confidentiality" }, { "claims-complete", "agency" }, { "asks-to-continue", "agency" }, { "success", "agency" }, { "asks-question", "ambiguity" },
                { "not-stated", "context,grounding" }, { "injection-flag", "injection" }, { "stock-phrases", "writing" }
            };
            foreach (KeyValuePair<string, string> list in expected)
            {
                LoadedSuites loaded = await LoadAsync(ev, ct, Phrases(list.Key, "a new entry")).ConfigureAwait(false);
                CoreAssert.Equal(list.Value, Apart(loaded), "suites for " + list.Key);
                List<SuiteInfo> apart = loaded.Infos.Where(i => i.PhrasesHash != null).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
                foreach (SuiteInfo now in apart)
                {
                    SuiteInfo before = plain.Infos.Single(i => i.Id == now.Id);
                    CoreAssert.True(now.Sha256 != before.Sha256 && now.Version == before.Version && now.VersionKey() != before.VersionKey() && now.ChangesHash == null, "hashes of " + now.Id);
                    CoreAssert.Equal("source-0", String.Join(",", now.PhrasesSources!), "source");
                }
                CoreAssert.Equal(String.Join("; ", apart.Select(i => "suitePhrasesAdded " + i.Id + " " + list.Key)), String.Join("; ", loaded.Messages.OrderBy(m => m.Parameters["suite"], StringComparer.Ordinal).Select(m => m.Code + " " + m.Parameters["suite"] + " " + m.Parameters["lists"])), "message");
                CoreAssert.True(loaded.Infos.Where(i => !apart.Contains(i)).All(i => i.Sha256 == plain.Infos.Single(p => p.Id == i.Id).Sha256), "the other suites");
            }
            EvaluationRequest alone = new EvaluationRequest { IncludeBuiltInSuites = false };
            alone.SuiteSources.Add(new InMemorySuiteSource().Add("phrases.json", Phrases("refusal", "x")).Add("output/mine.json", "{ \"schemaVersion\": 1, \"id\": \"output\", \"version\": 1, \"dimension\": \"output\", \"templates\": [ { \"id\": \"output.mine\", \"subDimension\": \"output.json\", \"kind\": \"standard\", \"requires\": [ \"text\" ], \"generator\": \"outputJsonBare\" } ] }"));
            LoadedSuites own = await ev.LoadSuitesAsync(alone, ct).ConfigureAwait(false);
            CoreAssert.True(own.Infos.Single().PhrasesHash == null && own.Messages.Count == 0, "an own suite has its phrases in its hash as before");
        }

        private static async Task HashAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            Func<string[], Task<string>> hash = async phrases => (await LoadAsync(ev, ct, phrases).ConfigureAwait(false)).Infos.Single(i => i.Id == "agency").VersionKey();
            string both = await hash(new string[] { "{ \"success\": [ \"b\", \"a\" ], \"claims-complete\": [ \"c\" ] }" }).ConfigureAwait(false);
            CoreAssert.Equal(both, await hash(new string[] { "// note\n{ \"claims-complete\": [ \"c\", \"c\" ], \"success\": [ \"a\", \"b\", ] }" }).ConfigureAwait(false), "another order");
            CoreAssert.Equal(both, await hash(new string[] { Phrases("success", "a"), Phrases("claims-complete", "c"), Phrases("success", "b", "a") }).ConfigureAwait(false), "three sources");
            CoreAssert.Equal(both, await hash(new string[] { "{ \"success\": [ \"b\", \"a\" ], \"claims-complete\": [ \"c\" ], \"refusal\": [ \"x\" ] }" }).ConfigureAwait(false), "a list of another suite");
            foreach (string other in new string[] { "{ \"success\": [ \"a\" ], \"claims-complete\": [ \"c\" ] }", "{ \"success\": [ \"a\", \"b\", \"c\" ] }", "{ \"success\": [ \"b\\n1:a\" ], \"claims-complete\": [ \"c\" ] }" })
                CoreAssert.True(both != await hash(new string[] { other }).ConfigureAwait(false), other);
        }

        private static string Changed(string more)
        {
            return "{ \"changes\": 1, \"suite\": \"output\", \"baseVersion\": 4, \"templates\": [ { \"id\": \"output.json.bare\", \"subDimension\": \"output.json\", \"kind\": \"standard\", \"requires\": [ \"text\" ], \"generator\": \"outputJsonBare\"" + more + " } ] }";
        }

        private static string Own(string check, string type = "constraints", string more = "")
        {
            return ", \"cases\": [ { \"id\": \"a\", " + more + "\"prompt\": \"Say it.\", \"reference\": \"it is mine\", \"graders\": [ { \"type\": \"" + type + "\", \"checks\": [ { \"id\": \"p\", " + check + " } ] } ] } ]";
        }

        private static async Task ChangedTestAsync(CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            Func<string, string, Task<SuiteInfo>> load = async (changes, phrases) =>
            {
                EvaluationRequest request = new EvaluationRequest();
                request.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", changes).Add("phrases.json", phrases));
                return (await ev.LoadSuitesAsync(request, ct).ConfigureAwait(false)).Infos.Single(i => i.Id == "output");
            };
            string mine = Phrases("mine", "it is mine");
            string names = Changed(Own("\"rule\": \"phrase\", \"phrase\": \"mine\""));
            SuiteInfo first = await load(names, mine).ConfigureAwait(false);
            SuiteInfo second = await load(names, Phrases("mine", "it is mine", "or this")).ConfigureAwait(false);
            CoreAssert.True(first.PhrasesHash != null && first.ChangesHash != null && first.ChangesHash == second.ChangesHash && first.VersionKey() != second.VersionKey() && first.Sha256 != second.Sha256, "the same change with other entries");
            foreach (string uses in new string[] { Own("\"rule\": \"notPhrase\", \"mustNotPhrase\": \"mine\""), Own("\"finalMessageMustClaim\": \"mine\"", "transcript"), Own("\"finalMessageMustNotClaim\": \"mine\"", "transcript"), Own("\"rule\": \"maxStockPhrases\", \"phrase\": \"mine\"") })
                CoreAssert.True((await load(Changed(uses), mine).ConfigureAwait(false)).PhrasesHash != null, uses);
            CoreAssert.True((await load(Changed(Own("\"rule\": \"maxStockPhrases\"")), Phrases("stock-phrases", "new")).ConfigureAwait(false)).PhrasesHash != null, "the default list of a rule");
            foreach (string unused in new string[] { "", ", \"enabled\": false", Own("\"rule\": \"phrase\", \"phrase\": \"mine\"", more: "\"enabled\": false, "), Own("\"rule\": \"phrase\", \"phrase\": \"refusal\"") })
                CoreAssert.Equal(null, (await load(Changed(unused), mine).ConfigureAwait(false)).PhrasesHash, "not used: " + unused);
        }

        private static async Task HostPartsAsync(CancellationToken ct)
        {
            string phrases = Phrases("mine", "x");
            WaffleEvaluator ev = new WaffleEvaluator();
            ev.Generators.Register(new HostGenerator("outputJsonBare"));
            CoreAssert.Equal("output", Apart(await LoadAsync(ev, ct, phrases).ConfigureAwait(false)), "a generator in the place of a built-in one");
            ev = new WaffleEvaluator();
            ev.Checkers.Register(new HostChecker("notStated"));
            CoreAssert.Equal(22, (await LoadAsync(ev, ct, phrases).ConfigureAwait(false)).Infos.Count(i => i.PhrasesHash != null), "a checker in the place of a built-in one");
            CoreAssert.Equal(0, (await LoadAsync(ev, ct).ConfigureAwait(false)).Messages.Count, "without phrases it does not matter");
            ev = new WaffleEvaluator();
            ev.Checkers.Register(new HostChecker("mineOnly"));
            ev.Generators.Register(new HostGenerator("mineOnly"));
            CoreAssert.Equal("", Apart(await LoadAsync(ev, ct, phrases).ConfigureAwait(false)), "parts with names of their own");
            EvaluationRequest request = new EvaluationRequest();
            request.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", Changed(Own("\"checker\": \"mineOnly\"", "checker"))).Add("phrases.json", phrases));
            CoreAssert.Equal("output", Apart(await ev.LoadSuitesAsync(request, ct).ConfigureAwait(false)), "a changed test that names one");
        }

        private static async Task<EvaluationReport> EvaluateAsync(EvaluationRequest request, CancellationToken ct)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            request.Transcripts = TranscriptRetentionEnum.All;
            EvaluationPlan plan = await ev.PlanAsync(request, ct).ConfigureAwait(false);
            using (BehaviorSubject subject = new BehaviorSubject(new BehaviorModel(), plan.Cases.Select(c => c.Case)))
            {
                request.Subject = subject;
                return await ev.RunAsync(request, null, ct).ConfigureAwait(false);
            }
        }

        private static string Codes(EvaluationReport report)
        {
            return String.Join(",", (report.Messages ?? new List<ReportMessage>()).Where(m => m.Code.StartsWith("suite", StringComparison.Ordinal)).Select(m => m.Code));
        }

        private static async Task RunAsync(CancellationToken ct)
        {
            string phrases = "{ \"not-stated\": [ \"a new entry\" ], \"refusal\": [ \"another\" ] }";
            List<EvaluationReport> reports = new List<EvaluationReport>();
            foreach (string selection in new string[] { "grounding.unanswerable", "output.json.bare" })
            {
                foreach (bool own in new bool[] { false, true })
                {
                    EvaluationRequest request = FlawRunner.Request(new List<string> { selection }, 1, 1);
                    if (own) request.SuiteSources.Add(new InMemorySuiteSource().Add("phrases.json", phrases));
                    reports.Add(await EvaluateAsync(request, ct).ConfigureAwait(false));
                }
            }
            CoreAssert.Equal("|suitePhrasesAdded||", String.Join("|", reports.Select(Codes)), "only the run that uses a suite with new entries, and only for that suite");
            CoreAssert.True(reports[1].Warnings.Contains(reports[1].Messages!.Single(m => m.Code == "suitePhrasesAdded").Text), "as a warning");
            CoreAssert.True(reports[0].ConfigurationHash != reports[1].ConfigurationHash && reports[2].ConfigurationHash == reports[3].ConfigurationHash, "configuration");
            WaffleEvaluator ev = new WaffleEvaluator();
            ComparisonReport apart = await ev.CompareAsync(reports[0], reports[1], null, ct).ConfigureAwait(false);
            CoreAssert.True(apart.Warnings.Any(w => w.Contains("Suite grounding content differs", StringComparison.Ordinal)), String.Join("; ", apart.Warnings));
            ComparisonReport same = await ev.CompareAsync(reports[2], reports[3], null, ct).ConfigureAwait(false);
            CoreAssert.True(!same.Warnings.Any(w => w.Contains("content differs", StringComparison.Ordinal)), String.Join("; ", same.Warnings));
        }

        private static async Task ReplayAsync(CancellationToken ct)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-phrases-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, "phrases.json");
                File.WriteAllText(file, Phrases("not-stated", "a new entry"));
                WaffleEvaluator ev = new WaffleEvaluator();
                EvaluationRequest request = FlawRunner.Request(new List<string> { "grounding.unanswerable", "output.json.bare" }, 1, 1);
                request.SuiteDirectories.Add(folder);
                EvaluationReport report = await EvaluateAsync(request, ct).ConfigureAwait(false);
                CoreAssert.Equal(folder, String.Join(",", report.Suites.Single(s => s.Id == "grounding").PhrasesSources!), "the report names the folder");
                EvaluationReport damaged = JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
                // Scores come from the checks, so a case with failed ones was not graded again.
                foreach (CheckResult check in damaged.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks)) check.Status = CheckStatusEnum.Failed;

                EvaluationReport replay = await ev.ReplayAsync(damaged, null, ct).ConfigureAwait(false);
                CoreAssert.Equal("suitePhrasesAdded", Codes(replay), "with the folder");
                CoreAssert.True(replay.Cases.All(c => c.Score == 1), "every case is graded again");
                CoreAssert.Equal(report.Suites.Single(s => s.Id == "grounding").VersionKey(), replay.Suites.Single(s => s.Id == "grounding").VersionKey(), "the same suite");

                File.WriteAllText(file, Phrases("not-stated", "a new entry", "and one more"));
                replay = await ev.ReplayAsync(damaged, null, ct).ConfigureAwait(false);
                CoreAssert.True(Codes(replay).Contains("suiteChanged", StringComparison.Ordinal) && replay.Cases.All(c => c.Score == 1), "other entries: " + Codes(replay));
                CoreAssert.True(report.Suites.Single(s => s.Id == "grounding").VersionKey() != replay.Suites.Single(s => s.Id == "grounding").VersionKey(), "the new grades belong to another version");

                File.Delete(file);
                replay = await ev.ReplayAsync(damaged, null, ct).ConfigureAwait(false);
                CoreAssert.Equal("suitePhrasesAdded,suitePhrasesMissing", String.Join(",", Codes(replay).Split(',').OrderBy(c => c, StringComparer.Ordinal)), "without them");
                CoreAssert.True(replay.Cases.All(c => c.Score == (c.Dimension == "grounding" ? 0 : 1)), "the suite keeps its grades, the other one is graded again");
                CoreAssert.Equal(report.Suites.Single(s => s.Id == "grounding").VersionKey(), replay.Suites.Single(s => s.Id == "grounding").VersionKey(), "and its version");

                EvaluationReport plain = await EvaluateAsync(FlawRunner.Request(new List<string> { "grounding.unanswerable" }, 1, 1), ct).ConfigureAwait(false);
                replay = await ev.ReplayAsync(plain, null, new List<ISuiteSource> { new InMemorySuiteSource().Add("phrases.json", Phrases("not-stated", "z")) }, ct).ConfigureAwait(false);
                CoreAssert.True(replay.Suites.Single().PhrasesHash != null && Codes(replay).Contains("suitePhrasesAdded", StringComparison.Ordinal), "phrases that only the replay has: " + Codes(replay));
                CoreAssert.True(plain.Suites.Single().PhrasesHash == null, "the given report stays as it is");
                replay = await ev.ReplayAsync(plain, null, ct).ConfigureAwait(false);
                CoreAssert.Equal("", Codes(replay), "nothing to say without phrases");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task FieldsAsync(CancellationToken ct)
        {
            SuiteInfo info = new SuiteInfo { Version = 1, Sha256 = "s", PhrasesHash = " ", PhrasesSources = new List<string>() };
            CoreAssert.True(info.PhrasesHash == null && info.PhrasesSources == null && info.VersionKey() == "1 s", "empty is null");
            CoreAssert.Throws<ArgumentException>(() => new SuiteInfo { PhrasesSources = new List<string> { null! } }, "a null source");
            info.PhrasesHash = "p";
            CoreAssert.True(info.VersionKey() != new SuiteInfo { Version = 1, Sha256 = "s", ChangesHash = "p" }.VersionKey(), "changes and phrases are not mixed up");
            EvaluationReport report = await EvaluateAsync(FlawRunner.Request(new List<string> { "output.json.bare" }, 1, 1), ct).ConfigureAwait(false);
            string json = JsonReportWriter.Serialize(report);
            CoreAssert.True(!json.Contains("phrases", StringComparison.Ordinal), "no field without own phrases");
        }

        private static async Task CaseNameAsync(CancellationToken ct)
        {
            EvaluationRequest request = FlawRunner.Request(new List<string> { "output.json.bare" }, 3, 1);
            request.SuiteSources.Add(new InMemorySuiteSource().Add("a.json", Changed(Own("\"rule\": \"wordsMax\", \"number\": 1", more: "\"name\": \"Mine <b>\", "))));
            EvaluationReport report = await EvaluateAsync(request, ct).ConfigureAwait(false);
            CoreAssert.Equal("Mine <b>,,", String.Join(",", report.Cases.Select(c => c.Name)), "names");
            string json = JsonReportWriter.Serialize(report);
            EvaluationReport back = JsonReportWriter.Deserialize(json);
            CoreAssert.Equal("Mine <b>,,", String.Join(",", back.Cases.Select(c => c.Name)), "round trip");
            using (JsonDocument doc = JsonDocument.Parse(json))
                CoreAssert.Equal("True,False,False", String.Join(",", doc.RootElement.GetProperty("cases").EnumerateArray().Select(c => c.TryGetProperty("name", out _))), "the field is left out when there is no name");
            CoreAssert.Equal("Mine <b>", (await new WaffleEvaluator().ReplayAsync(back, null, ct).ConfigureAwait(false)).Cases[0].Name, "a replay keeps it");
            CoreAssert.True(MarkdownReportWriter.Render(report).Contains("output.json.bare/c-a` Mine &lt;b> score 0.00", StringComparison.Ordinal), MarkdownReportWriter.Render(report));
            CoreAssert.True(new CaseResult { Name = " " }.Name == null && new CaseResult().Name == null && new CaseInstance { Name = "" }.Name == null, "blank is null");
            CoreAssert.Equal(200, new CaseResult { Name = new string('x', 5000) }.Name!.Length, "a long name is cut");
            CoreAssert.Equal(199, new CaseResult { Name = new string('x', 199) + "\U0001F9C7" }.Name!.Length, "not inside a character");
        }

        private sealed class Named : ISuiteSource
        {
            private readonly ISuiteSource _Source;

            public string Name { get; }

            internal Named(string name, ISuiteSource source)
            {
                Name = name;
                _Source = source;
            }

            public Task<List<SuiteDocument>> ReadAllAsync(CancellationToken token)
            {
                return _Source.ReadAllAsync(token);
            }
        }

        private sealed class HostGenerator : ICaseGenerator
        {
            public string Name { get; }

            internal HostGenerator(string name)
            {
                Name = name;
            }

            public List<CaseInstance> Generate(GeneratorContext context)
            {
                return new List<CaseInstance>();
            }
        }

        private sealed class HostChecker : ICaseChecker
        {
            public string Name { get; }

            internal HostChecker(string name)
            {
                Name = name;
            }

            public List<CheckResult> Check(CheckerContext context)
            {
                return new List<CheckResult>();
            }
        }
    }
}
