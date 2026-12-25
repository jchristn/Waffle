namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for suites.
    /// </summary>
    public class SuiteFilter : EnumerationQuery
    {
        /// <summary>
        /// Only records with this value: whether it ships with Waffle.
        /// </summary>
        public bool? BuiltIn { get; set; }

        /// <summary>
        /// Only records with this value: whether validation passed.
        /// </summary>
        public bool? Valid { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("built_in", BuiltIn);
            conditions.Equal("valid", Valid);
        }
    }
}
