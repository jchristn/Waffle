namespace Waffle.Server.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// The audit log.
    /// </summary>
    public sealed class AuditService
    {
        private readonly IDatabase _Database;
        private readonly LoggingModule _Logging;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
        public AuditService(IDatabase database, LoggingModule logging)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Logging = Require.NotNull(logging, nameof(logging));
        }

        /// <summary>
        /// Record what a caller did.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="eventType">Event.</param>
        /// <param name="resourceType">Kind of record.</param>
        /// <param name="resourceId">Record.</param>
        /// <param name="resourceName">Name of the record at this moment, or null. It stays readable after the record is deleted. Never a secret value.</param>
        /// <param name="reason">Explanation.</param>
        /// <param name="outcome"><c>success</c>, <c>failure</c> or <c>denied</c>.</param>
        /// <param name="tenantId">Tenant of the record. Null uses the tenant of the caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task RecordAsync(Caller caller, string eventType, string? resourceType = null, string? resourceId = null, string? resourceName = null, string? reason = null, string outcome = "success", string? tenantId = null, CancellationToken token = default)
        {
            Require.NotNull(eventType, nameof(eventType));
            Require.NotNull(outcome, nameof(outcome));
            Require.NotNull(caller, nameof(caller));
            AuditEvent item = Create(caller.Request, eventType, outcome, reason);
            item.TenantId = tenantId ?? caller.Tenant.Id;
            item.UserId = caller.User.Id;
            item.CredentialId = caller.Credential?.Id;
            item.Principal = caller.Principal;
            item.ResourceType = resourceType;
            item.ResourceId = resourceId;
            item.ResourceName = resourceName;
            return SaveAsync(item, caller.User.Email, token);
        }

        /// <summary>
        /// Record a call without a known caller.
        /// </summary>
        /// <param name="request">Where the call came from.</param>
        /// <param name="eventType">Event.</param>
        /// <param name="outcome"><c>success</c>, <c>failure</c> or <c>denied</c>.</param>
        /// <param name="principal">Name the caller gave.</param>
        /// <param name="reason">Explanation.</param>
        /// <param name="tenantId">Tenant, when it is known.</param>
        /// <param name="userId">User, when it is known.</param>
        /// <param name="resourceType">Kind of record, or null.</param>
        /// <param name="resourceId">Record, or null.</param>
        /// <param name="resourceName">Name of the record at this moment, or null. Never a secret value.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task RecordAsync(RequestInfo request, string eventType, string outcome, string? principal, string? reason, string? tenantId = null, string? userId = null, string? resourceType = null, string? resourceId = null, string? resourceName = null, CancellationToken token = default)
        {
            Require.NotNull(eventType, nameof(eventType));
            Require.NotNull(outcome, nameof(outcome));
            Require.NotNull(request, nameof(request));
            AuditEvent item = Create(request, eventType, outcome, reason);
            item.TenantId = tenantId;
            item.UserId = userId;
            item.Principal = principal;
            item.ResourceType = resourceType;
            item.ResourceId = resourceId;
            item.ResourceName = resourceName;
            // What somebody typed as an address may be a password. Only the address of a known user goes to the log.
            return SaveAsync(item, userId == null ? null : principal, token);
        }

        /// <summary>
        /// List audit events.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<AuditEvent>> ListAsync(Caller caller, AuditEventFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            return _Database.AuditEvents.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>
        /// Read an audit event.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Event.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Event.</returns>
        public async Task<AuditEvent> ReadAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(id, nameof(id));
            Require.NotNull(caller, nameof(caller));
            return await _Database.AuditEvents.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("audit event", id);
        }

        private static AuditEvent Create(RequestInfo request, string eventType, string outcome, string? reason)
        {
            return new AuditEvent
            {
                EventType = eventType,
                Outcome = outcome,
                Reason = reason,
                Method = request.Method,
                Path = request.Path,
                SourceIp = request.SourceIp,
                RequestId = request.RequestId,
                TraceId = request.TraceId
            };
        }

        private async Task SaveAsync(AuditEvent item, string? email, CancellationToken token)
        {
            _Logging.Info("[Audit] " + LogText.Word(item.EventType) + " " + LogText.Word(item.Outcome) + " user=" + LogText.Word(item.UserId) + " email=" + LogText.Quote(email) + " tenant=" + LogText.Word(item.TenantId) + " address=" + LogText.Word(item.SourceIp)
                + (item.CredentialId == null ? "" : " credential=" + LogText.Word(item.CredentialId)) + (item.ResourceType == null ? "" : " " + LogText.Word(item.ResourceType) + "=" + LogText.Word(item.ResourceId)) + " request=" + LogText.Word(item.RequestId));
            try
            {
                // The event describes something that already happened, so a client that hangs up does not stop it.
                await _Database.AuditEvents.CreateAsync(item, CancellationToken.None).ConfigureAwait(false);
            }
            catch (ServerException e)
            {
                _Logging.Error("[Audit] the event " + item.EventType + " could not be stored: " + e.Message);
            }
        }
    }
}
