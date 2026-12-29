namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Settings;
    using Waffle.Suites;
    using SuiteFile = Waffle.Server.Core.Models.SuiteFile;

    /// <summary>
    /// Dimensions, templates, graders, recorded fields, suites and packs.
    /// </summary>
    public sealed class CatalogService
    {
        private const int _MaxErrors = 100;
        private const int _KeptLists = 500;
        private static readonly IReadOnlyCollection<string> _Texts = new HashSet<string> { "name", "description" };
        private static readonly IReadOnlyCollection<string> _Contents = new HashSet<string> { "hash", "file_count", "size_bytes", "suite_count", "template_count", "dimensions", "valid", "errors" };
        private static readonly IReadOnlyCollection<string> _PackContents = new HashSet<string> { "hash", "file_count", "size_bytes", "task_count", "version", "language", "valid", "errors" };
        private const int _KeptPacks = 8;
        private const long _KeptPackBytes = 16L * 1024 * 1024;
        private readonly ConcurrentDictionary<string, PackContent> _Packs = new ConcurrentDictionary<string, PackContent>();
        private readonly ShippedPacks _Shipped;
        private readonly IDatabase _Database;
        private readonly ContentStore _Content;
        private readonly ConcurrentDictionary<string, PackOutline> _Outlines = new ConcurrentDictionary<string, PackOutline>();
        private readonly RestSettings _Settings;
        private readonly ChangeLog _Changes;
        private readonly ConcurrentDictionary<string, List<TemplateInfo>> _Lists = new ConcurrentDictionary<string, List<TemplateInfo>>();
        private readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();
        private readonly SemaphoreSlim _Loading = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _Validating = new SemaphoreSlim(2, 2);
        private LoadedSuites? _BuiltIn = null;

        /// <summary>
        /// Seconds after which a validation stops.
        /// </summary>
        internal const int ValidationSeconds = 60;

        /// <summary>
        /// Changes of the tests that ship with Waffle.
        /// </summary>
        internal FactoryTests Factory { get; }

        /// <summary>
        /// Numbers of cases.
        /// </summary>
        internal TestPlans Plans { get; }

        /// <summary>
        /// Graders, checkers and generators.
        /// </summary>
        internal WaffleEvaluator Evaluator
        {
            get { return _Evaluator; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="content">Content store.</param>
        /// <param name="settings">Settings with the upload limit.</param>
        /// <param name="changes">Change log.</param>
        /// <param name="shipped">Packs that ship with Waffle.</param>
        public CatalogService(IDatabase database, ContentStore content, RestSettings settings, ChangeLog changes, ShippedPacks shipped)
        {
            _Shipped = Require.NotNull(shipped, nameof(shipped));
            _Database = Require.NotNull(database, nameof(database));
            _Content = Require.NotNull(content, nameof(content));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Changes = Require.NotNull(changes, nameof(changes));
            Factory = new FactoryTests(_Database, this);
            Plans = new TestPlans(_Evaluator);
        }

        /// <summary>
        /// Make the stored built-in suite match the library.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SeedAsync(CancellationToken token = default)
        {
            List<UploadFile> documents = (await new EmbeddedSuiteSource().ReadAllAsync(token).ConfigureAwait(false)).Select(d => new UploadFile { Path = d.Path, Content = d.Content }).ToList();
            FileSet files = FileSet.FromUpload(documents, Int64.MaxValue);
            Suite? stored = await BuiltInSuiteAsync(token).ConfigureAwait(false);
            if (stored != null && stored.Hash == files.Hash) return;
            LoadedSuites loaded = await BuiltInAsync(token).ConfigureAwait(false);
            Suite suite = stored ?? new Suite { BuiltIn = true, Name = "Waffle" };
            suite.Description = "The suites that ship with Waffle.";
            suite.Valid = true;
            Describe(suite, files, new SuiteInspection { SuiteCount = loaded.Suites.Count, ItemCount = loaded.Suites.Sum(s => s.Suite.Templates.Count), Dimensions = loaded.Suites.Select(s => s.Suite.Dimension).Distinct().OrderBy(DimensionCatalog.IndexOf).ToList() });
            await StoreAsync(suite, files, stored == null, token).ConfigureAwait(false);
        }

        /// <summary>List dimensions.</summary>
        /// <param name="query">Page and search.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<DimensionInfo>> ListDimensionsAsync(EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(query, nameof(query));
            LoadedSuites loaded = await BuiltInAsync(token).ConfigureAwait(false);
            List<DimensionInfo> all = DimensionCatalog.Dimensions.Select(d => new DimensionInfo
            {
                Id = d.Id,
                Name = d.Name,
                Description = d.Description,
                CalibrationScored = d.CalibrationScored,
                Groups = DimensionCatalog.PresetNames.Where(p => DimensionCatalog.GetPreset(p)?.Contains(d.Id) == true).ToList(),
                TemplateCount = loaded.Suites.Where(s => s.Suite.Dimension == d.Id).Sum(s => s.Suite.Templates.Count)
            }).ToList();
            return Page(all, query, d => d.Id + "\n" + d.Name + "\n" + d.Description);
        }

        /// <summary>List graders.</summary>
        /// <param name="query">Page and search.</param>
        /// <returns>Page.</returns>
        public EnumerationResult<GraderInfo> ListGraders(EnumerationQuery query)
        {
            Require.NotNull(query, nameof(query));
            return Page(_Evaluator.Graders.Types.Select(t => new GraderInfo { Id = t, Kind = t == "rubric" ? "judged" : "mechanical" }).ToList(), query, g => g.Id);
        }

        /// <summary>List recorded fields.</summary>
        /// <param name="filter">Filter.</param>
        /// <returns>Page.</returns>
        public EnumerationResult<TelemetryField> ListTelemetryFields(TelemetryFieldFilter filter)
        {
            Require.NotNull(filter, nameof(filter));
            return Page(TelemetryFields.All.Where(f => filter.RecordKind == null || f.RecordKind == filter.RecordKind).ToList(), filter, f => f.Name + "\n" + f.RecordKind + "\n" + f.Description);
        }

        /// <summary>List templates.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<TemplateInfo>> ListTemplatesAsync(Caller caller, TemplateFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            List<Suite> suites = new List<Suite>();
            if (filter.SuiteId != null) suites.Add(await ReadSuiteAsync(caller, filter.SuiteId, token).ConfigureAwait(false));
            else if (filter.Origin == TestOriginEnum.Own || filter.Origin == TestOriginEnum.All) suites = await OwnSuitesAsync(caller.Scope, token).ConfigureAwait(false);
            if (filter.SuiteId == null && filter.Origin != TestOriginEnum.Own) suites.Insert(0, await BuiltInSuiteAsync(token).ConfigureAwait(false) ?? new Suite { BuiltIn = true, Name = "Waffle" });
            List<TemplateInfo> all = new List<TemplateInfo>();
            foreach (Suite suite in suites) all.AddRange(suite.BuiltIn ? await FactoryListAsync(caller, suite, token).ConfigureAwait(false) : await TemplatesAsync(suite, token).ConfigureAwait(false));
            all = all.Where(t => (filter.Enabled == null || t.Enabled == filter.Enabled) && (filter.Changed == null || t.Changed == filter.Changed) && (filter.MinCases == null || t.CaseCount >= filter.MinCases) && (filter.MaxCases == null || t.CaseCount <= filter.MaxCases)).ToList();
            all = all.Where(t => (filter.Dimension == null || t.Dimension == filter.Dimension) && (filter.SubDimension == null || t.SubDimension == filter.SubDimension) && (filter.Kind == null || t.Kind == filter.Kind)).ToList();
            return Page(all, filter, t => t.Id + "\n" + t.Description);
        }

        /// <summary>Generate sample cases of a template.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Template id.</param>
        /// <param name="request">Seed, number and suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cases.</returns>
        public async Task<TemplatePreviewResponse> PreviewAsync(Caller caller, string id, TemplatePreviewRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            List<string> suiteIds = Input.Texts(request.SuiteIds, new List<string>(), "suiteIds");
            List<ISuiteSource> sources = await SourcesAsync(caller, suiteIds, token).ConfigureAwait(false);
            FactoryLayer layer = await Factory.ReadAsync(caller.Scope.TenantId ?? caller.Tenant.Id, token).ConfigureAwait(false);
            bool changed = request.FactoryTests != FactoryTestsEnum.Original && layer.Changes.ContainsKey(id);
            if (changed && layer.Problems.TryGetValue(id, out string? broken)) throw ServerException.Invalid("factoryTests", "invalid", "Your change of this test cannot be used any more: " + broken);
            if (changed) sources.Add(new StoredSuiteSource(TestSets.ChangesName, TestSets.Files(new List<StoredTestChange> { layer.Changes[id] })));
            LoadedSuites loaded = await LoadAsync(sources, token).ConfigureAwait(false);
            LoadedSuite? suite = loaded.Suites.FirstOrDefault(s => s.Suite.Templates.Any(t => t.Id == id));
            if (suite == null) throw ServerException.NotFound("template", id);
            int seed = request.Seed ?? 1;
            bool enabled = suite.Suite.Templates.First(t => t.Id == id).IsEnabled;
            Selection selection = new Selection { Requested = id, Templates = new List<string> { id }, Dimensions = new List<string> { suite.Suite.Dimension } };
            List<CaseInstance> cases;
            try
            {
                // A test that is off has a preview too.
                cases = enabled ? _Evaluator.GenerateCases(loaded, selection, request.Variants ?? 1, seed, Int32.MaxValue)
                    : _Evaluator.ListCases(loaded, id, request.Variants ?? 1, seed, Int32.MaxValue).Where(c => c.Enabled && !c.LeftOut).Select(c => c.Case).ToList();
            }
            catch (SuiteValidationException e)
            {
                throw new ServerException(ErrorCodes.ValidationFailed, e.Message, null, null, e);
            }
            return new TemplatePreviewResponse
            {
                TemplateId = id,
                Seed = seed,
                FactoryTests = request.FactoryTests ?? (layer.Changes.Count > 0 ? FactoryTestsEnum.Changed : FactoryTestsEnum.Original),
                Changed = changed,
                Enabled = enabled,
                Cases = cases.Take(20).Select(TestText.Preview).ToList()
            };
        }

        /// <summary>
        /// Load the built-in suites with stored ones beside them.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteIds">Stored suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suites.</returns>
        /// <exception cref="ServerException"><c>notFound</c>, or <c>validationFailed</c> when a suite cannot be loaded.</exception>
        public async Task<LoadedSuites> LoadAsync(Caller caller, IReadOnlyList<string> suiteIds, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(suiteIds, nameof(suiteIds));
            return await LoadAsync(await SourcesAsync(caller, suiteIds, token).ConfigureAwait(false), token).ConfigureAwait(false);
        }

        private async Task<LoadedSuites> LoadAsync(List<ISuiteSource> sources, CancellationToken token)
        {
            if (sources.Count < 1) return await BuiltInAsync(token).ConfigureAwait(false);
            try
            {
                return await _Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = sources }, token).ConfigureAwait(false);
            }
            catch (SuiteValidationException e)
            {
                throw new ServerException(ErrorCodes.ValidationFailed, e.Message, null, null, e).Field("suiteIds", "invalid", e.Message);
            }
        }

        /// <summary>
        /// Library sources of stored suites. The built-in suite needs none.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suiteIds">Stored suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sources.</returns>
        public Task<List<ISuiteSource>> SourcesAsync(Caller caller, IReadOnlyList<string> suiteIds, CancellationToken token = default)
        {
            Require.NotNull(suiteIds, nameof(suiteIds));
            return SourcesAsync(Require.NotNull(caller, nameof(caller)).Scope, suiteIds, token);
        }

        /// <summary>
        /// Library sources of stored suites, for background work.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="suiteIds">Stored suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sources.</returns>
        public async Task<List<ISuiteSource>> SourcesAsync(TenantScope scope, IReadOnlyList<string> suiteIds, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(suiteIds, nameof(suiteIds));
            return TestSets.Sources(await SetsAsync(scope, scope.TenantId ?? "none", suiteIds, token).ConfigureAwait(false));
        }

        // Own suites as they are now, each as a set that a run can keep.
        internal async Task<List<TestSet>> SetsAsync(TenantScope scope, string tenantId, IReadOnlyList<string> suiteIds, CancellationToken token)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotBlank(tenantId, nameof(tenantId));
            Require.NotNull(suiteIds, nameof(suiteIds));
            List<TestSet> ret = new List<TestSet>();
            foreach (string id in suiteIds.Distinct())
            {
                Suite suite = await _Database.Suites.ReadAsync(scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("suite", id);
                if (suite.BuiltIn) continue;
                SuiteContent content = await ContentAsync(scope, suite, token).ConfigureAwait(false);
                // Without a test there is nothing to add, and phrase lists alone would change how built-in tests are scored without a trace in the report.
                if (content.HasDocuments) ret.Add(TestSets.Create(tenantId, SourceName(suite), content.Texts));
            }
            return ret;
        }

        /// <summary>List suites.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Suite>> ListSuitesAsync(Caller caller, SuiteFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Suites.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        public async Task<Suite> ReadSuiteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Suites.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("suite", id);
        }

        /// <summary>Store a suite sent as a list of files.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite. A suite with errors is stored too, with <c>valid</c> false.</returns>
        public Task<Suite> CreateSuiteAsync(Caller caller, SuiteRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            List<UploadFile> files = Required(request.Files);
            return CreateSuiteAsync(caller, request.Name, request.Description, files.Count < 1 ? FileSet.Empty() : FileSet.FromUpload(files, _Settings.MaxUploadBytes), token);
        }

        /// <summary>Store a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="name">Name.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="files">Files. None make an empty suite, to which tests can be added.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        public async Task<Suite> CreateSuiteAsync(Caller caller, string? name, string? description, FileSet files, CancellationToken token = default)
        {
            Require.NotNull(files, nameof(files));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Suite ret = new Suite { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Name(name, null), Description = Input.KeepOptional(description, null) };
            Describe(ret, files, await InspectSuiteAsync(files, files.Files.Count < 1, token).ConfigureAwait(false));
            await StoreAsync(ret, files, true, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "suite", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        public async Task<Suite> UpdateSuiteAsync(Caller caller, string id, SuiteRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Suite ret = await OwnSuiteAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            FileSet? files = request.Files == null ? null : FileSet.FromUpload(request.Files, _Settings.MaxUploadBytes);
            if (files != null) Describe(ret, files, await InspectSuiteAsync(files, false, token).ConfigureAwait(false));
            ret.UpdatedUtc = Require.Now();
            await StoreAsync(ret, files, false, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "suite", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteSuiteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Suite suite = await OwnSuiteAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Suites.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "suite", "deleted", id, suite.Name, suite.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Validate files of a suite without storing them.</summary>
        /// <param name="request">Files.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome.</returns>
        public async Task<ValidationResponse> ValidateSuiteAsync(SuiteRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            return Response(await InspectSuiteAsync(FileSet.FromUpload(Required(request.Files), _Settings.MaxUploadBytes), false, token).ConfigureAwait(false));
        }

        /// <summary>Validate a stored suite again.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome.</returns>
        public async Task<ValidationResponse> ValidateSuiteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Suite suite = await ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
            if (suite.BuiltIn) return new ValidationResponse { Valid = true, ItemCount = suite.TemplateCount };
            SuiteContent content = await ContentAsync(caller.Scope, suite, token).ConfigureAwait(false);
            // A suite that is valid without a document lost its last test in the editor. An upload without one never was.
            SuiteInspection found = await InspectSuiteAsync(content.Texts, suite.Valid, token).ConfigureAwait(false);
            return Response(found);
        }

        /// <summary>List files of a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page without content.</returns>
        public async Task<EnumerationResult<SuiteFile>> ListSuiteFilesAsync(Caller caller, string id, SuiteFileFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(filter, nameof(filter));
            await ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
            filter.ParentId = id;
            return await _Database.SuiteFiles.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
        }

        /// <summary>Read a file of a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="fileId">File.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>File with content.</returns>
        public async Task<SuiteFile> ReadSuiteFileAsync(Caller caller, string id, string fileId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(fileId, nameof(fileId));
            await ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
            SuiteFile? ret = await _Database.SuiteFiles.ReadAsync(caller.Scope, fileId, token).ConfigureAwait(false);
            return ret != null && ret.SuiteId == id ? ret : throw ServerException.NotFound("file", fileId);
        }

        /// <summary>
        /// The content hash by which runners know a pack, from the stored files. It equals Pack.Hash, but a record that an
        /// earlier version wrote can hold another one, and a wrong hash must never look approved.
        /// </summary>
        /// <param name="pack">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>SHA-256 as 64 hexadecimal digits.</returns>
        internal async Task<string> RunnerHashAsync(Pack pack, CancellationToken token = default)
        {
            return (await OutlineAsync(pack, token).ConfigureAwait(false)).Hash;
        }

        /// <summary>
        /// The tasks and the hash of a pack, from the stored files.
        /// </summary>
        /// <param name="pack">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outline.</returns>
        internal async Task<PackOutline> OutlineAsync(Pack pack, CancellationToken token = default)
        {
            Require.NotNull(pack, nameof(pack));
            string key = pack.Id + ":" + pack.Hash;
            if (_Outlines.TryGetValue(key, out PackOutline? known)) return known;
            TaskPack loaded = (await PackContentAsync(TenantScope.For(pack.TenantId), pack, token).ConfigureAwait(false)).Loaded;
            PackOutline ret = new PackOutline(loaded, RunnerPackFiles.Sha256(loaded));
            _Outlines[key] = ret;
            return ret;
        }

        /// <summary>List packs.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<Pack>> ListPacksAsync(Caller caller, PackFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            PackOriginEnum origin = filter.Origin ?? PackOriginEnum.Own;
            if (origin == PackOriginEnum.Own) return await _Database.Packs.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
            List<Pack> all = new List<Pack>();
            if (origin == PackOriginEnum.All)
            {
                PackFilter own = new PackFilter { Language = filter.Language, Valid = filter.Valid, Search = filter.Search, Ordering = filter.Ordering, CreatedAfterUtc = filter.CreatedAfterUtc, CreatedBeforeUtc = filter.CreatedBeforeUtc, MaxResults = EnumerationQuery.MaxPageSize };
                do
                {
                    EnumerationResult<Pack> page = await _Database.Packs.EnumerateAsync(caller.Scope, own, false, token).ConfigureAwait(false);
                    all.AddRange(page.Objects);
                    own.ContinuationToken = page.ContinuationToken;
                }
                while (own.ContinuationToken != null);
            }
            // They came with the program, so the time when they were stored says nothing. They follow by name.
            IEnumerable<Pack> shipped = (await _Shipped.ListAsync(token).ConfigureAwait(false)).Where(p => (filter.Language == null || p.Language == filter.Language) && (filter.Valid == null || p.Valid == filter.Valid) && (filter.Search == null || (p.Name + "\n" + p.Description).Contains(filter.Search, StringComparison.OrdinalIgnoreCase)));
            all.AddRange(filter.Ordering == EnumerationOrderEnum.NameDescending ? shipped.OrderByDescending(p => p.Name, StringComparer.OrdinalIgnoreCase) : shipped.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase));
            return EnumerationResult<Pack>.FromList(all, filter);
        }

        /// <summary>Read a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        public async Task<Pack> ReadPackAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return (await _Shipped.FindAsync(id, token).ConfigureAwait(false))?.Pack ?? await _Database.Packs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("pack", id);
        }

        /// <summary>
        /// Read a pack that the caller may change.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        /// <exception cref="ServerException"><c>accessDenied</c>, <c>notFound</c> or <c>builtIn</c>.</exception>
        internal async Task<Pack> OwnPackAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Pack ret = await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            return ret.BuiltIn ? throw new ServerException(ErrorCodes.BuiltIn, "Packs that ship with Waffle cannot be changed. Make a copy and change that.") : ret;
        }

        /// <summary>
        /// A pack with its files, also a shipped one.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        internal async Task<PackContent> PackContentAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            return await _Shipped.FindAsync(id, token).ConfigureAwait(false) ?? await PackContentAsync(caller.Scope, await ReadPackAsync(caller, id, token).ConfigureAwait(false), token).ConfigureAwait(false);
        }

        /// <summary>
        /// A stored pack with its files. The record and the files belong together, also when somebody changes the pack at the same time.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="pack">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        internal async Task<PackContent> PackContentAsync(TenantScope scope, Pack pack, CancellationToken token)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(pack, nameof(pack));
            for (int attempt = 1; ; attempt++)
            {
                string key = pack.Id + ":" + pack.Hash;
                if (_Packs.TryGetValue(key, out PackContent? known) && known.Pack.UpdatedUtc == pack.UpdatedUtc) return known;
                List<PackFile> rows = new List<PackFile>();
                PackFileFilter filter = new PackFileFilter { ParentId = pack.Id, MaxResults = EnumerationQuery.MaxPageSize };
                do
                {
                    EnumerationResult<PackFile> page = await _Database.PackFiles.EnumerateAsync(scope, filter, true, token).ConfigureAwait(false);
                    rows.AddRange(page.Objects);
                    filter.ContinuationToken = page.ContinuationToken;
                }
                while (filter.ContinuationToken != null);
                PackContent ret = new PackContent(pack, FileSet.Stored(await BytesAsync(pack, rows, token).ConfigureAwait(false), _Settings.MaxUploadBytes), rows.ToDictionary(f => f.Path, f => f.Id, StringComparer.Ordinal));
                bool same = RunnerPackFiles.Sha256(ret.Loaded) == pack.Hash;
                if (!same)
                {
                    Pack now = await _Database.Packs.ReadAsync(scope, pack.Id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("pack", pack.Id);
                    bool changed = now.Hash != pack.Hash;
                    if (attempt > 20) throw new ServerException(ErrorCodes.Conflict, "The pack changes all the time. Try again.");
                    pack = now;
                    // The same record twice with other files is a record of an earlier version, which made the hash in another way.
                    if (changed || attempt < 2) continue;
                }
                if (ret.Files.SizeBytes > _KeptPackBytes) return ret;
                if (_Packs.Count >= _KeptPacks) _Packs.Clear();
                _Packs[key] = ret;
                return ret;
            }
        }

        private async Task<List<KeyValuePair<string, byte[]>>> BytesAsync(Pack pack, List<PackFile> rows, CancellationToken token)
        {
            List<KeyValuePair<string, byte[]>> ret = new List<KeyValuePair<string, byte[]>>();
            foreach (PackFile file in rows)
            {
                using Stream content = _Content.Open(pack.TenantId, file.Hash) ?? throw new ServerException(ErrorCodes.ContentExpired, "The file " + file.Path + " of the pack " + pack.Name + " is missing.");
                using MemoryStream copy = new MemoryStream();
                await content.CopyToAsync(copy, token).ConfigureAwait(false);
                ret.Add(new KeyValuePair<string, byte[]>(file.Path, copy.ToArray()));
            }
            return ret;
        }

        /// <summary>
        /// Store a changed pack.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="old">Pack as it was read.</param>
        /// <param name="changed">Pack with other files.</param>
        /// <param name="name">Display name.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The pack as it is stored.</returns>
        /// <exception cref="ServerException"><c>conflict</c> when the pack changed since it was read.</exception>
        internal async Task<PackContent> StoreAsync(Caller caller, PackContent old, PackContent changed, string name, string? description, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(old, nameof(old));
            Require.NotNull(changed, nameof(changed));
            // Another object, because the old one can still be in use.
            Pack pack = new Pack { Id = old.Pack.Id, TenantId = old.Pack.TenantId, Name = Require.NotBlank(name, nameof(name)), Description = description, CreatedUtc = old.Pack.CreatedUtc, UpdatedUtc = Require.Now() };
            Describe(pack, changed.Files, PackInspector.Inspect(changed.Loaded));
            await StoreAsync(pack, changed.Files, false, old, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "pack", "updated", pack.Id, pack.Name, pack.TenantId, token).ConfigureAwait(false);
            return await PackContentAsync(TenantScope.For(pack.TenantId), pack, token).ConfigureAwait(false);
        }

        /// <summary>Store a pack sent as a list of files.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        public Task<Pack> CreatePackAsync(Caller caller, PackRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            // A pack without files is one to fill in the editor.
            List<UploadFile> sent = Required(request.Files);
            FileSet files = sent.Count < 1 ? PackService.Empty(Name(request.Name, null), _Settings.MaxUploadBytes) : FileSet.FromUpload(sent, _Settings.MaxUploadBytes);
            return CreatePackAsync(caller, request.Name, request.Description, files, token);
        }

        /// <summary>Store a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="name">Name, or null for the name in the pack.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="files">Files.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack. A pack with errors is stored too, with <c>valid</c> false.</returns>
        public Task<Pack> CreatePackAsync(Caller caller, string? name, string? description, FileSet files, CancellationToken token = default)
        {
            Require.NotNull(files, nameof(files));
            Require.NotNull(caller, nameof(caller));
            return CreatePackAsync(caller, name, description, files, null, token);
        }

        /// <summary>
        /// Store a pack.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="name">Name, or null for the name in the pack.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="files">Files.</param>
        /// <param name="tenantId">Tenant that a caller of every tenant did not have to name, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        internal async Task<Pack> CreatePackAsync(Caller caller, string? name, string? description, FileSet files, string? tenantId, CancellationToken token)
        {
            Require.NotNull(files, nameof(files));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            SuiteInspection found = PackInspector.Inspect(files);
            Pack ret = new Pack { TenantId = caller.Scope.TenantId ?? tenantId ?? await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Name(name, found.Name), Description = Input.KeepOptional(description, null) };
            Describe(ret, files, found);
            await StoreAsync(ret, files, true, null, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "pack", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack.</returns>
        public async Task<Pack> UpdatePackAsync(Caller caller, string id, PackRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Pack ret = await OwnPackAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            FileSet? files = request.Files == null ? null : FileSet.FromUpload(request.Files, _Settings.MaxUploadBytes);
            if (files != null) Describe(ret, files, PackInspector.Inspect(files));
            ret.UpdatedUtc = Require.Now();
            await StoreAsync(ret, files, false, null, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "pack", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeletePackAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Pack pack = await OwnPackAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Packs.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Database.Payloads.ReleaseOwnerAsync("pack", id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "pack", "deleted", id, pack.Name, pack.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Validate files of a pack without storing them.</summary>
        /// <param name="request">Files.</param>
        /// <returns>Outcome.</returns>
        public ValidationResponse ValidatePack(PackRequest request)
        {
            Require.NotNull(request, nameof(request));
            return Response(PackInspector.Inspect(FileSet.FromUpload(Required(request.Files), _Settings.MaxUploadBytes)));
        }

        /// <summary>Outcome of the validation of a stored pack, whose files cannot change without a new validation.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome.</returns>
        public async Task<ValidationResponse> ValidatePackAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Pack pack = await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            return new ValidationResponse { Valid = pack.Valid, Errors = pack.Errors, ItemCount = pack.TaskCount };
        }

        /// <summary>List files of a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<PackFile>> ListPackFilesAsync(Caller caller, string id, PackFileFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(filter, nameof(filter));
            PackContent? shipped = await _Shipped.FindAsync(id, token).ConfigureAwait(false);
            if (shipped != null) return Page(ShippedPacks.FilesOf(shipped), filter, f => f.Path);
            await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            filter.ParentId = id;
            return await _Database.PackFiles.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
        }

        /// <summary>Read a file of a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Pack.</param>
        /// <param name="fileId">File.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>File.</returns>
        public async Task<PackFile> ReadPackFileAsync(Caller caller, string id, string fileId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(fileId, nameof(fileId));
            PackContent? shipped = await _Shipped.FindAsync(id, token).ConfigureAwait(false);
            if (shipped != null) return ShippedPacks.FilesOf(shipped).FirstOrDefault(f => f.Id == fileId) ?? throw ServerException.NotFound("file", fileId);
            await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            PackFile? ret = await _Database.PackFiles.ReadAsync(caller.Scope, fileId, token).ConfigureAwait(false);
            return ret != null && ret.PackId == id ? ret : throw ServerException.NotFound("file", fileId);
        }

        internal static EnumerationResult<T> Page<T>(List<T> all, EnumerationQuery query, Func<T, string> text) where T : class
        {
            return EnumerationResult<T>.FromList(query.Search == null ? all : all.Where(i => text(i).Contains(query.Search, StringComparison.OrdinalIgnoreCase)).ToList(), query);
        }

        private static string SourceName(Suite suite)
        {
            return "suite " + suite.Name;
        }

        private static string Name(string? name, string? fallback)
        {
            string ret = Input.Text(name ?? fallback, "name", true)!;
            return ret.Length > 128 ? throw ServerException.Invalid("name", "tooLong", "`name` may have at most 128 characters.") : ret;
        }

        private static List<UploadFile> Required(List<UploadFile>? files)
        {
            return files ?? throw ServerException.Invalid("files", "required", "`files` is required.");
        }

        private static ValidationResponse Response(SuiteInspection found)
        {
            return new ValidationResponse { Valid = found.Errors.Count < 1, Errors = found.Errors.Take(_MaxErrors).ToList(), Warnings = found.Warnings.Take(_MaxErrors).ToList(), ItemCount = found.ItemCount };
        }

        private static void Describe(Suite suite, FileSet files, SuiteInspection found)
        {
            Describe(suite, files.Hash, files.Files.Count, files.SizeBytes, found);
        }

        private static void Describe(Suite suite, string hash, int count, long size, SuiteInspection found)
        {
            suite.Hash = hash;
            suite.FileCount = count;
            suite.SizeBytes = size;
            suite.SuiteCount = found.SuiteCount;
            suite.TemplateCount = found.ItemCount;
            suite.Dimensions = found.Dimensions;
            suite.Errors = found.Errors.Take(_MaxErrors).ToList();
            suite.Valid = found.Errors.Count < 1;
        }

        /// <summary>
        /// Write into a record what its files say.
        /// </summary>
        /// <param name="pack">Record.</param>
        /// <param name="files">Files.</param>
        /// <param name="found">What the validation found.</param>
        internal static void Describe(Pack pack, FileSet files, SuiteInspection found)
        {
            Require.NotNull(pack, nameof(pack));
            Require.NotNull(files, nameof(files));
            Require.NotNull(found, nameof(found));
            // The hash that waffle pack and a runner show for the same files, because people approve a pack by it.
            pack.Hash = found.Hash ?? files.Hash;
            pack.FileCount = files.Files.Count;
            pack.SizeBytes = files.SizeBytes;
            pack.TaskCount = found.ItemCount;
            pack.Version = found.Version;
            pack.Language = found.Language;
            pack.Errors = found.Errors.Take(_MaxErrors).ToList();
            pack.Valid = found.Errors.Count < 1;
        }

        /// <summary>
        /// The suites of Waffle.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suites.</returns>
        internal async Task<LoadedSuites> BuiltInAsync(CancellationToken token)
        {
            if (_BuiltIn != null) return _BuiltIn;
            await _Loading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                return _BuiltIn ??= await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            }
            finally
            {
                _Loading.Release();
            }
        }

        internal async Task<Suite?> BuiltInSuiteAsync(CancellationToken token)
        {
            return (await _Database.Suites.EnumerateAsync(TenantScope.All, new SuiteFilter { BuiltIn = true, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
        }

        /// <summary>
        /// Read a suite that the caller may change.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        /// <exception cref="ServerException"><c>accessDenied</c>, <c>notFound</c> or <c>builtIn</c>.</exception>
        internal async Task<Suite> OwnSuiteAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Suite ret = await ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
            return ret.BuiltIn ? throw new ServerException(ErrorCodes.BuiltIn, "Built-in suites cannot be changed.") : ret;
        }

        private async Task StoreAsync(Suite suite, FileSet? files, bool create, CancellationToken token)
        {
            WriteBatch batch = new WriteBatch();
            if (create) batch.Add(new List<Suite> { suite });
            // Without files only the name changes. What a test editor stored since the suite was read stays.
            else if (files == null) batch.Step(sql => TableSql.UpdateAsync(sql, TableRegistry.For<Suite>(), suite, _Contents));
            else batch.Update(suite);
            if (files != null)
            {
                if (!create) batch.DeleteChildren<SuiteFile>(suite.Id);
                batch.Add(files.Files.Select(f => new SuiteFile { TenantId = suite.TenantId, SuiteId = suite.Id, Path = f.Key, Hash = FileSet.HashOf(f.Value), SizeBytes = f.Value.LongLength, Content = files.Text(f.Key) }).ToList());
            }
            await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
        }

        private async Task StoreAsync(Pack pack, FileSet? files, bool create, PackContent? old, CancellationToken token)
        {
            WriteBatch batch = new WriteBatch();
            if (create) batch.Add(new List<Pack> { pack });
            // Without files only the name changes. What an editor stored since the pack was read stays.
            else if (files == null) batch.Step(sql => TableSql.UpdateAsync(sql, TableRegistry.For<Pack>(), pack, _PackContents));
            else if (old == null) batch.Update(pack);
            else
            {
                batch.Step(async sql =>
                {
                    // The first write of the transaction, so nobody can change the pack after this comparison.
                    int same = await sql.ExecuteAsync("UPDATE packs SET hash = @p0 WHERE id = @p1 AND hash = @p2", pack.Hash, pack.Id, old.Pack.Hash).ConfigureAwait(false);
                    if (same < 1) throw PackService.Changed();
                });
                batch.Update(pack);
            }
            if (files != null)
            {
                PayloadBatch payloads = new PayloadBatch(_Content, pack.TenantId, null);
                List<PackFile> rows = new List<PackFile>();
                foreach (KeyValuePair<string, byte[]> file in files.Files)
                {
                    string payload = await payloads.AddAsync(file.Value, "application/octet-stream", "content", "pack", pack.Id, file.Key.Length > 128 ? file.Key.Substring(0, 128) : file.Key, token).ConfigureAwait(false);
                    PackFile row = new PackFile { TenantId = pack.TenantId, PackId = pack.Id, Path = file.Key, Hash = FileSet.HashOf(file.Value), SizeBytes = file.Value.LongLength, PayloadId = payload };
                    // A link to a file stays right while other parts of the pack change.
                    if (old != null && old.Ids.TryGetValue(file.Key, out string? id)) row.Id = id;
                    rows.Add(row);
                }
                if (!create)
                {
                    batch.DeleteChildren<PackFile>(pack.Id);
                    batch.ReleaseOwner("pack", pack.Id);
                }
                payloads.AddTo(batch);
                batch.Add(rows);
            }
            await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
        }

        private Task<SuiteInspection> InspectSuiteAsync(FileSet files, bool allowEmpty, CancellationToken token)
        {
            return InspectSuiteAsync(files.Files.Keys.ToDictionary(p => p, files.Text), allowEmpty, token);
        }

        /// <summary>
        /// Validate and self-test the files of a suite.
        /// </summary>
        /// <param name="texts">Texts by path.</param>
        /// <param name="allowEmpty">Whether a suite without a document is valid.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What was found.</returns>
        internal async Task<SuiteInspection> InspectSuiteAsync(Dictionary<string, string> texts, bool allowEmpty, CancellationToken token)
        {
            Require.NotNull(texts, nameof(texts));
            SuiteInspection ret = new SuiteInspection();
            foreach (string path in texts.Keys.Where(p => !p.EndsWith(".json", StringComparison.OrdinalIgnoreCase))) ret.Warnings.Add(path + " is not a .json file and is used only as a fixture.");
            StoredSuiteSource source = new StoredSuiteSource("upload", texts);
            bool finished = await LimitedAsync(async limit =>
            {
                try
                {
                    LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = new List<ISuiteSource> { source } }, limit).ConfigureAwait(false);
                    List<LoadedSuite> own = loaded.Suites.Where(s => s.Source == source.Name).ToList();
                    ret.SuiteCount = own.Count;
                    ret.ItemCount = own.Sum(s => s.Suite.Templates.Count);
                    ret.Dimensions = own.Select(s => s.Suite.Dimension).Distinct().OrderBy(DimensionCatalog.IndexOf).ToList();
                    if (own.Count < 1)
                    {
                        if (!allowEmpty) ret.Errors.Add("There is no suite document. A suite is a .json file with schemaVersion, id, version, dimension and templates.");
                        return;
                    }
                    Selection selection = new Selection { Templates = own.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToList(), Dimensions = ret.Dimensions };
                    List<CaseInstance> cases = _Evaluator.GenerateCases(loaded, selection, 3, 1234, Int32.MaxValue);
                    ret.Errors.AddRange(await _Evaluator.SelfTestAsync(cases, loaded.Phrases, limit).ConfigureAwait(false));
                }
                catch (WaffleException e)
                {
                    ret.Errors.AddRange(e.Message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                }
            }, token).ConfigureAwait(false);
            if (!finished) ret.Errors.Add("The validation took longer than " + ValidationSeconds + " seconds.");
            return ret;
        }

        /// <summary>
        /// Do work that plays tests, at most two at once and each for a limited time.
        /// </summary>
        /// <param name="work">Work. Its token is cancelled when the time is over.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the time was over.</returns>
        internal async Task<bool> LimitedAsync(Func<CancellationToken, Task> work, CancellationToken token)
        {
            Require.NotNull(work, nameof(work));
            await _Validating.WaitAsync(token).ConfigureAwait(false);
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(ValidationSeconds));
            try
            {
                await work(limit.Token).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                return false;
            }
            finally
            {
                _Validating.Release();
            }
        }

        /// <summary>
        /// An own suite with its files. The record and the files belong together, also when somebody changes the suite at the same time.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="suite">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        internal async Task<SuiteContent> ContentAsync(TenantScope scope, Suite suite, CancellationToken token)
        {
            Require.NotNull(scope, nameof(scope));
            Require.NotNull(suite, nameof(suite));
            for (int attempt = 1; ; attempt++)
            {
                List<SuiteFile> files = new List<SuiteFile>();
                SuiteFileFilter filter = new SuiteFileFilter { ParentId = suite.Id, MaxResults = EnumerationQuery.MaxPageSize };
                do
                {
                    EnumerationResult<SuiteFile> page = await _Database.SuiteFiles.EnumerateAsync(scope, filter, true, token).ConfigureAwait(false);
                    files.AddRange(page.Objects);
                    filter.ContinuationToken = page.ContinuationToken;
                }
                while (filter.ContinuationToken != null);
                SuiteContent ret = new SuiteContent(suite, files);
                if (ret.Hash == suite.Hash) return ret;
                Suite now = await _Database.Suites.ReadAsync(scope, suite.Id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("suite", suite.Id);
                // The same record twice with other files is a record of somebody else's making. Its files are what counts.
                if (now.Hash == suite.Hash && attempt > 1) return ret;
                if (attempt > 20) throw new ServerException(ErrorCodes.Conflict, "The suite changes all the time. Try again.");
                suite = now;
            }
        }

        /// <summary>
        /// Own suites of tenants, the newest first.
        /// </summary>
        /// <param name="scope">Tenants.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suites.</returns>
        internal async Task<List<Suite>> OwnSuitesAsync(TenantScope scope, CancellationToken token)
        {
            Require.NotNull(scope, nameof(scope));
            List<Suite> ret = new List<Suite>();
            SuiteFilter filter = new SuiteFilter { BuiltIn = false, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<Suite> page = await _Database.Suites.EnumerateAsync(scope, filter, false, token).ConfigureAwait(false);
                ret.AddRange(page.Objects.Where(s => !s.BuiltIn));
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return ret;
        }

        /// <summary>
        /// Templates of a suite, also of one that is not valid.
        /// </summary>
        /// <param name="suite">Suite.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Templates by dimension. The list belongs to the caller, its entries do not.</returns>
        internal async Task<List<TemplateInfo>> TemplatesAsync(Suite suite, CancellationToken token)
        {
            Require.NotNull(suite, nameof(suite));
            string key = suite.Id + ":" + suite.Hash + ":" + suite.Name;
            if (_Lists.TryGetValue(key, out List<TemplateInfo>? known)) return new List<TemplateInfo>(known);
            List<TemplateInfo> ret = new List<TemplateInfo>();
            if (suite.BuiltIn)
            {
                foreach (LoadedSuite document in (await BuiltInAsync(token).ConfigureAwait(false)).Suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
                {
                    foreach (CaseTemplate template in document.Suite.Templates)
                    {
                        TemplateInfo info = Info(suite, document.Suite.Id, document.Suite.Version, document.Source);
                        info.Id = template.Id;
                        info.Dimension = document.Suite.Dimension;
                        info.SubDimension = template.SubDimension;
                        info.Kind = template.Kind;
                        info.Description = template.Description;
                        info.Requires = template.Requires;
                        info.Generator = template.Generator;
                        info.Graders = template.Graders?.Select(g => g.Type).Distinct().ToList() ?? new List<string>();
                        ret.Add(info);
                    }
                }
            }
            else
            {
                SuiteContent content = await ContentAsync(suite.TenantId == null ? TenantScope.All : TenantScope.For(suite.TenantId), suite, token).ConfigureAwait(false);
                foreach (SuiteText document in content.Documents.OrderBy(d => DimensionCatalog.IndexOf(d.Dimension) < 0 ? Int32.MaxValue : DimensionCatalog.IndexOf(d.Dimension)).ThenBy(d => d.Path, StringComparer.Ordinal))
                {
                    foreach (StoredTest test in document.Tests)
                    {
                        TemplateInfo info = Info(suite, document.SuiteId, document.Version, SourceName(suite));
                        info.Id = test.Id;
                        info.Dimension = document.Dimension;
                        info.SubDimension = test.Definition.SubDimension;
                        info.Kind = test.Definition.Kind;
                        info.Description = test.Definition.Description;
                        info.Requires = test.Definition.Requires;
                        info.Generator = test.Generator;
                        info.Graders = test.Definition.Graders?.Select(g => g.Type).Distinct().ToList() ?? new List<string>();
                        info.Editable = test.EditBlock == null;
                        info.CasesEditable = test.Error == null;
                        info.TestHash = TestSpot.HashOf(test.Json.GetRawText());
                        info.Enabled = test.Definition.Enabled ?? true;
                        info.CaseCount = info.CasesEditable && info.Enabled ? CountOf(suite, document, test, content) : 0;
                        ret.Add(info);
                    }
                }
                key = suite.Id + ":" + content.Suite.Hash + ":" + suite.Name;
            }
            if (_Lists.Count >= _KeptLists) _Lists.Clear();
            _Lists[key] = ret;
            return new List<TemplateInfo>(ret);
        }

        /// <summary>
        /// Store another text of one file of a suite.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="old">Suite as it was read.</param>
        /// <param name="content">Suite with the change.</param>
        /// <param name="path">Changed file.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The suite as it is stored.</returns>
        /// <exception cref="ServerException"><c>validationFailed</c> when it is too large, <c>conflict</c> when the suite changed since it was read.</exception>
        internal async Task<SuiteContent> StoreAsync(Caller caller, SuiteContent old, SuiteContent content, string path, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(old, nameof(old));
            Require.NotNull(content, nameof(content));
            Require.NotBlank(path, nameof(path));
            if (!old.Files.ContainsKey(path) && !content.Files.ContainsKey(path)) throw new ArgumentException("Neither suite has the file.", nameof(path));
            return (await StoreAsync(caller, new List<SuiteEdit> { new SuiteEdit(old, content) }, new List<TestChangeEdit>(), null, token).ConfigureAwait(false))[0];
        }

        /// <summary>
        /// The tenant whose tests a change belongs to.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant id.</returns>
        internal Task<string> WriteTenantAsync(Caller caller, CancellationToken token)
        {
            return WriteTenant.FindAsync(_Database, caller, token);
        }

        /// <summary>
        /// Store changes of several suites and of tests that ship with Waffle, all or none.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="suites">Own suites, each once.</param>
        /// <param name="changes">Changes of tests that ship with Waffle, each test once.</param>
        /// <param name="tenantId">Tenant of the changes. Needed when there are any.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The suites as they are stored, in the same order.</returns>
        /// <exception cref="ServerException"><c>conflict</c>: somebody changed one of them since it was read.</exception>
        internal async Task<List<SuiteContent>> StoreAsync(Caller caller, IReadOnlyList<SuiteEdit> suites, IReadOnlyList<TestChangeEdit> changes, string? tenantId, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(suites, nameof(suites));
            Require.NotNull(changes, nameof(changes));
            if (changes.Count > 0) Require.NotBlank(tenantId, nameof(tenantId));
            WriteBatch batch = new WriteBatch();
            List<SuiteContent> ret = new List<SuiteContent>();
            foreach (SuiteEdit edit in suites)
            {
                SuiteContent content = edit.Changed;
                long size = content.Files.Values.Sum(f => f.SizeBytes);
                List<SuiteFile> added = content.Files.Values.Where(f => !edit.Old.Files.TryGetValue(f.Path, out SuiteFile? known) || known.Id != f.Id).ToList();
                List<SuiteFile> gone = edit.Old.Files.Values.Where(f => !content.Files.TryGetValue(f.Path, out SuiteFile? known) || known.Id != f.Id).ToList();
                if (added.Count > 0 && (size > _Settings.MaxUploadBytes || content.Files.Count > FileSet.MaxFiles)) throw ServerException.Invalid(TestInspector.Root, "tooLong", "With this test the suite is larger than " + _Settings.MaxUploadBytes + " bytes.");
                SuiteInspection found = await InspectSuiteAsync(content.Texts, true, token).ConfigureAwait(false);
                if (edit.MustStayValid && edit.Old.Suite.Valid && found.Errors.Count > 0) throw ServerException.Invalid("targetSuiteId", "invalid", "The suite would no longer be valid: " + String.Join(" ", found.Errors.Take(3)));
                Suite old = edit.Old.Suite;
                // Another object, because the old one can still be in use.
                Suite suite = new Suite { Id = old.Id, TenantId = old.TenantId, Name = old.Name, Description = old.Description, CreatedUtc = old.CreatedUtc, UpdatedUtc = Require.Now() };
                Describe(suite, content.Hash, content.Files.Count, size, found);
                ret.Add(new SuiteContent(suite, content.Files.Values));
                batch.Step(async sql =>
                {
                    // The first write of the suite, so nobody can change it after this comparison.
                    int same = await sql.ExecuteAsync("UPDATE suites SET hash = @p0 WHERE id = @p1 AND hash = @p2", suite.Hash, suite.Id, old.Hash).ConfigureAwait(false);
                    if (same < 1) throw TestService.Changed();
                    await TableSql.UpdateAsync(sql, TableRegistry.For<Suite>(), suite, _Texts).ConfigureAwait(false);
                    foreach (SuiteFile file in gone) await sql.ExecuteAsync("DELETE FROM suite_files WHERE id = @p0", file.Id).ConfigureAwait(false);
                });
                batch.Add(added);
            }
            if (changes.Count > 0) batch.Step(sql => StoreAsync(sql, changes, tenantId!));
            try
            {
                await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
            }
            catch (ServerException e) when (e.Code == ErrorCodes.Conflict && e.Fields.Count < 1 && changes.Count > 0)
            {
                // Somebody changed the same test for the first time at the same moment.
                throw TestDraft.Changed("testHash");
            }
            foreach (SuiteContent stored in ret) await _Changes.RecordAsync(caller, "suite", "updated", stored.Suite.Id, stored.Suite.Name, stored.Suite.TenantId, token).ConfigureAwait(false);
            if (changes.Count > 0)
            {
                Suite? builtIn = await BuiltInSuiteAsync(token).ConfigureAwait(false);
                if (builtIn != null) await _Changes.RecordAsync(caller, "suite", "updated", builtIn.Id, builtIn.Name, tenantId, token).ConfigureAwait(false);
            }
            return ret;
        }

        private static async Task StoreAsync(SqlSession sql, IReadOnlyList<TestChangeEdit> changes, string tenantId)
        {
            foreach (TestChangeEdit edit in changes.OrderBy(c => c.TestId, StringComparer.Ordinal))
            {
                if (edit.OldHash != null)
                {
                    int same = await sql.ExecuteAsync("DELETE FROM test_changes WHERE tenant_id = @p0 AND test_id = @p1 AND hash = @p2", tenantId, edit.TestId, edit.OldHash).ConfigureAwait(false);
                    if (same < 1) throw TestDraft.Changed("testHash");
                }
                if (edit.Changed != null) await TableSql.InsertAsync(sql, TableRegistry.For<StoredTestChange>(), new List<StoredTestChange> { edit.Changed }).ConfigureAwait(false);
            }
            if (changes.All(c => c.Changed == null)) return;
            long size = await sql.ScalarAsync("SELECT CAST(COALESCE(SUM(size_chars), 0) AS BIGINT) FROM test_changes WHERE tenant_id = @p0", new object?[] { tenantId }).ConfigureAwait(false);
            if (size > TestLimits.MaxChanges) throw ServerException.Invalid(TestInspector.Root, "tooLong", "All changes of tests that ship with Waffle may have " + TestLimits.MaxChanges.ToString("N0", CultureInfo.InvariantCulture) + " characters together, and with this one they have " + size.ToString("N0", CultureInfo.InvariantCulture) + ". Restore the original of a test that you no longer need.");
        }

        // Without the phrase lists of Waffle, which do not decide how many cases there are.
        private int CountOf(Suite suite, SuiteText document, StoredTest test, SuiteContent content)
        {
            TestPlace place = content.Place(document.SuiteId.Length < 1 ? "suite" : document.SuiteId, document.Path, new PhraseBook(new Dictionary<string, List<string>>()));
            LoadedSuites loaded = TestChecker.Parse(TestText.Plain(test.Json), document.Dimension, place, new List<string>());
            return Plans.Of(suite.Id + "\nlist\n" + document.Dimension + "\n" + TestSpot.HashOf(test.Json.GetRawText()), loaded, 1).GetValueOrDefault(test.Id)?.Cases ?? 0;
        }

        // The tests that ship with Waffle as the tenant of the caller has them.
        private async Task<List<TemplateInfo>> FactoryListAsync(Caller caller, Suite suite, CancellationToken token)
        {
            FactoryLayer layer = await Factory.ReadAsync(caller.Scope.TenantId ?? caller.Tenant.Id, token).ConfigureAwait(false);
            Dictionary<string, CaseTemplate> now = layer.Loaded.Suites.SelectMany(s => s.Suite.Templates).ToDictionary(t => t.Id, StringComparer.Ordinal);
            Dictionary<string, string> hashes = (await Factory.DocumentsAsync(token).ConfigureAwait(false)).SelectMany(d => d.Tests).ToDictionary(t => t.Id, t => TestSpot.HashOf(t.Json.GetRawText()), StringComparer.Ordinal);
            List<TemplateInfo> ret = new List<TemplateInfo>();
            foreach (TemplateInfo known in await TemplatesAsync(suite, token).ConfigureAwait(false))
            {
                StoredTestChange? change = layer.Changes.GetValueOrDefault(known.Id);
                CaseTemplate template = now[known.Id];
                ret.Add(new TemplateInfo
                {
                    Id = known.Id, Dimension = known.Dimension, SubDimension = known.SubDimension, Kind = known.Kind, Suite = known.Suite, SuiteVersion = known.SuiteVersion, Source = known.Source, Description = template.Description,
                    Requires = known.Requires, Generator = known.Generator, Graders = known.Graders, SuiteId = known.SuiteId, SuiteName = known.SuiteName, BuiltIn = true, CasesEditable = true, Changed = change != null, Enabled = template.IsEnabled,
                    TestHash = change?.Hash ?? hashes.GetValueOrDefault(known.Id) ?? "", CaseCount = template.IsEnabled ? Plans.Of(layer, known.Dimension, 1).GetValueOrDefault(known.Id)?.Cases ?? 0 : 0
                });
            }
            return ret;
        }

        private static TemplateInfo Info(Suite suite, string document, int version, string source)
        {
            return new TemplateInfo { Suite = document, SuiteVersion = version, Source = source, SuiteId = suite.Id, SuiteName = suite.Name, BuiltIn = suite.BuiltIn };
        }
    }
}
