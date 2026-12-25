namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class PerformanceSampleTable
    {
        internal static readonly Table<PerformanceSample> Map = new Table<PerformanceSample>("performance_samples", TenantModeEnum.Required, new List<Column<PerformanceSample>>
        {
            new Column<PerformanceSample>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<PerformanceSample>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<PerformanceSample>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<PerformanceSample>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<PerformanceSample>("probe", x => x.Probe, (x, r, i) => x.Probe = r.Text(i)),
            new Column<PerformanceSample>("workload", x => x.Workload, (x, r, i) => x.Workload = r.TextOrNull(i)),
            new Column<PerformanceSample>("warmup", x => x.Warmup, (x, r, i) => x.Warmup = r.Flag(i)),
            new Column<PerformanceSample>("concurrency", x => x.Concurrency, (x, r, i) => x.Concurrency = r.Int(i)),
            new Column<PerformanceSample>("exclusive", x => x.Exclusive, (x, r, i) => x.Exclusive = r.FlagOrNull(i)),
            new Column<PerformanceSample>("target_input_tokens", x => x.TargetInputTokens, (x, r, i) => x.TargetInputTokens = r.IntOrNull(i)),
            new Column<PerformanceSample>("input_tokens", x => x.InputTokens, (x, r, i) => x.InputTokens = r.LongOrNull(i)),
            new Column<PerformanceSample>("output_tokens", x => x.OutputTokens, (x, r, i) => x.OutputTokens = r.LongOrNull(i)),
            new Column<PerformanceSample>("tokens_source", x => x.TokensSource, (x, r, i) => x.TokensSource = r.TextOrNull(i)),
            new Column<PerformanceSample>("headers_ms", x => x.HeadersMs, (x, r, i) => x.HeadersMs = r.NumberOrNull(i)),
            new Column<PerformanceSample>("first_byte_ms", x => x.FirstByteMs, (x, r, i) => x.FirstByteMs = r.NumberOrNull(i)),
            new Column<PerformanceSample>("first_output_ms", x => x.FirstOutputMs, (x, r, i) => x.FirstOutputMs = r.NumberOrNull(i)),
            new Column<PerformanceSample>("last_output_ms", x => x.LastOutputMs, (x, r, i) => x.LastOutputMs = r.NumberOrNull(i)),
            new Column<PerformanceSample>("total_ms", x => x.TotalMs, (x, r, i) => x.TotalMs = r.NumberOrNull(i)),
            new Column<PerformanceSample>("output_tokens_per_second", x => x.OutputTokensPerSecond, (x, r, i) => x.OutputTokensPerSecond = r.NumberOrNull(i)),
            new Column<PerformanceSample>("end_to_end_tokens_per_second", x => x.EndToEndTokensPerSecond, (x, r, i) => x.EndToEndTokensPerSecond = r.NumberOrNull(i)),
            new Column<PerformanceSample>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<PerformanceSample>("error", x => x.Error, (x, r, i) => x.Error = r.TextOrNull(i)),
            new Column<PerformanceSample>("missing", x => x.Missing, (x, r, i) => x.Missing = r.Map(i)),
            new Column<PerformanceSample>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Duration, new SortColumn("total_ms", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
