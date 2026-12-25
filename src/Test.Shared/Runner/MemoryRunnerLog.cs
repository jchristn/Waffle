namespace Test.Shared.Runner
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Runner.Logging;

    /// <summary>
    /// Keeps log lines.
    /// </summary>
    public sealed class MemoryRunnerLog : IRunnerLog
    {
        private readonly List<string> _Lines = new List<string>();

        /// <summary>
        /// The lines, each starting with its level.
        /// </summary>
        public List<string> Lines
        {
            get { lock (_Lines) return _Lines.ToList(); }
        }

        /// <inheritdoc />
        public void Write(RunnerLogLevelEnum level, string message)
        {
            lock (_Lines) _Lines.Add(level + ": " + message);
        }
    }
}
