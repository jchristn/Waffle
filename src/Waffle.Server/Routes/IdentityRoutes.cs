namespace Waffle.Server.Routes
{
    using Waffle.Server.Core;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Http;

    /// <summary>
    /// Tenants, users, credentials and audit events.
    /// </summary>
    public static class IdentityRoutes
    {
        /// <summary>
        /// Bind the handlers.
        /// </summary>
        /// <param name="map">Handlers.</param>
        /// <param name="services">Services.</param>
        public static void Bind(HandlerMap map, ServerServices services)
        {
            Require.NotNull(map, nameof(map));
            Require.NotNull(services, nameof(services));
            map.BindList<TenantFilter, Tenant>("/api/v1/tenants", (c, f) => services.Identity.ListTenantsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/tenants", c => services.Identity.CreateTenantAsync(c.Caller, c.Read<TenantRequest>(), c.Token));
            map.Bind("GET /api/v1/tenants/{id}", c => services.Identity.ReadTenantAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/tenants/{id}", c => services.Identity.UpdateTenantAsync(c.Caller, c.Id, c.Read<TenantRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/tenants/{id}", c => services.Identity.DeleteTenantAsync(c.Caller, c.Id, c.Token));

            map.BindList<UserFilter, User>("/api/v1/users", (c, f) => services.Identity.ListUsersAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/users", c => services.Identity.CreateUserAsync(c.Caller, c.Read<UserRequest>(), c.Token));
            map.Bind("GET /api/v1/users/{id}", c => services.Identity.ReadUserAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/users/{id}", c => services.Identity.UpdateUserAsync(c.Caller, c.Id, c.Read<UserRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/users/{id}", c => services.Identity.DeleteUserAsync(c.Caller, c.Id, c.Token));

            map.BindList<CredentialFilter, Credential>("/api/v1/credentials", (c, f) => services.Identity.ListCredentialsAsync(c.Caller, f, c.Token));
            map.Bind("POST /api/v1/credentials", c => services.Identity.CreateCredentialAsync(c.Caller, c.Read<CredentialRequest>(), c.Token));
            map.Bind("GET /api/v1/credentials/{id}", c => services.Identity.ReadCredentialAsync(c.Caller, c.Id, c.Token));
            map.Bind("PUT /api/v1/credentials/{id}", c => services.Identity.UpdateCredentialAsync(c.Caller, c.Id, c.Read<CredentialRequest>(), c.Token));
            map.BindEmpty("DELETE /api/v1/credentials/{id}", c => services.Identity.DeleteCredentialAsync(c.Caller, c.Id, c.Token));

            map.BindList<AuditEventFilter, AuditEvent>("/api/v1/audit-events", (c, f) => services.Audit.ListAsync(c.Caller, f, c.Token));
            map.Bind("GET /api/v1/audit-events/{id}", c => services.Audit.ReadAsync(c.Caller, c.Id, c.Token));
        }
    }
}
