namespace Waffle.Server.Core.Runs
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Responses;

    /// <summary>
    /// Runs evaluations. The server's own executor and the link to the runners both implement it. One executor owns a run
    /// from start to end.
    /// </summary>
    public interface IRunExecutor
    {
        /// <summary>
        /// <c>server</c> or <c>runner</c>.
        /// </summary>
        string Kind { get; }

        /// <summary>
        /// Say who could do some work, and why the others cannot.
        /// </summary>
        /// <param name="work">Work.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One entry for the server, one for each runner.</returns>
        Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token);

        /// <summary>
        /// Do a run. Return when it ended, paused or was cancelled. An exception fails the run.
        /// </summary>
        /// <param name="execution">Run, its request and the way to store results.</param>
        /// <param name="token">Cancelled when the run is cancelled or the server stops.</param>
        /// <returns>How it ended.</returns>
        Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token);
    }
}
