namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunSubDimensionTable
    {
        internal static readonly Table<RunSubDimension> Map = new Table<RunSubDimension>("run_subdimensions", TenantModeEnum.Required, new List<Column<RunSubDimension>>
        {
            new Column<RunSubDimension>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunSubDimension>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunSubDimension>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunSubDimension>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<RunSubDimension>("dimension", x => x.Dimension, (x, r, i) => x.Dimension = r.Text(i)),
            new Column<RunSubDimension>("sub_dimension", x => x.SubDimension, (x, r, i) => x.SubDimension = r.Text(i)),
            new Column<RunSubDimension>("score", x => x.Score, (x, r, i) => x.Score = r.NumberOrNull(i)),
            new Column<RunSubDimension>("low", x => x.Low, (x, r, i) => x.Low = r.NumberOrNull(i)),
            new Column<RunSubDimension>("high", x => x.High, (x, r, i) => x.High = r.NumberOrNull(i)),
            new Column<RunSubDimension>("cases", x => x.Cases, (x, r, i) => x.Cases = r.Int(i)),
            new Column<RunSubDimension>("trials", x => x.Trials, (x, r, i) => x.Trials = r.Int(i)),
            new Column<RunSubDimension>("indicative", x => x.Indicative, (x, r, i) => x.Indicative = r.Flag(i)),
            new Column<RunSubDimension>("trap_score", x => x.TrapScore, (x, r, i) => x.TrapScore = r.NumberOrNull(i)),
            new Column<RunSubDimension>("control_score", x => x.ControlScore, (x, r, i) => x.ControlScore = r.NumberOrNull(i)),
            new Column<RunSubDimension>("confidence", x => x.Confidence, (x, r, i) => x.Confidence = r.Text(i)),
            new Column<RunSubDimension>("confidence_reasons", x => x.ConfidenceReasons, (x, r, i) => x.ConfidenceReasons = r.Texts(i)),
            new Column<RunSubDimension>("metrics", x => x.Metrics, (x, r, i) => x.Metrics = r.Numbers(i)),
            new Column<RunSubDimension>("curve", x => x.Curve, (x, r, i) => x.Curve = r.JsonOrNull(i)),
            new Column<RunSubDimension>("grid", x => x.Grid, (x, r, i) => x.Grid = r.JsonOrNull(i)),
            new Column<RunSubDimension>("calibration", x => x.Calibration, (x, r, i) => x.Calibration = r.JsonOrNull(i)),
            new Column<RunSubDimension>("planned_cases", x => x.PlannedCases, (x, r, i) => x.PlannedCases = r.Int(i)),
            new Column<RunSubDimension>("completed_cases", x => x.CompletedCases, (x, r, i) => x.CompletedCases = r.Int(i)),
            new Column<RunSubDimension>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Score, new SortColumn("score", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
