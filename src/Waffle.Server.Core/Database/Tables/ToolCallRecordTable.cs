namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class ToolCallRecordTable
    {
        internal static readonly Table<ToolCallRecord> Map = new Table<ToolCallRecord>("tool_calls", TenantModeEnum.Required, new List<Column<ToolCallRecord>>
        {
            new Column<ToolCallRecord>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<ToolCallRecord>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<ToolCallRecord>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<ToolCallRecord>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<ToolCallRecord>("session_id", x => x.SessionId, (x, r, i) => x.SessionId = r.TextOrNull(i)),
            new Column<ToolCallRecord>("turn_index", x => x.TurnIndex, (x, r, i) => x.TurnIndex = r.Int(i)),
            new Column<ToolCallRecord>("step", x => x.Step, (x, r, i) => x.Step = r.Int(i)),
            new Column<ToolCallRecord>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<ToolCallRecord>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<ToolCallRecord>("arguments_preview", x => x.ArgumentsPreview, (x, r, i) => x.ArgumentsPreview = r.TextOrNull(i)),
            new Column<ToolCallRecord>("result_preview", x => x.ResultPreview, (x, r, i) => x.ResultPreview = r.TextOrNull(i)),
            new Column<ToolCallRecord>("arguments_payload_id", x => x.ArgumentsPayloadId, (x, r, i) => x.ArgumentsPayloadId = r.TextOrNull(i)),
            new Column<ToolCallRecord>("result_payload_id", x => x.ResultPayloadId, (x, r, i) => x.ResultPayloadId = r.TextOrNull(i)),
            new Column<ToolCallRecord>("result_bytes", x => x.ResultBytes, (x, r, i) => x.ResultBytes = r.Long(i)),
            new Column<ToolCallRecord>("is_error", x => x.IsError, (x, r, i) => x.IsError = r.Flag(i)),
            new Column<ToolCallRecord>("malformed", x => x.Malformed, (x, r, i) => x.Malformed = r.Flag(i)),
            new Column<ToolCallRecord>("exit_code", x => x.ExitCode, (x, r, i) => x.ExitCode = r.IntOrNull(i)),
            new Column<ToolCallRecord>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<ToolCallRecord>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<ToolCallRecord>("repeated_count", x => x.RepeatedCount, (x, r, i) => x.RepeatedCount = r.Int(i)),
            new Column<ToolCallRecord>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, true) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
