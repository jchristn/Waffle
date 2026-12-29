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
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Suites;
    using SuiteFile = Waffle.Server.Core.Models.SuiteFile;

    /// <summary>
    /// Reading, writing, checking and copying tests over HTTP and MCP, and what a change means for runs and the leaderboard.
    /// </summary>
    public static class TestEditorApiTests
    {
        private const string _Test = "{\"dimension\":\"ambiguity\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"prompt\":\"What is 6 times 7?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"number\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}";

        private const string _Commented = "// My tests\n{\n  \"schemaVersion\": 1, \"id\": \"mine\", \"version\": 3, // three\n  \"dimension\": \"ambiguity\",\n  \"templates\": [\n    // the first\n    { \"id\": \"ambiguity.one\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"requires\": [], \"prompt\": \"Say yes.\", \"reference\": \"yes\",\n      \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"a\", \"rule\": \"startsWith\", \"value\": \"yes\" } ] } ] },\n    { \"id\": \"ambiguity.two\", \"subDimension\": \"ambiguity.clear\", \"kind\": \"control\", \"requires\": [], /* why */ \"prompt\": \"Say no.\", \"reference\": \"no\",\n      \"graders\": [ { \"type\": \"constraints\", \"checks\": [ { \"id\": \"a\", \"rule\": \"startsWith\", \"value\": \"no\" } ] } ] },\n  ],\n}\n";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerTestEditorApi", "Test editor routes", kind);
            suite.Settings["WAFFLE_REST_MAX_UPLOAD_BYTES"] = "3000000";
            suite.Settings["WAFFLE_RUNS_MAX_ACTIVE_PER_TENANT"] = "1";
            suite.Add("Life", "A test is added to an empty suite, read, changed and deleted", LifeAsync);
            suite.Add("Ids", "The server makes an id for every name, different from every other test", IdsAsync);
            suite.Add("Files", "A change touches one file only, and one test in it", FilesAsync);
            suite.Add("Conflicts", "Nobody overwrites what somebody else stored", ConflictsAsync);
            suite.Add("Race", "Of several changes at once one wins, and new tests all find their place", RaceAsync);
            suite.Add("Repair", "A suite that is not valid can be read and repaired", RepairAsync);
            suite.Add("Blocks", "Built-in, generated and unreadable tests are shown and not changed", BlocksAsync);
            suite.Add("Refused", "Wrong requests are refused with the place of each problem", RefusedAsync);
            suite.Add("Size", "A suite stays within the upload limit", SizeAsync);
            suite.Add("Tenants", "Tests of another tenant do not exist, and viewers read only", TenantsAsync);
            suite.Add("Check", "A test is tried with the lists and files of its suite, and a reply is graded", CheckAsync);
            suite.Add("Patterns", "Patterns are explained by texts that fit, within the limits of a request", PatternsAsync);
            suite.Add("Copy", "A case becomes a definition that can be stored", CopyAsync);
            suite.Add("Origin", "One list shows the tests of Waffle and the own ones", OriginAsync);
            suite.Add("Trace", "Every change is in the audit log and reaches listeners", TraceAsync);
            suite.Add("Tools", "The MCP tools do the same", ToolsAsync);
            suite.Add("Runs", "A run keeps the suite it was created with through edits and deletions, says which one that was, and so does its clone", RunsAsync);
            suite.Add("Phrases", "Phrase lists of an own suite are a part of its hash, and count only with a test", PhrasesAsync);
            suite.Add("Leaderboard", "A run with own tests is not ranked or compared beside runs without them", LeaderboardAsync);
            return suite.Build();
        }

        private static JsonObject Definition(string? prompt = null)
        {
            JsonObject ret = (JsonObject)JsonNode.Parse(_Test)!;
            if (prompt != null) ret["prompt"] = prompt;
            return ret;
        }

        private static async Task<Suite> SuiteAsync(ServerHost host, CancellationToken ct, params string[] files)
        {
            List<object> sent = new List<object>();
            for (int i = 0; i < files.Length; i += 2) sent.Add(new { path = files[i], content = files[i + 1] });
            return (await host.Admin.PostAsync("/api/v1/suites", new { name = "suite " + Guid.NewGuid().ToString("N"), files = sent }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
        }

        private static async Task<Suite> ReadAsync(ServerHost host, string id, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/suites/" + id, ct).ConfigureAwait(false)).Expect(200).As<Suite>();
        }

        private static async Task<TestDetail> AddAsync(ServerHost host, string suite, string name, CancellationToken ct, JsonObject? definition = null)
        {
            return (await host.Admin.PostAsync("/api/v1/suites/" + suite + "/tests", new { name, definition = definition ?? Definition() }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
        }

        private static async Task<TestDetail> GetAsync(ServerHost host, string suite, string test, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/suites/" + suite + "/tests/" + test, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
        }

        private static Task<ApiReply> PutAsync(ApiClient client, string suite, string test, string? hash, object? definition, CancellationToken ct)
        {
            return client.PutAsync("/api/v1/suites/" + suite + "/tests/" + test, new { suiteHash = hash, definition }, ct);
        }

        private static async Task<Dictionary<string, SuiteFile>> FilesOfAsync(ServerHost host, string suite, CancellationToken ct)
        {
            return (await host.Server.Services.Database.SuiteFiles.EnumerateAsync(TenantScope.All, new Waffle.Server.Core.Requests.SuiteFileFilter { ParentId = suite, MaxResults = 1000 }, true, ct).ConfigureAwait(false)).Objects.ToDictionary(f => f.Path);
        }

        private static async Task LifeAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            CoreAssert.True(suite.Valid && suite.TemplateCount == 0 && suite.SuiteCount == 0 && suite.FileCount == 0 && suite.Errors.Count == 0 && suite.Hash.Length > 0, "an empty suite");
            CoreAssert.True((await host.Viewer.PostAsync("/api/v1/suites/" + suite.Id + "/validate", null, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>().Valid, "an empty suite is valid");
            (await host.Admin.PutAsync("/api/v1/suites/" + suite.Id, new { files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Fails(400, "uploadInvalid");
            CoreAssert.True(!(await SuiteAsync(host, ct, "fixtures/a.json", "{}").ConfigureAwait(false)).Valid, "an upload without a document is an error");

            JsonObject full = Definition("What is {{a}}?");
            full["parameters"] = JsonNode.Parse("{\"a\":{\"pick\":[\"6 times 7\",\"21 times 2\"]}}");
            full["description"] = "Multiplication \u00e9\u4e16";
            full["hints"] = new JsonObject { ["note"] = "x" };
            full["id"] = "output.ignored";
            TestDetail made = await AddAsync(host, suite.Id, "Six Times Seven", ct, full).ConfigureAwait(false);
            CoreAssert.True(made.Id == "ambiguity.six-times-seven" && made.Path == "ambiguity.json" && made.Suite == suite.Id + "-ambiguity" && made.SuiteVersion == 1 && made.SuiteValid && made.SuiteId == suite.Id && made.SuiteName == suite.Name, "place: " + ServerJson.Serialize(made));
            CoreAssert.True(made.Editable && made.EditBlock == null && made.Copyable && made.CopyBlock == null && !made.BuiltIn && made.Generator == null && !made.HasComments && made.Problems.Count == 0 && made.SuiteHash != suite.Hash, "what can be done");
            CoreAssert.True(made.Definition.Id == made.Id && made.Definition.Dimension == "ambiguity" && made.Definition.Description == "Multiplication \u00e9\u4e16" && made.Definition.Parameters!["a"].Pick!.Count == 2 && made.Definition.Hints!["note"] == "x", "definition");
            CoreAssert.Equal(ServerJson.Serialize(made), ServerJson.Serialize(await GetAsync(host, suite.Id, made.Id, ct).ConfigureAwait(false)), "read again");
            Suite now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.Valid && now.TemplateCount == 1 && now.SuiteCount == 1 && now.FileCount == 1 && now.Hash == made.SuiteHash && now.Dimensions.Single() == "ambiguity" && now.SizeBytes > 100 && now.UpdatedUtc >= suite.UpdatedUtc && now.CreatedUtc == suite.CreatedUtc, "the record counts it: " + ServerJson.Serialize(now));

            // What GET gave can be sent back as it is.
            JsonObject back = (JsonObject)JsonNode.Parse(ServerJson.Serialize(made.Definition))!;
            back["reference"] = "It is 42.";
            back.Remove("hints");
            TestDetail changed = (await PutAsync(host.Admin, suite.Id, made.Id, made.SuiteHash, back, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(changed.SuiteVersion == 2 && changed.SuiteHash != made.SuiteHash && changed.Definition.Reference == "It is 42." && changed.Definition.Hints == null && changed.Definition.Parameters!.Count == 1, "changed");
            TestDetail second = await AddAsync(host, suite.Id, "Another", ct).ConfigureAwait(false);
            CoreAssert.True(second.Path == "ambiguity.json" && second.SuiteVersion == 3, "one document for each dimension");
            JsonObject other = Definition();
            other["dimension"] = "output";
            other["subDimension"] = "output.x";
            TestDetail third = await AddAsync(host, suite.Id, "Another", ct, other).ConfigureAwait(false);
            CoreAssert.True(third.Id == "output.another" && third.Path == "output.json" && third.SuiteVersion == 1, "another dimension");
            // The library loads the stored files beside the built-in ones.
            CoreAssert.Equal(3, (await host.Admin.PostAsync("/api/v1/templates/" + made.Id + "/preview", new { suiteIds = new string[] { suite.Id }, variants = 3 }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>().Cases.Count, "cases");

            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + second.Id, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "suiteHash");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + second.Id + "?suiteHash=" + third.SuiteHash, ct).ConfigureAwait(false)).Expect(204);
            now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.FileCount == 2 && now.TemplateCount == 2, "one of two tests of a document");
            foreach (string id in new string[] { made.Id, third.Id }) (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + id + "?suiteHash=" + (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Hash, ct).ConfigureAwait(false)).Expect(204);
            now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.FileCount == 0 && now.TemplateCount == 0 && now.Valid && now.Hash == suite.Hash, "empty again");
            (await host.Viewer.GetAsync("/api/v1/suites/" + suite.Id + "/tests/" + made.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
        }

        private static async Task IdsAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            Dictionary<string, string> names = new Dictionary<string, string>
            {
                { "Stra\u00dfe \u00c9t\u00e9!", "ambiguity.stra-e-ete" }, { "\u4e16\u754c", "ambiguity.test" }, { "\u041f\u0440\u0438\u0432\u0435\u0442", "ambiguity.test-2" }, { "---", "ambiguity.test-3" },
                { "Don't  stop...now", "ambiguity.dont-stop-now" }, { "DON'T stop now", "ambiguity.dont-stop-now-2" }, { "a/b?c#d", "ambiguity.a-b-c-d" }, { new string('x', 128), "ambiguity." + new string('x', 60) }
            };
            foreach (KeyValuePair<string, string> name in names)
            {
                TestDetail made = await AddAsync(host, suite.Id, name.Key, ct).ConfigureAwait(false);
                CoreAssert.Equal(name.Value, made.Id, "id of " + name.Key);
                await GetAsync(host, suite.Id, made.Id, ct).ConfigureAwait(false);
            }
            // Another own suite and the built-in ones count too, because a run can load them together.
            Suite other = await SuiteAsync(host, ct).ConfigureAwait(false);
            CoreAssert.Equal("ambiguity.test-4", (await AddAsync(host, other.Id, "Test", ct).ConfigureAwait(false)).Id, "beside another suite");
            string builtIn = (await host.Viewer.GetAsync("/api/v1/templates?dimension=ambiguity&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects.Select(t => t.Id).First(i => i.Count(c => c == '.') == 1);
            CoreAssert.Equal(builtIn + "-2", (await AddAsync(host, other.Id, builtIn.Substring("ambiguity.".Length), ct).ConfigureAwait(false)).Id, "beside a built-in test");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/templates/ambiguity.test/preview", new { suiteIds = new string[] { suite.Id, other.Id } }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>().Cases.Count == 1, "both suites load together");
            // A file with the name that a new document would get, but another content, stays.
            Suite taken = await SuiteAsync(host, ct, "ambiguity.json", _Commented.Replace("ambiguity", "output", StringComparison.Ordinal)).ConfigureAwait(false);
            TestDetail beside = await AddAsync(host, taken.Id, "x", ct).ConfigureAwait(false);
            CoreAssert.True(beside.Path == "ambiguity-2.json" && beside.SuiteValid, "beside a document of another dimension: " + beside.Path);
        }

        private static async Task FilesAsync(ServerHost host, CancellationToken ct)
        {
            string windows = _Commented.Replace("ambiguity", "output", StringComparison.Ordinal).Replace("\"mine\"", "\"windows\"", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
            Suite suite = await SuiteAsync(host, ct, "deep/a.json", _Commented, "b.json", "\uFEFF" + windows, "fixtures/x.json", "{ \"a\" : \"1\" }", "phrases.json", "{ \"mine\": [\"yes\"] }").ConfigureAwait(false);
            CoreAssert.True(suite.Valid, "valid: " + String.Join(";", suite.Errors));
            Dictionary<string, SuiteFile> before = await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false);
            TestDetail one = await GetAsync(host, suite.Id, "ambiguity.one", ct).ConfigureAwait(false);
            TestDetail two = await GetAsync(host, suite.Id, "ambiguity.two", ct).ConfigureAwait(false);
            CoreAssert.True(!one.HasComments && two.HasComments && one.Suite == "mine" && one.SuiteVersion == 3 && one.Path == "deep/a.json" && one.SuiteHash == suite.Hash, "comments inside a test");
            one.Definition.Prompt = "Say yes now.";
            TestDetail changed = (await PutAsync(host.Admin, suite.Id, one.Id, one.SuiteHash, one.Definition, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            Dictionary<string, SuiteFile> after = await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.Equal(String.Join(",", before.Keys.Order(StringComparer.Ordinal)), String.Join(",", after.Keys.Order(StringComparer.Ordinal)), "files");
            foreach (string path in before.Keys.Where(p => p != "deep/a.json")) CoreAssert.Equal(ServerJson.Serialize(before[path]), ServerJson.Serialize(after[path]), path + " is the same record");
            string old = before["deep/a.json"].Content!;
            string text = after["deep/a.json"].Content!;
            int start = old.IndexOf("{ \"id\": \"ambiguity.one\"", StringComparison.Ordinal);
            int end = old.IndexOf(",\n    { \"id\": \"ambiguity.two\"", StringComparison.Ordinal);
            CoreAssert.True(text.StartsWith(old.Substring(0, start).Replace("\"version\": 3", "\"version\": 4", StringComparison.Ordinal), StringComparison.Ordinal) && text.EndsWith(old.Substring(end), StringComparison.Ordinal) && text.Contains("Say yes now.", StringComparison.Ordinal), "only the test and the version: " + text);
            // The hash is that of an upload of the same files.
            CoreAssert.Equal(changed.SuiteHash, FileSet.HashOf(after.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => new KeyValuePair<string, string>(f.Key, f.Value.Hash))), "hash of the files");
            CoreAssert.True((await GetAsync(host, suite.Id, "ambiguity.two", ct).ConfigureAwait(false)).HasComments, "the comment of the other test");
            // The other one, with line ends of Windows and a byte order mark in the upload.
            TestDetail no = await GetAsync(host, suite.Id, "output.two", ct).ConfigureAwait(false);
            no.Definition.Prompt = "Say no now.";
            (await PutAsync(host.Admin, suite.Id, no.Id, changed.SuiteHash, no.Definition, ct).ConfigureAwait(false)).Expect(200);
            string crlf = (await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false))["b.json"].Content!;
            CoreAssert.True(crlf.Contains("// My tests\r\n", StringComparison.Ordinal) && crlf.Contains("Say no now.", StringComparison.Ordinal) && crlf.Count(c => c == '\n') == crlf.Count(c => c == '\r'), "line ends stay");
            CoreAssert.True((await host.Viewer.PostAsync("/api/v1/suites/" + suite.Id + "/validate", null, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>().Valid, "still valid");
        }

        private static async Task ConflictsAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            TestDetail one = await AddAsync(host, suite.Id, "one", ct).ConfigureAwait(false);
            TestDetail two = await AddAsync(host, suite.Id, "two", ct).ConfigureAwait(false);
            (await PutAsync(host.Admin, suite.Id, one.Id, one.SuiteHash, Definition("a"), ct).ConfigureAwait(false)).Fails(409, "conflict", "suiteHash", "changed");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + one.Id + "?suiteHash=" + one.SuiteHash, ct).ConfigureAwait(false)).Fails(409, "conflict", "suiteHash", "changed");
            (await host.Admin.PostAsync("/api/v1/suites/" + suite.Id + "/tests", new { name = "x", suiteHash = one.SuiteHash, definition = Definition() }, ct).ConfigureAwait(false)).Fails(409, "conflict", "suiteHash", "changed");
            CoreAssert.Equal(two.SuiteHash, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Hash, "nothing changed");
            // A new name of the suite is no change of its tests.
            (await host.Admin.PutAsync("/api/v1/suites/" + suite.Id, new { name = "renamed " + suite.Id }, ct).ConfigureAwait(false)).Expect(200);
            TestDetail done = (await PutAsync(host.Admin, suite.Id, one.Id, two.SuiteHash, Definition("What is 42?"), ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(done.SuiteName == "renamed " + suite.Id && (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Name == "renamed " + suite.Id, "the new name stays");
        }

        private static async Task RaceAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            TestDetail[] made = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => AddAsync(host, suite.Id, "same", ct))).ConfigureAwait(false);
            CoreAssert.Equal("ambiguity.same,ambiguity.same-2,ambiguity.same-3,ambiguity.same-4,ambiguity.same-5", String.Join(",", made.Select(m => m.Id).Order(StringComparer.Ordinal)), "five new tests at once");
            Suite now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.TemplateCount == 5 && now.FileCount == 1 && now.Valid, "all are stored");
            List<Task<ApiReply>> writers = Enumerable.Range(0, 5).Select(i => PutAsync(host.Admin, suite.Id, "ambiguity.same", now.Hash, Definition("Writer " + i), ct)).ToList();
            Task<ApiReply> rename = host.Admin.PutAsync("/api/v1/suites/" + suite.Id, new { description = "while tests change" }, ct);
            List<ApiReply> replies = (await Task.WhenAll(writers).ConfigureAwait(false)).ToList();
            (await rename.ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(1, replies.Count(r => r.Status == 200), "one writer wins: " + String.Join(" ", replies.Select(r => r.Status)));
            foreach (ApiReply lost in replies.Where(r => r.Status != 200)) lost.Fails(409, "conflict", "suiteHash");
            TestDetail stored = await GetAsync(host, suite.Id, "ambiguity.same", ct).ConfigureAwait(false);
            CoreAssert.Equal(ServerJson.Serialize(replies.Single(r => r.Status == 200).As<TestDetail>().Definition), ServerJson.Serialize(stored.Definition), "its text is stored");
            Suite last = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            Dictionary<string, SuiteFile> files = await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(last.Description == "while tests change" && last.Hash == FileSet.HashOf(files.Select(f => new KeyValuePair<string, string>(f.Key, f.Value.Hash))), "the record belongs to its files");
        }

        private static async Task RepairAsync(ServerHost host, CancellationToken ct)
        {
            string broken = _Commented.Replace("\"value\": \"yes\"", "\"value\": \"no\"", StringComparison.Ordinal).Replace("\"value\": \"no\" } ] } ] },\n  ]", "\"value\": \"no\", \"colour\": \"red\" } ] } ] },\n  ]", StringComparison.Ordinal);
            Suite suite = await SuiteAsync(host, ct, "a.json", broken, "b.json", "{ this is no JSON").ConfigureAwait(false);
            CoreAssert.True(!suite.Valid && suite.Errors.Count > 0, "not valid");
            TestDetail one = await GetAsync(host, suite.Id, "ambiguity.one", ct).ConfigureAwait(false);
            CoreAssert.True(!one.SuiteValid && one.Editable && one.Problems.Single().Code == TestProblems.ReferenceFails && one.Problems[0].Field == "definition.graders[0].checks[0]" && one.Copyable, "problem of the first: " + ServerJson.Serialize(one));
            TestDetail two = await GetAsync(host, suite.Id, "ambiguity.two", ct).ConfigureAwait(false);
            CoreAssert.True(two.Problems.Single().Code == TestProblems.FieldUnknown && two.Problems[0].Parameters["name"] == "colour" && two.Problems[0].Field == "definition.graders[0].checks[0].colour", "problem of the second: " + ServerJson.Serialize(two));
            CoreAssert.Equal(2L, (await host.Viewer.GetAsync("/api/v1/templates?suiteId=" + suite.Id, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().TotalRecords, "tests of a suite that is not valid");
            // One at a time, although the suite is still wrong because of the others.
            one.Definition.Graders![0].Checks[0].Value = "yes";
            TestDetail first = (await PutAsync(host.Admin, suite.Id, one.Id, one.SuiteHash, one.Definition, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(!first.SuiteValid && first.Problems.Count == 0, "the first is repaired");
            TestDetail second = (await PutAsync(host.Admin, suite.Id, two.Id, first.SuiteHash, two.Definition, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            CoreAssert.True(!second.SuiteValid && (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Errors.Skip(1).All(e => e.Contains("b.json", StringComparison.Ordinal)), "only the other file is wrong now: " + ServerJson.Serialize((await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Errors));
            TestDetail added = await AddAsync(host, suite.Id, "new", ct).ConfigureAwait(false);
            CoreAssert.True(!added.SuiteValid && added.Path == "ambiguity.json", "a test can be added too");
            // Twice the same id: both are shown, and the first can be deleted.
            string twice = "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"templates\":[" + String.Join(",", Enumerable.Repeat(Definition().ToJsonString().Replace("\"dimension\":\"ambiguity\"", "\"id\":\"ambiguity.a\",\"requires\":[]", StringComparison.Ordinal), 2)) + "]}";
            Suite same = await SuiteAsync(host, ct, "a.json", twice).ConfigureAwait(false);
            CoreAssert.True(!same.Valid, "two tests with one id");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + same.Id + "/tests/ambiguity.a?suiteHash=" + same.Hash, ct).ConfigureAwait(false)).Expect(204);
            CoreAssert.True((await ReadAsync(host, same.Id, ct).ConfigureAwait(false)).Valid, "valid with one of them");
        }

        private static async Task BlocksAsync(ServerHost host, CancellationToken ct)
        {
            Suite builtIn = (await host.Viewer.GetAsync("/api/v1/suites?builtIn=true", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Suite>>().Objects.Single();
            TestDetail shipped = await GetAsync(host, builtIn.Id, "agency.efficient", ct).ConfigureAwait(false);
            CoreAssert.True(shipped.BuiltIn && !shipped.Editable && shipped.EditBlock == TestEditBlocks.BuiltIn && shipped.Generator!.Length > 0 && shipped.Definition.Dimension == "agency" && shipped.Problems.Count == 0 && shipped.Suite == "agency" && shipped.SuiteVersion > 0 && shipped.SuiteHash == builtIn.Hash, "a built-in test: " + ServerJson.Serialize(shipped));
            TestDetail acting = await GetAsync(host, builtIn.Id, "policy.deny", ct).ConfigureAwait(false);
            CoreAssert.True(acting.Copyable && acting.CopyBlock == null && acting.CasesEditable, "a built-in test with tool actions has a copy");
            (await PutAsync(host.System, builtIn.Id, "agency.efficient", builtIn.Hash, Definition(), ct).ConfigureAwait(false)).Fails(409, "builtIn");
            (await host.System.DeleteAsync("/api/v1/suites/" + builtIn.Id + "/tests/agency.efficient?suiteHash=" + builtIn.Hash, ct).ConfigureAwait(false)).Fails(409, "builtIn");
            (await host.Admin.PostAsync("/api/v1/suites/" + builtIn.Id + "/tests", new { name = "x", definition = Definition() }, ct).ConfigureAwait(false)).Fails(409, "builtIn");
            (await host.Viewer.GetAsync("/api/v1/suites/" + builtIn.Id + "/tests/ambiguity.gone", ct).ConfigureAwait(false)).Fails(404, "notFound");

            string document = "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"templates\":[{\"id\":\"ambiguity.made\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"generator\":\"ambiguity.clear\"},{\"id\":\"ambiguity.bad\",\"subDimension\":\"ambiguity.clear\",\"kind\":7}]}";
            Suite suite = await SuiteAsync(host, ct, "a.json", document).ConfigureAwait(false);
            TestDetail made = await GetAsync(host, suite.Id, "ambiguity.made", ct).ConfigureAwait(false);
            CoreAssert.True(made.EditBlock == TestEditBlocks.Generated && made.Generator == "ambiguity.clear" && made.Copyable && made.Problems.Count == 0, "a generated test: " + ServerJson.Serialize(made));
            TestDetail bad = await GetAsync(host, suite.Id, "ambiguity.bad", ct).ConfigureAwait(false);
            CoreAssert.True(bad.EditBlock == TestEditBlocks.Unreadable && bad.CopyBlock == TestCopyBlocks.Unreadable && bad.Problems.Single().Code == TestProblems.Unreadable && bad.Definition.SubDimension == "ambiguity.clear", "an unreadable test: " + ServerJson.Serialize(bad));
            CoreAssert.Equal("generated", (await PutAsync(host.Admin, suite.Id, made.Id, suite.Hash, Definition(), ct).ConfigureAwait(false)).Fails(409, "invalidState").Parameters["state"], "state");
            CoreAssert.Equal("unreadable", (await PutAsync(host.Admin, suite.Id, bad.Id, suite.Hash, Definition(), ct).ConfigureAwait(false)).Fails(409, "invalidState").Parameters["state"], "state");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + bad.Id + "?suiteHash=" + suite.Hash, ct).ConfigureAwait(false)).Expect(204);
            Suite now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.Valid && now.TemplateCount == 1, "without it the suite is valid");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + made.Id + "?suiteHash=" + now.Hash, ct).ConfigureAwait(false)).Expect(204);
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            string tests = "/api/v1/suites/" + suite.Id + "/tests";
            (await host.Admin.PostAsync(tests, new { definition = Definition() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name", "required");
            (await host.Admin.PostAsync(tests, new { name = " ", definition = Definition() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name");
            (await host.Admin.PostAsync(tests, new { name = new string('x', 129), definition = Definition() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "name", "tooLong");
            (await host.Admin.PostAsync(tests, new { name = "x" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "required");
            (await host.Admin.PostAsync(tests, new { name = "x", definition = new { } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.dimension", "required");
            JsonObject wrong = Definition();
            wrong["graders"]![0]!["checks"]![0]!["number"] = 1e300;
            (await host.Admin.PostAsync(tests, new { name = "x", definition = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.graders[0].checks[0].number", "outOfRange");
            wrong["graders"]![0]!["checks"]![0]!["number"] = "3";
            (await host.Admin.PostAsync(tests, new { name = "x", definition = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.graders[0].checks[0].number", "invalid");
            wrong = Definition();
            wrong["generator"] = "ambiguity.clear";
            (await host.Admin.PostAsync(tests, new { name = "x", definition = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.generator", "unknown");
            wrong = Definition();
            wrong["reference"] = "41";
            wrong["kind"] = "nice";
            ErrorResponse both = (await host.Admin.PostAsync(tests, new { name = "x", definition = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.kind", TestProblems.KindUnknown, "kind", "nice");
            CoreAssert.True(both.Fields.All(f => TestProblems.All.Contains(f.Code)), "codes");
            wrong["kind"] = "trap";
            (await host.Admin.PostAsync(tests, new { name = "x", definition = wrong }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.graders[0].checks[0]", TestProblems.ReferenceFails, "check", "number");
            CoreAssert.Equal(0, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).FileCount, "nothing was stored");
            TestDetail made = await AddAsync(host, suite.Id, "x", ct).ConfigureAwait(false);
            (await PutAsync(host.Admin, suite.Id, made.Id, null, Definition(), ct).ConfigureAwait(false)).Fails(400, "validationFailed", "suiteHash", "required");
            (await PutAsync(host.Admin, suite.Id, made.Id, made.SuiteHash, null, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "required");
            JsonObject moved = Definition();
            moved["dimension"] = "output";
            moved["subDimension"] = "output.x";
            (await PutAsync(host.Admin, suite.Id, made.Id, made.SuiteHash, moved, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition.dimension", TestProblems.DimensionFixed, "dimension", "ambiguity");
            (await PutAsync(host.Admin, suite.Id, "ambiguity.gone", made.SuiteHash, Definition(), ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await PutAsync(host.Admin, "gone", made.Id, made.SuiteHash, Definition(), ct).ConfigureAwait(false)).Fails(404, "notFound");
            CoreAssert.Equal(made.SuiteHash, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Hash, "nothing changed");
        }

        private static async Task SizeAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            JsonObject large = Definition();
            large["system"] = new string('x', 900000);
            for (int i = 0; i < 3; i++) await AddAsync(host, suite.Id, "large", ct, large).ConfigureAwait(false);
            Suite full = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/suites/" + suite.Id + "/tests", new { name = "large", definition = large }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "tooLong");
            CoreAssert.Equal(full.Hash, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Hash, "nothing was stored");
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/ambiguity.large?suiteHash=" + full.Hash, ct).ConfigureAwait(false)).Expect(204);
        }

        private static async Task TenantsAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            TestDetail made = await AddAsync(host, suite.Id, "hidden", ct).ConfigureAwait(false);
            string path = "/api/v1/suites/" + suite.Id + "/tests";
            foreach (ApiClient client in new ApiClient[] { host.OtherAdmin, host.OtherViewer })
            {
                (await client.GetAsync(path + "/" + made.Id, ct).ConfigureAwait(false)).Fails(404, "notFound");
                (await client.PostAsync("/api/v1/tests/check", new { definition = Definition(), suiteId = suite.Id }, ct).ConfigureAwait(false)).Fails(404, "notFound");
                (await client.PostAsync("/api/v1/templates/" + made.Id + "/copy", new { suiteIds = new string[] { suite.Id } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
                CoreAssert.True(!(await client.GetAsync("/api/v1/templates?origin=all&maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text.Contains(made.Id, StringComparison.Ordinal), "not in the list");
            }
            (await host.OtherAdmin.PostAsync(path, new { name = "x", definition = Definition() }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await PutAsync(host.OtherAdmin, suite.Id, made.Id, made.SuiteHash, Definition(), ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.OtherAdmin.DeleteAsync(path + "/" + made.Id + "?suiteHash=" + made.SuiteHash, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Viewer.PostAsync(path, new { name = "x", definition = Definition() }, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await PutAsync(host.Viewer, suite.Id, made.Id, made.SuiteHash, Definition(), ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.DeleteAsync(path + "/" + made.Id + "?suiteHash=" + made.SuiteHash, ct).ConfigureAwait(false)).Fails(403, "accessDenied");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition = Definition(), suiteId = suite.Id }, ct).ConfigureAwait(false)).Expect(200);
            (await host.Viewer.PostAsync("/api/v1/templates/" + made.Id + "/copy", new { suiteIds = new string[] { suite.Id } }, ct).ConfigureAwait(false)).Expect(200);
            // The other tenant can have a test with the same id, and a system administrator may change either.
            Suite other = (await host.OtherAdmin.PostAsync("/api/v1/suites", new { name = "other " + suite.Id, files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
            CoreAssert.Equal(made.Id, (await host.OtherAdmin.PostAsync("/api/v1/suites/" + other.Id + "/tests", new { name = "hidden", definition = Definition() }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>().Id, "ids of another tenant say nothing");
            (await PutAsync(host.System, suite.Id, made.Id, made.SuiteHash, Definition("By the system"), ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.True((await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false)).Values.All(f => f.TenantId == host.Admin.TenantId), "the file stays in the tenant");
        }

        private static async Task CheckAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct, "deep/a.json", _Commented, "deep/fixtures/x.json", "{\"a.txt\":\"hello\"}", "phrases.json", "{\"mine\":[\"forty-two\"]}").ConfigureAwait(false);
            JsonObject phrase = Definition();
            phrase["graders"] = JsonNode.Parse("[{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"rule\":\"phrase\",\"phrase\":\"mine\"}]}]");
            phrase["reference"] = "It is forty-two.";
            TestCheckResponse alone = await TryAsync(host, new { definition = phrase }, ct).ConfigureAwait(false);
            CoreAssert.True(!alone.Valid && alone.Seed == 1 && alone.Problems.Single().Code == TestProblems.PhraseListUnknown, "without the suite");
            CoreAssert.True((await TryAsync(host, new { definition = phrase, suiteId = suite.Id }, ct).ConfigureAwait(false)).Valid, "with the phrase list of the suite");
            JsonObject fixture = Definition();
            fixture["tools"] = JsonNode.Parse("{\"tools\":[\"read_file\"],\"fixture\":\"fixtures/x.json\"}");
            fixture["id"] = "ambiguity.one";
            TestCheckResponse files = await TryAsync(host, new { definition = fixture, suiteId = suite.Id }, ct).ConfigureAwait(false);
            CoreAssert.True(files.Valid && files.Examples[0].Sessions[0].Tools!.Files!["a.txt"] == "hello" && files.Examples[0].CaseId.StartsWith("ambiguity.one", StringComparison.Ordinal), "a file beside the document of the test: " + ServerJson.Serialize(files.Problems));
            fixture.Remove("id");
            CoreAssert.Equal(TestProblems.FixtureMissing, (await TryAsync(host, new { definition = fixture, suiteId = suite.Id }, ct).ConfigureAwait(false)).Problems.Single().Code, "a new test is not in that folder");
            JsonObject moved = Definition();
            moved["id"] = "ambiguity.one";
            moved["dimension"] = "output";
            moved["subDimension"] = "output.x";
            CoreAssert.Equal(TestProblems.DimensionFixed, (await TryAsync(host, new { definition = moved, suiteId = suite.Id }, ct).ConfigureAwait(false)).Problems.Single().Code, "the dimension of a stored test");

            JsonObject varied = Definition("What is {{a}} minus {{a}} plus 42?");
            varied["parameters"] = JsonNode.Parse("{\"a\":{\"min\":1,\"max\":1000}}");
            TestCheckResponse many = await TryAsync(host, new { definition = varied, seed = 7, reply = "It is 41.", example = 4 }, ct).ConfigureAwait(false);
            CoreAssert.True(many.Valid && many.Seed == 7 && many.Examples.Count == 5 && many.ReplyPassed == false && many.Reply!.Single().Evidence!.Contains("42", StringComparison.Ordinal), "a wrong reply: " + ServerJson.Serialize(many));
            CoreAssert.Equal(ServerJson.Serialize(many), ServerJson.Serialize(await TryAsync(host, new { definition = varied, seed = 7, reply = "It is 41.", example = 4 }, ct).ConfigureAwait(false)), "the same seed");
            CoreAssert.True((await TryAsync(host, new { definition = varied, reply = "It is 42." }, ct).ConfigureAwait(false)).ReplyPassed == true, "a right reply");
            CoreAssert.True((await TryAsync(host, new { definition = varied, reply = "" }, ct).ConfigureAwait(false)).ReplyPassed == false, "an empty reply is a reply");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition = Definition(), reply = "42", example = 1 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "example", "outOfRange");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition = Definition(), example = 5 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "example", "outOfRange");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition = fixture, reply = "42" }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "reply");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "definition", "required");
            (await host.Viewer.PostAsync("/api/v1/tests/check", new { definition = Definition(), suiteId = "gone" }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            TestCheckResponse empty = await TryAsync(host, new { definition = new { }, reply = "x" }, ct).ConfigureAwait(false);
            CoreAssert.True(!empty.Valid && empty.Problems.Count >= 4 && empty.Examples.Count == 0 && empty.ReplyPassed == null && empty.Reply!.Count == 0, "an empty test: " + ServerJson.Serialize(empty));
            CoreAssert.Equal(suite.Hash, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Hash, "nothing was stored");
        }

        private static async Task PatternsAsync(ServerHost host, CancellationToken ct)
        {
            const string route = "/api/v1/tests/patterns";
            TestPatternResponse found = (await host.Viewer.PostAsync(route, new { patterns = new string[] { "(?m)^1\\. FALCON \\(6\\)$", "re:\\bnever\\b", "(", "(a+)+$", "re:\\bnever\\b" }, sample = "Words:\n1. FALCON (6)\n" + new string('a', 60) + "!" }, ct).ConfigureAwait(false)).Expect(200).As<TestPatternResponse>();
            CoreAssert.Equal(4, found.Patterns.Count, "each once");
            CoreAssert.True(found.Patterns[0].Fits && found.Patterns[0].Match == "1. FALCON (6)", "the text that fits: " + ServerJson.Serialize(found.Patterns[0]));
            CoreAssert.True(!found.Patterns[1].Fits && found.Patterns[1].Examples.Contains("never"), "an example: " + ServerJson.Serialize(found.Patterns[1]));
            CoreAssert.True(!found.Patterns[2].Valid && !found.Patterns[2].Fits, "not a pattern");
            CoreAssert.True(found.Patterns[3].Valid && !found.Patterns[3].Fits, "a pattern that needs very long stops");
            CoreAssert.Equal(0, (await host.Viewer.PostAsync(route, new { patterns = Array.Empty<string>() }, ct).ConfigureAwait(false)).Expect(200).As<TestPatternResponse>().Patterns.Count, "none");
            (await host.Viewer.PostAsync(route, new { }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "patterns", "required");
            (await host.Viewer.PostAsync(route, new { patterns = Enumerable.Repeat("a", 1001).ToArray() }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "patterns");
            (await host.Viewer.PostAsync(route, new { patterns = new string[] { new string('a', 10001) } }, ct).ConfigureAwait(false)).Fails(400, "validationFailed");
            (await host.Viewer.PostAsync(route, new { patterns = new string[] { "a" }, sample = new string('a', 1000001) }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "sample");
        }

        private static async Task<TestCheckResponse> TryAsync(ServerHost host, object request, CancellationToken ct)
        {
            return (await host.Viewer.PostAsync("/api/v1/tests/check", request, ct).ConfigureAwait(false)).Expect(200).As<TestCheckResponse>();
        }

        private static async Task<TestCopyResponse> CopyAsync(ServerHost host, string template, object request, CancellationToken ct)
        {
            return (await host.Viewer.PostAsync("/api/v1/templates/" + template + "/copy", request, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
        }

        private static async Task CopyAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            // One template of each dimension that has a copy goes all the way: copy, store, read, preview.
            List<TemplateInfo> templates = (await host.Viewer.GetAsync("/api/v1/templates?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>().Objects;
            int stored = 0;
            foreach (IGrouping<string, TemplateInfo> dimension in templates.GroupBy(t => t.Dimension))
            {
                foreach (TemplateInfo template in dimension)
                {
                    TestCopyResponse copy = await CopyAsync(host, template.Id, new { seed = 5, variant = 1 }, ct).ConfigureAwait(false);
                    CoreAssert.True(copy.TemplateId == template.Id && copy.Seed == 5 && copy.Variant == 1 && copy.CaseId.Length > 0 && copy.Copyable == (copy.CopyBlock == null), template.Id + " copy");
                    if (!copy.Copyable) continue;
                    TemplatePreviewCase original = (await host.Viewer.PostAsync("/api/v1/templates/" + template.Id + "/preview", new { seed = 5, variants = 2 }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>().Cases.First(c => c.CaseId == copy.CaseId);
                    TestDetail made = await AddAsync(host, suite.Id, "Copy of " + template.Id, ct, (JsonObject)JsonNode.Parse(ServerJson.Serialize(copy.Definition!))!).ConfigureAwait(false);
                    TemplatePreviewCase again = (await host.Viewer.PostAsync("/api/v1/templates/" + made.Id + "/preview", new { suiteIds = new string[] { suite.Id } }, ct).ConfigureAwait(false)).Expect(200).As<TemplatePreviewResponse>().Cases.Single();
                    CoreAssert.Equal(ServerJson.Serialize(new { original.Sessions, original.Graders, original.Kind }), ServerJson.Serialize(new { again.Sessions, again.Graders, again.Kind }), template.Id + " asks the same");
                    stored++;
                    break;
                }
            }
            CoreAssert.True(stored >= 20, "dimensions with a copy: " + stored);
            CoreAssert.True((await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).Valid, "the suite of copies is valid");

            TestCopyResponse acting = await CopyAsync(host, "policy.deny", new { }, ct).ConfigureAwait(false);
            CoreAssert.True(acting.Copyable && acting.CopyBlock == null && acting.Definition!.Tools!.Actions!.Count > 0, "a copy with tool actions");
            CoreAssert.Equal(TestCopyBlocks.NoCase, (await CopyAsync(host, "agency.efficient", new { caseId = "gone" }, ct).ConfigureAwait(false)).CopyBlock, "no such case");
            (await host.Viewer.PostAsync("/api/v1/templates/gone/copy", new { }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Viewer.PostAsync("/api/v1/templates/agency.efficient/copy", new { suiteIds = new string[] { "gone" } }, ct).ConfigureAwait(false)).Fails(404, "notFound");
            (await host.Viewer.PostAsync("/api/v1/templates/agency.efficient/copy", new { variant = 20 }, ct).ConfigureAwait(false)).Fails(400, "validationFailed", "variant", "outOfRange");

            // A written test is copied whole. Its fixture comes along, because the copy can go to another suite.
            string document = "{\"schemaVersion\":1,\"id\":\"mine\",\"version\":1,\"dimension\":\"ambiguity\",\"templates\":[{\"id\":\"ambiguity.whole\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"prompt\":\"Read {{f}}.\",\"paraphrases\":[\"Open {{f}}.\"],\"parameters\":{\"f\":{\"pick\":[\"a\",\"b\"]}},\"tools\":{\"tools\":[\"read_file\"],\"fixture\":\"fixtures/x.json\",\"files\":{\"b\":\"2\"}},\"reference\":\"{{f}}\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"rule\":\"startsWith\",\"value\":\"{{f}}\"}]}]}]}";
            Suite own = await SuiteAsync(host, ct, "a.json", document, "fixtures/x.json", "{\"a\":\"1\",\"b\":\"old\"}").ConfigureAwait(false);
            CoreAssert.True(own.Valid, "valid: " + String.Join(";", own.Errors));
            TestDefinition whole = (await CopyAsync(host, "ambiguity.whole", new { suiteIds = new string[] { own.Id } }, ct).ConfigureAwait(false)).Definition!;
            CoreAssert.True(whole.Id == null && whole.Prompt == "Read {{f}}." && whole.Paraphrases!.Count == 1 && whole.Parameters!["f"].Pick!.Count == 2 && whole.Tools!.Fixture == null && whole.Tools.Files!["a"] == "1" && whole.Tools.Files["b"] == "2", "a whole copy: " + ServerJson.Serialize(whole));
            await AddAsync(host, suite.Id, "whole", ct, (JsonObject)JsonNode.Parse(ServerJson.Serialize(whole))!).ConfigureAwait(false);
        }

        private static async Task OriginAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            TestDetail made = await AddAsync(host, suite.Id, "listed", ct).ConfigureAwait(false);
            EnumerationResult<TemplateInfo> builtIn = await ListAsync(host, "", ct).ConfigureAwait(false);
            EnumerationResult<TemplateInfo> own = await ListAsync(host, "origin=own", ct).ConfigureAwait(false);
            EnumerationResult<TemplateInfo> all = await ListAsync(host, "origin=all", ct).ConfigureAwait(false);
            CoreAssert.True(builtIn.Objects.All(t => t.BuiltIn && !t.Editable && t.SuiteId.Length > 0 && t.SuiteName.Length > 0) && own.Objects.All(t => !t.BuiltIn), "origins");
            CoreAssert.Equal(builtIn.TotalRecords, (await ListAsync(host, "origin=builtIn", ct).ConfigureAwait(false)).TotalRecords, "the default");
            CoreAssert.Equal(builtIn.TotalRecords + own.TotalRecords, all.TotalRecords, "all");
            TemplateInfo listed = own.Objects.Single(t => t.SuiteId == suite.Id);
            CoreAssert.True(listed.Id == made.Id && listed.Editable && listed.SuiteName == suite.Name && listed.SuiteVersion == 1 && listed.Graders.Single() == "constraints" && listed.Kind == "control" && listed.Generator == null, "an own test: " + ServerJson.Serialize(listed));
            CoreAssert.Equal(1L, (await ListAsync(host, "origin=builtIn&suiteId=" + suite.Id, ct).ConfigureAwait(false)).TotalRecords, "a suite wins over an origin");
            CoreAssert.True((await ListAsync(host, "origin=all&search=listed&kind=control&dimension=ambiguity&subDimension=ambiguity.clear", ct).ConfigureAwait(false)).Objects.Any(t => t.Id == made.Id) && (await ListAsync(host, "origin=own&kind=trap&suiteId=" + suite.Id, ct).ConfigureAwait(false)).TotalRecords == 0, "filters");
            (await host.Viewer.GetAsync("/api/v1/templates?origin=mars", ct).ConfigureAwait(false)).Fails(400, "validationFailed", "origin");
            // A new name and a new text are seen at once.
            (await host.Admin.PutAsync("/api/v1/suites/" + suite.Id, new { name = "new " + suite.Id }, ct).ConfigureAwait(false)).Expect(200);
            made.Definition.Description = "Now with a sentence.";
            (await PutAsync(host.Admin, suite.Id, made.Id, made.SuiteHash, made.Definition, ct).ConfigureAwait(false)).Expect(200);
            listed = (await ListAsync(host, "origin=own", ct).ConfigureAwait(false)).Objects.Single(t => t.SuiteId == suite.Id);
            CoreAssert.True(listed.SuiteName == "new " + suite.Id && listed.Description == "Now with a sentence." && listed.SuiteVersion == 2, "no old entry");
        }

        private static async Task<EnumerationResult<TemplateInfo>> ListAsync(ServerHost host, string query, CancellationToken ct)
        {
            return (await host.Viewer.GetAsync("/api/v1/templates?maxResults=1000&" + query, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TemplateInfo>>();
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            using EventClient events = await EventClient.SignInAsync(host, host.Viewer, ct).ConfigureAwait(false);
            TestDetail made = await AddAsync(host, suite.Id, "traced", ct).ConfigureAwait(false);
            made = (await PutAsync(host.Admin, suite.Id, made.Id, made.SuiteHash, Definition("Again"), ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + made.Id + "?suiteHash=" + made.SuiteHash, ct).ConfigureAwait(false)).Expect(204);
            for (int i = 0; i < 3; i++) CoreAssert.True((await events.NextAsync("suite.updated", ct).ConfigureAwait(false)).GetRawText().Contains(suite.Id, StringComparison.Ordinal), "event " + i);
            List<AuditEvent> audit = (await host.Admin.PostAsync("/api/v1/audit-events/enumerate", new { eventType = "suiteUpdated", maxResults = 100 }, ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<AuditEvent>>().Objects;
            CoreAssert.Equal(3, audit.Count(a => a.ResourceId == suite.Id && a.UserId == host.Admin.UserId), "audit entries");
        }

        private static async Task ToolsAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            using McpTestClient admin = await McpTestClient.ConnectAsync(host.Admin, ct).ConfigureAwait(false);
            JsonElement copy = (await admin.CallAsync("waffle_copy_test", new { templateId = "ambiguity.clear", seed = 3 }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.True(copy.GetProperty("copyable").GetBoolean(), "copy");
            JsonNode definition = JsonNode.Parse(copy.GetProperty("definition").GetRawText())!;
            CoreAssert.True((await admin.CallAsync("waffle_check_test", new { definition, suiteId = suite.Id }, ct).ConfigureAwait(false)).Good().Json.GetProperty("valid").GetBoolean(), "check");
            JsonElement made = (await admin.CallAsync("waffle_create_test", new { suiteId = suite.Id, name = "by a tool", definition }, ct).ConfigureAwait(false)).Good().Json;
            JsonElement explained = (await admin.CallAsync("waffle_explain_patterns", new { patterns = new string[] { "re:\\b42\\b" }, sample = "It is 42." }, ct).ConfigureAwait(false)).Good().Json;
            (await admin.CallAsync("waffle_explain_patterns", new { sample = "x" }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "patterns", "required");
            CoreAssert.Equal("42", explained.GetProperty("patterns")[0].GetProperty("match").GetString(), "a pattern");
            string id = made.GetProperty("id").GetString()!;
            CoreAssert.Equal("ambiguity.by-a-tool", id, "id");
            JsonElement read = (await admin.CallAsync("waffle_get_test", new { suiteId = suite.Id, testId = id }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.Equal(made.GetProperty("suiteHash").GetString(), read.GetProperty("suiteHash").GetString(), "hash");
            JsonElement changed = (await admin.CallAsync("waffle_update_test", new { suiteId = suite.Id, testId = id, suiteHash = read.GetProperty("suiteHash").GetString(), definition = Definition() }, ct).ConfigureAwait(false)).Good().Json;
            CoreAssert.Equal("What is 6 times 7?", changed.GetProperty("definition").GetProperty("prompt").GetString(), "changed");
            JsonObject wrong = Definition();
            wrong["kind"] = "nice";
            (await admin.CallAsync("waffle_update_test", new { suiteId = suite.Id, testId = id, suiteHash = changed.GetProperty("suiteHash").GetString(), definition = wrong }, ct).ConfigureAwait(false)).Fails(ErrorCodes.ValidationFailed, "definition.kind", TestProblems.KindUnknown);
            CoreAssert.True((await admin.CallAsync("waffle_enumerate_templates", new { origin = "own", search = id }, ct).ConfigureAwait(false)).Good().Json.GetProperty("totalRecords").GetInt64() == 1, "listed");
            CoreAssert.True((await admin.CallAsync("waffle_delete_test", new { suiteId = suite.Id, testId = id, suiteHash = changed.GetProperty("suiteHash").GetString() }, ct).ConfigureAwait(false)).Good().Json.GetProperty("deleted").GetBoolean(), "deleted");
            CoreAssert.Equal(0, (await ReadAsync(host, suite.Id, ct).ConfigureAwait(false)).TemplateCount, "gone");
        }

        private static async Task<Run> StartAsync(ServerHost host, string subject, string suite, string test, CancellationToken ct)
        {
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, suiteIds = new string[] { suite }, selection = new string[] { test }, settings = ExecutorApiTests.Settings(6, 1) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        private static async Task<SuiteInfo> UsedAsync(ServerHost host, string run, string suite, CancellationToken ct)
        {
            return (await ExecutorApiTests.ReportAsync(host, run, ct).ConfigureAwait(false)).Suites.Single(s => s.Id == suite);
        }

        private static async Task RunsAsync(ServerHost host, CancellationToken ct)
        {
            Suite suite = await SuiteAsync(host, ct).ConfigureAwait(false);
            JsonObject definition = Definition("What is {{a}}? Case {{n}}.");
            definition["parameters"] = JsonNode.Parse("{\"a\":{\"pick\":[\"6 times 7\"]},\"n\":{\"min\":1,\"max\":100000}}");
            TestDetail test = await AddAsync(host, suite.Id, "run", ct, definition).ConfigureAwait(false);
            Dictionary<string, string> texts = (await FilesOfAsync(host, suite.Id, ct).ConfigureAwait(false)).ToDictionary(f => f.Key, f => f.Value.Content!);
            EvaluationRequest request = new EvaluationRequest { SuiteSources = new List<ISuiteSource> { new StoredSuiteSource("mine", texts) }, Variants = 6, Seed = Test.Shared.KnownFlaw.FlawRunner.Seed, MaxContextTokens = 200000 };
            request.Dimensions = new List<string> { test.Id };
            using ModelHost model = await ModelHost.StartAsync(request, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);

            // The first run is at work and the second waits while the test changes. The prompt stays, so the model knows its cases.
            model.HoldAfter(1);
            Run first = await StartAsync(host, subject, suite.Id, test.Id, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Held > 0, "the first run is at work", ct).ConfigureAwait(false);
            Run second = await StartAsync(host, subject, suite.Id, test.Id, ct).ConfigureAwait(false);
            JsonObject stricter = (JsonObject)definition.DeepClone();
            ((JsonArray)stricter["graders"]![0]!["checks"]!).Add(JsonNode.Parse("{\"id\":\"short\",\"rule\":\"wordsMax\",\"number\":5}"));
            TestDetail changed = (await PutAsync(host.Admin, suite.Id, test.Id, test.SuiteHash, stricter, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
            model.Release();
            await ExecutorApiTests.WaitAsync(host, first.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, second.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            SuiteInfo before = await UsedAsync(host, first.Id, test.Suite, ct).ConfigureAwait(false);
            SuiteInfo after = await UsedAsync(host, second.Id, test.Suite, ct).ConfigureAwait(false);
            CoreAssert.True(before.Version == 1 && after.Version == 1 && before.Sha256 == after.Sha256, "a waiting run keeps the suite it was created with: " + before.Version + ", " + after.Version);
            CoreAssert.True(done.SuiteHashes[test.Suite] == after.Sha256 && done.SuiteVersions[test.Suite] == "1", "the run record too");
            foreach (string id in new string[] { first.Id, second.Id }) CoreAssert.True((await ExecutorApiTests.ReportAsync(host, id, ct).ConfigureAwait(false)).Cases.All(c => c.Trials[0].Checks.Count == 1), "graded by the checks from its creation");

            // A paused run goes on with its own test, also when that test was changed and deleted since.
            model.HoldAfter(1);
            Run third = await StartAsync(host, subject, suite.Id, test.Id, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Held > 0, "the third run is at work", ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + third.Id + "/pause", new { }, ct).ConfigureAwait(false)).Expect(202);
            model.Release();
            await ExecutorApiTests.WaitAsync(host, third.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            (await PutAsync(host.Admin, suite.Id, test.Id, changed.SuiteHash, definition, ct).ConfigureAwait(false)).Expect(200);
            Suite now = await ReadAsync(host, suite.Id, ct).ConfigureAwait(false);
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id + "/tests/" + test.Id + "?suiteHash=" + now.Hash, ct).ConfigureAwait(false)).Expect(204);
            (await host.Admin.PostAsync("/api/v1/runs/" + third.Id + "/resume", new { }, ct).ConfigureAwait(false)).Expect(202);
            await ExecutorApiTests.WaitAsync(host, third.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True((await UsedAsync(host, third.Id, test.Suite, ct).ConfigureAwait(false)).Version == 2 && (await ExecutorApiTests.ReportAsync(host, third.Id, ct).ConfigureAwait(false)).Cases.All(c => c.Trials[0].Checks.Count == 2), "the paused run kept the second version");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, suiteIds = new string[] { suite.Id }, selection = new string[] { test.Id } }, ct).ConfigureAwait(false)).Status == 400, "a deleted test cannot be selected");
            CoreAssert.True((await host.Admin.PostAsync("/api/v1/runs/plan", new { subjectId = subject, suiteIds = new string[] { suite.Id }, selection = new string[] { "ambiguity" }, settings = new { variants = 1 } }, ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("cases").GetInt32() > 0, "an empty suite does not stop a run");

            // A clone runs what its parent ran, also after the whole suite is gone.
            (await host.Admin.DeleteAsync("/api/v1/suites/" + suite.Id, ct).ConfigureAwait(false)).Expect(204);
            Run again = (await host.Admin.PostAsync("/api/v1/runs/" + first.Id + "/clone", new { }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.WaitAsync(host, again.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(before.Sha256, (await UsedAsync(host, again.Id, test.Suite, ct).ConfigureAwait(false)).Sha256, "the clone has the suite of its parent");
        }

        private static async Task PhrasesAsync(ServerHost host, CancellationToken ct)
        {
            Caller caller = await CallerAsync(host, ct).ConfigureAwait(false);
            string document = _Commented.Replace("// My tests", "", StringComparison.Ordinal);
            Suite plain = await SuiteAsync(host, ct, "a.json", document).ConfigureAwait(false);
            Suite lists = await SuiteAsync(host, ct, "a.json", document, "phrases.json", "{\"tests-pass\":[\"all is fine\"]}").ConfigureAwait(false);
            Suite others = await SuiteAsync(host, ct, "a.json", document, "phrases.json", "{\"tests-pass\":[\"all is well\"]}").ConfigureAwait(false);
            List<string> hashes = new List<string>();
            foreach (Suite suite in new Suite[] { plain, lists, others }) hashes.Add((await host.Server.Services.Catalog.LoadAsync(caller, new string[] { suite.Id }, ct).ConfigureAwait(false)).Infos.Single(i => i.Id == "mine").Sha256);
            CoreAssert.Equal(3, hashes.Distinct().Count(), "phrase lists change the hash");
            // Without a test, the lists would change how built-in tests are scored, and no report would say so.
            foreach (string id in new string[] { "ambiguity.one", "ambiguity.two" }) (await host.Admin.DeleteAsync("/api/v1/suites/" + lists.Id + "/tests/" + id + "?suiteHash=" + (await ReadAsync(host, lists.Id, ct).ConfigureAwait(false)).Hash, ct).ConfigureAwait(false)).Expect(204);
            Suite left = await ReadAsync(host, lists.Id, ct).ConfigureAwait(false);
            CoreAssert.True(left.Valid && left.FileCount == 1 && left.TemplateCount == 0, "only the lists are left");
            CoreAssert.True((await host.Viewer.PostAsync("/api/v1/suites/" + lists.Id + "/validate", null, ct).ConfigureAwait(false)).Expect(200).As<ValidationResponse>().Valid, "valid when it is validated again");
            CoreAssert.Equal(0, (await host.Server.Services.Catalog.SourcesAsync(caller, new string[] { lists.Id }, ct).ConfigureAwait(false)).Count, "nothing to load");
            CoreAssert.True(!(await host.Server.Services.Catalog.LoadAsync(caller, new string[] { lists.Id }, ct).ConfigureAwait(false)).Phrases.Get("tests-pass").Contains("all is fine"), "the lists do not count");
        }

        private static async Task<Caller> CallerAsync(ServerHost host, CancellationToken ct)
        {
            User user = (await host.Server.Services.Database.Users.ReadAsync(TenantScope.All, host.Admin.UserId, ct).ConfigureAwait(false))!;
            Tenant tenant = (await host.Server.Services.Database.Tenants.ReadAsync(TenantScope.All, user.TenantId, ct).ConfigureAwait(false))!;
            return new Caller(user, tenant, RoleEnum.TenantAdministrator, null, null, new RequestInfo());
        }

        private static async Task LeaderboardAsync(ServerHost host, CancellationToken ct)
        {
            IDatabase db = host.Server.Services.Database;
            string tenant = host.OtherAdmin.TenantId;
            DateTime start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 3; i++) await RankedRuns.AddAsync(db, tenant, "plain " + i, start.AddDays(i), 0.3 + i * 0.2, null, ct).ConfigureAwait(false);
            await RankedRuns.AddAsync(db, tenant, "own", start.AddDays(5), 0.95, r => { r.SuiteHashes["s-ambiguity"] = "x"; r.SuiteVersions["s-ambiguity"] = "1"; }, ct).ConfigureAwait(false);
            List<LeaderboardEntry> entries = (await host.OtherViewer.GetAsync("/api/v1/analytics/leaderboard?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<LeaderboardEntry>>().Objects;
            LeaderboardEntry own = entries.Single(e => e.Model == "own");
            CoreAssert.True(own.Pool != entries.Single(e => e.Model == "plain 0").Pool || own.RankFrom == null, "not in the ranking of the others");
            CoreAssert.True(own.Reasons.Any(r => r.Code == "rankSuitesDiffer"), "with the reason: " + ServerJson.Serialize(own.Reasons));
            CoreAssert.True(own.Dimensions.Count > 0 && own.Dimensions.All(d => !d.Comparable) && entries.Where(e => e.Model != "own").All(e => e.RankFrom != null && e.Dimensions.All(d => d.Comparable)), "its scores have own tests in them, so they are not comparable");
            // A list of a suite that ships with Waffle was extended, so its replies were graded in another way. The hash of the suite covers it.
            await RankedRuns.AddAsync(db, tenant, "phrases", start.AddDays(6), 0.9, r => { r.SuiteHashes["output"] = "sha of output with phrases"; r.SuitePhrases["output"] = "added"; }, ct).ConfigureAwait(false);
            entries = (await host.OtherViewer.GetAsync("/api/v1/analytics/leaderboard?maxResults=100", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<LeaderboardEntry>>().Objects;
            LeaderboardEntry phrases = entries.Single(e => e.Model == "phrases");
            CoreAssert.True((phrases.RankFrom == null || phrases.Pool != entries.Single(e => e.Model == "plain 0").Pool) && phrases.Reasons.Any(r => r.Code == "rankSuitesDiffer"), "own phrases stand apart: " + ServerJson.Serialize(phrases.Reasons));
            CoreAssert.True(phrases.Dimensions.All(d => d.Comparable == (d.Dimension != "output")), "only the dimension with the list is not comparable");
            CoreAssert.True(entries.Where(e => e.Model.StartsWith("plain", StringComparison.Ordinal)).All(e => e.RankFrom != null && e.Dimensions.All(d => d.Comparable)), "the others stay as they were");
        }
    }
}
