namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for checks.
    /// </summary>
    public class CheckFilter : EnumerationQuery
    {
        private string? _TrialId = null;
        private string? _CaseId = null;
        private string? _Template = null;
        private string? _Dimension = null;
        private string? _CheckKey = null;
        private string? _Status = null;
        private string? _Grader = null;

        /// <summary>
        /// Only records with this value: trial.
        /// </summary>
        public string? TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: case record.
        /// </summary>
        public string? CaseId
        {
            get { return _CaseId; }
            set { _CaseId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: template id.
        /// </summary>
        public string? Template
        {
            get { return _Template; }
            set { _Template = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: dimension id.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension; }
            set { _Dimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: check id.
        /// </summary>
        public string? CheckKey
        {
            get { return _CheckKey; }
            set { _CheckKey = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>passed</c>, <c>failed</c> or <c>notGraded</c>.
        /// </summary>
        public string? Status
        {
            get { return _Status; }
            set { _Status = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: grader that decided it.
        /// </summary>
        public string? Grader
        {
            get { return _Grader; }
            set { _Grader = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether a judge decided it.
        /// </summary>
        public bool? Judged { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("trial_id", TrialId);
            conditions.Equal("case_id", CaseId);
            conditions.Equal("template", Template);
            conditions.Equal("dimension", Dimension);
            conditions.Equal("check_key", CheckKey);
            conditions.Equal("status", Status);
            conditions.Equal("grader", Grader);
            conditions.Equal("judged", Judged);
        }
    }
}
