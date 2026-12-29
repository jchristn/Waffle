namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class StoredTestChangeTable
    {
        internal static readonly Table<StoredTestChange> Map = new Table<StoredTestChange>("test_changes", TenantModeEnum.Required, new List<Column<StoredTestChange>>
        {
            new Column<StoredTestChange>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<StoredTestChange>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<StoredTestChange>("test_id", x => x.TestId, (x, r, i) => x.TestId = r.Text(i)),
            new Column<StoredTestChange>("suite", x => x.Suite, (x, r, i) => x.Suite = r.Text(i)),
            new Column<StoredTestChange>("base_version", x => x.BaseVersion, (x, r, i) => x.BaseVersion = r.Int(i)),
            new Column<StoredTestChange>("hash", x => x.Hash, (x, r, i) => x.Hash = r.Text(i)),
            new Column<StoredTestChange>("size_chars", x => x.SizeChars, (x, r, i) => x.SizeChars = r.Long(i)),
            new Column<StoredTestChange>("template", x => x.Template, (x, r, i) => x.Template = r.TextOrNull(i), true),
            new Column<StoredTestChange>("changed_by_user_id", x => x.ChangedByUserId, (x, r, i) => x.ChangedByUserId = r.TextOrNull(i)),
            new Column<StoredTestChange>("changed_by_name", x => x.ChangedByName, (x, r, i) => x.ChangedByName = r.TextOrNull(i)),
            new Column<StoredTestChange>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<StoredTestChange>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "test_id" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("test_id", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.NameAscending
        };
    }
}
