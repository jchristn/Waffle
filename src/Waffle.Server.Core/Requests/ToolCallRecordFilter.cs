namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for tool calls.
    /// </summary>
    public class ToolCallRecordFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _Name = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: tool.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether it failed.
        /// </summary>
        public bool? IsError { get; set; }

        /// <summary>
        /// Only records with this value: whether its arguments could not be read.
        /// </summary>
        public bool? Malformed { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("name", Name);
            conditions.Equal("is_error", IsError);
            conditions.Equal("malformed", Malformed);
        }
    }
}
