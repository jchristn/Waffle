namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunnerEventTable
    {
        internal static readonly Table<RunnerEvent> Map = new Table<RunnerEvent>("runner_events", TenantModeEnum.Required, new List<Column<RunnerEvent>>
        {
            new Column<RunnerEvent>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunnerEvent>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunnerEvent>("runner_id", x => x.RunnerId, (x, r, i) => x.RunnerId = r.Text(i)),
            new Column<RunnerEvent>("event_type", x => x.EventType, (x, r, i) => x.EventType = r.Text(i)),
            new Column<RunnerEvent>("message", x => x.Message, (x, r, i) => x.Message = r.TextOrNull(i)),
            new Column<RunnerEvent>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "runner_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
