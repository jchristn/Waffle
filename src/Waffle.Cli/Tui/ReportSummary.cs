namespace Waffle.Cli.Tui
{
    using System;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// One row of the recent reports list on the Home screen.
    /// </summary>
    public class ReportSummary
    {
        /// <summary>
        /// Report file path. Never null.
        /// </summary>
        public string Path { get; set; } = "";

        /// <summary>
        /// Model evaluated.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Run start, UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Run label, or empty.
        /// </summary>
        public string Label { get; set; } = "";

        /// <summary>
        /// Overall score, or null.
        /// </summary>
        public double? Overall { get; set; } = null;

        /// <summary>
        /// Weakest dimension with its score, for example "instructions 0.61", or empty.
        /// </summary>
        public string Weakest { get; set; } = "";

        /// <summary>
        /// False when the run was incomplete.
        /// </summary>
        public bool Complete { get; set; } = true;

        /// <summary>
        /// The loaded report, kept so opening it needs no second read. May be null.
        /// </summary>
        public EvaluationReport? Report { get; set; } = null;

        /// <summary>
        /// Build a summary from a report.
        /// </summary>
        /// <param name="path">File path.</param>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Summary.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static ReportSummary From(string path, EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            ReportSummary s = new ReportSummary();
            s.Path = path ?? "";
            s.Model = report.Subject.Model;
            s.StartedUtc = report.StartedUtc;
            s.Label = report.Settings.Label ?? "";
            s.Overall = report.Overall.Score;
            s.Complete = report.Complete;
            s.Report = report;
            DimensionResult? weakest = report.Dimensions.Where(d => d.Score != null).OrderBy(d => d.Score!.Value).FirstOrDefault();
            if (weakest != null) s.Weakest = weakest.Id + " " + TuiText.Score(weakest.Score);
            return s;
        }

        /// <summary>
        /// One-line description for selection dialogs.
        /// </summary>
        /// <returns>Text.</returns>
        public string Describe()
        {
            string label = String.IsNullOrEmpty(Label) ? "" : " (" + Label + ")";
            return TuiText.Score(Overall) + "  " + Model + label + "  " + TuiText.Date(StartedUtc);
        }
    }
}
