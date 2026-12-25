namespace Test.Shared.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.Metrics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Telemetry;

    /// <summary>
    /// Spans and metrics named Waffle, with label values from fixed sets. Other suites may record at the same time, so
    /// spans are selected by trace and metrics are checked for what must be there.
    /// </summary>
    public static class TelemetryDiagnosticsTests
    {
        private const string _Suite = "Telemetry-Diagnostics";
        private static readonly string[] _Instruments = ("waffle_request_duration_seconds waffle_first_output_seconds waffle_output_tokens_per_second waffle_trial_stage_duration_seconds waffle_grader_duration_seconds "
            + "waffle_runs waffle_trials waffle_attempts waffle_retries waffle_tokens waffle_cost_usd waffle_checks waffle_dropped_records waffle_active_runs waffle_queue_depth waffle_connected_runners waffle_spool_bytes").Split(' ');

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? root = RepoPaths.FindRoot();
            string? skip = root == null ? "repository not found next to the test binary" : null;
            return new TestSuiteDescriptor(_Suite, "Telemetry diagnostics", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Spans", "One root span per run with the plan's child spans below their parents", SpansAsync),
                new TestCaseDescriptor(_Suite, "SpanContent", "Spans carry no content", SpanContentAsync),
                new TestCaseDescriptor(_Suite, "Metrics", "Every instrument reports, with label values from fixed sets", MetricsAsync),
                new TestCaseDescriptor(_Suite, "Labels", "Unknown values become other", ct => { Labels(); return Task.CompletedTask; }),
                new TestCaseDescriptor(_Suite, "NoListener", "Without a listener no span is made", NoListenerAsync),
                new TestCaseDescriptor(_Suite, "Docs", "docs/TELEMETRY.md lists every instrument", ct =>
                {
                    string docs = File.ReadAllText(Path.Combine(root!, "docs", "TELEMETRY.md"));
                    foreach (string i in _Instruments) CoreAssert.True(docs.Contains("`" + i + "`", StringComparison.Ordinal), "no " + i);
                    return Task.CompletedTask;
                }, null, skip)
            });
        }

        private static async Task<List<Activity>> SpansOfRunAsync(string note)
        {
            List<Activity> spans = new List<Activity>();
            using (ActivityListener listener = new ActivityListener())
            {
                listener.ShouldListenTo = s => s.Name == WaffleDiagnostics.Name;
                listener.Sample = (ref ActivityCreationOptions<ActivityContext> o) => ActivitySamplingResult.AllDataAndRecorded;
                listener.ActivityStopped = a => { lock (spans) spans.Add(a); };
                ActivitySource.AddActivityListener(listener);
                await TelemetryScript.RunAsync(null, new MemoryTelemetrySink(), 2, 2, note).ConfigureAwait(false);
            }
            lock (spans)
            {
                Activity root = spans.Single(s => s.DisplayName == "waffle.run" && Equals(s.GetTagItem("waffle.run.id"), "run_test"));
                return spans.Where(s => s.TraceId == root.TraceId).ToList();
            }
        }

        private static async Task SpansAsync(CancellationToken token)
        {
            List<Activity> spans = await SpansOfRunAsync("note").ConfigureAwait(false);
            Dictionary<ActivitySpanId, Activity> byId = spans.ToDictionary(s => s.SpanId);
            foreach (Activity s in spans.Where(s => s.DisplayName != "waffle.run")) CoreAssert.True(byId.ContainsKey(s.ParentSpanId), s.DisplayName + " has no parent");
            CoreAssert.Equal(4, spans.Count(s => s.DisplayName == "waffle.trial"), "trials");
            CoreAssert.Equal(20, spans.Count(s => s.DisplayName == "waffle.request"), "requests");
            CoreAssert.Equal(8, spans.Count(s => s.DisplayName == "waffle.tool"), "tool calls");
            CoreAssert.Equal(4, spans.Count(s => s.DisplayName == "waffle.command"), "commands");
            CoreAssert.Equal(12, spans.Count(s => s.DisplayName == "waffle.judge"), "votes");
            CoreAssert.Equal(1, spans.Count(s => s.DisplayName == "waffle.phase evaluate"), "phase");
            foreach (Activity s in spans.Where(s => s.DisplayName == "waffle.request"))
            {
                CoreAssert.Equal(ActivityKind.Client, s.Kind, "kind");
                CoreAssert.True(byId[s.ParentSpanId].DisplayName is "waffle.trial" or "waffle.judge", "a request below " + byId[s.ParentSpanId].DisplayName);
                CoreAssert.True(Equals(s.GetTagItem("gen_ai.request.model"), "model-a") && Equals(s.GetTagItem("gen_ai.usage.input_tokens"), 100L), "tags");
                CoreAssert.True(s.Duration <= byId[s.ParentSpanId].Duration + TimeSpan.FromMilliseconds(5), "a request lasted longer than its parent");
            }
            CoreAssert.True(spans.Where(s => s.DisplayName == "waffle.trial").All(s => s.Status != ActivityStatusCode.Error), "a wrong answer is not an error");
        }

        private static async Task SpanContentAsync(CancellationToken token)
        {
            foreach (Activity s in await SpansOfRunAsync("private-text").ConfigureAwait(false))
                foreach (KeyValuePair<string, object?> t in s.TagObjects)
                    CoreAssert.True(!(t.Value is string v) || !v.Contains("private-text", StringComparison.Ordinal), s.DisplayName + " has content in " + t.Key);
        }

        private static async Task MetricsAsync(CancellationToken token)
        {
            Dictionary<string, HashSet<string>> labels = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            using (MeterListener listener = new MeterListener())
            {
                listener.InstrumentPublished = (i, l) => { if (i.Meter.Name == WaffleDiagnostics.Name) l.EnableMeasurementEvents(i); };
                listener.SetMeasurementEventCallback<long>((i, v, tags, state) => Collect(i, tags, seen, labels));
                listener.SetMeasurementEventCallback<double>((i, v, tags, state) => Collect(i, tags, seen, labels));
                listener.Start();
                await TelemetryScript.RunAsync(new TelemetryOptions { Pricing = new Waffle.PricingSettings { InputPerMillionTokens = 1 }, SinkRetries = 0 }, new MemoryTelemetrySink(5)).ConfigureAwait(false);
                listener.RecordObservableInstruments();
            }
            lock (seen)
            {
                List<string> absent = _Instruments.Where(i => !seen.Contains(i)).ToList();
                CoreAssert.True(absent.Count == 0, "no measurement from " + String.Join(", ", absent));
                CoreAssert.True(seen.All(s => _Instruments.Contains(s)), "an instrument the test does not know");
                CoreAssert.Equal("dimension,grader,outcome,provider,purpose,reason,stage,type,what", String.Join(",", labels.Keys.OrderBy(k => k, StringComparer.Ordinal)), "label names");
                CoreAssert.True(labels["what"].Contains("record") && labels["what"].Contains("content"), "both kinds of losses are there from the start, so that the first loss shows as a change");
                CoreAssert.True(labels["stage"].Contains("queued") && labels["stage"].Contains("grading"), "stages: " + String.Join(",", labels["stage"]));
                foreach (KeyValuePair<string, HashSet<string>> l in labels)
                    foreach (string v in l.Value) CoreAssert.True(!v.Contains("run_test", StringComparison.Ordinal) && !v.Contains('#') && !v.Contains("model-a", StringComparison.Ordinal), l.Key + " has the value " + v);
            }
            CoreAssert.Equal(0L, WaffleDiagnostics.ConnectedRunners, "runners");
            WaffleDiagnostics.ConnectedRunners = -3;
            CoreAssert.Equal(0L, WaffleDiagnostics.ConnectedRunners, "a negative number of runners");
        }

        private static void Collect(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags, HashSet<string> seen, Dictionary<string, HashSet<string>> labels)
        {
            lock (seen)
            {
                seen.Add(instrument.Name);
                foreach (KeyValuePair<string, object?> t in tags)
                {
                    HashSet<string>? values;
                    if (!labels.TryGetValue(t.Key, out values)) labels[t.Key] = values = new HashSet<string>(StringComparer.Ordinal);
                    values.Add(t.Value?.ToString() ?? "");
                }
            }
        }

        private static void Labels()
        {
            CoreAssert.Equal("output", TelemetryLabels.Dimension("output"), "a built-in dimension");
            CoreAssert.Equal(TelemetryLabels.Other, TelemetryLabels.Dimension("customer-7"), "a host's dimension");
            CoreAssert.Equal(TelemetryLabels.None, TelemetryLabels.Dimension(null), "no dimension");
            CoreAssert.Equal("openai", TelemetryLabels.Provider("OpenAI"), "a provider in other letters");
            CoreAssert.Equal(TelemetryLabels.Other, TelemetryLabels.Provider("http://10.0.0.1"), "an unknown provider");
            CoreAssert.Equal(TelemetryLabels.Other, TelemetryLabels.Grader("mine"), "a host's grader");
            CoreAssert.Equal(TelemetryLabels.Other, TelemetryLabels.Name<TelemetryStatusEnum>((TelemetryStatusEnum)99), "an unknown enum value");
            foreach (string grader in new Waffle.WaffleEvaluator().Graders.Types) CoreAssert.True(TelemetryLabels.Grader(grader) == grader, "the built-in grader " + grader + " has no label");
        }

        private static async Task NoListenerAsync(CancellationToken token)
        {
            Activity? before = Activity.Current;
            await using (TelemetryRecorder recorder = new TelemetryRecorder("r", null, null))
                CoreAssert.True(ReferenceEquals(before, Activity.Current) || Activity.Current?.Source.Name == WaffleDiagnostics.Name, "an unexpected span");
        }
    }
}
