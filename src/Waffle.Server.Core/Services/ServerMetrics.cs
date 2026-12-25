namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Metrics of the server. Labels come from fixed sets, never from ids or user input.
    /// </summary>
    public sealed class ServerMetrics : IDisposable
    {
        /// <summary>
        /// Prefix of the meter name. Each server in a process has its own meter.
        /// </summary>
        public const string MeterPrefix = "Waffle.Server";

        private readonly Meter _Meter;
        private readonly Counter<long> _Requests;
        private readonly Histogram<double> _Duration;
        private readonly Counter<long> _Logins;
        private readonly Counter<long> _Runs;
        private readonly Counter<long> _Jobs;

        /// <summary>
        /// Meter name.
        /// </summary>
        public string MeterName
        {
            get { return _Meter.Name; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="instanceId">Id of the server instance.</param>
        public ServerMetrics(string instanceId)
        {
            _Meter = new Meter(MeterPrefix + "." + Require.NotBlank(instanceId, nameof(instanceId)));
            _Requests = _Meter.CreateCounter<long>("waffle.http.requests", null, "Requests by route and status.");
            _Duration = _Meter.CreateHistogram<double>("waffle.http.duration", "s", "Duration of requests by route.");
            _Logins = _Meter.CreateCounter<long>("waffle.logins", null, "Sign-in attempts by outcome.");
            _Runs = _Meter.CreateCounter<long>("waffle.runs.ended", null, "Runs that ended, by state.");
            _Jobs = _Meter.CreateCounter<long>("waffle.jobs.ended", null, "Jobs that ended, by kind and state.");
        }

        /// <summary>
        /// Count a request.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="route">Route template.</param>
        /// <param name="status">Response status.</param>
        /// <param name="seconds">Duration.</param>
        public void Request(string method, string route, int status, double seconds)
        {
            Require.NotNull(method, nameof(method));
            Require.NotNull(route, nameof(route));
            KeyValuePair<string, object?> m = new KeyValuePair<string, object?>("method", method);
            KeyValuePair<string, object?> r = new KeyValuePair<string, object?>("route", route);
            _Requests.Add(1, m, r, new KeyValuePair<string, object?>("status", status));
            _Duration.Record(Require.AtLeastZero(seconds), m, r);
            if (route.EndsWith("/auth/login", StringComparison.Ordinal)) _Logins.Add(1, new KeyValuePair<string, object?>("outcome", status < 400 ? "success" : status == 429 ? "limited" : "failure"));
        }

        /// <summary>
        /// Count a run that ended.
        /// </summary>
        /// <param name="state">State in camel case.</param>
        public void RunEnded(string state)
        {
            Require.NotNull(state, nameof(state));
            _Runs.Add(1, new KeyValuePair<string, object?>("state", state));
        }

        /// <summary>
        /// Count a job that ended.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="state">State in camel case.</param>
        public void JobEnded(string kind, string state)
        {
            Require.NotNull(kind, nameof(kind));
            Require.NotNull(state, nameof(state));
            _Jobs.Add(1, new KeyValuePair<string, object?>("kind", kind), new KeyValuePair<string, object?>("state", state));
        }

        /// <summary>
        /// Add a value that is read when metrics are collected.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="read">Reads the value. It must be fast.</param>
        public void Gauge(string name, string description, Func<long> read)
        {
            Require.NotNull(description, nameof(description));
            _Meter.CreateObservableGauge(Require.NotBlank(name, nameof(name)), Require.NotNull(read, nameof(read)), null, description);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Meter.Dispose();
        }
    }
}
