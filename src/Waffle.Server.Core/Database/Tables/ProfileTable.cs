namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class ProfileTable
    {
        internal static readonly Table<Profile> Map = new Table<Profile>("profiles", TenantModeEnum.BuiltIn, new List<Column<Profile>>
        {
            new Column<Profile>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Profile>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<Profile>("built_in", x => x.BuiltIn, (x, r, i) => x.BuiltIn = r.Flag(i)),
            new Column<Profile>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Profile>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Profile>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<Profile>("document", x => x.Document, (x, r, i) => x.Document = r.JsonOrNull(i), true),
            new Column<Profile>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Profile>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
