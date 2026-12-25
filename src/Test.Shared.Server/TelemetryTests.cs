namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Server.Telemetry;

    /// <summary>
    /// Metrics in Prometheus format, and metrics, traces and logs over OTLP.
    /// </summary>
    public static class TelemetryTests
    {
        private const string _Suite = "ServerTelemetry";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Telemetry of the server", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Names", "Names have their unit and _total exactly once", Names),
                ServerSuites.Case(_Suite, "Values", "Counters add, gauges replace, and labels are sorted and escaped", Values),
                ServerSuites.Case(_Suite, "Histograms", "Buckets are cumulative and use the bounds the instrument advises", Histograms),
                ServerSuites.Case(_Suite, "Observed", "A series that is no longer reported disappears, and a broken one hurts no other", Observed),
                ServerSuites.Case(_Suite, "Concurrency", "No measurement is lost while metrics are read", ConcurrencyAsync),
                ServerSuites.Case(_Suite, "Lifetime", "Other meters are ignored, and a closed collector is empty", Lifetime),
                ServerSuites.Case(_Suite, "ServerMetrics", "Ended and started runs are counted, and bad values are guarded", ServerMetricsCase),
                ServerSuites.Case(_Suite, "Sampler", "Values disappear while the database is away and come back", SamplerAsync),
                ServerSuites.Case(_Suite, "Console", "The console setting holds without a terminal too", ConsoleCase),
                ServerSuites.Case(_Suite, "Components", "The part of the server is read from a log line", Components),
                ServerSuites.Case(_Suite, "Export", "Metrics, traces and logs reach a collector, without secrets", ExportAsync),
                ServerSuites.Case(_Suite, "ExportParts", "Only what the settings ask for is sent", ExportPartsAsync),
                ServerSuites.Case(_Suite, "CollectorAway", "A server without its collector starts, answers and stops", CollectorAwayAsync)
            });
        }

        private static string Unique()
        {
            return "Test." + Guid.NewGuid().ToString("N");
        }

        private static void Has(string text, string line)
        {
            CoreAssert.True(("\n" + text).Contains("\n" + line + "\n", StringComparison.Ordinal), "expected `" + line + "` in:\n" + text);
        }

        private static async Task UntilAsync(Func<bool> condition, Func<string> what, CancellationToken ct)
        {
            for (int i = 0; i < 1500 && !condition(); i++) await Task.Delay(10, ct).ConfigureAwait(false);
            CoreAssert.True(condition(), what());
        }

        private static Task Names(CancellationToken ct)
        {
            CoreAssert.Equal("waffle_http_requests_total", MetricFamily.NameOf("waffle.http.requests", null, true), "counter");
            CoreAssert.Equal("waffle_http_duration_seconds", MetricFamily.NameOf("waffle.http.duration", "s", false), "seconds");
            CoreAssert.Equal("waffle_request_duration_seconds", MetricFamily.NameOf("waffle_request_duration_seconds", "s", false), "the unit is there");
            CoreAssert.Equal("a_total", MetricFamily.NameOf("a_total", null, true), "the total is there");
            CoreAssert.Equal("x_bytes_total", MetricFamily.NameOf("x", "By", true), "bytes");
            CoreAssert.Equal("x_y_z", MetricFamily.NameOf("x-y\u00e9z", "{token}", false), "other characters and units");
            CoreAssert.Throws<ArgumentException>(() => MetricFamily.NameOf(" ", null, false), "blank");
            return Task.CompletedTask;
        }

        private static Task Values(CancellationToken ct)
        {
            using Meter meter = new Meter(Unique());
            using MetricsCollector collector = new MetricsCollector(new string[] { meter.Name });
            Counter<long> counter = meter.CreateCounter<long>("c", null, "Has a \\ and a\nbreak.");
            counter.Add(2, new KeyValuePair<string, object?>("b", "1"), new KeyValuePair<string, object?>("a", "q\"\\\n"));
            counter.Add(3, new KeyValuePair<string, object?>("a", "q\"\\\n"), new KeyValuePair<string, object?>("b", "1"));
            meter.CreateCounter<double>("money").Add(0.25);
            UpDownCounter<int> open = meter.CreateUpDownCounter<int>("open");
            open.Add(5);
            open.Add(-2);
            Gauge<double> level = meter.CreateGauge<double>("level");
            level.Record(4);
            level.Record(1.5);
            level.Record(Double.PositiveInfinity, new KeyValuePair<string, object?>("k", null));
            string text = collector.Render();
            Has(text, "# HELP c_total Has a \\\\ and a\\nbreak.");
            Has(text, "# TYPE c_total counter");
            Has(text, "c_total{a=\"q\\\"\\\\\\n\",b=\"1\"} 5");
            Has(text, "money_total 0.25");
            Has(text, "# TYPE open gauge");
            Has(text, "open 3");
            Has(text, "level 1.5");
            Has(text, "level{k=\"\"} +Inf");
            return Task.CompletedTask;
        }

        private static Task Histograms(CancellationToken ct)
        {
            using Meter meter = new Meter(Unique());
            using MetricsCollector collector = new MetricsCollector(new string[] { meter.Name });
            Histogram<double> advised = meter.CreateHistogram<double>("h", "s", null, null, new InstrumentAdvice<double> { HistogramBucketBoundaries = new double[] { 1, 100 } });
            foreach (double value in new double[] { 0.5, 1, 50, 100, 101, Double.NaN }) advised.Record(value, new KeyValuePair<string, object?>("l", "v"));
            string text = collector.Render();
            Has(text, "# TYPE h_seconds histogram");
            Has(text, "h_seconds_bucket{l=\"v\",le=\"1\"} 2");
            Has(text, "h_seconds_bucket{l=\"v\",le=\"100\"} 4");
            Has(text, "h_seconds_bucket{l=\"v\",le=\"+Inf\"} 5");
            Has(text, "h_seconds_sum{l=\"v\"} 252.5");
            Has(text, "h_seconds_count{l=\"v\"} 5");
            CoreAssert.Equal("h_seconds_bucket,h_seconds_count,h_seconds_sum", String.Join(",", collector.SeriesNames), "series");
            meter.CreateHistogram<long>("size", "By").Record(150);
            text = collector.Render();
            Has(text, "size_bytes_bucket{le=\"100\"} 0");
            Has(text, "size_bytes_bucket{le=\"1000\"} 1");
            // A model needs minutes, so its requests must not end in the last bucket.
            double[] bounds = BoundsOf("waffle_request_duration_seconds");
            CoreAssert.True(bounds.Length > 10 && bounds[bounds.Length - 1] >= 600, "bounds for model requests: " + String.Join(",", bounds));
            return Task.CompletedTask;
        }

        private static double[] BoundsOf(string name)
        {
            double[] ret = Array.Empty<double>();
            // Reading a property makes sure that the meter exists.
            CoreAssert.True(Waffle.Telemetry.WaffleDiagnostics.ConnectedRunners >= 0, "runners");
            using MeterListener listener = new MeterListener();
            listener.InstrumentPublished = (i, l) =>
            {
                if (i.Name == name && i is Instrument<double> d) ret = d.Advice?.HistogramBucketBoundaries?.ToArray() ?? ret;
            };
            listener.Start();
            return ret;
        }

        private static Task Observed(CancellationToken ct)
        {
            using Meter meter = new Meter(Unique());
            using MetricsCollector collector = new MetricsCollector(new string[] { meter.Name });
            bool there = true;
            meter.CreateObservableGauge("g", () => there ? new List<Measurement<long>> { new Measurement<long>(7, new KeyValuePair<string, object?>("s", "x")) } : new List<Measurement<long>>());
            meter.CreateObservableGauge<long>("broken", new Func<long>(() => throw new InvalidOperationException("broken")));
            meter.CreateObservableCounter("seen", () => 3L);
            for (int i = 0; i < 2; i++)
            {
                string text = collector.Render();
                Has(text, "g{s=\"x\"} 7");
                Has(text, "seen_total 3");
                CoreAssert.True(!text.Contains("broken", StringComparison.Ordinal), "a broken instrument has no value");
            }
            there = false;
            CoreAssert.True(!collector.Render().Contains("g{", StringComparison.Ordinal), "the series is gone");
            return Task.CompletedTask;
        }

        private static async Task ConcurrencyAsync(CancellationToken ct)
        {
            using Meter meter = new Meter(Unique());
            using MetricsCollector collector = new MetricsCollector(new string[] { meter.Name });
            Counter<long> counter = meter.CreateCounter<long>("c");
            Histogram<double> histogram = meter.CreateHistogram<double>("h");
            using CancellationTokenSource done = new CancellationTokenSource();
            Task reader = Task.Run(() => { while (!done.IsCancellationRequested) collector.Render(); }, ct);
            await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() =>
            {
                for (int i = 0; i < 5000; i++)
                {
                    counter.Add(1, new KeyValuePair<string, object?>("n", i % 3));
                    histogram.Record(1);
                }
            }, ct))).ConfigureAwait(false);
            await done.CancelAsync().ConfigureAwait(false);
            await reader.ConfigureAwait(false);
            string text = collector.Render();
            Has(text, "c_total{n=\"0\"} 13336");
            Has(text, "h_count 40000");
            Has(text, "h_sum 40000");
        }

        private static Task Lifetime(CancellationToken ct)
        {
            using Meter mine = new Meter(Unique());
            using Meter other = new Meter(Unique());
            MetricsCollector collector = new MetricsCollector(new string[] { mine.Name });
            other.CreateCounter<long>("other").Add(1);
            Counter<long> counter = mine.CreateCounter<long>("mine");
            CoreAssert.Equal("", collector.Render(), "an instrument without a value is not written");
            counter.Add(1);
            string text = collector.Render();
            CoreAssert.True(text.Contains("mine_total 1", StringComparison.Ordinal) && !text.Contains("other", StringComparison.Ordinal), text);
            collector.Dispose();
            collector.Dispose();
            counter.Add(1);
            CoreAssert.Equal("", collector.Render(), "closed");
            CoreAssert.Throws<ArgumentNullException>(() => new MetricsCollector(null!), "no meters");
            CoreAssert.Throws<ArgumentNullException>(() => new MetricFamily(null!), "no instrument");
            CoreAssert.Throws<ArgumentNullException>(() => new MetricHistogram(null!), "no bounds");
            return Task.CompletedTask;
        }

        private static Task ServerMetricsCase(CancellationToken ct)
        {
            using ServerMetrics metrics = new ServerMetrics(Guid.NewGuid().ToString("N"));
            using MetricsCollector collector = new MetricsCollector(new string[] { metrics.MeterName });
            long? value = 5;
            metrics.Gauge("size", "Size.", () => value, "By");
            metrics.StartCounts(new List<string> { "import" });
            string start = collector.Render();
            foreach (string state in new string[] { "completed", "incomplete", "failed", "cancelled" }) Has(start, "waffle_runs_ended_total{state=\"" + state + "\"} 0");
            foreach (string state in new string[] { "completed", "failed", "cancelled" }) Has(start, "waffle_jobs_ended_total{kind=\"import\",state=\"" + state + "\"} 0");
            foreach (string outcome in new string[] { "success", "failure", "limited" }) Has(start, "waffle_logins_total{outcome=\"" + outcome + "\"} 0");
            Has(start, "waffle_runs_telemetry_incomplete_total 0");
            CoreAssert.Throws<ArgumentNullException>(() => metrics.StartCounts(null!), "no kinds");
            metrics.RunStarted(-4);
            metrics.RunEnded("completed", 61, true);
            metrics.RunEnded("cancelled", null, false);
            string text = collector.Render();
            Has(text, "size_bytes 5");
            Has(text, "waffle_run_wait_seconds_sum 0");
            Has(text, "waffle_runs_ended_total{state=\"completed\"} 1");
            Has(text, "waffle_runs_ended_total{state=\"cancelled\"} 1");
            Has(text, "waffle_run_duration_seconds_bucket{state=\"completed\",le=\"300\"} 1");
            Has(text, "waffle_runs_telemetry_incomplete_total 1");
            CoreAssert.True(!text.Contains("waffle_run_duration_seconds_count{state=\"cancelled\"}", StringComparison.Ordinal), "a run that never started has no duration");
            value = null;
            CoreAssert.True(!collector.Render().Contains("size_bytes 5", StringComparison.Ordinal), "null is no value");
            CoreAssert.Throws<ArgumentException>(() => metrics.RunEnded("", 1, true), "no state");
            CoreAssert.Throws<ArgumentException>(() => metrics.Gauge(" ", "x", () => 1), "no name");
            CoreAssert.Throws<ArgumentNullException>(() => metrics.Gauge("x", "x", null!), "nothing to read");
            CoreAssert.Throws<ArgumentException>(() => metrics.Gauges("x", "x", "", () => new Dictionary<string, long>()), "no label");
            CoreAssert.Throws<ArgumentNullException>(() => metrics.Gauges("x", "x", "l", null!), "nothing to read by label");
            return Task.CompletedTask;
        }

        private static async Task SamplerAsync(CancellationToken ct)
        {
            await using DatabaseHost host = await DatabaseHost.CreateAsync(TestDatabaseEnum.Sqlite, ct).ConfigureAwait(false);
            IDatabase database = host.Open();
            await using ConfiguredAsyncDisposable closing = database.ConfigureAwait(false);
            using ServerMetrics metrics = new ServerMetrics(Guid.NewGuid().ToString("N"));
            using MetricsCollector collector = new MetricsCollector(new string[] { metrics.MeterName });
            using LoggingModule logging = new LoggingModule();
            logging.Settings.EnableConsole = false;
            LoadSampler sampler = new LoadSampler(database, new MetricsSettings { SampleSeconds = 1 }, metrics, logging);
            // The tables do not exist yet.
            await sampler.SampleAsync(ct).ConfigureAwait(false);
            CoreAssert.True(sampler.Load == null && !collector.Render().Contains("waffle_runs_current", StringComparison.Ordinal), "no value instead of a wrong one");
            sampler.Start();
            await database.InitializeAsync(ct).ConfigureAwait(false);
            await UntilAsync(() => sampler.Load != null, () => "the loop goes on after a failure", ct).ConfigureAwait(false);
            string text = collector.Render();
            Has(text, "waffle_runs_current{state=\"running\"} 0");
            Has(text, "waffle_runners_current{state=\"online\"} 0");
            Has(text, "waffle_jobs_current{state=\"queued\"} 0");
            Has(text, "waffle_content_size_bytes 0");
            CoreAssert.True(text.Contains("\nwaffle_database_size_bytes ", StringComparison.Ordinal), "size");
            await sampler.StopAsync().ConfigureAwait(false);
            using CancellationTokenSource cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync().ConfigureAwait(false);
            try
            {
                await sampler.SampleAsync(cancelled.Token).ConfigureAwait(false);
                CoreAssert.True(false, "a cancelled sample must stop");
            }
            catch (OperationCanceledException)
            {
                // Expected.
            }
            CoreAssert.True(sampler.Load != null, "a cancelled sample is no failure");
            CoreAssert.Throws<ArgumentNullException>(() => new LoadSampler(null!, new MetricsSettings(), metrics, logging), "no database");
            CoreAssert.Throws<ArgumentNullException>(() => new LoadSampler(database, null!, metrics, logging), "no settings");
            CoreAssert.Throws<ArgumentNullException>(() => new LoadSampler(database, new MetricsSettings(), null!, logging), "no metrics");
            CoreAssert.Throws<ArgumentNullException>(() => new LoadSampler(database, new MetricsSettings(), metrics, null!), "no log");
        }

        private static Task ConsoleCase(CancellationToken ct)
        {
            foreach (bool console in new bool[] { true, false })
            {
                using LoggingModule logging = LogFactory.Create(new Waffle.Server.Core.Settings.LoggingSettings { Console = console });
                CoreAssert.Equal(console, logging.Settings.EnableConsole, "console");
            }
            return Task.CompletedTask;
        }

        private static Task Components(CancellationToken ct)
        {
            foreach (KeyValuePair<string, string> item in new Dictionary<string, string> { { "[Runs] started", "Runs" }, { "started", "Server" }, { "", "Server" }, { "[] x", "Server" }, { "[open", "Server" }, { "[" + new string('x', 40) + "] y", "Server" }, { "a [Runs]", "Server" } }) CoreAssert.Equal(item.Value, LogForwarder.Component(item.Key), item.Key);
            CoreAssert.Throws<ArgumentNullException>(() => LogForwarder.Component(null!), "null");
            CoreAssert.Throws<ArgumentNullException>(() => new LogForwarder(null!, null!), "no log");
            return Task.CompletedTask;
        }

        private static async Task ExportAsync(CancellationToken ct)
        {
            using OtlpReceiver receiver = new OtlpReceiver();
            ServerHost host = await ServerHost.StartAsync(TestDatabaseEnum.Sqlite, new Dictionary<string, string> { { "WAFFLE_METRICS_OTLP_ENDPOINT", receiver.Endpoint }, { "WAFFLE_METRICS_OTLP_PROTOCOL", "http" } }, null, ct).ConfigureAwait(false);
            await using (host.ConfigureAwait(false))
            {
                (await host.Admin.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false)).Expect(200);
                host.Server.Services.Logging.Warn("[Probe] a key sk-ant-api03-abcdefghijklmnopqrstuvwxyz0123456789 in a line");
                host.Server.Services.Logging.Info("[Probe] long " + new string('y', LogForwarder.MaxLength * 2));
            }
            // Closing the server sends what is left.
            string logs = receiver.Received("logs");
            CoreAssert.True(logs.Contains("[Server] created the administrator", StringComparison.Ordinal), "lines from the start arrive");
            CoreAssert.True(logs.Contains("[Probe] a key", StringComparison.Ordinal) && !logs.Contains("abcdefghijklmnopqrstuvwxyz0123456789", StringComparison.Ordinal), "a key is masked");
            CoreAssert.True(logs.Contains("yyy [cut]", StringComparison.Ordinal), "a long line is cut");
            CoreAssert.True(logs.Contains("component", StringComparison.Ordinal) && logs.Contains("waffle-server", StringComparison.Ordinal), "labels of a line");
            string traces = receiver.Received("traces");
            CoreAssert.True(traces.Contains("/api/v1/server/info", StringComparison.Ordinal), "a span of the request");
            CoreAssert.True(!traces.Contains(ServerHost.Password, StringComparison.Ordinal) && !traces.Contains(host.Admin.Token!, StringComparison.Ordinal), "no secret in a span");
            CoreAssert.True(receiver.Received("metrics").Contains("waffle.http.requests", StringComparison.Ordinal), "metrics");
        }

        private static async Task ExportPartsAsync(CancellationToken ct)
        {
            using OtlpReceiver receiver = new OtlpReceiver();
            ServerHost host = await ServerHost.StartAsync(TestDatabaseEnum.Sqlite, new Dictionary<string, string> { { "WAFFLE_METRICS_OTLP_ENDPOINT", receiver.Endpoint }, { "WAFFLE_METRICS_OTLP_PROTOCOL", "http" }, { "WAFFLE_METRICS_OTLP_METRICS", "false" }, { "WAFFLE_METRICS_OTLP_LOGS", "false" } }, null, ct).ConfigureAwait(false);
            await using (host.ConfigureAwait(false))
            {
                Has((await host.Anonymous.GetAsync("/metrics", ct).ConfigureAwait(false)).Expect(200).Text, "waffle_build{version=\"" + host.Server.Version + "\"} 1");
                Has(host.Server.RenderMetrics(), "waffle_jobs_ended_total{kind=\"export\",state=\"failed\"} 0");
            }
            CoreAssert.Equal("", receiver.Received("metrics"), "metrics are off");
            CoreAssert.Equal("", receiver.Received("logs"), "logs are off");
            CoreAssert.True(receiver.Received("traces").Length > 0, "traces are on");
        }

        private static async Task CollectorAwayAsync(CancellationToken ct)
        {
            string endpoint;
            using (OtlpReceiver receiver = new OtlpReceiver()) endpoint = receiver.Endpoint;
            foreach (string protocol in new string[] { "http", "grpc" })
            {
                ServerHost host = await ServerHost.StartAsync(TestDatabaseEnum.Sqlite, new Dictionary<string, string> { { "WAFFLE_METRICS_OTLP_ENDPOINT", endpoint }, { "WAFFLE_METRICS_OTLP_PROTOCOL", protocol } }, null, ct).ConfigureAwait(false);
                System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
                await using (host.ConfigureAwait(false))
                {
                    (await host.Admin.GetAsync("/api/v1/server/info", ct).ConfigureAwait(false)).Expect(200);
                    watch.Start();
                }
                CoreAssert.True(watch.Elapsed < TimeSpan.FromSeconds(25), "the stop took " + watch.Elapsed);
            }
        }
    }
}
