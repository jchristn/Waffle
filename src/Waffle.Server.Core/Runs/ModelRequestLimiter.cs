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

        /// <summary>
        /// Requests being sent now.
        /// </summary>
        public int Active
        {
            get { return _Limiter.Active; }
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
        public Task<IDisposable> AcquireAsync(ConcurrencyRequest request, CancellationToken token)
        {
            Require.NotNull(request, nameof(request));
            if (_Limiter.MaxOverall != _Settings.MaxModelRequests) _Limiter.MaxOverall = _Settings.MaxModelRequests;
            if (_Limiter.MaxPerHost != _Settings.MaxModelRequestsPerHost) _Limiter.MaxPerHost = _Settings.MaxModelRequestsPerHost;
            return _Limiter.AcquireAsync(request, token);
        }
    }
}
