namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RequestAttemptTable
    {
        internal static readonly Table<RequestAttempt> Map = new Table<RequestAttempt>("request_attempts", TenantModeEnum.Required, new List<Column<RequestAttempt>>
        {
            new Column<RequestAttempt>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RequestAttempt>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RequestAttempt>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RequestAttempt>("request_id", x => x.RequestId, (x, r, i) => x.RequestId = r.Text(i)),
            new Column<RequestAttempt>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.TextOrNull(i)),
            new Column<RequestAttempt>("number", x => x.Number, (x, r, i) => x.Number = r.Int(i)),
            new Column<RequestAttempt>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("limiter_wait_ms", x => x.LimiterWaitMs, (x, r, i) => x.LimiterWaitMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("rate_limit_wait_ms", x => x.RateLimitWaitMs, (x, r, i) => x.RateLimitWaitMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("connection_opened", x => x.ConnectionOpened, (x, r, i) => x.ConnectionOpened = r.FlagOrNull(i)),
            new Column<RequestAttempt>("dns_ms", x => x.DnsMs, (x, r, i) => x.DnsMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("connect_ms", x => x.ConnectMs, (x, r, i) => x.ConnectMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("tls_ms", x => x.TlsMs, (x, r, i) => x.TlsMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("headers_ms", x => x.HeadersMs, (x, r, i) => x.HeadersMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("first_byte_ms", x => x.FirstByteMs, (x, r, i) => x.FirstByteMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("first_reasoning_ms", x => x.FirstReasoningMs, (x, r, i) => x.FirstReasoningMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("first_text_ms", x => x.FirstTextMs, (x, r, i) => x.FirstTextMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("first_tool_call_ms", x => x.FirstToolCallMs, (x, r, i) => x.FirstToolCallMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("first_output_ms", x => x.FirstOutputMs, (x, r, i) => x.FirstOutputMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("last_output_ms", x => x.LastOutputMs, (x, r, i) => x.LastOutputMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("total_ms", x => x.TotalMs, (x, r, i) => x.TotalMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("gap_median_ms", x => x.GapMedianMs, (x, r, i) => x.GapMedianMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("gap_p95_ms", x => x.GapP95Ms, (x, r, i) => x.GapP95Ms = r.NumberOrNull(i)),
            new Column<RequestAttempt>("gap_max_ms", x => x.GapMaxMs, (x, r, i) => x.GapMaxMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("output_parts", x => x.OutputParts, (x, r, i) => x.OutputParts = r.IntOrNull(i)),
            new Column<RequestAttempt>("request_bytes", x => x.RequestBytes, (x, r, i) => x.RequestBytes = r.LongOrNull(i)),
            new Column<RequestAttempt>("response_bytes", x => x.ResponseBytes, (x, r, i) => x.ResponseBytes = r.LongOrNull(i)),
            new Column<RequestAttempt>("http_version", x => x.HttpVersion, (x, r, i) => x.HttpVersion = r.TextOrNull(i)),
            new Column<RequestAttempt>("status_code", x => x.StatusCode, (x, r, i) => x.StatusCode = r.IntOrNull(i)),
            new Column<RequestAttempt>("response_headers", x => x.ResponseHeaders, (x, r, i) => x.ResponseHeaders = r.Map(i)),
            new Column<RequestAttempt>("provider_request_id", x => x.ProviderRequestId, (x, r, i) => x.ProviderRequestId = r.TextOrNull(i)),
            new Column<RequestAttempt>("error_class", x => x.ErrorClass, (x, r, i) => x.ErrorClass = r.TextOrNull(i)),
            new Column<RequestAttempt>("error", x => x.Error, (x, r, i) => x.Error = r.TextOrNull(i)),
            new Column<RequestAttempt>("retry_decision", x => x.RetryDecision, (x, r, i) => x.RetryDecision = r.TextOrNull(i)),
            new Column<RequestAttempt>("retry_delay_ms", x => x.RetryDelayMs, (x, r, i) => x.RetryDelayMs = r.NumberOrNull(i)),
            new Column<RequestAttempt>("finish_reason", x => x.FinishReason, (x, r, i) => x.FinishReason = r.TextOrNull(i)),
            new Column<RequestAttempt>("request_payload_id", x => x.RequestPayloadId, (x, r, i) => x.RequestPayloadId = r.TextOrNull(i)),
            new Column<RequestAttempt>("response_payload_id", x => x.ResponsePayloadId, (x, r, i) => x.ResponsePayloadId = r.TextOrNull(i)),
            new Column<RequestAttempt>("missing", x => x.Missing, (x, r, i) => x.Missing = r.Map(i)),
            new Column<RequestAttempt>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("start_offset_ms", SortKindEnum.Number, true) },
                { SortKeyEnum.Duration, new SortColumn("total_ms", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
