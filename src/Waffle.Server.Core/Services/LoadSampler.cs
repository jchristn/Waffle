namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Counts runs, jobs, runners and storage from time to time and offers the last result as metrics, so that reading the
    /// metrics never waits for the database. While the database is away these metrics have no value.
    /// </summary>
    public sealed class LoadSampler
    {
        private static readonly IReadOnlyDictionary<string, long> _Nothing = new Dictionary<string, long>();
        private readonly IDatabase _Database;
        private readonly MetricsSettings _Settings;
        private readonly LoggingModule _Logging;
        private readonly LiveDelay _Delays;
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private volatile DatabaseLoad? _Load = null;
        private Task _Loop = Task.CompletedTask;

        /// <summary>
        /// Last result, or null before the first one and after a failure.
        /// </summary>
        public DatabaseLoad? Load
        {
            get { return _Load; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="settings">Settings, read before every wait.</param>
        /// <param name="metrics">Metrics that get the values.</param>
        /// <param name="logging">Log.</param>
        /// <param name="delays">Tells about changed settings, or null when they do not change.</param>
        public LoadSampler(IDatabase database, MetricsSettings settings, ServerMetrics metrics, LoggingModule logging, LiveDelay? delays = null)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Settings = Require.NotNull(settings, nameof(settings));
            _Logging = Require.NotNull(logging, nameof(logging));
            Require.NotNull(metrics, nameof(metrics));
            _Delays = delays ?? new LiveDelay();
            metrics.Gauges("waffle.runs.current", "Runs that have not ended, by state.", "state", () => _Load?.Runs ?? _Nothing);
            metrics.Gauges("waffle.jobs.current", "Jobs that wait or run, by state.", "state", () => _Load?.Jobs ?? _Nothing);
            metrics.Gauges("waffle.runners.current", "Runners by state.", "state", () => _Load?.Runners ?? _Nothing);
            metrics.Gauge("waffle.database.size", "Size of the database.", () => _Load?.SizeBytes, "By");
            metrics.Gauge("waffle.content.size", "Size of the captured content, as stored.", () => _Load?.ContentBytes, "By");
        }

        /// <summary>
        /// Start to sample.
        /// </summary>
        public void Start()
        {
            _Loop = Task.Run(LoopAsync, CancellationToken.None);
        }

        /// <summary>
        /// Stop.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            await _Stop.CancelAsync().ConfigureAwait(false);
            await _Loop.ConfigureAwait(false);
        }

        /// <summary>
        /// Count now.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SampleAsync(CancellationToken token = default)
        {
            try
            {
                _Load = await _Database.LoadAsync(token).ConfigureAwait(false);
            }
            catch (Exception e) when (!token.IsCancellationRequested)
            {
                if (_Load != null) _Logging.Warn("[Metrics] runs and storage could not be counted: " + e.Message);
                _Load = null;
            }
        }

        private async Task LoopAsync()
        {
            try
            {
                while (true)
                {
                    await SampleAsync(_Stop.Token).ConfigureAwait(false);
                    await _Delays.WaitAsync(() => TimeSpan.FromSeconds(_Settings.SampleSeconds), _Stop.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (_Stop.IsCancellationRequested)
            {
                // The server stops.
            }
        }
    }
}
