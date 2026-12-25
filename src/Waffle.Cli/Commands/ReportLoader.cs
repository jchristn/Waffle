namespace Waffle.Cli.Commands
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// Reads report files for commands, turning missing files into usage errors. Thread safe (stateless).
    /// </summary>
    public static class ReportLoader
    {
        /// <summary>
        /// Read a report.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="path">Path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report.</returns>
        /// <exception cref="CliUsageException">Missing file.</exception>
        /// <exception cref="ReportFormatException">Invalid file.</exception>
        public static async Task<EvaluationReport> ReadAsync(CliEnvironment env, string? path, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            if (String.IsNullOrEmpty(path)) throw new CliUsageException("A report path is required.");
            string full = env.ResolvePath(path);
            if (!File.Exists(full)) throw new WaffleConfigurationException("Report not found: " + full);
            EvaluationReport report = await JsonReportWriter.ReadFileAsync(full, token).ConfigureAwait(false);
            EnsureReport(report, full);
            return report;
        }

        /// <summary>
        /// Throw when a parsed JSON document is not a Waffle report (no run id or no model).
        /// </summary>
        /// <param name="report">Parsed report.</param>
        /// <param name="source">File name for the message.</param>
        /// <exception cref="ReportFormatException">The document is not a Waffle report.</exception>
        public static void EnsureReport(EvaluationReport report, string source)
        {
            CliGuard.NotNull(source, nameof(source));
            ArgumentNullException.ThrowIfNull(report);
            if (String.IsNullOrWhiteSpace(report.RunId) || String.IsNullOrWhiteSpace(report.SchemaVersion) || String.IsNullOrWhiteSpace(report.Subject.Model))
                throw new ReportFormatException(source + " is not a Waffle report (it has no runId or subject model).");
        }
    }
}
