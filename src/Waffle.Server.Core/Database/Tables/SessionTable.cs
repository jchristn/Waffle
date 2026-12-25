namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class SessionTable
    {
        internal static readonly Table<Session> Map = new Table<Session>("sessions", TenantModeEnum.Required, new List<Column<Session>>
        {
            new Column<Session>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Session>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Session>("user_id", x => x.UserId, (x, r, i) => x.UserId = r.Text(i)),
            new Column<Session>("token_hash", x => x.TokenHash, (x, r, i) => x.TokenHash = r.Text(i)),
            new Column<Session>("source_ip", x => x.SourceIp, (x, r, i) => x.SourceIp = r.TextOrNull(i)),
            new Column<Session>("user_agent", x => x.UserAgent, (x, r, i) => x.UserAgent = r.TextOrNull(i)),
            new Column<Session>("expires_utc", x => x.ExpiresUtc, (x, r, i) => x.ExpiresUtc = r.Time(i)),
            new Column<Session>("last_used_utc", x => x.LastUsedUtc, (x, r, i) => x.LastUsedUtc = r.TimeOrNull(i)),
            new Column<Session>("revoked_utc", x => x.RevokedUtc, (x, r, i) => x.RevokedUtc = r.TimeOrNull(i)),
            new Column<Session>("revocation_reason", x => x.RevocationReason, (x, r, i) => x.RevocationReason = r.TextOrNull(i)),
            new Column<Session>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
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
