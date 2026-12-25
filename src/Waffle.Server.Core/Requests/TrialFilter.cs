namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for trials.
    /// </summary>
    public class TrialFilter : EnumerationQuery
    {
        private string? _CaseId = null;
        private string? _CaseKey = null;
        private string? _Template = null;
        private string? _Dimension = null;
        private string? _SubDimension = null;
        private string? _Status = null;
        private double? _MinScore = null;
        private double? _MaxScore = null;
        private string? _ErrorClass = null;

        /// <summary>
        /// Only records with this value: case record.
        /// </summary>
        public string? CaseId
        {
            get { return _CaseId; }
            set { _CaseId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: case id inside the run.
        /// </summary>
        public string? CaseKey
        {
            get { return _CaseKey; }
            set { _CaseKey = Require.MaxLength(value, 512); }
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
        /// Only records with this value: sub-dimension id.
        /// </summary>
        public string? SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>graded</c>, <c>error</c>, <c>notApplicable</c> or <c>notRun</c>.
        /// </summary>
        public string? Status
        {
            get { return _Status; }
            set { _Status = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Lowest value of <c>score</c>, 0 to 1.
        /// </summary>
        public double? MinScore
        {
            get { return _MinScore; }
            set { _MinScore = Require.Range(value, 0d, 1d); }
        }

        /// <summary>
        /// Highest value of <c>score</c>, 0 to 1.
        /// </summary>
        public double? MaxScore
        {
            get { return _MaxScore; }
            set { _MaxScore = Require.Range(value, 0d, 1d); }
        }

        /// <summary>
        /// Only records with this value: kind of error.
        /// </summary>
        public string? ErrorClass
        {
            get { return _ErrorClass; }
            set { _ErrorClass = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: whether its conversation was kept.
        /// </summary>
        public bool? HasTranscript { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("case_id", CaseId);
            conditions.Equal("case_key", CaseKey);
            conditions.Equal("template", Template);
            conditions.Equal("dimension", Dimension);
            conditions.Equal("sub_dimension", SubDimension);
            conditions.Equal("status", Status);
            conditions.AtLeast("score", MinScore);
            conditions.AtMost("score", MaxScore);
            conditions.Equal("error_class", ErrorClass);
            conditions.Equal("has_transcript", HasTranscript);
        }
    }
}
