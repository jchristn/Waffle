namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Provenance;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Fills the run record. Thread safe (stateless).
    /// </summary>
    public static class RunMapper
    {
        /// <summary>
        /// Label with which a host says what runs the evaluation, for example cli, server or the name of a runner.
        /// </summary>
        public const string ExecutorLabel = "waffle.executor";

        /// <summary>
        /// Fill in what the process can find out about itself and its computer. It starts no other process.
        /// </summary>
        /// <param name="run">Record. Not null.</param>
        /// <exception cref="ArgumentNullException">Run is null.</exception>
        public static void Environment(RunTelemetry run)
        {
            ArgumentNullException.ThrowIfNull(run);
            ProvenanceInfo p = EnvironmentCapture.Capture();
            ToolInfo tool = EnvironmentCapture.Tool();
            run.WaffleVersion = tool.Version;
            run.WaffleCommit = tool.Commit;
            run.Runtime = p.Runtime;
            run.Os = p.Os;
            run.Cpu = p.Cpu;
            run.ProcessorCount = System.Environment.ProcessorCount;
            run.MemoryBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            run.Container = System.Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true" || File.Exists("/.dockerenv") || File.Exists("/run/.containerenv");
            run.TimeZoneOffsetMinutes = (long)TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow).TotalMinutes;
            run.Gpu = Gpu();
            if (run.Gpu == null) run.SetMissing(TelemetryMissingEnum.NotAvailableOnPlatform, "gpu");
        }

        /// <summary>
        /// Fill in what is evaluated. Call it before the first phase, so that a trace that ends early still says so.
        /// </summary>
        /// <param name="run">Record. Not null.</param>
        /// <param name="subject">Subject. Not null.</param>
        /// <param name="judge">Judge, or null.</param>
        /// <exception cref="ArgumentNullException">Run or subject is null.</exception>
        public static void Subject(RunTelemetry run, SubjectInfo subject, ReportJudge? judge)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(subject);
            Uri? uri;
            run.Access = subject.Access.ToString().ToLowerInvariant();
            run.Provider = subject.Provider ?? subject.Harness;
            run.RequestedModel = subject.Model;
            run.EndpointHost = Uri.TryCreate(subject.Endpoint, UriKind.Absolute, out uri) ? uri.Authority : null;
            run.JudgeModel = judge?.Model;
            run.JudgeProvider = judge?.Provider;
            if (run.Provider == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "provider");
            if (run.EndpointHost == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "endpointHost");
            if (judge == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "judgeModel", "judgeProvider");
        }

        /// <summary>
        /// Fill in the resolved settings and the layer each one came from.
        /// </summary>
        /// <param name="run">Record. Not null.</param>
        /// <param name="profile">Name of the profile, or null.</param>
        /// <param name="settings">Resolved settings. Not null.</param>
        /// <exception cref="ArgumentNullException">Run or settings is null.</exception>
        public static void Settings(RunTelemetry run, string? profile, ResolvedSettings settings)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(settings);
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                object? v = d.Get(settings.Values);
                if (v == null) continue;
                values[d.Name] = v is List<int> list ? String.Join(", ", list) : v is IFormattable f ? f.ToString(null, System.Globalization.CultureInfo.InvariantCulture) : v.ToString() ?? "";
            }
            run.Profile = profile;
            if (profile == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "profile");
            run.Settings = values;
            run.SettingOrigins = settings.Origins.ToDictionary(o => o.Key, o => o.Value.ToString(), StringComparer.Ordinal);
        }

        /// <summary>
        /// Fill in what the finished report says about the run: subject, judge, suites, hash and result. The report must be
        /// final. Its endpoint is not used, because the report may already have had it removed.
        /// </summary>
        /// <param name="run">Record. Not null.</param>
        /// <param name="report">Report. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Report(RunTelemetry run, EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(run);
            ArgumentNullException.ThrowIfNull(report);
            run.ConfigurationHash = report.ConfigurationHash;
            run.Seed = report.Settings.Seed;
            run.SuiteVersions = report.Suites.ToDictionary(s => s.Id, s => s.Version.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);
            run.SuiteHashes = report.Suites.ToDictionary(s => s.Id, s => s.Sha256, StringComparer.Ordinal);
            run.CommandLine = report.Provenance.CommandLine;
            run.Access = report.Subject.Access;
            run.Provider = report.Subject.Provider ?? report.Subject.Harness;
            run.RequestedModel = report.Subject.Model;
            run.ServedModel = report.Subject.ServedModel;
            if (run.Provider == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "provider");
            run.JudgeModel = report.Judge?.Model;
            run.JudgeProvider = report.Judge?.Provider;
            run.Score = report.Overall.Score;
            run.Complete = report.Complete;
            run.IncompleteReason = report.IncompleteReason;
            if (report.Judge == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "judgeModel", "judgeProvider");
            if (report.Complete) run.SetMissing(TelemetryMissingEnum.NotApplicable, "incompleteReason");
            if (run.CommandLine == null) run.SetMissing(TelemetryMissingEnum.NotApplicable, "commandLine");
        }

        /// <summary>
        /// Fill in the labels of the host and what ran the evaluation: the label waffle.executor, or library.
        /// </summary>
        /// <param name="run">Record. Not null.</param>
        /// <param name="labels">Labels. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static void Labels(RunTelemetry run, IReadOnlyDictionary<string, string> labels)
        {
            ArgumentNullException.ThrowIfNull(run);
            Guard.NoNullValues(labels, nameof(labels));
            string? executor;
            run.Executor = labels.TryGetValue(ExecutorLabel, out executor) && !String.IsNullOrWhiteSpace(executor) ? executor : "library";
            run.Labels = labels.ToDictionary(l => l.Key, l => l.Value, StringComparer.Ordinal);
        }

        private static string? Gpu()
        {
            const string folder = "/proc/driver/nvidia/gpus";
            try
            {
                if (!Directory.Exists(folder)) return null;
                List<string> models = new List<string>();
                foreach (string dir in Directory.EnumerateDirectories(folder).OrderBy(d => d, StringComparer.Ordinal))
                {
                    string? line = File.ReadLines(Path.Combine(dir, "information")).FirstOrDefault(l => l.StartsWith("Model:", StringComparison.Ordinal));
                    if (line != null) models.Add(line.Substring(6).Trim());
                }
                return models.Count == 0 ? null : String.Join(", ", models);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
