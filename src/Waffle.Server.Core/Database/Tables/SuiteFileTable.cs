namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class SuiteFileTable
    {
        internal static readonly Table<SuiteFile> Map = new Table<SuiteFile>("suite_files", TenantModeEnum.BuiltIn, new List<Column<SuiteFile>>
        {
            new Column<SuiteFile>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<SuiteFile>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<SuiteFile>("suite_id", x => x.SuiteId, (x, r, i) => x.SuiteId = r.Text(i)),
            new Column<SuiteFile>("path", x => x.Path, (x, r, i) => x.Path = r.Text(i)),
            new Column<SuiteFile>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<SuiteFile>("size_bytes", x => x.SizeBytes, (x, r, i) => x.SizeBytes = r.Long(i)),
            new Column<SuiteFile>("content", x => x.Content, (x, r, i) => x.Content = r.TextOrNull(i), true),
            new Column<SuiteFile>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "path" },
            Parent = "suite_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("path", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.NameAscending
        };
    }
}
