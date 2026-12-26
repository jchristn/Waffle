namespace Waffle.Comparison
{
    /// <summary>
    /// A case that both reports graded with different scores.
    /// </summary>
    public class ChangedCase
    {
        private string _CaseId = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "";
        private double _Baseline = 0;
        private double _Candidate = 0;

        /// <summary>
        /// Case id. Null becomes empty. Default empty.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Dimension of the case. Null becomes empty. Default empty.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension of the case. Null becomes empty. Default empty.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Kind of the case: standard, trap or control. Null becomes empty. Default empty.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Score in the baseline. Default 0, minimum 0, maximum 1. Other values are moved into the range.
        /// </summary>
        public double Baseline
        {
            get { return _Baseline; }
            set { _Baseline = Guard.Fraction(value); }
        }

        /// <summary>
        /// Score in the candidate. Default 0, minimum 0, maximum 1. Other values are moved into the range.
        /// </summary>
        public double Candidate
        {
            get { return _Candidate; }
            set { _Candidate = Guard.Fraction(value); }
        }
    }
}
