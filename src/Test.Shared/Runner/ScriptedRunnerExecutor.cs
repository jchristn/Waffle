namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;

    /// <summary>
    /// An executor that does what a test tells it.
    /// </summary>
    public sealed class ScriptedRunnerExecutor : IRunnerExecutor
    {
        private readonly List<RunnerRunContext> _Runs = new List<RunnerRunContext>();

        /// <summary>
        /// What it says it can do.
        /// </summary>
        public List<string> Features { get; set; } = new List<string> { RunnerCapabilities.Api, RunnerCapabilities.Harness, RunnerCapabilities.Command, RunnerCapabilities.Judge, RunnerCapabilities.Suites };

        /// <summary>
        /// The work of a run. Not null.
        /// </summary>
        public Func<RunnerRunContext, CancellationToken, Task<RunnerRunResult>> Work { get; set; } = (context, token) => Task.FromResult(new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed });

        /// <summary>
        /// The work of a subject test. Not null.
        /// </summary>
        public Func<SubjectSpec, CancellationToken, Task<RunnerSubjectTestResult>> Test { get; set; } = (spec, token) => Task.FromResult(new RunnerSubjectTestResult { Success = true, Reply = "ready" });

        /// <summary>
        /// Models it lists.
        /// </summary>
        public List<string> Models { get; set; } = new List<string>();

        /// <inheritdoc />
        public IReadOnlyCollection<string> Capabilities
        {
            get { return Features; }
        }

        /// <summary>
        /// Runs that were started.
        /// </summary>
        public List<RunnerRunContext> Runs
        {
            get { lock (_Runs) return _Runs.ToList(); }
        }

        /// <summary>
        /// Work that waits until it is cancelled.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="token">Token.</param>
        /// <returns>Never a result.</returns>
        public static async Task<RunnerRunResult> WaitAsync(RunnerRunContext context, CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            throw new InvalidOperationException("not reached");
        }

        /// <inheritdoc />
        public Task<RunnerRunResult> RunAsync(RunnerRunContext context, CancellationToken token)
        {
            lock (_Runs) _Runs.Add(context);
            return Work(context, token);
        }

        /// <inheritdoc />
        public Task<RunnerSubjectTestResult> TestSubjectAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token)
        {
            return Test(spec, token);
        }

        /// <inheritdoc />
        public Task<List<string>> ListModelsAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token)
        {
            return Task.FromResult(Models);
        }

        /// <inheritdoc />
        public Task<RunnerPackValidateResult> ValidatePackAsync(RunnerPackRule pack, string workFolder, CancellationToken token)
        {
            return Task.FromResult(new RunnerPackValidateResult { Success = true, Tasks = 3 });
        }
    }
}
