namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// Single cases of tests, changes of the tests that ship with Waffle, and actions on several tests, over HTTP.
    /// </summary>
    public static class TestCasesApiTests
    {
        private const string _Factory = "ambiguity.clear";
        private const string _Graders = "[{\"type\":\"constraints\",\"checks\":[{\"id\":\"number\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerTestCasesApi", "Cases and changes of tests", kind);
            suite.Add("Every", "Every test of Waffle: any case can be changed, all can be written out, and the written ones can stand alone", EveryAsync);
            suite.Add("Factory", "A case of a test of Waffle is changed, removed, brought back and restored to the original", FactoryAsync);
            suite.Add("Own", "Cases of an own test are added, listed, found, changed, duplicated and removed", OwnAsync);
            suite.Add("Undo", "What was removed goes back to its place", UndoAsync);
            suite.Add("Refused", "Wrong requests are refused with the place of each problem", RefusedAsync);
            suite.Add("Limits", "500 cases of a test, 200 at once, and 64 MiB of changes of a tenant fit, and no more", LimitsAsync);
            suite.Add("Conflicts", "Every write needs the hash that was read, and other tests of the suite do not matter", ConflictsAsync);
            suite.Add("Tenants", "A change belongs to one tenant, and viewers only read", TenantsAsync);
            suite.Add("Settings", "A test is turned off, described anew, and its generator gets other numbers", SettingsAsync);
            suite.Add("Lists", "The list of tests shows changes and numbers of cases, and filters by them", ListsAsync);
            suite.Add("Restore", "Changes are listed, counted and taken back, one or all", RestoreAsync);
            suite.Add("Bulk", "Several tests at once: on, off, copied, moved, deleted and put back, all or none", BulkAsync);
            suite.Add("Copy", "A test is copied with one, some or all of its cases", CopyAsync);
            suite.Add("Check", "One case is tried without storing it", CheckAsync);
            suite.Add("Trace", "Every change is in the audit log and reaches listeners", TraceAsync);
            suite.Add("Runs", "A waiting run keeps the changed tests it was created with, and its scores stand apart", RunsAsync);
            return suite.Build();
        }

        private static async Task<string> BuiltInAsync(ServerHost host, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/suites?builtIn=true", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Suite>>().Objects.Single().Id;
        }

        private static async Task<Suite> SuiteAsync(ServerHost host, string name, CancellationToken ct)
        {
            return (await host.Admin.PostAsync("/api/v1/suites", new { name, files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
        }

        private static JsonObject Case(string prompt, string? id = null)
        {
            JsonObject ret = new JsonObject { ["prompt"] = prompt, ["reference"] = "42", ["graders"] = JsonNode.Parse(_Graders) };
            if (id != null) ret["id"] = id;
            return ret;
        }

        private static async Task<TestDetail> AddTestAsync(ServerHost host, string suite, string name, CancellationToken ct)
        {
            JsonObject definition = Case("What is 6 times 7?");
            definition["dimension"] = "ambiguity";
            definition["subDimension"] = "ambiguity.clear";
            definition["kind"] = "control";
            return (await host.Admin.PostAsync("/api/v1/suites/" + suite + "/tests", new { name, definition }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
        }

        private static string Path(string suite, string test)
        {
            return "/api/v1/suites/" + suite + "/tests/" + test;
        }

        private static string KeyPath(string suite, string test, string key)
        {
            return Path(suite, test) + "/cases/" + Uri.EscapeDataString(key);
        }

        private static async Task<TestDetail> GetAsync(ServerHost host, string suite, string test, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync(Path(suite, test), ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
        }

        private static async Task<List<TestCaseInfo>> CasesAsync(ServerHost host, string suite, string test, string query, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync(Path(suite, test) + "/cases?maxResults=1000" + query, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestCaseInfo>>().Objects;
        }

        private static async Task<TestCaseDetail> CaseAsync(ServerHost host, string suite, string test, string key, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync(KeyPath(suite, test, key), ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
        }

        private static async Task RestoreAllAsync(ServerHost host, CancellationToken ct)
        {
            TestChangesSummary now = (await host.Admin.GetAsync("/api/v1/tests/changes/summary", ct).ConfigureAwait(false)).Expect(200).As<TestChangesSummary>();
            if (now.ChangesHash != null) (await host.Admin.DeleteAsync("/api/v1/tests/changes?changesHash=" + now.ChangesHash, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task EveryAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            List<TemplateInfo> tests = (await host.Viewer.GetAsync("/api/v1/templates?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects;
            CoreAssert.True(tests.Count > 150 && tests.All(t => t.CasesEditable && t.CaseCount > 0 && t.TestHash.Length > 0 && t.Enabled && !t.Changed), "every test can be edited");
            foreach (TemplateInfo test in tests)
            {
                List<TestCaseInfo> cases = await CasesAsync(host, suite, test.Id, "", ct).ConfigureAwait(false);
                CoreAssert.Equal(test.CaseCount, cases.Count, test.Id + " cases in the list");
                TestCaseInfo last = cases[cases.Count - 1];
                TestCaseDetail one = await CaseAsync(host, suite, test.Id, last.Key, ct).ConfigureAwait(false);
                CoreAssert.True(one.Editable && one.EditBlock == null && one.Origin == TestCaseOriginEnum.Generated && one.Key == last.Key, last.CaseId + " can be edited");
                one.Definition.Name = "changed by a person";
                TestCaseDetail put = (await host.Admin.PutAsync(KeyPath(suite, test.Id, last.Key), new { testHash = one.TestHash, definition = one.Definition }, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
                CoreAssert.True(put.Origin == TestCaseOriginEnum.Changed && put.CaseId == last.CaseId && put.Definition.Name == "changed by a person" && put.Original != null && put.TestHash != one.TestHash, last.CaseId + " is changed");
                string hash = put.TestHash;
                if (cases.Count > 1) hash = (await host.Admin.PostAsync(Path(suite, test.Id) + "/cases", new { testHash = hash, from = cases.Take(cases.Count - 1).Select(c => c.Key) }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>().TestHash;
                TestDetail alone = (await host.Admin.PutAsync(Path(suite, test.Id) + "/changes", new { testHash = hash, casesOnly = true }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
                CoreAssert.True(alone.CasesOnly && alone.OwnCases == cases.Count && alone.CaseCount == cases.Count && !alone.Editable && alone.EditBlock == TestEditBlocks.BuiltIn && alone.Change!.CasesChanged == cases.Count, test.Id + " has only written cases");
                (await host.Admin.DeleteAsync(Path(suite, test.Id) + "/changes?testHash=" + alone.TestHash, ct).ConfigureAwait(false)).Expect(200);
            }
            TestChangesSummary none = (await host.Viewer.GetAsync("/api/v1/tests/changes/summary", ct).ConfigureAwait(false)).Expect(200).As<TestChangesSummary>();
            CoreAssert.True(none.ChangedTests == 0 && none.ChangesHash == null && none.Valid, "nothing is left");
        }

        private static async Task FactoryAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            TestDetail original = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            List<TestCaseInfo> cases = await CasesAsync(host, suite, _Factory, "", ct).ConfigureAwait(false);
            string key = cases[1].Key;
            // Removed: it stays in the list and is off, and no run uses it.
            TestCasesResponse gone = (await host.Admin.DeleteAsync(KeyPath(suite, _Factory, key) + "?testHash=" + original.TestHash, ct).ConfigureAwait(false)).Expect(200).As<TestCasesResponse>();
            CoreAssert.True(gone.Cases.Single().Key == key && !gone.Cases[0].Enabled && gone.Removed.Count == 0 && gone.SuiteHash == original.SuiteHash, "a generated case is left out");
            CoreAssert.True((await CasesAsync(host, suite, _Factory, "&enabled=false", ct).ConfigureAwait(false)).Single().Key == key, "it is the only one that is off");
            TestCaseDetail read = await CaseAsync(host, suite, _Factory, key, ct).ConfigureAwait(false);
            CoreAssert.True(!read.Enabled && read.Origin == TestCaseOriginEnum.Generated && read.Definition.Prompt != null, "it can still be read");
            // A change of it brings it back in another form.
            read.Definition.Prompt = "What is 6 times 7? Braces {{stay}} text.";
            read.Definition.Reference = "42";
            JsonObject definition = (JsonObject)JsonNode.Parse(ServerJson.Serialize(read.Definition))!;
            definition["graders"] = JsonNode.Parse(_Graders);
            TestCaseDetail changed = (await host.Admin.PutAsync(KeyPath(suite, _Factory, key), new { testHash = gone.TestHash, definition }, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
            CoreAssert.True(changed.Enabled && changed.Origin == TestCaseOriginEnum.Changed && changed.Definition.Prompt!.Contains("{{stay}}", StringComparison.Ordinal) && changed.Definition.Replaces == key && changed.Original!.Prompt != changed.Definition.Prompt, "changed");
            TemplatePreviewResponse preview = (await host.Viewer.PostAsync("/api/v1/templates/" + _Factory + "/preview", new { variants = 5 }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>();
            CoreAssert.True(preview.Changed && preview.Enabled && preview.FactoryTests == FactoryTestsEnum.Changed && preview.Cases.Any(c => c.Sessions[0].Turns[0].User == changed.Definition.Prompt), "the preview shows it");
            CoreAssert.True(!(await host.Viewer.PostAsync("/api/v1/templates/" + _Factory + "/preview", new { variants = 5, factoryTests = "original" }, ct).ConfigureAwait(false)).Expect(200).Text.Contains("{{stay}}", StringComparison.Ordinal), "and the original on request");
            // Deleting a changed case leaves its place empty, unless the original is asked for.
            TestCasesResponse restored = (await host.Admin.DeleteAsync(KeyPath(suite, _Factory, key) + "?restore=true&testHash=" + changed.TestHash, ct).ConfigureAwait(false)).Expect(200).As<TestCasesResponse>();
            CoreAssert.True(restored.Cases.Single().Origin == TestCaseOriginEnum.Generated && restored.Cases[0].Enabled && restored.Removed.Single().Definition.Replaces == key, "the original case is back");
            CoreAssert.Equal(original.TestHash, restored.TestHash, "without a change the test is the original");
            CoreAssert.True((await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).Change == null, "and no change is stored");
            // The common text stays read-only.
            (await host.Admin.PutAsync(Path(suite, _Factory), new { suiteHash = original.SuiteHash, definition = original.Definition }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
        }

        private static async Task OwnAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, "own cases", ct).ConfigureAwait(false);
            TestDetail test = await AddTestAsync(host, suite.Id, "own", ct).ConfigureAwait(false);
            CoreAssert.True(test.CaseCount == 1 && test.OwnCases == 0 && test.Enabled && test.CasesEditable && test.Change == null, "a new test has one case");
            object[] cases = new object[] { new { definition = Case("Six by seven?", "first") }, new { definition = Case("Seven by six?") }, new { definition = Case("Is it 42?", "first"), position = 0 } };
            TestCasesResponse added = (await host.Admin.PostAsync(Path(suite.Id, test.Id) + "/cases", new { testHash = test.TestHash, cases }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>();
            CoreAssert.True(added.Cases.Count == 3 && added.Cases.All(c => c.Origin == TestCaseOriginEnum.Own && c.Enabled && c.Variant == null) && added.SuiteHash != suite.Hash, "three cases: " + ServerJson.Serialize(added));
            CoreAssert.Equal("Is it 42?", added.Cases[0].Message, "the one with a place comes first");
            CoreAssert.Equal(3, added.Cases.Select(c => c.Key).Distinct().Count(), "a taken id gets another one");
            CoreAssert.Equal(4, (await GetAsync(host, suite.Id, test.Id, ct).ConfigureAwait(false)).CaseCount, "with the one of the test itself");
            CoreAssert.Equal("Seven by six?", (await CasesAsync(host, suite.Id, test.Id, "&search=SEVEN BY", ct).ConfigureAwait(false)).Single().Message, "search");
            CoreAssert.Equal(1, (await CasesAsync(host, suite.Id, test.Id, "&origin=generated", ct).ConfigureAwait(false)).Count, "origin");

            string key = added.Cases[1].Key;
            TestCaseDetail one = await CaseAsync(host, suite.Id, test.Id, key, ct).ConfigureAwait(false);
            one.Definition.Name = "by hand";
            TestCaseDetail put = (await host.Admin.PutAsync(KeyPath(suite.Id, test.Id, key), new { testHash = added.TestHash, definition = one.Definition }, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
            CoreAssert.True(put.Definition.Name == "by hand" && put.Origin == TestCaseOriginEnum.Own && put.Key == key && put.Original == null, "changed");
            TestCasesResponse twice = await BulkAsync(host, suite.Id, test.Id, put.TestHash, "duplicate", ct, key, "v0").ConfigureAwait(false);
            CoreAssert.True(twice.Cases.Count == 2 && twice.Cases.All(c => c.Origin == TestCaseOriginEnum.Own) && twice.Cases.Any(c => c.Message == "What is 6 times 7?"), "copies: " + ServerJson.Serialize(twice));
            TestCasesResponse off = await BulkAsync(host, suite.Id, test.Id, twice.TestHash, "disable", ct, key, "v0").ConfigureAwait(false);
            CoreAssert.True(off.Cases.Count == 2 || off.Cases.Single().Key == key, "off: " + ServerJson.Serialize(off));
            CoreAssert.True(!(await CaseAsync(host, suite.Id, test.Id, key, ct).ConfigureAwait(false)).Enabled, "one is off");
            TestDetail now = await GetAsync(host, suite.Id, test.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.CaseCount == 4 && now.OwnCases == 5 && now.SuiteValid && now.Definition.Cases == null, "four are left: " + now.CaseCount + ", " + now.OwnCases);
            // A change of the common text keeps the cases.
            JsonObject definition = (JsonObject)JsonNode.Parse(ServerJson.Serialize(now.Definition))!;
            definition["description"] = "Said anew";
            TestDetail text = (await host.Admin.PutAsync(Path(suite.Id, test.Id), new { suiteHash = now.SuiteHash, definition }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(text.OwnCases == 5 && text.Definition.Description == "Said anew", "the cases stay");
            // Without any case a test cannot be on.
            List<string> all = (await CasesAsync(host, suite.Id, test.Id, "&origin=own", ct).ConfigureAwait(false)).Select(c => c.Key).ToList();
            (await host.Admin.PostAsync(Path(suite.Id, test.Id) + "/cases/bulk", new { testHash = text.TestHash, keys = all, action = "delete" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "casesOnly", TestProblems.NoCaseLeft);
        }

        private static async Task<TestCasesResponse> BulkAsync(ServerHost host, string suite, string test, string testHash, string action, CancellationToken ct, params string[] keys)
        {
            return (await host.Admin.PostAsync(Path(suite, test) + "/cases/bulk", new { testHash, keys, action }, ct).ConfigureAwait(false)).Expect(200).As<TestCasesResponse>();
        }

        private static async Task UndoAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, "undo", ct).ConfigureAwait(false);
            TestDetail test = await AddTestAsync(host, suite.Id, "undo", ct).ConfigureAwait(false);
            object[] cases = Enumerable.Range(1, 6).Select(i => (object)new { definition = Case("Question " + i + "?", "q" + i) }).ToArray();
            TestCasesResponse added = (await host.Admin.PostAsync(Path(suite.Id, test.Id) + "/cases", new { testHash = test.TestHash, cases }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>();
            TestCasesResponse gone = await BulkAsync(host, suite.Id, test.Id, added.TestHash, "delete", ct, "c-q5", "c-q1", "c-q2", "c-q6").ConfigureAwait(false);
            CoreAssert.Equal(4, gone.Removed.Count, "removed");
            TestCasesResponse back = (await host.Admin.PostAsync(Path(suite.Id, test.Id) + "/cases", new { testHash = gone.TestHash, cases = gone.Removed }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>();
            CoreAssert.Equal("c-q1,c-q2,c-q3,c-q4,c-q5,c-q6", String.Join(",", (await CasesAsync(host, suite.Id, test.Id, "&origin=own", ct).ConfigureAwait(false)).Select(c => c.Key)), "in their places");
            CoreAssert.Equal(added.TestHash, back.TestHash, "the same test");

            string builtIn = await BuiltInAsync(host, ct).ConfigureAwait(false);
            TestDetail factory = await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false);
            TestCasesResponse pinned = (await host.Admin.PostAsync(Path(builtIn, _Factory) + "/cases", new { testHash = factory.TestHash, count = 3 }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>();
            CoreAssert.True(pinned.Cases.Count == 3 && pinned.Cases.All(c => c.Origin == TestCaseOriginEnum.Changed), "the first three are written out");
            TestCasesResponse cut = await BulkAsync(host, builtIn, _Factory, pinned.TestHash, "delete", ct, pinned.Cases.Select(c => c.Key).ToArray()).ConfigureAwait(false);
            CoreAssert.True(cut.Cases.All(c => !c.Enabled && c.Origin == TestCaseOriginEnum.Generated) && cut.Removed.Count == 3, "left out: " + ServerJson.Serialize(cut));
            TestCasesResponse again = (await host.Admin.PostAsync(Path(builtIn, _Factory) + "/cases", new { testHash = cut.TestHash, cases = cut.Removed }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>();
            CoreAssert.Equal(pinned.TestHash, again.TestHash, "the same change");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            string path = Path(suite, _Factory);
            string testHash = (await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).TestHash;
            (await host.Admin.PostAsync(path + "/cases", new { testHash }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases", "required");
            (await host.Admin.PostAsync(path + "/cases", new { testHash, count = 1, from = new string[] { "v0" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases", "invalid");
            (await host.Admin.PostAsync(path + "/cases", new { testHash, count = 501 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "count", "outOfRange");
            (await host.Admin.PostAsync(path + "/cases", new { testHash, from = new string[] { "v0", "v0" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "from[1]", TestProblems.CaseTwice);
            (await host.Admin.PostAsync(path + "/cases", new { testHash, from = new string[] { "nothing" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "from[0]", TestProblems.CaseUnknown);
            JsonObject wrong = Case("Six?");
            wrong["reference"] = "41";
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = new object[] { new { definition = Case("ok") }, new { definition = wrong } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases[1].definition.graders[0].checks[0]", TestProblems.ReferenceFails);
            JsonObject elsewhere = Case("ok");
            elsewhere["replaces"] = "x/v0";
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = new object[] { new { definition = elsewhere } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases[0].definition.replaces", TestProblems.CaseUnknown);
            (await host.Admin.PutAsync(path + "/cases/v0", new { testHash }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "required");
            (await host.Admin.PutAsync(path + "/cases/v0", new { testHash, definition = Case("x", "other") }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.id", "invalid");
            (await host.Admin.PutAsync(path + "/cases/v0", new { testHash, definition = new { prompt = "x" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.graders", TestProblems.NoChecks);
            foreach (string key in new string[] { "gone", "c-gone", "%2F", "v99999" })
            {
                (await host.Admin.PutAsync(path + "/cases/" + key, new { testHash, definition = Case("x") }, ct).ConfigureAwait(false)).Fails(404, "notFound");
                (await host.Viewer.GetAsync(path + "/cases/" + key, ct).ConfigureAwait(false)).Fails(404, "notFound");
                (await host.Admin.DeleteAsync(path + "/cases/" + key + "?testHash=" + testHash, ct).ConfigureAwait(false)).Fails(404, "notFound");
            }
            (await host.Viewer.GetAsync(path + "/cases/v0?seed=x", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "seed", "invalid");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, action = "delete" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "keys", "required");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, keys = new string[] { "v0" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "action", "required");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, action = "delete", keys = Enumerable.Range(0, 201).Select(i => "v" + i) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "keys", "tooLong");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, action = "delete", keys = new string[] { "v0", "gone" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "keys[1]", TestProblems.CaseUnknown);
            (await host.Admin.PutAsync(path + "/changes", new { testHash, casesOnly = true }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "casesOnly", TestProblems.NoCaseLeft);
            CoreAssert.Equal(testHash, (await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).TestHash, "nothing changed");
            // A text at the limit, one above it, and a test that becomes too large.
            JsonObject large = Case(new string('x', TestLimits.MaxText + 1));
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = new object[] { new { definition = large } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            for (int i = 0; i < 4; i++) testHash = (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = new object[] { new { definition = Case(new string('x', 990000)) } } }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>().TestHash;
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = new object[] { new { definition = Case(new string('x', 990000)) } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "tooLong");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task LimitsAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            string path = Path(suite, _Factory);
            string testHash = (await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).TestHash;
            // 200 at once, and one more.
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = Many(TestLimits.MaxBulk + 1, "a") }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, action = "delete", keys = Enumerable.Range(0, TestLimits.MaxBulk + 1).Select(i => "v" + i).ToArray() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "keys");
            (await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "enable", tests = Enumerable.Range(0, TestLimits.MaxBulk + 1).Select(i => new { suiteId = suite, id = "t" + i, testHash }).ToArray() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tests");
            foreach (string part in new string[] { "a", "b", "c" })
            {
                testHash = (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = Many(part == "c" ? TestLimits.MaxCases - (2 * TestLimits.MaxBulk) : TestLimits.MaxBulk, part) }, ct).ConfigureAwait(false)).Expect(201).As<TestCasesResponse>().TestHash;
            }
            CoreAssert.Equal((long)TestLimits.MaxCases, (await host.Viewer.GetAsync(path + "/cases?origin=own&maxResults=1", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestCaseInfo>>().TotalRecords, "a full test");
            (await host.Admin.PostAsync(path + "/cases", new { testHash, cases = Many(1, "d") }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "cases", "tooLong");
            (await host.Admin.PostAsync(path + "/cases/bulk", new { testHash, action = "duplicate", keys = new string[] { "a0" } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            CoreAssert.Equal(testHash, (await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).TestHash, "a refused action changes nothing");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);

            // The recorded size of one change stands for 64 MiB of changes.
            List<string> ids = (await host.Viewer.GetAsync("/api/v1/templates?suiteId=" + suite + "&maxResults=3", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects.Select(t => t.Id).ToList();
            foreach (string id in ids.Take(2)) await OffAsync(host.Admin, host, suite, id, 200, ct).ConfigureAwait(false);
            IDatabase database = host.Server.Services.Database;
            List<StoredTestChange> stored = (await database.TestChanges.EnumerateAsync(TenantScope.All, new EnumerationQuery(), true, ct).ConfigureAwait(false)).Objects.Where(c => ids.Contains(c.TestId)).ToList();
            CoreAssert.Equal(2, stored.Count, "changes");
            StoredTestChange large = stored.Single(c => c.TestId == ids[0]);
            long second = stored.Single(c => c.TestId == ids[1]).SizeChars;
            (await host.Admin.DeleteAsync(Path(suite, ids[1]) + "/changes?testHash=" + (await GetAsync(host, suite, ids[1], ct).ConfigureAwait(false)).TestHash, ct).ConfigureAwait(false)).Expect(200);
            large.SizeChars = TestLimits.MaxChanges - second;
            await database.TestChanges.UpdateAsync(large, ct).ConfigureAwait(false);
            await OffAsync(host.Admin, host, suite, ids[1], 200, ct).ConfigureAwait(false);
            await OffAsync(host.Admin, host, suite, ids[2], 400, ct).ConfigureAwait(false);
            CoreAssert.True((await GetAsync(host, suite, ids[2], ct).ConfigureAwait(false)).Enabled, "the refused change is not stored");
            // Another tenant has room of its own, and a restore always works.
            string other = (await host.OtherAdmin.GetAsync(Path(suite, ids[2]), ct).ConfigureAwait(false)).Expect(200).As<TestDetail>().TestHash!;
            (await host.OtherAdmin.PutAsync(Path(suite, ids[2]) + "/changes", new { testHash = other, enabled = false }, ct).ConfigureAwait(false)).Expect(200);
            string? changesHash = (await host.OtherAdmin.GetAsync("/api/v1/tests/changes/summary", ct).ConfigureAwait(false)).Expect(200).As<TestChangesSummary>().ChangesHash;
            (await host.OtherAdmin.DeleteAsync("/api/v1/tests/changes?changesHash=" + changesHash, ct).ConfigureAwait(false)).Expect(200);
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
            await OffAsync(host.Admin, host, suite, ids[2], 200, ct).ConfigureAwait(false);
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static object[] Many(int count, string name)
        {
            return Enumerable.Range(0, count).Select(i => (object)new { definition = Case("Question " + name + i + "?", name + i) }).ToArray();
        }

        private static async Task OffAsync(ApiClient client, ServerHost host, string suite, string id, int status, CancellationToken ct)
        {
            string testHash = (await GetAsync(host, suite, id, ct).ConfigureAwait(false)).TestHash;
            ApiReply reply = await client.PutAsync(Path(suite, id) + "/changes", new { testHash, enabled = false }, ct).ConfigureAwait(false);
            if (status == 200) reply.Expect(200);
            else reply.Fails(status, "validationFailed", "definition", "tooLong");
        }

        private static async Task ConflictsAsync(ServerHost host, CancellationToken ct)
        {
            string builtIn = await BuiltInAsync(host, ct).ConfigureAwait(false);
            Suite own = await SuiteAsync(host, "conflicts", ct).ConfigureAwait(false);
            TestDetail mine = await AddTestAsync(host, own.Id, "mine", ct).ConfigureAwait(false);
            TestDetail other = await AddTestAsync(host, own.Id, "other", ct).ConfigureAwait(false);
            foreach (TestDetail test in new TestDetail[] { mine, await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false) })
            {
                string path = Path(test.SuiteId, test.Id);
                (await host.Admin.PostAsync(path + "/cases", new { cases = new object[] { new { definition = Case("x") } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "testHash", "required");
                (await host.Admin.DeleteAsync(path + "/cases/v0", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "testHash", "required");
                (await host.Admin.PostAsync(path + "/cases", new { testHash = "old", cases = new object[] { new { definition = Case("x") } } }, ct).ConfigureAwait(false)).Fails(409, "conflict", "testHash", "changed");
                (await host.Admin.PutAsync(path + "/cases/v0", new { testHash = "old", definition = Case("x") }, ct).ConfigureAwait(false)).Fails(409, "conflict", "testHash", "changed");
                (await host.Admin.PutAsync(path + "/changes", new { testHash = "old", enabled = false }, ct).ConfigureAwait(false)).Fails(409, "conflict", "testHash", "changed");
                // Of several at once with the same hash one wins.
                ApiReply[] replies = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => host.Admin.PostAsync(path + "/cases", new { testHash = test.TestHash, cases = new object[] { new { definition = Case("Try " + i) } } }, ct))).ConfigureAwait(false);
                CoreAssert.Equal("201,409,409,409,409", String.Join(",", replies.Select(r => r.Status).Order()), test.Id + " at once: " + String.Join(" ", replies.Where(r => r.Status > 201 && r.Status != 409).Select(r => r.Text)));
                foreach (ApiReply lost in replies.Where(r => r.Status == 409)) lost.Fails(409, "conflict", "testHash", "changed");
                CoreAssert.Equal(1, (await CasesAsync(host, test.SuiteId, test.Id, "&origin=own", ct).ConfigureAwait(false)).Count, test.Id + " has the one case");
            }
            // Different tests of one suite do not disturb each other.
            mine = await GetAsync(host, own.Id, mine.Id, ct).ConfigureAwait(false);
            ApiReply[] both = await Task.WhenAll(host.Admin.PutAsync(Path(own.Id, mine.Id) + "/changes", new { testHash = mine.TestHash, enabled = false }, ct), host.Admin.PutAsync(Path(own.Id, other.Id) + "/changes", new { testHash = other.TestHash, enabled = false }, ct)).ConfigureAwait(false);
            foreach (ApiReply reply in both) reply.Expect(200);
            CoreAssert.True(!(await GetAsync(host, own.Id, mine.Id, ct).ConfigureAwait(false)).Enabled && !(await GetAsync(host, own.Id, other.Id, ct).ConfigureAwait(false)).Enabled, "both are off");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task TenantsAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            string path = Path(suite, _Factory);
            TestDetail test = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            string testHash = test.TestHash;
            (await host.Viewer.PostAsync(path + "/cases", new { testHash, count = 1 }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.PutAsync(path + "/cases/v0", new { testHash, definition = Case("x") }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.DeleteAsync(path + "/cases/v0?testHash=" + testHash, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.PutAsync(path + "/changes", new { testHash, enabled = false }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.PostAsync("/api/v1/tests/bulk", new { action = "disable", tests = new object[] { new { suiteId = suite, id = _Factory, testHash } } }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.DeleteAsync("/api/v1/tests/changes?changesHash=x", ct).ConfigureAwait(false)).Fails(403, "accessDenied");

            (await host.Admin.PutAsync(path + "/changes", new { testHash, enabled = false }, ct).ConfigureAwait(false)).Expect(200);
            TestDetail theirs = (await host.OtherViewer.GetAsync(path, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(theirs.Enabled && theirs.Change == null && theirs.TestHash == testHash, "another tenant sees the original");
            CoreAssert.Equal(0L, (await host.OtherViewer.GetAsync("/api/v1/tests/changes", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestChange>>().TotalRecords, "and no change");
            TestDetail second = (await host.OtherAdmin.PutAsync(path + "/changes", new { testHash, description = "Theirs" }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(second.Enabled && second.Definition.Description == "Theirs", "it has its own change");
            TestDetail ours = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            CoreAssert.True(!ours.Enabled && ours.Definition.Description == test.Definition.Description, "and ours stays");
            // Who works for all tenants must say for which one.
            (await host.System.PutAsync(path + "/changes", new { testHash = ours.TestHash, enabled = true }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tenantId", "required");
            (await host.System.PutAsync(path + "/changes?tenantId=" + host.Admin.TenantId, new { testHash = ours.TestHash, enabled = true }, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false)).Enabled, "a system administrator turned it on");
            (await host.OtherAdmin.DeleteAsync(path + "/changes?testHash=" + second.TestHash, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task SettingsAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            TestDetail before = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            TestDetail off = (await host.Admin.PutAsync(Path(suite, _Factory) + "/changes", new { testHash = before.TestHash, enabled = false, description = " Mine " }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(!off.Enabled && off.CaseCount == 0 && off.Definition.Description == "Mine" && String.Join(",", off.Change!.Differences) == "off,description" && off.Change.ChangedByUserId == host.Admin.UserId && off.Change.ChangedByName!.Length > 0, "off: " + ServerJson.Serialize(off.Change));
            CoreAssert.True((await CasesAsync(host, suite, _Factory, "", ct).ConfigureAwait(false)).Count == before.CaseCount, "its cases can still be seen");
            TemplatePreviewResponse preview = (await host.Viewer.PostAsync("/api/v1/templates/" + _Factory + "/preview", new { }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>();
            CoreAssert.True(!preview.Enabled && preview.Cases.Count > 0, "and its preview");
            TestDetail on = (await host.Admin.PutAsync(Path(suite, _Factory) + "/changes", new { testHash = off.TestHash, enabled = true, description = before.Definition.Description }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(on.TestHash == before.TestHash && on.Change == null, "the same as before is no change");

            // Every number of every generator can be stored as it is, and another level gives other cases.
            List<TemplateInfo> tests = (await host.Viewer.GetAsync("/api/v1/templates?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects;
            int lists = 0;
            foreach (TemplateInfo info in tests)
            {
                TestDetail test = await GetAsync(host, suite, info.Id, ct).ConfigureAwait(false);
                TestOption? list = test.Options.FirstOrDefault(o => o.List && o.Values.Count > 1);
                CoreAssert.True(test.Options.All(o => o.Values.SequenceEqual(o.Original) && o.Values.Count > 0), info.Id + " has its original numbers");
                if (list == null) continue;
                lists++;
                TestDetail one = (await host.Admin.PutAsync(Path(suite, info.Id) + "/changes", new { testHash = test.TestHash, options = new object[] { new { name = list.Name, values = new int[] { list.Values[0] } } } }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
                CoreAssert.True(one.Options.Single(o => o.Name == list.Name).Values.Single() == list.Values[0] && one.Options.Single(o => o.Name == list.Name).Original.Count == list.Values.Count && one.Change!.Differences.Single() == "options", info.Id + " has one number");
            }
            CoreAssert.True(lists > 50, "lists: " + lists);
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
            TemplateInfo first = tests.First(t => t.Id == "context.needle.depth");
            TestDetail needle = await GetAsync(host, suite, first.Id, ct).ConfigureAwait(false);
            string name = needle.Options[0].Name;
            string route = Path(suite, first.Id) + "/changes";
            (await host.Admin.PutAsync(route, new { testHash = needle.TestHash, options = new object[] { new { name = "gone", values = new int[] { 1 } } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "options[0].name", TestProblems.OptionUnknown);
            (await host.Admin.PutAsync(route, new { testHash = needle.TestHash, options = new object[] { new { name, values = Array.Empty<int>() } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "options[0].values", "required");
            (await host.Admin.PutAsync(route, new { testHash = needle.TestHash, options = new object[] { new { name, values = new int[] { -1 } } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
        }

        private static async Task<EnumerationResult<TemplateInfo>> ListAsync(ServerHost host, string query, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/templates?maxResults=1000" + query, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>();
        }

        private static async Task ListsAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            Suite own = await SuiteAsync(host, "lists", ct).ConfigureAwait(false);
            TestDetail mine = await AddTestAsync(host, own.Id, "listed", ct).ConfigureAwait(false);
            TemplateInfo info = (await ListAsync(host, "&suiteId=" + own.Id, ct).ConfigureAwait(false)).Objects.Single();
            CoreAssert.True(info.CaseCount == 1 && info.TestHash == mine.TestHash && info.Enabled && !info.Changed && info.CasesEditable && info.Editable, "an own test: " + ServerJson.Serialize(info));
            long all = (await ListAsync(host, "", ct).ConfigureAwait(false)).TotalRecords;
            TestDetail test = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            TestDetail off = (await host.Admin.PutAsync(Path(suite, _Factory) + "/changes", new { testHash = test.TestHash, enabled = false }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            TemplateInfo changed = (await ListAsync(host, "&changed=true", ct).ConfigureAwait(false)).Objects.Single();
            CoreAssert.True(changed.Id == _Factory && !changed.Enabled && changed.CaseCount == 0 && changed.TestHash == off.TestHash && !changed.Editable, "a changed test: " + ServerJson.Serialize(changed));
            CoreAssert.Equal(all - 1, (await ListAsync(host, "&changed=false", ct).ConfigureAwait(false)).TotalRecords, "the others");
            CoreAssert.Equal(_Factory, (await ListAsync(host, "&enabled=false", ct).ConfigureAwait(false)).Objects.Single().Id, "off");
            CoreAssert.Equal(_Factory, (await ListAsync(host, "&maxCases=0", ct).ConfigureAwait(false)).Objects.Single().Id, "without cases");
            CoreAssert.Equal(all - 1, (await ListAsync(host, "&minCases=1", ct).ConfigureAwait(false)).TotalRecords, "with cases");
            (await host.Viewer.GetAsync("/api/v1/templates?minCases=-1", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "minCases");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task RestoreAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            string[] ids = new string[] { "agency.efficient", "ambiguity.clear", "policy.deny" };
            foreach (string id in ids)
            {
                TestDetail test = await GetAsync(host, suite, id, ct).ConfigureAwait(false);
                (await host.Admin.PutAsync(Path(suite, id) + "/changes", new { testHash = test.TestHash, enabled = id != "policy.deny", description = "Changed" }, ct).ConfigureAwait(false)).Expect(200);
            }
            EnumerationResult<TestChange> changes = (await host.Viewer.GetAsync("/api/v1/tests/changes?maxResults=2", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestChange>>();
            CoreAssert.True(changes.TotalRecords == 3 && String.Join(",", changes.Objects.Select(c => c.TestId)) == "agency.efficient,ambiguity.clear" && changes.Objects[0].BaseVersion == changes.Objects[0].SuiteVersion && changes.Objects[0].Problems.Count == 0 && changes.Objects[0].SuiteId == suite, "changes: " + ServerJson.Serialize(changes));
            TestChangesSummary summary = (await host.Viewer.GetAsync("/api/v1/tests/changes/summary", ct).ConfigureAwait(false)).Expect(200).As<TestChangesSummary>();
            CoreAssert.True(summary.ChangedTests == 3 && summary.TestsOff == 1 && summary.Valid && summary.ChangesHash!.Length > 0, "summary");
            TestBulkResult one = (await host.Admin.DeleteAsync(Path(suite, ids[0]) + "/changes?testHash=" + changes.Objects[0].TestHash, ct).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results.Single();
            CoreAssert.True(one.Changed && one.Undo != null && (await GetAsync(host, suite, ids[0], ct).ConfigureAwait(false)).TestHash == one.TestHash, "one restored");
            (await host.Admin.DeleteAsync("/api/v1/tests/changes?changesHash=" + summary.ChangesHash, ct).ConfigureAwait(false)).Fails(409, "conflict", "changesHash", "changed");
            (await host.Admin.DeleteAsync("/api/v1/tests/changes", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "changesHash", "required");
            summary = (await host.Viewer.GetAsync("/api/v1/tests/changes/summary", ct).ConfigureAwait(false)).Expect(200).As<TestChangesSummary>();
            List<TestBulkResult> rest = (await host.Admin.DeleteAsync("/api/v1/tests/changes?changesHash=" + summary.ChangesHash, ct).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results;
            CoreAssert.True(rest.Count == 2 && rest.All(r => r.Changed && r.Undo != null), "the rest");
            // The way back.
            object[] back = rest.Append(one).Select(r => (object)new { suiteId = r.SuiteId, id = r.Id, undo = r.Undo }).ToArray();
            (await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "putBack", tests = back }, ct).ConfigureAwait(false)).Expect(200);
            TestDetail deny = await GetAsync(host, suite, "policy.deny", ct).ConfigureAwait(false);
            CoreAssert.True(!deny.Enabled && deny.Definition.Description == "Changed", "all changes are back");
            (await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "putBack", tests = back }, ct).ConfigureAwait(false)).Fails(409, "conflict", "tests[0].testHash", "changed");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
            // Only what can be changed comes back from a request.
            JsonObject undo = (JsonObject)JsonNode.Parse(one.Undo!.Value.GetRawText())!;
            undo["change"]!["subDimension"] = "agency.other";
            undo["change"]!["generator"] = "nothing";
            (await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "putBack", tests = new object[] { new { suiteId = suite, id = ids[0], undo } } }, ct).ConfigureAwait(false)).Expect(200);
            TestDetail safe = await GetAsync(host, suite, ids[0], ct).ConfigureAwait(false);
            CoreAssert.True(safe.Generator != "nothing" && safe.Definition.SubDimension != "agency.other" && safe.Definition.Description == "Changed", "the common text is not taken from it");
            (await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "putBack", tests = new object[] { new { suiteId = suite, id = ids[1], undo } } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[0]", "invalid");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static object Ref(TestDetail test)
        {
            return new { suiteId = test.SuiteId, id = test.Id, testHash = test.TestHash };
        }

        private static async Task<ApiReply> ActAsync(ServerHost host, string action, string? targetSuiteId, CancellationToken ct, params object[] tests)
        {
            return await host.Admin.PostAsync("/api/v1/tests/bulk", new { action, targetSuiteId, tests }, ct).ConfigureAwait(false);
        }

        private static async Task BulkAsync(ServerHost host, CancellationToken ct)
        {
            string builtIn = await BuiltInAsync(host, ct).ConfigureAwait(false);
            Suite from = await SuiteAsync(host, "from", ct).ConfigureAwait(false);
            Suite to = await SuiteAsync(host, "to", ct).ConfigureAwait(false);
            TestDetail a = await AddTestAsync(host, from.Id, "bulk a", ct).ConfigureAwait(false);
            TestDetail b = await AddTestAsync(host, from.Id, "bulk b", ct).ConfigureAwait(false);
            TestDetail shipped = await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false);
            List<TestBulkResult> off = (await ActAsync(host, "disable", null, ct, Ref(a), Ref(shipped)).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results;
            CoreAssert.True(off.All(r => r.Changed) && !(await GetAsync(host, from.Id, a.Id, ct).ConfigureAwait(false)).Enabled && !(await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false)).Enabled, "off in two suites");
            a = await GetAsync(host, from.Id, a.Id, ct).ConfigureAwait(false);
            CoreAssert.True(a.TestHash == off[0].TestHash && !(await ActAsync(host, "disable", null, ct, Ref(a)).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results[0].Changed, "already so");
            // One problem, and nothing happens.
            shipped = await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false);
            (await ActAsync(host, "delete", null, ct, Ref(a), Ref(shipped)).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[1]", TestProblems.NotOwn);
            (await ActAsync(host, "restore", null, ct, Ref(shipped), Ref(a)).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[1]", TestProblems.NotFactory);
            (await ActAsync(host, "enable", null, ct, Ref(a), new { suiteId = from.Id, id = b.Id, testHash = "old" }).ConfigureAwait(false)).Fails(409, "conflict", "tests[1].testHash", "changed");
            (await ActAsync(host, "enable", null, ct, Ref(a), new { suiteId = from.Id, id = "ambiguity.gone", testHash = "x" }).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[1]", "notFound");
            (await ActAsync(host, "enable", null, ct, Ref(a), Ref(a)).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[1]", "invalid");
            (await ActAsync(host, "enable", null, ct, new { suiteId = from.Id, id = a.Id }).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[0].testHash", "required");
            (await ActAsync(host, "move", null, ct, Ref(a)).ConfigureAwait(false)).Fails(400, "validationFailed", "targetSuiteId", "required");
            (await ActAsync(host, "move", builtIn, ct, Ref(a)).ConfigureAwait(false)).Fails(409, "builtIn");
            CoreAssert.True(!(await GetAsync(host, from.Id, a.Id, ct).ConfigureAwait(false)).Enabled, "nothing happened");
            (await ActAsync(host, "restore", null, ct, Ref(shipped)).ConfigureAwait(false)).Expect(200);

            // Moving keeps the id, unless the other suite has it.
            List<TestBulkResult> moved = (await ActAsync(host, "move", to.Id, ct, Ref(a), Ref(b)).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results;
            CoreAssert.True(moved.All(r => r.NewId == r.Id && r.NewSuiteId == to.Id) && (await ListAsync(host, "&suiteId=" + from.Id, ct).ConfigureAwait(false)).TotalRecords == 0, "moved");
            TestDetail again = (await host.Admin.PostAsync("/api/v1/suites/" + from.Id + "/tests", new { name = "bulk c", definition = b.Definition }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
            // Copies get ids of their own.
            TestDetail there = await GetAsync(host, to.Id, b.Id, ct).ConfigureAwait(false);
            List<TestBulkResult> copies = (await ActAsync(host, "copy", from.Id, ct, Ref(there), new { suiteId = builtIn, id = _Factory }, new { suiteId = builtIn, id = "policy.deny" }).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results;
            CoreAssert.True(copies.All(r => r.NewId != r.Id && r.NewSuiteId == from.Id && r.TestHash != null), "copied: " + ServerJson.Serialize(copies));
            TestDetail copy = await GetAsync(host, from.Id, copies[1].NewId!, ct).ConfigureAwait(false);
            CoreAssert.True(copy.SuiteValid && copy.CasesOnly && copy.OwnCases == (await GetAsync(host, builtIn, _Factory, ct).ConfigureAwait(false)).CaseCount && copy.Problems.Count == 0 && copy.Editable, "a copy with every case");
            // One that is too large is named, with the number of cases that fit.
            ApiReply large = (await ActAsync(host, "copy", from.Id, ct, new { suiteId = builtIn, id = _Factory }, new { suiteId = builtIn, id = "policy.deny" }).ConfigureAwait(false)).Expect(200);
            large = await host.Admin.PostAsync("/api/v1/tests/bulk", new { action = "copy", targetSuiteId = to.Id, cases = "count", count = 400, tests = new object[] { new { suiteId = builtIn, id = _Factory }, new { suiteId = builtIn, id = "context.needle.depth" } } }, ct).ConfigureAwait(false);
            large.Fails(400, "validationFailed", "tests[1]", "tooLong");
            CoreAssert.True(Int32.Parse(large.Json.GetProperty("fields")[0].GetProperty("parameters").GetProperty("count").GetString()!, System.Globalization.CultureInfo.InvariantCulture) > 0, "how many fit: " + large.Text);
            // Deleting gives the way back.
            TestBulkResult gone = (await ActAsync(host, "delete", null, ct, Ref(copy)).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results.Single();
            (await host.Viewer.GetAsync(Path(from.Id, copy.Id), ct).ConfigureAwait(false)).Fails(404, "notFound");
            TestBulkResult back = (await ActAsync(host, "putBack", null, ct, new { suiteId = from.Id, id = copy.Id, undo = gone.Undo }).ConfigureAwait(false)).Expect(200).As<TestBulkResponse>().Results.Single();
            CoreAssert.True(gone.TestHash == null && back.NewId == copy.Id && (await GetAsync(host, from.Id, copy.Id, ct).ConfigureAwait(false)).OwnCases == copy.OwnCases, "back");
            foreach (string undo in new string[] { "{}", "[]", "{\"test\":7}", "{\"test\":{\"id\":\"other\"},\"dimension\":\"ambiguity\"}", "{\"test\":{\"id\":\"ambiguity.x\",\"id\":\"ambiguity.x\"},\"dimension\":\"ambiguity\"}" })
                (await ActAsync(host, "putBack", null, ct, new { suiteId = from.Id, id = "ambiguity.x", undo = JsonDocument.Parse(undo).RootElement }).ConfigureAwait(false)).Fails(400, "validationFailed", "tests[0]", "invalid");
            CoreAssert.True((await GetAsync(host, from.Id, again.Id, ct).ConfigureAwait(false)).SuiteValid, "the suite is valid");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task CopyAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, "copies", ct).ConfigureAwait(false);
            TemplateInfo info = (await ListAsync(host, "", ct).ConfigureAwait(false)).Objects.Single(t => t.Id == _Factory);
            string route = "/api/v1/templates/" + _Factory + "/copy";
            TestCopyResponse all = (await host.Viewer.PostAsync(route, new { cases = "all" }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
            CoreAssert.True(all.Copyable && all.CaseCount == info.CaseCount && all.Definition!.CasesOnly == true && all.Definition.Cases!.Count == info.CaseCount, "all");
            TestCopyResponse two = (await host.Viewer.PostAsync(route, new { cases = "count", count = 2 }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
            CoreAssert.True(two.CaseCount == 2 && two.FittingCases == null, "two");
            CoreAssert.True((await host.Viewer.PostAsync(route, new { }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>().CaseCount == 1, "one");
            (await host.Viewer.PostAsync(route, new { cases = "count" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "count", "required");
            TestDetail stored = (await host.Admin.PostAsync("/api/v1/suites/" + suite.Id + "/tests", new { name = "copied", definition = all.Definition }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
            CoreAssert.True(stored.CasesOnly && stored.OwnCases == info.CaseCount && stored.CaseCount == info.CaseCount, "stored");
            // "No file may change" is an empty list, which must not get lost.
            foreach (string id in new string[] { "policy.deny", "policy.identity" })
            {
                TestCopyResponse empty = (await host.Viewer.PostAsync("/api/v1/templates/" + id + "/copy", new { cases = "all" }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
                int lists = empty.Definition!.Cases!.SelectMany(c => c.Graders ?? new List<TestGrader>()).SelectMany(g => g.Checks).Count(c => c.AllowedPaths != null && c.AllowedPaths.Count < 1);
                CoreAssert.True(lists > 0, id + " allows no change");
                TestDetail made = (await host.Admin.PostAsync("/api/v1/suites/" + suite.Id + "/tests", new { name = "copy of " + id, definition = empty.Definition }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
                int kept = 0;
                foreach (TestCaseInfo info2 in await CasesAsync(host, suite.Id, made.Id, "", ct).ConfigureAwait(false))
                {
                    TestCaseDetail one = await CaseAsync(host, suite.Id, made.Id, info2.Key, ct).ConfigureAwait(false);
                    kept += one.Definition.Graders!.SelectMany(g => g.Checks).Count(c => c.AllowedPaths != null && c.AllowedPaths.Count < 1);
                    TestCaseDetail put = (await host.Admin.PutAsync(KeyPath(suite.Id, made.Id, info2.Key), new { testHash = one.TestHash, definition = one.Definition }, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
                    CoreAssert.Equal(one.TestHash, put.TestHash, info2.CaseId + " stored again is the same");
                }
                CoreAssert.Equal(lists, kept, id + " keeps its empty lists");
            }
            // More long cases than fit into one test: the answer says how many do.
            TestCopyResponse large = (await host.Viewer.PostAsync("/api/v1/templates/context.needle.depth/copy", new { cases = "count", count = 400 }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
            CoreAssert.True(!large.Copyable && large.CopyBlock == TestCopyBlocks.TooLarge && large.FittingCases > 0 && large.Definition == null, "too large: " + large.CopyBlock + " " + large.FittingCases + " " + large.CaseCount);
            TestCopyResponse fits = (await host.Viewer.PostAsync("/api/v1/templates/context.needle.depth/copy", new { cases = "count", count = large.FittingCases }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
            CoreAssert.True(fits.Copyable && fits.CaseCount == large.FittingCases, "that many fit");
        }

        private static async Task CheckAsync(ServerHost host, CancellationToken ct)
        {
            object definition = new { dimension = "ambiguity", subDimension = "ambiguity.clear" };
            TestCheckResponse good = (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition, @case = Case("What is {{this}}?"), reply = "It is 41." }, ct).ConfigureAwait(false)).Expect(200).As<TestCheckResponse>();
            CoreAssert.True(good.Valid && good.Examples.Count == 1 && good.ReplyPassed == false && good.Reference.Single().Field == "case.graders[0].checks[0]" && good.Examples[0].Sessions[0].Turns[0].User == "What is {{this}}?", "a good case: " + ServerJson.Serialize(good));
            JsonObject wrong = Case("x");
            wrong["reference"] = "41";
            TestCheckResponse bad = (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition, @case = wrong }, ct).ConfigureAwait(false)).Expect(200).As<TestCheckResponse>();
            CoreAssert.True(!bad.Valid && bad.Problems.Single().Field == "case.graders[0].checks[0]" && bad.Problems[0].Code == TestProblems.ReferenceFails, "a wrong one: " + ServerJson.Serialize(bad.Problems));
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            using EventClient events = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            TestDetail test = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            string before = (await host.Admin.PostAsync("/api/v1/audit-events/enumerate", new { eventType = "suiteUpdated", maxResults = 1 }, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetRawText();
            (await host.Admin.PutAsync(Path(suite, _Factory) + "/changes", new { testHash = test.TestHash, enabled = false }, ct).ConfigureAwait(false)).Expect(200);
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
            for (int i = 0; i < 2; i++) CoreAssert.True((await events.NextAsync("suite.updated", ct).ConfigureAwait(false)).GetRawText().Contains(suite, StringComparison.Ordinal), "event " + i);
            long after = (await host.Admin.PostAsync("/api/v1/audit-events/enumerate", new { eventType = "suiteUpdated", maxResults = 1 }, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64();
            CoreAssert.Equal(Int64.Parse(before, System.Globalization.CultureInfo.InvariantCulture) + 2, after, "audit entries");
        }

        private static async Task RunsAsync(ServerHost host, CancellationToken ct)
        {
            string suite = await BuiltInAsync(host, ct).ConfigureAwait(false);
            EvaluationRequest request = new EvaluationRequest { Variants = 6, Seed = Test.Shared.KnownFlaw.FlawRunner.Seed, MaxContextTokens = 200000, Dimensions = new List<string> { _Factory } };
            using ModelHost model = await ModelHost.StartAsync(request, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            Run original = await StartAsync(host, subject, null, ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, original.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            // Only the last variant is left out, so the model knows all the others.
            TestDetail test = await GetAsync(host, suite, _Factory, ct).ConfigureAwait(false);
            TestCaseDetail one = await CaseAsync(host, suite, _Factory, "v0", ct).ConfigureAwait(false);
            one.Definition.Name = "written";
            TestCaseDetail changed = (await host.Admin.PutAsync(KeyPath(suite, _Factory, "v0"), new { testHash = test.TestHash, definition = one.Definition }, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
            model.HoldAfter(1);
            Run first = await StartAsync(host, subject, null, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Held > 0, "the first run is at work", ct).ConfigureAwait(false);
            Run waiting = await StartAsync(host, subject, null, ct).ConfigureAwait(false);
            Run plain = await StartAsync(host, subject, "original", ct).ConfigureAwait(false);
            CoreAssert.Equal("written", (await host.Viewer.GetAsync("/api/v1/runs/" + waiting.Id + "/cases?search=written", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects.Single().CaseName, "a planned case has its name");
            CoreAssert.Equal("written", (await host.Viewer.GetAsync("/api/v1/runs/" + first.Id + "/cases?search=written", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects.Single().CaseName, "so has one of a run at work");
            CoreAssert.True(waiting.FactoryTests == FactoryTestsEnum.Changed && waiting.ChangesHash != null && waiting.ChangedTests.Single().Id == _Factory && plain.FactoryTests == FactoryTestsEnum.Original && plain.ChangesHash == null, "each run says which tests it has");
            TestDetail off = (await host.Admin.PutAsync(Path(suite, _Factory) + "/changes", new { testHash = changed.TestHash, enabled = false }, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(!off.Enabled, "off since");
            await RestoreAllAsync(host, ct).ConfigureAwait(false);
            model.Release();
            foreach (Run run in new Run[] { first, waiting, plain }) await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport kept = await ExecutorApiTests.ReportAsync(host, waiting.Id, ct).ConfigureAwait(false);
            SuiteInfo info = kept.Suites.Single(s => s.ChangesHash != null);
            CoreAssert.True(info.ChangedTests!.Single() == _Factory, "the waiting run kept the changed test");
            RunCase named = (await host.Viewer.GetAsync("/api/v1/runs/" + waiting.Id + "/cases?search=WRITTEN", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects.Single();
            CoreAssert.True(named.CaseName == "written" && named.CaseKey == _Factory + "/v0", "a case is found by its name");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/runs/" + waiting.Id + "/trials?caseId=" + named.Id, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Trial>>().Objects.All(t => t.CaseName == "written"), "and so are its trials");
            CoreAssert.True((await ExecutorApiTests.ReportAsync(host, plain.Id, ct).ConfigureAwait(false)).Suites.All(s => s.ChangesHash == null), "the other had the original");
            // Its scores stand apart.
            string board = "/api/v1/analytics/leaderboard?dimension=ambiguity";
            string hash = waiting.ChangesHash!;
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/analytics/test-sets", ct).ConfigureAwait(false)).Expect(200).Text.Contains(hash, StringComparison.Ordinal), "the set is listed");
            string withChanges = (await host.Viewer.GetAsync(board + "&tests=" + hash, ct).ConfigureAwait(false)).Expect(200).Text;
            string originals = (await host.Viewer.GetAsync(board, ct).ConfigureAwait(false)).Expect(200).Text;
            CoreAssert.True(!originals.Contains(waiting.Id, StringComparison.Ordinal) && !withChanges.Contains(plain.Id, StringComparison.Ordinal), "never in one ranking");
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, string? factoryTests, CancellationToken ct)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, factoryTests, selection = new string[] { _Factory }, settings = ExecutorApiTests.Settings(6, 1) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }
    }
}
