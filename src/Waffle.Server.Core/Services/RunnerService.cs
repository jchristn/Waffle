namespace Waffle.Server.Core.Services
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// Records of runners: enrollment tokens, lists and revocation. The link to the runners is separate.
    /// </summary>
    public sealed class RunnerService
    {
        private readonly IDatabase _Database;
        private readonly ChangeLog _Changes;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="changes">Change log.</param>
        public RunnerService(IDatabase database, ChangeLog changes)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Changes = Require.NotNull(changes, nameof(changes));
        }

        /// <summary>List runners.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Runner>> ListAsync(Caller caller, RunnerFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.Runners.EnumerateAsync(Require.NotNull(caller, nameof(caller)).Scope, filter, false, token);
        }

        /// <summary>Read a runner.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Runner.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Runner.</returns>
        public async Task<Runner> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.Runners.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("runner", id);
        }

        /// <summary>List events of a runner.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Runner.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public async Task<EnumerationResult<RunnerEvent>> ListEventsAsync(Caller caller, string id, RunnerEventFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(filter, nameof(filter));
            Runner runner = await ReadAsync(caller, id, token).ConfigureAwait(false);
            filter.ParentId = id;
            return await _Database.RunnerEvents.EnumerateAsync(TenantScope.For(runner.TenantId), filter, false, token).ConfigureAwait(false);
        }

        /// <summary>List enrollments. Their tokens are not stored and not shown.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<RunnerEnrollment>> ListEnrollmentsAsync(Caller caller, RunnerEnrollmentFilter filter, CancellationToken token = default)
        {
            Require.NotNull(filter, nameof(filter));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            return _Database.RunnerEnrollments.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>Create a one-time enrollment token.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Name, labels and lifetime.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Enrollment with its token, which is shown only here.</returns>
        public async Task<RunnerEnrollmentResponse> EnrollAsync(Caller caller, RunnerEnrollmentRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            string secret = Tokens.New(Tokens.EnrollmentPrefix);
            RunnerEnrollment enrollment = new RunnerEnrollment
            {
                TenantId = caller.WriteTenantId,
                Name = Input.Text(request.Name, "name", true)!,
                Labels = Input.Texts(request.Labels, new List<string>(), "labels"),
                TokenHash = Tokens.Hash(secret),
                ExpiresUtc = Require.Now().AddMinutes(request.ExpiresMinutes ?? 60)
            };
            await _Database.RunnerEnrollments.CreateAsync(enrollment, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "runnerEnrollment", "created", enrollment.Id, enrollment.TenantId, token).ConfigureAwait(false);
            return new RunnerEnrollmentResponse { Enrollment = enrollment, Token = secret };
        }

        /// <summary>Revoke the credential of a runner.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Runner.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Runner.</returns>
        public async Task<Runner> RevokeAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller)).Demand(RoleEnum.TenantAdministrator);
            Runner ret = await ReadAsync(caller, id, token).ConfigureAwait(false);
            if (ret.State == RunnerStateEnum.Revoked) throw ServerException.InvalidState(ServerJson.EnumText(ret.State), "The runner was revoked before.");
            ret.State = RunnerStateEnum.Revoked;
            ret.RevokedUtc = Require.Now();
            ret.UpdatedUtc = ret.RevokedUtc.Value;
            if (!await _Database.Runners.UpdateAsync(ret, token).ConfigureAwait(false)) throw ServerException.NotFound("runner", id);
            await _Database.RunnerEvents.CreateAsync(new RunnerEvent { TenantId = ret.TenantId, RunnerId = id, EventType = "revoked" }, token).ConfigureAwait(false);
            await _Changes.RecordAsync(caller, "runner", "revoked", id, ret.TenantId, token).ConfigureAwait(false);
            return ret;
        }
    }
}
