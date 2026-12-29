namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// What to do with several cases.
    /// </summary>
    public enum TestCaseActionEnum
    {
        /// <summary>
        /// Use them in runs.
        /// </summary>
        Enable,

        /// <summary>
        /// Leave them out of runs.
        /// </summary>
        Disable,

        /// <summary>
        /// Remove them.
        /// </summary>
        Delete,

        /// <summary>
        /// Bring the generated cases back.
        /// </summary>
        Restore,

        /// <summary>
        /// Add a copy of each.
        /// </summary>
        Duplicate
    }
}
