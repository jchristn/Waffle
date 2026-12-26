namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Hosting;
    using TUIKit.Input;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Theming;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// The TUI's application shell: header, menu bar, navigation sidebar, the screen on display and the status bar.
    /// Top-level places are routes (opened from the sidebar, the Go menu or their keys); details opened from a route
    /// stack on top of it until Esc. One command list feeds the menus, the command palette (Ctrl+K), the key help
    /// (F1 or ?) and the key bindings. Owns the run queue and the report index.
    /// </summary>
    public class WaffleTuiShell
    {
        /// <summary>
        /// Region of the header row.
        /// </summary>
        public static string HeaderRegion
        {
            get { return "header"; }
        }

        /// <summary>
        /// Region of the menu bar row.
        /// </summary>
        public static string MenuRegion
        {
            get { return "menu"; }
        }

        /// <summary>
        /// Region of the sidebar.
        /// </summary>
        public static string SidebarRegion
        {
            get { return "sidebar"; }
        }

        /// <summary>
        /// Region of the screen on display.
        /// </summary>
        public static string BodyRegion
        {
            get { return "body"; }
        }

        /// <summary>
        /// Region of the status bar.
        /// </summary>
        public static string StatusRegion
        {
            get { return "status"; }
        }

        /// <summary>
        /// Width of the sidebar.
        /// </summary>
        public static int SidebarWidth
        {
            get { return 24; }
        }

        /// <summary>
        /// Menus in display order.
        /// </summary>
        public static IReadOnlyList<string> MenuTitles { get; } = new List<string> { "File", "Evaluate", "Results", "Catalog", "View", "Help" };

        private readonly Dictionary<string, List<ITuiScreen>> _Stacks = new Dictionary<string, List<ITuiScreen>>(StringComparer.Ordinal);
        private readonly List<ShellRoute> _Routes = new List<ShellRoute>();
        private readonly List<ShellCommand> _Commands = new List<ShellCommand>();
        private readonly HeaderBar _Header = new HeaderBar();
        private readonly MenuBarView _MenuBar = new MenuBarView();
        private readonly SidebarView _Sidebar = new SidebarView();
        private readonly FramedStack _SidebarFrame;
        private readonly StatusBar _Status = new StatusBar();
        private string _RouteId = "";
        private bool _SidebarVisible = true;
        private bool _MenuOpen = false;

        /// <summary>
        /// The TUIKit application.
        /// </summary>
        public TuiApplication App { get; }

        /// <summary>
        /// Ends the TUI, with its questions and its wait for partial reports.
        /// </summary>
        public Shell.QuitControl Quit { get; }

        /// <summary>
        /// Shared state and services.
        /// </summary>
        public TuiContext Context { get; }

        /// <summary>
        /// The run queue.
        /// </summary>
        public RunManager Runs { get; }

        /// <summary>
        /// The report index of the results folder.
        /// </summary>
        public ReportIndex Reports { get; }

        /// <summary>
        /// Models discovered at endpoints and connection checks, kept for the session.
        /// </summary>
        public ModelCatalog Models { get; } = new ModelCatalog();

        /// <summary>
        /// The screen on display, or null before the first route opens.
        /// </summary>
        public ITuiScreen? Current
        {
            get
            {
                List<ITuiScreen>? stack = CurrentStack;
                return stack != null && stack.Count > 0 ? stack[stack.Count - 1] : null;
            }
        }

        /// <summary>
        /// Screens stacked in the current route, root included.
        /// </summary>
        public int Depth
        {
            get
            {
                List<ITuiScreen>? stack = CurrentStack;
                return stack == null ? 0 : stack.Count;
            }
        }

        /// <summary>
        /// Id of the route on display.
        /// </summary>
        public string CurrentRouteId
        {
            get { return _RouteId; }
        }

        /// <summary>
        /// Routes in sidebar order.
        /// </summary>
        public IReadOnlyList<ShellRoute> Routes
        {
            get { return _Routes; }
        }

        /// <summary>
        /// Every command.
        /// </summary>
        public IReadOnlyList<ShellCommand> Commands
        {
            get { return _Commands; }
        }

        /// <summary>
        /// The sidebar widget.
        /// </summary>
        public SidebarView Sidebar
        {
            get { return _Sidebar; }
        }

        /// <summary>
        /// The header widget.
        /// </summary>
        public HeaderBar Header
        {
            get { return _Header; }
        }

        /// <summary>
        /// True while the sidebar is shown.
        /// </summary>
        public bool SidebarVisible
        {
            get { return _SidebarVisible; }
        }

        /// <summary>
        /// True while a menu dropdown is open.
        /// </summary>
        public bool MenuOpen
        {
            get { return _MenuOpen; }
        }

        /// <summary>
        /// Create the shell. Add routes and commands, then call Navigate.
        /// </summary>
        /// <param name="app">Application.</param>
        /// <param name="context">Context.</param>
        public WaffleTuiShell(TuiApplication app, TuiContext context)
            : this(app, context, true)
        {
        }

        /// <summary>
        /// Create the shell, choosing whether the sidebar starts visible (hide it on narrow terminals).
        /// </summary>
        /// <param name="app">Application.</param>
        /// <param name="context">Context.</param>
        /// <param name="sidebarVisible">Show the sidebar.</param>
        public WaffleTuiShell(TuiApplication app, TuiContext context, bool sidebarVisible)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(context);
            App = app;
            Context = context;
            Runs = new RunManager(Post, context.BuildSubject, context.NewEvaluator, () => context.ResultsDirectory, context.Options.Env);
            Runs.Concurrency = context.Settings.RunConcurrency;
            Reports = new ReportIndex(Post, () => context.ResultsDirectory);
            Runs.Changed += r => UpdateHeader();
            Runs.Finished += OnRunFinished;
            Quit = new Shell.QuitControl(this);
            // Without this TUIKit ends the program on Ctrl+C, whatever runs.
            App.CtrlCPolicy = TUIKit.Input.CtrlCPolicy.InterruptFocusedPane;
            App.Interrupted += Quit.Interrupt;

            _SidebarVisible = sidebarVisible;
            _SidebarFrame = new FramedStack(SplitOrientation.Vertical).Add(Pad.Of(_Sidebar), StackSize.Weighted(1, 1), "Waffle");
            _Header.Version = TuiText.Version;
            _MenuBar.Titles.AddRange(MenuTitles);
            _MenuBar.TitleClicked += i => OpenMenu(i);
            _Sidebar.Activated += r => Navigate(r.Id);
            BuildLayout();
            App.BindKeyHints(_Status, null)
                .AddAppHint("Ctrl+K", "Palette", 0)
                .AddAppHint("F1", "Help", 1)
                .AddAppHint("F10", "Menu", 2);
            App.KeyFilter = key => Current is IScreenShortcuts shortcuts && shortcuts.HandleShortcut(key);
            App.Bind("escape", HandleBack);
            App.Bind("f10", () => OpenMenu(0));
            ApplyTheme(context.Settings.Theme);
            UpdateHeader();
        }

        /// <summary>
        /// Add a route. Its key binding is bound at once.
        /// </summary>
        /// <param name="route">Route.</param>
        public void AddRoute(ShellRoute route)
        {
            ArgumentNullException.ThrowIfNull(route);
            if (_Routes.Any(r => String.Equals(r.Id, route.Id, StringComparison.Ordinal)))
                throw new ArgumentException("Route '" + route.Id + "' already exists.", nameof(route));
            _Routes.Add(route);
            _Sidebar.SetRoutes(_Routes);
            string id = route.Id;
            if (!String.IsNullOrEmpty(route.Keys)) App.Bind(route.Keys, () => Navigate(id));
        }

        /// <summary>
        /// Add a command. Its key binding is bound at once.
        /// </summary>
        /// <param name="command">Command.</param>
        public void AddCommand(ShellCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            if (_Commands.Any(c => String.Equals(c.Id, command.Id, StringComparison.Ordinal)))
                throw new ArgumentException("Command '" + command.Id + "' already exists.", nameof(command));
            _Commands.Add(command);
            if (!String.IsNullOrEmpty(command.Keys))
            {
                ShellCommand captured = command;
                App.Bind(command.Keys, () => Run(captured));
            }
        }

        /// <summary>
        /// Run a command when it is enabled.
        /// </summary>
        /// <param name="command">Command.</param>
        /// <returns>True when it ran.</returns>
        public bool Run(ShellCommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            if (!command.IsEnabled) return false;
            command.Action();
            App.RequestRender();
            return true;
        }

        /// <summary>
        /// Run a command by id.
        /// </summary>
        /// <param name="id">Command id.</param>
        /// <returns>True when it exists, is enabled and ran.</returns>
        public bool Run(string id)
        {
            CliGuard.NotNull(id, nameof(id));
            ShellCommand? c = _Commands.FirstOrDefault(x => String.Equals(x.Id, id, StringComparison.Ordinal));
            return c != null && Run(c);
        }

        /// <summary>
        /// Open a route at its root screen (a fresh one, so it shows current data) and focus the screen.
        /// </summary>
        /// <param name="routeId">Route id.</param>
        /// <returns>The root screen.</returns>
        /// <exception cref="ArgumentException">Unknown route.</exception>
        public ITuiScreen Navigate(string routeId)
        {
            CliGuard.NotNull(routeId, nameof(routeId));
            ShellRoute? route = _Routes.FirstOrDefault(r => String.Equals(r.Id, routeId, StringComparison.Ordinal));
            if (route == null) throw new ArgumentException("Unknown route '" + routeId + "'.", nameof(routeId));
            List<ITuiScreen>? existing;
            if (_Stacks.TryGetValue(route.Id, out existing) && existing.Count > 0 && existing.Any(s => s is IUnsavedChanges u && u.HasUnsavedChanges))
            {
                // A screen with unsaved changes is kept: the route opens where it was left.
                _RouteId = route.Id;
                _Sidebar.CurrentRouteId = route.Id;
                _Sidebar.HighlightCurrent();
                Activate(existing[existing.Count - 1], true);
                return existing[existing.Count - 1];
            }
            ITuiScreen root = route.Factory();
            _RouteId = route.Id;
            _Stacks[route.Id] = new List<ITuiScreen> { root };
            _Sidebar.CurrentRouteId = route.Id;
            _Sidebar.HighlightCurrent();
            Activate(root, true);
            return root;
        }

        /// <summary>
        /// True when any open screen, on any route, has unsaved changes.
        /// </summary>
        public bool HasUnsavedChanges
        {
            get { return _Stacks.Values.Any(stack => stack.Any(s => s is IUnsavedChanges u && u.HasUnsavedChanges)); }
        }

        /// <summary>
        /// Show a screen on top of the current route's stack.
        /// </summary>
        /// <param name="screen">Screen.</param>
        public void Show(ITuiScreen screen)
        {
            ArgumentNullException.ThrowIfNull(screen);
            List<ITuiScreen> stack = EnsureStack();
            stack.Add(screen);
            Activate(screen, true);
        }

        /// <summary>
        /// Replace the screen on top of the current route's stack.
        /// </summary>
        /// <param name="screen">Screen.</param>
        public void Replace(ITuiScreen screen)
        {
            ArgumentNullException.ThrowIfNull(screen);
            List<ITuiScreen> stack = EnsureStack();
            if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
            stack.Add(screen);
            Activate(screen, true);
        }

        /// <summary>
        /// Go back one screen in the current route.
        /// </summary>
        /// <returns>False at the route's root.</returns>
        public bool Back()
        {
            List<ITuiScreen>? stack = CurrentStack;
            if (stack == null || stack.Count < 2) return false;
            stack.RemoveAt(stack.Count - 1);
            Activate(stack[stack.Count - 1], true);
            return true;
        }

        /// <summary>
        /// Run an action on the UI thread.
        /// </summary>
        /// <param name="action">Action.</param>
        public void Post(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            App.Post(action);
        }

        /// <summary>
        /// Show a toast.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="severity">Severity.</param>
        public void Notify(string message, NotificationSeverity severity)
        {
            CliGuard.NotNull(message, nameof(message));
            App.Notify(TuiText.Plain(message), severity, (int?)null);
        }

        /// <summary>
        /// Show a toast with an action button (Ctrl+O runs the newest toast's action).
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="severity">Severity.</param>
        /// <param name="actionLabel">Button label.</param>
        /// <param name="action">Action.</param>
        public void Notify(string message, NotificationSeverity severity, string actionLabel, Action action)
        {
            CliGuard.NotNull(message, nameof(message));
            CliGuard.NotNull(actionLabel, nameof(actionLabel));
            ArgumentNullException.ThrowIfNull(action);
            App.Notify(TuiText.Plain(message), severity, null, 8000, new NotificationAction(actionLabel, action));
        }

        /// <summary>
        /// Apply a theme by name: dark, light or high-contrast. Anything else keeps the current theme.
        /// </summary>
        /// <param name="name">Theme name.</param>
        public void ApplyTheme(string? name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "dark": App.Theme = Theme.Dark; break;
                case "light": App.Theme = Theme.Light; break;
                case "high-contrast":
                case "highcontrast": App.Theme = Theme.HighContrast; break;
                default: break;
            }
            Theme theme = App.Theme;
            _Header.ApplyTheme(theme);
            _MenuBar.ApplyTheme(theme);
            _Sidebar.ApplyTheme(theme);
            _SidebarFrame.ApplyTheme(theme);
        }

        /// <summary>
        /// Show or hide the sidebar.
        /// </summary>
        /// <param name="visible">Visible.</param>
        public void SetSidebarVisible(bool visible)
        {
            if (_SidebarVisible == visible) return;
            _SidebarVisible = visible;
            BuildLayout();
            ITuiScreen? current = Current;
            if (current != null)
            {
                App.Bind(BodyRegion, current.Root);
                if (current.Root is IFocusable) App.Focus(BodyRegion);
            }
            App.RequestRender();
        }

        /// <summary>
        /// Move keyboard focus to the sidebar (showing it if hidden).
        /// </summary>
        public void FocusSidebar()
        {
            if (!_SidebarVisible) SetSidebarVisible(true);
            _Sidebar.HighlightCurrent();
            App.Focus(SidebarRegion);
            App.RequestRender();
        }

        /// <summary>
        /// Move keyboard focus to the screen.
        /// </summary>
        public void FocusBody()
        {
            ITuiScreen? current = Current;
            if (current != null && current.Root is IFocusable) App.Focus(BodyRegion);
            App.RequestRender();
        }

        /// <summary>
        /// Open a menu of the menu bar.
        /// </summary>
        /// <param name="index">Menu index, from 0 to the last menu.</param>
        /// <exception cref="ArgumentOutOfRangeException">There is no such menu.</exception>
        public void OpenMenu(int index)
        {
            CliGuard.Range(index, 0, MenuTitles.Count() - 1, nameof(index));
            if (_MenuOpen) return;
            List<string> titles = new List<string>(MenuTitles);
            List<List<ShellCommand>> items = titles.Select(t => _Commands.Where(c => String.Equals(c.Menu, t, StringComparison.Ordinal)).ToList()).ToList();
            MenuDropdownModal modal = new MenuDropdownModal(titles, items, index, i => _MenuBar.TitleX(i) + Pad.Columns, 2);
            modal.ApplyTheme(App.Theme);
            modal.ActiveChanged += i =>
            {
                _MenuBar.OpenIndex = i;
                App.RequestRender();
            };
            modal.Closed += chosen =>
            {
                _MenuOpen = false;
                _MenuBar.OpenIndex = -1;
                // Run after the modal is off the stack, so a command that opens a dialog stacks it correctly.
                if (chosen != null) Post(() => Run(chosen));
                App.RequestRender();
            };
            _MenuBar.OpenIndex = modal.Active;
            _MenuOpen = true;
            App.RequestRender();
            _ = App.ShowAsync(modal);
        }

        /// <summary>
        /// Open the command palette: every enabled command and route, filtered as you type.
        /// </summary>
        public void ShowPalette()
        {
            List<Command> list = new List<Command>();
            foreach (ShellRoute r in _Routes)
            {
                string id = r.Id;
                list.Add(new Command("palette.go." + r.Id, "Go to " + r.Title, () => Navigate(id), "Go"));
            }
            foreach (ShellCommand c in _Commands.Where(c => c.IsEnabled && !c.HideFromPalette))
            {
                ShellCommand captured = c;
                string title = c.Title + (c.KeysLabel.Length > 0 ? "  (" + c.KeysLabel + ")" : "");
                list.Add(new Command("palette." + c.Id, title, () => Run(captured), c.Menu ?? "Other"));
            }
            CommandPaletteModal modal = new CommandPaletteModal(list, "Command palette");
            modal.ApplyTheme(App.Theme);
            _ = App.ShowAsync(modal);
        }

        /// <summary>
        /// Show every key binding: global keys, routes, commands and the current screen's keys.
        /// </summary>
        public void ShowHelp()
        {
            KeyHelpModal modal = KeyHelpModal.FromCommands(new List<Command>());
            foreach (KeyHelpEntry e in HelpEntries()) modal.Add(e.Category, e.Keys, e.Description);
            modal.ApplyTheme(App.Theme);
            _ = App.ShowAsync(modal);
        }

        /// <summary>
        /// Every key binding, grouped, for the help overlay and the docs.
        /// </summary>
        /// <returns>Entries.</returns>
        public List<KeyHelpEntry> HelpEntries()
        {
            List<KeyHelpEntry> list = new List<KeyHelpEntry>
            {
                new KeyHelpEntry("Everywhere", "Tab, Shift+Tab", "Move between the sidebar and the screen's panes"),
                new KeyHelpEntry("Everywhere", "Esc", "Back; at a route's root, go to the sidebar"),
                new KeyHelpEntry("Everywhere", "Ctrl+K", "Command palette"),
                new KeyHelpEntry("Everywhere", "F1, ?", "This help"),
                new KeyHelpEntry("Everywhere", "F10", "Menu bar"),
                new KeyHelpEntry("Lists", "Up, Down, Home, End, PgUp, PgDn", "Move"),
                new KeyHelpEntry("Lists", "Enter", "Open the selected item"),
            };
            foreach (ShellRoute r in _Routes.Where(r => !String.IsNullOrEmpty(r.Keys)))
                list.Add(new KeyHelpEntry("Go to", ShellCommand.Label(r.Keys), r.Title));
            foreach (ShellCommand c in _Commands.Where(c => !String.IsNullOrEmpty(c.Keys)))
                list.Add(new KeyHelpEntry(c.Menu ?? "Other", c.KeysLabel, c.Title));
            ITuiScreen? current = Current;
            if (current is IScreenKeys keys)
            {
                foreach (KeyValuePair<string, string> k in keys.ScreenKeys())
                    list.Add(new KeyHelpEntry("This screen: " + TuiText.Plain(current.Title), k.Key, k.Value));
            }
            return list;
        }

        /// <summary>
        /// Show a prompt from any thread.
        /// </summary>
        /// <param name="title">Title.</param>
        /// <param name="initial">Initial text.</param>
        /// <returns>The text, or null when canceled.</returns>
        public Task<string?> PromptAsync(string title, string initial)
        {
            CliGuard.NotNull(title, nameof(title));
            CliGuard.NotNull(initial, nameof(initial));
            return OnLoopAsync<string?>(() => App.PromptAsync(title, initial));
        }

        /// <summary>
        /// Show a selection from any thread.
        /// </summary>
        /// <param name="title">Title.</param>
        /// <param name="options">Options.</param>
        /// <returns>The chosen index, or -1.</returns>
        public Task<int> SelectAsync(string title, string[] options)
        {
            CliGuard.NotNull(title, nameof(title));
            CliGuard.NotNull(options, nameof(options));
            return OnLoopAsync<int>(() => App.SelectAsync(title, options));
        }

        /// <summary>
        /// Ask for confirmation from any thread.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="confirmLabel">Confirm button.</param>
        /// <param name="cancelLabel">Cancel button.</param>
        /// <returns>True when confirmed.</returns>
        public Task<bool> ConfirmAsync(string message, string confirmLabel, string cancelLabel)
        {
            CliGuard.NotNull(message, nameof(message));
            CliGuard.NotNull(confirmLabel, nameof(confirmLabel));
            CliGuard.NotNull(cancelLabel, nameof(cancelLabel));
            return OnLoopAsync<bool>(() => App.ConfirmAsync(message, confirmLabel, cancelLabel));
        }

        /// <summary>
        /// Open a dialog on the UI thread and complete with its result on any thread.
        /// </summary>
        /// <typeparam name="T">Result type.</typeparam>
        /// <param name="show">Opens the dialog.</param>
        /// <returns>The result.</returns>
        public Task<T> OnLoopAsync<T>(Func<Task<T>> show)
        {
            ArgumentNullException.ThrowIfNull(show);
            TaskCompletionSource<T> tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            App.Post(() =>
            {
                Task<T> dialog;
                try
                {
                    dialog = show();
                }
                catch (InvalidOperationException ex)
                {
                    tcs.TrySetException(ex);
                    return;
                }
                dialog.ContinueWith(t =>
                {
                    if (t.IsFaulted && t.Exception != null) tcs.TrySetException(t.Exception.InnerExceptions);
                    else if (t.IsCanceled) tcs.TrySetCanceled();
                    else tcs.TrySetResult(t.Result);
                }, TaskScheduler.Default);
            });
            return tcs.Task;
        }

        /// <summary>
        /// Refresh the header (location and run activity).
        /// </summary>
        public void UpdateHeader()
        {
            _Header.Location = Breadcrumb();
            int running = Runs.RunningCount;
            int queued = Runs.QueuedCount;
            List<string> parts = new List<string>();
            if (running > 0) parts.Add(running.ToString(CultureInfo.InvariantCulture) + " running");
            if (queued > 0) parts.Add(queued.ToString(CultureInfo.InvariantCulture) + " queued");
            _Header.Activity = String.Join(", ", parts);
            _Header.Note = "results " + TuiText.ShortPath(Context.ResultsDirectory, Context.Options.Env.CurrentDirectory);
            App.RequestRender();
        }

        /// <summary>
        /// Breadcrumb of the current route's stack, for example "Reports > gemma3:4b > reasoning".
        /// </summary>
        /// <returns>Text.</returns>
        public string Breadcrumb()
        {
            List<ITuiScreen>? stack = CurrentStack;
            if (stack == null || stack.Count == 0) return "";
            return String.Join(App.Theme.UseAsciiBorders ? " > " : " › ", stack.Select(s => TuiText.Plain(s.Title)));
        }

        private List<ITuiScreen>? CurrentStack
        {
            get
            {
                List<ITuiScreen>? stack;
                return _Stacks.TryGetValue(_RouteId, out stack) ? stack : null;
            }
        }

        private List<ITuiScreen> EnsureStack()
        {
            List<ITuiScreen>? stack = CurrentStack;
            if (stack != null) return stack;
            stack = new List<ITuiScreen>();
            _Stacks[_RouteId] = stack;
            return stack;
        }

        private void BuildLayout()
        {
            // The bars keep a column of space from the terminal's left and right edges; the sidebar and body draw frames
            // whose contents are padded by the screens (Widgets.Pad).
            int left = _SidebarVisible ? SidebarWidth : 0;
            LayoutBuilder builder = Layout.Create()
                .Add(HeaderRegion, r => r.TopAnchored(0, 1).FillWidth().WithPadding(Pad.Columns, 0, Pad.Columns, 0))
                .Add(MenuRegion, r => r.TopAnchored(1, 1).FillWidth().WithPadding(Pad.Columns, 0, Pad.Columns, 0))
                .Add(StatusRegion, r => r.BottomAnchored(0, 1).FillWidth().WithPadding(Pad.Columns, 0, Pad.Columns, 0));
            if (_SidebarVisible) builder = builder.Add(SidebarRegion, r => r.LeftAnchored(0, SidebarWidth).FillHeight(2, 1).WithPadding(0));
            App.Layout = builder.Add(BodyRegion, r => r.FillWidth(left, 0).FillHeight(2, 1).WithPadding(0)).Build();
            App.Bind(HeaderRegion, _Header);
            App.Bind(MenuRegion, _MenuBar);
            App.Bind(StatusRegion, _Status);
            // A hidden sidebar's region keeps its place in the focus order, so bind something that takes no focus.
            App.Bind(SidebarRegion, _SidebarVisible ? (IWidget)_SidebarFrame : new Label(Text.From("")));
        }

        private void Activate(ITuiScreen screen, bool focus)
        {
            App.Bind(BodyRegion, screen.Root);
            if (focus && screen.Root is IFocusable) App.Focus(BodyRegion);
            else if (focus && _SidebarVisible) App.Focus(SidebarRegion);
            screen.OnShown();
            UpdateHeader();
            App.RequestRender();
        }

        private void HandleBack()
        {
            ITuiScreen? current = Current;
            if (current == null) return;
            if (current.OnBack()) return;
            if (!Back()) FocusSidebar();
        }

        /// <summary>
        /// Open a finished run's report in the Reports route.
        /// </summary>
        /// <param name="run">Run.</param>
        public void OpenRunReport(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (run.Report == null) return;
            if (_Routes.Any(r => r.Id == "reports")) Navigate("reports");
            Show(new Screens.ReportScreen(this, run.Report, run.ReportPath));
        }

        /// <summary>
        /// Open the live view of a run on the Runs route.
        /// </summary>
        /// <param name="run">Run. Not null.</param>
        /// <exception cref="ArgumentNullException">Run is null.</exception>
        public void OpenRun(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (_Routes.Any(r => r.Id == "runs")) Navigate("runs");
            Show(new Screens.LiveRunScreen(this, run));
        }

        private void OnRunFinished(RunHandle run)
        {
            if (run.Report != null && run.ReportPath != null) Reports.Add(run.ReportPath, run.Report);
            string model = run.Model;
            RunHandle finished = run;
            switch (run.State)
            {
                case RunStateEnum.Completed:
                    string text = run.Report != null && !run.Report.Complete
                        ? model + " finished incomplete: " + (run.Report.IncompleteReason ?? "")
                        : model + " finished: " + TuiText.Score(run.Report != null ? run.Report.Overall.Score : run.ScoreSoFar) + " overall";
                    Notify(text, run.Report != null && run.Report.Complete ? NotificationSeverity.Success : NotificationSeverity.Warning, "Open", () => OpenRunReport(finished));
                    break;
                case RunStateEnum.Failed:
                    Notify(model + " failed: " + (run.Error ?? "unknown error"), NotificationSeverity.Error, "Details", () => OpenRun(finished));
                    break;
                case RunStateEnum.Canceled:
                    if (run.Report != null) Notify(model + " canceled; partial report saved", NotificationSeverity.Info, "Open", () => OpenRunReport(finished));
                    else Notify(model + " canceled", NotificationSeverity.Info);
                    break;
                default:
                    break;
            }
            UpdateHeader();
        }
    }
}
