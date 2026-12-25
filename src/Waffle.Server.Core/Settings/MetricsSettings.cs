namespace Waffle.Server.Core.Settings
{
    using System;

    /// <summary>
    /// Settings: metrics and traces of the server.
    /// </summary>
    public class MetricsSettings
    {
        private string? _OtlpEndpoint = null;

        /// <summary>
        /// Whether <c>/metrics</c> answers. Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// OTLP endpoint for metrics and traces. Empty sends nothing. Default empty.
        /// </summary>
        public string? OtlpEndpoint
        {
            get { return _OtlpEndpoint; }
            set { _OtlpEndpoint = String.IsNullOrEmpty(value) ? null : Require.MaxLength(value, 1024, "metrics.otlpEndpoint"); }
        }
    }
}
