namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for comparisons.
    /// </summary>
    public class ComparisonFilter : EnumerationQuery
    {
        private string? _BaselineRunId = null;
        private string? _CandidateRunId = null;

        /// <summary>
        /// Only records with this value: run compared with.
        /// </summary>
        public string? BaselineRunId
        {
            get { return _BaselineRunId; }
            set { _BaselineRunId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: run under test.
        /// </summary>
        public string? CandidateRunId
        {
            get { return _CandidateRunId; }
            set { _CandidateRunId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether a dimension regressed.
        /// </summary>
        public bool? Regression { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("baseline_run_id", BaselineRunId);
            conditions.Equal("candidate_run_id", CandidateRunId);
            conditions.Equal("regression", Regression);
        }
    }
}
