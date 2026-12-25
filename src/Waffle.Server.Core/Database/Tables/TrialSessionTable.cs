namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class TrialSessionTable
    {
        internal static readonly Table<TrialSession> Map = new Table<TrialSession>("trial_sessions", TenantModeEnum.Required, new List<Column<TrialSession>>
        {
            new Column<TrialSession>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<TrialSession>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<TrialSession>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<TrialSession>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<TrialSession>("session_index", x => x.SessionIndex, (x, r, i) => x.SessionIndex = r.Int(i)),
            new Column<TrialSession>("message_count", x => x.MessageCount, (x, r, i) => x.MessageCount = r.Int(i)),
            new Column<TrialSession>("turn_count", x => x.TurnCount, (x, r, i) => x.TurnCount = r.Int(i)),
            new Column<TrialSession>("tool_call_count", x => x.ToolCallCount, (x, r, i) => x.ToolCallCount = r.Int(i)),
            new Column<TrialSession>("malformed_calls", x => x.MalformedCalls, (x, r, i) => x.MalformedCalls = r.Int(i)),
            new Column<TrialSession>("iteration_limit_reached", x => x.IterationLimitReached, (x, r, i) => x.IterationLimitReached = r.Flag(i)),
            new Column<TrialSession>("transcript_payload_id", x => x.TranscriptPayloadId, (x, r, i) => x.TranscriptPayloadId = r.TextOrNull(i)),
            new Column<TrialSession>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Position, new SortColumn("session_index", SortKindEnum.Number, false) }
            },
            DefaultOrder = EnumerationOrderEnum.PositionAscending
        };
    }
}
