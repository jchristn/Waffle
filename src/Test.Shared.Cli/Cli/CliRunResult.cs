namespace Test.Shared.Cli
{
    /// <summary>
    /// Outcome of an in-process CLI run.
    /// </summary>
    public class CliRunResult
    {
        /// <summary>
        /// Exit code.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// Captured stdout.
        /// </summary>
        public string Stdout { get; set; } = "";

        /// <summary>
        /// Captured stderr.
        /// </summary>
        public string Stderr { get; set; } = "";
    }
}
