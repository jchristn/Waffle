namespace Waffle.Server.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Linq;
    using Waffle.Server.Core.Enums;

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
        private readonly Counter<long> _Incomplete;
        private readonly Histogram<double> _RunDuration;
        private readonly Histogram<double> _RunWait;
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
            _Incomplete = _Meter.CreateCounter<long>("waffle.runs.telemetry.incomplete", null, "Runs that ended with telemetry missing.");
            InstrumentAdvice<double> minutes = new InstrumentAdvice<double> { HistogramBucketBoundaries = new double[] { 1, 5, 10, 30, 60, 300, 600, 1800, 3600, 7200, 14400, 28800, 86400 } };
            _RunDuration = _Meter.CreateHistogram<double>("waffle.run.duration", "s", "Time from the first start of a run to its end, by state.", null, minutes);
            _RunWait = _Meter.CreateHistogram<double>("waffle.run.wait", "s", "Time from the creation of a run to its first start.", null, minutes);
            _Jobs = _Meter.CreateCounter<long>("waffle.jobs.ended", null, "Jobs that ended, by kind and state.");
        }

        /// <summary>
        /// Start every count of ended runs, ended jobs and sign-ins at 0. Prometheus sees a change only between two values,
        /// so without this the first one of each would be missing. Call it once a collector listens.
        /// </summary>
        /// <param name="jobKinds">Kinds of jobs.</param>
        public void StartCounts(IEnumerable<string> jobKinds)
        {
            Require.NotNull(jobKinds, nameof(jobKinds));
            foreach (RunStateEnum state in RunStates.Ended) _Runs.Add(0, new KeyValuePair<string, object?>("state", ServerJson.EnumText(state)));
            foreach (string kind in jobKinds)
            {
                foreach (JobStateEnum state in new JobStateEnum[] { JobStateEnum.Completed, JobStateEnum.Failed, JobStateEnum.Cancelled }) _Jobs.Add(0, new KeyValuePair<string, object?>("kind", kind), new KeyValuePair<string, object?>("state", ServerJson.EnumText(state)));
            }
            foreach (string outcome in new string[] { "success", "failure", "limited" }) _Logins.Add(0, new KeyValuePair<string, object?>("outcome", outcome));
            _Incomplete.Add(0);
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
        /// <param name="seconds">Time since its first start, or null when it never started.</param>
        /// <param name="telemetryComplete">Whether all its telemetry was stored.</param>
        public void RunEnded(string state, double? seconds, bool telemetryComplete)
        {
            KeyValuePair<string, object?> label = new KeyValuePair<string, object?>("state", Require.NotBlank(state, nameof(state)));
            _Runs.Add(1, label);
            if (seconds != null) _RunDuration.Record(Require.AtLeastZero(seconds.Value), label);
            if (!telemetryComplete) _Incomplete.Add(1);
        }

        /// <summary>
        /// Record how long a run waited for its first start.
        /// </summary>
        /// <param name="seconds">Seconds since it was created.</param>
        public void RunStarted(double seconds)
        {
            _RunWait.Record(Require.AtLeastZero(seconds));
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
        /// <param name="read">Reads the value, or null when there is none now. It must be fast.</param>
        /// <param name="unit">Unit, for example <c>By</c> for bytes, or null.</param>
        public void Gauge(string name, string description, Func<long?> read, string? unit = null)
        {
            Require.NotNull(description, nameof(description));
            Require.NotNull(read, nameof(read));
            _Meter.CreateObservableGauge(Require.NotBlank(name, nameof(name)), () => One(read()), unit, description);
        }

        /// <summary>
        /// Add a group of values that are read when metrics are collected.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <param name="label">Label that tells the values apart. Its values must come from a fixed set.</param>
        /// <param name="read">Reads the values by label. It must be fast.</param>
        public void Gauges(string name, string description, string label, Func<IReadOnlyDictionary<string, long>> read)
        {
            Require.NotNull(description, nameof(description));
            Require.NotBlank(label, nameof(label));
            Require.NotNull(read, nameof(read));
            _Meter.CreateObservableGauge(Require.NotBlank(name, nameof(name)), () => read().Select(i => new Measurement<long>(i.Value, new KeyValuePair<string, object?>(label, i.Key))), null, description);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Meter.Dispose();
        }

        private static IEnumerable<Measurement<long>> One(long? value)
        {
            if (value != null) yield return new Measurement<long>(value.Value);
        }
    }
}
