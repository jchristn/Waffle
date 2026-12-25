namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// A runner link whose runners are a plain list.
    /// </summary>
    public sealed class FakeRunnerLink : IRunExecutor
    {
        /// <summary>Runners.</summary>
        public List<RunExecutorOption> Options { get; } = new List<RunExecutorOption>();

        /// <inheritdoc />
        public string Kind
        {
            get { return "runner"; }
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token)
        {
            return Task.FromResult<IReadOnlyList<RunExecutorOption>>(Options);
        }

        /// <inheritdoc />
        public Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            throw new NotSupportedException();
        }
    }
}
