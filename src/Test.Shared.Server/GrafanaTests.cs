namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Logging;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Hosting;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Telemetry;

    /// <summary>
    /// The Grafana dashboards in <c>assets/grafana</c> ask only for what the server writes.
    /// </summary>
    public static class GrafanaTests
    {
        private const string _Suite = "ServerGrafana";
        private static readonly List<string> _LogLabels = new List<string> { "service_name", "component", "severity_text" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Grafana dashboards", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Queries", "Every metric, label and fixed value in a query exists", QueriesAsync),
                ServerSuites.Case(_Suite, "Mistakes", "The check finds unknown metrics, labels, values and legends", MistakesAsync),
                ServerSuites.Case(_Suite, "Structure", "Ids are unique, data sources and jobs are provisioned, and every panel says what it shows", Structure)
            });
        }

        private static string Root()
        {
            return RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.");
        }

        private static List<JsonElement> Dashboards()
        {
            string[] files = Directory.GetFiles(Path.Combine(Root(), "assets", "grafana"), "*.json");
            CoreAssert.True(files.Length >= 9, "dashboards: " + files.Length);
            return files.Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement.Clone()).ToList();
        }

        private static string Text(JsonElement element, params string[] path)
        {
            foreach (string name in path)
            {
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out JsonElement next)) return "";
                element = next;
            }
            return element.ValueKind == JsonValueKind.String ? element.GetString()! : "";
        }

        private static async Task<QueryChecker> CheckerAsync(CancellationToken ct)
        {
            ServerHost host = await ServerHost.StartAsync(TestDatabaseEnum.Sqlite, null, null, ct).ConfigureAwait(false);
            await using (host.ConfigureAwait(false))
            {
                // One measurement of everything, because the labels show only then.
                host.Server.Services.Metrics.RunStarted(1);
                host.Server.Services.Metrics.RunEnded("completed", 1, false);
                host.Server.Services.Metrics.JobEnded("import", "completed");
                await host.Server.Services.Load.SampleAsync(ct).ConfigureAwait(false);
                await TelemetryScript.RunAsync(new TelemetryOptions { Pricing = new PricingSettings { InputPerMillionTokens = 1 }, SinkRetries = 0 }, new MemoryTelemetrySink(5)).ConfigureAwait(false);
                IEnumerable<string> outcomes = Enum.GetNames<TelemetryStatusEnum>().Select(n => n.ToLowerInvariant()).Concat(new string[] { "success", "failure", "limited" });
                IEnumerable<string> states = Enum.GetValues<RunStateEnum>().Select(s => ServerJson.EnumText(s)).Concat(Enum.GetValues<RunnerStateEnum>().Select(s => ServerJson.EnumText(s))).Concat(Enum.GetValues<JobStateEnum>().Select(s => ServerJson.EnumText(s)));
                return new QueryChecker(host.Server.Metrics!.SeriesNames, host.Server.RenderMetrics(), new Dictionary<string, IReadOnlyCollection<string>>
                {
                    { "job", new List<string> { "waffle-server" } },
                    { "outcome", outcomes.ToHashSet() },
                    { "state", states.ToHashSet() },
                    { "purpose", Enum.GetNames<RequestPurposeEnum>().Select(n => n.ToLowerInvariant()).ToHashSet() },
                    { "type", new List<string> { "input", "output", "cached_input", "cache_write", "reasoning" } }
                });
            }
        }

        private static async Task QueriesAsync(CancellationToken ct)
        {
            QueryChecker checker = await CheckerAsync(ct).ConfigureAwait(false);
            List<string> problems = new List<string>();
            int count = 0;
            foreach (JsonElement dashboard in Dashboards())
            {
                string name = Text(dashboard, "uid");
                foreach (JsonElement panel in dashboard.GetProperty("panels").EnumerateArray())
                {
                    foreach (JsonElement target in panel.GetProperty("targets").EnumerateArray())
                    {
                        count++;
                        string source = Text(target, "datasource", "uid");
                        string query = Text(target, "expr");
                        string where = name + ", " + Text(panel, "title") + ": ";
                        if (source == "prometheus") problems.AddRange(checker.Problems(query, Text(target, "legendFormat")).Select(p => where + p));
                        else if (source == "loki") problems.AddRange(LogProblems(query).Select(p => where + p));
                        else if (source != "tempo" || !Text(target, "query").Contains("resource.service.name = \"waffle-server\"", StringComparison.Ordinal)) problems.Add(where + "unknown query");
                    }
                }
                foreach (JsonElement variable in dashboard.GetProperty("templating").GetProperty("list").EnumerateArray().Where(v => Text(v, "name") == "level"))
                {
                    problems.AddRange(Text(variable, "query").Split(',').Where(v => !Enum.GetNames<LogLevel>().Contains(v)).Select(v => name + ": unknown level " + v));
                }
                foreach (JsonElement variable in dashboard.GetProperty("templating").GetProperty("list").EnumerateArray().Where(v => Text(v, "type") == "query"))
                {
                    problems.AddRange(checker.Problems(Text(variable, "query", "query")).Select(p => name + ", variable " + Text(variable, "name") + ": " + p));
                }
            }
            CoreAssert.True(count > 80, "queries: " + count);
            CoreAssert.True(problems.Count == 0, String.Join("\n", problems));
        }

        private static List<string> LogProblems(string query)
        {
            List<string> ret = Regex.Matches(query, "([a-z_]+)(=~|!~|!=|=)\"").Select(m => m.Groups[1].Value).Concat(Regex.Matches(query, @"by \((\w+)\)").Select(m => m.Groups[1].Value)).Where(l => !_LogLabels.Contains(l)).Select(l => "unknown label " + l + " of a log line").ToList();
            // The levels of .NET, as LogForwarder sends them.
            foreach (Match level in Regex.Matches(query, "severity_text(?:=~|=)\"([^\"$]+)\"")) ret.AddRange(level.Groups[1].Value.Split('|').Where(v => !Enum.GetNames<LogLevel>().Contains(v)).Select(v => "unknown level " + v));
            if (!query.Contains("{service_name=\"waffle-server\"}", StringComparison.Ordinal)) ret.Add("the query must ask for the lines of waffle-server");
            return ret;
        }

        private static async Task MistakesAsync(CancellationToken ct)
        {
            QueryChecker checker = await CheckerAsync(ct).ConfigureAwait(false);
            foreach (KeyValuePair<string, string> bad in new Dictionary<string, string>
            {
                { "sum(rate(waffle_http_request_total{job=\"waffle-server\"}[5m]))", "unknown metric waffle_http_request_total" },
                { "waffle_http_duration_seconds{job=\"waffle-server\"}", "unknown metric waffle_http_duration_seconds" },
                { "waffle_runs_current{status=\"running\"}", "unknown label status" },
                { "waffle_runs_current{state=\"waiting\"}", "unknown value waiting" },
                { "waffle_runs_current{job=\"waffle\"}", "unknown value waffle" },
                { "sum by (model) (waffle_attempts_total{provider=\"openai\"})", "unknown label model" },
                { "sum(waffle_runs_current)", "without braces: waffle_runs_current" },
                { "label_values(waffle_attempts, provider)", "unknown metric waffle_attempts" },
                { "label_values(waffle_attempts_total, model)", "unknown label model" }
            })
            {
                List<string> problems = checker.Problems(bad.Key);
                CoreAssert.True(problems.Any(p => p.Contains(bad.Value, StringComparison.Ordinal)), bad.Key + " gave: " + String.Join("; ", problems));
            }
            CoreAssert.True(checker.Problems("sum by (state) (waffle_runs_current{})", "{{outcome}}").Count == 1, "a legend without its label");
            CoreAssert.Equal("", String.Join("; ", checker.Problems("sum by (state) (waffle_runs_current{job=\"waffle-server\", state=~\"running|paused\"}) or vector(0)", "{{state}}")), "a good query");
            CoreAssert.True(LogProblems("{service_name=\"waffle-server\"} | level=\"x\"").Count == 1 && LogProblems("{service_name=\"other\"}").Count == 1 && LogProblems("{service_name=\"waffle-server\"} | severity_text=~\"Warn|Error\"").Count == 1, "bad log queries");
        }

        private static Task Structure(CancellationToken ct)
        {
            string observability = Path.Combine(Root(), "docker", "observability");
            string sources = File.ReadAllText(Path.Combine(observability, "grafana", "provisioning", "datasources", "waffle.yaml"));
            HashSet<string> uids = Regex.Matches(sources, @"^\s+uid: (\w+)", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToHashSet();
            CoreAssert.Equal("loki,prometheus,tempo", String.Join(",", uids.Order(StringComparer.Ordinal)), "data sources");
            CoreAssert.True(File.ReadAllText(Path.Combine(observability, "prometheus.yaml")).Replace("\r\n", "\n", StringComparison.Ordinal).Contains("job_name: waffle-server\n", StringComparison.Ordinal), "the job of the queries");
            List<JsonElement> dashboards = Dashboards();
            CoreAssert.Equal(dashboards.Count, dashboards.Select(d => Text(d, "uid")).Distinct().Count(), "unique uids");
            CoreAssert.Equal(dashboards.Count, dashboards.Select(d => Text(d, "title")).Distinct().Count(), "unique titles");
            CoreAssert.True(dashboards.Any(d => Text(d, "uid") == "waffle-overview"), "the home page of Grafana");
            foreach (JsonElement dashboard in dashboards)
            {
                string name = Text(dashboard, "uid");
                CoreAssert.True(Text(dashboard, "description").Length > 0, name + " has a description");
                List<JsonElement> panels = dashboard.GetProperty("panels").EnumerateArray().ToList();
                CoreAssert.Equal(panels.Count, panels.Select(p => p.GetProperty("id").GetInt32()).Distinct().Count(), name + ": panel ids");
                foreach (JsonElement panel in panels)
                {
                    CoreAssert.True(Text(panel, "title").Length > 0 && Text(panel, "description").Length > 0, name + ": a panel without title or description");
                    CoreAssert.True(uids.Contains(Text(panel, "datasource", "uid")), name + ", " + Text(panel, "title") + ": data source");
                    foreach (JsonElement target in panel.GetProperty("targets").EnumerateArray()) CoreAssert.True(Text(target, "datasource", "uid") == Text(panel, "datasource", "uid"), name + ", " + Text(panel, "title") + ": data source of a query");
                }
            }
            return Task.CompletedTask;
        }
    }
}
