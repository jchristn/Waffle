namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TestSetTable
    {
        internal static readonly Table<TestSet> Map = new Table<TestSet>("test_change_sets", TenantModeEnum.Required, new List<Column<TestSet>>
        {
            new Column<TestSet>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<TestSet>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<TestSet>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<TestSet>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<TestSet>("files", x => x.Files, (x, r, i) => x.Files = r.Map(i), true),
            new Column<TestSet>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedAscending
        };
    }
}
