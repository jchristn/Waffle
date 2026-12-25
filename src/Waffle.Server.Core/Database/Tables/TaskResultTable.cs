namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TaskResultTable
    {
        internal static readonly Table<TaskResult> Map = new Table<TaskResult>("task_results", TenantModeEnum.Required, new List<Column<TaskResult>>
        {
            new Column<TaskResult>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<TaskResult>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<TaskResult>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<TaskResult>("pack_id", x => x.PackId, (x, r, i) => x.PackId = r.TextOrNull(i)),
            new Column<TaskResult>("pack_name", x => x.PackName, (x, r, i) => x.PackName = r.Text(i)),
            new Column<TaskResult>("pack_hash", x => x.PackHash, (x, r, i) => x.PackHash = r.TextOrNull(i)),
            new Column<TaskResult>("task", x => x.Task, (x, r, i) => x.Task = r.Text(i)),
            new Column<TaskResult>("trial_number", x => x.TrialNumber, (x, r, i) => x.TrialNumber = r.Int(i)),
            new Column<TaskResult>("outcome", x => x.Outcome, (x, r, i) => x.Outcome = r.Text(i)),
            new Column<TaskResult>("score", x => x.Score, (x, r, i) => x.Score = r.NumberOrNull(i)),
            new Column<TaskResult>("reason", x => x.Reason, (x, r, i) => x.Reason = r.TextOrNull(i)),
            new Column<TaskResult>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<TaskResult>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.TextOrNull(i)),
            new Column<TaskResult>("mutants", x => x.Mutants, (x, r, i) => x.Mutants = r.Mutants(i)),
            new Column<TaskResult>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "task" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("task", SortKindEnum.Text, false) },
                { SortKeyEnum.Score, new SortColumn("score", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
