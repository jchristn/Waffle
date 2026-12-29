namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// The single cases of tests, and the settings of a test as a whole. Works for own tests and for those that ship with Waffle.
    /// </summary>
    public sealed class TestCaseService
    {
        private const int _Excerpt = 200;
        // The largest variant that a key can ask for. A run makes far fewer.
        private const int _MaxVariant = 999;
        private readonly CatalogService _Catalog;
        private readonly TestService _Tests;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        /// <param name="tests">Tests.</param>
        public TestCaseService(CatalogService catalog, TestService tests)
        {
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Tests = Require.NotNull(tests, nameof(tests));
        }

        /// <summary>List every case of a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="filter">Filter and paging.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases.</returns>
        public async Task<EnumerationResult<TestCaseInfo>> ListAsync(Caller caller, string suiteId, string testId, TestCaseFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(filter, nameof(filter));
            TestDraft draft = await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false);
            TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
            List<ListedCase> all = await draft.CasesAsync(spot, filter.Seed ?? 1, 0, token).ConfigureAwait(false);
            all = all.Where(c => (filter.Origin == null || OriginOf(c) == filter.Origin) && (filter.Enabled == null || IsOn(c) == filter.Enabled)).ToList();
            if (filter.Search != null) all = all.Where(c => Texts(c).Any(t => t.Contains(filter.Search, StringComparison.OrdinalIgnoreCase))).ToList();
            return EnumerationResult<TestCaseInfo>.FromList(all.Select(Info).ToList(), filter);
        }

        /// <summary>Read a case as a definition that can be changed.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="key">Key of the case.</param>
        /// <param name="seed">Seed of a generated case. Null for 1.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Case.</returns>
        public async Task<TestCaseDetail> ReadAsync(Caller caller, string suiteId, string testId, string key, int? seed, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(key, nameof(key));
            TestDraft draft = await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false);
            return await DetailAsync(draft, await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false), key, seed ?? 1, token).ConfigureAwait(false);
        }

        /// <summary>Add cases to a test, or write out generated ones.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="request">Cases.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What changed.</returns>
        public Task<TestCasesResponse> AddAsync(Caller caller, string suiteId, string testId, TestCaseRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(request, nameof(request));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                int given = (request.Cases == null ? 0 : 1) + (request.From == null ? 0 : 1) + (request.Count == null ? 0 : 1);
                if (given != 1) throw ServerException.Invalid("cases", given < 1 ? "required" : "invalid", "Give one of `cases`, `from` and `count`.");
                if (request.Cases?.Count < 1 || request.From?.Count < 1) throw ServerException.Invalid(request.Cases == null ? "from" : "cases", "required", "The list is empty.");
                TestDraft.Demand(spot, request.TestHash);
                JsonObject json = spot.Json();
                List<string> keys = request.Cases != null ? await PlaceAsync(draft, spot, json, request.Cases, token).ConfigureAwait(false) : await PinAsync(draft, spot, json, request, token).ConfigureAwait(false);
                return await StoreAsync(draft, spot, json, keys, new List<TestCasePlacement>(), request.Seed ?? 1, token).ConfigureAwait(false);
            }, token);
        }

        /// <summary>Change a case. A generated one becomes a written one that takes its place.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="key">Key of the case.</param>
        /// <param name="request">Definition.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Case.</returns>
        public Task<TestCaseDetail> UpdateAsync(Caller caller, string suiteId, string testId, string key, TestCaseUpdateRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(key, nameof(key));
            Require.NotNull(request, nameof(request));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                TestCaseDefinition definition = request.Definition ?? throw ServerException.Invalid("definition", "required", "`definition` is required.");
                TestDraft.Demand(spot, request.TestHash);
                JsonObject json = spot.Json();
                JsonArray cases = TestJson.Cases(json);
                int index = IndexOf(cases, key);
                string id;
                string? replaces = null;
                if (index >= 0)
                {
                    id = TestJson.Text(cases[index], "id")!;
                    replaces = TestJson.Text(cases[index], "replaces");
                }
                else
                {
                    if (await MadeAsync(draft, spot, json, key, 1, token).ConfigureAwait(false) == null) throw ServerException.NotFound("case", key);
                    id = TestCopier.NewId(key, Taken(cases));
                    replaces = key;
                }
                if (definition.Id != null && definition.Id != id) throw ServerException.Invalid("definition.id", "invalid", "The id of a case cannot change. It is " + id + ".");
                if (definition.Replaces != null && definition.Replaces != replaces) throw ServerException.Invalid("definition.replaces", "invalid", "The place of a case cannot change.");
                await DemandAsync(new List<TestCaseDefinition> { definition }, spot, i => "definition", token).ConfigureAwait(false);
                definition.Replaces = replaces;
                JsonObject written = TestText.Write(definition, id);
                if (index >= 0) cases[index] = written;
                else
                {
                    Full(cases, "definition");
                    cases.Add((JsonNode)written);
                    TestJson.LeaveOut(json, key, false);
                }
                await StoreAsync(draft, spot, json, new List<string>(), new List<TestCasePlacement>(), 1, token).ConfigureAwait(false);
                return await DetailAsync(draft, await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false), key, 1, token).ConfigureAwait(false);
            }, token);
        }

        /// <summary>Remove a case.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="key">Key of the case.</param>
        /// <param name="testHash">Hash of the test as the caller read it. Null is refused.</param>
        /// <param name="restore">Whether to bring back the generated case that a changed one took the place of.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What changed.</returns>
        public Task<TestCasesResponse> DeleteAsync(Caller caller, string suiteId, string testId, string key, string? testHash, bool restore, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(key, nameof(key));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                TestDraft.Demand(spot, testHash);
                JsonObject json = spot.Json();
                if (IndexOf(TestJson.Cases(json), key) < 0 && await MadeAsync(draft, spot, json, key, 1, token).ConfigureAwait(false) == null) throw ServerException.NotFound("case", key);
                List<TestCasePlacement> removed = new List<TestCasePlacement>();
                Act(json, key, restore ? TestCaseActionEnum.Restore : TestCaseActionEnum.Delete, removed);
                return await StoreAsync(draft, spot, json, new List<string> { key }, removed, 1, token).ConfigureAwait(false);
            }, token);
        }

        /// <summary>Do something with several cases.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="request">Keys and action.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What changed.</returns>
        public Task<TestCasesResponse> BulkAsync(Caller caller, string suiteId, string testId, TestCaseBulkRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(request, nameof(request));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                if (request.Keys == null || request.Keys.Count < 1) throw ServerException.Invalid("keys", "required", "`keys` is required.");
                TestCaseActionEnum action = request.Action ?? throw ServerException.Invalid("action", "required", "`action` is required.");
                TestDraft.Demand(spot, request.TestHash);
                JsonObject json = spot.Json();
                JsonArray cases = TestJson.Cases(json);
                Dictionary<string, CaseInstance> made = await MadeAsync(draft, spot, json, request.Keys, request.Seed ?? 1, token).ConfigureAwait(false);
                List<FieldError> problems = new List<FieldError>();
                for (int i = 0; i < request.Keys.Count; i++)
                {
                    string field = "keys[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                    if (request.Keys.IndexOf(request.Keys[i]) < i) problems.Add(Twice(field, request.Keys[i]));
                    else if (IndexOf(cases, request.Keys[i]) < 0 && !made.ContainsKey(request.Keys[i])) problems.Add(Unknown(field, request.Keys[i]));
                }
                if (problems.Count > 0) throw TestService.Refused(problems);
                List<TestCasePlacement> removed = new List<TestCasePlacement>();
                List<string> keys = new List<string>();
                foreach (string key in request.Keys)
                {
                    if (action == TestCaseActionEnum.Duplicate) keys.Add(Duplicate(cases, key, made.GetValueOrDefault(key)));
                    else if (Act(json, key, action, removed)) keys.Add(key);
                }
                return await StoreAsync(draft, spot, json, keys, removed, request.Seed ?? 1, token).ConfigureAwait(false);
            }, token);
        }

        /// <summary>Change the settings of a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="request">Settings.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public Task<TestDetail> ChangeAsync(Caller caller, string suiteId, string testId, TestChangeRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(request, nameof(request));
            return TestDraft.ChangeAsync(_Catalog, caller, async draft =>
            {
                TestSpot spot = await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false);
                TestDraft.Demand(spot, request.TestHash);
                JsonObject json = spot.Json();
                if (request.Enabled != null) TestJson.Enable(json, request.Enabled.Value);
                if (request.CasesOnly != null)
                {
                    if (request.CasesOnly.Value && !TestJson.Cases(json).Any(c => TestJson.Is(c, "enabled", true))) throw NoCaseLeft("casesOnly");
                    json["casesOnly"] = request.CasesOnly.Value;
                }
                if (request.Description != null && request.Description.Trim().Length > 0) json["description"] = request.Description.Trim();
                else if (request.Description != null) json.Remove("description");
                if (request.Options?.Count > 0) await OptionsAsync(draft, spot, json, request.Options, token).ConfigureAwait(false);
                if (draft.Put(spot, json)) await draft.SaveAsync(token).ConfigureAwait(false);
                return await _Tests.DetailAsync(draft, await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false), token).ConfigureAwait(false);
            }, token);
        }

        private static async Task<CaseInstance?> MadeAsync(TestDraft draft, TestSpot spot, JsonObject json, string key, int seed, CancellationToken token)
        {
            return (await MadeAsync(draft, spot, json, new List<string> { key }, seed, token).ConfigureAwait(false)).GetValueOrDefault(key);
        }

        // Generated cases by key, at least as many variants as the keys ask for.
        private static async Task<Dictionary<string, CaseInstance>> MadeAsync(TestDraft draft, TestSpot spot, JsonObject json, IEnumerable<string> keys, int seed, CancellationToken token)
        {
            int most = keys.Select(k => Math.Min(CaseKeys.Variant(k) ?? -1, _MaxVariant) + 1).DefaultIfEmpty(0).Max();
            Dictionary<string, CaseInstance> ret = new Dictionary<string, CaseInstance>(StringComparer.Ordinal);
            foreach (ListedCase c in await draft.MadeAsync(spot, json, seed, most, token).ConfigureAwait(false)) ret[c.Key] = c.Case;
            return ret;
        }

        private static int IndexOf(JsonArray cases, string key)
        {
            for (int i = 0; i < cases.Count; i++) if (TestJson.KeyOf(cases[i]) == key) return i;
            return -1;
        }

        private static Func<string, bool> Taken(JsonArray cases)
        {
            return id => cases.Any(c => String.Equals(TestJson.Text(c, "id"), id, StringComparison.OrdinalIgnoreCase));
        }

        private static void Full(JsonArray cases, string field)
        {
            if (cases.Count >= TestLimits.MaxCases) throw ServerException.Invalid(field, "tooLong", "A test may have at most " + TestLimits.MaxCases + " written cases.");
        }

        private static FieldError Unknown(string field, string key)
        {
            FieldError ret = new FieldError { Field = field, Code = TestProblems.CaseUnknown, Message = "The test makes no case " + key + "." };
            ret.Parameters["key"] = key;
            return ret;
        }

        private static FieldError Twice(string field, string key)
        {
            FieldError ret = new FieldError { Field = field, Code = TestProblems.CaseTwice, Message = "Another written case takes the place of " + key + ", or it is named twice." };
            ret.Parameters["key"] = key;
            return ret;
        }

        private static ServerException NoCaseLeft(string field)
        {
            return ServerException.Invalid(field, TestProblems.NoCaseLeft, "The test would have no case that is on. Turn the whole test off instead.");
        }

        // Whether anything is different afterwards.
        private static bool Act(JsonObject json, string key, TestCaseActionEnum action, List<TestCasePlacement> removed)
        {
            JsonArray cases = TestJson.Cases(json);
            int index = IndexOf(cases, key);
            bool changed = index >= 0 && TestJson.Text(cases[index], "replaces") != null;
            bool leftOut = TestJson.Without(json).Contains(key);
            if (index >= 0 && (action == TestCaseActionEnum.Enable || action == TestCaseActionEnum.Disable))
            {
                bool on = action == TestCaseActionEnum.Enable;
                if (TestJson.Is(cases[index], "enabled", true) == on) return false;
                TestJson.Enable(cases[index], on);
                return true;
            }
            if (index >= 0)
            {
                // A case of one's own has no original to go back to.
                if (action == TestCaseActionEnum.Restore && !changed) return false;
                // The place before the action, so that all of them can go back at once.
                int place = index;
                foreach (int gone in removed.Select(r => r.Position ?? 0).Order()) if (gone <= place) place++;
                removed.Add(new TestCasePlacement { Position = place, Definition = TestText.ReadCase(cases[index]!) });
                cases.RemoveAt(index);
                if (action == TestCaseActionEnum.Delete && changed) TestJson.LeaveOut(json, key, true);
                return true;
            }
            bool leave = action == TestCaseActionEnum.Disable || action == TestCaseActionEnum.Delete;
            if (leave == leftOut) return false;
            TestJson.LeaveOut(json, key, leave);
            return true;
        }

        private static string Duplicate(JsonArray cases, string key, CaseInstance? made)
        {
            Full(cases, "keys");
            int index = IndexOf(cases, key);
            JsonObject copy;
            string id = TestCopier.NewId(index < 0 ? key : TestJson.Text(cases[index], "id")!, Taken(cases));
            if (index >= 0) copy = (JsonObject)cases[index]!.DeepClone();
            else copy = TestText.Write(Pinned(made!, id, null, "keys"), id);
            copy["id"] = id;
            copy.Remove("replaces");
            copy.Remove("enabled");
            cases.Insert(index < 0 ? cases.Count : index + 1, copy);
            return CaseKeys.OwnPrefix + id;
        }

        private static TestCaseDefinition Pinned(CaseInstance c, string id, string? replaces, string field)
        {
            try
            {
                return TestCopier.Case(c, id, replaces);
            }
            catch (FieldException e)
            {
                throw ServerException.Invalid(field, "tooLong", "The case " + c.CaseId + " is too large to be written out: " + e.Message);
            }
        }

        private async Task DemandAsync(List<TestCaseDefinition> cases, TestSpot spot, Func<int, string> field, CancellationToken token)
        {
            List<FieldError> problems = new List<FieldError>();
            TestDefinition test = TestText.Read(spot.Original.Json, spot.Document.Dimension, out string? _);
            for (int i = 0; i < cases.Count && problems.Count < 100; i++)
            {
                TestCheckResponse tried = new TestCheckResponse { Seed = 1 };
                await _Tests.TryCaseAsync(cases[i], test, spot.Place, field(i), null, 0, tried, token).ConfigureAwait(false);
                problems.AddRange(tried.Problems);
            }
            if (problems.Count > 0) throw TestService.Refused(problems.Take(100).ToList());
        }

        // Adds cases from a request.
        private async Task<List<string>> PlaceAsync(TestDraft draft, TestSpot spot, JsonObject json, List<TestCasePlacement> placements, CancellationToken token)
        {
            JsonArray cases = TestJson.Cases(json);
            if (cases.Count + placements.Count > TestLimits.MaxCases) throw ServerException.Invalid("cases", "tooLong", "A test may have at most " + TestLimits.MaxCases + " written cases.");
            List<string> wanted = placements.Where(p => p.Definition.Replaces != null).Select(p => p.Definition.Replaces!).ToList();
            Dictionary<string, CaseInstance> made = wanted.Count < 1 ? new Dictionary<string, CaseInstance>() : await MadeAsync(draft, spot, json, wanted, 1, token).ConfigureAwait(false);
            List<FieldError> problems = new List<FieldError>();
            List<string> keys = new List<string>();
            for (int i = 0; i < placements.Count; i++)
            {
                string? replaces = placements[i].Definition.Replaces;
                string field = "cases[" + i.ToString(CultureInfo.InvariantCulture) + "].definition.replaces";
                if (replaces == null) continue;
                if (IndexOf(cases, replaces) >= 0 || wanted.Count(w => w == replaces) > 1) problems.Add(Twice(field, replaces));
                else if (!made.ContainsKey(replaces)) problems.Add(Unknown(field, replaces));
            }
            if (problems.Count > 0) throw TestService.Refused(problems);
            await DemandAsync(placements.Select(p => p.Definition).ToList(), spot, i => "cases[" + i.ToString(CultureInfo.InvariantCulture) + "].definition", token).ConfigureAwait(false);
            foreach (TestCasePlacement placement in placements.OrderBy(p => p.Position ?? Int32.MaxValue))
            {
                TestCaseDefinition own = placement.Definition;
                Func<string, bool> taken = Taken(cases);
                string id = CaseKeys.IsId(own.Id) && !taken(own.Id!) ? own.Id! : TestCopier.NewId(own.Id ?? own.Name ?? "case", taken);
                cases.Insert(Math.Min(placement.Position ?? cases.Count, cases.Count), (JsonNode)TestText.Write(own, id));
                if (own.Replaces != null) TestJson.LeaveOut(json, own.Replaces, false);
                keys.Add(own.Replaces ?? CaseKeys.OwnPrefix + id);
            }
            return keys;
        }

        // Writes out generated cases.
        private static async Task<List<string>> PinAsync(TestDraft draft, TestSpot spot, JsonObject json, TestCaseRequest request, CancellationToken token)
        {
            JsonArray cases = TestJson.Cases(json);
            int seed = request.Seed ?? 1;
            Dictionary<string, CaseInstance> made;
            List<string> keys = request.From ?? new List<string>();
            if (request.From != null)
            {
                made = await MadeAsync(draft, spot, json, keys, seed, token).ConfigureAwait(false);
                List<FieldError> problems = new List<FieldError>();
                for (int i = 0; i < keys.Count; i++)
                {
                    string field = "from[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                    if (IndexOf(cases, keys[i]) >= 0 || keys.IndexOf(keys[i]) < i) problems.Add(Twice(field, keys[i]));
                    else if (!made.ContainsKey(keys[i])) problems.Add(Unknown(field, keys[i]));
                }
                if (problems.Count > 0) throw TestService.Refused(problems);
            }
            else
            {
                List<string> without = TestJson.Without(json);
                List<ListedCase> all = await draft.MadeAsync(spot, json, seed, request.Count!.Value + cases.Count + without.Count, token).ConfigureAwait(false);
                made = all.ToDictionary(c => c.Key, c => c.Case, StringComparer.Ordinal);
                keys = all.Select(c => c.Key).Where(k => IndexOf(cases, k) < 0 && !without.Contains(k)).Take(request.Count.Value).ToList();
                if (keys.Count < 1) throw ServerException.Invalid("count", "outOfRange", "Every case that the test makes is written out already.");
            }
            if (cases.Count + keys.Count > TestLimits.MaxCases) throw ServerException.Invalid(request.From == null ? "count" : "from", "tooLong", "A test may have at most " + TestLimits.MaxCases + " written cases.");
            foreach (string key in keys)
            {
                string id = TestCopier.NewId(key, Taken(cases));
                cases.Add((JsonNode)TestText.Write(Pinned(made[key], id, key, request.From == null ? "count" : "from"), id));
                TestJson.LeaveOut(json, key, false);
            }
            return keys;
        }

        private async Task OptionsAsync(TestDraft draft, TestSpot spot, JsonObject json, List<TestOptionValue> values, CancellationToken token)
        {
            List<TestOption> known = TestJson.Options(spot.Test.Json, spot.Original.Json);
            JsonObject options = json["options"] as JsonObject ?? new JsonObject();
            json["options"] = options;
            for (int i = 0; i < values.Count; i++)
            {
                string field = "options[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                TestOption option = known.FirstOrDefault(o => o.Name == values[i].Name) ?? throw ServerException.Invalid(field + ".name", TestProblems.OptionUnknown, "The generator has no option " + values[i].Name + ".", "name", values[i].Name);
                if (values.FindIndex(v => v.Name == values[i].Name) < i) throw ServerException.Invalid(field + ".name", "invalid", "The option " + option.Name + " is given twice.");
                if (values[i].Values.Count < 1) throw ServerException.Invalid(field + ".values", "required", "The option " + option.Name + " needs a number.");
                if (!option.List && values[i].Values.Count > 1) throw ServerException.Invalid(field + ".values", "invalid", "The option " + option.Name + " takes one number.");
                options[option.Name] = option.List ? new JsonArray(values[i].Values.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()) : JsonValue.Create(values[i].Values[0]);
            }
            List<string> errors = new List<string>();
            // Only the generator can say which numbers work, so its cases and their correct answers are tried.
            bool done = await _Catalog.LimitedAsync(async limit =>
            {
                try
                {
                    LoadedSuites loaded = await draft.LoadAsync(spot, TestJson.Bare(json), limit).ConfigureAwait(false);
                    foreach (int seed in new int[] { 1, 1234 })
                    {
                        limit.ThrowIfCancellationRequested();
                        List<CaseInstance> cases = _Catalog.Evaluator.ListCases(loaded, spot.Original.Id, 6, seed, Int32.MaxValue).Select(c => c.Case).ToList();
                        if (cases.Count < 1) errors.Add("The generator makes no case with these numbers.");
                        errors.AddRange(await _Catalog.Evaluator.SelfTestAsync(cases, loaded.Phrases, limit).ConfigureAwait(false));
                    }
                }
                catch (WaffleException e)
                {
                    errors.Add(e.Message);
                }
            }, token).ConfigureAwait(false);
            if (!done) throw ServerException.Invalid("options", TestProblems.TimedOut, "The trial took longer than " + CatalogService.ValidationSeconds + " seconds.", "seconds", CatalogService.ValidationSeconds.ToString(CultureInfo.InvariantCulture));
            if (errors.Count < 1) return;
            FieldError problem = TestService.Problem(TestProblems.Other, errors[0]);
            problem.Field = "options";
            throw TestService.Refused(new List<FieldError> { problem });
        }

        private async Task<TestCasesResponse> StoreAsync(TestDraft draft, TestSpot spot, JsonObject json, List<string> keys, List<TestCasePlacement> removed, int seed, CancellationToken token)
        {
            await SomeCaseAsync(draft, spot, json, token).ConfigureAwait(false);
            if (draft.Put(spot, json)) await draft.SaveAsync(token).ConfigureAwait(false);
            TestSpot now = await draft.FindAsync(spot.Suite.Id, spot.Original.Id, token).ConfigureAwait(false);
            List<ListedCase> all = keys.Count < 1 ? new List<ListedCase>() : await draft.CasesAsync(now, seed, 0, token).ConfigureAwait(false);
            return new TestCasesResponse { TestHash = now.Hash, SuiteHash = now.Suite.Hash, Cases = all.Where(c => keys.Contains(c.Key)).Select(Info).ToList(), Removed = removed };
        }

        // A test that is on must have a case. The size is checked here too, because every change of cases passes here.
        private async Task SomeCaseAsync(TestDraft draft, TestSpot spot, JsonObject json, CancellationToken token)
        {
            JsonObject clean = (JsonObject)json.DeepClone();
            TestJson.Tidy(clean);
            bool written = TestJson.Cases(json).Any(c => TestJson.Is(c, "enabled", true));
            if (TestJson.Is(json, "casesOnly", false))
            {
                if (!written) throw NoCaseLeft("casesOnly");
            }
            else if (TestJson.Without(json).Count > 0 || !written)
            {
                HashSet<string> gone = new HashSet<string>(StringComparer.Ordinal);
                List<string> without = TestJson.Without(json);
                List<ListedCase> made = await draft.MadeAsync(spot, json, 1, 0, token).ConfigureAwait(false);
                foreach (ListedCase c in made.Where(c => without.Contains(c.Key))) gone.Add(TestCopier.Content(c.Case));
                // In a test in which nothing varies, the next variant would bring the same case back.
                bool some = made.Any(c => !gone.Contains(TestCopier.Content(c.Case)) && IndexOf(TestJson.Cases(json), c.Key) < 0);
                if (!some && !written) throw NoCaseLeft("casesOnly");
                if (!some && gone.Count > 0) json["casesOnly"] = true;
            }
            List<string> errors = new List<string>();
            LoadedSuites read = TestChecker.Parse(clean, spot.Document.Dimension, spot.Place, errors);
            if (read.Suites.Count < 1) throw TestDraft.Refused(String.Join(" ", errors));
            List<string> large = TemplateSize.Check(read.Suites[0].Suite.Templates[0]);
            if (large.Count > 0) throw ServerException.Invalid(TestInspector.Root, "tooLong", "The test is too large: " + large[0]);
        }

        private static TestCaseOriginEnum OriginOf(ListedCase c)
        {
            return c.OwnId == null ? TestCaseOriginEnum.Generated : CaseKeys.IsOwn(c.Key) ? TestCaseOriginEnum.Own : TestCaseOriginEnum.Changed;
        }

        private static bool IsOn(ListedCase c)
        {
            return c.Enabled && !c.LeftOut;
        }

        private static IEnumerable<string> Texts(ListedCase c)
        {
            return new string[] { c.Key, c.Case.Name ?? "" }.Concat(c.Case.Sessions.SelectMany(s => s.Turns).SelectMany(t => new string[] { t.User, t.Reference.Text }));
        }

        private static string Excerpt(string text)
        {
            if (text.Length <= _Excerpt) return text;
            return text.Substring(0, Char.IsHighSurrogate(text[_Excerpt - 1]) ? _Excerpt - 1 : _Excerpt);
        }

        private static TestCaseInfo Info(ListedCase c)
        {
            TurnScript? last = c.Case.Sessions.SelectMany(s => s.Turns).LastOrDefault();
            return new TestCaseInfo
            {
                Key = c.Key, CaseId = c.Case.CaseId, Name = c.Case.Name, Variant = CaseKeys.IsOwn(c.Key) ? null : CaseKeys.Variant(c.Key), Origin = OriginOf(c), Enabled = IsOn(c), Kind = ServerJson.EnumText(c.Case.Kind),
                Message = Excerpt(last?.User ?? ""), Reference = String.IsNullOrEmpty(last?.Reference.Text) ? null : Excerpt(last.Reference.Text), Checks = c.Case.Graders.Sum(g => Math.Max(1, g.Checks.Count)),
                Conversations = c.Case.Sessions.Count, Messages = c.Case.Sessions.Sum(s => s.Turns.Count)
            };
        }

        private static async Task<TestCaseDetail> DetailAsync(TestDraft draft, TestSpot spot, string key, int seed, CancellationToken token)
        {
            int most = Math.Min(CaseKeys.Variant(key) ?? -1, _MaxVariant) + 1;
            ListedCase found = (await draft.CasesAsync(spot, seed, most, token).ConfigureAwait(false)).FirstOrDefault(c => c.Key == key) ?? throw ServerException.NotFound("case", key);
            TestCaseOriginEnum origin = OriginOf(found);
            JsonObject json = spot.Json();
            TestCaseDetail ret = new TestCaseDetail
            {
                TestId = spot.Original.Id, SuiteId = spot.Suite.Id, TestHash = spot.Hash, Key = key, CaseId = found.Case.CaseId, Seed = seed, Origin = origin, Enabled = IsOn(found),
                Dimension = spot.Document.Dimension, SubDimension = found.Case.SubDimension, Editable = true
            };
            if (origin == TestCaseOriginEnum.Generated)
            {
                try
                {
                    ret.Definition = TestCopier.Case(found.Case, "case", null);
                    ret.Definition.Id = null;
                }
                catch (FieldException)
                {
                    ret.Editable = false;
                    ret.EditBlock = TestCopyBlocks.TooLarge;
                }
            }
            else
            {
                JsonArray cases = TestJson.Cases(json);
                ret.Definition = TestText.ReadCase(cases[IndexOf(cases, key)]!);
            }
            if (origin == TestCaseOriginEnum.Changed)
            {
                try
                {
                    CaseInstance? original = await MadeAsync(draft, spot, json, key, seed, token).ConfigureAwait(false);
                    if (original != null) ret.Original = TestCopier.Case(original, "case", null);
                    if (ret.Original != null) ret.Original.Id = null;
                }
                catch (Exception e) when (e is FieldException || e is ServerException)
                {
                    // The test does not make it any more, or it is too large to show.
                    ret.Original = null;
                }
            }
            ret.Patterns = PatternExplainer.Explain(found.Case);
            return ret;
        }
    }
}
