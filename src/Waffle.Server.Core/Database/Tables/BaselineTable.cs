namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class BaselineTable
    {
        internal static readonly Table<Baseline> Map = new Table<Baseline>("baselines", TenantModeEnum.Required, new List<Column<Baseline>>
        {
            new Column<Baseline>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Baseline>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Baseline>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Baseline>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Baseline>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<Baseline>("subject_id", x => x.SubjectId, (x, r, i) => x.SubjectId = r.TextOrNull(i)),
            new Column<Baseline>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Baseline>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name", "description" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
