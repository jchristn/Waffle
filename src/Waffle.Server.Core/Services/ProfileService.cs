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
    using Waffle.Configuration;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Stored run profiles and the settings they resolve to.
    /// </summary>
    public sealed class ProfileService
    {
        private readonly IDatabase _Database;
        private readonly ChangeLog _Changes;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="changes">Change log.</param>
        public ProfileService(IDatabase database, ChangeLog changes)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Changes = Require.NotNull(changes, nameof(changes));
        }

        /// <summary>
        /// Make the stored built-in profiles match this version.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SeedAsync(CancellationToken token = default)
        {
            List<Profile> stored = (await _Database.Profiles.EnumerateAsync(TenantScope.All, new ProfileFilter { BuiltIn = true }, false, token).ConfigureAwait(false)).Objects;
            foreach (RunProfile profile in BuiltIn())
            {
                string document = RunProfileJson.Serialize(profile, false);
                Profile? row = stored.FirstOrDefault(p => p.Name == profile.Name);
                if (row != null && row.Hash == Tokens.Hash(document)) continue;
                bool create = row == null;
                row ??= new Profile { BuiltIn = true, Name = profile.Name };
                row.Description = profile.Description;
                Describe(row, document);
                row.UpdatedUtc = Require.Now();
                if (create) await _Database.Profiles.CreateAsync(row, token).ConfigureAwait(false);
                else await _Database.Profiles.UpdateAsync(row, token).ConfigureAwait(false);
            }
        }

        /// <summary>List profiles.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Profile>> ListAsync(Caller caller, ProfileFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Profiles.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a profile.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Profile.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Profile with its document.</returns>
        public async Task<Profile> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Profiles.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("profile", id);
        }

        /// <summary>Create a profile.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Profile.</returns>
        public async Task<Profile> CreateAsync(Caller caller, ProfileRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            if (request.Document == null) throw ServerException.Invalid("document", "required", "`document` is required.");
            RunProfile profile = Parse(request.Document.Value, "document");
            string name = Input.Text(request.Name ?? profile.Name, "name", true)!;
            if (name.Length > 128) throw ServerException.Invalid("name", "tooLong", "`name` may have at most 128 characters.");
            Profile ret = new Profile { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = name, Description = Input.KeepOptional(request.Description, profile.Description) };
            Describe(ret, RunProfileJson.Serialize(profile, false));
            await _Database.Profiles.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "profile", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a profile.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Profile.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Profile.</returns>
        public async Task<Profile> UpdateAsync(Caller caller, string id, ProfileRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Profile ret = await OwnAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            if (request.Document != null) Describe(ret, RunProfileJson.Serialize(Parse(request.Document.Value, "document"), false));
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Profiles.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("profile", id);
            await _Changes.RecordAsync(caller, "profile", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a profile.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Profile.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Profile profile = await OwnAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Profiles.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "profile", "deleted", id, profile.Name, profile.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Validate a document.</summary>
        /// <param name="request">Document.</param>
        /// <returns>Outcome.</returns>
        public static ValidationResponse Validate(ProfileRequest request)
        {
            Require.NotNull(request, nameof(request));
            if (request.Document == null) throw ServerException.Invalid("document", "required", "`document` is required.");
            List<string> problems = new List<string>();
            RunProfile? profile = RunProfileJson.TryParse(request.Document.Value.GetRawText(), problems);
            return new ValidationResponse { Valid = profile != null && problems.Count < 1, Errors = problems.Take(100).ToList(), ItemCount = profile == null ? 0 : Count(profile) };
        }

        /// <summary>
        /// Resolve every setting of a profile with its origin.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Profile, explicit settings and scope.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Settings of every step.</returns>
        public async Task<ProfileResolveResponse> ResolveAsync(Caller caller, ProfileResolveRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            RunProfile? profile = await FindAsync(caller, request.ProfileId, request.Document, "document", token).ConfigureAwait(false);
            RunSettings? settings = ParseSettings(request.Settings);
            bool scoped = request.Dimension != null || request.SubDimension != null || request.Template != null;
            List<SettingScopeRef>? scopes = scoped ? RunProfileResolver.CaseScopes(request.Dimension ?? "", request.SubDimension ?? "", request.Template ?? "") : null;
            string? scope = request.Template != null ? "template " + request.Template : request.SubDimension != null ? "sub-dimension " + request.SubDimension : request.Dimension != null ? "dimension " + request.Dimension : null;
            return new ProfileResolveResponse { Settings = Resolve(profile, settings, scopes, scope) };
        }

        /// <summary>
        /// Resolve every setting of every step.
        /// </summary>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="settings">Explicit settings, or null.</param>
        /// <param name="scopes">Scopes, or null for whole steps.</param>
        /// <param name="scope">Name of the scope for the result.</param>
        /// <returns>Settings.</returns>
        public static List<ResolvedSetting> Resolve(RunProfile? profile, RunSettings? settings, IReadOnlyList<SettingScopeRef>? scopes = null, string? scope = null)
        {
            List<ResolvedSetting> ret = new List<ResolvedSetting>();
            foreach (RunStepEnum step in Enum.GetValues<RunStepEnum>())
            {
                ResolvedSettings resolved = RunProfileResolver.Resolve(profile, settings, step, scopes);
                foreach (RunSettingDescriptor descriptor in RunSettingCatalog.All.Where(d => RunProfileResolver.Uses(d, step)))
                {
                    object? value = descriptor.Get(resolved.Values);
                    resolved.Origins.TryGetValue(descriptor.Name, out SettingOrigin? origin);
                    ret.Add(new ResolvedSetting
                    {
                        Step = RunProfileResolver.StepName(step),
                        Scope = scope,
                        Name = descriptor.Name,
                        Group = descriptor.Group,
                        Value = value == null ? null : RunSettingDescriptor.Format(value),
                        Origin = SettingOrigins.Of(origin),
                        OriginName = SettingOrigins.NameOf(origin),
                        Unit = String.IsNullOrEmpty(descriptor.Unit) ? null : descriptor.Unit,
                        AffectsResults = descriptor.AffectsResults
                    });
                }
            }
            return ret;
        }

        /// <summary>
        /// Find a stored profile or read a document.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Stored profile, or null.</param>
        /// <param name="document">Document, or null.</param>
        /// <param name="field">Name of the field that holds the document, for errors. Not blank.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Profile, or null when neither is given.</returns>
        public async Task<RunProfile?> FindAsync(Caller caller, string? id, JsonElement? document, string field, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotBlank(field, nameof(field));
            if (id != null && document != null) throw ServerException.Invalid("profileId", "invalid", "Send either a stored profile or a document.");
            if (document != null) return Parse(document.Value, field);
            return id == null ? null : Parse((await ReadAsync(caller, id, token).ConfigureAwait(false)).Document ?? throw new InvalidOperationException("The profile " + id + " has no document."), "profileId");
        }

        /// <summary>
        /// Read explicit run settings.
        /// </summary>
        /// <param name="settings">Settings, or null.</param>
        /// <returns>Settings, or null.</returns>
        /// <exception cref="ServerException"><c>profileInvalid</c>.</exception>
        public static RunSettings? ParseSettings(JsonElement? settings)
        {
            if (settings == null || settings.Value.ValueKind == JsonValueKind.Null || settings.Value.ValueKind == JsonValueKind.Undefined) return null;
            JsonObject document = new JsonObject { ["schemaVersion"] = "1.0", ["name"] = "settings", ["defaults"] = JsonNode.Parse(settings.Value.GetRawText()) };
            return Parse(document.ToJsonString(), "$.defaults", "settings").Defaults;
        }

        private static RunProfile Parse(JsonElement document, string field)
        {
            return Parse(document.GetRawText(), "$", field);
        }

        private static RunProfile Parse(string json, string root, string field)
        {
            List<string> problems = new List<string>();
            RunProfile? ret = RunProfileJson.TryParse(json, problems);
            if (ret != null && problems.Count < 1) return ret;
            // The parser names places in its document. The caller knows them by the fields that they sent.
            List<string> named = problems.Select(p => p.StartsWith(root, StringComparison.Ordinal) ? field + p.Substring(root.Length) : field + ": " + p).ToList();
            ServerException error = new ServerException(ErrorCodes.ProfileInvalid, "The run settings are not valid: " + String.Join(" ", named.Take(3)));
            foreach (string problem in named.Take(100)) error.Field(Place(problem), problem.Contains(": unknown ", StringComparison.Ordinal) ? "unknown" : "invalid", problem);
            throw error;
        }

        private static string Place(string problem)
        {
            // A name in brackets may hold a colon.
            bool quoted = false;
            for (int i = 0; i < problem.Length; i++)
            {
                if (String.CompareOrdinal(problem, i, "['", 0, 2) == 0) quoted = true;
                else if (String.CompareOrdinal(problem, i, "']", 0, 2) == 0) quoted = false;
                else if (problem[i] == ':' && !quoted) return problem.Substring(0, i);
            }
            return problem;
        }

        private static int Count(RunProfile profile)
        {
            return RunSettingCatalog.All.Count(d => d.Get(profile.Defaults) != null) + profile.Steps.Values.Sum(s => RunSettingCatalog.All.Count(d => d.Get(s.Settings) != null) + s.Scopes.Values.Sum(n => n.Values.Sum(v => RunSettingCatalog.All.Count(d => d.Get(v) != null))));
        }

        private static List<RunProfile> BuiltIn()
        {
            Dictionary<string, string> about = new Dictionary<string, string>
            {
                { "quick", "A smoke test: one trial and at least 40 cases for each dimension. It shows that a model and its setup work, and never gives a rank." },
                { "standard", "The usual depth: three trials and at least 60 cases for each dimension." },
                { "thorough", "Narrow intervals: five trials and at least 120 cases for each dimension." }
            };
            return about.Select(a => new RunProfile
            {
                Name = a.Key,
                Description = a.Value,
                Defaults = new RunSettings { Trials = CaseTargets.TrialsForDepth(a.Key), MinCases = CaseTargets.ForDepth(a.Key).MinPerDimension, MinCasesPerSubDimension = CaseTargets.ForDepth(a.Key).MinPerSubDimension }
            }).ToList();
        }

        private static void Describe(Profile profile, string document)
        {
            profile.Document = JsonDocument.Parse(document).RootElement.Clone();
            profile.Hash = Tokens.Hash(document);
        }

        private async Task<Profile> OwnAsync(Caller caller, string id, CancellationToken token)
        {
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Profile ret = await ReadAsync(caller, id, token).ConfigureAwait(false);
            return ret.BuiltIn ? throw new ServerException(ErrorCodes.BuiltIn, "Built-in profiles cannot be changed. Create a copy.") : ret;
        }
    }
}
