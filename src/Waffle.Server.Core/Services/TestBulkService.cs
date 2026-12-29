namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// Actions on several tests at once, and the changes of a tenant to the tests that ship with Waffle.
    /// </summary>
    public sealed class TestBulkService
    {
        private readonly CatalogService _Catalog;
        private readonly TestService _Tests;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        /// <param name="tests">Tests.</param>
        public TestBulkService(CatalogService catalog, TestService tests)
        {
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Tests = Require.NotNull(tests, nameof(tests));
        }

        /// <summary>Do something with several tests, all or none.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Tests and action.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One result for each test.</returns>
        public Task<TestBulkResponse> RunAsync(Caller caller, TestBulkRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            if (request.Tests == null || request.Tests.Count < 1) throw ServerException.Invalid("tests", "required", "`tests` is required.");
            TestActionEnum action = request.Action ?? throw ServerException.Invalid("action", "required", "`action` is required.");
            bool receives = action == TestActionEnum.Copy || action == TestActionEnum.Move;
            if (receives && String.IsNullOrWhiteSpace(request.TargetSuiteId)) throw ServerException.Invalid("targetSuiteId", "required", "`targetSuiteId` is required to copy or move tests.");
            if (action == TestActionEnum.Copy && request.Cases == TestCopyCasesEnum.Count && request.Count == null) throw ServerException.Invalid("count", "required", "`count` is required with `cases` `count`.");
            List<FieldError> problems = new List<FieldError>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < request.Tests.Count; i++)
            {
                TestReference test = request.Tests[i];
                if (String.IsNullOrEmpty(test.SuiteId)) problems.Add(Problem(i, ".suiteId", "required", "The suite is required."));
                if (String.IsNullOrEmpty(test.Id)) problems.Add(Problem(i, ".id", "required", "The test is required."));
                if (!seen.Add(test.SuiteId + "\n" + test.Id)) problems.Add(Problem(i, "", "invalid", "The test " + test.Id + " is named twice."));
                if (action == TestActionEnum.PutBack && test.Undo == null) problems.Add(Problem(i, ".undo", "required", "What to put back is required."));
                if (action != TestActionEnum.Copy && action != TestActionEnum.PutBack && String.IsNullOrEmpty(test.TestHash)) problems.Add(Problem(i, ".testHash", "required", "The hash of the test as you read it is required."));
            }
            if (problems.Count > 0) throw TestService.Refused(problems);
            return TestDraft.ChangeAsync(_Catalog, caller, draft => RunAsync(draft, caller, request, action, token), token);
        }

        /// <summary>List the changed tests that ship with Waffle.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="query">Search and paging.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Changes by test id.</returns>
        public async Task<EnumerationResult<TestChange>> ListChangesAsync(Caller caller, EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(query, nameof(query));
            TestDraft draft = await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false);
            string suiteId = (await _Catalog.BuiltInSuiteAsync(token).ConfigureAwait(false))?.Id ?? "";
            List<TestChange> ret = new List<TestChange>();
            foreach (StoredTestChange change in draft.Layer.Changes.Values.OrderBy(c => c.TestId, StringComparer.Ordinal))
            {
                TestSpot? spot = await draft.FindBuiltInAsync(change.TestId, false, token).ConfigureAwait(false);
                if (spot != null)
                {
                    ret.Add(TestService.ChangeOf(spot));
                    continue;
                }
                // An update of Waffle removed the test.
                JsonObject json = (JsonObject)JsonNode.Parse(change.Template!)!;
                TestChange gone = TestService.ChangeOf(change, json, json, suiteId, 0);
                gone.Problems.Add(TestService.Problem(TestProblems.Other, draft.Layer.Problems.GetValueOrDefault(change.TestId) ?? "Waffle has no such test any more."));
                ret.Add(gone);
            }
            return CatalogService.Page(ret, query, c => c.TestId);
        }

        /// <summary>Count the changed tests that ship with Waffle.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Numbers.</returns>
        public async Task<TestChangesSummary> SummaryAsync(Caller caller, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            FactoryLayer layer = (await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false)).Layer;
            return new TestChangesSummary { ChangesHash = layer.Hash, ChangedTests = layer.Changes.Count, TestsOff = layer.Changes.Values.Count(IsOff), Valid = layer.Problems.Count < 1 };
        }

        /// <summary>Restore the original of one test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite that ships with Waffle.</param>
        /// <param name="testId">Test.</param>
        /// <param name="testHash">Hash of the test as the caller read it. Null is refused.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        public Task<TestBulkResponse> RestoreAsync(Caller caller, string suiteId, string testId, string? testHash, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                Suite suite = await _Catalog.ReadSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
                if (!suite.BuiltIn)
                {
                    await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                    throw ServerException.Invalid("testId", TestProblems.NotFactory, "Only tests that ship with Waffle have an original.");
                }
                await _Catalog.WriteTenantAsync(caller, token).ConfigureAwait(false);
                StoredTestChange? change = draft.Layer.Changes.GetValueOrDefault(testId);
                TestSpot? spot = await draft.FindBuiltInAsync(testId, false, token).ConfigureAwait(false);
                if (spot == null && change == null) throw ServerException.NotFound("test", testId);
                if (String.IsNullOrEmpty(testHash)) throw ServerException.Invalid("testHash", "required", "`testHash` is required. It is the hash of the test as you read it.");
                if (testHash != (change?.Hash ?? spot!.Hash)) throw TestDraft.Changed("testHash");
                TestBulkResult result = Restore(draft, suite.Id, testId, change);
                await draft.SaveAsync(token).ConfigureAwait(false);
                result.TestHash = await HashAsync(draft, testId, token).ConfigureAwait(false);
                return new TestBulkResponse { Results = new List<TestBulkResult> { result } };
            }, token);
        }

        /// <summary>Restore the originals of all tests that ship with Waffle.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="changesHash">Hash of all changes as the caller read it. Null is refused.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One result for each changed test.</returns>
        public Task<TestBulkResponse> RestoreAllAsync(Caller caller, string? changesHash, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            if (String.IsNullOrEmpty(changesHash)) throw ServerException.Invalid("changesHash", "required", "`changesHash` is required. It is the hash of all changes as you read it.");
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                await _Catalog.WriteTenantAsync(caller, token).ConfigureAwait(false);
                if (draft.Layer.Hash != changesHash) throw TestDraft.Changed("changesHash");
                string suiteId = (await _Catalog.BuiltInSuiteAsync(token).ConfigureAwait(false))?.Id ?? "";
                List<TestBulkResult> results = draft.Layer.Changes.Values.OrderBy(c => c.TestId, StringComparer.Ordinal).Select(c => Restore(draft, suiteId, c.TestId, c)).ToList();
                await draft.SaveAsync(token).ConfigureAwait(false);
                foreach (TestBulkResult result in results) result.TestHash = await HashAsync(draft, result.Id, token).ConfigureAwait(false);
                return new TestBulkResponse { Results = results };
            }, token);
        }

        private static bool IsOff(StoredTestChange change)
        {
            return !TestJson.Is(JsonNode.Parse(change.Template!), "enabled", true);
        }

        private static FieldError Problem(int index, string field, string code, string message)
        {
            return new FieldError { Field = "tests[" + index.ToString(CultureInfo.InvariantCulture) + "]" + field, Code = code, Message = message };
        }

        private static async Task<string?> HashAsync(TestDraft draft, string testId, CancellationToken token)
        {
            return (await draft.FindBuiltInAsync(testId, false, token).ConfigureAwait(false))?.Hash;
        }

        private static TestBulkResult Restore(TestDraft draft, string suiteId, string testId, StoredTestChange? change)
        {
            TestBulkResult ret = new TestBulkResult { SuiteId = suiteId, Id = testId, Changed = change != null };
            if (change == null) return ret;
            ret.Undo = draft.Undo("change", "", JsonNode.Parse(change.Template!)!);
            draft.Restore(testId);
            return ret;
        }

        private async Task<TestBulkResponse> RunAsync(TestDraft draft, Caller caller, TestBulkRequest request, TestActionEnum action, CancellationToken token)
        {
            List<TestBulkResult> results = new List<TestBulkResult>();
            List<FieldError> problems = new List<FieldError>();
            HashSet<string> shipped = (await _Catalog.Factory.DocumentsAsync(token).ConfigureAwait(false)).SelectMany(d => d.Tests).Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            HashSet<string> taken = new HashSet<string>(shipped, StringComparer.OrdinalIgnoreCase);
            if (action == TestActionEnum.Copy)
            {
                foreach (Suite suite in await _Catalog.OwnSuitesAsync(caller.Scope, token).ConfigureAwait(false)) taken.UnionWith((await _Catalog.TemplatesAsync(suite, token).ConfigureAwait(false)).Select(t => t.Id));
            }
            if (action == TestActionEnum.Copy || action == TestActionEnum.Move) await draft.ContentAsync(request.TargetSuiteId!, token).ConfigureAwait(false);
            for (int i = 0; i < request.Tests!.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                TestReference test = request.Tests[i];
                TestBulkResult result = new TestBulkResult { SuiteId = test.SuiteId!, Id = test.Id! };
                results.Add(result);
                try
                {
                    if (action == TestActionEnum.PutBack) await PutBackAsync(draft, test, result, shipped, token).ConfigureAwait(false);
                    else await ActAsync(draft, request, action, test, result, taken, shipped, token).ConfigureAwait(false);
                }
                catch (ServerException e)
                {
                    string code = e.Code == ErrorCodes.NotFound ? "notFound" : e.Fields.FirstOrDefault()?.Code ?? "invalid";
                    FieldError problem = Problem(i, code == "changed" ? ".testHash" : "", code, e.Message);
                    foreach (KeyValuePair<string, string> parameter in e.Fields.FirstOrDefault()?.Parameters ?? new Dictionary<string, string>()) problem.Parameters[parameter.Key] = parameter.Value;
                    problems.Add(problem);
                }
            }
            if (problems.Any(p => p.Code == "changed"))
            {
                ServerException conflict = new ServerException(ErrorCodes.Conflict, problems.First(p => p.Code == "changed").Message);
                conflict.Fields.AddRange(problems);
                throw conflict;
            }
            if (problems.Count > 0) throw TestService.Refused(problems);
            await draft.SaveAsync(token).ConfigureAwait(false);
            foreach (TestBulkResult result in results)
            {
                if (result.NewId == null && action == TestActionEnum.Delete) continue;
                result.TestHash = (await draft.FindAsync(result.NewSuiteId ?? result.SuiteId, result.NewId ?? result.Id, token).ConfigureAwait(false)).Hash;
            }
            return new TestBulkResponse { Results = results };
        }

        private async Task ActAsync(TestDraft draft, TestBulkRequest request, TestActionEnum action, TestReference test, TestBulkResult result, HashSet<string> taken, HashSet<string> shipped, CancellationToken token)
        {
            TestSpot spot = await draft.FindAsync(test.SuiteId!, test.Id!, token).ConfigureAwait(false);
            if (action != TestActionEnum.Copy || !String.IsNullOrEmpty(test.TestHash)) TestDraft.Demand(spot, test.TestHash);
            if (spot.BuiltIn && (action == TestActionEnum.Delete || action == TestActionEnum.Move)) throw ServerException.Invalid("tests", TestProblems.NotOwn, "Only own tests can be deleted or moved. " + spot.Original.Id + " ships with Waffle.");
            string target = request.TargetSuiteId ?? "";
            switch (action)
            {
                case TestActionEnum.Enable:
                case TestActionEnum.Disable:
                    JsonObject json = spot.Json();
                    TestJson.Enable(json, action == TestActionEnum.Enable);
                    result.Changed = draft.Put(spot, json);
                    return;
                case TestActionEnum.Delete:
                    result.Undo = Kept(draft, spot);
                    draft.Remove(spot);
                    result.Changed = true;
                    return;
                case TestActionEnum.Restore:
                    if (!spot.BuiltIn) throw ServerException.Invalid("tests", TestProblems.NotFactory, "Only tests that ship with Waffle have an original.");
                    TestBulkResult restored = Restore(draft, spot.Suite.Id, spot.Original.Id, spot.Change);
                    result.Changed = restored.Changed;
                    result.Undo = restored.Undo;
                    return;
                case TestActionEnum.Move:
                    result.NewSuiteId = target;
                    result.NewId = spot.Original.Id;
                    if (target == spot.Suite.Id) return;
                    TestDefinition moved = TestText.Read(spot.Test.Json, spot.Document.Dimension, out string? _);
                    bool files = moved.Tools?.Fixture != null || moved.Sessions?.Any(s => s.Tools?.Fixture != null) == true || moved.Cases?.Any(c => c.Tools?.Fixture != null || c.Sessions?.Any(s => s.Tools?.Fixture != null) == true) == true;
                    if (files && !TestService.Inline(moved, spot.Place)) throw ServerException.Invalid("tests", "tooLong", "With the files of its fixture the test " + spot.Original.Id + " is too large.");
                    JsonObject text = files ? TestText.Write(moved, spot.Original.Id, spot.Test.Json) : spot.Json();
                    draft.Remove(spot);
                    result.NewId = await AddAsync(draft, target, spot.Document.Dimension, spot.Original.Id, text, shipped, true, token).ConfigureAwait(false);
                    result.Changed = true;
                    return;
                default:
                    TestCopyResponse copy = new TestCopyResponse { TemplateId = spot.Original.Id, Seed = request.Seed ?? 1, Variant = 0 };
                    TestCopyCasesEnum cases = request.Cases ?? TestCopyCasesEnum.All;
                    await _Tests.CopyAsync(draft, spot, cases, request.Count ?? 1, null, copy, token).ConfigureAwait(false);
                    if (copy.Definition == null) throw Uncopied(spot, copy);
                    string id = NewIds.Free(spot.Original.Id, "", taken.Contains);
                    taken.Add(id);
                    await draft.AddAsync(target, copy.Definition.Dimension, TestText.Write(copy.Definition, id), true, token).ConfigureAwait(false);
                    result.NewSuiteId = target;
                    result.NewId = id;
                    result.Changed = true;
                    return;
            }
        }

        private static ServerException Uncopied(TestSpot spot, TestCopyResponse copy)
        {
            string text = "The test " + spot.Original.Id + " cannot be copied";
            if (copy.CopyBlock == TestCopyBlocks.NoCase) return ServerException.Invalid("tests", "invalid", text + ", because it makes no case.");
            if (copy.CopyBlock != TestCopyBlocks.TooLarge) return ServerException.Invalid("tests", "invalid", text + ", because its text cannot be read.");
            string count = (copy.FittingCases ?? 0).ToString(CultureInfo.InvariantCulture);
            return ServerException.Invalid("tests", "tooLong", text + ", because it would be too large. " + count + " cases fit.", "count", count);
        }

        // The way back of a deletion. A text that cannot be read has none.
        private static JsonElement? Kept(TestDraft draft, TestSpot spot)
        {
            return spot.Test.Json.ValueKind == JsonValueKind.Object ? draft.Undo("test", spot.Document.Dimension, TestText.Plain(spot.Test.Json)) : null;
        }

        // Keeps the id unless a test of the suite or one that ships with Waffle has it.
        private static async Task<string> AddAsync(TestDraft draft, string suiteId, string dimension, string id, JsonObject test, HashSet<string> shipped, bool mustStayValid, CancellationToken token)
        {
            SuiteContent content = await draft.ContentAsync(suiteId, token).ConfigureAwait(false);
            HashSet<string> taken = content.Documents.SelectMany(d => d.Tests).Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string ret = NewIds.Free(id, "", i => taken.Contains(i) || shipped.Contains(i));
            JsonObject text = (JsonObject)test.DeepClone();
            text["id"] = ret;
            await draft.AddAsync(suiteId, dimension, text, mustStayValid, token).ConfigureAwait(false);
            return ret;
        }

        // The text comes from outside, so nothing in it is trusted.
        private static async Task PutBackAsync(TestDraft draft, TestReference test, TestBulkResult result, HashSet<string> shipped, CancellationToken token)
        {
            JsonElement undo = test.Undo!.Value;
            JsonElement text = default;
            bool change = undo.ValueKind == JsonValueKind.Object && undo.TryGetProperty("change", out text);
            if (undo.ValueKind != JsonValueKind.Object || !change && !undo.TryGetProperty("test", out text) || text.ValueKind != JsonValueKind.Object) throw ServerException.Invalid("undo", "invalid", "`undo` is not from the answer of a deletion or a restore.");
            string? id = TestText.Plain(text, "id");
            if (id != test.Id) throw ServerException.Invalid("undo", "invalid", "`undo` belongs to another test.");
            if (text.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Any(g => g.Count() > 1)) throw ServerException.Invalid("undo", "invalid", "`undo` has a field twice.");
            string dimension = TestText.Plain(undo, "dimension") ?? "";
            TestDefinition read = TestText.Read(text, dimension, out string? error);
            JsonObject json = TestText.Plain(text);
            if (change)
            {
                if (error != null) throw ServerException.Invalid("undo", "invalid", "`undo` cannot be read: " + error);
                TestSpot spot = await draft.FindAsync(test.SuiteId!, test.Id!, token).ConfigureAwait(false);
                if (!spot.BuiltIn) throw ServerException.Invalid("tests", TestProblems.NotFactory, "Only tests that ship with Waffle have an original.");
                // Somebody changed it since it was restored.
                if (spot.Change != null) throw TestDraft.Changed("testHash");
                if (read.Cases?.Count > TestLimits.MaxCases) throw ServerException.Invalid("undo", "tooLong", "A test may have at most " + TestLimits.MaxCases + " written cases.");
                JsonObject original = spot.Json();
                JsonObject changed = (JsonObject)original.DeepClone();
                // Only what can be changed comes from the request, never the common text.
                foreach (string name in TestJson.Parts.Where(p => p != "options"))
                {
                    changed.Remove(name);
                    if (json[name] != null) changed[name] = json[name]!.DeepClone();
                }
                List<TestOption> options = TestJson.Options(text, spot.Original.Json);
                foreach (TestOption option in options) changed["options"]![option.Name] = option.List ? new JsonArray(option.Values.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()) : JsonValue.Create(option.Values[0]);
                result.Changed = draft.Put(spot, changed);
                return;
            }
            // A test that could not be read before may come back as it was, as long as its size is that of a test.
            if (json.ToJsonString().Length > 2 * TemplateSize.MaxCharacters) throw ServerException.Invalid("undo", "tooLong", "The test is too large.");
            result.NewSuiteId = test.SuiteId;
            result.NewId = await AddAsync(draft, test.SuiteId!, dimension, test.Id!, json, shipped, false, token).ConfigureAwait(false);
            result.Changed = true;
        }
    }
}
