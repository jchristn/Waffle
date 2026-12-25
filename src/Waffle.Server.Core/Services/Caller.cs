namespace Waffle.Server.Core.Services
{
    using System;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// Who makes a call and what they may reach. Services take a caller, so REST, MCP and background work share the same
    /// rules.
    /// </summary>
    public sealed class Caller
    {
        /// <summary>
        /// User.
        /// </summary>
        public User User { get; }

        /// <summary>
        /// Home tenant of the user.
        /// </summary>
        public Tenant Tenant { get; }

        /// <summary>
        /// Effective role.
        /// </summary>
        public RoleEnum Role { get; }

        /// <summary>
        /// Session, or null for a credential.
        /// </summary>
        public Session? Session { get; }

        /// <summary>
        /// Credential, or null for a session.
        /// </summary>
        public Credential? Credential { get; }

        /// <summary>
        /// Where the call came from.
        /// </summary>
        public RequestInfo Request { get; }

        /// <summary>
        /// Tenants the caller reaches.
        /// </summary>
        public TenantScope Scope { get; }

        /// <summary>
        /// Tenant that new records go to.
        /// </summary>
        public string WriteTenantId { get; }

        /// <summary>
        /// Whether the caller may read captured content.
        /// </summary>
        public bool CanReadContent
        {
            get { return Role != RoleEnum.Viewer || Tenant.AllowViewerContent; }
        }

        /// <summary>
        /// Whether the caller administers a tenant or the server.
        /// </summary>
        public bool IsSystemAdministrator
        {
            get { return Role == RoleEnum.SystemAdministrator; }
        }

        /// <summary>
        /// Email address or access key, for the logs.
        /// </summary>
        public string Principal
        {
            get { return Credential?.AccessKey ?? User.Email; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="tenant">Home tenant.</param>
        /// <param name="role">Effective role.</param>
        /// <param name="session">Session, or null.</param>
        /// <param name="credential">Credential, or null.</param>
        /// <param name="request">Where the call came from.</param>
        /// <param name="tenantId">Single tenant a system administrator works in, or null for all.</param>
        public Caller(User user, Tenant tenant, RoleEnum role, Session? session, Credential? credential, RequestInfo request, string? tenantId = null)
        {
            User = Require.NotNull(user, nameof(user));
            Tenant = Require.NotNull(tenant, nameof(tenant));
            Role = Require.Defined(role, nameof(role));
            Session = session;
            Credential = credential;
            Request = Require.NotNull(request, nameof(request));
            if (tenantId != null && role != RoleEnum.SystemAdministrator && tenantId != tenant.Id) throw new ServerException(ErrorCodes.TenantNotFound, "No such tenant.");
            string? single = role == RoleEnum.SystemAdministrator ? tenantId : tenant.Id;
            Scope = single == null ? TenantScope.All : TenantScope.For(single);
            WriteTenantId = single ?? tenant.Id;
        }

        /// <summary>
        /// The same caller, limited to one tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <returns>Caller.</returns>
        /// <exception cref="ServerException"><c>tenantNotFound</c>: the caller may not reach the tenant.</exception>
        public Caller InTenant(string tenantId)
        {
            return new Caller(User, Tenant, Role, Session, Credential, Request, Require.NotBlank(tenantId, nameof(tenantId)));
        }

        /// <summary>
        /// Return the same caller with another request, for one action inside a request that does several.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Caller.</returns>
        public Caller WithRequest(RequestInfo request)
        {
            Require.NotNull(request, nameof(request));
            // A caller without a tenant of its own keeps seeing every tenant.
            return new Caller(User, Tenant, Role, Session, Credential, request, Scope.TenantId);
        }

        /// <summary>
        /// Throw unless the caller has a role or a higher one.
        /// </summary>
        /// <param name="role">Lowest role.</param>
        /// <exception cref="ServerException"><c>accessDenied</c>.</exception>
        public void Demand(RoleEnum role)
        {
            Require.Defined(role, nameof(role));
            if (!Allows(role)) throw new ServerException(ErrorCodes.AccessDenied, "This needs the role " + ServerJson.EnumText(role) + ".").With("requiredRole", ServerJson.EnumText(role));
        }

        /// <summary>
        /// Whether the caller has a role or a higher one.
        /// </summary>
        /// <param name="role">Role.</param>
        /// <returns>True when it has.</returns>
        public bool Allows(RoleEnum role)
        {
            return Role <= Require.Defined(role, nameof(role));
        }
    }
}
