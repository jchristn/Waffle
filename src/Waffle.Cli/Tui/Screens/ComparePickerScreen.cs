namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Pick a baseline and a candidate from the report index, then show the comparison. Reports whose seed, depth
    /// and selection differ from the baseline are dimmed in the candidate list.
    /// </summary>
    public class ComparePickerScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly TextField _Filter;
        private readonly LinesView _Status;
        private readonly DataTable<ReportSummary> _Baselines;
        private readonly DataTable<ReportSummary> _Candidates;
        private readonly KeyedWidget _BaselineKeyed;
        private readonly KeyedWidget _CandidateKeyed;
        private List<ReportSummary> _Rows = new List<ReportSummary>();
        private ReportSummary? _Baseline;
        private ReportSummary? _Candidate;
        private bool _Subscribed = false;

        /// <inheritdoc />
        public string Title
        {
            get { return "Compare"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The chosen baseline, or null.
        /// </summary>
        public ReportSummary? Baseline
        {
            get { return _Baseline; }
        }

        /// <summary>
        /// The chosen candidate, or null.
        /// </summary>
        public ReportSummary? Candidate
        {
            get { return _Candidate; }
        }

        /// <summary>
        /// The baseline list.
        /// </summary>
        public DataTable<ReportSummary> Baselines
        {
            get { return _Baselines; }
        }

        /// <summary>
        /// The candidate list.
        /// </summary>
        public DataTable<ReportSummary> Candidates
        {
            get { return _Candidates; }
        }

        /// <summary>
        /// The filter box.
        /// </summary>
        public TextField Filter
        {
            get { return _Filter; }
        }

        /// <summary>
        /// The reports listed, after the filter.
        /// </summary>
        public IReadOnlyList<ReportSummary> Rows
        {
            get { return _Rows; }
        }

        /// <summary>
        /// The last comparison started, for tests to await.
        /// </summary>
        public Task Pending { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create the screen.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public ComparePickerScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Filter = new TextField { Placeholder = "Filter both lists by model, label, depth or seed" };
            _Filter.ValueChanged += (s, e) => Apply();
            _Filter.Submitted += (s, e) => FocusLists();
            _Status = new LinesView();

            _Baselines = Table(false);
            _Baselines.RowActivated += i => PickBaseline();
            _Candidates = Table(true);
            _Candidates.RowActivated += i => PickCandidate();
            _BaselineKeyed = new KeyedWidget(_Baselines)
                .On("/", "Filter", FocusFilter)
                .On("c", "Compare", CompareNow)
                .On("x", "Swap", Swap);
            _CandidateKeyed = new KeyedWidget(_Candidates)
                .On("/", "Filter", FocusFilter)
                .On("c", "Compare", CompareNow)
                .On("x", "Swap", Swap);

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Filter), StackSize.Fixed(1), "Filter (/)")
                .Add(Pad.Of(_BaselineKeyed), StackSize.Weighted(1, 3), "1. Baseline (Enter to pick)")
                .Add(Pad.Of(_CandidateKeyed), StackSize.Weighted(1, 3), "2. Candidate (Enter to pick and compare)")
                .Add(Pad.Of(_Status), StackSize.Fixed(1));
            Apply();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Reports.Changed += OnReportsChanged;
                _Subscribed = true;
            }
            Apply();
            _Root.Focus(Pad.Of(_Baseline == null ? _BaselineKeyed : _CandidateKeyed));
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            if (_Filter.IsFocused)
            {
                if (_Filter.Value.Length > 0) _Filter.Value = "";
                _Root.Focus(Pad.Of(_BaselineKeyed));
                return true;
            }
            if (_Candidate != null || _Baseline != null)
            {
                if (_Candidate != null) _Candidate = null;
                else _Baseline = null;
                Apply();
                _Root.Focus(Pad.Of(_Baseline == null ? _BaselineKeyed : _CandidateKeyed));
                return true;
            }
            return false;
        }

        /// <inheritdoc />
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Enter", "Pick the baseline, then the candidate (compares)"),
                new KeyValuePair<string, string>("c", "Compare the picked reports (or the selected rows)"),
                new KeyValuePair<string, string>("x", "Swap baseline and candidate"),
                new KeyValuePair<string, string>("/", "Filter both lists"),
                new KeyValuePair<string, string>("Esc", "Clear the last pick")
            };
        }

        /// <summary>
        /// Focus the filter box.
        /// </summary>
        public void FocusFilter()
        {
            _Root.Focus(Pad.Of(_Filter));
        }

        /// <summary>
        /// Focus the list that needs a pick next.
        /// </summary>
        public void FocusLists()
        {
            _Root.Focus(Pad.Of(_Baseline == null ? _BaselineKeyed : _CandidateKeyed));
        }

        /// <summary>
        /// Pick the selected baseline and move to the candidates.
        /// </summary>
        public void PickBaseline()
        {
            ReportSummary? r = _Baselines.SelectedRow;
            if (r == null) return;
            _Baseline = r;
            if (_Candidate != null && ReferenceEquals(_Candidate, r)) _Candidate = null;
            Apply();
            _Root.Focus(Pad.Of(_CandidateKeyed));
            int best = _Rows.FindIndex(x => !ReferenceEquals(x, r) && String.Equals(x.ComparableKey, r.ComparableKey, StringComparison.Ordinal));
            if (best >= 0) _Candidates.Select(best);
        }

        /// <summary>
        /// Pick the selected candidate and compare.
        /// </summary>
        public void PickCandidate()
        {
            ReportSummary? r = _Candidates.SelectedRow;
            if (r == null) return;
            _Candidate = r;
            Apply();
            CompareNow();
        }

        /// <summary>
        /// Swap baseline and candidate.
        /// </summary>
        public void Swap()
        {
            ReportSummary? b = _Baseline;
            _Baseline = _Candidate;
            _Candidate = b;
            Apply();
        }

        /// <summary>
        /// Compare the picks; a missing pick falls back to the selected row of its list.
        /// </summary>
        public void CompareNow()
        {
            ReportSummary? b = _Baseline ?? _Baselines.SelectedRow;
            ReportSummary? c = _Candidate ?? (_Baseline != null ? _Candidates.SelectedRow : null);
            if (b == null || c == null)
            {
                _Shell.Notify("Pick a baseline and a candidate first.", NotificationSeverity.Warning);
                return;
            }
            if (ReferenceEquals(b, c))
            {
                _Shell.Notify("The baseline and the candidate are the same report.", NotificationSeverity.Warning);
                return;
            }
            Pending = ResultsActions.CompareAsync(_Shell, b, c);
        }

        private DataTable<ReportSummary> Table(bool candidate)
        {
            DataColumn<ReportSummary> score = TuiColumns.Fixed<ReportSummary>("Overall", r => TuiText.Score(r.Overall), false, 8);
            score.Alignment = CellAlignment.Right;
            score.CellStyle = r => ResultsActions.ScoreStyle(r.Overall);
            DataTable<ReportSummary> t = new DataTable<ReportSummary>()
                .Column(TuiColumns.Fixed<ReportSummary>(" ", r => Mark(r), false, 3))
                .Column(TuiColumns.Fixed<ReportSummary>("Date (UTC)", r => TuiText.Date(r.StartedUtc), false, 17))
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, false, 3, 10))
                .Column(score)
                .Column(TuiColumns.Of<ReportSummary>("Label", r => r.Label, false, 2, 6))
                .Column(TuiColumns.Fixed<ReportSummary>("Depth", r => r.Depth, false, 9))
                .Column(TuiColumns.Fixed<ReportSummary>("Seed", r => r.Seed.ToString(CultureInfo.InvariantCulture), false, 7));
            t.EmptyText = "No reports. Run an evaluation (Ctrl+N) or open a report file (Ctrl+O).";
            if (candidate)
            {
                t.RowStyle = r => _Baseline != null && !String.Equals(r.ComparableKey, _Baseline.ComparableKey, StringComparison.Ordinal)
                    ? CellStyle.Default.WithAttribute(CellAttributes.Dim, true)
                    : null;
            }
            return t;
        }

        private string Mark(ReportSummary r)
        {
            if (_Baseline != null && ReferenceEquals(r, _Baseline)) return "B";
            if (_Candidate != null && ReferenceEquals(r, _Candidate)) return "C";
            return "";
        }

        private void OnReportsChanged()
        {
            if (!ReferenceEquals(_Shell.Current, this))
            {
                _Shell.Reports.Changed -= OnReportsChanged;
                _Subscribed = false;
                return;
            }
            if (_Baseline != null && !_Shell.Reports.Items.Contains(_Baseline)) _Baseline = null;
            if (_Candidate != null && !_Shell.Reports.Items.Contains(_Candidate)) _Candidate = null;
            Apply();
        }

        private void Apply()
        {
            _Rows = _Shell.Reports.Items.Where(r => ResultsActions.Matches(r, _Filter.Value)).ToList();
            Rebind(_Baselines);
            Rebind(_Candidates);
            string text = "Baseline " + (_Baseline == null ? "(pick one)" : Short(_Baseline))
                + "   Candidate " + (_Candidate == null ? (_Baseline == null ? "-" : "(pick one)") : Short(_Candidate));
            if (_Baseline != null && _Candidate != null && !String.Equals(_Baseline.ComparableKey, _Candidate.ComparableKey, StringComparison.Ordinal))
                text += "   Settings differ";
            _Status.SetText(new[] { text });
        }

        private static string Short(ReportSummary r)
        {
            return r.Model + " " + r.StartedUtc.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) + " (" + TuiText.Score(r.Overall) + ")";
        }

        private void Rebind(DataTable<ReportSummary> table)
        {
            ReportSummary? selected = table.SelectedRow;
            table.Bind(_Rows);
            if (selected != null)
            {
                int i = _Rows.IndexOf(selected);
                if (i >= 0) table.Select(i);
            }
        }
    }
}
