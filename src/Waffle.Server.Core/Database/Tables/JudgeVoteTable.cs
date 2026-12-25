namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class JudgeVoteTable
    {
        internal static readonly Table<JudgeVote> Map = new Table<JudgeVote>("judge_votes", TenantModeEnum.Required, new List<Column<JudgeVote>>
        {
            new Column<JudgeVote>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<JudgeVote>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<JudgeVote>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.Text(i)),
            new Column<JudgeVote>("trial_id", x => x.TrialId, (x, r, i) => x.TrialId = r.Text(i)),
            new Column<JudgeVote>("check_id", x => x.CheckId, (x, r, i) => x.CheckId = r.TextOrNull(i)),
            new Column<JudgeVote>("vote_number", x => x.VoteNumber, (x, r, i) => x.VoteNumber = r.Int(i)),
            new Column<JudgeVote>("judge_model", x => x.JudgeModel, (x, r, i) => x.JudgeModel = r.TextOrNull(i)),
            new Column<JudgeVote>("passed", x => x.Passed, (x, r, i) => x.Passed = r.FlagOrNull(i)),
            new Column<JudgeVote>("confidence", x => x.Confidence, (x, r, i) => x.Confidence = r.NumberOrNull(i)),
            new Column<JudgeVote>("evidence", x => x.Evidence, (x, r, i) => x.Evidence = r.TextOrNull(i)),
            new Column<JudgeVote>("request_id", x => x.RequestId, (x, r, i) => x.RequestId = r.TextOrNull(i)),
            new Column<JudgeVote>("prompt_payload_id", x => x.PromptPayloadId, (x, r, i) => x.PromptPayloadId = r.TextOrNull(i)),
            new Column<JudgeVote>("reply_payload_id", x => x.ReplyPayloadId, (x, r, i) => x.ReplyPayloadId = r.TextOrNull(i)),
            new Column<JudgeVote>("attempts", x => x.Attempts, (x, r, i) => x.Attempts = r.Int(i)),
            new Column<JudgeVote>("parse_failures", x => x.ParseFailures, (x, r, i) => x.ParseFailures = r.Int(i)),
            new Column<JudgeVote>("agreement", x => x.Agreement, (x, r, i) => x.Agreement = r.NumberOrNull(i)),
            new Column<JudgeVote>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Parent = "run_id",
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
