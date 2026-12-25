namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class SecretTable
    {
        internal static readonly Table<Secret> Map = new Table<Secret>("secrets", TenantModeEnum.Required, new List<Column<Secret>>
        {
            new Column<Secret>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Secret>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Secret>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Secret>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Secret>("last4", x => x.Last4, (x, r, i) => x.Last4 = r.TextOrNull(i)),
            new Column<Secret>("value_encrypted", x => x.ValueEncrypted, (x, r, i) => x.ValueEncrypted = r.Text(i)),
            new Column<Secret>("key_id", x => x.KeyId, (x, r, i) => x.KeyId = r.TextOrNull(i)),
            new Column<Secret>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Secret>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
