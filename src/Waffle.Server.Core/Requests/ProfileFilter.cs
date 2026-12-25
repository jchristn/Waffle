namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for profiles.
    /// </summary>
    public class ProfileFilter : EnumerationQuery
    {
        /// <summary>
        /// Only records with this value: whether it ships with Waffle.
        /// </summary>
        public bool? BuiltIn { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("built_in", BuiltIn);
        }
    }
}
