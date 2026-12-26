namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Models: saved subjects and models discovered at endpoints, with their last overall score, when they were last
    /// evaluated and their connection status. Add, edit, delete, check a connection, discover the models at an
    /// endpoint, and evaluate the marked models (Space marks).
    /// </summary>
    public class ModelsScreen : ITuiScreen, IScreenKeys
    {
        private static readonly string[] _Providers = ApiProviderNames.All.ToArray();

        private readonly WaffleTuiShell _Shell;
        private readonly ModelCatalog _Catalog;
        private readonly DataTable<ModelChoice> _Table;
        private readonly KeyedWidget _Scope;
        private readonly LinesView _Detail = new LinesView();
        private readonly FramedStack _Root;

        /// <inheritdoc />
        public string Title
        {
            get { return "Models"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The models table.
        /// </summary>
        public DataTable<ModelChoice> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// The detail pane text.
        /// </summary>
        public string DetailText
        {
            get { return _Detail.PlainText(); }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public ModelsScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Catalog = ModelCatalog.For(shell);
            _Table = new DataTable<ModelChoice>
            {
                MultiSelect = true,
                KeySelector = c => c.Key,
                EmptyText = "No models yet. Press a to add one, or d to discover the models at an endpoint (for example a local Ollama)."
            };
            _Table.Column(new DataColumn<ModelChoice>("Name", c => c.Source == "saved" ? c.Name : "-") { Weight = 2, MinWidth = 8 })
                .Column(new DataColumn<ModelChoice>("Access", c => c.Spec.Access == "api" ? "api " + c.Spec.Provider : c.Spec.Access) { Width = 11 })
                .Column(new DataColumn<ModelChoice>("Endpoint", c => Where(c.Spec)) { Weight = 4, MinWidth = 8 })
                .Column(new DataColumn<ModelChoice>("Model", c => c.Spec.Model) { Weight = 3, MinWidth = 10 })
                .Column(new DataColumn<ModelChoice>("Overall", c => LastScore(c)) { Width = 8 })
                .Column(new DataColumn<ModelChoice>("Evaluated", c => LastDate(c)) { Width = 17 })
                .Column(new DataColumn<ModelChoice>("Connection", c => Connection(c)) { Width = 12 });
            _Table.SelectionChanged += (s, e) => UpdateDetail();
            _Table.MarkedChanged += (s, e) => UpdateDetail();
            _Table.RowActivated += i => Edit();
            _Scope = new KeyedWidget(_Table)
                .On("a", "Add", Add)
                .On("e", "Evaluate", Evaluate)
                .On("c", "Check", () => _ = CheckSelectedAsync(CancellationToken.None))
                .On("d", "Discover", () => _ = DiscoverPromptAsync())
                .On("delete", "Delete", () => _ = DeleteSelectedAsync());
            ButtonRow buttons = new ButtonRow();
            buttons.Add("Add", Add);
            buttons.Add("Edit", Edit);
            buttons.Add("Delete", () => _ = DeleteSelectedAsync());
            buttons.Add("Check", () => _ = CheckSelectedAsync(CancellationToken.None));
            buttons.Add("Discover", () => _ = DiscoverPromptAsync());
            buttons.Add("Evaluate", Evaluate);
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Scope), StackSize.Weighted(1, 6), "Models (Space marks, e evaluates the marked)")
                .Add(Pad.Of(_Detail), StackSize.Fixed(4), "Selected")
                .Add(Pad.Of(buttons), StackSize.Fixed(1), null);
            Refresh();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            Refresh();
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
                new KeyValuePair<string, string>("Space", "Mark a model"),
                new KeyValuePair<string, string>("e", "Evaluate the marked models (or the selected one) with one seed"),
                new KeyValuePair<string, string>("Enter", "Edit the selected model (saves a discovered one)"),
                new KeyValuePair<string, string>("a", "Add a model"),
                new KeyValuePair<string, string>("c", "Check the connection: one tiny request"),
                new KeyValuePair<string, string>("d", "Discover the models at an endpoint"),
                new KeyValuePair<string, string>("Delete", "Delete a saved model, or forget a discovered one")
            };
        }

        /// <summary>
        /// Rebuild the list from the profiles and the catalog. Call on the UI loop.
        /// </summary>
        public void Refresh()
        {
            ModelChoice? selected = _Table.SelectedRow;
            List<ModelChoice> rows;
            try
            {
                rows = _Catalog.Entries(_Shell.Context.Profiles);
            }
            catch (System.IO.InvalidDataException ex)
            {
                rows = _Catalog.Discovered.ToList();
                _Shell.Notify("Could not read the saved models: " + ex.Message, NotificationSeverity.Error);
            }
            _Table.Bind(rows);
            if (selected != null)
            {
                int index = rows.FindIndex(r => r.Key == selected.Key);
                if (index >= 0) _Table.Select(index);
            }
            UpdateDetail();
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// Models to evaluate: the marked ones, or the selected one when none is marked.
        /// </summary>
        /// <returns>Models.</returns>
        public List<ModelChoice> Targets()
        {
            List<ModelChoice> marked = _Table.MarkedRows.ToList();
            if (marked.Count > 0) return marked;
            ModelChoice? selected = _Table.SelectedRow;
            return selected == null ? new List<ModelChoice>() : new List<ModelChoice> { selected };
        }

        /// <summary>
        /// Open the wizard with the target models marked.
        /// </summary>
        public void Evaluate()
        {
            List<ModelChoice> targets = Targets();
            if (targets.Count == 0)
            {
                _Shell.Notify("Add or discover a model first.", NotificationSeverity.Info);
                return;
            }
            NewEvaluationWizardScreen wizard = NewEvaluationWizardScreen.ForModels(_Shell, targets.Select(t => t.Spec));
            _Shell.Navigate("new");
            _Shell.Replace(wizard);
        }

        /// <summary>
        /// Check the selected model's connection in the background.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task CheckSelectedAsync(CancellationToken token)
        {
            ModelChoice? choice = _Table.SelectedRow;
            if (choice == null || !_Catalog.BeginCheck(choice)) return;
            Refresh();
            SubjectSpec spec = choice.Spec.Clone();
            ConnectionCheck check = await Task.Run(() => ConnectionProbe.CheckAsync(_Shell.Context.BuildSubject, spec, token), token).ConfigureAwait(false);
            _Shell.Post(() =>
            {
                _Catalog.EndCheck(choice, check);
                _Shell.Notify(choice.Spec.Model + ": " + (check.Ok ? "connected in " + check.LatencyMs.ToString(CultureInfo.InvariantCulture) + " ms" : "check failed: " + check.Error),
                    check.Ok ? NotificationSeverity.Success : NotificationSeverity.Error);
                Refresh();
            });
        }

        /// <summary>
        /// List the models served at an endpoint and add them to the catalog. Runs the request off the UI loop.
        /// </summary>
        /// <param name="endpoint">Provider, endpoint and key variable. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>How many models the endpoint listed, or -1 when discovery failed.</returns>
        /// <exception cref="ArgumentNullException">Endpoint is null.</exception>
        public async Task<int> DiscoverAsync(SubjectSpec endpoint, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            SubjectSpec spec = endpoint.Clone();
            spec.Access = "api";
            Func<string, string?> env = _Shell.Context.Options.Env.GetEnvironmentVariable;
            _Shell.Post(() => _Shell.Notify("Listing models at " + (spec.Endpoint ?? spec.Provider + " default endpoint") + "...", NotificationSeverity.Info));
            List<string> ids;
            try
            {
                ids = await Task.Run(() => ModelDiscovery.ListAsync(spec, env, token), token).ConfigureAwait(false);
            }
            catch (WaffleException ex)
            {
                string message = "Discovery failed: " + ex.Message;
                _Shell.Post(() => _Shell.Notify(message, NotificationSeverity.Error));
                return -1;
            }
            catch (OperationCanceledException)
            {
                return -1;
            }
            _Shell.Post(() =>
            {
                int added = _Catalog.AddDiscovered(spec, ids);
                _Shell.Notify("Found " + ids.Count.ToString(CultureInfo.InvariantCulture) + " models (" + added.ToString(CultureInfo.InvariantCulture) + " new).", NotificationSeverity.Success);
                Refresh();
            });
            return ids.Count;
        }

        private async Task DiscoverPromptAsync()
        {
            ModelChoice? selected = _Table.SelectedRow;
            string initial = selected != null && selected.Spec.Access == "api" && !String.IsNullOrWhiteSpace(selected.Spec.Endpoint) ? selected.Spec.Endpoint! : "http://127.0.0.1:11434/v1";
            string? endpoint = await _Shell.PromptAsync("Endpoint to list models at", initial).ConfigureAwait(false);
            if (String.IsNullOrWhiteSpace(endpoint)) return;
            int provider = await _Shell.SelectAsync("Provider at " + endpoint.Trim(), _Providers).ConfigureAwait(false);
            if (provider < 0) return;
            string? keyEnv = await _Shell.PromptAsync("Key variable name (empty for none)", selected?.Spec.ApiKeyEnv ?? "").ConfigureAwait(false);
            if (keyEnv == null) return;
            SubjectSpec spec = new SubjectSpec
            {
                Access = "api",
                Provider = _Providers[provider],
                Endpoint = endpoint.Trim(),
                ApiKeyEnv = String.IsNullOrWhiteSpace(keyEnv) ? null : keyEnv.Trim()
            };
            await DiscoverAsync(spec, CancellationToken.None).ConfigureAwait(false);
        }

        private void Add()
        {
            ModelEditScreen editor = new ModelEditScreen(_Shell, null, null);
            _Shell.Show(editor);
        }

        private void Edit()
        {
            ModelChoice? choice = _Table.SelectedRow;
            if (choice == null) return;
            ModelEditScreen editor = new ModelEditScreen(_Shell, choice.Source == "saved" ? choice.Name : null, choice.Spec);
            if (choice.Source != "saved") editor.Saved += n => _Catalog.RemoveDiscovered(choice);
            _Shell.Show(editor);
        }

        private async Task DeleteSelectedAsync()
        {
            ModelChoice? choice = _Table.SelectedRow;
            if (choice == null) return;
            if (choice.Source != "saved")
            {
                _Shell.Post(() =>
                {
                    _Catalog.RemoveDiscovered(choice);
                    Refresh();
                });
                return;
            }
            bool ok = await _Shell.ConfirmAsync("Delete the saved model " + choice.Name + "? Its reports stay.", "Delete", "Keep").ConfigureAwait(false);
            if (!ok) return;
            _Shell.Post(() =>
            {
                try
                {
                    _Shell.Context.Profiles.Delete(choice.Name);
                    _Shell.Notify("Deleted " + choice.Name + ".", NotificationSeverity.Info);
                }
                catch (System.IO.IOException ex)
                {
                    _Shell.Notify("Could not delete: " + ex.Message, NotificationSeverity.Error);
                }
                Refresh();
            });
        }

        private void UpdateDetail()
        {
            ModelChoice? c = _Table.SelectedRow;
            List<string> lines = new List<string>();
            if (c == null)
            {
                lines.Add("Saved models live in the profiles file; discovered ones last for this session.");
                lines.Add("Keys: a add, Enter edit, c check, d discover, Space mark, e evaluate, Delete delete.");
            }
            else
            {
                lines.Add(c.Describe() + (String.IsNullOrWhiteSpace(c.Spec.ApiKeyEnv) ? "" : ", key from env:" + c.Spec.ApiKeyEnv));
                ConnectionCheck? check = _Catalog.CheckOf(c);
                if (_Catalog.IsChecking(c)) lines.Add("Checking the connection...");
                else if (check == null) lines.Add("Connection not checked. Press c to send one tiny request.");
                else
                {
                    lines.Add(check.Ok
                        ? "Connection ok in " + check.LatencyMs.ToString(CultureInfo.InvariantCulture) + " ms, served model " + (check.ServedModel ?? "not reported") + ", tools: " + check.Tools
                        : "Connection failed: " + check.Error);
                }
                List<ReportSummary> reports = _Shell.Reports.ForModel(c.Spec.Model);
                lines.Add(reports.Count == 0 ? "Not evaluated yet." : reports.Count.ToString(CultureInfo.InvariantCulture) + " reports; latest: " + reports[reports.Count - 1].Describe());
            }
            int marked = _Table.MarkedCount;
            if (marked > 0) lines.Add(marked.ToString(CultureInfo.InvariantCulture) + " marked: e evaluates them together with one seed.");
            _Detail.SetText(lines);
        }

        private string LastScore(ModelChoice c)
        {
            List<ReportSummary> reports = _Shell.Reports.ForModel(c.Spec.Model);
            return reports.Count == 0 ? "-" : TuiText.Score(reports[reports.Count - 1].Overall);
        }

        private string LastDate(ModelChoice c)
        {
            List<ReportSummary> reports = _Shell.Reports.ForModel(c.Spec.Model);
            return reports.Count == 0 ? "never" : TuiText.Date(reports[reports.Count - 1].StartedUtc);
        }

        private string Connection(ModelChoice c)
        {
            if (_Catalog.IsChecking(c)) return "checking...";
            ConnectionCheck? check = _Catalog.CheckOf(c);
            return check == null ? "not checked" : check.Short();
        }

        private static string Where(SubjectSpec spec)
        {
            if (spec.Access == "harness") return "harness " + (spec.Harness ?? "");
            if (spec.Access == "command") return spec.Command ?? "";
            return String.IsNullOrWhiteSpace(spec.Endpoint) ? "provider default" : spec.Endpoint!;
        }
    }
}
