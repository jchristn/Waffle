namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for judge votes.
    /// </summary>
    public class JudgeVoteFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _CheckId = null;
        private string? _JudgeModel = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: check it was asked about.
        /// </summary>
        public string? CheckId
        {
            get { return _CheckId; }
            set { _CheckId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: judge model.
        /// </summary>
        public string? JudgeModel
        {
            get { return _JudgeModel; }
            set { _JudgeModel = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: verdict.
        /// </summary>
        public bool? Passed { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("check_id", CheckId);
            conditions.Equal("judge_model", JudgeModel);
            conditions.Equal("passed", Passed);
        }
    }
}
