namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run settings.
    /// </summary>
    public class RunSettingFilter : EnumerationQuery
    {
        private string? _Step = null;
        private string? _Name = null;

        /// <summary>
        /// Only records with this value: <c>run</c>, <c>behavior</c>, <c>judging</c>, <c>performance</c> or <c>packs</c>.
        /// </summary>
        public string? Step
        {
            get { return _Step; }
            set { _Step = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: setting name.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("step", Step);
            conditions.Equal("name", Name);
        }
    }
}
