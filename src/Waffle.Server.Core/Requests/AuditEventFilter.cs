namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for audit events.
    /// </summary>
    public class AuditEventFilter : EnumerationQuery
    {
        private string? _EventType = null;
        private string? _Outcome = null;
        private string? _UserId = null;
        private string? _ResourceType = null;
        private string? _ResourceId = null;

        /// <summary>
        /// Only records with this value: event, for example <c>loginSucceeded</c>, <c>loginFailed</c>, <c>accessDenied</c>, <c>payloadRead</c>, <c>settingsChanged</c>.
        /// </summary>
        public string? EventType
        {
            get { return _EventType; }
            set { _EventType = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>success</c>, <c>failure</c> or <c>denied</c>.
        /// </summary>
        public string? Outcome
        {
            get { return _Outcome; }
            set { _Outcome = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: acting user.
        /// </summary>
        public string? UserId
        {
            get { return _UserId; }
            set { _UserId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: kind of record.
        /// </summary>
        public string? ResourceType
        {
            get { return _ResourceType; }
            set { _ResourceType = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: record.
        /// </summary>
        public string? ResourceId
        {
            get { return _ResourceId; }
            set { _ResourceId = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("event_type", EventType);
            conditions.Equal("outcome", Outcome);
            conditions.Equal("user_id", UserId);
            conditions.Equal("resource_type", ResourceType);
            conditions.Equal("resource_id", ResourceId);
        }
    }
}
