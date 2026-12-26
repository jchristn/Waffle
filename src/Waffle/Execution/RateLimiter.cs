namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Spaces requests evenly to stay under a requests-per-minute cap. Thread safe.
    /// </summary>
    public class RateLimiter
    {
        private readonly TimeSpan _Interval;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private DateTime _NextUtc = DateTime.MinValue;

        /// <summary>
        /// Instantiate the limiter.
        /// </summary>
        /// <param name="requestsPerMinute">Cap, or null for unlimited. Minimum 1.</param>
        /// <exception cref="ArgumentOutOfRangeException">Cap below 1.</exception>
        public RateLimiter(int? requestsPerMinute)
        {
            if (requestsPerMinute != null && requestsPerMinute.Value < 1) throw new ArgumentOutOfRangeException(nameof(requestsPerMinute), "Requests per minute must be at least 1.");
            _Interval = requestsPerMinute == null ? TimeSpan.Zero : TimeSpan.FromMilliseconds(60000.0 / requestsPerMinute.Value);
        }

        /// <summary>
        /// Wait until the next request may be sent.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task WaitAsync(CancellationToken token)
        {
            if (_Interval == TimeSpan.Zero) return;
            TimeSpan wait;
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                DateTime now = DateTime.UtcNow;
                DateTime slot = _NextUtc > now ? _NextUtc : now;
                _NextUtc = slot + _Interval;
                wait = slot - now;
            }
            finally
            {
                _Lock.Release();
            }
            await FullWait.RunAsync(wait, TimeProvider.System, token).ConfigureAwait(false);
        }
    }
}
