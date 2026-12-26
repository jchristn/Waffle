namespace Waffle.Runner.Logging
{
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Removes known secrets from every line and passes it on. Thread safe.
    /// </summary>
    public class RunnerScrubbedLog : IRunnerLog
    {
        private readonly IRunnerLog? _Inner;
        private readonly RunnerSecrets _Secrets;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Receiver, or null to drop every line.</param>
        /// <param name="secrets">Known secrets. Not null.</param>
        /// <exception cref="System.ArgumentNullException">Secrets is null.</exception>
        public RunnerScrubbedLog(IRunnerLog? inner, RunnerSecrets secrets)
        {
            _Inner = inner;
            _Secrets = RunnerGuard.NotNull(secrets, nameof(secrets));
        }

        /// <inheritdoc />
        public void Write(RunnerLogLevelEnum level, string message)
        {
            RunnerGuard.NotNull(message, nameof(message));
            _Inner?.Write(RunnerGuard.Defined(level, nameof(level)), _Secrets.Scrub(message));
        }
    }
}
