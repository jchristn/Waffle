namespace Waffle.Server.Core.Settings
{
    /// <summary>
    /// Settings: metrics, traces and logs of the server for monitoring tools.
    /// </summary>
    public class MetricsSettings
    {
        private string? _OtlpEndpoint = null;
        private string _OtlpProtocol = "grpc";
        private int _SampleSeconds = 15;

        /// <summary>
        /// Whether <c>/metrics</c> answers. Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// OTLP endpoint of a collector, such as <c>http://127.0.0.1:4317</c>. Empty sends nothing. Default empty.
        /// </summary>
        public string? OtlpEndpoint
        {
            get { return _OtlpEndpoint; }
            set { _OtlpEndpoint = SettingRules.Address(value, "metrics.otlpEndpoint"); }
        }

        /// <summary>
        /// <c>grpc</c>, usually on port 4317, or <c>http</c>, usually on port 4318. Default grpc.
        /// </summary>
        public string OtlpProtocol
        {
            get { return _OtlpProtocol; }
            set { _OtlpProtocol = SettingRules.OneOf(value, "metrics.otlpProtocol", "grpc", "http"); }
        }

        /// <summary>
        /// Whether metrics go to the OTLP endpoint. Turn it off when Prometheus reads <c>/metrics</c>. Default true.
        /// </summary>
        public bool OtlpMetrics { get; set; } = true;

        /// <summary>
        /// Whether traces go to the OTLP endpoint. Default true.
        /// </summary>
        public bool OtlpTraces { get; set; } = true;

        /// <summary>
        /// Whether log lines go to the OTLP endpoint. Default true.
        /// </summary>
        public bool OtlpLogs { get; set; } = true;

        /// <summary>
        /// Seconds between two counts of runs, jobs, runners and storage for the metrics. Minimum 1, maximum 3600. Default 15.
        /// </summary>
        public int SampleSeconds
        {
            get { return _SampleSeconds; }
            set { _SampleSeconds = Require.Range(value, 1, 3600, "metrics.sampleSeconds"); }
        }
    }
}
