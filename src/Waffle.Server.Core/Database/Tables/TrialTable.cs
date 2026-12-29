namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TrialTable
    {
        internal static readonly Table<Trial> Map = new Table<Trial>("trials", TenantModeEnum.Required, new List<Column<Trial>>
        {
            new Column<Trial>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Trial>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Trial>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<Trial>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<Trial>("case_id", x => x.CaseId, (x, r, i) => x.CaseId = r.Text(i)),
            new Column<Trial>("case_key", x => x.CaseKey, (x, r, i) => x.CaseKey = r.Text(i)),
            new Column<Trial>("case_name", x => x.CaseName, (x, r, i) => x.CaseName = r.TextOrNull(i)),
            new Column<Trial>("template", x => x.Template, (x, r, i) => x.Template = r.Text(i)),
            new Column<Trial>("dimension", x => x.Dimension, (x, r, i) => x.Dimension = r.Text(i)),
            new Column<Trial>("sub_dimension", x => x.SubDimension, (x, r, i) => x.SubDimension = r.Text(i)),
            new Column<Trial>("trial_number", x => x.TrialNumber, (x, r, i) => x.TrialNumber = r.Int(i)),
            new Column<Trial>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<Trial>("score", x => x.Score, (x, r, i) => x.Score = r.Number(i)),
            new Column<Trial>("started_utc", x => x.StartedUtc, (x, r, i) => x.StartedUtc = r.TimeOrNull(i)),
            new Column<Trial>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<Trial>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.Long(i)),
            new Column<Trial>("queue_ms", x => x.QueueMs, (x, r, i) => x.QueueMs = r.NumberOrNull(i)),
            new Column<Trial>("model_ms", x => x.ModelMs, (x, r, i) => x.ModelMs = r.NumberOrNull(i)),
            new Column<Trial>("tool_ms", x => x.ToolMs, (x, r, i) => x.ToolMs = r.NumberOrNull(i)),
            new Column<Trial>("grading_ms", x => x.GradingMs, (x, r, i) => x.GradingMs = r.NumberOrNull(i)),
            new Column<Trial>("setup_ms", x => x.SetupMs, (x, r, i) => x.SetupMs = r.NumberOrNull(i)),
            new Column<Trial>("request_wait_ms", x => x.RequestWaitMs, (x, r, i) => x.RequestWaitMs = r.NumberOrNull(i)),
            new Column<Trial>("retry_wait_ms", x => x.RetryWaitMs, (x, r, i) => x.RetryWaitMs = r.NumberOrNull(i)),
            new Column<Trial>("first_output_wait_ms", x => x.FirstOutputWaitMs, (x, r, i) => x.FirstOutputWaitMs = r.NumberOrNull(i)),
            new Column<Trial>("generating_ms", x => x.GeneratingMs, (x, r, i) => x.GeneratingMs = r.NumberOrNull(i)),
            new Column<Trial>("response_ms", x => x.ResponseMs, (x, r, i) => x.ResponseMs = r.NumberOrNull(i)),
            new Column<Trial>("cleanup_ms", x => x.CleanupMs, (x, r, i) => x.CleanupMs = r.NumberOrNull(i)),
            new Column<Trial>("other_ms", x => x.OtherMs, (x, r, i) => x.OtherMs = r.NumberOrNull(i)),
            new Column<Trial>("total_ms", x => x.TotalMs, (x, r, i) => x.TotalMs = r.NumberOrNull(i)),
            new Column<Trial>("missing", x => x.Missing, (x, r, i) => x.Missing = r.Map(i)),
            new Column<Trial>("input_tokens", x => x.InputTokens, (x, r, i) => x.InputTokens = r.Long(i)),
            new Column<Trial>("output_tokens", x => x.OutputTokens, (x, r, i) => x.OutputTokens = r.Long(i)),
            new Column<Trial>("cached_input_tokens", x => x.CachedInputTokens, (x, r, i) => x.CachedInputTokens = r.LongOrNull(i)),
            new Column<Trial>("cache_write_tokens", x => x.CacheWriteTokens, (x, r, i) => x.CacheWriteTokens = r.LongOrNull(i)),
            new Column<Trial>("reasoning_tokens", x => x.ReasoningTokens, (x, r, i) => x.ReasoningTokens = r.LongOrNull(i)),
            new Column<Trial>("requests", x => x.Requests, (x, r, i) => x.Requests = r.Int(i)),
            new Column<Trial>("retries", x => x.Retries, (x, r, i) => x.Retries = r.Int(i)),
            new Column<Trial>("error", x => x.Error, (x, r, i) => x.Error = r.TextOrNull(i)),
            new Column<Trial>("error_class", x => x.ErrorClass, (x, r, i) => x.ErrorClass = r.TextOrNull(i)),
            new Column<Trial>("stop_reason", x => x.StopReason, (x, r, i) => x.StopReason = r.TextOrNull(i)),
            new Column<Trial>("checks_total", x => x.ChecksTotal, (x, r, i) => x.ChecksTotal = r.Int(i)),
            new Column<Trial>("checks_passed", x => x.ChecksPassed, (x, r, i) => x.ChecksPassed = r.Int(i)),
            new Column<Trial>("has_transcript", x => x.HasTranscript, (x, r, i) => x.HasTranscript = r.Flag(i)),
            new Column<Trial>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "case_key", "template", "case_name", "error" },
            SearchesContent = true,
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Score, new SortColumn("score", SortKindEnum.Number, false) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, false) },
                { SortKeyEnum.Tokens, new SortColumn("output_tokens", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
