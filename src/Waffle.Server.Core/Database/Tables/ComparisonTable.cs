namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class ComparisonTable
    {
        internal static readonly Table<Comparison> Map = new Table<Comparison>("comparisons", TenantModeEnum.Required, new List<Column<Comparison>>
        {
            new Column<Comparison>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Comparison>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Comparison>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Comparison>("baseline_run_id", x => x.BaselineRunId, (x, r, i) => x.BaselineRunId = r.Text(i)),
            new Column<Comparison>("candidate_run_id", x => x.CandidateRunId, (x, r, i) => x.CandidateRunId = r.Text(i)),
            new Column<Comparison>("baseline_id", x => x.BaselineId, (x, r, i) => x.BaselineId = r.TextOrNull(i)),
            new Column<Comparison>("tolerance", x => x.Tolerance, (x, r, i) => x.Tolerance = r.Number(i)),
            new Column<Comparison>("regression", x => x.Regression, (x, r, i) => x.Regression = r.Flag(i)),
            new Column<Comparison>("result", x => x.Result, (x, r, i) => x.Result = r.Text(i)),
            new Column<Comparison>("warnings", x => x.Warnings, (x, r, i) => x.Warnings = r.Texts(i)),
            new Column<Comparison>("report", x => x.Report, (x, r, i) => x.Report = r.JsonOrNull(i), true),
            new Column<Comparison>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Comparison>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
