namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Suites;

    /// <summary>
    /// Changes of tests that are stored together or not at all. Reads see what was changed before.
    /// </summary>
    internal sealed class TestDraft
    {
        // Characters of deleted text in one answer. The way back is a request, and requests have a limit.
        private const long _MaxUndo = 3000000;
        private readonly CatalogService _Catalog;
        private readonly Caller _Caller;
        private readonly string _TenantId;
        private readonly Dictionary<string, SuiteContent> _Read = new Dictionary<string, SuiteContent>(StringComparer.Ordinal);
        private readonly Dictionary<string, SuiteContent> _Now = new Dictionary<string, SuiteContent>(StringComparer.Ordinal);
        private readonly Dictionary<string, StoredTestChange?> _Changed = new Dictionary<string, StoredTestChange?>(StringComparer.Ordinal);
        private readonly HashSet<string> _Receivers = new HashSet<string>(StringComparer.Ordinal);
        private Suite? _BuiltIn = null;
        private long _Undo = 0;
        private bool _Writes = false;

        /// <summary>
        /// The tests that ship with Waffle as they are stored, with the changes of the tenant.
        /// </summary>
        internal FactoryLayer Layer { get; }

        private TestDraft(CatalogService catalog, Caller caller, string tenantId, FactoryLayer layer)
        {
            _Catalog = catalog;
            _Caller = caller;
            _TenantId = tenantId;
            Layer = layer;
        }

        /// <summary>
        /// Start to read.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Draft.</returns>
        internal static async Task<TestDraft> ReadAsync(CatalogService catalog, Caller caller, CancellationToken token)
        {
            Require.NotNull(catalog, nameof(catalog));
            Require.NotNull(caller, nameof(caller));
            string tenantId = caller.Scope.TenantId ?? caller.Tenant.Id;
            return new TestDraft(catalog, caller, tenantId, await catalog.Factory.ReadAsync(tenantId, token).ConfigureAwait(false));
        }

        /// <summary>
        /// Do something that changes tests, again when somebody else stored another test of the same suite meanwhile.
        /// </summary>
        /// <typeparam name="T">Answer.</typeparam>
        /// <param name="catalog">Suites.</param>
        /// <param name="caller">Caller. The role is checked here.</param>
        /// <param name="work">The change. It compares the hashes of the tests and saves the draft.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Answer.</returns>
        internal static async Task<T> ChangeAsync<T>(CatalogService catalog, Caller caller, Func<TestDraft, Task<T>> work, CancellationToken token)
        {
            Require.NotNull(catalog, nameof(catalog));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(work, nameof(work));
            string tenantId = caller.Scope.TenantId ?? caller.Tenant.Id;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await work(new TestDraft(catalog, caller, tenantId, await catalog.Factory.ReadAsync(tenantId, token).ConfigureAwait(false)) { _Writes = true }).ConfigureAwait(false);
                }
                catch (ServerException e) when (attempt < 10 && e.Code == ErrorCodes.Conflict && e.Fields.Any(f => f.Field == "suiteHash"))
                {
                    // Read again. When it was this test that changed, its hash differs now.
                }
            }
        }

        /// <summary>
        /// The error for a test that is not the one the caller read.
        /// </summary>
        /// <param name="field">Field with the hash.</param>
        /// <returns>Error.</returns>
        internal static ServerException Changed(string field)
        {
            const string message = "The test changed since you read it. Read it again and repeat your change.";
            return new ServerException(ErrorCodes.Conflict, message).Field(Require.NotBlank(field, nameof(field)), "changed", message);
        }

        /// <summary>
        /// Find a test.
        /// </summary>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        /// <exception cref="ServerException"><c>notFound</c>: there is none.</exception>
        internal async Task<TestSpot> FindAsync(string suiteId, string testId, CancellationToken token)
        {
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            if (_BuiltIn == null || _BuiltIn.Id != suiteId)
            {
                if (!_Now.ContainsKey(suiteId))
                {
                    Suite suite = await _Catalog.ReadSuiteAsync(_Caller, suiteId, token).ConfigureAwait(false);
                    if (suite.BuiltIn) _BuiltIn = suite;
                }
                if (_BuiltIn == null || _BuiltIn.Id != suiteId)
                {
                    SuiteContent content = await ContentAsync(suiteId, token).ConfigureAwait(false);
                    SuiteText own = content.DocumentOf(testId) ?? throw ServerException.NotFound("test", testId);
                    return new TestSpot(content.Suite, own, own.Tests.First(t => t.Id == testId), content.Place(own.SuiteId.Length < 1 ? "suite" : own.SuiteId, own.Path, (await _Catalog.BuiltInAsync(token).ConfigureAwait(false)).Phrases));
                }
            }
            SuiteText document = (await _Catalog.Factory.DocumentsAsync(token).ConfigureAwait(false)).FirstOrDefault(d => d.Tests.Any(t => t.Id == testId)) ?? throw ServerException.NotFound("test", testId);
            // Own suites say whose they are. A change of a test that ships with Waffle needs a tenant.
            if (_Writes) await _Catalog.WriteTenantAsync(_Caller, token).ConfigureAwait(false);
            LoadedSuites loaded = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            LoadedSuite? original = loaded.Suites.FirstOrDefault(s => s.Suite.Id == document.SuiteId);
            TestPlace place = new TestPlace(document.SuiteId, document.Path, loaded.Phrases, original?.Fixtures ?? new Dictionary<string, string>());
            bool edited = _Changed.TryGetValue(testId, out StoredTestChange? change);
            if (!edited) Layer.Changes.TryGetValue(testId, out change);
            return new TestSpot(_BuiltIn, document, document.Tests.First(t => t.Id == testId), place, change, edited ? null : Layer.Problems.GetValueOrDefault(testId));
        }

        /// <summary>
        /// Find a test that ships with Waffle.
        /// </summary>
        /// <param name="testId">Test.</param>
        /// <param name="original">Whether to leave out the change of the tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test, or null.</returns>
        internal async Task<TestSpot?> FindBuiltInAsync(string testId, bool original, CancellationToken token)
        {
            Require.NotNull(testId, nameof(testId));
            Suite? suite = _BuiltIn ?? await _Catalog.BuiltInSuiteAsync(token).ConfigureAwait(false);
            if (suite == null || !(await _Catalog.Factory.DocumentsAsync(token).ConfigureAwait(false)).Any(d => d.Tests.Any(t => t.Id == testId))) return null;
            TestSpot ret = await FindAsync(suite.Id, testId, token).ConfigureAwait(false);
            return original ? new TestSpot(ret.Suite, ret.Document, ret.Original, ret.Place) : ret;
        }

        /// <summary>
        /// Files of an own suite with everything that was changed.
        /// </summary>
        /// <param name="suiteId">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Files.</returns>
        internal async Task<SuiteContent> ContentAsync(string suiteId, CancellationToken token)
        {
            Require.NotNull(suiteId, nameof(suiteId));
            if (_Now.TryGetValue(suiteId, out SuiteContent? known)) return known;
            Suite suite = await _Catalog.ReadSuiteAsync(_Caller, suiteId, token).ConfigureAwait(false);
            if (suite.BuiltIn) throw new ServerException(ErrorCodes.BuiltIn, "Built-in suites cannot be changed.");
            SuiteContent ret = await _Catalog.ContentAsync(_Caller.Scope, suite, token).ConfigureAwait(false);
            _Read[suiteId] = ret;
            _Now[suiteId] = ret;
            return ret;
        }

        /// <summary>
        /// Compare the hash of a request.
        /// </summary>
        /// <param name="spot">Test.</param>
        /// <param name="hash">Hash from the request.</param>
        internal static void Demand(TestSpot spot, string? hash)
        {
            Require.NotNull(spot, nameof(spot));
            if (String.IsNullOrEmpty(hash)) throw ServerException.Invalid("testHash", "required", "`testHash` is required. It is the hash of the test as you read it.");
            if (hash != spot.Hash) throw Changed("testHash");
        }

        /// <summary>
        /// Put another text in the place of a test.
        /// </summary>
        /// <param name="spot">Test as it is in this draft.</param>
        /// <param name="json">Its new text.</param>
        /// <returns>Whether that changed anything.</returns>
        internal bool Put(TestSpot spot, JsonObject json)
        {
            Require.NotNull(spot, nameof(spot));
            Require.NotNull(json, nameof(json));
            JsonObject clean = (JsonObject)json.DeepClone();
            TestJson.Tidy(clean);
            JsonObject old = spot.Json();
            TestJson.Tidy(old);
            if (JsonNode.DeepEquals(clean, old)) return false;
            if (!spot.BuiltIn)
            {
                _Now[spot.Suite.Id] = _Now[spot.Suite.Id].With(spot.Document.Path, spot.Document.Replace(spot.Test, clean));
                return true;
            }
            JsonObject original = TestText.Plain(spot.Original.Json);
            TestJson.Tidy(original);
            // What says the same as the original is no change.
            _Changed[spot.Original.Id] = JsonNode.DeepEquals(clean, original) ? null : ChangeOf(spot, clean);
            return true;
        }

        /// <summary>
        /// Take a test out of an own suite.
        /// </summary>
        /// <param name="spot">Test as it is in this draft.</param>
        internal void Remove(TestSpot spot)
        {
            Require.NotNull(spot, nameof(spot));
            if (spot.BuiltIn) throw new InvalidOperationException("A test that ships with Waffle cannot be deleted.");
            _Now[spot.Suite.Id] = _Now[spot.Suite.Id].With(spot.Document.Path, spot.Document.Tests.Count < 2 ? null : spot.Document.Remove(spot.Test));
        }

        /// <summary>
        /// Bring the original of a test back.
        /// </summary>
        /// <param name="testId">Test that ships with Waffle, or did before an update.</param>
        internal void Restore(string testId)
        {
            _Changed[Require.NotBlank(testId, nameof(testId))] = null;
        }

        /// <summary>
        /// Add a test to an own suite.
        /// </summary>
        /// <param name="suiteId">Suite.</param>
        /// <param name="dimension">Dimension of the test.</param>
        /// <param name="test">Text with its id.</param>
        /// <param name="mustStayValid">Whether to refuse it when it makes a valid suite invalid.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task AddAsync(string suiteId, string dimension, JsonObject test, bool mustStayValid, CancellationToken token)
        {
            Require.NotNull(dimension, nameof(dimension));
            Require.NotNull(test, nameof(test));
            SuiteContent content = await ContentAsync(suiteId, token).ConfigureAwait(false);
            string path = TestService.NewPath(content, dimension);
            SuiteText? document = content.Documents.FirstOrDefault(d => d.Path == path);
            _Now[suiteId] = content.With(path, document == null ? SuiteText.Create(TestService.NewSuiteId(content, dimension), String.IsNullOrWhiteSpace(dimension) ? "none" : dimension, test) : document.Append(test));
            if (mustStayValid) _Receivers.Add(suiteId);
        }

        /// <summary>
        /// Text of a test for the way back, unless the answer would be too large to send back.
        /// </summary>
        /// <param name="name">Name of the text in the answer.</param>
        /// <param name="dimension">Dimension of the test.</param>
        /// <param name="json">Text.</param>
        /// <returns>JSON, or null when it is too large.</returns>
        internal JsonElement? Undo(string name, string dimension, JsonNode json)
        {
            Require.NotBlank(name, nameof(name));
            Require.NotNull(json, nameof(json));
            JsonObject ret = new JsonObject { [name] = json.DeepClone(), ["dimension"] = dimension };
            _Undo += ret.ToJsonString().Length;
            return _Undo > _MaxUndo ? null : JsonSerializer.SerializeToElement(ret);
        }

        /// <summary>
        /// Read a test as the library sees it.
        /// </summary>
        /// <param name="spot">Test.</param>
        /// <param name="json">Its text, or null for the one it has.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suites with the test. An own one is alone in them.</returns>
        /// <exception cref="SuiteValidationException">It cannot be read, or a change of a test that ships with Waffle is not valid.</exception>
        internal async Task<LoadedSuites> LoadAsync(TestSpot spot, JsonObject? json, CancellationToken token)
        {
            Require.NotNull(spot, nameof(spot));
            if (!spot.BuiltIn)
            {
                List<string> errors = new List<string>();
                LoadedSuites ret = TestChecker.Parse(json ?? spot.Json(), spot.Document.Dimension, spot.Place, errors);
                return ret.Suites.Count < 1 ? throw new SuiteValidationException(String.Join(" ", errors)) : ret;
            }
            if (json == null && spot.Change == null) return await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            if (json == null && ReferenceEquals(spot.Change, Layer.Changes.GetValueOrDefault(spot.Original.Id)))
                return spot.Problem == null ? Layer.Loaded : throw new SuiteValidationException(spot.Problem);
            JsonObject text = json == null ? spot.Json() : (JsonObject)json.DeepClone();
            TestJson.Tidy(text);
            JsonObject original = TestText.Plain(spot.Original.Json);
            TestJson.Tidy(original);
            if (JsonNode.DeepEquals(text, original)) return await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            FactoryLayer layer = await _Catalog.Factory.BuildAsync(new List<StoredTestChange> { ChangeOf(spot, text) }, token).ConfigureAwait(false);
            return layer.Problems.Count < 1 ? layer.Loaded : throw new SuiteValidationException(layer.Problems.Values.First());
        }

        /// <summary>
        /// Cases of a run with default settings that come from a test.
        /// </summary>
        /// <param name="spot">Test.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number, 0 for a test that is off or makes none.</returns>
        internal async Task<int> CountAsync(TestSpot spot, int seed, CancellationToken token)
        {
            Require.NotNull(spot, nameof(spot));
            if (spot.Problem != null || spot.Test.Error != null || spot.Test.Definition.Enabled == false) return 0;
            return (await PlanAsync(spot, spot.Json(), seed, token).ConfigureAwait(false))?.Cases ?? 0;
        }

        /// <summary>
        /// Every case of a test, those that are off included.
        /// </summary>
        /// <param name="spot">Test.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="variants">Look at least at this many variants, 0 to 10000.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases. None for a test that cannot be read.</returns>
        internal async Task<List<ListedCase>> CasesAsync(TestSpot spot, int seed, int variants, CancellationToken token)
        {
            Require.NotNull(spot, nameof(spot));
            Require.Range(variants, 0, 10000, nameof(variants));
            if (spot.Problem != null || spot.Test.Error != null) return new List<ListedCase>();
            JsonObject json = spot.Json();
            try
            {
                return await CasesAsync(spot, null, json, seed, variants, token).ConfigureAwait(false);
            }
            catch (WaffleException)
            {
                // Its problems say why.
                return new List<ListedCase>();
            }
        }

        /// <summary>
        /// The cases that a test makes by itself, whatever is written, left out or off.
        /// </summary>
        /// <param name="spot">Test.</param>
        /// <param name="json">Its text now.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="variants">Look at least at this many variants, 0 to 10000.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases in order.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c>: it makes none.</exception>
        internal async Task<List<ListedCase>> MadeAsync(TestSpot spot, JsonObject json, int seed, int variants, CancellationToken token)
        {
            Require.NotNull(spot, nameof(spot));
            Require.NotNull(json, nameof(json));
            Require.Range(variants, 0, 10000, nameof(variants));
            JsonObject bare = TestJson.Bare(json);
            int most = Math.Max(variants, Largest(json));
            // A written test with only its own cases has no text that could make one.
            if (bare["generator"] == null && bare["prompt"] == null && bare["turns"] == null && bare["sessions"] == null) return new List<ListedCase>();
            try
            {
                return await CasesAsync(spot, bare, bare, seed, most, token).ConfigureAwait(false);
            }
            catch (WaffleException e)
            {
                throw Refused(e.Message);
            }
        }

        /// <summary>
        /// Store everything.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Whether there was anything to store.</returns>
        internal async Task<bool> SaveAsync(CancellationToken token)
        {
            List<string> ids = _Now.Keys.Where(k => !ReferenceEquals(_Now[k], _Read[k]) && _Now[k].Hash != _Read[k].Hash).Order(StringComparer.Ordinal).ToList();
            List<TestChangeEdit> changes = _Changed.Select(c => new TestChangeEdit(c.Key, Layer.Changes.GetValueOrDefault(c.Key)?.Hash, c.Value)).Where(c => c.OldHash != c.Changed?.Hash).ToList();
            if (ids.Count < 1 && changes.Count < 1) return false;
            List<StoredTestChange> built = changes.Where(c => c.Changed != null).Select(c => c.Changed!).ToList();
            if (built.Count > 0)
            {
                FactoryLayer layer = await _Catalog.Factory.BuildAsync(built, token).ConfigureAwait(false);
                if (layer.Problems.Count > 0) throw Refused(layer.Problems.Values.First());
            }
            List<SuiteContent> stored = await _Catalog.StoreAsync(_Caller, ids.Select(i => new SuiteEdit(_Read[i], _Now[i], _Receivers.Contains(i))).ToList(), changes, _TenantId, token).ConfigureAwait(false);
            foreach (SuiteContent content in stored)
            {
                _Now[content.Suite.Id] = content;
                _Read[content.Suite.Id] = content;
            }
            return true;
        }

        /// <summary>
        /// The error for a text that the library refuses.
        /// </summary>
        /// <param name="error">What it says.</param>
        /// <returns>Error.</returns>
        internal static ServerException Refused(string error)
        {
            string text = Require.NotNull(error, nameof(error)).Length > 500 ? error.Substring(0, 500) + "..." : error;
            return ServerException.Invalid(TestInspector.Root, TestProblems.Other, text, "error", text);
        }

        private static int Largest(JsonObject json)
        {
            IEnumerable<string> written = json["cases"] is JsonArray cases ? cases.Select(TestJson.KeyOf) : new List<string>();
            return TestJson.Without(json).Concat(written).Select(k => Math.Min(CaseKeys.Variant(k) ?? -1, 9999) + 1).DefaultIfEmpty(0).Max();
        }

        private async Task<List<ListedCase>> CasesAsync(TestSpot spot, JsonObject? json, JsonObject text, int seed, int variants, CancellationToken token)
        {
            LoadedSuites loaded = await LoadAsync(spot, json, token).ConfigureAwait(false);
            int planned = (await PlanAsync(spot, text, seed, token).ConfigureAwait(false))?.Variants ?? 0;
            return _Catalog.Evaluator.ListCases(loaded, spot.Original.Id, Math.Max(Math.Max(planned, variants), Largest(text)), seed, Int32.MaxValue);
        }

        // As if the test were on. The plan of a test that ships with Waffle depends on its neighbours, so without a change it is that of the original.
        private async Task<TestPlan?> PlanAsync(TestSpot spot, JsonObject json, int seed, CancellationToken token)
        {
            if (spot.BuiltIn)
            {
                if (JsonNode.DeepEquals(json, spot.Json()) && Layer.Changes.GetValueOrDefault(spot.Original.Id)?.Hash == spot.Change?.Hash && _Catalog.Plans.Of(Layer, spot.Document.Dimension, seed).TryGetValue(spot.Original.Id, out TestPlan? now)) return now;
                FactoryLayer originals = new FactoryLayer(null, new List<StoredTestChange>(), new Dictionary<string, string>(), await _Catalog.BuiltInAsync(token).ConfigureAwait(false));
                return _Catalog.Plans.Of(originals, spot.Document.Dimension, seed).GetValueOrDefault(spot.Original.Id);
            }
            JsonObject on = (JsonObject)json.DeepClone();
            on.Remove("enabled");
            LoadedSuites loaded = TestChecker.Parse(on, spot.Document.Dimension, spot.Place, new List<string>());
            return _Catalog.Plans.Of(spot.Suite.Id + "\n" + spot.Document.Dimension + "\n" + TestSpot.HashOf(on.ToJsonString()), loaded, seed).GetValueOrDefault(spot.Original.Id);
        }

        private static string NameOf(User user)
        {
            string name = (user.FirstName + " " + user.LastName).Trim();
            return name.Length < 1 ? user.Email : name;
        }

        private StoredTestChange ChangeOf(TestSpot spot, JsonObject json)
        {
            string text = TestText.Print(json);
            StoredTestChange ret = new StoredTestChange
            {
                TenantId = _TenantId, TestId = spot.Original.Id, Suite = spot.Document.SuiteId, BaseVersion = spot.Change?.BaseVersion ?? spot.Document.Version, Template = text, Hash = TestSpot.HashOf(text), SizeChars = text.Length,
                ChangedByUserId = _Caller.User.Id, ChangedByName = NameOf(_Caller.User)
            };
            if (Layer.Changes.TryGetValue(spot.Original.Id, out StoredTestChange? old)) ret.CreatedUtc = old.CreatedUtc;
            return ret;
        }
    }
}
