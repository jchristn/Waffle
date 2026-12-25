namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class CheckTable
    {
        internal static readonly Table<Check> Map = new Table<Check>("checks", TenantModeEnum.Required, new List<Column<Check>>
        {
            new Column<Check>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Check>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Check>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<Check>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<Check>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<Check>("case_id", x => x.CaseId, (x, r, i) => x.CaseId = r.Text(i)),
            new Column<Check>("template", x => x.Template, (x, r, i) => x.Template = r.Text(i)),
            new Column<Check>("dimension", x => x.Dimension, (x, r, i) => x.Dimension = r.Text(i)),
            new Column<Check>("sub_dimension", x => x.SubDimension, (x, r, i) => x.SubDimension = r.Text(i)),
            new Column<Check>("check_key", x => x.CheckKey, (x, r, i) => x.CheckKey = r.Text(i)),
            new Column<Check>("status", x => x.Status, (x, r, i) => x.Status = r.Text(i)),
            new Column<Check>("grader", x => x.Grader, (x, r, i) => x.Grader = r.Text(i)),
            new Column<Check>("judged", x => x.Judged, (x, r, i) => x.Judged = r.Flag(i)),
            new Column<Check>("required", x => x.Required, (x, r, i) => x.Required = r.Flag(i)),
            new Column<Check>("group_name", x => x.GroupName, (x, r, i) => x.GroupName = r.TextOrNull(i)),
            new Column<Check>("confidence", x => x.Confidence, (x, r, i) => x.Confidence = r.NumberOrNull(i)),
            new Column<Check>("answered", x => x.Answered, (x, r, i) => x.Answered = r.FlagOrNull(i)),
            new Column<Check>("evidence", x => x.Evidence, (x, r, i) => x.Evidence = r.TextOrNull(i)),
            new Column<Check>("expected", x => x.Expected, (x, r, i) => x.Expected = r.TextOrNull(i)),
            new Column<Check>("observed", x => x.Observed, (x, r, i) => x.Observed = r.TextOrNull(i)),
            new Column<Check>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<Check>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "check_key", "evidence" },
            SearchesContent = true,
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
