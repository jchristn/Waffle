namespace Waffle.Server.Core.Database
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Storage of users.
    /// </summary>
    public interface IUserMethods : IEntityMethods<User>
    {
        /// <summary>
        /// Every user with an email address, one for each tenant that has it.
        /// </summary>
        /// <param name="email">Email address in lower case.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Users.</returns>
        Task<List<User>> ReadByEmailAsync(string email, CancellationToken token = default);

        /// <summary>
        /// Count active users with a role.
        /// </summary>
        /// <param name="scope">Tenants to look in.</param>
        /// <param name="role">Role.</param>
        /// <param name="exceptUserId">User to leave out, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountActiveAsync(TenantScope scope, RoleEnum role, string? exceptUserId, CancellationToken token = default);
    }
}
