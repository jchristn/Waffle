namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Filter and paging for runs.
    /// </summary>
    public class RunFilter : EnumerationQuery
    {
        private RunStateEnum? _State = null;
        private RunStateGroupEnum? _StateGroup = null;
        private RunSourceEnum? _Source = null;
        private string? _Step = null;
        private string? _RunnerId = null;
        private string? _SubjectId = null;
        private string? _ParentRunId = null;
        private string? _Provider = null;
        private string? _Model = null;
        private string? _Hardware = null;
        private string? _ConfigurationHash = null;
        private string? _ReportRunId = null;
        private double? _MinOverallScore = null;
        private double? _MaxOverallScore = null;
        private string? _LabelName = null;
        private string? _LabelValue = null;

        /// <summary>
        /// Only records with this value: state.
        /// </summary>
        public RunStateEnum? State
        {
            get { return _State; }
            set { _State = Require.Defined(value); }
        }

        /// <summary>
        /// Only runs in one of the states of this group.
        /// </summary>
        public RunStateGroupEnum? StateGroup
        {
            get { return _StateGroup; }
            set { _StateGroup = Require.Defined(value); }
        }

        /// <summary>
        /// Only records with this value: where its results came from.
        /// </summary>
        public RunSourceEnum? Source
        {
            get { return _Source; }
            set { _Source = Require.Defined(value); }
        }

        /// <summary>
        /// Only runs that do this step: <c>behavior</c>, <c>performance</c> or <c>packs</c>. Another name finds nothing.
        /// </summary>
        public string? Step
        {
            get { return _Step; }
            set { _Step = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: runner that ran it or was asked for.
        /// </summary>
        public string? RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: subject.
        /// </summary>
        public string? SubjectId
        {
            get { return _SubjectId; }
            set { _SubjectId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: run it was cloned from or replays.
        /// </summary>
        public string? ParentRunId
        {
            get { return _ParentRunId; }
            set { _ParentRunId = Require.MaxLength(value, 512); }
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
        public string? Model
        {
            get { return _Model; }
            set { _Model = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: what the model ran on.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: hash of every setting that affects results.
        /// </summary>
        public string? ConfigurationHash
        {
            get { return _ConfigurationHash; }
            set { _ConfigurationHash = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: run id inside the report.
        /// </summary>
        public string? ReportRunId
        {
            get { return _ReportRunId; }
            set { _ReportRunId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Lowest value of <c>overallScore</c>, 0 to 1.
        /// </summary>
        public double? MinOverallScore
        {
            get { return _MinOverallScore; }
            set { _MinOverallScore = Require.Range(value, 0d, 1d); }
        }

        /// <summary>
        /// Highest value of <c>overallScore</c>, 0 to 1.
        /// </summary>
        public double? MaxOverallScore
        {
            get { return _MaxOverallScore; }
            set { _MaxOverallScore = Require.Range(value, 0d, 1d); }
        }

        /// <summary>
        /// Only records with this value: whether every planned trial ran.
        /// </summary>
        public bool? Complete { get; set; }

        /// <summary>
        /// Only records with this value: whether its content is kept past retention.
        /// </summary>
        public bool? Pinned { get; set; }

        /// <summary>
        /// Runs that have this label.
        /// </summary>
        public string? LabelName
        {
            get { return _LabelName; }
            set { _LabelName = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Value the label must have. Needs <c>labelName</c>.
        /// </summary>
        public string? LabelValue
        {
            get { return _LabelValue; }
            set { _LabelValue = Require.MaxLength(value, 512); }
        }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("state", State);
            if (StateGroup != null) conditions.In("state", RunStates.Of(StateGroup.Value));
            conditions.Equal("source", Source);
            conditions.InList("steps", Step);
            conditions.Equal("runner_id", RunnerId);
            conditions.Equal("subject_id", SubjectId);
            conditions.Equal("parent_run_id", ParentRunId);
            conditions.Equal("provider", Provider);
            conditions.Equal("model", Model);
            conditions.Equal("hardware", Hardware);
            conditions.Equal("configuration_hash", ConfigurationHash);
            conditions.Equal("report_run_id", ReportRunId);
            conditions.AtLeast("overall_score", MinOverallScore);
            conditions.AtMost("overall_score", MaxOverallScore);
            conditions.Equal("complete", Complete);
            conditions.Equal("pinned", Pinned);
            conditions.Label(LabelName, LabelValue);
        }
    }
}
