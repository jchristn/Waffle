namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class FileChangeTable
    {
        internal static readonly Table<FileChange> Map = new Table<FileChange>("file_changes", TenantModeEnum.Required, new List<Column<FileChange>>
        {
            new Column<FileChange>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<FileChange>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<FileChange>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<FileChange>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<FileChange>("session_id", x => x.SessionId, (x, r, i) => x.SessionId = r.TextOrNull(i)),
            new Column<FileChange>("position", x => x.Position, (x, r, i) => x.Position = r.Int(i)),
            new Column<FileChange>("path", x => x.Path, (x, r, i) => x.Path = r.Text(i)),
            new Column<FileChange>("operation", x => x.Operation, (x, r, i) => x.Operation = r.Text(i)),
            new Column<FileChange>("size_before", x => x.SizeBefore, (x, r, i) => x.SizeBefore = r.LongOrNull(i)),
            new Column<FileChange>("size_after", x => x.SizeAfter, (x, r, i) => x.SizeAfter = r.LongOrNull(i)),
            new Column<FileChange>("hash_before", x => x.HashBefore, (x, r, i) => x.HashBefore = r.TextOrNull(i)),
            new Column<FileChange>("hash_after", x => x.HashAfter, (x, r, i) => x.HashAfter = r.TextOrNull(i)),
            new Column<FileChange>("lines_before", x => x.LinesBefore, (x, r, i) => x.LinesBefore = r.IntOrNull(i)),
            new Column<FileChange>("lines_after", x => x.LinesAfter, (x, r, i) => x.LinesAfter = r.IntOrNull(i)),
            new Column<FileChange>("byte_order_mark", x => x.ByteOrderMark, (x, r, i) => x.ByteOrderMark = r.FlagOrNull(i)),
            new Column<FileChange>("line_endings", x => x.LineEndings, (x, r, i) => x.LineEndings = r.TextOrNull(i)),
            new Column<FileChange>("before_payload_id", x => x.BeforePayloadId, (x, r, i) => x.BeforePayloadId = r.TextOrNull(i)),
            new Column<FileChange>("after_payload_id", x => x.AfterPayloadId, (x, r, i) => x.AfterPayloadId = r.TextOrNull(i)),
            new Column<FileChange>("diff_payload_id", x => x.DiffPayloadId, (x, r, i) => x.DiffPayloadId = r.TextOrNull(i)),
            new Column<FileChange>("lines_added", x => x.LinesAdded, (x, r, i) => x.LinesAdded = r.IntOrNull(i)),
            new Column<FileChange>("lines_removed", x => x.LinesRemoved, (x, r, i) => x.LinesRemoved = r.IntOrNull(i)),
            new Column<FileChange>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "path" },
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("position", SortKindEnum.Number, false) },
                { SortKeyEnum.Name, new SortColumn("path", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
