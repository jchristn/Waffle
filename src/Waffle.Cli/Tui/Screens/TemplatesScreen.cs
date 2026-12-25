namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Catalog;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// The templates route: a filtered tree of dimension and template, the selected template's details, and a
    /// preview of the case it generates for a seed and variant, with a self-test of its reference response.
    /// </summary>
    public class TemplatesScreen : ITuiScreen, IScreenKeys
    {
        /// <summary>
        /// The default preview seed.
        /// </summary>
        public const int DefaultSeed = 1234;

        private const int _MaxVariant = 99;

        private readonly WaffleTuiShell _Shell;
        private readonly string? _Dimension;
        private readonly FramedStack _Root;
        private readonly TextField _Filter;
        private readonly CatalogNode _TreeRoot;
        private readonly CatalogTreeView _Tree;
        private readonly KeyedWidget _TreeKeys;
        private readonly TextField _Seed;
        private readonly TextField _Variant;
        private readonly Form _Form;
        private readonly LinesView _Status;
        private readonly TabView _Tabs;
        private readonly MarkdownView _Detail;
        private readonly MarkdownView _Prompt;
        private readonly MarkdownView _Tools;
        private readonly MarkdownView _Checks;
        private readonly MarkdownView _Reference;
        private CatalogData? _Data;
        private CasePreview? _Preview;
        private int _Generation = 0;

        /// <summary>
        /// Screen title.
        /// </summary>
        public string Title
        {
            get { return _Dimension == null ? "Templates" : "Templates: " + _Dimension; }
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
        /// The last preview generation.
        /// </summary>
        public Task Generating { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The loaded catalog, or null while loading.
        /// </summary>
        public CatalogData? Data
        {
            get { return _Data; }
        }

        /// <summary>
        /// The last preview, or null.
        /// </summary>
        public CasePreview? Preview
        {
            get { return _Preview; }
        }

        /// <summary>
        /// The tree.
        /// </summary>
        public CatalogTreeView Tree
        {
            get { return _Tree; }
        }

        /// <summary>
        /// The detail and preview tabs.
        /// </summary>
        public TabView Tabs
        {
            get { return _Tabs; }
        }

        /// <summary>
        /// The filter field.
        /// </summary>
        public TextField Filter
        {
            get { return _Filter; }
        }

        /// <summary>
        /// The seed field.
        /// </summary>
        public TextField Seed
        {
            get { return _Seed; }
        }

        /// <summary>
        /// The variant field.
        /// </summary>
        public TextField Variant
        {
            get { return _Variant; }
        }

        /// <summary>
        /// The Markdown of the Template tab.
        /// </summary>
        public string DetailMarkdown
        {
            get { return _Detail.Markdown; }
        }

        /// <summary>
        /// The self-test line under the preview controls.
        /// </summary>
        public string StatusText
        {
            get { return _Status.PlainText(); }
        }

        /// <summary>
        /// Templates of every dimension.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        public TemplatesScreen(WaffleTuiShell shell) : this(shell, null)
        {
        }

        /// <summary>
        /// Templates of one dimension, or of every dimension when null.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="dimension">Dimension id, or null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public TemplatesScreen(WaffleTuiShell shell, string? dimension)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Dimension = String.IsNullOrWhiteSpace(dimension) ? null : dimension;

            _Filter = new TextField { UseLineEditingKeys = true, Placeholder = "type to filter templates" };
            _Filter.ValueChanged += (s, e) => Rebuild();
            _TreeRoot = new CatalogNode { Id = "", Label = _Dimension == null ? "All dimensions (loading)" : _Dimension + " (loading)" };
            _Tree = new CatalogTreeView(_TreeRoot);
            _Tree.SelectionChanged += OnSelected;
            _Tree.Activated += n => Generate();
            _TreeKeys = new KeyedWidget(_Tree)
                .On("e", "Edit", () => EditSelected())
                .On("n", "New", () => NewTemplate())
                .On("c", "Copy", () => CopySelected())
                .On("l", "Copy case", () => CopyCaseSelected())
                .On("delete", "Delete", () => DeleteSelected());

            _Seed = new TextField { Value = DefaultSeed.ToString(CultureInfo.InvariantCulture), UseLineEditingKeys = true };
            _Variant = new TextField { Value = "0", UseLineEditingKeys = true };
            _Form = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = false, ShowButtons = true, SubmitLabel = "Generate", WrapFocus = false };
            _Form.Add("Seed", _Seed, null);
            _Form.Add("Variant", _Variant, null);
            _Form.CancelLabel = "Reset";
            _Form.CancelRequested += (s, e) =>
            {
                _Seed.Value = DefaultSeed.ToString(CultureInfo.InvariantCulture);
                _Variant.Value = "0";
            };
            _Form.SubmitKey = KeyChord.Parse("ctrl+g");
            _Form.SubmitRequested += (s, e) => Generate();
            _Status = new LinesView();
            _Status.Lines = new List<StyledText> { Text.From("Select a template and press Enter, or Generate.").Dim() };

            _Detail = Markdown("Loading the suites.");
            _Prompt = Markdown("No preview yet.");
            _Tools = Markdown("No preview yet.");
            _Checks = Markdown("No preview yet.");
            _Reference = Markdown("No preview yet.");
            _Tabs = new TabView { StripFocusStop = true, ForwardKeys = true };
            _Tabs.Add("Info", _Detail);
            _Tabs.Add("Prompt", _Prompt);
            _Tabs.Add("Tools", _Tools);
            _Tabs.Add("Checks", _Checks);
            _Tabs.Add("Reference", _Reference);

            FramedStack left = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Filter), StackSize.Fixed(1), "Filter")
                .Add(Pad.Of(_TreeKeys), StackSize.Weighted(1, 4), "Templates");
            FramedStack right = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Form), StackSize.Fixed(Math.Max(3, _Form.ContentHeight)), "Case preview")
                .Add(Pad.Of(_Status), StackSize.Fixed(1), null)
                .Add(Pad.Of(_Tabs), StackSize.Weighted(1, 4), "Details");
            _Root = new FramedStack(SplitOrientation.Horizontal) { ShowFrames = false }
                .Add(Pad.Of(left), StackSize.Weighted(2, 18), null)
                .Add(Pad.Of(right), StackSize.Weighted(3, 34), null);
            left.Focus(Pad.Of(_TreeKeys));
            _Root.Focus(Pad.Of(left));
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
                else _Shell.Post(() => _Detail.Markdown = "The suites could not be loaded: " + CasePreview.Escape(t.Exception != null ? t.Exception.GetBaseException().Message : "canceled"));
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Clear the filter first; otherwise go back.
        /// </summary>
        /// <returns>True when handled.</returns>
        public bool OnBack()
        {
            if (_Filter.Value.Length > 0)
            {
                _Filter.Value = "";
                Rebuild();
                return true;
            }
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
                new KeyValuePair<string, string>("Up, Down", "Move in the tree"),
                new KeyValuePair<string, string>("Right, Left", "Expand or collapse a dimension"),
                new KeyValuePair<string, string>("Enter", "On a template: generate the case preview"),
                new KeyValuePair<string, string>("Ctrl+G", "Generate the preview (in the preview form)"),
                new KeyValuePair<string, string>("e", "Edit the template (a built-in one opens as a copy in your suite folder)"),
                new KeyValuePair<string, string>("n", "New template in the selected dimension"),
                new KeyValuePair<string, string>("c", "Copy the template into your suite folder"),
                new KeyValuePair<string, string>("l", "Copy the case of the seed and variant as a literal template"),
                new KeyValuePair<string, string>("Delete", "Delete a template of your suite folder"),
                new KeyValuePair<string, string>("Tab", "Filter, tree, preview form, detail tabs"),
                new KeyValuePair<string, string>("Esc", "Clear the filter, then back")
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
            string? selected = _Data != null ? _Tree.SelectedNode.Template?.Id : null;
            _Data = data;
            Rebuild();
            CatalogNode? first = _TreeRoot.Children.SelectMany(d => d.Children).FirstOrDefault();
            bool kept = selected != null && SelectTemplate(selected);
            if (!kept && _Dimension != null && first != null) Select(first);
            else if (!kept) _Detail.Markdown = Overview(data);
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// Select a template in the tree by id.
        /// </summary>
        /// <param name="templateId">Template id.</param>
        /// <returns>True when found.</returns>
        public bool SelectTemplate(string templateId)
        {
            CliGuard.NotNull(templateId, nameof(templateId));
            CatalogNode? node = _TreeRoot.Children.SelectMany(d => d.Children).FirstOrDefault(n => n.Id == templateId);
            if (node == null) return false;
            Select(node);
            return true;
        }

        /// <summary>
        /// Generate the preview of the selected template with the seed and variant fields.
        /// </summary>
        /// <returns>True when generation started.</returns>
        public bool Generate()
        {
            CatalogNode node = _Tree.SelectedNode;
            CatalogData? data = _Data;
            if (data == null || node.Template == null)
            {
                SetStatus(Text.From("Select a template first.").Yellow());
                return false;
            }
            int seed;
            if (!Int32.TryParse(_Seed.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seed))
            {
                SetStatus(Text.From("The seed must be a whole number.").Red());
                return false;
            }
            int variant;
            if (!Int32.TryParse(_Variant.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out variant) || variant < 0 || variant > _MaxVariant)
            {
                SetStatus(Text.From("The variant must be a whole number from 0 to " + _MaxVariant.ToString(CultureInfo.InvariantCulture) + ".").Red());
                return false;
            }
            CatalogTemplate template = node.Template;
            int generation = ++_Generation;
            SetStatus(Text.From("Generating " + template.Id + " (seed " + seed.ToString(CultureInfo.InvariantCulture) + ", variant " + variant.ToString(CultureInfo.InvariantCulture) + ") and playing its reference...").Dim());
            WaffleEvaluator evaluator = _Shell.Context.Evaluator;
            Generating = Task.Run(async () =>
            {
                CasePreview preview;
                try
                {
                    preview = await CasePreview.BuildAsync(evaluator, data, template, seed, variant, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception e) when (e is InvalidOperationException || e is ArgumentException || e is Waffle.Exceptions.WaffleException)
                {
                    preview = new CasePreview { TemplateId = template.Id, Seed = seed, Variant = variant, Error = e.Message };
                }
                _Shell.Post(() =>
                {
                    if (generation == _Generation) ShowPreview(preview);
                });
            });
            return true;
        }

        /// <summary>
        /// Show a preview (the UI thread).
        /// </summary>
        /// <param name="preview">Preview. Not null.</param>
        /// <exception cref="ArgumentNullException">Preview is null.</exception>
        public void ShowPreview(CasePreview preview)
        {
            ArgumentNullException.ThrowIfNull(preview);
            _Preview = preview;
            _Prompt.Markdown = preview.PromptMarkdown();
            _Tools.Markdown = preview.ToolsMarkdown();
            _Checks.Markdown = preview.ChecksMarkdown();
            _Reference.Markdown = preview.ReferenceMarkdown();
            foreach (MarkdownView v in new[] { _Prompt, _Tools, _Checks, _Reference }) v.ScrollToTop();
            string cases = preview.Cases.Count == 1 ? preview.Cases[0].CaseId : preview.Cases.Count.ToString(CultureInfo.InvariantCulture) + " cases";
            if (preview.Error != null) SetStatus(Text.From("Generation failed: " + TuiText.Plain(preview.Error)).Red());
            else if (preview.ReferencePasses) SetStatus(Text.From("Reference passes its checks").Green().Bold().Append(Text.From("   " + cases).Dim()));
            else SetStatus(Text.From("Reference fails its checks").Red().Bold().Append(Text.From("   " + cases + " (see the Reference tab)").Dim()));
            if (_Tabs.ActiveIndex == 0) _Tabs.Activate(1);
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// The Markdown of the template tab for a template.
        /// </summary>
        /// <param name="t">Template. Not null.</param>
        /// <returns>Markdown.</returns>
        /// <exception cref="ArgumentNullException">Template is null.</exception>
        public static string DescribeTemplate(CatalogTemplate t)
        {
            ArgumentNullException.ThrowIfNull(t);
            StringBuilder sb = new StringBuilder();
            sb.Append("# ").Append(CasePreview.Escape(t.Id)).Append("\n\n");
            sb.Append(CasePreview.Escape(String.IsNullOrEmpty(t.Template.Description) ? "(no description)" : t.Template.Description)).Append("\n\n");
            Row(sb, "Dimension", t.Dimension);
            Row(sb, "Sub-dimension", String.IsNullOrEmpty(t.Template.SubDimension) ? "-" : t.Template.SubDimension);
            Row(sb, "Kind", t.Template.Kind);
            Row(sb, "Graders", t.Graders);
            Row(sb, "Needs", t.Needs);
            List<string> tools = t.ToolNames();
            Row(sb, "Tools", tools.Count > 0 ? String.Join(", ", tools) : "none");
            Row(sb, "Harness", t.Template.Requires.Contains("tools") ? "yes: a harness or an API with tool calling" : "no");
            Row(sb, "Judge", t.UsesJudge ? "yes (rubric checks)" : "no");
            Row(sb, "Context size", t.ContextSize() ?? "default");
            Row(sb, "Suite", t.Suite.Id + " version " + t.Suite.Version.ToString(CultureInfo.InvariantCulture) + " (" + (t.IsEditable ? System.IO.Path.Combine(t.Source, t.Path) : "built-in") + ")");
            sb.Append('\n');
            List<string> parameters = t.ParameterLines();
            if (parameters.Count > 0)
            {
                sb.Append("## Parameters\n\n");
                foreach (string p in parameters) sb.Append("- ").Append(CasePreview.Escape(p)).Append('\n');
                sb.Append('\n');
            }
            List<string> options = t.OptionLines();
            if (options.Count > 0)
            {
                sb.Append("## Generator options and grid\n\n");
                foreach (string o in options) sb.Append("- ").Append(CasePreview.Escape(o)).Append('\n');
                sb.Append('\n');
            }
            sb.Append("Press Enter in the tree, or Generate, to preview the case for the seed and variant. ");
            sb.Append(t.IsEditable ? "Press e to edit it, c to copy it, Delete to delete it.\n" : "Built-in templates are read-only: press c (or e) to copy it into your suite folder and edit the copy, l to copy the case of the seed and variant as a literal template, n for a new template.\n");
            return sb.ToString();
        }

        private static void Row(StringBuilder sb, string name, string value)
        {
            sb.Append("- **").Append(name).Append(":** ").Append(CasePreview.Escape(value)).Append('\n');
        }

        private static MarkdownView Markdown(string text)
        {
            return new MarkdownView(text) { IsFocusStop = true, UseThemeStyles = true };
        }

        private string Overview(CatalogData data)
        {
            List<string> dims = data.DimensionIds();
            StringBuilder sb = new StringBuilder();
            sb.Append("# Templates\n\n").Append(data.Templates.Count.ToString(CultureInfo.InvariantCulture)).Append(" templates in ").Append(dims.Count.ToString(CultureInfo.InvariantCulture))
                .Append(" dimensions. Expand a dimension with Right, select a template, then press Enter to generate a case.\n\n");
            sb.Append("## Your templates\n\n");
            if (data.Folders.Count == 0)
            {
                sb.Append("No suite folder is set. Press n on a dimension to write a new template, or c to copy one; Waffle asks for a folder the first time. ")
                    .Append("Built-in templates are read-only.\n");
            }
            else
            {
                foreach (string folder in data.Folders)
                    sb.Append("- ").Append(CasePreview.Escape(folder)).Append(": ").Append(data.Templates.Count(t => t.Source == folder).ToString(CultureInfo.InvariantCulture)).Append(" templates\n");
                sb.Append("\nTemplates marked [folder] are yours: e edits, c copies, Delete removes. n starts a new template in the selected dimension.\n");
            }
            if (data.Errors.Count > 0)
            {
                sb.Append("\n## Problems in the suite folders\n\nRuns fail until these are fixed. Templates marked [error] have problems; open them with e.\n\n");
                foreach (string e in data.Errors.Take(20)) sb.Append("- ").Append(CasePreview.Escape(e)).Append('\n');
                if (data.Errors.Count > 20) sb.Append("- ... and ").Append((data.Errors.Count - 20).ToString(CultureInfo.InvariantCulture)).Append(" more\n");
            }
            return sb.ToString();
        }

        private void SetStatus(StyledText text)
        {
            _Status.Lines = new List<StyledText> { text };
            _Shell.App.RequestRender();
        }

        private void Select(CatalogNode node)
        {
            CatalogNode? parent = _TreeRoot.Children.FirstOrDefault(d => d.Children.Contains(node));
            if (parent != null) _Tree.Expand(parent);
            for (int guard = 0; guard < 1000 && !ReferenceEquals(_Tree.SelectedNode, node); guard++)
            {
                if (!_Tree.HandleKey(KeyEvent.Special(KeyCode.Down))) break;
                if (guard > 0 && ReferenceEquals(_Tree.SelectedNode, _TreeRoot)) break;
            }
            if (!ReferenceEquals(_Tree.SelectedNode, node))
            {
                _Tree.HandleKey(KeyEvent.Special(KeyCode.Home));
                for (int guard = 0; guard < 1000 && !ReferenceEquals(_Tree.SelectedNode, node); guard++) _Tree.HandleKey(KeyEvent.Special(KeyCode.Down));
            }
            OnSelected(_Tree.SelectedNode);
        }

        private void OnSelected(CatalogNode node)
        {
            if (_Data == null) return;
            if (node.Template != null) _Detail.Markdown = DescribeTemplate(node.Template);
            else if (node.IsDimension) _Detail.Markdown = DimensionsScreen.DescribeDimension(_Data, node.Dimension ?? "");
            else _Detail.Markdown = Overview(_Data);
            _Detail.ScrollToTop();
        }

        private void Rebuild()
        {
            CatalogData? data = _Data;
            if (data == null) return;
            string filter = _Filter.Value.Trim();
            _TreeRoot.Children.Clear();
            int count = 0;
            foreach (string dim in data.DimensionIds())
            {
                if (_Dimension != null && !String.Equals(dim, _Dimension, StringComparison.Ordinal)) continue;
                List<CatalogTemplate> templates = data.TemplatesOf(dim);
                bool dimMatches = filter.Length > 0 && dim.Contains(filter, StringComparison.OrdinalIgnoreCase);
                List<CatalogTemplate> shown = filter.Length == 0 || dimMatches ? templates : templates.Where(t => Matches(t, filter)).ToList();
                if (shown.Count == 0 && filter.Length > 0) continue;
                CatalogNode dn = new CatalogNode { Id = dim, Dimension = dim, Label = dim + " (" + shown.Count.ToString(CultureInfo.InvariantCulture) + ")" };
                foreach (CatalogTemplate t in shown)
                    dn.Children.Add(new CatalogNode { Id = t.Id, Dimension = dim, Template = t, Label = t.Id + (t.Template.Kind != "standard" ? " [" + t.Template.Kind + "]" : "") + Marker(data, t) });
                count += shown.Count;
                _TreeRoot.Children.Add(dn);
            }
            string scope = _Dimension == null ? "All dimensions" : _Dimension;
            _TreeRoot.Label = scope + " (" + count.ToString(CultureInfo.InvariantCulture) + (filter.Length > 0 ? " match \"" + filter + "\"" : " templates") + ")";
            _Tree.Refresh(filter.Length > 0 || _Dimension != null);
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// Edit the selected template; a built-in one opens as a copy in the suite folder.
        /// </summary>
        /// <returns>The task that opens the editor.</returns>
        public Task EditSelected()
        {
            CatalogTemplate? t = _Tree.SelectedNode.Template;
            if (_Data == null || t == null)
            {
                SetStatus(Text.From("Select a template to edit, or press n for a new one.").Yellow());
                return Task.CompletedTask;
            }
            return Background(TemplateEditing.EditAsync(_Shell, _Data, t));
        }

        /// <summary>
        /// Start a new template in the selected dimension (or the screen's dimension).
        /// </summary>
        /// <returns>The task that opens the editor.</returns>
        public Task NewTemplate()
        {
            string? dimension = _Tree.SelectedNode.Dimension ?? _Dimension;
            if (_Data == null || String.IsNullOrEmpty(dimension))
            {
                SetStatus(Text.From("Select a dimension or a template first; the new template goes into that dimension.").Yellow());
                return Task.CompletedTask;
            }
            return Background(TemplateEditing.NewAsync(_Shell, dimension));
        }

        /// <summary>
        /// Copy the selected template into the suite folder and open the copy.
        /// </summary>
        /// <returns>The task that opens the editor.</returns>
        public Task CopySelected()
        {
            CatalogTemplate? t = _Tree.SelectedNode.Template;
            if (_Data == null || t == null)
            {
                SetStatus(Text.From("Select a template to copy.").Yellow());
                return Task.CompletedTask;
            }
            return Background(TemplateEditing.CopyAsync(_Shell, _Data, t));
        }

        /// <summary>
        /// Copy the selected template's case for the preview seed and variant as a new literal template.
        /// </summary>
        /// <returns>The task that opens the editor.</returns>
        public Task CopyCaseSelected()
        {
            CatalogTemplate? t = _Tree.SelectedNode.Template;
            int seed;
            int variant;
            if (_Data == null || t == null)
            {
                SetStatus(Text.From("Select a template whose case to copy.").Yellow());
                return Task.CompletedTask;
            }
            if (!Int32.TryParse(_Seed.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seed)
                || !Int32.TryParse(_Variant.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out variant) || variant < 0 || variant > _MaxVariant)
            {
                SetStatus(Text.From("Set a whole-number seed and a variant from 0 to " + _MaxVariant.ToString(CultureInfo.InvariantCulture) + " first.").Red());
                return Task.CompletedTask;
            }
            return Background(TemplateEditing.CopyAsLiteralAsync(_Shell, _Data, t, seed, variant));
        }

        /// <summary>
        /// Delete the selected template of a suite folder, after asking.
        /// </summary>
        /// <returns>The task that deletes it.</returns>
        public Task DeleteSelected()
        {
            CatalogTemplate? t = _Tree.SelectedNode.Template;
            if (_Data == null || t == null)
            {
                SetStatus(Text.From("Select a template to delete.").Yellow());
                return Task.CompletedTask;
            }
            return Background(TemplateEditing.DeleteAsync(_Shell, t, () => OnShown()));
        }

        private Task Background(Task task)
        {
            return task.ContinueWith(t =>
            {
                if (t.IsFaulted && t.Exception != null)
                {
                    string message = t.Exception.GetBaseException().Message;
                    _Shell.Post(() => SetStatus(Text.From(TuiText.Plain(message)).Red()));
                }
            }, TaskScheduler.Default);
        }

        private static string Marker(CatalogData data, CatalogTemplate t)
        {
            if (!t.IsEditable) return "";
            string prefix = t.Source + ": " + t.Path + ": ";
            bool error = data.Errors.Any(e => e.StartsWith(prefix + "template '" + t.Id + "'", StringComparison.Ordinal) || (e.StartsWith(prefix, StringComparison.Ordinal) && !e.StartsWith(prefix + "template '", StringComparison.Ordinal)));
            return error ? " [folder] [error]" : " [folder]";
        }

        private static bool Matches(CatalogTemplate t, string filter)
        {
            return t.Id.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || t.Template.SubDimension.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || (t.Template.Description ?? "").Contains(filter, StringComparison.OrdinalIgnoreCase);
        }
    }
}
