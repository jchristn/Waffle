namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// A model's scores over time: pick a model, see its overall score (and one dimension) per report as a line
    /// chart, and the table of its reports with the change from the report before.
    /// </summary>
    public class TrendsScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly ListView<string> _Models;
        private readonly KeyedWidget _ModelsKeyed;
        private readonly LineChart _Chart;
        private readonly LinesView _Info;
        private readonly DataTable<ReportSummary> _Table;
        private readonly KeyedWidget _TableKeyed;
        private readonly Dictionary<string, double?> _Deltas = new Dictionary<string, double?>(StringComparer.Ordinal);
        private List<string> _ModelList = new List<string>();
        private List<ReportSummary> _Reports = new List<ReportSummary>();
        private List<string> _Dimensions = new List<string>();
        private string? _Model;
        private int _Dimension = -1;
        private bool _Subscribed = false;
        private bool _Reloading = false;

        /// <inheritdoc />
        public string Title
        {
            get { return _Model == null ? "Trends" : "Trends: " + _Model; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The model shown, or null when there are no reports.
        /// </summary>
        public string? Model
        {
            get { return _Model; }
        }

        /// <summary>
        /// The dimension drawn with the overall score, or null.
        /// </summary>
        public string? Dimension
        {
            get { return _Dimension >= 0 && _Dimension < _Dimensions.Count ? _Dimensions[_Dimension] : null; }
        }

        /// <summary>
        /// The chart.
        /// </summary>
        public LineChart Chart
        {
            get { return _Chart; }
        }

        /// <summary>
        /// The model list.
        /// </summary>
        public ListView<string> Models
        {
            get { return _Models; }
        }

        /// <summary>
        /// The reports of the model, oldest first.
        /// </summary>
        public DataTable<ReportSummary> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// The last background action, for tests to await.
        /// </summary>
        public Task Pending { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create the screen.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <param name="model">Model to show first, or null for the model of the newest report.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public TrendsScreen(WaffleTuiShell shell, string? model)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Model = model;

            _Models = new ListView<string>(m => m);
            _Models.SelectionChanged += (s, e) =>
            {
                string? m = _Models.SelectedItem;
                if (!_Reloading && m != null && !String.Equals(m, _Model, StringComparison.Ordinal)) Load(m);
            };
            _Models.ItemActivated += i => FocusTable();
            _ModelsKeyed = new KeyedWidget(_Models)
                .On("d", "Dimension", NextDimension)
                .On("shift+d", "Previous dimension", PreviousDimension);

            _Chart = new LineChart(new double[0]) { Minimum = 0, Maximum = 1, ShowLegend = true, PrimaryName = "overall" };
            _Info = new LinesView();

            _Table = new DataTable<ReportSummary>()
                .Column(TuiColumns.Fixed<ReportSummary>("Date (UTC)", r => TuiText.Date(r.StartedUtc), false, 17))
                .Column(TuiColumns.Of<ReportSummary>("Label", r => r.Label, false, 2, 5))
                .Column(TuiColumns.Fixed<ReportSummary>("Depth", r => r.Depth, false, 9))
                .Column(Score("Overall", r => r.Overall))
                .Column(TuiColumns.Fixed<ReportSummary>("Change", r => TuiText.Delta(DeltaOf(r)), false, 8))
                .Column(Score("Dimension", r => DimensionScore(r)))
                .Column(TuiColumns.Of<ReportSummary>("Weakest", r => r.Weakest, false, 3, 10));
            _Table.EmptyText = "No reports for this model.";
            _Table.RowActivated += i => Open();
            _TableKeyed = new KeyedWidget(_Table)
                .On("d", "Dimension", NextDimension)
                .On("shift+d", "Previous dimension", PreviousDimension);

            FramedStack top = new FramedStack(SplitOrientation.Horizontal)
                .Add(Pad.Of(_ModelsKeyed), StackSize.Weighted(1, 14), "Models")
                .Add(Pad.Of(_Chart), StackSize.Weighted(3, 30), "Scores over time (oldest left)");
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(top), StackSize.Weighted(3, 6))
                .Add(Pad.Of(_Info), StackSize.Fixed(1))
                .Add(Pad.Of(_TableKeyed), StackSize.Weighted(2, 4), "Reports");
            Reload();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Reports.Changed += OnReportsChanged;
                _Subscribed = true;
            }
            Reload();
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            return false;
        }

        /// <inheritdoc />
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Up, Down", "Pick a model"),
                new KeyValuePair<string, string>("d, D", "Draw the next or previous dimension with the overall score"),
                new KeyValuePair<string, string>("Enter", "On a model: go to its reports; on a report: open it")
            };
        }

        /// <summary>
        /// Show a model.
        /// </summary>
        /// <param name="model">Model.</param>
        public void Load(string model)
        {
            ArgumentNullException.ThrowIfNull(model);
            string? previous = Dimension;
            _Model = model;
            _Reports = _Shell.Reports.ForModel(model);
            _Dimensions = _Reports.SelectMany(r => r.Dimensions.Select(d => d.Id)).Distinct(StringComparer.Ordinal).ToList();
            _Dimension = previous == null ? -1 : _Dimensions.IndexOf(previous);
            _Deltas.Clear();
            double? last = null;
            foreach (ReportSummary r in _Reports)
            {
                _Deltas[r.Path] = last != null && r.Overall != null ? r.Overall - last : null;
                if (r.Overall != null) last = r.Overall;
            }
            int index = _ModelList.IndexOf(model);
            if (index >= 0 && _Models.SelectedIndex != index) _Models.Select(index);
            Redraw();
            _Shell.UpdateHeader();
        }

        /// <summary>
        /// Draw the next dimension (after the last, none).
        /// </summary>
        public void NextDimension()
        {
            if (_Dimensions.Count < 1) return;
            _Dimension = _Dimension + 1 >= _Dimensions.Count ? -1 : _Dimension + 1;
            Redraw();
        }

        /// <summary>
        /// Draw the previous dimension.
        /// </summary>
        public void PreviousDimension()
        {
            if (_Dimensions.Count < 1) return;
            _Dimension = _Dimension < 0 ? _Dimensions.Count - 1 : _Dimension - 1;
            Redraw();
        }

        /// <summary>
        /// Focus the reports table.
        /// </summary>
        public void FocusTable()
        {
            _Root.Focus(Pad.Of(_TableKeyed));
        }

        private DataColumn<ReportSummary> Score(string name, Func<ReportSummary, double?> value)
        {
            DataColumn<ReportSummary> c = TuiColumns.Fixed<ReportSummary>(name, r => TuiText.Score(value(r)), false, 10);
            c.Alignment = CellAlignment.Right;
            c.CellStyle = r => ResultsActions.ScoreStyle(value(r));
            return c;
        }

        private double? DeltaOf(ReportSummary r)
        {
            double? d;
            return _Deltas.TryGetValue(r.Path, out d) ? d : null;
        }

        private double? DimensionScore(ReportSummary r)
        {
            string? id = Dimension;
            if (id == null) return null;
            DimensionSummary? d = r.Dimension(id);
            return d == null ? null : d.Score;
        }

        private void OnReportsChanged()
        {
            if (!ReferenceEquals(_Shell.Current, this))
            {
                _Shell.Reports.Changed -= OnReportsChanged;
                _Subscribed = false;
                return;
            }
            Reload();
        }

        private void Reload()
        {
            _ModelList = _Shell.Reports.Models();
            _Reloading = true;
            try
            {
                _Models.SetItems(_ModelList.Select(m => m).ToList());
            }
            finally
            {
                _Reloading = false;
            }
            string? model = _Model;
            if (model == null || !_ModelList.Contains(model))
                model = _Shell.Reports.Items.Count > 0 ? _Shell.Reports.Items[0].Model : null;
            if (model != null) Load(model);
            else
            {
                _Model = null;
                _Reports = new List<ReportSummary>();
                _Dimensions = new List<string>();
                _Dimension = -1;
                Redraw();
            }
        }

        private void Redraw()
        {
            string? dim = Dimension;
            List<double> values = _Reports.Where(r => r.Overall != null).Select(r => r.Overall!.Value).ToList();
            if (dim != null) values.AddRange(_Reports.Select(r => DimensionScore(r)).Where(v => v != null).Select(v => v!.Value));
            _Chart.Minimum = values.Count > 0 ? Math.Max(0, Math.Floor(values.Min() * 10) / 10 - 0.1) : 0;
            _Chart.Maximum = 1;
            _Chart.ClearSeries();
            _Chart.SetValues(_Reports.Select(r => r.Overall ?? 0.0).ToList());
            if (dim != null)
                _Chart.AddSeries(dim, _Reports.Select(r => DimensionScore(r) ?? 0.0).ToList(), Color.FromPalette(3));
            _Table.Bind(_Reports);
            if (_Reports.Count > 0) _Table.Select(_Reports.Count - 1);
            string info;
            if (_Model == null) info = "No reports yet. Run an evaluation (Ctrl+N) to see trends.";
            else
            {
                ReportSummary? first = _Reports.FirstOrDefault(r => r.Overall != null);
                ReportSummary? latest = _Reports.LastOrDefault(r => r.Overall != null);
                info = _Model + ": " + _Reports.Count.ToString(CultureInfo.InvariantCulture) + " report(s)";
                if (first != null && latest != null && !ReferenceEquals(first, latest))
                    info += ", overall " + TuiText.Score(first.Overall) + " to " + TuiText.Score(latest.Overall) + " (" + TuiText.Delta(latest.Overall - first.Overall) + ")";
                else if (latest != null) info += ", overall " + TuiText.Score(latest.Overall);
                info += dim == null ? ". Press d to add a dimension." : ". Dimension: " + dim + " (d for the next).";
                string? warning = ResultsActions.SettingsWarning(_Reports);
                if (warning != null) info += " " + warning;
            }
            _Info.SetText(new[] { info });
        }

        private void Open()
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r != null) Pending = ResultsActions.OpenAsync(_Shell, r, Dimension, null);
        }
    }
}
