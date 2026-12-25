namespace Waffle.Runner.Logging
{
    /// <summary>
    /// Receives log lines. Implementations must be thread safe and must not throw. Known secrets are removed before a line
    /// arrives.
    /// </summary>
    public interface IRunnerLog
    {
        /// <summary>
        /// Write a line.
        /// </summary>
        /// <param name="level">Importance.</param>
        /// <param name="message">Text.</param>
        void Write(RunnerLogLevelEnum level, string message);
    }
}
