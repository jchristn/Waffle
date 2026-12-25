namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunLabelTable
    {
        internal static readonly Table<RunLabel> Map = new Table<RunLabel>("run_labels", TenantModeEnum.Required, new List<Column<RunLabel>>
        {
            new Column<RunLabel>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunLabel>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunLabel>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunLabel>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<RunLabel>("value", x => x.Value, (x, r, i) => x.Value = r.Text(i)),
            new Column<RunLabel>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
