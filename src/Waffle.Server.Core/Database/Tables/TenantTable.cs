namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TenantTable
    {
        internal static readonly Table<Tenant> Map = new Table<Tenant>("tenants", TenantModeEnum.Global, new List<Column<Tenant>>
        {
            new Column<Tenant>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Tenant>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Tenant>("active", x => x.Active, (x, r, i) => x.Active = r.Flag(i)),
            new Column<Tenant>("protected", x => x.Protected, (x, r, i) => x.Protected = r.Flag(i)),
            new Column<Tenant>("allow_viewer_content", x => x.AllowViewerContent, (x, r, i) => x.AllowViewerContent = r.Flag(i)),
            new Column<Tenant>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Tenant>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
