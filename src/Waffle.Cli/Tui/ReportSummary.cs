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
        private string _Path = "";
        private string _Model = "";
        private string _Label = "";
        private double? _Overall = null;
        private string _Weakest = "";
        private string _RunId = "";
        private string _ServedModel = "";
        private string _Access = "";
        private string _Depth = "";
        private string _Requested = "";
        private double? _OverallLow = null;
        private double? _OverallHigh = null;
        private TimeSpan _Duration = TimeSpan.Zero;
        private int _Cases = 0;
        private System.Collections.Generic.List<DimensionSummary> _Dimensions = new System.Collections.Generic.List<DimensionSummary>();

        /// <summary>
        /// Report file path. Never null.
        /// Not null.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Model evaluated.
        /// Not null.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Run start, UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Run label, or empty.
        /// Not null.
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Overall score, or null.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? Overall
        {
            get { return _Overall; }
            set { _Overall = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Weakest dimension with its score, for example "instructions 0.61", or empty.
        /// Not null.
        /// </summary>
        public string Weakest
        {
            get { return _Weakest; }
            set { _Weakest = CliGuard.NotNull(value); }
        }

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
        /// Not null.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Model the server reported serving, when it differs from Model.
        /// Not null.
        /// </summary>
        public string ServedModel
        {
            get { return _ServedModel; }
            set { _ServedModel = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Access: api, harness or command.
        /// Not null.
        /// </summary>
        public string Access
        {
            get { return _Access; }
            set { _Access = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Generation seed.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Depth name derived from variants and trials: quick, standard, thorough or custom.
        /// Not null.
        /// </summary>
        public string Depth
        {
            get { return _Depth; }
            set { _Depth = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// What was requested, for example "quick" or "output,instructions".
        /// Not null.
        /// </summary>
        public string Requested
        {
            get { return _Requested; }
            set { _Requested = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Overall interval, low end.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? OverallLow
        {
            get { return _OverallLow; }
            set { _OverallLow = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Overall interval, high end.
        /// Clamped to 0 to 1; not a number counts as null.
        /// </summary>
        public double? OverallHigh
        {
            get { return _OverallHigh; }
            set { _OverallHigh = CliGuard.Fraction(value); }
        }

        /// <summary>
        /// Run duration.
        /// Values below 0 count as 0.
        /// </summary>
        public TimeSpan Duration
        {
            get { return _Duration; }
            set { _Duration = CliGuard.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded cases.
        /// Values below 0 count as 0.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = CliGuard.AtLeast(value, 0); }
        }

        /// <summary>
        /// Per-dimension results, in report order.
        /// Not null, and without null items.
        /// </summary>
        public System.Collections.Generic.List<DimensionSummary> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = CliGuard.NoNulls(value); }
        }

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
            CliGuard.NotNull(id, nameof(id));
            return Dimensions.FirstOrDefault(d => String.Equals(d.Id, id, StringComparison.Ordinal));
        }

        /// <summary>
        /// Build a summary from a report.
        /// </summary>
        /// <param name="path">File path.</param>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Summary.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        public static ReportSummary From(string? path, EvaluationReport report)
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
