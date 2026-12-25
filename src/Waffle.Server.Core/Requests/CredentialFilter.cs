namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for credentials.
    /// </summary>
    public class CredentialFilter : EnumerationQuery
    {
        private string? _UserId = null;
        private RoleEnum? _Role = null;

        /// <summary>
        /// Only records with this value: owning user.
        /// </summary>
        public string? UserId
        {
            get { return _UserId; }
            set { _UserId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: role, never above the owner's.
        /// </summary>
        public RoleEnum? Role
        {
            get { return _Role; }
            set { _Role = Require.Defined(value); }
        }

        /// <summary>
        /// Only records with this value: whether it can be used.
        /// </summary>
        public bool? Active { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("user_id", UserId);
            conditions.Equal("role", Role);
            conditions.Equal("active", Active);
        }
    }
}
