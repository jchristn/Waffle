namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// A fixed role. Each role includes the ones after it.
    /// </summary>
    public enum RoleEnum
    {
        /// <summary>
        /// Manages the server and every tenant.
        /// </summary>
        SystemAdministrator,

        /// <summary>
        /// Manages one tenant.
        /// </summary>
        TenantAdministrator,

        /// <summary>
        /// Reads results of one tenant.
        /// </summary>
        Viewer
    }
}
