namespace Waffle.Performance
{
    /// <summary>
    /// How the reported context limit compares with the configured one.
    /// </summary>
    public enum ContextComparisonEnum
    {
        /// <summary>
        /// The endpoint reported no limit.
        /// </summary>
        NotReported,

        /// <summary>
        /// The limits are the same.
        /// </summary>
        Equal,

        /// <summary>
        /// The endpoint serves less than is configured, so long prompts may fail or be cut.
        /// </summary>
        ReportedSmaller,

        /// <summary>
        /// The endpoint serves more than is configured.
        /// </summary>
        ReportedLarger
    }
}
