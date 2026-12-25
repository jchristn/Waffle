namespace Waffle.Runner.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// Limiter of the performance step of a run. A measurement that has begun ends before a pause takes effect, and none begins
    /// while the run is paused. Thread safe.
    /// </summary>
    public sealed class RunnerPerformanceLimiter : IConcurrencyLimiter
    {
        private readonly RunnerPauseGate _Gate;
        private readonly IConcurrencyLimiter _Inner;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="gate">Pause gate of the run. Not null.</param>
        /// <param name="inner">Limiter that gives the places. Not null.</param>
        /// <exception cref="ArgumentNullException">gate or inner is null.</exception>
        public RunnerPerformanceLimiter(RunnerPauseGate gate, IConcurrencyLimiter inner)
        {
            _Gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            IDisposable place = await _Gate.EnterTrialAsync(token).ConfigureAwait(false);
            try
            {
                return new RunnerPerformanceLease(place, await _Inner.AcquireAsync(request, token).ConfigureAwait(false));
            }
            catch (Exception)
            {
                // Whatever kept it from getting a place, the run must not wait for a measurement that never began.
                place.Dispose();
                throw;
            }
        }
    }
}
