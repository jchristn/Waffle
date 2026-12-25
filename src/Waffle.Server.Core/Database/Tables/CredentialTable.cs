namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class CredentialTable
    {
        internal static readonly Table<Credential> Map = new Table<Credential>("credentials", TenantModeEnum.Required, new List<Column<Credential>>
        {
            new Column<Credential>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<Credential>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<Credential>("user_id", x => x.UserId, (x, r, i) => x.UserId = r.Text(i)),
            new Column<Credential>("name", x => x.Name, (x, r, i) => x.Name = r.Text(i)),
            new Column<Credential>("access_key", x => x.AccessKey, (x, r, i) => x.AccessKey = r.Text(i)),
            new Column<Credential>("secret_hash", x => x.SecretHash, (x, r, i) => x.SecretHash = r.Text(i)),
            new Column<Credential>("secret_last4", x => x.SecretLast4, (x, r, i) => x.SecretLast4 = r.Text(i)),
            new Column<Credential>("role", x => x.Role, (x, r, i) => x.Role = r.Enum<RoleEnum>(i)),
            new Column<Credential>("active", x => x.Active, (x, r, i) => x.Active = r.Flag(i)),
            new Column<Credential>("expires_utc", x => x.ExpiresUtc, (x, r, i) => x.ExpiresUtc = r.TimeOrNull(i)),
            new Column<Credential>("last_used_utc", x => x.LastUsedUtc, (x, r, i) => x.LastUsedUtc = r.TimeOrNull(i)),
            new Column<Credential>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<Credential>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "name", "access_key" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("name", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
