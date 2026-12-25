namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class RunnerTable
    {
        internal static readonly Table<Runner> Map = new Table<Runner>("runners", TenantModeEnum.Required, new List<Column<Runner>>
        {
            new Column<Runner>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Runner>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Runner>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Runner>("labels", x => x.Labels, (x, r, i) => x.Labels = r.Texts(i)),
            new Column<Runner>("state", x => x.State, (x, r, i) => x.State = r.Enum<RunnerStateEnum>(i)),
            new Column<Runner>("version", x => x.Version, (x, r, i) => x.Version = r.TextOrNull(i)),
            new Column<Runner>("platform", x => x.Platform, (x, r, i) => x.Platform = r.TextOrNull(i)),
            new Column<Runner>("capabilities", x => x.Capabilities, (x, r, i) => x.Capabilities = r.Texts(i)),
            new Column<Runner>("max_runs", x => x.MaxRuns, (x, r, i) => x.MaxRuns = r.Int(i)),
            new Column<Runner>("active_runs", x => x.ActiveRuns, (x, r, i) => x.ActiveRuns = r.Int(i)),
            new Column<Runner>("credential_hash", x => x.CredentialHash, (x, r, i) => x.CredentialHash = r.Text(i)),
            new Column<Runner>("connected_utc", x => x.ConnectedUtc, (x, r, i) => x.ConnectedUtc = r.TimeOrNull(i)),
            new Column<Runner>("last_seen_utc", x => x.LastSeenUtc, (x, r, i) => x.LastSeenUtc = r.TimeOrNull(i)),
            new Column<Runner>("revoked_utc", x => x.RevokedUtc, (x, r, i) => x.RevokedUtc = r.TimeOrNull(i)),
            new Column<Runner>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Runner>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
