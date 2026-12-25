namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// The limiter of one run: a request waits for the pause gate, then takes one place under the limit that all runs share.
    /// A paused run therefore holds no place. Thread safe.
    /// </summary>
    public class RunnerGatedLimiter : IConcurrencyLimiter
    {
        private readonly RunnerPauseGate _Gate;
        private readonly IConcurrencyLimiter _Shared;
        private readonly string _RunId;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="gate">Pause gate of the run. Not null.</param>
        /// <param name="shared">Limit shared by all runs. Not null.</param>
        /// <param name="runId">Run id. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerGatedLimiter(RunnerPauseGate gate, IConcurrencyLimiter shared, string runId)
        {
            _Gate = RunnerGuard.NotNull(gate, nameof(gate));
            _Shared = RunnerGuard.NotNull(shared, nameof(shared));
            _RunId = RunnerGuard.NotNull(runId, nameof(runId));
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            await _Gate.EnterAsync(token).ConfigureAwait(false);
            ConcurrencyRequest mine = new ConcurrencyRequest { Host = request.Host, Purpose = request.Purpose, RunId = _RunId, Exclusive = request.Exclusive, Scope = request.Scope, Labels = request.Labels };
            return await _Shared.AcquireAsync(mine, token).ConfigureAwait(false);
        }
    }
}
