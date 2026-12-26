namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class ModelRequestTable
    {
        internal static readonly Table<ModelRequest> Map = new Table<ModelRequest>("model_requests", TenantModeEnum.Required, new List<Column<ModelRequest>>
        {
            new Column<ModelRequest>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<ModelRequest>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<ModelRequest>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<ModelRequest>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.TextOrNull(i)),
            new Column<ModelRequest>("turn_id", x => x.TurnId, (x, r, i) => x.TurnId = r.TextOrNull(i)),
            new Column<ModelRequest>("check_id", x => x.CheckId, (x, r, i) => x.CheckId = r.TextOrNull(i)),
            new Column<ModelRequest>("purpose", x => x.Purpose, (x, r, i) => x.Purpose = r.Text(i)),
            new Column<ModelRequest>("provider", x => x.Provider, (x, r, i) => x.Provider = r.TextOrNull(i)),
            new Column<ModelRequest>("requested_model", x => x.RequestedModel, (x, r, i) => x.RequestedModel = r.TextOrNull(i)),
            new Column<ModelRequest>("served_model", x => x.ServedModel, (x, r, i) => x.ServedModel = r.TextOrNull(i)),
            new Column<ModelRequest>("endpoint_host", x => x.EndpointHost, (x, r, i) => x.EndpointHost = r.TextOrNull(i)),
            new Column<ModelRequest>("streaming_mode", x => x.StreamingMode, (x, r, i) => x.StreamingMode = r.TextOrNull(i)),
            new Column<ModelRequest>("streamed", x => x.Streamed, (x, r, i) => x.Streamed = r.FlagOrNull(i)),
            new Column<ModelRequest>("message_count", x => x.MessageCount, (x, r, i) => x.MessageCount = r.Int(i)),
            new Column<ModelRequest>("tool_definition_count", x => x.ToolDefinitionCount, (x, r, i) => x.ToolDefinitionCount = r.Int(i)),
            new Column<ModelRequest>("tool_definition_bytes", x => x.ToolDefinitionBytes, (x, r, i) => x.ToolDefinitionBytes = r.Long(i)),
            new Column<ModelRequest>("estimated_input_tokens", x => x.EstimatedInputTokens, (x, r, i) => x.EstimatedInputTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("sampling", x => x.Sampling, (x, r, i) => x.Sampling = r.Map(i)),
            new Column<ModelRequest>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<ModelRequest>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<ModelRequest>("attempts", x => x.Attempts, (x, r, i) => x.Attempts = r.Int(i)),
            new Column<ModelRequest>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<ModelRequest>("finish_reason", x => x.FinishReason, (x, r, i) => x.FinishReason = r.TextOrNull(i)),
            new Column<ModelRequest>("refused_by", x => x.RefusedBy, (x, r, i) => x.RefusedBy = r.TextOrNull(i)),
            new Column<ModelRequest>("input_tokens", x => x.InputTokens, (x, r, i) => x.InputTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("output_tokens", x => x.OutputTokens, (x, r, i) => x.OutputTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("cached_input_tokens", x => x.CachedInputTokens, (x, r, i) => x.CachedInputTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("cache_write_tokens", x => x.CacheWriteTokens, (x, r, i) => x.CacheWriteTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("reasoning_tokens", x => x.ReasoningTokens, (x, r, i) => x.ReasoningTokens = r.LongOrNull(i)),
            new Column<ModelRequest>("tokens_source", x => x.TokensSource, (x, r, i) => x.TokensSource = r.TextOrNull(i)),
            new Column<ModelRequest>("cost_usd", x => x.CostUsd, (x, r, i) => x.CostUsd = r.MoneyOrNull(i)),
            new Column<ModelRequest>("error_class", x => x.ErrorClass, (x, r, i) => x.ErrorClass = r.TextOrNull(i)),
            new Column<ModelRequest>("request_payload_id", x => x.RequestPayloadId, (x, r, i) => x.RequestPayloadId = r.TextOrNull(i)),
            new Column<ModelRequest>("response_payload_id", x => x.ResponsePayloadId, (x, r, i) => x.ResponsePayloadId = r.TextOrNull(i)),
            new Column<ModelRequest>("missing", x => x.Missing, (x, r, i) => x.Missing = r.Map(i)),
            new Column<ModelRequest>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("start_offset_ms", SortKindEnum.Number, true) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, true) },
                { SortKeyEnum.Tokens, new SortColumn("output_tokens", SortKindEnum.Number, true) },
                { SortKeyEnum.Cost, new SortColumn("cost_usd", SortKindEnum.Money, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
