namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for users.
    /// </summary>
    public class UserFilter : EnumerationQuery
    {
        private RoleEnum? _Role = null;

        /// <summary>
        /// Only records with this value: role.
        /// </summary>
        public RoleEnum? Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Only records with this value: whether the user can sign in.
        /// </summary>
        public bool? Active { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("role", Role);
            conditions.Equal("active", Active);
        }
    }
}
