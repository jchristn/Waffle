namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Modals;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Reporting;

    /// <summary>
    /// Actions the results screens share: open a report or one of its dimensions, compare, replay, export, and the
    /// score styles of tables.
    /// </summary>
    public static class ResultsActions
    {
        /// <summary>
        /// Scores at or above this are drawn green.
        /// </summary>
        public const double Strong = 0.9;

        /// <summary>
        /// Scores at or below this are drawn red.
        /// </summary>
        public const double Weak = 0.6;

        /// <summary>
        /// Load a report and show it, or one of its dimensions. Call on the UI thread.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <param name="summary">Report.</param>
        /// <param name="dimensionId">Dimension to open, or null for the report.</param>
        /// <param name="routeId">Route to open first, or null to show on the current route.</param>
        /// <returns>The load; the screen is shown through <see cref="WaffleTuiShell.Post"/>.</returns>
        /// <exception cref="ArgumentNullException">Shell or summary is null.</exception>
        public static Task OpenAsync(WaffleTuiShell shell, ReportSummary summary, string? dimensionId, string? routeId)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(summary);
            return OpenCoreAsync(shell, summary, dimensionId, routeId, CancellationToken.None);
        }

        /// <summary>
        /// Compare two reports and show the comparison. Call on the UI thread.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <param name="baseline">Baseline.</param>
        /// <param name="candidate">Candidate.</param>
        /// <returns>The comparison; the screen is shown through <see cref="WaffleTuiShell.Post"/>.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static Task CompareAsync(WaffleTuiShell shell, ReportSummary baseline, ReportSummary candidate)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(baseline);
            ArgumentNullException.ThrowIfNull(candidate);
            return CompareCoreAsync(shell, baseline, candidate, CancellationToken.None);
        }

        /// <summary>
        /// Re-grade a report's transcripts without calling the model, write the result to the results folder and add
        /// it to the index. Call on the UI thread.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <param name="summary">Report.</param>
        /// <returns>The replay.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static Task ReplayAsync(WaffleTuiShell shell, ReportSummary summary)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(summary);
            shell.Notify("Replaying " + summary.Describe() + "...", NotificationSeverity.Info);
            return ReplayCoreAsync(shell, summary, CancellationToken.None);
        }

        /// <summary>
        /// Write a report's Markdown next to its JSON. Call on the UI thread.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <param name="summary">Report.</param>
        /// <returns>The export.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static Task ExportMarkdownAsync(WaffleTuiShell shell, ReportSummary summary)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(summary);
            return ExportCoreAsync(shell, summary, CancellationToken.None);
        }

        /// <summary>
        /// The Markdown path of a report.
        /// </summary>
        /// <param name="summary">Report.</param>
        /// <returns>Path.</returns>
        public static string MarkdownPath(ReportSummary summary)
        {
            ArgumentNullException.ThrowIfNull(summary);
            return Path.ChangeExtension(summary.Path, ".md");
        }

        /// <summary>
        /// The cell style of a score: green when strong, red when weak, yellow between, dim when missing.
        /// </summary>
        /// <param name="score">Score.</param>
        /// <returns>Style.</returns>
        public static CellStyle ScoreStyle(double? score)
        {
            if (score == null) return CellStyle.Default.WithAttribute(CellAttributes.Dim, true);
            if (score.Value >= Strong) return CellStyle.Default.WithForeground(Color.FromPalette(2));
            if (score.Value <= Weak) return CellStyle.Default.WithForeground(Color.FromPalette(1));
            return CellStyle.Default.WithForeground(Color.FromPalette(3));
        }

        /// <summary>
        /// True when a report matches a filter: every word must appear in its model, served model, label, depth,
        /// selection, run id, date or weakest dimension (case ignored). An empty filter matches everything.
        /// </summary>
        /// <param name="summary">Report.</param>
        /// <param name="filter">Filter text.</param>
        /// <returns>True when it matches.</returns>
        public static bool Matches(ReportSummary summary, string? filter)
        {
            ArgumentNullException.ThrowIfNull(summary);
            if (String.IsNullOrWhiteSpace(filter)) return true;
            string hay = String.Join(" ", new[]
            {
                summary.Model, summary.ServedModel, summary.Label, summary.Depth, summary.Requested, summary.RunId,
                TuiText.Date(summary.StartedUtc), summary.Weakest, summary.Complete ? "complete" : "incomplete",
                summary.Seed.ToString(CultureInfo.InvariantCulture)
            });
            foreach (string word in filter.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (hay.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            return true;
        }

        /// <summary>
        /// A warning when reports were run with different seeds, depths or selections, or null when they match.
        /// </summary>
        /// <param name="reports">Reports.</param>
        /// <returns>Warning, or null.</returns>
        public static string? SettingsWarning(IEnumerable<ReportSummary> reports)
        {
            ArgumentNullException.ThrowIfNull(reports);
            List<ReportSummary> list = reports.ToList();
            if (list.Select(r => r.ComparableKey).Distinct(StringComparer.Ordinal).Count() < 2) return null;
            List<string> parts = new List<string>();
            List<string> seeds = list.Select(r => r.Seed.ToString(CultureInfo.InvariantCulture)).Distinct(StringComparer.Ordinal).ToList();
            List<string> depths = list.Select(r => r.Depth).Distinct(StringComparer.Ordinal).ToList();
            List<string> selections = list.Select(r => r.Requested).Distinct(StringComparer.Ordinal).ToList();
            if (seeds.Count > 1) parts.Add("seeds " + String.Join(", ", seeds));
            if (depths.Count > 1) parts.Add("depths " + String.Join(", ", depths));
            if (selections.Count > 1) parts.Add("selections " + String.Join(", ", selections));
            return "Settings differ (" + String.Join("; ", parts) + "): scores may not compare.";
        }

        private static async Task OpenCoreAsync(WaffleTuiShell shell, ReportSummary summary, string? dimensionId, string? routeId, CancellationToken token)
        {
            EvaluationReport? report = await shell.Reports.GetReportAsync(summary, token).ConfigureAwait(false);
            shell.Post(() =>
            {
                if (report == null)
                {
                    shell.Notify("Could not read " + summary.Path, NotificationSeverity.Error);
                    return;
                }
                if (routeId != null) shell.Navigate(routeId);
                DimensionResult? dimension = dimensionId == null ? null : report.Dimensions.FirstOrDefault(d => String.Equals(d.Id, dimensionId, StringComparison.Ordinal));
                if (dimension != null) shell.Show(new DimensionDetailScreen(shell, report, dimension));
                else shell.Show(new ReportScreen(shell, report, summary.Path));
            });
        }

        private static async Task CompareCoreAsync(WaffleTuiShell shell, ReportSummary baseline, ReportSummary candidate, CancellationToken token)
        {
            EvaluationReport? b = await shell.Reports.GetReportAsync(baseline, token).ConfigureAwait(false);
            EvaluationReport? c = await shell.Reports.GetReportAsync(candidate, token).ConfigureAwait(false);
            if (b == null || c == null)
            {
                string missing = b == null ? baseline.Path : candidate.Path;
                shell.Post(() => shell.Notify("Could not read " + missing, NotificationSeverity.Error));
                return;
            }
            try
            {
                ComparisonReport comparison = await shell.Context.Evaluator.CompareAsync(b, c, new ComparisonOptions { AllowPartial = true }, token).ConfigureAwait(false);
                shell.Post(() => shell.Show(new CompareScreen(shell, comparison)));
            }
            catch (WaffleException ex)
            {
                shell.Post(() => shell.Notify("Compare failed: " + ex.Message, NotificationSeverity.Error));
            }
        }

        private static async Task ReplayCoreAsync(WaffleTuiShell shell, ReportSummary summary, CancellationToken token)
        {
            EvaluationReport? source = await shell.Reports.GetReportAsync(summary, token).ConfigureAwait(false);
            if (source == null)
            {
                shell.Post(() => shell.Notify("Could not read " + summary.Path, NotificationSeverity.Error));
                return;
            }
            try
            {
                EvaluationReport replayed = await shell.Context.NewEvaluator().ReplayAsync(source, null, token).ConfigureAwait(false);
                string dir = shell.Context.ResultsDirectory;
                Directory.CreateDirectory(dir);
                string label = String.IsNullOrEmpty(summary.Label) ? "replay" : summary.Label + "-replay";
                string path = Path.Combine(dir, ReportFileNames.BaseName(replayed.StartedUtc, replayed.Subject.Model, label) + ".json");
                await JsonReportWriter.WriteFileAsync(replayed, path, token).ConfigureAwait(false);
                await File.WriteAllTextAsync(Path.ChangeExtension(path, ".md"), MarkdownReportWriter.Render(replayed), token).ConfigureAwait(false);
                shell.Post(() =>
                {
                    ReportSummary added = shell.Reports.Add(path, replayed);
                    shell.Notify("Replayed " + summary.Model + ": overall " + TuiText.Score(replayed.Overall.Score), NotificationSeverity.Success, "Open", () => _ = OpenAsync(shell, added, null, null));
                });
            }
            catch (WaffleException ex)
            {
                shell.Post(() => shell.Notify("Replay failed: " + ex.Message, NotificationSeverity.Error));
            }
            catch (IOException ex)
            {
                shell.Post(() => shell.Notify("Replay failed: " + ex.Message, NotificationSeverity.Error));
            }
            catch (UnauthorizedAccessException ex)
            {
                shell.Post(() => shell.Notify("Replay failed: " + ex.Message, NotificationSeverity.Error));
            }
        }

        private static async Task ExportCoreAsync(WaffleTuiShell shell, ReportSummary summary, CancellationToken token)
        {
            EvaluationReport? report = await shell.Reports.GetReportAsync(summary, token).ConfigureAwait(false);
            if (report == null)
            {
                shell.Post(() => shell.Notify("Could not read " + summary.Path, NotificationSeverity.Error));
                return;
            }
            string path = MarkdownPath(summary);
            try
            {
                await File.WriteAllTextAsync(path, MarkdownReportWriter.Render(report), token).ConfigureAwait(false);
                shell.Post(() => shell.Notify("Wrote " + path, NotificationSeverity.Success));
            }
            catch (IOException ex)
            {
                shell.Post(() => shell.Notify("Export failed: " + ex.Message, NotificationSeverity.Error));
            }
            catch (UnauthorizedAccessException ex)
            {
                shell.Post(() => shell.Notify("Export failed: " + ex.Message, NotificationSeverity.Error));
            }
        }
    }
}
