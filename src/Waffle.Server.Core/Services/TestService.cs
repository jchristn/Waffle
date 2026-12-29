namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Serialization;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Suites;

    /// <summary>
    /// Written tests: reading, changing, trying and copying them.
    /// </summary>
    public sealed class TestService
    {
        private const int _Kept = 2000;
        private const int _Attempts = 10;
        private readonly CatalogService _Catalog;
        private readonly TestChecker _Checker;
        private readonly TestCopier _Copier;
        private readonly ConcurrentDictionary<string, TestCheckResponse> _Checked = new ConcurrentDictionary<string, TestCheckResponse>();
        private readonly ConcurrentDictionary<string, TestCopyResponse> _Copied = new ConcurrentDictionary<string, TestCopyResponse>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="catalog">Suites.</param>
        public TestService(CatalogService catalog)
        {
            _Catalog = Require.NotNull(catalog, nameof(catalog));
            _Checker = new TestChecker(catalog.Evaluator);
            _Copier = new TestCopier(_Checker);
        }

        /// <summary>Read a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public async Task<TestDetail> ReadAsync(Caller caller, string suiteId, string testId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            TestDraft draft = await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false);
            return await DetailAsync(draft, await draft.FindAsync(suiteId, testId, token).ConfigureAwait(false), token).ConfigureAwait(false);
        }

        /// <summary>Add a test to a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="request">Name and definition.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public async Task<TestDetail> CreateAsync(Caller caller, string suiteId, TestRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(request, nameof(request));
            Suite suite = await _Catalog.OwnSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
            string name = Input.Text(request.Name, "name", true)!;
            TestDefinition definition = Definition(request.Definition);
            for (int attempt = 1; ; attempt++)
            {
                SuiteContent content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
                if (request.SuiteHash != null && request.SuiteHash != content.Suite.Hash) throw Changed();
                string dimension = DimensionCatalog.Get(definition.Dimension) == null ? "" : definition.Dimension;
                string id = await NewIdAsync(content, dimension, name, token).ConfigureAwait(false);
                string path = NewPath(content, dimension);
                SuiteText? document = content.Documents.FirstOrDefault(d => d.Path == path);
                string documentId = document?.SuiteId ?? NewSuiteId(content, dimension);
                JsonObject template = TestText.Write(definition, id);
                await DemandAsync(definition, template, content.Place(documentId.Length < 1 ? "suite" : documentId, path, (await _Catalog.BuiltInAsync(token).ConfigureAwait(false)).Phrases), token).ConfigureAwait(false);
                SuiteContent changed = content.With(path, document == null ? SuiteText.Create(documentId, dimension, template) : document.Append(template));
                try
                {
                    await _Catalog.StoreAsync(caller, content, changed, path, token).ConfigureAwait(false);
                    return await ReadAsync(caller, suiteId, id, token).ConfigureAwait(false);
                }
                catch (ServerException e) when (e.Code == ErrorCodes.Conflict && request.SuiteHash == null && attempt < _Attempts)
                {
                    // A new test is not based on what somebody else stored meanwhile, so it goes beside it.
                    suite = await _Catalog.OwnSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
                }
            }
        }

        /// <summary>Change a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="request">Definition and the hash of the suite it is based on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        public async Task<TestDetail> UpdateAsync(Caller caller, string suiteId, string testId, TestRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Require.NotNull(request, nameof(request));
            Suite suite = await _Catalog.OwnSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
            SuiteContent content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
            SuiteText document = content.DocumentOf(testId) ?? throw ServerException.NotFound("test", testId);
            StoredTest old = document.Tests.First(t => t.Id == testId);
            TestDefinition definition = Definition(request.Definition);
            Current(content, request.SuiteHash);
            if (old.EditBlock != null) throw ServerException.InvalidState(old.EditBlock, old.EditBlock == TestEditBlocks.Generated ? "A generator makes the cases of this test, so it cannot be changed. Copy a case of it." : "The stored text of this test cannot be read, so it can only be deleted: " + old.Error);
            if (definition.Dimension != document.Dimension) throw Refused(new List<FieldError> { DimensionFixed(document.Dimension) });
            JsonObject template = TestText.Write(definition, testId, old.Json);
            // With the cases that it keeps.
            TestDefinition whole = TestText.Read(JsonSerializer.SerializeToElement(template), document.Dimension, out string? unread);
            if (unread != null) throw TestDraft.Refused(unread);
            await DemandAsync(whole, template, await PlaceAsync(content, document, token).ConfigureAwait(false), token).ConfigureAwait(false);
            await _Catalog.StoreAsync(caller, content, content.With(document.Path, document.Replace(old, template)), document.Path, token).ConfigureAwait(false);
            return await ReadAsync(caller, suiteId, testId, token).ConfigureAwait(false);
        }

        /// <summary>Delete a test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteId">Suite.</param>
        /// <param name="testId">Test.</param>
        /// <param name="suiteHash">Hash of the suite as the caller read it. Null is refused.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(Caller caller, string suiteId, string testId, string? suiteHash, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteId, nameof(suiteId));
            Require.NotNull(testId, nameof(testId));
            Suite suite = await _Catalog.OwnSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
            SuiteContent content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
            SuiteText document = content.DocumentOf(testId) ?? throw ServerException.NotFound("test", testId);
            Current(content, suiteHash);
            string? text = document.Tests.Count < 2 ? null : document.Remove(document.Tests.First(t => t.Id == testId));
            await _Catalog.StoreAsync(caller, content, content.With(document.Path, text), document.Path, token).ConfigureAwait(false);
        }

        /// <summary>Try a test without storing it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Definition, and a reply to grade.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was found.</returns>
        public async Task<TestCheckResponse> CheckAsync(Caller caller, TestCheckRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            TestDefinition definition = Definition(request.Definition);
            TestPlace? shipped = null;
            SuiteContent content = new SuiteContent(new Suite { Id = "none", Name = "none" }, new List<Models.SuiteFile>());
            if (request.SuiteId != null)
            {
                Suite suite = await _Catalog.ReadSuiteAsync(caller, request.SuiteId, token).ConfigureAwait(false);
                if (!suite.BuiltIn) content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
                else if (definition.Id != null) shipped = (await (await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false)).FindBuiltInAsync(definition.Id, true, token).ConfigureAwait(false))?.Place;
            }
            SuiteText? document = definition.Id == null ? null : content.DocumentOf(definition.Id);
            StoredTest? old = document?.Tests.First(t => t.Id == definition.Id);
            bool moved = document != null && document.Dimension != definition.Dimension;
            string prefix = String.IsNullOrWhiteSpace(definition.Dimension) ? "none." : definition.Dimension + ".";
            string id = !moved && definition.Id?.StartsWith(prefix, StringComparison.Ordinal) == true ? definition.Id : prefix + "new-test";
            LoadedSuites builtIn = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            TestPlace place = shipped ?? (document != null ? await PlaceAsync(content, document, token).ConfigureAwait(false) : content.Place(NewSuiteId(content, definition.Dimension), NewPath(content, definition.Dimension), builtIn.Phrases));
            TestCheckResponse ret = new TestCheckResponse { Seed = request.Seed ?? 1 };
            if (request.Case != null)
            {
                await TryCaseAsync(request.Case, definition, place, "case", request.Reply, request.Example ?? 0, ret, token).ConfigureAwait(false);
                return ret;
            }
            await TryAsync(definition, TestText.Write(definition, id, old?.Json), place, request.Reply, request.Example ?? 0, ret, token).ConfigureAwait(false);
            if (!moved) return ret;
            ret.Problems.Insert(0, DimensionFixed(document!.Dimension));
            ret.Valid = false;
            return ret;
        }

        /// <summary>Explain regular expressions by examples.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Patterns, and a text to try them on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What fits them.</returns>
        public Task<TestPatternResponse> PatternsAsync(Caller caller, TestPatternRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            token.ThrowIfCancellationRequested();
            if (request.Patterns == null) throw ServerException.Invalid("patterns", "required", "`patterns` is required.");
            return Task.FromResult(new TestPatternResponse { Patterns = PatternExplainer.Explain(request.Patterns, request.Sample == null ? new List<string>() : new List<string> { request.Sample }) });
        }

        /// <summary>Turn a case of a template into a written test.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="templateId">Template.</param>
        /// <param name="request">Which case.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Definition, or why there is none.</returns>
        public async Task<TestCopyResponse> CopyAsync(Caller caller, string templateId, TestCopyRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(templateId, nameof(templateId));
            Require.NotNull(request, nameof(request));
            TestCopyResponse ret = new TestCopyResponse { TemplateId = templateId, Seed = request.Seed ?? 1, Variant = request.Variant ?? 0 };
            TestCopyCasesEnum cases = request.Cases ?? TestCopyCasesEnum.One;
            if (cases == TestCopyCasesEnum.Count && request.Count == null) throw ServerException.Invalid("count", "required", "`count` is required with `cases` `count`.");
            TestDraft draft = await TestDraft.ReadAsync(_Catalog, caller, token).ConfigureAwait(false);
            TestSpot? spot = null;
            foreach (string id in Input.Texts(request.SuiteIds, new List<string>(), "suiteIds").Distinct())
            {
                Suite suite = await _Catalog.ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
                if (suite.BuiltIn || (await draft.ContentAsync(id, token).ConfigureAwait(false)).DocumentOf(templateId) == null) continue;
                spot = await draft.FindAsync(id, templateId, token).ConfigureAwait(false);
                break;
            }
            spot ??= await draft.FindBuiltInAsync(templateId, request.FactoryTests == FactoryTestsEnum.Original, token).ConfigureAwait(false) ?? throw ServerException.NotFound("template", templateId);
            await CopyAsync(draft, spot, cases, request.Count ?? 1, request.CaseId, ret, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// The error for a suite that is not the one the caller read.
        /// </summary>
        /// <returns>Error.</returns>
        internal static ServerException Changed()
        {
            const string message = "The suite changed since you read it. Read it again and repeat your change.";
            return new ServerException(ErrorCodes.Conflict, message).Field("suiteHash", "changed", message);
        }

        private static TestDefinition Definition(TestDefinition? definition)
        {
            if (definition == null) throw ServerException.Invalid("definition", "required", "`definition` is required.");
            HashSet<string> ids = (definition.Cases ?? new List<TestCaseDefinition>()).Where(c => !String.IsNullOrEmpty(c.Id)).Select(c => c.Id!).ToHashSet(StringComparer.Ordinal);
            foreach (TestCaseDefinition own in definition.Cases ?? new List<TestCaseDefinition>())
            {
                if (!String.IsNullOrEmpty(own.Id)) continue;
                own.Id = TestCopier.NewId(own.Name ?? "case", ids.Contains);
                ids.Add(own.Id);
            }
            return definition;
        }

        private static void Current(SuiteContent content, string? hash)
        {
            if (String.IsNullOrEmpty(hash)) throw ServerException.Invalid("suiteHash", "required", "`suiteHash` is required. It is the hash of the suite as you read it.");
            if (hash != content.Suite.Hash) throw Changed();
        }

        private static FieldError DimensionFixed(string dimension)
        {
            FieldError ret = new FieldError { Field = TestInspector.Root + ".dimension", Code = TestProblems.DimensionFixed, Message = "The dimension of a stored test cannot change. It is " + dimension + "." };
            ret.Parameters["dimension"] = dimension;
            return ret;
        }

        /// <summary>
        /// The error for a test or a case with problems.
        /// </summary>
        /// <param name="problems">Problems, 1 or more.</param>
        /// <returns>Error.</returns>
        internal static ServerException Refused(List<FieldError> problems)
        {
            ServerException ret = new ServerException(ErrorCodes.ValidationFailed, String.Join(" ", problems.Take(3).Select(p => p.Message)));
            ret.Fields.AddRange(problems);
            return ret;
        }

        // One document for each dimension. A file of that name that is something else stays as it is.
        internal static string NewPath(SuiteContent content, string dimension)
        {
            string wanted = DimensionCatalog.Get(dimension) == null ? "suite" : dimension;
            return NewIds.Free(wanted, ".json", path =>
            {
                SuiteText? document = content.Documents.FirstOrDefault(d => d.Path == path);
                if (document != null) return document.Dimension != dimension || document.SuiteId.Length < 1;
                return content.Files.Keys.Any(f => String.Equals(f, path, StringComparison.OrdinalIgnoreCase) || f.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase));
            });
        }

        // The record id makes it different from every other suite, also from one in the same run.
        internal static string NewSuiteId(SuiteContent content, string dimension)
        {
            string wanted = content.Suite.Id + "-" + (DimensionCatalog.Get(dimension) == null ? "suite" : dimension);
            return NewIds.Free(wanted, "", id => content.Documents.Any(d => String.Equals(d.SuiteId, id, StringComparison.OrdinalIgnoreCase)));
        }

        private async Task<string> NewIdAsync(SuiteContent content, string dimension, string name, CancellationToken token)
        {
            LoadedSuites builtIn = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            HashSet<string> taken = new HashSet<string>(builtIn.Suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
            TenantScope scope = content.Suite.TenantId == null ? TenantScope.All : TenantScope.For(content.Suite.TenantId);
            foreach (Suite suite in await _Catalog.OwnSuitesAsync(scope, token).ConfigureAwait(false)) taken.UnionWith((await _Catalog.TemplatesAsync(suite, token).ConfigureAwait(false)).Select(t => t.Id));
            taken.UnionWith(content.Documents.SelectMany(d => d.Tests).Select(t => t.Id));
            return NewIds.Free((dimension.Length < 1 ? "none" : dimension) + "." + NewIds.Slug(name, "test"), "", taken.Contains);
        }

        private async Task<TestPlace> PlaceAsync(SuiteContent content, SuiteText document, CancellationToken token)
        {
            return content.Place(document.SuiteId.Length < 1 ? "suite" : document.SuiteId, document.Path, (await _Catalog.BuiltInAsync(token).ConfigureAwait(false)).Phrases);
        }

        private async Task TryAsync(TestDefinition definition, JsonObject template, TestPlace place, string? reply, int example, TestCheckResponse answer, CancellationToken token)
        {
            if (!await _Catalog.LimitedAsync(limit => _Checker.RunAsync(definition, template, place, reply, example, answer, limit), token).ConfigureAwait(false)) Slow(TestInspector.Root, answer);
        }

        /// <summary>
        /// Try a case.
        /// </summary>
        /// <param name="own">Case.</param>
        /// <param name="test">Its test, of which only the dimension, the sub-dimension, the kind and the requirements count.</param>
        /// <param name="place">Where it is.</param>
        /// <param name="root">Place of the case in the request.</param>
        /// <param name="reply">Reply to grade, or null.</param>
        /// <param name="example">Example it answers, 0 or more.</param>
        /// <param name="answer">Answer. It is filled in.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task TryCaseAsync(TestCaseDefinition own, TestDefinition test, TestPlace place, string root, string? reply, int example, TestCheckResponse answer, CancellationToken token)
        {
            Require.NotBlank(root, nameof(root));
            Require.NotNull(answer, nameof(answer));
            if (!await _Catalog.LimitedAsync(limit => _Checker.RunCaseAsync(own, test, place, root, reply, example, answer, limit), token).ConfigureAwait(false)) Slow(root, answer);
        }

        private static void Slow(string field, TestCheckResponse answer)
        {
            FieldError slow = new FieldError { Field = field, Code = TestProblems.TimedOut, Message = "The trial took longer than " + CatalogService.ValidationSeconds + " seconds." };
            slow.Parameters["seconds"] = CatalogService.ValidationSeconds.ToString(CultureInfo.InvariantCulture);
            answer.Problems.Add(slow);
            answer.Valid = false;
        }

        private async Task DemandAsync(TestDefinition definition, JsonObject template, TestPlace place, CancellationToken token)
        {
            TestCheckResponse tried = new TestCheckResponse { Seed = 1 };
            await TryAsync(definition, template, place, null, 0, tried, token).ConfigureAwait(false);
            if (!tried.Valid) throw Refused(tried.Problems);
        }

        /// <summary>
        /// Describe a test.
        /// </summary>
        /// <param name="draft">Where it was found.</param>
        /// <param name="spot">Test.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Test.</returns>
        internal async Task<TestDetail> DetailAsync(TestDraft draft, TestSpot spot, CancellationToken token)
        {
            Require.NotNull(draft, nameof(draft));
            Require.NotNull(spot, nameof(spot));
            Suite suite = spot.Suite;
            StoredTest test = spot.Test;
            SuiteText document = spot.Document;
            string testId = spot.Original.Id;
            string key = suite.Id + ":" + suite.Hash + "/" + testId + "/" + spot.Hash;
            List<FieldError> problems = new List<FieldError>();
            if (spot.Problem != null) problems.Add(Problem(TestProblems.Other, spot.Problem));
            else if (!spot.BuiltIn)
            {
                if (!_Checked.TryGetValue(key, out TestCheckResponse? tried))
                {
                    tried = await StoredAsync(test, document.Dimension, spot.Place, token).ConfigureAwait(false);
                    Keep(_Checked, key, tried);
                }
                problems = tried.Problems.Take(100).ToList();
            }
            if (!_Copied.TryGetValue(key, out TestCopyResponse? copy))
            {
                copy = new TestCopyResponse { TemplateId = testId, Seed = 1, Variant = 0 };
                await CopyAsync(draft, spot, TestCopyCasesEnum.One, 1, null, copy, token).ConfigureAwait(false);
                // Only the outcome is needed again.
                copy.Definition = null;
                Keep(_Copied, key, copy);
            }
            TestDefinition definition = TestText.Read(test.Json, document.Dimension, out string? _);
            int own = definition.Cases?.Count ?? 0;
            // The list of cases has them.
            definition.Cases = null;
            return new TestDetail
            {
                Id = testId, SuiteId = suite.Id, SuiteName = suite.Name, SuiteHash = suite.Hash, SuiteValid = suite.Valid, Suite = document.SuiteId, SuiteVersion = document.Version, Path = document.Path, BuiltIn = spot.BuiltIn,
                Definition = definition, Generator = test.Generator, Editable = !spot.BuiltIn && test.EditBlock == null, EditBlock = spot.BuiltIn ? TestEditBlocks.BuiltIn : test.EditBlock, Copyable = copy.Copyable, CopyBlock = copy.CopyBlock,
                HasComments = !spot.BuiltIn && test.HasComments, Problems = problems,
                TestHash = spot.Hash, Enabled = definition.Enabled ?? true, CasesOnly = definition.CasesOnly ?? false, CasesEditable = test.Error == null, OwnCases = own, CaseCount = await draft.CountAsync(spot, 1, token).ConfigureAwait(false),
                Options = TestJson.Options(test.Json, spot.Original.Json), Change = spot.Change == null ? null : ChangeOf(spot)
            };
        }

        /// <summary>
        /// Describe the change of a test that ships with Waffle.
        /// </summary>
        /// <param name="spot">Test with a change.</param>
        /// <returns>Change.</returns>
        internal static TestChange ChangeOf(TestSpot spot)
        {
            Models.StoredTestChange change = Require.NotNull(Require.NotNull(spot, nameof(spot)).Change, nameof(spot))!;
            JsonObject json = spot.Json();
            TestChange ret = ChangeOf(change, json, TestText.Plain(spot.Original.Json), spot.Suite.Id, spot.Document.Version);
            if (spot.Problem != null) ret.Problems.Add(Problem(TestProblems.Other, spot.Problem));
            return ret;
        }

        /// <summary>
        /// Describe a change.
        /// </summary>
        /// <param name="change">Change.</param>
        /// <param name="json">Its text.</param>
        /// <param name="original">Original, or the text itself when there is none any more.</param>
        /// <param name="suiteId">Record id of the suite that ships with Waffle.</param>
        /// <param name="version">Version of its document now, 0 when it is gone.</param>
        /// <returns>Change.</returns>
        internal static TestChange ChangeOf(Models.StoredTestChange change, JsonObject json, JsonObject original, string suiteId, int version)
        {
            Require.NotNull(change, nameof(change));
            Require.NotNull(json, nameof(json));
            Require.NotNull(original, nameof(original));
            JsonArray cases = json["cases"] as JsonArray ?? new JsonArray();
            return new TestChange
            {
                TestId = change.TestId, SuiteId = suiteId, Suite = change.Suite, TestHash = change.Hash, BaseVersion = change.BaseVersion, SuiteVersion = version, Enabled = TestJson.Is(json, "enabled", true), Differences = TestJson.Differences(json, original),
                CasesAdded = cases.Count(c => TestJson.Text(c, "replaces") == null), CasesChanged = cases.Count(c => TestJson.Text(c, "replaces") != null), CasesRemoved = TestJson.Without(json).Count,
                ChangedByUserId = change.ChangedByUserId, ChangedByName = change.ChangedByName, CreatedUtc = change.CreatedUtc, UpdatedUtc = change.UpdatedUtc
            };
        }

        // What is wrong with a test as it is stored.
        private async Task<TestCheckResponse> StoredAsync(StoredTest test, string dimension, TestPlace place, CancellationToken token)
        {
            TestCheckResponse ret = new TestCheckResponse { Seed = 1 };
            List<FieldError> twice = new List<FieldError>();
            // A copy of the text would keep only the last of them.
            if (test.Json.ValueKind == JsonValueKind.Object)
                foreach (string name in test.Json.EnumerateObject().GroupBy(p => p.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).Take(20)) twice.Add(Problem(TestProblems.Other, "The field " + name + " is given twice."));
            JsonObject? template = test.Json.ValueKind == JsonValueKind.Object ? TestText.Plain(test.Json) : null;
            if (test.Error == null && test.Generator == null) await TryAsync(test.Definition, template!, place, null, 0, ret, token).ConfigureAwait(false);
            else if (test.Error != null) ret.Problems.Add(Problem(TestProblems.Unreadable, test.Error));
            else
            {
                List<string> errors = new List<string>();
                bool done = await _Catalog.LimitedAsync(async limit =>
                {
                    try
                    {
                        List<CaseInstance> cases = _Checker.Generate(template!, dimension, place, 1234, 3);
                        errors = await _Catalog.Evaluator.SelfTestAsync(cases, place.Phrases, limit).ConfigureAwait(false);
                    }
                    catch (WaffleException e)
                    {
                        errors.Add(e.Message);
                    }
                }, token).ConfigureAwait(false);
                if (!done) errors.Add("The trial took longer than " + CatalogService.ValidationSeconds + " seconds.");
                ret.Problems.AddRange(errors.Take(100).Select(e => Problem(TestProblems.Other, e)));
            }
            ret.Problems.AddRange(twice);
            return ret;
        }

        /// <summary>
        /// A problem of a whole test.
        /// </summary>
        /// <param name="code">Code.</param>
        /// <param name="error">What is wrong.</param>
        /// <returns>Problem.</returns>
        internal static FieldError Problem(string code, string error)
        {
            string text = error.Length > 500 ? error.Substring(0, 500) + "..." : error;
            FieldError ret = new FieldError { Field = TestInspector.Root, Code = code, Message = text };
            ret.Parameters["error"] = text;
            return ret;
        }

        private static void Keep<T>(ConcurrentDictionary<string, T> cache, string key, T value) where T : class
        {
            if (cache.Count >= _Kept) cache.Clear();
            cache[key] = value;
        }

        /// <summary>
        /// Turn a test into the definition of a new one.
        /// </summary>
        /// <param name="draft">Where it was found.</param>
        /// <param name="spot">Test.</param>
        /// <param name="cases">How many cases to take over. A written test without a generator is copied whole, unless a number is given.</param>
        /// <param name="count">Number of cases, 1 to 500.</param>
        /// <param name="caseId">Case for one, or null for the variant in the answer.</param>
        /// <param name="answer">Answer with the seed and the variant. The rest is filled in.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task CopyAsync(TestDraft draft, TestSpot spot, TestCopyCasesEnum cases, int count, string? caseId, TestCopyResponse answer, CancellationToken token)
        {
            Require.NotNull(draft, nameof(draft));
            Require.NotNull(spot, nameof(spot));
            Require.NotNull(answer, nameof(answer));
            Require.Range(count, 1, TestLimits.MaxCases, nameof(count));
            answer.Copyable = false;
            answer.Definition = null;
            answer.CopyBlock = TestCopyBlocks.Unreadable;
            if (spot.Test.Error != null) return;
            bool whole = spot.Test.Generator == null && cases != TestCopyCasesEnum.Count && caseId == null;
            if (whole) CopyWhole(spot, answer);
            else if (cases == TestCopyCasesEnum.One) await CopyOneAsync(draft, spot, caseId, answer, token).ConfigureAwait(false);
            else
            {
                List<CaseInstance> all = (await draft.CasesAsync(spot, answer.Seed, cases == TestCopyCasesEnum.Count ? count : 0, token).ConfigureAwait(false)).Where(c => c.Enabled && !c.LeftOut).Select(c => c.Case).ToList();
                if (cases == TestCopyCasesEnum.Count) all = all.Take(count).ToList();
                Several(all, spot, answer);
            }
            if (!answer.Copyable) return;
            answer.CaseCount = answer.Definition!.Cases?.Count ?? 1;
            if (whole) answer.CaseId = (await draft.CasesAsync(spot, answer.Seed, 0, token).ConfigureAwait(false)).FirstOrDefault()?.Case.CaseId ?? spot.Original.Id;
        }

        private static void Several(List<CaseInstance> cases, TestSpot spot, TestCopyResponse answer)
        {
            answer.CopyBlock = TestCopyBlocks.NoCase;
            if (cases.Count < 1) return;
            answer.CaseId = cases[0].CaseId;
            answer.FittingCases = null;
            answer.Definition = Fitting(cases, spot);
            answer.CopyBlock = null;
            answer.Copyable = true;
            if (answer.Definition != null) return;
            answer.CopyBlock = TestCopyBlocks.TooLarge;
            answer.Copyable = false;
            int fit = 0;
            int above = cases.Count;
            while (above - fit > 1)
            {
                int middle = (fit + above) / 2;
                if (Fitting(cases.Take(middle).ToList(), spot) == null) above = middle;
                else fit = middle;
            }
            answer.FittingCases = fit;
        }

        // Null when they are too large for one test.
        private static TestDefinition? Fitting(List<CaseInstance> cases, TestSpot spot)
        {
            try
            {
                TestDefinition ret = TestCopier.Several(cases, spot.Test.Definition.Description);
                LoadedSuites read = TestChecker.Parse(TestText.Write(ret, spot.Original.Id), ret.Dimension, spot.Place, new List<string>());
                return read.Suites.Count < 1 || TemplateSize.Check(read.Suites[0].Suite.Templates[0]).Count > 0 ? null : ret;
            }
            catch (FieldException)
            {
                return null;
            }
        }

        // A written test is copied with its values and wordings, and brings the files of its fixture along.
        private static void CopyWhole(TestSpot spot, TestCopyResponse answer)
        {
            TestDefinition definition = TestText.Read(spot.Test.Json, spot.Document.Dimension, out string? _);
            answer.CopyBlock = TestCopyBlocks.TooLarge;
            if (!Inline(definition, spot.Place)) return;
            definition.Id = null;
            answer.Definition = definition;
            answer.CopyBlock = null;
            answer.Copyable = true;
        }

        /// <summary>
        /// Put the files of stored fixtures into a test, because another suite does not have them.
        /// </summary>
        /// <param name="definition">Test.</param>
        /// <param name="place">Where it is.</param>
        /// <returns>False when it would be too large.</returns>
        internal static bool Inline(TestDefinition definition, TestPlace place)
        {
            Require.NotNull(definition, nameof(definition));
            Require.NotNull(place, nameof(place));
            List<TestTools?> all = new List<TestTools?> { definition.Tools };
            all.AddRange((definition.Sessions ?? new List<TestSession>()).Select(s => s.Tools));
            foreach (TestCaseDefinition own in definition.Cases ?? new List<TestCaseDefinition>()) all.AddRange((own.Sessions ?? new List<TestSession>()).Select(s => s.Tools).Append(own.Tools));
            foreach (TestTools? tools in all)
            {
                Dictionary<string, string>? fixture = place.Fixture(tools?.Fixture);
                if (fixture == null) continue;
                foreach (KeyValuePair<string, string> file in tools!.Files ?? new Dictionary<string, string>()) fixture[file.Key] = file.Value;
                try
                {
                    tools.Files = fixture;
                    tools.Fixture = null;
                }
                catch (FieldException)
                {
                    return false;
                }
            }
            return true;
        }

        private async Task CopyOneAsync(TestDraft draft, TestSpot spot, string? caseId, TestCopyResponse answer, CancellationToken token)
        {
            answer.CopyBlock = TestCopyBlocks.NoCase;
            string id = spot.Original.Id;
            CaseInstance? wanted = null;
            try
            {
                Selection selection = new Selection { Requested = id, Templates = new List<string> { id }, Dimensions = new List<string> { spot.Document.Dimension } };
                LoadedSuites loaded = await draft.LoadAsync(spot, null, token).ConfigureAwait(false);
                wanted = _Catalog.Evaluator.GenerateCases(loaded, selection, answer.Variant + 1, answer.Seed, Int32.MaxValue).FirstOrDefault(c => caseId == null ? c.Origin != CaseOriginEnum.Own && c.Variant == answer.Variant : c.CaseId == caseId);
            }
            catch (WaffleException)
            {
                // There is no such case then.
            }
            if (wanted == null)
            {
                List<CaseInstance> all = (await draft.CasesAsync(spot, answer.Seed, answer.Variant + 1, token).ConfigureAwait(false)).Select(c => c.Case).ToList();
                wanted = all.FirstOrDefault(c => caseId == null ? c.Variant == answer.Variant : c.CaseId == caseId) ?? (caseId == null && answer.Variant == 0 ? all.FirstOrDefault() : null);
            }
            if (wanted == null) return;
            answer.CaseId = wanted.CaseId;
            answer.CopyBlock = TestCopyBlocks.TooLarge;
            await _Catalog.LimitedAsync(limit => _Copier.CopyAsync(wanted, spot.Test.Definition.Description, spot.Place, answer, limit), token).ConfigureAwait(false);
        }
    }
}
