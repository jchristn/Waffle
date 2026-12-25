namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Takes the texts out of a report that can quote a prompt or a reply, for runs that keep no content.
    /// </summary>
    public static class RunnerReportContent
    {
        private const string _Removed = "removed";

        /// <summary>
        /// Remove the content of a trial.
        /// </summary>
        /// <param name="trial">Trial. Not null; changed.</param>
        /// <exception cref="ArgumentNullException">Trial is null.</exception>
        public static void Remove(TrialResult trial)
        {
            ArgumentNullException.ThrowIfNull(trial);
            if (trial.Error != null) trial.Error = _Removed;
            foreach (CheckResult check in trial.Checks) check.Evidence = null;
        }

        /// <summary>
        /// Remove the content of all trials, and from the sentences of the report. Transcripts are not touched.
        /// </summary>
        /// <param name="report">Report. Not null; changed.</param>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static void Remove(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            foreach (TrialResult trial in report.Cases.SelectMany(c => c.Trials)) Remove(trial);
            foreach (ReportMessage message in report.Messages ?? new List<ReportMessage>())
            {
                string before = message.Text;
                if (!message.Parameters.Remove("error", out string? error) || error.Length < 1) continue;
                message.Text = before.Replace(error, _Removed, StringComparison.Ordinal);
                if (report.IncompleteReason == before) report.IncompleteReason = message.Text;
                for (int i = 0; i < report.Warnings.Count; i++) if (report.Warnings[i] == before) report.Warnings[i] = message.Text;
            }
        }
    }
}
