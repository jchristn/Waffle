namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunPhaseTable
    {
        internal static readonly Table<RunPhase> Map = new Table<RunPhase>("run_phases", TenantModeEnum.Required, new List<Column<RunPhase>>
        {
            new Column<RunPhase>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunPhase>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunPhase>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunPhase>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<RunPhase>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<RunPhase>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<RunPhase>("started_utc", x => x.StartedUtc, (x, r, i) => x.StartedUtc = r.TimeOrNull(i)),
            new Column<RunPhase>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<RunPhase>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<RunPhase>("queued_ms", x => x.QueuedMs, (x, r, i) => x.QueuedMs = r.NumberOrNull(i)),
            new Column<RunPhase>("active_ms", x => x.ActiveMs, (x, r, i) => x.ActiveMs = r.NumberOrNull(i)),
            new Column<RunPhase>("item_count", x => x.ItemCount, (x, r, i) => x.ItemCount = r.Int(i)),
            new Column<RunPhase>("completed_count", x => x.CompletedCount, (x, r, i) => x.CompletedCount = r.Int(i)),
            new Column<RunPhase>("limit_reached", x => x.LimitReached, (x, r, i) => x.LimitReached = r.TextOrNull(i)),
            new Column<RunPhase>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
