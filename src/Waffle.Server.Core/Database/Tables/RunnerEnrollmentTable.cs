namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunnerEnrollmentTable
    {
        internal static readonly Table<RunnerEnrollment> Map = new Table<RunnerEnrollment>("runner_enrollments", TenantModeEnum.Required, new List<Column<RunnerEnrollment>>
        {
            new Column<RunnerEnrollment>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<RunnerEnrollment>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<RunnerEnrollment>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<RunnerEnrollment>("labels", x => x.Labels, (x, r, i) => x.Labels = r.Texts(i)),
            new Column<RunnerEnrollment>("token_hash", x => x.TokenHash, (x, r, i) => x.TokenHash = r.Text(i)),
            new Column<RunnerEnrollment>("expires_utc", x => x.ExpiresUtc, (x, r, i) => x.ExpiresUtc = r.Time(i)),
            new Column<RunnerEnrollment>("used_utc", x => x.UsedUtc, (x, r, i) => x.UsedUtc = r.TimeOrNull(i)),
            new Column<RunnerEnrollment>("runner_id", x => x.RunnerId, (x, r, i) => x.RunnerId = r.TextOrNull(i)),
            new Column<RunnerEnrollment>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
