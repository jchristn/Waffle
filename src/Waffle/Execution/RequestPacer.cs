namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// Everything an attempt waits for before it is sent: the request rate limits from the narrowest scope to the widest, then
    /// the host's shared limiter. A custom judge should take a place around each of its requests too. Thread safe.
    /// </summary>
    public class RequestPacer
    {
        private readonly List<RateLimiter> _Rates;
        private readonly IConcurrencyLimiter? _Limiter;
        private readonly ConcurrencyRequest _Place;

        /// <summary>
        /// Instantiate the pacer.
        /// </summary>
        /// <param name="rates">Rate limiters from narrowest to widest. Not null, no null items.</param>
        /// <param name="limiter">Shared limiter, or null.</param>
        /// <param name="place">What to ask the shared limiter for. Not null.</param>
        /// <exception cref="ArgumentNullException">rates or place is null.</exception>
        public RequestPacer(IEnumerable<RateLimiter> rates, IConcurrencyLimiter? limiter, ConcurrencyRequest place)
        {
            ArgumentNullException.ThrowIfNull(rates);
            _Rates = Guard.NoNulls(rates.ToList(), nameof(rates));
            _Limiter = limiter;
            _Place = Guard.NotNull(place, nameof(place));
        }

        /// <summary>
        /// Wait until one attempt may be sent.
        /// </summary>
        /// <param name="measurement">Receives the waiting times. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The place. Dispose it when the attempt ends, before any retry delay. Null when there is no shared
        /// limiter.</returns>
        /// <exception cref="OperationCanceledException">Canceled while waiting.</exception>
        public async Task<IDisposable?> AdmitAsync(AttemptMeasurement measurement, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(measurement);
            long start = Stopwatch.GetTimestamp();
            try
            {
                foreach (RateLimiter rate in _Rates) await rate.WaitAsync(token).ConfigureAwait(false);
            }
            finally
            {
                measurement.RateLimitWaitMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            if (_Limiter == null) return null;
            start = Stopwatch.GetTimestamp();
            try
            {
                return await _Limiter.AcquireAsync(_Place, token).ConfigureAwait(false);
            }
            finally
            {
                measurement.LimiterWaitMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
        }
    }
}
