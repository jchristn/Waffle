namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for model requests.
    /// </summary>
    public class ModelRequestFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _Purpose = null;
        private string? _Provider = null;
        private string? _RequestedModel = null;
        private string? _EndpointHost = null;
        private string? _Status = null;
        private string? _FinishReason = null;
        private string? _ErrorClass = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>subject</c>, <c>judge</c>, <c>performance</c> or <c>workspace</c>.
        /// </summary>
        public string? Purpose
        {
            get { return _Purpose; }
            set { _Purpose = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: provider.
        /// </summary>
        public string? Provider
        {
            get { return _Provider; }
            set { _Provider = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: model asked for.
        /// </summary>
        public string? RequestedModel
        {
            get { return _RequestedModel; }
            set { _RequestedModel = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: endpoint host.
        /// </summary>
        public string? EndpointHost
        {
            get { return _EndpointHost; }
            set { _EndpointHost = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>succeeded</c> or <c>failed</c>.
        /// </summary>
        public string? Status
        {
            get { return _Status; }
            set { _Status = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: why the model stopped.
        /// </summary>
        public string? FinishReason
        {
            get { return _FinishReason; }
            set { _FinishReason = Require.MaxLength(value, 512); }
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
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("purpose", Purpose);
            conditions.Equal("provider", Provider);
            conditions.Equal("requested_model", RequestedModel);
            conditions.Equal("endpoint_host", EndpointHost);
            conditions.Equal("status", Status);
            conditions.Equal("finish_reason", FinishReason);
            conditions.Equal("error_class", ErrorClass);
        }
    }
}
