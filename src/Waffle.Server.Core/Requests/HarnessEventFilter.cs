namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for harness events.
    /// </summary>
    public class HarnessEventFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _EventType = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: event type.
        /// </summary>
        public string? EventType
        {
            get { return _EventType; }
            set { _EventType = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("event_type", EventType);
        }
    }
}
