namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Net;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Endpoints;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Security;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using SubjectRequest = Waffle.Server.Core.Requests.SubjectRequest;

    /// <summary>
    /// Subjects, judges and secrets.
    /// </summary>
    public sealed class SubjectService
    {
        private static readonly string[] _Auths = new string[] { "default", "bearer", "header", "query", "none" };
        private readonly IDatabase _Database;
        private readonly SecretProtector _Protector;
        private readonly EndpointGuard _Guard;
        private readonly ConnectionCheck _Connection;
        private readonly IHttpTransport _Transport;
        private readonly ChangeLog _Changes;
        private readonly RunnerHub _Hub;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encryption.</param>
        /// <param name="guard">Endpoint checks.</param>
        /// <param name="transport">Connections to endpoints.</param>
        /// <param name="changes">Change log.</param>
        /// <param name="hub">Connected runners, for subjects the server cannot reach.</param>
        public SubjectService(IDatabase database, SecretProtector protector, EndpointGuard guard, IHttpTransport transport, ChangeLog changes, RunnerHub hub)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Protector = Require.NotNull(protector, nameof(protector));
            _Guard = Require.NotNull(guard, nameof(guard));
            _Connection = new ConnectionCheck(guard);
            _Transport = Require.NotNull(transport, nameof(transport));
            _Changes = Require.NotNull(changes, nameof(changes));
            _Hub = Require.NotNull(hub, nameof(hub));
        }

        /// <summary>List secrets, without values.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<Secret>> ListSecretsAsync(Caller caller, SecretFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            EnumerationResult<Secret> ret = await _Database.Secrets.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
            foreach (Secret secret in ret.Objects) secret.KeyState = _Protector.StateOf(secret.KeyId);
            return ret;
        }

        /// <summary>Read a secret, without its value.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Secret.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Secret.</returns>
        public async Task<Secret> ReadSecretAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Secret ret = await _Database.Secrets.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("secret", id);
            ret.KeyState = _Protector.StateOf(ret.KeyId);
            return ret;
        }

        /// <summary>Store a secret.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Secret, without its value.</returns>
        public async Task<Secret> CreateSecretAsync(Caller caller, SecretRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Secret ret = new Secret { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Input.Text(request.Name, "name", true)!, Description = Input.KeepOptional(request.Description, null) };
            SetValue(ret, request.Value ?? "", "`value` is required.");
            await _Database.Secrets.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "secret", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a secret.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Secret.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Secret, without its value.</returns>
        public async Task<Secret> UpdateSecretAsync(Caller caller, string id, SecretRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Secret ret = await ReadSecretAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Description = Input.KeepOptional(request.Description, ret.Description);
            if (request.Value != null)
            {
                SetValue(ret, request.Value, "`value` must not be empty. Leave it out to keep the stored value.");
            }
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Secrets.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("secret", id);
            await _Changes.RecordAsync(caller, "secret", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a secret that no subject uses.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Secret.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteSecretAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Secret secret = await ReadSecretAsync(caller, id, token).ConfigureAwait(false);
            Subject? user = (await _Database.Subjects.EnumerateAsync(TenantScope.For(secret.TenantId), new SubjectFilter { SecretId = id, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
            if (user != null) throw InUse("The subject " + user.Name + " uses this secret.", user.Id);
            await _Database.Secrets.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "secret", "deleted", id, secret.Name, secret.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>List subjects.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<Subject>> ListSubjectsAsync(Caller caller, SubjectFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            EnumerationResult<Subject> ret = await _Database.Subjects.EnumerateAsync(caller.Scope, filter, false, token).ConfigureAwait(false);
            foreach (Subject subject in ret.Objects) Hide(caller, subject);
            return ret;
        }

        /// <summary>Read a subject.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Subject.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Subject.</returns>
        public async Task<Subject> ReadSubjectAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            Subject ret = await _Database.Subjects.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("subject", id);
            Hide(caller, ret);
            return ret;
        }

        /// <summary>Create a subject.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Subject.</returns>
        public async Task<Subject> CreateSubjectAsync(Caller caller, SubjectRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Subject ret = new Subject { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = Input.Text(request.Name, "name", true)!, Provider = request.Provider == null ? "openai" : null };
            await ApplyAsync(ret, request, token).ConfigureAwait(false);
            await _Database.Subjects.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "subject", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a subject.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Subject.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Subject.</returns>
        public async Task<Subject> UpdateSubjectAsync(Caller caller, string id, SubjectRequest request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Subject ret = await ReadSubjectAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            await ApplyAsync(ret, request, token).ConfigureAwait(false);
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Subjects.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("subject", id);
            await _Changes.RecordAsync(caller, "subject", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a subject that no judge and no unfinished run uses.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Subject.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteSubjectAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Subject subject = await ReadSubjectAsync(caller, id, token).ConfigureAwait(false);
            TenantScope scope = TenantScope.For(subject.TenantId);
            Judge? judge = (await _Database.Judges.EnumerateAsync(scope, new JudgeFilter { SubjectId = id, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
            if (judge != null) throw InUse("The judge " + judge.Name + " uses this subject.", judge.Id);
            foreach (RunStateEnum state in Enum.GetValues<RunStateEnum>().Where(s => !RunStates.Ended.Contains(s)))
            {
                Run? run = (await _Database.Runs.EnumerateAsync(scope, new RunFilter { SubjectId = id, State = state, MaxResults = 1 }, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
                if (run != null) throw InUse("The run " + run.Name + " uses this subject and has not ended.", run.Id);
            }
            await _Database.Subjects.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "subject", "deleted", id, subject.Name, subject.TenantId, token).ConfigureAwait(false);
        }

        /// <summary>Ask a subject to introduce itself and to call a tool, and store the outcome.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Subject.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome. A failure of the endpoint is an outcome, not an exception.</returns>
        public async Task<SubjectTestResponse> TestSubjectAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Subject subject = await ReadSubjectAsync(caller, id, token).ConfigureAwait(false);
            SubjectTestResponse ret = await TryAsync(subject, token).ConfigureAwait(false);
            // The record may have changed while the request ran, so only the outcome is written to a fresh copy.
            Subject? stored = await _Database.Subjects.ReadAsync(caller.Scope, id, token).ConfigureAwait(false);
            if (stored != null)
            {
                stored.LastTestUtc = Require.Now();
                stored.LastTestSucceeded = ret.Succeeded;
                stored.LastTestMessage = ret.Message.Length > 1000 ? ret.Message.Substring(0, 1000) : ret.Message;
                await _Database.Subjects.UpdateAsync(stored, token).ConfigureAwait(false);
                await _Changes.RecordAsync(caller, "subject", "tested", id, stored.Name, stored.TenantId, token).ConfigureAwait(false);
            }
            return ret;
        }

        /// <summary>List the models an endpoint offers.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Subject.</param>
        /// <param name="query">Page and search.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<ModelInfo>> ListModelsAsync(Caller caller, string id, EnumerationQuery query, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Require.NotNull(query, nameof(query));
            Subject subject = await ReadSubjectAsync(caller, id, token).ConfigureAwait(false);
            return EnumerationResult<ModelInfo>.FromList(Models(await FindModelsAsync(subject, null, token).ConfigureAwait(false), query), query);
        }

        /// <summary>List the models of an endpoint that no subject is saved for yet. Nothing is stored.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Endpoint and its credentials.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The first models, as many as a page can have.</returns>
        public async Task<EnumerationResult<ModelInfo>> ListEndpointModelsAsync(Caller caller, SubjectModelsRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            string? key = request.ApiKey == null ? null : Input.Key(request.ApiKey);
            if (key != null && key.Length < 1) key = null;
            if (key != null && key.Any(Char.IsControl)) throw ServerException.Invalid("apiKey", "invalid", "`apiKey` has line breaks or other control characters.");
            if (key != null && !String.IsNullOrWhiteSpace(request.SecretId)) throw ServerException.Invalid("apiKey", "invalid", "Use either `apiKey` or `secretId`.");
            if (key != null && !String.IsNullOrWhiteSpace(request.KeyReference)) throw ServerException.Invalid("apiKey", "invalid", "Use either `apiKey` or `keyReference`.");
            // Checked as a subject would be, so that a list and the subject saved after it follow the same rules.
            Subject subject = new Subject { TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false), Name = "unsaved", Provider = request.Provider == null ? ApiProviderNames.OpenAi : null };
            await ApplyAsync(subject, new SubjectRequest
            {
                Access = SubjectAccessEnum.Api, Provider = request.Provider, Endpoint = Input.Text(request.Endpoint, "endpoint", true), Model = "unsaved", Auth = request.Auth, AuthHeader = request.AuthHeader,
                SecretId = request.SecretId, KeyReference = request.KeyReference, Headers = request.Headers, HeaderSecrets = request.HeaderSecrets, RunnerOnly = request.RunnerOnly
            }, token).ConfigureAwait(false);
            string? header = key == null ? null : KeyHeader(subject);
            if (header != null && subject.Headers.Keys.Concat(subject.HeaderSecrets.Keys).Contains(header, StringComparer.OrdinalIgnoreCase)) throw ServerException.Invalid("apiKey", "invalid", "The key is already sent in the header `" + header + "`.");
            EnumerationQuery query = new EnumerationQuery { MaxResults = EnumerationQuery.MaxPageSize };
            return EnumerationResult<ModelInfo>.FromList(Models(await FindModelsAsync(subject, key, token).ConfigureAwait(false), query), query);
        }

        private async Task<List<string>> FindModelsAsync(Subject subject, string? key, CancellationToken token)
        {
            if (subject.RunnerOnly || subject.Access != SubjectAccessEnum.Api) return await AskModelsAsync(subject, key, token).ConfigureAwait(false);
            SubjectSpec spec = await BuildSpecAsync(subject, token).ConfigureAwait(false);
            if (key != null) spec.ApiKey = key;
            // Somebody is waiting for the list, and an address that swallows connections would keep them for the whole limit of a request.
            if (Uri.TryCreate(subject.Endpoint, UriKind.Absolute, out Uri? address) && await _Connection.IsSilentAsync(address, token).ConfigureAwait(false))
            {
                throw new ServerException(ErrorCodes.EndpointFailed, "Nothing answered at this address within " + _Connection.Limit.TotalSeconds + " seconds.").With("reason", ModelListProblems.Unreachable);
            }
            try
            {
                return await ModelDiscovery.ListAsync(spec, name => null, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                throw new ServerException(ErrorCodes.SubjectInvalid, e.Message, null, null, e);
            }
            catch (WaffleException e)
            {
                throw FindBlocked(e) ?? new ServerException(ErrorCodes.EndpointFailed, Clean(e.Message, spec), null, null, e).With("reason", ModelListProblems.Of(e));
            }
        }

        /// <summary>
        /// Build the library's description of a subject, with its decrypted key. Never log or return the result.
        /// </summary>
        /// <param name="subject">Stored subject with <c>api</c> access.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Description that uses the guarded transport.</returns>
        /// <exception cref="ServerException"><c>subjectInvalid</c>: its secret is gone or cannot be decrypted.</exception>
        public async Task<SubjectSpec> BuildSpecAsync(Subject subject, CancellationToken token = default)
        {
            Require.NotNull(subject, nameof(subject));
            SubjectSpec ret = new SubjectSpec
            {
                Access = "api",
                Provider = subject.Provider ?? "openai",
                Endpoint = subject.Endpoint,
                Model = subject.Model ?? "",
                Auth = subject.Auth,
                AuthHeader = subject.AuthHeader,
                Headers = subject.Headers.Select(h => h.Key + ": " + h.Value).ToList(),
                TimeoutSeconds = subject.TimeoutSeconds,
                EnableTools = subject.EnableTools,
                Transport = _Transport
            };
            foreach (KeyValuePair<string, string> header in subject.HeaderSecrets)
            {
                string value = await DecryptAsync(subject, header.Value, "The secret for the header " + header.Key, token).ConfigureAwait(false);
                if (value.Length > 8192 || value.Any(Char.IsControl)) throw new ServerException(ErrorCodes.SubjectInvalid, "The secret for the header " + header.Key + " has line breaks or more than 8,192 characters and cannot be sent as a header.").With("reason", "secretUnusable");
                ret.Headers.Add(header.Key + ": " + value);
            }
            if (subject.SecretId != null) ret.ApiKey = await DecryptAsync(subject, subject.SecretId, "The secret of this subject", token).ConfigureAwait(false);
            return ret;
        }

        private static void Hide(Caller caller, Subject subject)
        {
            if (!caller.Allows(RoleEnum.TenantAdministrator)) subject.Headers = HeaderSecrecy.ForViewers(subject.Headers);
        }

        private async Task<string> DecryptAsync(Subject subject, string id, string what, CancellationToken token)
        {
            Secret secret = await _Database.Secrets.ReadAsync(TenantScope.For(subject.TenantId), id, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.SubjectInvalid, what + " no longer exists.").With("reason", "secretMissing");
            try
            {
                return _Protector.Unprotect(secret.ValueEncrypted, secret.TenantId, secret.Id);
            }
            catch (CryptographicException e)
            {
                throw new ServerException(ErrorCodes.SubjectInvalid, what + " cannot be decrypted with the current master key. Set `security.previousMasterKey` or store the value again.", null, null, e).With("reason", "secretUnreadable");
            }
        }

        /// <summary>List judges.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Judge>> ListJudgesAsync(Caller caller, JudgeFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Judges.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a judge.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Judge.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Judge.</returns>
        public async Task<Judge> ReadJudgeAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Judges.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("judge", id);
        }

        /// <summary>Create a judge.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Judge.</returns>
        public async Task<Judge> CreateJudgeAsync(Caller caller, JudgeRequestBody request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Judge ret = new Judge { TenantId = await WriteTenant.OfSubjectAsync(_Database, caller, request.SubjectId, token).ConfigureAwait(false), Name = Input.Text(request.Name, "name", true)!, SubjectId = Input.Text(request.SubjectId, "subjectId", true)! };
            await ApplyAsync(ret, request, token).ConfigureAwait(false);
            await _Database.Judges.CreateAsync(ret, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "judge", "created", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a judge.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Judge.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Judge.</returns>
        public async Task<Judge> UpdateJudgeAsync(Caller caller, string id, JudgeRequestBody request, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Judge ret = await ReadJudgeAsync(caller, id, token).ConfigureAwait(false);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.SubjectId = Input.Keep(request.SubjectId, ret.SubjectId, "subjectId");
            await ApplyAsync(ret, request, token).ConfigureAwait(false);
            ret.UpdatedUtc = Require.Now();
            if (!await _Database.Judges.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("judge", id);
            await _Changes.RecordAsync(caller, "judge", "updated", ret.Id, ret.Name, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a judge.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Judge.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteJudgeAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Judge judge = await ReadJudgeAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Judges.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "judge", "deleted", id, judge.Name, judge.TenantId, token).ConfigureAwait(false);
        }

        private static ServerException InUse(string message, string usedBy)
        {
            return new ServerException(ErrorCodes.InUse, message).With("usedBy", usedBy);
        }

        private static ServerException? FindBlocked(Exception exception)
        {
            for (Exception? e = exception; e != null; e = e.InnerException) if (e is ServerException server && server.Code == ErrorCodes.EndpointBlocked) return server;
            return null;
        }

        private static string Clean(string message, SubjectSpec spec)
        {
            string ret = Redactor.Text(message);
            if (!String.IsNullOrEmpty(spec.ApiKey)) ret = ret.Replace(spec.ApiKey, Redactor.Mask, StringComparison.Ordinal);
            // Short values, such as a version number, are no keys and would hide half of the message.
            foreach (string value in spec.Headers.Select(h => h.Substring(h.IndexOf(':', StringComparison.Ordinal) + 1).Trim()).Where(v => v.Length >= 8)) ret = ret.Replace(value, Redactor.Mask, StringComparison.Ordinal);
            return ret;
        }

        private void SetValue(Secret secret, string given, string missing)
        {
            string value = Input.Key(given);
            if (value.Length < 1) throw ServerException.Invalid("value", "required", missing);
            secret.ValueTrimmed = value.Length != given.Length;
            secret.ValueEncrypted = _Protector.Protect(value, secret.TenantId, secret.Id);
            secret.KeyId = _Protector.KeyId;
            secret.KeyState = _Protector.StateOf(secret.KeyId);
            secret.Last4 = value.Length >= 12 ? value.Substring(value.Length - 4) : null;
        }

        private async Task ApplyAsync(Subject subject, SubjectRequest request, CancellationToken token)
        {
            subject.Description = Input.KeepOptional(request.Description, subject.Description);
            subject.Access = request.Access ?? subject.Access;
            subject.Provider = Input.KeepOptional(request.Provider, subject.Provider)?.ToLowerInvariant();
            subject.Endpoint = Input.KeepOptional(request.Endpoint, subject.Endpoint);
            subject.Model = Input.KeepOptional(request.Model, subject.Model);
            subject.Auth = Input.KeepOptional(request.Auth, subject.Auth)?.ToLowerInvariant() ?? "default";
            subject.AuthHeader = Input.KeepOptional(request.AuthHeader, subject.AuthHeader);
            subject.SecretId = Input.KeepOptional(request.SecretId, subject.SecretId);
            subject.KeyReference = Input.KeepOptional(request.KeyReference, subject.KeyReference);
            subject.Headers = Trimmed(Input.Map(request.Headers, subject.Headers, "headers"));
            subject.HeaderSecrets = Trimmed(Input.Map(request.HeaderSecrets, subject.HeaderSecrets, "headerSecrets", 64));
            subject.TimeoutSeconds = request.TimeoutSeconds ?? subject.TimeoutSeconds;
            subject.EnableTools = request.EnableTools ?? subject.EnableTools;
            subject.Harness = Input.KeepOptional(request.Harness, subject.Harness);
            subject.Command = Input.KeepOptional(request.Command, subject.Command);
            subject.Hardware = Input.KeepOptional(request.Hardware, subject.Hardware);
            subject.RunnerOnly = subject.Access != SubjectAccessEnum.Api || (request.RunnerOnly ?? subject.RunnerOnly);
            subject.InputPricePerMillionTokens = request.InputPricePerMillionTokens ?? subject.InputPricePerMillionTokens;
            subject.OutputPricePerMillionTokens = request.OutputPricePerMillionTokens ?? subject.OutputPricePerMillionTokens;
            subject.Labels = Input.Map(request.Labels, subject.Labels, "labels");
            subject.Active = request.Active ?? subject.Active;

            if (subject.Access == SubjectAccessEnum.Harness) Input.Text(subject.Harness, "harness", true);
            if (subject.Access == SubjectAccessEnum.Command) Input.Text(subject.Command, "command", true);
            if (subject.Access == SubjectAccessEnum.Api)
            {
                Input.Text(subject.Model, "model", true);
                if (!ApiProviderNames.All.Contains(subject.Provider)) throw ServerException.Invalid("provider", "invalid", "`provider` must be openai, ollama, anthropic or gemini.");
            }
            if (!_Auths.Contains(subject.Auth)) throw ServerException.Invalid("auth", "invalid", "`auth` must be default, bearer, header, query or none.");
            if (subject.Auth == "header" && subject.AuthHeader == null) throw ServerException.Invalid("authHeader", "required", "`authHeader` is required when `auth` is header.");
            if (subject.AuthHeader != null && !IsHeaderName(subject.AuthHeader)) throw ServerException.Invalid("authHeader", "invalid", "`authHeader` is not a header name.");
            await CheckHeadersAsync(subject, token).ConfigureAwait(false);
            if (subject.KeyReference != null && !subject.RunnerOnly) throw ServerException.Invalid("keyReference", "invalid", "`keyReference` needs `runnerOnly`, because only a runner can read it.");
            if (subject.KeyReference != null && subject.SecretId != null) throw ServerException.Invalid("keyReference", "invalid", "Use either `keyReference` or `secretId`.");
            if (subject.Endpoint != null)
            {
                // A runner has its own network, so the server's rules about addresses do not apply there.
                if (subject.RunnerOnly) CheckForm(subject.Endpoint);
                else await _Guard.ResolveAsync(_Guard.CheckUrl(subject.Endpoint), token).ConfigureAwait(false);
            }
            if (subject.SecretId != null && await _Database.Secrets.ReadAsync(TenantScope.For(subject.TenantId), subject.SecretId, token).ConfigureAwait(false) == null) throw ServerException.Invalid("secretId", "notFound", "There is no such secret in this tenant.");
        }

        private static Dictionary<string, string> Trimmed(Dictionary<string, string> map)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> item in map) ret[Input.Key(item.Key)] = Input.Key(item.Value);
            return ret;
        }

        private async Task CheckHeadersAsync(Subject subject, CancellationToken token)
        {
            foreach (KeyValuePair<string, string> header in subject.Headers)
            {
                if (!IsHeaderName(header.Key) || header.Value.Any(Char.IsControl)) throw ServerException.Invalid("headers", "invalid", "`" + header.Key + "` is not a valid header.");
                if (Redactor.IsSecret(header.Key)) throw ServerException.Invalid("headers", "invalid", "`" + header.Key + "` holds a key. Store the key as a secret and name the secret in `headerSecrets`, or use `secretId` with `auth` and `authHeader`.");
            }
            foreach (KeyValuePair<string, string> header in subject.HeaderSecrets)
            {
                if (!IsHeaderName(header.Key)) throw ServerException.Invalid("headerSecrets", "invalid", "`" + header.Key + "` is not a valid header name.");
                if (await _Database.Secrets.ReadAsync(TenantScope.For(subject.TenantId), header.Value, token).ConfigureAwait(false) == null) throw ServerException.Invalid("headerSecrets", "notFound", "There is no such secret in this tenant for the header `" + header.Key + "`.");
            }
            if (subject.Headers.Count + subject.HeaderSecrets.Count > 32) throw ServerException.Invalid("headerSecrets", "outOfRange", "`headers` and `headerSecrets` may have at most 32 entries together.");
            List<string> names = subject.Headers.Keys.Concat(subject.HeaderSecrets.Keys).ToList();
            string? key = subject.SecretId == null && subject.KeyReference == null ? null : KeyHeader(subject);
            if (key != null) names.Add(key);
            string? twice = names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (twice == null) return;
            string field = subject.HeaderSecrets.Keys.Contains(twice, StringComparer.OrdinalIgnoreCase) ? "headerSecrets" : "headers";
            throw ServerException.Invalid(field, "invalid", "The header `" + twice + "` is given twice." + (String.Equals(key, twice, StringComparison.OrdinalIgnoreCase) ? " The key of the subject is already sent in it." : ""));
        }

        /// <summary>Header that carries the key of a subject, or null when the key goes another way.</summary>
        private static string? KeyHeader(Subject subject)
        {
            if (subject.Auth == "header") return subject.AuthHeader;
            if (subject.Auth == "bearer") return "Authorization";
            if (subject.Auth != "default") return null;
            return subject.Provider switch { "anthropic" => "x-api-key", "gemini" => "x-goog-api-key", _ => "Authorization" };
        }

        private static void CheckForm(string endpoint)
        {
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.UserInfo.Length > 0) throw ServerException.Invalid("endpoint", "invalid", "The endpoint must be an http or https URL without a user name.");
        }

        private static bool IsHeaderName(string name)
        {
            return name.Length > 0 && name.All(c => Char.IsAsciiLetterOrDigit(c) || "!#$%&'*+-.^_`|~".Contains(c, StringComparison.Ordinal));
        }

        private async Task ApplyAsync(Judge judge, JudgeRequestBody request, CancellationToken token)
        {
            judge.Description = Input.KeepOptional(request.Description, judge.Description);
            judge.Family = Input.KeepOptional(request.Family, judge.Family);
            judge.Kappa = request.Kappa ?? judge.Kappa;
            judge.MaxTokens = request.MaxTokens ?? judge.MaxTokens;
            judge.MaxRetries = request.MaxRetries ?? judge.MaxRetries;
            judge.Active = request.Active ?? judge.Active;
            Subject? subject = await _Database.Subjects.ReadAsync(TenantScope.For(judge.TenantId), judge.SubjectId, token).ConfigureAwait(false);
            if (subject == null) throw ServerException.Invalid("subjectId", "notFound", "There is no such subject in this tenant.");
            if (subject.Access != SubjectAccessEnum.Api) throw ServerException.Invalid("subjectId", "invalid", "A judge needs a subject with `api` access.");
        }

        private static List<ModelInfo> Models(List<string> models, EnumerationQuery query)
        {
            return models.Where(m => query.Search == null || m.Contains(query.Search, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.Ordinal).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).Select(m => new ModelInfo { Id = m }).ToList();
        }

        private async Task<RunnerSession?> FindRunnerAsync(Subject subject, CancellationToken token)
        {
            RunWork work = new RunWork(subject.TenantId) { Subject = subject };
            EnumerationResult<Runner> runners = await _Database.Runners.EnumerateAsync(TenantScope.For(subject.TenantId), new RunnerFilter { State = RunnerStateEnum.Online, MaxResults = 100 }, true, token).ConfigureAwait(false);
            // A test needs no free run.
            return runners.Objects.Where(r => RunnerRunExecutor.Refusal(work, r, null, 0) is null or RunnerRunExecutor.AtCapacityReason).Select(r => _Hub.Find(r.Id)).FirstOrDefault(s => s != null);
        }

        private async Task<List<string>> AskModelsAsync(Subject subject, string? key, CancellationToken token)
        {
            RunnerSession? session = subject.Access == SubjectAccessEnum.Api ? await FindRunnerAsync(subject, token).ConfigureAwait(false) : null;
            if (session == null) throw new ServerException(ErrorCodes.SubjectInvalid, "Only a runner can reach this subject, and no connected runner can.").With("reason", "runnerRequired");
            RunnerSubject sent = await RunnerOfferBuilder.SubjectAsync(subject, this, token).ConfigureAwait(false);
            if (key != null) sent.ApiKey = key;
            RunnerModelListResult found = await _Hub.AskAsync<RunnerModelListResult>(session, new RunnerModelListRequest { Subject = sent }, token).ConfigureAwait(false);
            if (!found.Success) throw new ServerException(ErrorCodes.EndpointFailed, Say(found.Reason, found.Remedy)).With("reason", ModelListProblems.RunnerFailed);
            return found.Models;
        }

        private async Task AskAsync(Subject subject, SubjectTestResponse ret, CancellationToken token)
        {
            RunnerSession? session = await FindRunnerAsync(subject, token).ConfigureAwait(false);
            if (session == null)
            {
                Fail(ret, "runnerRequired", "Only a runner can reach this subject, and no connected runner can test it.");
                return;
            }
            try
            {
                RunnerSubjectTestResult found = await _Hub.AskAsync<RunnerSubjectTestResult>(session, new RunnerSubjectTestRequest { Subject = await RunnerOfferBuilder.SubjectAsync(subject, this, token).ConfigureAwait(false) }, token).ConfigureAwait(false);
                ret.DurationMs = found.DurationMs;
                ret.ServedModel = found.ServedModel;
                ret.Reply = Start(found.Reply);
                ret.FirstOutputMs = found.FirstOutputMs;
                ret.OutputTokensPerSecond = found.OutputTokensPerSecond;
                ret.InputTokens = found.InputTokens;
                ret.OutputTokens = found.OutputTokens;
                ret.ReasoningTokens = found.ReasoningTokens;
                // A runner of a later version may know more values.
                ret.ToolCalling = found.ToolCalling != null && ToolCallings.All.Contains(found.ToolCalling) ? found.ToolCalling : null;
                // A runner of an earlier version calls an empty reply a success.
                bool empty = found.Success && String.IsNullOrWhiteSpace(found.Reply);
                ret.Succeeded = found.Success && !empty;
                if (empty) Fail(ret, RunnerErrorCodes.EmptyReply, EmptyReply.Text);
                else if (found.Success) ret.Message = "The subject answered on the runner " + session.Runner.Name + ".";
                else Fail(ret, found.Code ?? "endpointUnreachable", Say(found.Reason, found.Remedy));
            }
            catch (ServerException e) when (e.Code == ErrorCodes.EndpointFailed)
            {
                Fail(ret, "endpointUnreachable", e.Message);
            }
            catch (ServerException e) when (e.Code == ErrorCodes.SubjectInvalid)
            {
                Fail(ret, e.Code, e.Message);
            }
        }

        private static string Say(string? reason, string? remedy)
        {
            string text = String.Join(" ", new string?[] { reason ?? "The runner could not reach the subject.", remedy }.Where(t => !String.IsNullOrWhiteSpace(t)));
            return text.Length > 1000 ? text.Substring(0, 1000) : text;
        }

        private async Task<SubjectTestResponse> TryAsync(Subject subject, CancellationToken token)
        {
            SubjectTestResponse ret = new SubjectTestResponse();
            if (subject.Access != SubjectAccessEnum.Api || subject.RunnerOnly)
            {
                await AskAsync(subject, ret, token).ConfigureAwait(false);
                return ret;
            }
            if (subject.Endpoint != null && Uri.TryCreate(subject.Endpoint, UriKind.Absolute, out Uri? uri) && uri.IsLoopback) ret.Warnings.Add("This address points to the computer or container that runs the server, not to your own computer.");
            Stopwatch watch = Stopwatch.StartNew();
            double? duration = null;
            SubjectSpec? spec = null;
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(Math.Min(subject.TimeoutSeconds, 60)));
            try
            {
                spec = await BuildSpecAsync(subject, token).ConfigureAwait(false);
                SubjectBuildResult built = SubjectFactory.Create(spec, name => null, null);
                using ISubject client = built.Subject ?? throw new WaffleConfigurationException("The subject could not be built.");
                // The factory warns about keys on a command line, but this key came from the store.
                ret.Warnings.AddRange(built.Warnings.Where(w => !w.Contains("--api-key", StringComparison.Ordinal)));
                SubjectProbeResult found = await SubjectProbe.RunAsync(client, subject.EnableTools, limit.Token).ConfigureAwait(false);
                duration = found.DurationMs;
                ret.Succeeded = found.Problem == null;
                ret.ServedModel = found.ServedModel;
                ret.Reply = Start(found.Reply);
                ret.FirstOutputMs = found.FirstOutputMs;
                ret.OutputTokensPerSecond = found.OutputTokensPerSecond;
                ret.InputTokens = found.InputTokens;
                ret.OutputTokens = found.OutputTokens;
                ret.ReasoningTokens = found.ReasoningTokens;
                ret.ToolCalling = found.ToolCalling;
                if (found.Problem != null) Fail(ret, RunnerErrorCodes.EmptyReply, found.Problem);
                else ret.Message = "The subject answered.";
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                Fail(ret, "endpointUnreachable", "The subject did not answer in time.");
            }
            catch (ServerException e)
            {
                Fail(ret, e.Code, e.Message);
            }
            catch (SubjectException e)
            {
                ServerException? blocked = FindBlocked(e);
                if (blocked != null) Fail(ret, blocked.Code, blocked.Message);
                else Fail(ret, e.StatusCode != null || e.Failure == SubjectFailureEnum.MalformedResponse ? "endpointRejected" : "endpointUnreachable", Clean(e.Message, spec!));
            }
            catch (WaffleException e)
            {
                Fail(ret, ErrorCodes.SubjectInvalid, spec == null ? e.Message : Clean(e.Message, spec));
            }
            ret.DurationMs = duration ?? Math.Round(watch.Elapsed.TotalMilliseconds, 3);
            return ret;
        }

        private static string? Start(string? reply)
        {
            return reply != null && reply.Length > 1000 ? reply.Substring(0, 1000) : reply;
        }

        private static void Fail(SubjectTestResponse response, string code, string message)
        {
            response.ErrorCode = code;
            response.Message = message;
        }
    }
}
