namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Runner.Policy;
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
        private const int _ValidationSeconds = 60;
        private readonly IDatabase _Database;
        private readonly ContentStore _Content;
        private readonly ConcurrentDictionary<string, PackOutline> _Outlines = new ConcurrentDictionary<string, PackOutline>();
        private readonly RestSettings _Settings;
        private readonly ChangeLog _Changes;
        private readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();
        private readonly SemaphoreSlim _Loading = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _Validating = new SemaphoreSlim(2, 2);
        private LoadedSuites? _BuiltIn = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="content">Content store.</param>
        /// <param name="settings">Settings with the upload limit.</param>
        /// <param name="changes">Change log.</param>
        public CatalogService(IDatabase database, ContentStore content, RestSettings settings, ChangeLog changes)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Content = Require.NotNull(content, nameof(content));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Changes = Require.NotNull(changes, nameof(changes));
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
            List<LoadedSuite> suites;
            if (filter.SuiteId == null)
            {
                suites = (await BuiltInAsync(token).ConfigureAwait(false)).Suites;
            }
            else
            {
                Suite suite = await ReadSuiteAsync(caller, filter.SuiteId, token).ConfigureAwait(false);
                suites = suite.BuiltIn ? (await BuiltInAsync(token).ConfigureAwait(false)).Suites : (await LoadAsync(caller, new List<string> { suite.Id }, token).ConfigureAwait(false)).Suites.Where(s => s.Source == SourceName(suite)).ToList();
            }
            List<TemplateInfo> all = new List<TemplateInfo>();
            foreach (LoadedSuite suite in suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
            {
                if (filter.Dimension != null && suite.Suite.Dimension != filter.Dimension) continue;
                foreach (CaseTemplate template in suite.Suite.Templates)
                {
                    if (filter.SubDimension != null && template.SubDimension != filter.SubDimension) continue;
                    if (filter.Kind != null && template.Kind != filter.Kind) continue;
                    all.Add(new TemplateInfo
                    {
                        Id = template.Id,
                        Dimension = suite.Suite.Dimension,
                        SubDimension = template.SubDimension,
                        Kind = template.Kind,
                        Suite = suite.Suite.Id,
                        SuiteVersion = suite.Suite.Version,
                        Source = suite.Source,
                        Description = template.Description,
                        Requires = template.Requires,
                        Generator = template.Generator,
                        Graders = template.Graders?.Select(g => g.Type).Distinct().ToList() ?? new List<string>()
                    });
                }
            }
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
            LoadedSuites loaded = await LoadAsync(caller, Input.Texts(request.SuiteIds, new List<string>(), "suiteIds"), token).ConfigureAwait(false);
            LoadedSuite? suite = loaded.Suites.FirstOrDefault(s => s.Suite.Templates.Any(t => t.Id == id));
            if (suite == null) throw ServerException.NotFound("template", id);
            int seed = request.Seed ?? 1;
            Selection selection = new Selection { Requested = id, Templates = new List<string> { id }, Dimensions = new List<string> { suite.Suite.Dimension } };
            List<CaseInstance> cases;
            try
            {
                cases = _Evaluator.GenerateCases(loaded, selection, request.Variants ?? 1, seed, Int32.MaxValue);
            }
            catch (SuiteValidationException e)
            {
                throw new ServerException(ErrorCodes.ValidationFailed, e.Message, null, null, e);
            }
            return new TemplatePreviewResponse
            {
                TemplateId = id,
                Seed = seed,
                Cases = cases.Take(20).Select(c => new TemplatePreviewCase
                {
                    CaseId = c.CaseId,
                    Variant = c.Variant,
                    System = c.Sessions.FirstOrDefault()?.System,
                    Prompts = c.Sessions.SelectMany(s => s.Turns).Select(t => t.User).ToList(),
                    Parameters = c.Parameters,
                    Reference = c.Sessions.LastOrDefault()?.Turns.LastOrDefault()?.Reference.Text
                }).ToList()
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
            List<ISuiteSource> sources = await SourcesAsync(caller, suiteIds, token).ConfigureAwait(false);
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
            List<ISuiteSource> ret = new List<ISuiteSource>();
            foreach (string id in suiteIds.Distinct())
            {
                Suite suite = await _Database.Suites.ReadAsync(scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("suite", id);
                if (suite.BuiltIn) continue;
                Dictionary<string, string> files = new Dictionary<string, string>();
                SuiteFileFilter filter = new SuiteFileFilter { ParentId = id, MaxResults = EnumerationQuery.MaxPageSize };
                do
                {
                    EnumerationResult<SuiteFile> page = await _Database.SuiteFiles.EnumerateAsync(scope, filter, true, token).ConfigureAwait(false);
                    foreach (SuiteFile file in page.Objects) files[file.Path] = file.Content ?? "";
                    filter.ContinuationToken = page.ContinuationToken;
                }
                while (filter.ContinuationToken != null);
                ret.Add(new StoredSuiteSource(SourceName(suite), files));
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
            return CreateSuiteAsync(caller, request.Name, request.Description, FileSet.FromUpload(Required(request.Files), _Settings.MaxUploadBytes), token);
        }

        /// <summary>Store a suite.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="name">Name.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="files">Files.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Suite.</returns>
        public async Task<Suite> CreateSuiteAsync(Caller caller, string? name, string? description, FileSet files, CancellationToken token = default)
        {
            Require.NotNull(files, nameof(files));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Suite ret = new Suite { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Name(name, null), Description = Input.KeepOptional(description, null) };
            Describe(ret, files, await InspectSuiteAsync(files, token).ConfigureAwait(false));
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
            if (files != null) Describe(ret, files, await InspectSuiteAsync(files, token).ConfigureAwait(false));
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
            return Response(await InspectSuiteAsync(FileSet.FromUpload(Required(request.Files), _Settings.MaxUploadBytes), token).ConfigureAwait(false));
        }

        /// <summary>Validate a stored suite again and store the outcome.</summary>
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
            StoredSuiteSource source = (StoredSuiteSource)(await SourcesAsync(caller, new List<string> { id }, token).ConfigureAwait(false))[0];
            SuiteInspection found = await InspectSuiteAsync(FileSet.FromUpload((await source.ReadAllAsync(token).ConfigureAwait(false)).Select(d => new UploadFile { Path = d.Path, Content = d.Content }).ToList(), Int64.MaxValue), token).ConfigureAwait(false);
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
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            PackFileFilter filter = new PackFileFilter { ParentId = pack.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<PackFile> page = await _Database.PackFiles.EnumerateAsync(TenantScope.For(pack.TenantId), filter, true, token).ConfigureAwait(false);
                foreach (PackFile file in page.Objects)
                {
                    using Stream content = _Content.Open(pack.TenantId, file.Hash) ?? throw new ServerException(ErrorCodes.ContentExpired, "The file " + file.Path + " of the pack " + pack.Name + " is missing.");
                    using MemoryStream copy = new MemoryStream();
                    await content.CopyToAsync(copy, token).ConfigureAwait(false);
                    files[file.Path] = copy.ToArray();
                }
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            TaskPack loaded = TaskPackLoader.FromFiles(files);
            PackOutline ret = new PackOutline(loaded, RunnerPackFiles.Sha256(loaded));
            _Outlines[key] = ret;
            return ret;
        }

        /// <summary>List packs.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Pack>> ListPacksAsync(Caller caller, PackFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Packs.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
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
            return await _Database.Packs.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("pack", id);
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
            return CreatePackAsync(caller, request.Name, request.Description, FileSet.FromUpload(Required(request.Files), _Settings.MaxUploadBytes), token);
        }

        /// <summary>Store a pack.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="name">Name, or null for the name in the pack.</param>
        /// <param name="description">Description, or null.</param>
        /// <param name="files">Files.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pack. A pack with errors is stored too, with <c>valid</c> false.</returns>
        public async Task<Pack> CreatePackAsync(Caller caller, string? name, string? description, FileSet files, CancellationToken token = default)
        {
            Require.NotNull(files, nameof(files));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            SuiteInspection found = PackInspector.Inspect(files);
            Pack ret = new Pack { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Name(name, found.Name), Description = Input.KeepOptional(description, null) };
            Describe(ret, files, found);
            await StoreAsync(ret, files, true, token).ConfigureAwait(false);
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
            Pack ret = await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            FileSet? files = request.Files == null ? null : FileSet.FromUpload(request.Files, _Settings.MaxUploadBytes);
            if (files != null) Describe(ret, files, PackInspector.Inspect(files));
            ret.UpdatedUtc = Require.Now();
            await StoreAsync(ret, files, false, token).ConfigureAwait(false);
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
            Pack pack = await ReadPackAsync(caller, id, token).ConfigureAwait(false);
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
            await ReadPackAsync(caller, id, token).ConfigureAwait(false);
            PackFile? ret = await _Database.PackFiles.ReadAsync(caller.Scope, fileId, token).ConfigureAwait(false);
            return ret != null && ret.PackId == id ? ret : throw ServerException.NotFound("file", fileId);
        }

        private static EnumerationResult<T> Page<T>(List<T> all, EnumerationQuery query, Func<T, string> text) where T : class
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
            suite.Hash = files.Hash;
            suite.FileCount = files.Files.Count;
            suite.SizeBytes = files.SizeBytes;
            suite.SuiteCount = found.SuiteCount;
            suite.TemplateCount = found.ItemCount;
            suite.Dimensions = found.Dimensions;
            suite.Errors = found.Errors.Take(_MaxErrors).ToList();
            suite.Valid = found.Errors.Count < 1;
        }

        private static void Describe(Pack pack, FileSet files, SuiteInspection found)
        {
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

        private async Task<LoadedSuites> BuiltInAsync(CancellationToken token)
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

        private async Task<Suite?> BuiltInSuiteAsync(CancellationToken token)
        {
            return (await _Database.Suites.EnumerateAsync(TenantScope.All, new SuiteFilter { BuiltIn = true, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
        }

        private async Task<Suite> OwnSuiteAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Suite ret = await ReadSuiteAsync(caller, id, token).ConfigureAwait(false);
            return ret.BuiltIn ? throw new ServerException(ErrorCodes.BuiltIn, "Built-in suites cannot be changed.") : ret;
        }

        private async Task StoreAsync(Suite suite, FileSet? files, bool create, CancellationToken token)
        {
            WriteBatch batch = new WriteBatch();
            if (create) batch.Add(new List<Suite> { suite });
            else batch.Update(suite);
            if (files != null)
            {
                if (!create) batch.DeleteChildren<SuiteFile>(suite.Id);
                batch.Add(files.Files.Select(f => new SuiteFile { TenantId = suite.TenantId, SuiteId = suite.Id, Path = f.Key, Hash = FileSet.HashOf(f.Value), SizeBytes = f.Value.LongLength, Content = files.Text(f.Key) }).ToList());
            }
            await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
        }

        private async Task StoreAsync(Pack pack, FileSet? files, bool create, CancellationToken token)
        {
            WriteBatch batch = new WriteBatch();
            if (create) batch.Add(new List<Pack> { pack });
            else batch.Update(pack);
            if (files != null)
            {
                PayloadBatch payloads = new PayloadBatch(_Content, pack.TenantId, null);
                List<PackFile> rows = new List<PackFile>();
                foreach (KeyValuePair<string, byte[]> file in files.Files)
                {
                    string payload = await payloads.AddAsync(file.Value, "application/octet-stream", "content", "pack", pack.Id, file.Key.Length > 128 ? file.Key.Substring(0, 128) : file.Key, token).ConfigureAwait(false);
                    rows.Add(new PackFile { TenantId = pack.TenantId, PackId = pack.Id, Path = file.Key, Hash = FileSet.HashOf(file.Value), SizeBytes = file.Value.LongLength, PayloadId = payload });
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

        private async Task<SuiteInspection> InspectSuiteAsync(FileSet files, CancellationToken token)
        {
            SuiteInspection ret = new SuiteInspection();
            Dictionary<string, string> texts = new Dictionary<string, string>();
            foreach (string path in files.Files.Keys)
            {
                texts[path] = files.Text(path);
                if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) ret.Warnings.Add(path + " is not a .json file and is used only as a fixture.");
            }
            StoredSuiteSource source = new StoredSuiteSource("upload", texts);
            await _Validating.WaitAsync(token).ConfigureAwait(false);
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(_ValidationSeconds));
            try
            {
                LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = new List<ISuiteSource> { source } }, limit.Token).ConfigureAwait(false);
                List<LoadedSuite> own = loaded.Suites.Where(s => s.Source == source.Name).ToList();
                ret.SuiteCount = own.Count;
                ret.ItemCount = own.Sum(s => s.Suite.Templates.Count);
                ret.Dimensions = own.Select(s => s.Suite.Dimension).Distinct().OrderBy(DimensionCatalog.IndexOf).ToList();
                if (own.Count < 1)
                {
                    ret.Errors.Add("There is no suite document. A suite is a .json file with schemaVersion, id, version, dimension and templates.");
                    return ret;
                }
                Selection selection = new Selection { Templates = own.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToList(), Dimensions = ret.Dimensions };
                List<CaseInstance> cases = _Evaluator.GenerateCases(loaded, selection, 3, 1234, Int32.MaxValue);
                ret.Errors.AddRange(await _Evaluator.SelfTestAsync(cases, loaded.Phrases, limit.Token).ConfigureAwait(false));
            }
            catch (WaffleException e)
            {
                ret.Errors.AddRange(e.Message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                ret.Errors.Add("The validation took longer than " + _ValidationSeconds + " seconds.");
            }
            finally
            {
                _Validating.Release();
            }
            return ret;
        }
    }
}
