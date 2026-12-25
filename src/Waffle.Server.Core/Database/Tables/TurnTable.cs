namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TurnTable
    {
        internal static readonly Table<Turn> Map = new Table<Turn>("turns", TenantModeEnum.Required, new List<Column<Turn>>
        {
            new Column<Turn>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Turn>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Turn>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<Turn>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<Turn>("session_id", x => x.SessionId, (x, r, i) => x.SessionId = r.Text(i)),
            new Column<Turn>("turn_index", x => x.TurnIndex, (x, r, i) => x.TurnIndex = r.Int(i)),
            new Column<Turn>("input_chars", x => x.InputChars, (x, r, i) => x.InputChars = r.Int(i)),
            new Column<Turn>("output_chars", x => x.OutputChars, (x, r, i) => x.OutputChars = r.Int(i)),
            new Column<Turn>("tool_steps", x => x.ToolSteps, (x, r, i) => x.ToolSteps = r.Int(i)),
            new Column<Turn>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<Turn>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<Turn>("model_ms", x => x.ModelMs, (x, r, i) => x.ModelMs = r.NumberOrNull(i)),
            new Column<Turn>("tool_ms", x => x.ToolMs, (x, r, i) => x.ToolMs = r.NumberOrNull(i)),
            new Column<Turn>("iteration_limit_reached", x => x.IterationLimitReached, (x, r, i) => x.IterationLimitReached = r.Flag(i)),
            new Column<Turn>("input_payload_id", x => x.InputPayloadId, (x, r, i) => x.InputPayloadId = r.TextOrNull(i)),
            new Column<Turn>("output_payload_id", x => x.OutputPayloadId, (x, r, i) => x.OutputPayloadId = r.TextOrNull(i)),
            new Column<Turn>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("turn_index", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
