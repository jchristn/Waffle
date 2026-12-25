namespace Waffle.Graders
{
    /// <summary>
    /// What the matching decided about a finding, or about a seeded defect that no finding claimed.
    /// </summary>
    public enum ReviewDecisionEnum
    {
        /// <summary>
        /// The finding names a seeded defect at the right place, or the place is not graded.
        /// </summary>
        Matched,

        /// <summary>
        /// The finding names a seeded defect but no place, or the wrong one.
        /// </summary>
        MatchedElsewhere,

        /// <summary>
        /// The finding repeats a defect that another finding already claimed. Not counted as false.
        /// </summary>
        Duplicate,

        /// <summary>
        /// The finding names no seeded defect, too many unrelated ones, or one that is not at the place it names.
        /// </summary>
        FalsePositive,

        /// <summary>
        /// The reviewer marked the finding as not blocking. It neither matches nor counts as false.
        /// </summary>
        NonBlocking,

        /// <summary>
        /// A seeded defect that no finding claimed.
        /// </summary>
        Missed
    }
}
