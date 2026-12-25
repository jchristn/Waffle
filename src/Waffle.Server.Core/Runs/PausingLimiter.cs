namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Runner.Execution;

    /// <summary>
    /// Holds back trials that have sent nothing yet while a run is being paused. Trials under way go on. Waiting here does
    /// not count toward the time limit of an attempt. This also holds for a run with one lease for all of its requests.
    /// </summary>
    public sealed class PausingLimiter : IConcurrencyLimiter
    {
        private readonly RunnerGatedLimiter _Limiter;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="gate">Gate of the run.</param>
        /// <param name="inner">Limiter shared by all runs.</param>
        public PausingLimiter(RunnerPauseGate gate, IConcurrencyLimiter inner)
        {
            _Limiter = new RunnerGatedLimiter(Require.NotNull(gate, nameof(gate)), Require.NotNull(inner, nameof(inner)), null);
        }

        /// <inheritdoc />
        public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            return _Limiter.AcquireAsync(Require.NotNull(request, nameof(request)), token);
        }
    }
}
