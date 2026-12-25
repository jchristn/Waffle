namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Workspaces;

    /// <summary>
    /// Makes workspaces for task packs. A paused run gets none until it goes on, and a trial counts as active from its
    /// workspace to the end of it. Thread safe.
    /// </summary>
    public class RunnerWorkspaceProvider : IWorkspaceProvider
    {
        private readonly IWorkspaceProvider _Inner;
        private readonly RunnerPauseGate _Gate;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Makes the workspaces. Not null.</param>
        /// <param name="gate">Pause gate of the run. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerWorkspaceProvider(IWorkspaceProvider inner, RunnerPauseGate gate)
        {
            _Inner = RunnerGuard.NotNull(inner, nameof(inner));
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
        }

        /// <inheritdoc />
        public async Task<IWorkspace> CreateAsync(string label, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(label);
            IDisposable trial = await _Gate.EnterTrialAsync(token).ConfigureAwait(false);
            try
            {
                return new RunnerWorkspace(await _Inner.CreateAsync(label, token).ConfigureAwait(false), trial);
            }
            catch
            {
                trial.Dispose();
                throw;
            }
        }
    }
}
