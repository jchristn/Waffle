namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RequestHistoryEntryTable
    {
        internal static readonly Table<RequestHistoryEntry> Map = new Table<RequestHistoryEntry>("request_history", TenantModeEnum.Loose, new List<Column<RequestHistoryEntry>>
        {
            new Column<RequestHistoryEntry>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RequestHistoryEntry>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("user_id", x => x.UserId, (x, r, i) => x.UserId = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("credential_id", x => x.CredentialId, (x, r, i) => x.CredentialId = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("principal", x => x.Principal, (x, r, i) => x.Principal = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("method", x => x.Method, (x, r, i) => x.Method = r.Text(i)),
            new Column<RequestHistoryEntry>("path", x => x.Path, (x, r, i) => x.Path = r.Text(i)),
            new Column<RequestHistoryEntry>("url", x => x.Url, (x, r, i) => x.Url = r.Text(i)),
            new Column<RequestHistoryEntry>("status_code", x => x.StatusCode, (x, r, i) => x.StatusCode = r.Int(i)),
            new Column<RequestHistoryEntry>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.Number(i)),
            new Column<RequestHistoryEntry>("source_ip", x => x.SourceIp, (x, r, i) => x.SourceIp = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("request_id", x => x.RequestId, (x, r, i) => x.RequestId = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("trace_id", x => x.TraceId, (x, r, i) => x.TraceId = r.TextOrNull(i)),
            new Column<RequestHistoryEntry>("request_headers", x => x.RequestHeaders, (x, r, i) => x.RequestHeaders = r.Map(i), true),
            new Column<RequestHistoryEntry>("request_body", x => x.RequestBody, (x, r, i) => x.RequestBody = r.TextOrNull(i), true),
            new Column<RequestHistoryEntry>("request_body_bytes", x => x.RequestBodyBytes, (x, r, i) => x.RequestBodyBytes = r.Long(i)),
            new Column<RequestHistoryEntry>("request_body_truncated", x => x.RequestBodyTruncated, (x, r, i) => x.RequestBodyTruncated = r.Flag(i)),
            new Column<RequestHistoryEntry>("response_headers", x => x.ResponseHeaders, (x, r, i) => x.ResponseHeaders = r.Map(i), true),
            new Column<RequestHistoryEntry>("response_body", x => x.ResponseBody, (x, r, i) => x.ResponseBody = r.TextOrNull(i), true),
            new Column<RequestHistoryEntry>("response_body_bytes", x => x.ResponseBodyBytes, (x, r, i) => x.ResponseBodyBytes = r.Long(i)),
            new Column<RequestHistoryEntry>("response_body_truncated", x => x.ResponseBodyTruncated, (x, r, i) => x.ResponseBodyTruncated = r.Flag(i)),
            new Column<RequestHistoryEntry>("completed_utc", x => x.CompletedUtc, (x, r, i) => x.CompletedUtc = r.TimeOrNull(i)),
            new Column<RequestHistoryEntry>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "path", "url" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
