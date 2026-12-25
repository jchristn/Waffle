namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PackTable
    {
        internal static readonly Table<Pack> Map = new Table<Pack>("packs", TenantModeEnum.Required, new List<Column<Pack>>
        {
            new Column<Pack>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Pack>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Pack>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Pack>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Pack>("version", x => x.Version, (x, r, i) => x.Version = r.TextOrNull(i)),
            new Column<Pack>("language", x => x.Language, (x, r, i) => x.Language = r.TextOrNull(i)),
            new Column<Pack>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<Pack>("file_count", x => x.FileCount, (x, r, i) => x.FileCount = r.Int(i)),
            new Column<Pack>("size_bytes", x => x.SizeBytes, (x, r, i) => x.SizeBytes = r.Long(i)),
            new Column<Pack>("task_count", x => x.TaskCount, (x, r, i) => x.TaskCount = r.Int(i)),
            new Column<Pack>("valid", x => x.Valid, (x, r, i) => x.Valid = r.Flag(i)),
            new Column<Pack>("errors", x => x.Errors, (x, r, i) => x.Errors = r.Texts(i)),
            new Column<Pack>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Pack>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
