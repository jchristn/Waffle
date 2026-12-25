namespace Waffle.Server.Core.Database
{
    /// <summary>
    /// The tenants a database call may touch. Every call takes one, so no query can forget it.
    /// </summary>
    public sealed class TenantScope
    {
        /// <summary>
        /// Every tenant. For system administrators and background work.
        /// </summary>
        public static TenantScope All { get; } = new TenantScope(null);

        /// <summary>
        /// Tenant, or null for every tenant.
        /// </summary>
        public string? TenantId { get; }

        private TenantScope(string? tenantId)
        {
            TenantId = tenantId;
        }

        /// <summary>
        /// One tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <returns>Scope.</returns>
        public static TenantScope For(string tenantId)
        {
            return new TenantScope(Require.NotBlank(tenantId, nameof(tenantId)));
        }
    }
}
