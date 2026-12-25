namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class SuiteTable
    {
        internal static readonly Table<Suite> Map = new Table<Suite>("suites", TenantModeEnum.BuiltIn, new List<Column<Suite>>
        {
            new Column<Suite>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Suite>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<Suite>("built_in", x => x.BuiltIn, (x, r, i) => x.BuiltIn = r.Flag(i)),
            new Column<Suite>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Suite>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Suite>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<Suite>("file_count", x => x.FileCount, (x, r, i) => x.FileCount = r.Int(i)),
            new Column<Suite>("size_bytes", x => x.SizeBytes, (x, r, i) => x.SizeBytes = r.Long(i)),
            new Column<Suite>("suite_count", x => x.SuiteCount, (x, r, i) => x.SuiteCount = r.Int(i)),
            new Column<Suite>("template_count", x => x.TemplateCount, (x, r, i) => x.TemplateCount = r.Int(i)),
            new Column<Suite>("dimensions", x => x.Dimensions, (x, r, i) => x.Dimensions = r.Texts(i)),
            new Column<Suite>("valid", x => x.Valid, (x, r, i) => x.Valid = r.Flag(i)),
            new Column<Suite>("errors", x => x.Errors, (x, r, i) => x.Errors = r.Texts(i)),
            new Column<Suite>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Suite>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
