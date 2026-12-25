namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for trial sessions.
    /// </summary>
    public class TrialSessionFilter : EnumerationQuery
    {
        private string? _TrialId = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
        }
    }
}
