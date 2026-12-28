namespace Waffle.Ranking
{
    /// <summary>
    /// One case of a run, as the ranking sees it.
    /// </summary>
    public class RankingCase
    {
        private string _CaseId = "";
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "standard";
        private double? _Score = null;
        private int _Trials = 0;
        private int _Errors = 0;
        private int _Truncated = 0;

        /// <summary>
        /// Case id, the same in every run with the same suites and seed.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Template that the case was made from.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// <c>standard</c>, <c>trap</c> or <c>control</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value == null ? "standard" : value.ToLowerInvariant(); }
        }

        /// <summary>
        /// Mean score of its trials, 0 to 1, or null when the case has none: it did not apply, did not run or could not be graded.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = value == null || System.Double.IsNaN(value.Value) ? null : Guard.Fraction(value.Value); }
        }

        /// <summary>
        /// Whether every trial passed every check.
        /// </summary>
        public bool Solved { get; set; } = false;

        /// <summary>
        /// Whether at least one trial passed every check.
        /// </summary>
        public bool SolvedOnce { get; set; } = false;

        /// <summary>
        /// Whether the case could not be given to the model, for example because it needs tools. It then says nothing about the model.
        /// </summary>
        public bool NotApplicable { get; set; } = false;

        /// <summary>
        /// Whether it is not applicable because its prompt did not fit the context window of the endpoint, or was cut there.
        /// </summary>
        public bool PromptTooLong { get; set; } = false;

        /// <summary>
        /// Trials that count: graded ones and those that ended with an error. Minimum 0.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended with an error. Minimum 0.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials with a reply that was cut off at a token limit. Minimum 0.
        /// </summary>
        public int Truncated
        {
            get { return _Truncated; }
            set { _Truncated = Guard.AtLeastZero(value); }
        }
    }
}
