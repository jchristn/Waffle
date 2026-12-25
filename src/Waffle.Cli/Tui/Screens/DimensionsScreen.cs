namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Catalog;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// The dimensions route: the built-in dimensions with their sub-dimensions, templates, needs and judge use.
    /// Enter opens the dimension's templates.
    /// </summary>
    public class DimensionsScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly DataTable<DimensionRow> _Table;
        private readonly MarkdownView _Detail;
        private readonly List<DimensionRow> _Rows = new List<DimensionRow>();
        private CatalogData? _Data;

        /// <summary>
        /// Screen title.
        /// </summary>
        public string Title
        {
            get { return "Dimensions"; }
        }

        /// <summary>
        /// Root widget.
        /// </summary>
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The suites load, started by <see cref="OnShown"/>.
        /// </summary>
        public Task Loading { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The table.
        /// </summary>
        public DataTable<DimensionRow> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// The rows shown.
        /// </summary>
        public IReadOnlyList<DimensionRow> Rows
        {
            get { return _Rows; }
        }

        /// <summary>
        /// The Markdown of the detail pane.
        /// </summary>
        public string DetailMarkdown
        {
            get { return _Detail.Markdown; }
        }

        /// <summary>
        /// Build the screen; the suites load when it is shown.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public DimensionsScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Table = new DataTable<DimensionRow>()
                .Column(TuiColumns.Fixed<DimensionRow>("Dimension", r => r.Id, true, 14))
                .Column(TuiColumns.Of<DimensionRow>("Description", r => r.Description, false, 4, 16))
                .Column(TuiColumns.Fixed<DimensionRow>("Subs", r => r.SubDimensions.ToString(CultureInfo.InvariantCulture), true, 5))
                .Column(TuiColumns.Fixed<DimensionRow>("Tmpl", r => r.Templates.ToString(CultureInfo.InvariantCulture), true, 5))
                .Column(TuiColumns.Of<DimensionRow>("Needs", r => r.Needs, false, 2, 8))
                .Column(TuiColumns.Fixed<DimensionRow>("Judge", r => r.Judge ? "yes" : "", true, 6));
            _Table.EmptyText = "Loading the suites.";
            _Table.SelectionChanged += (s, e) => ShowDetail();
            _Table.RowActivated += i => OpenSelected();
            _Detail = new MarkdownView("Loading the suites.") { IsFocusStop = true, UseThemeStyles = true };
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Table), StackSize.Weighted(3, 8), "Dimensions (Enter opens templates)")
                .Add(Pad.Of(_Detail), StackSize.Weighted(2, 5), "Detail");
        }

        /// <summary>
        /// Start loading the suites the first time.
        /// </summary>
        public void OnShown()
        {
            if (!Loading.IsCompleted) return;
            if (_Data != null && _Data.IsCurrent(_Shell.Context)) return;
            Task<CatalogData> load = CatalogData.LoadAsync(_Shell.Context, CancellationToken.None);
            Loading = load.ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion) _Shell.Post(() => Apply(t.Result));
                else _Shell.Post(() =>
                {
                    _Table.EmptyText = "The suites could not be loaded.";
                    _Detail.Markdown = "The suites could not be loaded: " + CasePreview.Escape(t.Exception != null ? t.Exception.GetBaseException().Message : "canceled");
                });
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Not handled: Esc goes back.
        /// </summary>
        /// <returns>False.</returns>
        public bool OnBack()
        {
            return false;
        }

        /// <summary>
        /// Keys of this screen, for the help overlay.
        /// </summary>
        /// <returns>Key and description pairs.</returns>
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Up, Down", "Select a dimension"),
                new KeyValuePair<string, string>("Enter", "Open the dimension's templates"),
                new KeyValuePair<string, string>("Tab", "Move to the detail pane (Up, Down, PgUp, PgDn scroll)")
            };
        }

        /// <summary>
        /// Use a loaded catalog (the UI thread).
        /// </summary>
        /// <param name="data">Catalog. Not null.</param>
        /// <exception cref="ArgumentNullException">Data is null.</exception>
        public void Apply(CatalogData data)
        {
            ArgumentNullException.ThrowIfNull(data);
            _Data = data;
            _Rows.Clear();
            foreach (string id in data.DimensionIds())
            {
                Dimension? d = DimensionCatalog.Get(id);
                _Rows.Add(new DimensionRow
                {
                    Id = id,
                    Description = d != null ? d.Description : (data.TemplatesOf(id).Select(t => t.Suite.Description).FirstOrDefault(x => !String.IsNullOrEmpty(x)) ?? "(from a suite folder)"),
                    SubDimensions = data.SubDimensionsOf(id).Count,
                    Templates = data.TemplatesOf(id).Count,
                    Needs = data.NeedsOf(id),
                    Judge = data.UsesJudge(id)
                });
            }
            _Table.EmptyText = "No dimensions.";
            _Table.Bind(_Rows);
            ShowDetail();
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// Open the templates of the selected dimension.
        /// </summary>
        /// <returns>True when a screen was shown.</returns>
        public bool OpenSelected()
        {
            DimensionRow? row = _Table.SelectedRow;
            if (row == null) return false;
            _Shell.Show(new TemplatesScreen(_Shell, row.Id));
            return true;
        }

        /// <summary>
        /// The Markdown that describes one dimension: description, sub-dimensions and presets.
        /// </summary>
        /// <param name="data">Catalog. Not null.</param>
        /// <param name="id">Dimension id.</param>
        /// <returns>Markdown.</returns>
        /// <exception cref="ArgumentNullException">Data is null.</exception>
        public static string DescribeDimension(CatalogData data, string id)
        {
            CliGuard.NotNull(id, nameof(id));
            ArgumentNullException.ThrowIfNull(data);
            Dimension? d = DimensionCatalog.Get(id);
            StringBuilder sb = new StringBuilder();
            sb.Append("# ").Append(CasePreview.Escape(d != null ? d.Name : id)).Append(" (").Append(CasePreview.Escape(id)).Append(")\n\n");
            sb.Append(CasePreview.Escape(d != null ? d.Description : "A dimension from a suite folder.")).Append("\n\n");
            if (d != null && d.CalibrationScored) sb.Append("Scored by calibration: stated confidence against accuracy.\n\n");
            List<CatalogTemplate> templates = data.TemplatesOf(id);
            string? suite = templates.Select(t => t.Suite.Description).FirstOrDefault(x => !String.IsNullOrEmpty(x));
            if (suite != null) sb.Append(CasePreview.Escape(suite)).Append("\n\n");
            sb.Append("## Sub-dimensions\n\n");
            List<string> subs = data.SubDimensionsOf(id);
            if (subs.Count == 0) sb.Append("None.\n\n");
            foreach (string sub in subs)
            {
                List<CatalogTemplate> ts = templates.Where(t => t.Template.SubDimension == sub).ToList();
                sb.Append("- **").Append(CasePreview.Escape(sub)).Append("** (").Append(ts.Count.ToString(CultureInfo.InvariantCulture)).Append(ts.Count == 1 ? " template): " : " templates): ");
                sb.Append(CasePreview.Escape(String.Join(" ", ts.Select(t => t.Template.Description).Where(x => !String.IsNullOrEmpty(x))))).Append('\n');
            }
            sb.Append("\n## Presets\n\n");
            List<string> presets = DimensionCatalog.PresetNames.Where(p => (DimensionCatalog.GetPreset(p) ?? new List<string>()).Contains(id)).ToList();
            sb.Append(presets.Count > 0 ? "Included in: " + String.Join(", ", presets) : "Not in a preset; select it by name.").Append("\n\n");
            sb.Append("Needs: ").Append(CasePreview.Escape(data.NeedsOf(id))).Append(". Judge: ").Append(data.UsesJudge(id) ? "yes" : "no").Append(".\n");
            return sb.ToString();
        }

        private void ShowDetail()
        {
            CatalogData? data = _Data;
            DimensionRow? row = _Table.SelectedRow;
            if (data == null || row == null) return;
            _Detail.Markdown = DescribeDimension(data, row.Id);
            _Detail.ScrollToTop();
        }
    }
}
