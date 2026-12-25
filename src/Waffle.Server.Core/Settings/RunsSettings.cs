namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Settings: run execution.
    /// </summary>
    public class RunsSettings
    {
        private int _MaxActive = 4;
        private int _MaxActivePerTenant = 2;
        private int _MaxModelRequests = 16;
        private int _MaxModelRequestsPerHost = 4;
        private string _TelemetryLevel = "full";

        /// <summary>
        /// Whether the server itself runs evaluations. When false, only runners do. Default true.
        /// </summary>
        public bool ServerExecutor { get; set; } = true;

        /// <summary>
        /// Runs in progress at the same time. Minimum 1, maximum 1000. Default 4.
        /// </summary>
        public int MaxActive
        {
            get { return _MaxActive; }
            set { _MaxActive = Require.Range(value, 1, 1000, "runs.maxActive"); }
        }

        /// <summary>
        /// Runs in progress at the same time for one tenant. Minimum 1, maximum 1000. Default 2.
        /// </summary>
        public int MaxActivePerTenant
        {
            get { return _MaxActivePerTenant; }
            set { _MaxActivePerTenant = Require.Range(value, 1, 1000, "runs.maxActivePerTenant"); }
        }

        /// <summary>
        /// Model requests in flight over all runs. Minimum 1, maximum 10000. Default 16.
        /// </summary>
        public int MaxModelRequests
        {
            get { return _MaxModelRequests; }
            set { _MaxModelRequests = Require.Range(value, 1, 10000, "runs.maxModelRequests"); }
        }

        /// <summary>
        /// Model requests in flight to one host. Minimum 1, maximum 10000. Default 4.
        /// </summary>
        public int MaxModelRequestsPerHost
        {
            get { return _MaxModelRequestsPerHost; }
            set { _MaxModelRequestsPerHost = Require.Range(value, 1, 10000, "runs.maxModelRequestsPerHost"); }
        }

        /// <summary>
        /// Highest telemetry level a run may ask for, and the level of runs that name none. A request above it is refused. Default full.
        /// </summary>
        public string TelemetryLevel
        {
            get { return _TelemetryLevel; }
            set { _TelemetryLevel = SettingRules.OneOf(value, "runs.telemetryLevel", "summary", "standard", "full"); }
        }
    }
}
