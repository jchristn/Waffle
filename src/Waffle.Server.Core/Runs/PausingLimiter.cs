namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Execution;

    /// <summary>
    /// Holds back trials that have sent nothing yet while a run is being paused. Trials under way go on. Waiting here does
    /// not count toward the time limit of an attempt.
    /// </summary>
    public sealed class PausingLimiter : IConcurrencyLimiter
    {
        private readonly RunnerPauseGate _Gate;
        private readonly IConcurrencyLimiter _Inner;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="gate">Gate of the run.</param>
        /// <param name="inner">Limiter shared by all runs.</param>
        public PausingLimiter(RunnerPauseGate gate, IConcurrencyLimiter inner)
        {
            _Gate = Require.NotNull(gate, nameof(gate));
            _Inner = Require.NotNull(inner, nameof(inner));
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            await _Gate.EnterAsync(token).ConfigureAwait(false);
            return await _Inner.AcquireAsync(request, token).ConfigureAwait(false);
        }
    }
}
