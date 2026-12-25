namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunEventTable
    {
        internal static readonly Table<RunEvent> Map = new Table<RunEvent>("run_events", TenantModeEnum.Required, new List<Column<RunEvent>>
        {
            new Column<RunEvent>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunEvent>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunEvent>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<RunEvent>("sequence", x => x.Sequence, (x, r, i) => x.Sequence = r.Long(i)),
            new Column<RunEvent>("kind", x => x.Kind, (x, r, i) => x.Kind = r.Text(i)),
            new Column<RunEvent>("severity", x => x.Severity, (x, r, i) => x.Severity = r.Text(i)),
            new Column<RunEvent>("code", x => x.Code, (x, r, i) => x.Code = r.TextOrNull(i)),
            new Column<RunEvent>("message", x => x.Message, (x, r, i) => x.Message = r.TextOrNull(i)),
            new Column<RunEvent>("parameters", x => x.Parameters, (x, r, i) => x.Parameters = r.Map(i)),
            new Column<RunEvent>("case_id", x => x.CaseId, (x, r, i) => x.CaseId = r.TextOrNull(i)),
            new Column<RunEvent>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.TextOrNull(i)),
            new Column<RunEvent>("offset_ms", x => x.OffsetMs, (x, r, i) => x.OffsetMs = r.NumberOrNull(i)),
            new Column<RunEvent>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "message" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("sequence", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
