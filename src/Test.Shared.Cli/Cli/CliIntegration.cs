namespace Test.Shared.Cli
{
    /// <summary>
    /// Gate for CLI cases that need the full library (evaluator, report writers, comparer). Set SkipReason to null
    /// once the library is complete.
    /// </summary>
    public static class CliIntegration
    {
        /// <summary>
        /// Skip reason for cases that need the full library, or null to run them.
        /// </summary>
        public static readonly string? SkipReason = null;
    }
}
