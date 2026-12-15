namespace Waffle.Cli.Tui
{
    using System;
    using System.Linq;
    using Waffle.Cases;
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
        /// Run id.
        /// </summary>
        public string RunId { get; set; } = "";

        /// <summary>
        /// Model the server reported serving, when it differs from Model.
        /// </summary>
        public string ServedModel { get; set; } = "";

        /// <summary>
        /// Access: api, harness or command.
        /// </summary>
        public string Access { get; set; } = "";

        /// <summary>
        /// Generation seed.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Depth name derived from variants and trials: quick, standard, thorough or custom.
        /// </summary>
        public string Depth { get; set; } = "";

        /// <summary>
        /// What was requested, for example "quick" or "output,instructions".
        /// </summary>
        public string Requested { get; set; } = "";

        /// <summary>
        /// Overall interval, low end.
        /// </summary>
        public double? OverallLow { get; set; } = null;

        /// <summary>
        /// Overall interval, high end.
        /// </summary>
        public double? OverallHigh { get; set; } = null;

        /// <summary>
        /// Run duration.
        /// </summary>
        public TimeSpan Duration { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Per-dimension results, in report order.
        /// </summary>
        public System.Collections.Generic.List<DimensionSummary> Dimensions { get; set; } = new System.Collections.Generic.List<DimensionSummary>();

        /// <summary>
        /// Key of what makes two reports comparable: seed, depth and requested selection.
        /// </summary>
        public string ComparableKey
        {
            get { return Seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + Depth + "|" + Requested; }
        }

        /// <summary>
        /// A dimension's summary, or null when the report does not have it.
        /// </summary>
        /// <param name="id">Dimension id.</param>
        /// <returns>Summary or null.</returns>
        public DimensionSummary? Dimension(string id)
        {
            return Dimensions.FirstOrDefault(d => String.Equals(d.Id, id, StringComparison.Ordinal));
        }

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
            s.RunId = report.RunId;
            s.ServedModel = report.Subject.ServedModel ?? "";
            s.Access = report.Subject.Access;
            s.Seed = report.Settings.Seed;
            s.Depth = DepthName(report.Settings);
            s.Requested = report.Selection.Requested;
            s.OverallLow = report.Overall.Low;
            s.OverallHigh = report.Overall.High;
            s.Duration = TimeSpan.FromMilliseconds(Math.Max(0, report.DurationMs));
            s.Cases = report.Dimensions.Sum(d => d.Cases);
            foreach (DimensionResult d in report.Dimensions)
                s.Dimensions.Add(new DimensionSummary { Id = d.Id, Score = d.Score, Low = d.Low, High = d.High, Cases = d.Cases, Label = d.Confidence.Label });
            DimensionResult? weakest = report.Dimensions.Where(d => d.Score != null).OrderBy(d => d.Score!.Value).FirstOrDefault();
            if (weakest != null) s.Weakest = weakest.Id + " " + TuiText.Score(weakest.Score);
            return s;
        }

        /// <summary>
        /// Depth name for a report's settings: by case targets, or by variants and trials for a fixed-variant run.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <returns>quick, standard, thorough or custom.</returns>
        public static string DepthName(SettingsInfo settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            if (settings.MinCasesPerDimension != null)
                return CaseTargets.DepthName(settings.MinCasesPerDimension.Value, settings.MinCasesPerSubDimension ?? 0, settings.Trials) ?? "custom";
            return DepthName(settings.Variants, settings.Trials);
        }

        /// <summary>
        /// Depth name for a variants and trials pair.
        /// </summary>
        /// <param name="variants">Variants.</param>
        /// <param name="trials">Trials.</param>
        /// <returns>quick, standard, thorough or custom.</returns>
        public static string DepthName(int variants, int trials)
        {
            if (variants == 0) return "custom";
            if (variants == 1 && trials == 1) return "quick";
            if (variants == 3 && trials == 3) return "standard";
            if (variants == 5 && trials == 5) return "thorough";
            return "custom";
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
