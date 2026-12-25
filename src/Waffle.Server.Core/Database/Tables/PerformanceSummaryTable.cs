namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PerformanceSummaryTable
    {
        internal static readonly Table<PerformanceSummary> Map = new Table<PerformanceSummary>("performance_summaries", TenantModeEnum.Required, new List<Column<PerformanceSummary>>
        {
            new Column<PerformanceSummary>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<PerformanceSummary>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<PerformanceSummary>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<PerformanceSummary>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<PerformanceSummary>("probe", x => x.Probe, (x, r, i) => x.Probe = r.Text(i)),
            new Column<PerformanceSummary>("workload", x => x.Workload, (x, r, i) => x.Workload = r.TextOrNull(i)),
            new Column<PerformanceSummary>("metric", x => x.Metric, (x, r, i) => x.Metric = r.Text(i)),
            new Column<PerformanceSummary>("unit", x => x.Unit, (x, r, i) => x.Unit = r.TextOrNull(i)),
            new Column<PerformanceSummary>("concurrency", x => x.Concurrency, (x, r, i) => x.Concurrency = r.Int(i)),
            new Column<PerformanceSummary>("sample_count", x => x.SampleCount, (x, r, i) => x.SampleCount = r.Int(i)),
            new Column<PerformanceSummary>("failure_count", x => x.FailureCount, (x, r, i) => x.FailureCount = r.Int(i)),
            new Column<PerformanceSummary>("minimum", x => x.Minimum, (x, r, i) => x.Minimum = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("median", x => x.Median, (x, r, i) => x.Median = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("mean", x => x.Mean, (x, r, i) => x.Mean = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("maximum", x => x.Maximum, (x, r, i) => x.Maximum = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("standard_deviation", x => x.StandardDeviation, (x, r, i) => x.StandardDeviation = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("p95", x => x.P95, (x, r, i) => x.P95 = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("p99", x => x.P99, (x, r, i) => x.P99 = r.NumberOrNull(i)),
            new Column<PerformanceSummary>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
