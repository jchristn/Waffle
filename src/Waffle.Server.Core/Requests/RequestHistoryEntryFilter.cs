namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for request history.
    /// </summary>
    public class RequestHistoryEntryFilter : EnumerationQuery
    {
        private string? _UserId = null;
        private string? _Method = null;
        private int? _StatusCode = null;
        private string? _RequestId = null;
        private string? _TraceId = null;
        private int? _MinStatusCode = null;
        private int? _MaxStatusCode = null;

        /// <summary>
        /// Only records with this value: caller.
        /// </summary>
        public string? UserId
        {
            get { return _UserId; }
            set { _UserId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: hTTP method.
        /// </summary>
        public string? Method
        {
            get { return _Method; }
            set { _Method = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: response status.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Only records with this value: request id.
        /// </summary>
        public string? RequestId
        {
            get { return _RequestId; }
            set { _RequestId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: trace id.
        /// </summary>
        public string? TraceId
        {
            get { return _TraceId; }
            set { _TraceId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Lowest status.
        /// </summary>
        public int? MinStatusCode
        {
            get { return _MinStatusCode; }
            set { _MinStatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Highest status.
        /// </summary>
        public int? MaxStatusCode
        {
            get { return _MaxStatusCode; }
            set { _MaxStatusCode = Require.AtLeastZero(value); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("user_id", UserId);
            conditions.Equal("method", Method);
            conditions.Equal("status_code", StatusCode);
            conditions.Equal("request_id", RequestId);
            conditions.Equal("trace_id", TraceId);
            conditions.AtLeast("status_code", MinStatusCode);
            conditions.AtMost("status_code", MaxStatusCode);
        }
    }
}
