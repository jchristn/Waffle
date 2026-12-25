namespace Waffle.Server.Core.Database.Tables
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal static class UserTable
    {
        internal static readonly Table<User> Map = new Table<User>("users", TenantModeEnum.Required, new List<Column<User>>
        {
            new Column<User>("id", x => x.Id, (x, r, i) => x.Id = r.Text(i)),
            new Column<User>("tenant_id", x => x.TenantId, (x, r, i) => x.TenantId = r.Text(i)),
            new Column<User>("email", x => x.Email, (x, r, i) => x.Email = r.Text(i)),
            new Column<User>("first_name", x => x.FirstName, (x, r, i) => x.FirstName = r.TextOrNull(i)),
            new Column<User>("last_name", x => x.LastName, (x, r, i) => x.LastName = r.TextOrNull(i)),
            new Column<User>("role", x => x.Role, (x, r, i) => x.Role = r.Enum<RoleEnum>(i)),
            new Column<User>("active", x => x.Active, (x, r, i) => x.Active = r.Flag(i)),
            new Column<User>("protected", x => x.Protected, (x, r, i) => x.Protected = r.Flag(i)),
            new Column<User>("password_hash", x => x.PasswordHash, (x, r, i) => x.PasswordHash = r.Text(i)),
            new Column<User>("last_login_utc", x => x.LastLoginUtc, (x, r, i) => x.LastLoginUtc = r.TimeOrNull(i)),
            new Column<User>("updated_utc", x => x.UpdatedUtc, (x, r, i) => x.UpdatedUtc = r.Time(i)),
            new Column<User>("created_utc", x => x.CreatedUtc, (x, r, i) => x.CreatedUtc = r.Time(i))
        })
        {
            Search = new List<string> { "email", "first_name", "last_name" },
            Sorts = new Dictionary<SortKeyEnum, SortColumn>
            {
                { SortKeyEnum.Created, new SortColumn("created_utc", SortKindEnum.Time, false) },
                { SortKeyEnum.Name, new SortColumn("email", SortKindEnum.Text, false) }
            },
            DefaultOrder = EnumerationOrderEnum.CreatedDescending
        };
    }
}
