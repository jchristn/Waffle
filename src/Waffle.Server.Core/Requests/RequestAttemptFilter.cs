namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for request attempts.
    /// </summary>
    public class RequestAttemptFilter : EnumerationQuery
    {
        private string? _RequestId = null;
        private string? _TrialId = null;
        private int? _StatusCode = null;
        private string? _ErrorClass = null;

        /// <summary>
        /// Only records with this value: model request.
        /// </summary>
        public string? RequestId
        {
            get { return _RequestId; }
            set { _RequestId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: hTTP status.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Only records with this value: kind of error.
        /// </summary>
        public string? ErrorClass
        {
            get { return _ErrorClass; }
            set { _ErrorClass = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("request_id", RequestId);
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("status_code", StatusCode);
            conditions.Equal("error_class", ErrorClass);
        }
    }
}
