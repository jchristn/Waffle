namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PackFileTable
    {
        internal static readonly Table<PackFile> Map = new Table<PackFile>("pack_files", TenantModeEnum.Required, new List<Column<PackFile>>
        {
            new Column<PackFile>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<PackFile>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<PackFile>("pack_id", x => x.PackId, (x, r, i) => x.PackId = r.Text(i)),
            new Column<PackFile>("path", x => x.Path, (x, r, i) => x.Path = r.Text(i)),
            new Column<PackFile>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<PackFile>("size_bytes", x => x.SizeBytes, (x, r, i) => x.SizeBytes = r.Long(i)),
            new Column<PackFile>("payload_id", x => x.PayloadId, (x, r, i) => x.PayloadId = r.TextOrNull(i)),
            new Column<PackFile>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "path" },
            Parent = "pack_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("path", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.NameAscending
        };
    }
}
