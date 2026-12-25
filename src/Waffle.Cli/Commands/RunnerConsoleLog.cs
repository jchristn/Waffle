namespace Waffle.Cli.Commands
{
    using System;
    using System.IO;
    using Waffle.Runner.Logging;

    /// <summary>
    /// Writes the log lines of a runner to a text writer. Thread safe.
    /// </summary>
    public class RunnerConsoleLog : IRunnerLog
    {
        private readonly object _Lock = new object();
        private readonly TextWriter _Writer;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="writer">Writer, usually standard error. Not null.</param>
        /// <exception cref="ArgumentNullException">Writer is null.</exception>
        public RunnerConsoleLog(TextWriter writer)
        {
            ArgumentNullException.ThrowIfNull(writer);
            _Writer = writer;
        }

        /// <inheritdoc />
        public void Write(RunnerLogLevelEnum level, string message)
        {
            CliGuard.Defined(level, nameof(level));
            CliGuard.NotNull(message, nameof(message));
            if (level < RunnerLogLevelEnum.Info) return;
            lock (_Lock)
            {
                _Writer.Write(RunnerFileLog.Format(DateTime.UtcNow, level, message));
                _Writer.Flush();
            }
        }
    }
}
