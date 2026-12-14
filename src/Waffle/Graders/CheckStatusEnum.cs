namespace Waffle.Graders
{
    /// <summary>
    /// Outcome of one check.
    /// </summary>
    public enum CheckStatusEnum
    {
        /// <summary>
        /// The check passed.
        /// </summary>
        Passed,

        /// <summary>
        /// The check failed.
        /// </summary>
        Failed,

        /// <summary>
        /// The check could not be graded (for example a rubric check with no judge).
        /// </summary>
        NotGraded
    }
}
