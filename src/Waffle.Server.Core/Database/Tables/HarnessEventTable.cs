namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class HarnessEventTable
    {
        internal static readonly Table<HarnessEvent> Map = new Table<HarnessEvent>("harness_events", TenantModeEnum.Required, new List<Column<HarnessEvent>>
        {
            new Column<HarnessEvent>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<HarnessEvent>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<HarnessEvent>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<HarnessEvent>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<HarnessEvent>("sequence", x => x.Sequence, (x, r, i) => x.Sequence = r.Long(i)),
            new Column<HarnessEvent>("event_type", x => x.EventType, (x, r, i) => x.EventType = r.Text(i)),
            new Column<HarnessEvent>("offset_ms", x => x.OffsetMs, (x, r, i) => x.OffsetMs = r.NumberOrNull(i)),
            new Column<HarnessEvent>("payload_id", x => x.PayloadId, (x, r, i) => x.PayloadId = r.TextOrNull(i)),
            new Column<HarnessEvent>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("sequence", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
