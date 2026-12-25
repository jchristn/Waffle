namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Database.Tables;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    internal sealed class UserMethods : EntityMethods<User>, IUserMethods
    {
        internal UserMethods(DatabaseBase database) : base(database, UserTable.Map)
        {
        }

        public Task<List<User>> ReadByEmailAsync(string email, CancellationToken token = default)
        {
            Require.NotBlank(email, nameof(email));
            return WhereAsync(TenantScope.All, "email", email, " ORDER BY created_utc, id LIMIT 100", token);
        }

        public Task<long> CountActiveAsync(TenantScope scope, RoleEnum role, string? exceptUserId, CancellationToken token = default)
        {
            Require.NotNull(scope, nameof(scope));
            SqlConditions conditions = new SqlConditions();
            conditions.Tenant(Table.Mode, scope);
            conditions.Equal("role", Require.Defined(role, nameof(role)));
            conditions.Equal("active", true);
            if (exceptUserId != null) conditions.Raw("id <> " + conditions.Add(exceptUserId));
            return Database.ReadAsync(sql => sql.ScalarAsync("SELECT COUNT(*) FROM users" + conditions.Where, conditions.Values), token);
        }
    }
}
