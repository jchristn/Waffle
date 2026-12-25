namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for tenants.
    /// </summary>
    public class TenantFilter : EnumerationQuery
    {
        /// <summary>
        /// Only records with this value: whether its users and credentials can sign in.
        /// </summary>
        public bool? Active { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("active", Active);
        }
    }
}
