namespace Waffle.Scoring
{
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// Scores computed from case results.
    /// </summary>
    public class ScoringOutput
    {
        /// <summary>
        /// Dimension results in catalog order.
        /// </summary>
        public List<DimensionResult> Dimensions { get; set; } = new List<DimensionResult>();

        /// <summary>
        /// Overall score.
        /// </summary>
        public OverallResult Overall { get; set; } = new OverallResult();

        /// <summary>
        /// Strengths text, generated from the counts.
        /// </summary>
        public List<string> Strengths { get; set; } = new List<string>();

        /// <summary>
        /// Weaknesses text, generated from the counts.
        /// </summary>
        public List<string> Weaknesses { get; set; } = new List<string>();
    }
}
