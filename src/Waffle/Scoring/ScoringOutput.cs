namespace Waffle.Scoring
{
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// Scores computed from case results.
    /// </summary>
    public class ScoringOutput
    {
        private List<DimensionResult> _Dimensions = new List<DimensionResult>();
        private OverallResult _Overall = new OverallResult();
        private List<string> _Strengths = new List<string>();
        private List<string> _Weaknesses = new List<string>();

        /// <summary>
        /// Dimension results in catalog order.
        /// </summary>
        public List<DimensionResult> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<DimensionResult>(); }
        }

        /// <summary>
        /// Overall score.
        /// </summary>
        public OverallResult Overall
        {
            get { return _Overall; }
            set { _Overall = value ?? new OverallResult(); }
        }

        /// <summary>
        /// Strengths text, generated from the counts.
        /// </summary>
        public List<string> Strengths
        {
            get { return _Strengths; }
            set { _Strengths = value ?? new List<string>(); }
        }

        /// <summary>
        /// Weaknesses text, generated from the counts.
        /// </summary>
        public List<string> Weaknesses
        {
            get { return _Weaknesses; }
            set { _Weaknesses = value ?? new List<string>(); }
        }
    }
}
