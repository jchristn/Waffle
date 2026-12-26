namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// Finds and reads reports in the results folder for the Home screen. Files that are not reports are skipped.
    /// Thread safe (stateless).
    /// </summary>
    public static class ReportLibrary
    {
        /// <summary>
        /// Read the most recent reports in a folder, newest first.
        /// </summary>
        /// <param name="directory">Results folder. A missing folder yields an empty list.</param>
        /// <param name="max">Maximum reports to read, at least 1.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="unreadable">Receives the path of each JSON file that is no report or cannot be read, and of the folder when it
        /// cannot be listed. Null when nobody asks.</param>
        /// <returns>Summaries.</returns>
        public static async Task<List<ReportSummary>> LoadAsync(string? directory, int max, CancellationToken token, List<string>? unreadable = null)
        {
            List<ReportSummary> ret = new List<ReportSummary>();
            if (String.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return ret;
            if (max < 1) max = 1;
            List<FileInfo> files;
            try
            {
                files = new DirectoryInfo(directory).GetFiles("*.json")
                    .Where(f => !f.Name.EndsWith(".compare.json", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();
            }
            catch (IOException)
            {
                unreadable?.Add(directory);
                return ret;
            }
            catch (UnauthorizedAccessException)
            {
                unreadable?.Add(directory);
                return ret;
            }

            foreach (FileInfo file in files)
            {
                token.ThrowIfCancellationRequested();
                if (ret.Count >= max) break;
                EvaluationReport? report = await TryReadAsync(file.FullName, token).ConfigureAwait(false);
                if (report != null) ret.Add(ReportSummary.From(file.FullName, report));
                else if (File.Exists(file.FullName)) unreadable?.Add(file.FullName);
            }
            return ret.OrderByDescending(r => r.StartedUtc).ToList();
        }

        /// <summary>
        /// Read one report, returning null when the file is missing or not a report.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report or null.</returns>
        public static async Task<EvaluationReport?> TryReadAsync(string path, CancellationToken token)
        {
            CliGuard.NotNull(path, nameof(path));
            try
            {
                EvaluationReport report = await JsonReportWriter.ReadFileAsync(path, token).ConfigureAwait(false);
                return String.IsNullOrWhiteSpace(report.RunId) ? null : report;
            }
            catch (ReportFormatException)
            {
                return null;
            }
            catch (JsonException)
            {
                return null;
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
