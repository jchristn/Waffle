namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class JudgeTable
    {
        internal static readonly Table<Judge> Map = new Table<Judge>("judges", TenantModeEnum.Required, new List<Column<Judge>>
        {
            new Column<Judge>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Judge>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Judge>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Judge>("description", x => x.Description, (x, r, i) => x.Description = r.TextOrNull(i)),
            new Column<Judge>("subject_id", x => x.SubjectId, (x, r, i) => x.SubjectId = r.Text(i)),
            new Column<Judge>("family", x => x.Family, (x, r, i) => x.Family = r.TextOrNull(i)),
            new Column<Judge>("kappa", x => x.Kappa, (x, r, i) => x.Kappa = r.NumberOrNull(i)),
            new Column<Judge>("max_tokens", x => x.MaxTokens, (x, r, i) => x.MaxTokens = r.Int(i)),
            new Column<Judge>("max_retries", x => x.MaxRetries, (x, r, i) => x.MaxRetries = r.Int(i)),
            new Column<Judge>("active", x => x.Active, (x, r, i) => x.Active = r.Flag(i)),
            new Column<Judge>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Judge>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
