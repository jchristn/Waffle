namespace Waffle.Server.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Tenants, users and credentials.
    /// </summary>
    public sealed class IdentityService
    {
        private readonly IDatabase _Database;
        private readonly SecuritySettings _Settings;
        private readonly AuditService _Audit;
        private readonly ContentStore _Content;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="audit">Audit log.</param>
        /// <param name="content">Content store.</param>
        public IdentityService(IDatabase database, SecuritySettings settings, AuditService audit, ContentStore content)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Audit = Require.NotNull(audit, nameof(audit));
            _Content = Require.NotNull(content, nameof(content));
        }

        /// <summary>List tenants.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Tenant>> ListTenantsAsync(Caller caller, TenantFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            caller.Demand(RoleEnum.SystemAdministrator);
            return _Database.Tenants.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>Read a tenant.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        public async Task<Tenant> ReadTenantAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            caller.Demand(RoleEnum.SystemAdministrator);
            return await _Database.Tenants.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("tenant", id);
        }

        /// <summary>Create a tenant.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        public async Task<Tenant> CreateTenantAsync(Caller caller, TenantRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            caller.Demand(RoleEnum.SystemAdministrator);
            Tenant ret = new Tenant { Name = Input.Text(request.Name, "name", true)!, Active = request.Active ?? true, AllowViewerContent = request.AllowViewerContent ?? false };
            await _Database.Tenants.CreateAsync(ret, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "tenantCreated", "tenant", ret.Id, ret.Name, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a tenant.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Tenant.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        public async Task<Tenant> UpdateTenantAsync(Caller caller, string id, TenantRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Tenant ret = await ReadTenantAsync(caller, id, token).ConfigureAwait(false);
            if (request.Active == false && (ret.Protected || ret.Id == caller.Tenant.Id)) throw new ServerException(ErrorCodes.Protected, "This tenant cannot be disabled.");
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Active = request.Active ?? ret.Active;
            ret.AllowViewerContent = request.AllowViewerContent ?? ret.AllowViewerContent;
            ret.UpdatedUtc = Require.Now();
            await _Database.Tenants.UpdateAsync(ret, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "tenantUpdated", "tenant", ret.Id, ret.Name, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a tenant with everything in it.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteTenantAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Tenant tenant = await ReadTenantAsync(caller, id, token).ConfigureAwait(false);
            if (tenant.Protected || tenant.Id == caller.Tenant.Id) throw new ServerException(ErrorCodes.Protected, "This tenant cannot be deleted.");
            if (await _Database.Runs.CountAsync(TenantScope.For(id), RunStates.Active, token).ConfigureAwait(false) > 0) throw new ServerException(ErrorCodes.Conflict, "The tenant has active runs. Cancel them first.");
            await _Database.Tenants.DeleteAsync(TenantScope.All, id, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "tenantDeleted", "tenant", id, tenant.Name, token: token).ConfigureAwait(false);
            // Last, because the records are gone already and a job that still writes can keep a folder for a moment.
            await _Content.DeleteTenantAsync(id, token).ConfigureAwait(false);
        }

        /// <summary>List users.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<User>> ListUsersAsync(Caller caller, UserFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            caller.Demand(RoleEnum.TenantAdministrator);
            return _Database.Users.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>Read a user.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User.</returns>
        public async Task<User> ReadUserAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            caller.Demand(RoleEnum.TenantAdministrator);
            return await _Database.Users.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("user", id);
        }

        /// <summary>Create a user.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User.</returns>
        public async Task<User> CreateUserAsync(Caller caller, UserRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(request, nameof(request));
            caller.Demand(RoleEnum.TenantAdministrator);
            RoleEnum role = request.Role ?? RoleEnum.Viewer;
            CheckRole(caller, role);
            User ret = new User
            {
                TenantId = await WriteTenant.FindAsync(_Database, caller, token).ConfigureAwait(false),
                Email = Input.Email(request.Email, "email"),
                PasswordHash = PasswordHasher.Hash(Input.Password(request.Password, "password"), _Settings.PasswordIterations),
                FirstName = Input.KeepOptional(request.FirstName, null),
                LastName = Input.KeepOptional(request.LastName, null),
                Role = role,
                Active = request.Active ?? true
            };
            await _Database.Users.CreateAsync(ret, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "userCreated", "user", ret.Id, ret.Email, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Change a user. A new password, a lower role or a disabled account ends their sessions.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">User.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User.</returns>
        public async Task<User> UpdateUserAsync(Caller caller, string id, UserRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            User ret = await ReadUserAsync(caller, id, token).ConfigureAwait(false);
            // A tenant administrator must not take over an account with a higher role.
            CheckRole(caller, ret.Role);
            RoleEnum role = request.Role ?? ret.Role;
            CheckRole(caller, role);
            bool active = request.Active ?? ret.Active;
            if (role > ret.Role || !active) await CheckLossAsync(ret, token).ConfigureAwait(false);
            bool end = role != ret.Role || !active || request.Password != null;
            if (request.Email != null) ret.Email = Input.Email(request.Email, "email");
            if (request.Password != null) ret.PasswordHash = PasswordHasher.Hash(Input.Password(request.Password, "password"), _Settings.PasswordIterations);
            ret.FirstName = Input.KeepOptional(request.FirstName, ret.FirstName);
            ret.LastName = Input.KeepOptional(request.LastName, ret.LastName);
            ret.Role = role;
            ret.Active = active;
            ret.UpdatedUtc = Require.Now();
            await _Database.Users.UpdateAsync(ret, token).ConfigureAwait(false);
            if (end) await _Database.Sessions.RevokeForUserAsync(ret.Id, caller.Session?.Id, "account changed", token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "userUpdated", "user", ret.Id, ret.Email, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a user with their credentials and sessions.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteUserAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            User user = await ReadUserAsync(caller, id, token).ConfigureAwait(false);
            CheckRole(caller, user.Role);
            if (user.Id == caller.User.Id) throw new ServerException(ErrorCodes.Protected, "You cannot delete your own account.");
            await CheckLossAsync(user, token).ConfigureAwait(false);
            await _Database.Users.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "userDeleted", "user", id, user.Email, tenantId: user.TenantId, token: token).ConfigureAwait(false);
        }

        /// <summary>List credentials.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        public Task<EnumerationResult<Credential>> ListCredentialsAsync(Caller caller, CredentialFilter filter, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(filter, nameof(filter));
            caller.Demand(RoleEnum.TenantAdministrator);
            return _Database.Credentials.EnumerateAsync(caller.Scope, filter, false, token);
        }

        /// <summary>Read a credential.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential.</returns>
        public async Task<Credential> ReadCredentialAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            caller.Demand(RoleEnum.TenantAdministrator);
            return await _Database.Credentials.ReadAsync(caller.Scope, id, token).ConfigureAwait(false) ?? throw ServerException.NotFound("credential", id);
        }

        /// <summary>Create a credential.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="request">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential with its secret.</returns>
        public async Task<CredentialCreatedResponse> CreateCredentialAsync(Caller caller, CredentialRequest request, CancellationToken token = default)
        {
            Require.NotNull(request, nameof(request));
            Require.NotNull(caller, nameof(caller));
            caller.Demand(RoleEnum.TenantAdministrator);
            string userId = String.IsNullOrEmpty(request.UserId) ? caller.User.Id : request.UserId;
            User owner = await _Database.Users.ReadAsync(caller.Scope, userId, token).ConfigureAwait(false) ?? throw ServerException.Invalid("userId", "notFound", "No such user.");
            RoleEnum role = request.Role ?? RoleEnum.Viewer;
            CheckRole(caller, owner.Role);
            CheckOwner(owner, role);
            string secret = Tokens.New(Tokens.SecretPrefix);
            Credential ret = new Credential
            {
                TenantId = owner.TenantId,
                UserId = owner.Id,
                Name = Input.Text(request.Name, "name", true)!,
                AccessKey = Tokens.New(Tokens.AccessPrefix, 16),
                SecretHash = Tokens.Hash(secret),
                SecretLast4 = secret.Substring(secret.Length - 4),
                Role = role,
                Active = request.Active ?? true,
                ExpiresUtc = Expiry(request.ExpiresUtc)
            };
            await _Database.Credentials.CreateAsync(ret, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "credentialCreated", "credential", ret.Id, ret.Name, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return new CredentialCreatedResponse { Credential = ret, SecretKey = secret };
        }

        /// <summary>Change a credential.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Credential.</param>
        /// <param name="request">New values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential.</returns>
        public async Task<Credential> UpdateCredentialAsync(Caller caller, string id, CredentialRequest request, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Require.NotNull(request, nameof(request));
            Credential ret = await ReadCredentialAsync(caller, id, token).ConfigureAwait(false);
            User owner = await _Database.Users.ReadAsync(TenantScope.All, ret.UserId, token).ConfigureAwait(false) ?? throw ServerException.NotFound("user", ret.UserId);
            CheckRole(caller, owner.Role);
            if (request.Role != null) CheckOwner(owner, request.Role.Value);
            ret.Name = Input.Keep(request.Name, ret.Name, "name");
            ret.Role = request.Role ?? ret.Role;
            ret.Active = request.Active ?? ret.Active;
            ret.ExpiresUtc = request.ExpiresUtc == null ? ret.ExpiresUtc : Expiry(request.ExpiresUtc);
            ret.UpdatedUtc = Require.Now();
            await _Database.Credentials.UpdateAsync(ret, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "credentialUpdated", "credential", ret.Id, ret.Name, tenantId: ret.TenantId, token: token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>Delete a credential.</summary>
        /// <param name="caller">Caller.</param>
        /// <param name="id">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteCredentialAsync(Caller caller, string id, CancellationToken token = default)
        {
            Require.NotNull(caller, nameof(caller));
            Require.NotNull(id, nameof(id));
            Credential credential = await ReadCredentialAsync(caller, id, token).ConfigureAwait(false);
            await _Database.Credentials.DeleteAsync(caller.Scope, id, token).ConfigureAwait(false);
            await _Audit.RecordAsync(caller, "credentialDeleted", "credential", id, credential.Name, tenantId: credential.TenantId, token: token).ConfigureAwait(false);
        }

        private static void CheckRole(Caller caller, RoleEnum role)
        {
            if (!caller.Allows(role)) throw new ServerException(ErrorCodes.RoleTooHigh, "This role is above your own.").With("role", ServerJson.EnumText(role));
        }

        private static void CheckOwner(User owner, RoleEnum role)
        {
            if (role < owner.Role) throw new ServerException(ErrorCodes.RoleTooHigh, "A credential cannot have a higher role than its owner.").With("role", ServerJson.EnumText(role));
        }

        private static DateTime? Expiry(DateTime? value)
        {
            if (value != null && value <= Require.Now()) throw ServerException.Invalid("expiresUtc", "outOfRange", "The expiry must be in the future.");
            return value;
        }

        private async Task CheckLossAsync(User user, CancellationToken token)
        {
            if (user.Protected) throw new ServerException(ErrorCodes.Protected, "This user cannot be deleted, disabled or given a lower role.");
            if (user.Role == RoleEnum.SystemAdministrator && user.Active && await _Database.Users.CountActiveAsync(TenantScope.All, RoleEnum.SystemAdministrator, user.Id, token).ConfigureAwait(false) < 1)
            {
                throw new ServerException(ErrorCodes.Conflict, "The server would have no system administrator left.");
            }
        }
    }
}
