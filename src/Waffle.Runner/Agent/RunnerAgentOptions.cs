namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Options of RunnerAgent.
    /// </summary>
    public class RunnerAgentOptions
    {
        private string _Folder = "";
        private RunnerTimings _Timings = new RunnerTimings();
        private Func<string, string?> _Environment = System.Environment.GetEnvironmentVariable;
        private List<string>? _Labels = null;
        private int? _MaxRuns = null;

        /// <summary>
        /// Folder with the credential, policy and runs. Readable by its owner only.
        /// Not empty.
        /// </summary>
        public string Folder
        {
            get { return _Folder; }
            set { _Folder = RunnerGuard.Text(value, 4096); }
        }

        /// <summary>
        /// Timings.
        /// Not null.
        /// </summary>
        public RunnerTimings Timings
        {
            get { return _Timings; }
            set { _Timings = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Does the work, or null for EvaluatorRunnerExecutor. One given here is not disposed.
        /// </summary>
        public IRunnerExecutor? Executor { get; set; }

        /// <summary>
        /// Receives log lines, or null.
        /// </summary>
        public IRunnerLog? Log { get; set; }

        /// <summary>
        /// Looks up environment variables.
        /// Not null. Default: the environment of the process.
        /// </summary>
        public Func<string, string?> Environment
        {
            get { return _Environment; }
            set { _Environment = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Labels to use instead of those in runner.json, or null.
        /// At most 64 of 1 to 64 characters.
        /// </summary>
        public List<string>? Labels
        {
            get { return _Labels; }
            set { _Labels = value == null ? null : RunnerGuard.Names(value, 64, 64); }
        }

        /// <summary>
        /// Runs at a time instead of the number in runner.json, or null.
        /// Minimum 1, maximum 64.
        /// </summary>
        public int? MaxRuns
        {
            get { return _MaxRuns; }
            set { _MaxRuns = RunnerGuard.Range(value, 1, 64); }
        }
    }
}
