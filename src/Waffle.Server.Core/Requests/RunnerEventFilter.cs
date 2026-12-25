namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for runner events.
    /// </summary>
    public class RunnerEventFilter : EnumerationQuery
    {
        private string? _EventType = null;

        /// <summary>
        /// Only records with this value: event, for example <c>enrolled</c>, <c>connected</c>, <c>disconnected</c>, <c>revoked</c>.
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
            conditions.Equal("event_type", EventType);
        }
    }
}
