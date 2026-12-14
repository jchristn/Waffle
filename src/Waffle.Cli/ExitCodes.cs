namespace Waffle.Cli
{
    /// <summary>
    /// Process exit codes of the waffle CLI.
    /// </summary>
    public static class ExitCodes
    {
        /// <summary>
        /// Run complete; no threshold missed; no regression.
        /// </summary>
        public const int Success = 0;

        /// <summary>
        /// Error, a --fail-under threshold missed, or a regression found by compare.
        /// </summary>
        public const int Failure = 1;

        /// <summary>
        /// Unknown command or bad usage.
        /// </summary>
        public const int Usage = 2;

        /// <summary>
        /// Incomplete run: too many errors or a budget cap reached. Reports are still written.
        /// </summary>
        public const int Incomplete = 3;

        /// <summary>
        /// Canceled with Ctrl+C. A partial report is written.
        /// </summary>
        public const int Canceled = 130;
    }
}
