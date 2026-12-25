namespace Waffle.Server.Core.Services
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Events;

    /// <summary>
    /// Tells the audit log and the event clients that a record changed.
    /// </summary>
    public sealed class ChangeLog
    {
        private static readonly HashSet<string> _Announced = new HashSet<string> { "subject", "judge", "profile", "suite", "pack", "runner", "baseline", "comparison" };
        private readonly AuditService _Audit;
        private readonly EventHub _Events;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="audit">Audit log.</param>
        /// <param name="events">Events.</param>
        public ChangeLog(AuditService audit, EventHub events)
        {
            _Audit = Require.NotNull(audit, nameof(audit));
            _Events = Require.NotNull(events, nameof(events));
        }

        /// <summary>
        /// Record a change.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="kind">Kind of record, such as <c>subject</c>.</param>
        /// <param name="action"><c>created</c>, <c>updated</c> or <c>deleted</c>.</param>
        /// <param name="id">Record.</param>
        /// <param name="tenantId">Tenant of the record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RecordAsync(Caller caller, string kind, string action, string id, string? tenantId, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotBlank(kind, nameof(kind));
            Require.NotBlank(action, nameof(action));
            Require.NotBlank(id, nameof(id));
            if (_Announced.Contains(kind)) _Events.Publish(kind + ".updated", tenantId, null, new Dictionary<string, string> { { "id", id }, { "action", action } });
            await _Audit.RecordAsync(caller, kind + action.Substring(0, 1).ToUpperInvariant() + action.Substring(1), kind, id, tenantId: tenantId, token: token).ConfigureAwait(false);
        }
    }
}
