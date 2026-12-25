namespace Waffle.Reporting
{
    using System;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;

    /// <summary>
    /// Writes and reads JSON reports (schema waffle-report-1.1) with source-generated serialization: camelCase
    /// properties, enums as their names (for example "Graded", "Medium"), UTF-8 without a BOM. Thread safe
    /// (stateless).
    /// </summary>
    public static class JsonReportWriter
    {
        private static readonly UTF8Encoding _Utf8 = new UTF8Encoding(false);

        /// <summary>
        /// Serialize a report, indented.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <returns>JSON.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static string Serialize(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            return JsonSerializer.Serialize(report, ReportJsonContext.Default.EvaluationReport);
        }

        /// <summary>
        /// Parse a report.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>Report.</returns>
        /// <exception cref="ReportFormatException">Not a valid report.</exception>
        public static EvaluationReport Deserialize(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            if (String.IsNullOrWhiteSpace(json)) throw new ReportFormatException("The report is empty.");
            EvaluationReport? report;
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object)
                        throw new ReportFormatException("This is not a Waffle report: the JSON is not an object.");
                    JsonElement version;
                    JsonElement runId;
                    if (!doc.RootElement.TryGetProperty("schemaVersion", out version) || version.ValueKind != JsonValueKind.String)
                        throw new ReportFormatException("This is not a Waffle report: it has no schemaVersion.");
                    if (!doc.RootElement.TryGetProperty("runId", out runId) || runId.ValueKind != JsonValueKind.String || String.IsNullOrEmpty(runId.GetString()))
                        throw new ReportFormatException("This is not a Waffle report: it has no runId.");
                }
                report = JsonSerializer.Deserialize(json, ReportJsonContext.Default.EvaluationReport);
            }
            catch (JsonException ex)
            {
                throw new ReportFormatException("The report is not valid JSON for schema waffle-report-1.1: " + ex.Message, ex);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is WaffleConfigurationException)
            {
                // A property setter refused the value.
                throw new ReportFormatException("The report holds an invalid value: " + ex.Message, ex);
            }
            if (report == null) throw new ReportFormatException("The report is null.");
            if (String.IsNullOrEmpty(report.SchemaVersion) || !report.SchemaVersion.StartsWith("1.", StringComparison.Ordinal))
                throw new ReportFormatException("Unsupported report schema version '" + report.SchemaVersion + "'; expected 1.x.");
            if (report.StartedUtc.Kind != DateTimeKind.Utc) report.StartedUtc = DateTime.SpecifyKind(report.StartedUtc.ToUniversalTime(), DateTimeKind.Utc);
            return report;
        }

        /// <summary>
        /// Write a report file (UTF-8 without BOM), creating the folder.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="path">File path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task WriteFileAsync(EvaluationReport report, string path, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(path);
            string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(path, Serialize(report) + "\n", _Utf8, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Read a report file.
        /// </summary>
        /// <param name="path">File path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report.</returns>
        /// <exception cref="ReportFormatException">Missing or invalid file.</exception>
        public static async Task<EvaluationReport> ReadFileAsync(string path, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(path);
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) throw new ReportFormatException("Report file '" + path + "' does not exist.");
            string json = await File.ReadAllTextAsync(path, Encoding.UTF8, token).ConfigureAwait(false);
            return Deserialize(json);
        }
    }
}
