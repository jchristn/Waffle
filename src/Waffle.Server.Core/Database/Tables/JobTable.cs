namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class JobTable
    {
        internal static readonly Table<Job> Map = new Table<Job>("jobs", TenantModeEnum.Loose, new List<Column<Job>>
        {
            new Column<Job>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Job>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.TextOrNull(i)),
            new Column<Job>("kind", x => x.Kind, (x, r, i) => x.Kind = r.Text(i)),
            new Column<Job>("state", x => x.State, (x, r, i) => x.State = r.Enum<JobStateEnum>(i)),
            new Column<Job>("purpose_key", x => x.PurposeKey, (x, r, i) => x.PurposeKey = r.TextOrNull(i)),
            new Column<Job>("payload", x => x.Payload, (x, r, i) => x.Payload = r.Text(i)),
            new Column<Job>("cursor", x => x.Cursor, (x, r, i) => x.Cursor = r.TextOrNull(i)),
            new Column<Job>("progress_done", x => x.ProgressDone, (x, r, i) => x.ProgressDone = r.Long(i)),
            new Column<Job>("progress_total", x => x.ProgressTotal, (x, r, i) => x.ProgressTotal = r.LongOrNull(i)),
            new Column<Job>("attempts", x => x.Attempts, (x, r, i) => x.Attempts = r.Int(i)),
            new Column<Job>("max_attempts", x => x.MaxAttempts, (x, r, i) => x.MaxAttempts = r.Int(i)),
            new Column<Job>("cancel_requested", x => x.CancelRequested, (x, r, i) => x.CancelRequested = r.Flag(i)),
            new Column<Job>("lease_owner", x => x.LeaseOwner, (x, r, i) => x.LeaseOwner = r.TextOrNull(i)),
            new Column<Job>("lease_until_utc", x => x.LeaseUntilUtc, (x, r, i) => x.LeaseUntilUtc = r.TimeOrNull(i)),
            new Column<Job>("run_id", x => x.RunId, (x, r, i) => x.RunId = r.TextOrNull(i)),
            new Column<Job>("payload_id", x => x.PayloadId, (x, r, i) => x.PayloadId = r.TextOrNull(i)),
            new Column<Job>("file_name", x => x.FileName, (x, r, i) => x.FileName = r.TextOrNull(i)),
            new Column<Job>("error_code", x => x.ErrorCode, (x, r, i) => x.ErrorCode = r.TextOrNull(i)),
            new Column<Job>("error_message", x => x.ErrorMessage, (x, r, i) => x.ErrorMessage = r.TextOrNull(i)),
            new Column<Job>("created_by_user_id", x => x.CreatedByUserId, (x, r, i) => x.CreatedByUserId = r.TextOrNull(i)),
            new Column<Job>("started_utc", x => x.StartedUtc, (x, r, i) => x.StartedUtc = r.TimeOrNull(i)),
            new Column<Job>("completed_utc", x => x.CompletedUtc, (x, r, i) => x.CompletedUtc = r.TimeOrNull(i)),
            new Column<Job>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Job>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
