namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Score of one dimension.
    /// </summary>
    public class DimensionResult
    {
        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Mean of sub-dimension scores, or null when nothing was graded.
        /// </summary>
        public double? Score { get; set; }

        /// <summary>
        /// Lower bound of the 95% interval.
        /// </summary>
        public double? Low { get; set; }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High { get; set; }

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Graded and errored trials.
        /// </summary>
        public int Trials { get; set; } = 0;

        /// <summary>
        /// Check counts.
        /// </summary>
        public CheckCounts Checks { get; set; } = new CheckCounts();

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int Errors { get; set; } = 0;

        /// <summary>
        /// Cases not applicable to the subject.
        /// </summary>
        public int NotApplicable { get; set; } = 0;

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceInfo Confidence { get; set; } = new ConfidenceInfo();

        /// <summary>
        /// Stability.
        /// </summary>
        public StabilityInfo Stability { get; set; } = new StabilityInfo();

        /// <summary>
        /// Sub-dimension results.
        /// </summary>
        public List<SubDimensionResult> SubDimensions { get; set; } = new List<SubDimensionResult>();
    }
}
