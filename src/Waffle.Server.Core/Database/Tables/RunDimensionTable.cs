namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunDimensionTable
    {
        internal static readonly Table<RunDimension> Map = new Table<RunDimension>("run_dimensions", TenantModeEnum.Required, new List<Column<RunDimension>>
        {
            new Column<RunDimension>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunDimension>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunDimension>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunDimension>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<RunDimension>("dimension", x => x.Dimension, (x, r, i) => x.Dimension = r.Text(i)),
            new Column<RunDimension>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<RunDimension>("score", x => x.Score, (x, r, i) => x.Score = r.NumberOrNull(i)),
            new Column<RunDimension>("low", x => x.Low, (x, r, i) => x.Low = r.NumberOrNull(i)),
            new Column<RunDimension>("high", x => x.High, (x, r, i) => x.High = r.NumberOrNull(i)),
            new Column<RunDimension>("cases", x => x.Cases, (x, r, i) => x.Cases = r.Int(i)),
            new Column<RunDimension>("trials", x => x.Trials, (x, r, i) => x.Trials = r.Int(i)),
            new Column<RunDimension>("checks_total", x => x.ChecksTotal, (x, r, i) => x.ChecksTotal = r.Long(i)),
            new Column<RunDimension>("checks_passed", x => x.ChecksPassed, (x, r, i) => x.ChecksPassed = r.Long(i)),
            new Column<RunDimension>("checks_deterministic", x => x.ChecksDeterministic, (x, r, i) => x.ChecksDeterministic = r.Long(i)),
            new Column<RunDimension>("checks_judged", x => x.ChecksJudged, (x, r, i) => x.ChecksJudged = r.Long(i)),
            new Column<RunDimension>("checks_not_graded", x => x.ChecksNotGraded, (x, r, i) => x.ChecksNotGraded = r.Long(i)),
            new Column<RunDimension>("errors", x => x.Errors, (x, r, i) => x.Errors = r.Int(i)),
            new Column<RunDimension>("not_applicable", x => x.NotApplicable, (x, r, i) => x.NotApplicable = r.Int(i)),
            new Column<RunDimension>("confidence", x => x.Confidence, (x, r, i) => x.Confidence = r.Text(i)),
            new Column<RunDimension>("confidence_reasons", x => x.ConfidenceReasons, (x, r, i) => x.ConfidenceReasons = r.Texts(i)),
            new Column<RunDimension>("trial_agreement", x => x.TrialAgreement, (x, r, i) => x.TrialAgreement = r.NumberOrNull(i)),
            new Column<RunDimension>("paraphrase_spread", x => x.ParaphraseSpread, (x, r, i) => x.ParaphraseSpread = r.NumberOrNull(i)),
            new Column<RunDimension>("planned_cases", x => x.PlannedCases, (x, r, i) => x.PlannedCases = r.Int(i)),
            new Column<RunDimension>("completed_cases", x => x.CompletedCases, (x, r, i) => x.CompletedCases = r.Int(i)),
            new Column<RunDimension>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) },
                { SortKeyEnum.Score, new SortColumn("score", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
