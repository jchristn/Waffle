namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for turns.
    /// </summary>
    public class TurnFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _SessionId = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: session.
        /// </summary>
        public string? SessionId
        {
            get { return _SessionId; }
            set { _SessionId = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("session_id", SessionId);
        }
    }
}
