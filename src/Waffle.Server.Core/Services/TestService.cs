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
        private const int _MaxSlug = 60;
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
            Suite suite = await _Catalog.ReadSuiteAsync(caller, suiteId, token).ConfigureAwait(false);
            if (suite.BuiltIn) return await BuiltInAsync(suite, testId, token).ConfigureAwait(false);
            SuiteContent content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
            SuiteText document = content.DocumentOf(testId) ?? throw ServerException.NotFound("test", testId);
            return await DetailAsync(content, document, testId, token).ConfigureAwait(false);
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
                    changed = await _Catalog.StoreAsync(caller, content, changed, path, token).ConfigureAwait(false);
                    return await DetailAsync(changed, changed.DocumentOf(id)!, id, token).ConfigureAwait(false);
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
            await DemandAsync(definition, template, await PlaceAsync(content, document, token).ConfigureAwait(false), token).ConfigureAwait(false);
            SuiteContent changed = await _Catalog.StoreAsync(caller, content, content.With(document.Path, document.Replace(old, template)), document.Path, token).ConfigureAwait(false);
            return await DetailAsync(changed, changed.DocumentOf(testId)!, testId, token).ConfigureAwait(false);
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
            SuiteContent content = new SuiteContent(new Suite { Id = "none", Name = "none" }, new List<Models.SuiteFile>());
            if (request.SuiteId != null)
            {
                Suite suite = await _Catalog.ReadSuiteAsync(caller, request.SuiteId, token).ConfigureAwait(false);
                if (!suite.BuiltIn) content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
            }
            SuiteText? document = definition.Id == null ? null : content.DocumentOf(definition.Id);
            StoredTest? old = document?.Tests.First(t => t.Id == definition.Id);
            bool moved = document != null && document.Dimension != definition.Dimension;
            string prefix = String.IsNullOrWhiteSpace(definition.Dimension) ? "none." : definition.Dimension + ".";
            string id = !moved && definition.Id?.StartsWith(prefix, StringComparison.Ordinal) == true ? definition.Id : prefix + "new-test";
            LoadedSuites builtIn = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            TestPlace place = document != null ? await PlaceAsync(content, document, token).ConfigureAwait(false) : content.Place(NewSuiteId(content, definition.Dimension), NewPath(content, definition.Dimension), builtIn.Phrases);
            TestCheckResponse ret = new TestCheckResponse { Seed = request.Seed ?? 1 };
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
            foreach (string id in Input.Texts(request.SuiteIds, new List<string>(), "suiteIds").Distinct())
            {
                Suite suite = await _Catalog.ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
                if (suite.BuiltIn) continue;
                SuiteContent content = await _Catalog.ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
                SuiteText? document = content.DocumentOf(templateId);
                StoredTest? test = document?.Tests.First(t => t.Id == templateId);
                if (test == null || test.Generator != null && test.Error == null) continue;
                await CopyWrittenAsync(test, await PlaceAsync(content, document!, token).ConfigureAwait(false), ret, token).ConfigureAwait(false);
                return ret;
            }
            LoadedSuites loaded = await _Catalog.LoadAsync(caller, Input.Texts(request.SuiteIds, new List<string>(), "suiteIds"), token).ConfigureAwait(false);
            LoadedSuite? found = loaded.Suites.FirstOrDefault(s => s.Suite.Templates.Any(t => t.Id == templateId));
            if (found == null) throw ServerException.NotFound("template", templateId);
            await CopyGeneratedAsync(loaded, found, request.CaseId, ret, token).ConfigureAwait(false);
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
            return definition ?? throw ServerException.Invalid("definition", "required", "`definition` is required.");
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

        private static ServerException Refused(List<FieldError> problems)
        {
            ServerException ret = new ServerException(ErrorCodes.ValidationFailed, String.Join(" ", problems.Take(3).Select(p => p.Message)));
            ret.Fields.AddRange(problems);
            return ret;
        }

        // Latin letters without their marks, digits and hyphens. A name without any gives "test".
        private static string Slug(string name)
        {
            StringBuilder ret = new StringBuilder();
            foreach (char c in name.Normalize(NormalizationForm.FormKD))
            {
                if (ret.Length >= _MaxSlug) break;
                if (Char.IsAsciiLetterOrDigit(c)) ret.Append(Char.ToLowerInvariant(c));
                else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != '\'' && c != '\u2019' && ret.Length > 0 && ret[ret.Length - 1] != '-') ret.Append('-');
            }
            string slug = ret.ToString().Trim('-');
            return slug.Length < 1 ? "test" : slug;
        }

        private static string Free(string wanted, string end, Func<string, bool> taken)
        {
            string ret = wanted + end;
            for (int i = 2; taken(ret); i++) ret = wanted + "-" + i.ToString(CultureInfo.InvariantCulture) + end;
            return ret;
        }

        // One document for each dimension. A file of that name that is something else stays as it is.
        private static string NewPath(SuiteContent content, string dimension)
        {
            string wanted = DimensionCatalog.Get(dimension) == null ? "suite" : dimension;
            return Free(wanted, ".json", path =>
            {
                SuiteText? document = content.Documents.FirstOrDefault(d => d.Path == path);
                if (document != null) return document.Dimension != dimension || document.SuiteId.Length < 1;
                return content.Files.Keys.Any(f => String.Equals(f, path, StringComparison.OrdinalIgnoreCase) || f.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase));
            });
        }

        // The record id makes it different from every other suite, also from one in the same run.
        private static string NewSuiteId(SuiteContent content, string dimension)
        {
            string wanted = content.Suite.Id + "-" + (DimensionCatalog.Get(dimension) == null ? "suite" : dimension);
            return Free(wanted, "", id => content.Documents.Any(d => String.Equals(d.SuiteId, id, StringComparison.OrdinalIgnoreCase)));
        }

        private async Task<string> NewIdAsync(SuiteContent content, string dimension, string name, CancellationToken token)
        {
            LoadedSuites builtIn = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            HashSet<string> taken = new HashSet<string>(builtIn.Suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
            TenantScope scope = content.Suite.TenantId == null ? TenantScope.All : TenantScope.For(content.Suite.TenantId);
            foreach (Suite suite in await _Catalog.OwnSuitesAsync(scope, token).ConfigureAwait(false)) taken.UnionWith((await _Catalog.TemplatesAsync(suite, token).ConfigureAwait(false)).Select(t => t.Id));
            taken.UnionWith(content.Documents.SelectMany(d => d.Tests).Select(t => t.Id));
            return Free((dimension.Length < 1 ? "none" : dimension) + "." + Slug(name), "", taken.Contains);
        }

        private async Task<TestPlace> PlaceAsync(SuiteContent content, SuiteText document, CancellationToken token)
        {
            return content.Place(document.SuiteId.Length < 1 ? "suite" : document.SuiteId, document.Path, (await _Catalog.BuiltInAsync(token).ConfigureAwait(false)).Phrases);
        }

        private async Task TryAsync(TestDefinition definition, JsonObject template, TestPlace place, string? reply, int example, TestCheckResponse answer, CancellationToken token)
        {
            if (await _Catalog.LimitedAsync(limit => _Checker.RunAsync(definition, template, place, reply, example, answer, limit), token).ConfigureAwait(false)) return;
            FieldError slow = new FieldError { Field = TestInspector.Root, Code = TestProblems.TimedOut, Message = "The trial took longer than " + CatalogService.ValidationSeconds + " seconds." };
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

        private async Task<TestDetail> BuiltInAsync(Suite suite, string testId, CancellationToken token)
        {
            LoadedSuites loaded = await _Catalog.BuiltInAsync(token).ConfigureAwait(false);
            LoadedSuite document = loaded.Suites.FirstOrDefault(s => s.Suite.Templates.Any(t => t.Id == testId)) ?? throw ServerException.NotFound("test", testId);
            JsonElement json = JsonSerializer.SerializeToElement(document.Suite, WaffleJsonContext.Default.SuiteFile).GetProperty("templates")[document.Suite.Templates.FindIndex(t => t.Id == testId)];
            StoredTest test = new StoredTest(json, document.Suite.Dimension, 0, 0, 0, false);
            TestCopyResponse copy = await CopiedAsync(suite.Hash + "/" + testId, answer => CopyGeneratedAsync(loaded, document, null, answer, token), testId).ConfigureAwait(false);
            return new TestDetail
            {
                Id = testId, SuiteId = suite.Id, SuiteName = suite.Name, SuiteHash = suite.Hash, SuiteValid = suite.Valid, Suite = document.Suite.Id, SuiteVersion = document.Suite.Version, Path = document.Path, BuiltIn = true,
                Definition = test.Definition, Generator = test.Generator, EditBlock = TestEditBlocks.BuiltIn, Copyable = copy.Copyable, CopyBlock = copy.CopyBlock
            };
        }

        private async Task<TestDetail> DetailAsync(SuiteContent content, SuiteText document, string testId, CancellationToken token)
        {
            Suite suite = content.Suite;
            StoredTest test = document.Tests.First(t => t.Id == testId);
            TestPlace place = await PlaceAsync(content, document, token).ConfigureAwait(false);
            string key = suite.Id + ":" + suite.Hash + "/" + testId;
            if (!_Checked.TryGetValue(key, out TestCheckResponse? tried))
            {
                tried = await StoredAsync(test, document.Dimension, place, token).ConfigureAwait(false);
                Keep(_Checked, key, tried);
            }
            TestCopyResponse copy = await CopiedAsync(key, async answer =>
            {
                if (test.Generator == null || test.Error != null) await CopyWrittenAsync(test, place, answer, token).ConfigureAwait(false);
                else await CopyStoredAsync(test, document, place, answer, token).ConfigureAwait(false);
            }, testId).ConfigureAwait(false);
            return new TestDetail
            {
                Id = testId, SuiteId = suite.Id, SuiteName = suite.Name, SuiteHash = suite.Hash, SuiteValid = suite.Valid, Suite = document.SuiteId, SuiteVersion = document.Version, Path = document.Path, BuiltIn = false,
                Definition = test.Definition, Generator = test.Generator, Editable = test.EditBlock == null, EditBlock = test.EditBlock, Copyable = copy.Copyable, CopyBlock = copy.CopyBlock, HasComments = test.HasComments, Problems = tried.Problems.Take(100).ToList()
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

        private static FieldError Problem(string code, string error)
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

        private async Task<TestCopyResponse> CopiedAsync(string key, Func<TestCopyResponse, Task> copy, string testId)
        {
            if (_Copied.TryGetValue(key, out TestCopyResponse? known)) return known;
            TestCopyResponse ret = new TestCopyResponse { TemplateId = testId, Seed = 1, Variant = 0 };
            await copy(ret).ConfigureAwait(false);
            // Only the outcome is needed again.
            ret.Definition = null;
            Keep(_Copied, key, ret);
            return ret;
        }

        // A written test is copied whole, with its values and wordings, and brings the files of its fixture along.
        private async Task CopyWrittenAsync(StoredTest test, TestPlace place, TestCopyResponse answer, CancellationToken token)
        {
            answer.CaseId = test.Id;
            answer.CopyBlock = TestCopyBlocks.Unreadable;
            if (test.Error != null) return;
            string? unread;
            TestDefinition definition = TestText.Read(test.Json, test.Definition.Dimension, out unread);
            Dictionary<string, string>? fixture = place.Fixture(definition.Tools?.Fixture);
            if (fixture != null)
            {
                foreach (KeyValuePair<string, string> file in definition.Tools!.Files ?? new Dictionary<string, string>()) fixture[file.Key] = file.Value;
                try
                {
                    definition.Tools.Files = fixture;
                    definition.Tools.Fixture = null;
                }
                catch (FieldException)
                {
                    answer.CopyBlock = TestCopyBlocks.TooLarge;
                    return;
                }
            }
            JsonObject template = TestText.Write(definition, test.Id);
            TestCheckResponse tried = new TestCheckResponse { Seed = answer.Seed };
            await TryAsync(definition, template, place, null, 0, tried, token).ConfigureAwait(false);
            answer.CopyBlock = tried.Valid ? null : TestCopyBlocks.SelfTestFails;
            if (!tried.Valid) return;
            CaseInstance? made = _Checker.Generate(template, definition.Dimension, place, answer.Seed, answer.Variant + 1).LastOrDefault();
            if (made != null) answer.CaseId = made.CaseId;
            definition.Id = null;
            answer.Definition = definition;
            answer.Copyable = true;
        }

        private async Task CopyGeneratedAsync(LoadedSuites loaded, LoadedSuite suite, string? caseId, TestCopyResponse answer, CancellationToken token)
        {
            Selection selection = new Selection { Requested = answer.TemplateId, Templates = new List<string> { answer.TemplateId }, Dimensions = new List<string> { suite.Suite.Dimension } };
            CaseInstance? wanted = null;
            try
            {
                wanted = Pick(_Catalog.Evaluator.GenerateCases(loaded, selection, answer.Variant + 1, answer.Seed, Int32.MaxValue), caseId, answer);
            }
            catch (SuiteValidationException)
            {
                answer.CopyBlock = TestCopyBlocks.NoCase;
            }
            CaseTemplate template = suite.Suite.Templates.First(t => t.Id == answer.TemplateId);
            await CopyCaseAsync(wanted, template.Description, new TestPlace("copy", "copy.json", loaded.Phrases, new Dictionary<string, string>()), answer, token).ConfigureAwait(false);
        }

        // An uploaded test that a generator makes. Its suite can be invalid because of another test.
        private async Task CopyStoredAsync(StoredTest test, SuiteText document, TestPlace place, TestCopyResponse answer, CancellationToken token)
        {
            CaseInstance? wanted = null;
            try
            {
                wanted = Pick(_Checker.Generate(TestText.Plain(test.Json), document.Dimension, place, answer.Seed, answer.Variant + 1), null, answer);
            }
            catch (WaffleException)
            {
                answer.CopyBlock = TestCopyBlocks.NoCase;
            }
            await CopyCaseAsync(wanted, test.Definition.Description, place, answer, token).ConfigureAwait(false);
        }

        private static CaseInstance? Pick(List<CaseInstance> cases, string? caseId, TestCopyResponse answer)
        {
            return cases.FirstOrDefault(c => c.Variant == answer.Variant && (caseId == null || c.CaseId == caseId));
        }

        private async Task CopyCaseAsync(CaseInstance? c, string? description, TestPlace place, TestCopyResponse answer, CancellationToken token)
        {
            answer.CopyBlock = TestCopyBlocks.NoCase;
            if (c == null) return;
            answer.CaseId = c.CaseId;
            if (!await _Catalog.LimitedAsync(limit => _Copier.CopyAsync(c, description, place, answer, limit), token).ConfigureAwait(false)) answer.CopyBlock = TestCopyBlocks.SelfTestFails;
        }
    }
}
