namespace Waffle.Server.Core.Requests
{
    using Waffle.Server.Core.Database;

    /// <summary>
    /// Filter and paging for run cases.
    /// </summary>
    public class RunCaseFilter : EnumerationQuery
    {
        private string? _CaseKey = null;
        private string? _Template = null;
        private string? _Dimension = null;
        private string? _SubDimension = null;
        private string? _Kind = null;
        private string? _Status = null;
        private double? _MinScore = null;
        private double? _MaxScore = null;

        /// <summary>
        /// Only records with this value: case id inside the run, stable across runs with the same seed.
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
        /// Only records with this value: <c>trap</c>, <c>control</c> or <c>standard</c>.
        /// </summary>
        public string? Kind
        {
            get { return _Kind; }
            set { _Kind = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Only records with this value: <c>graded</c>, <c>error</c>, <c>notApplicable</c>, <c>notRun</c> or <c>running</c>.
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
        /// Only records with this value: whether every trial passed.
        /// </summary>
        public bool? PassAll { get; set; }

        /// <inheritdoc />
        protected internal override void AddConditions(SqlConditions conditions)
        {
            Require.NotNull(conditions, nameof(conditions));
            conditions.Equal("case_key", CaseKey);
            conditions.Equal("template", Template);
            conditions.Equal("dimension", Dimension);
            conditions.Equal("sub_dimension", SubDimension);
            conditions.Equal("kind", Kind);
            conditions.Equal("status", Status);
            conditions.AtLeast("score", MinScore);
            conditions.AtMost("score", MaxScore);
            conditions.Equal("pass_all", PassAll);
        }
    }
}
