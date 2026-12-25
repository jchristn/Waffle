namespace Waffle.Server.Telemetry
{
    using System;
    using System.Collections.Generic;
    using Radiant;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Settings;
    using Waffle.Telemetry;
    using WatsonWebserver.Core.Telemetry;

    /// <summary>
    /// Makes the metrics, traces and logs of one server available: metrics as text for Prometheus, and everything the settings
    /// ask for over OTLP. Exporting is best effort and never affects a request or a run.
    /// </summary>
    internal sealed class ServerTelemetry : IDisposable
    {
        /// <summary>
        /// Service name on everything that is sent.
        /// </summary>
        internal const string ServiceName = "waffle-server";

        private const string _RuntimeMeter = "System.Runtime";
        private readonly LogForwarder? _Logs = null;
        private readonly List<RadiantHost> _Hosts = new List<RadiantHost>();

        /// <summary>
        /// Metrics.
        /// </summary>
        internal MetricsCollector Metrics { get; }

        internal ServerTelemetry(ServerServices services)
        {
            Require.NotNull(services, nameof(services));
            Waffle.Server.Core.Settings.MetricsSettings settings = services.Settings.Current.Metrics;
            Metrics = new MetricsCollector(new string[] { WatsonTelemetryNames.MeterName, services.Metrics.MeterName, WaffleDiagnostics.Name, _RuntimeMeter });
            if (settings.OtlpEndpoint == null) return;
            // One host for each signal, because Radiant 0.1.4 sends all of them to the same path over HTTP.
            if (settings.OtlpMetrics) _Hosts.Add(RadiantHost.Start(Export(services, settings, "metrics")));
            if (settings.OtlpTraces) _Hosts.Add(RadiantHost.Start(Export(services, settings, "traces")));
            if (!settings.OtlpLogs) return;
            RadiantHost logs = RadiantHost.Start(Export(services, settings, "logs"));
            _Hosts.Add(logs);
            _Logs = new LogForwarder(services.Logging, logs.CreateLogger(ServiceName));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Logs?.Dispose();
            foreach (RadiantHost host in _Hosts) host.Dispose();
            Metrics.Dispose();
        }

        private static RadiantSettings Export(ServerServices services, Waffle.Server.Core.Settings.MetricsSettings settings, string signal)
        {
            bool http = settings.OtlpProtocol == "http";
            RadiantSettings ret = new RadiantSettings(ServiceName);
            ret.ServiceInstanceId = services.Events.InstanceId;
            ret.Metrics.Enable = signal == "metrics";
            ret.Traces.Enable = signal == "traces";
            ret.Logs.Enable = signal == "logs";
            ret.Logs.IncludeScopes = false;
            ret.Prometheus.Enable = false;
            foreach (string meter in new string[] { WatsonTelemetryNames.MeterName, services.Metrics.MeterName, WaffleDiagnostics.Name }) ret.Sources.AddMeter(meter);
            foreach (string source in new string[] { WatsonTelemetryNames.ActivitySourceName, WaffleDiagnostics.Name }) ret.Sources.AddActivitySource(source);
            ret.Otlp.Enable = true;
            ret.Otlp.Protocol = http ? OtlpProtocolEnum.HttpProtobuf : OtlpProtocolEnum.Grpc;
            ret.Otlp.Endpoint = http ? settings.OtlpEndpoint!.TrimEnd('/') + "/v1/" + signal : settings.OtlpEndpoint!;
            // A collector that is away must not hold up the stop of the server for long.
            ret.Otlp.TimeoutMs = 5000;
            return ret;
        }
    }
}
