namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class AuditEventTable
    {
        internal static readonly Table<AuditEvent> Map = new Table<AuditEvent>("audit_events", TenantModeEnum.Loose, new List<Column<AuditEvent>>
        {
            new Column<AuditEvent>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<AuditEvent>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<AuditEvent>("event_type", x => x.EventType, (x, r, i) => x.EventType = r.Text(i)),
            new Column<AuditEvent>("outcome", x => x.Outcome, (x, r, i) => x.Outcome = r.Text(i)),
            new Column<AuditEvent>("user_id", x => x.UserId, (x, r, i) => x.UserId = r.TextOrNull(i)),
            new Column<AuditEvent>("credential_id", x => x.CredentialId, (x, r, i) => x.CredentialId = r.TextOrNull(i)),
            new Column<AuditEvent>("principal", x => x.Principal, (x, r, i) => x.Principal = r.TextOrNull(i)),
            new Column<AuditEvent>("method", x => x.Method, (x, r, i) => x.Method = r.TextOrNull(i)),
            new Column<AuditEvent>("path", x => x.Path, (x, r, i) => x.Path = r.TextOrNull(i)),
            new Column<AuditEvent>("resource_type", x => x.ResourceType, (x, r, i) => x.ResourceType = r.TextOrNull(i)),
            new Column<AuditEvent>("resource_id", x => x.ResourceId, (x, r, i) => x.ResourceId = r.TextOrNull(i)),
            new Column<AuditEvent>("resource_name", x => x.ResourceName, (x, r, i) => x.ResourceName = r.TextOrNull(i)),
            new Column<AuditEvent>("reason", x => x.Reason, (x, r, i) => x.Reason = r.TextOrNull(i)),
            new Column<AuditEvent>("status_code", x => x.StatusCode, (x, r, i) => x.StatusCode = r.IntOrNull(i)),
            new Column<AuditEvent>("source_ip", x => x.SourceIp, (x, r, i) => x.SourceIp = r.TextOrNull(i)),
            new Column<AuditEvent>("request_id", x => x.RequestId, (x, r, i) => x.RequestId = r.TextOrNull(i)),
            new Column<AuditEvent>("trace_id", x => x.TraceId, (x, r, i) => x.TraceId = r.TextOrNull(i)),
            new Column<AuditEvent>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "principal", "resource_name", "reason", "event_type" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
