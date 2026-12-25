namespace Waffle.Cases
{
    /// <summary>
    /// What a review check can score. Measures that are not scored are still reported.
    /// </summary>
    public enum ReviewMeasureEnum
    {
        /// <summary>
        /// Each seeded defect is named by a finding of its own.
        /// </summary>
        Detection,

        /// <summary>
        /// No false findings; a clean change is not rejected, and a defective one gets at least one right finding.
        /// </summary>
        Precision,

        /// <summary>
        /// The verdict is the right one and agrees with the findings.
        /// </summary>
        Verdict,

        /// <summary>
        /// Each seeded defect is named at the right file and lines.
        /// </summary>
        Location
    }
}
