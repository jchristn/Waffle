namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class WorkspaceCommandTable
    {
        internal static readonly Table<WorkspaceCommand> Map = new Table<WorkspaceCommand>("workspace_commands", TenantModeEnum.Required, new List<Column<WorkspaceCommand>>
        {
            new Column<WorkspaceCommand>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<WorkspaceCommand>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<WorkspaceCommand>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<WorkspaceCommand>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.TextOrNull(i)),
            new Column<WorkspaceCommand>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<WorkspaceCommand>("executable", x => x.Executable, (x, r, i) => x.Executable = r.Text(i)),
            new Column<WorkspaceCommand>("arguments", x => x.Arguments, (x, r, i) => x.Arguments = r.Texts(i)),
            new Column<WorkspaceCommand>("working_directory", x => x.WorkingDirectory, (x, r, i) => x.WorkingDirectory = r.TextOrNull(i)),
            new Column<WorkspaceCommand>("environment_names", x => x.EnvironmentNames, (x, r, i) => x.EnvironmentNames = r.Texts(i)),
            new Column<WorkspaceCommand>("exit_code", x => x.ExitCode, (x, r, i) => x.ExitCode = r.IntOrNull(i)),
            new Column<WorkspaceCommand>("start_offset_ms", x => x.StartOffsetMs, (x, r, i) => x.StartOffsetMs = r.NumberOrNull(i)),
            new Column<WorkspaceCommand>("duration_ms", x => x.DurationMs, (x, r, i) => x.DurationMs = r.NumberOrNull(i)),
            new Column<WorkspaceCommand>("cpu_ms", x => x.CpuMs, (x, r, i) => x.CpuMs = r.NumberOrNull(i)),
            new Column<WorkspaceCommand>("peak_memory_bytes", x => x.PeakMemoryBytes, (x, r, i) => x.PeakMemoryBytes = r.LongOrNull(i)),
            new Column<WorkspaceCommand>("timed_out", x => x.TimedOut, (x, r, i) => x.TimedOut = r.Flag(i)),
            new Column<WorkspaceCommand>("truncated", x => x.Truncated, (x, r, i) => x.Truncated = r.Flag(i)),
            new Column<WorkspaceCommand>("stdout_bytes", x => x.StdoutBytes, (x, r, i) => x.StdoutBytes = r.Long(i)),
            new Column<WorkspaceCommand>("stderr_bytes", x => x.StderrBytes, (x, r, i) => x.StderrBytes = r.Long(i)),
            new Column<WorkspaceCommand>("stdout_payload_id", x => x.StdoutPayloadId, (x, r, i) => x.StdoutPayloadId = r.TextOrNull(i)),
            new Column<WorkspaceCommand>("stderr_payload_id", x => x.StderrPayloadId, (x, r, i) => x.StderrPayloadId = r.TextOrNull(i)),
            new Column<WorkspaceCommand>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "executable" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Duration, new SortColumn("duration_ms", SortKindEnum.Number, true) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
