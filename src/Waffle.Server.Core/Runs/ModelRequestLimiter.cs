namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Limits model requests of all runs together, overall and for each host. Changed settings count from the next request.
    /// </summary>
    public sealed class ModelRequestLimiter : IConcurrencyLimiter
    {
        private readonly RunsSettings _Settings;
        private readonly HostConcurrencyLimiter _Limiter;
        private int _Waiting = 0;

        /// <summary>
        /// Requests being sent now.
        /// </summary>
        public int Active
        {
            get { return _Limiter.Active; }
        }

        /// <summary>
        /// Requests that wait for a place.
        /// </summary>
        public int Waiting
        {
            get { return Volatile.Read(ref _Waiting); }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings.</param>
        public ModelRequestLimiter(RunsSettings settings)
        {
            _Settings = Require.NotNull(settings, nameof(settings));
            _Limiter = new HostConcurrencyLimiter(settings.MaxModelRequests, settings.MaxModelRequestsPerHost);
        }

        /// <inheritdoc />
        public async Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            ApplySettings();
            Interlocked.Increment(ref _Waiting);
            try
            {
                return await _Limiter.AcquireAsync(request, token).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Decrement(ref _Waiting);
            }
        }

        /// <summary>
        /// Use the limits that the settings have now. Requests that already wait get a place at once when there are more.
        /// </summary>
        public void ApplySettings()
        {
            if (_Limiter.MaxOverall != _Settings.MaxModelRequests) _Limiter.MaxOverall = _Settings.MaxModelRequests;
            if (_Limiter.MaxPerHost != _Settings.MaxModelRequestsPerHost) _Limiter.MaxPerHost = _Settings.MaxModelRequestsPerHost;
        }
    }
}
