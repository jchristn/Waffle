namespace Waffle.Server.Core.Requests
{
    /// <summary>
    /// Comparison to create or rename.
    /// </summary>
    public class ComparisonRequest
    {
        private string? _Name = null;
        private string? _BaselineRunId = null;
        private string? _BaselineId = null;
        private string? _CandidateRunId = null;
        private double? _Tolerance = null;

        /// <summary>
        /// Display name.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Run compared with. Required to create unless <c>baselineId</c> is given.
        /// </summary>
        public string? BaselineRunId
        {
            get { return _BaselineRunId; }
            set { _BaselineRunId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Baseline, instead of <c>baselineRunId</c>.
        /// </summary>
        public string? BaselineId
        {
            get { return _BaselineId; }
            set { _BaselineId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Run under test. Required to create.
        /// </summary>
        public string? CandidateRunId
        {
            get { return _CandidateRunId; }
            set { _CandidateRunId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Largest drop that is not a regression. Default 0.02, as in <c>waffle compare</c>.
        /// </summary>
        public double? Tolerance
        {
            get { return _Tolerance; }
            set { _Tolerance = Require.Range(value, 0d, 1d); }
        }
    }
}
