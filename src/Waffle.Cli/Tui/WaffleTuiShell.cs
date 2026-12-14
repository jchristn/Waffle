namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Hosting;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Theming;
    using TUIKit.Widgets;

    /// <summary>
    /// The frame around every screen: a header line, the body region the current screen is bound to, and a status
    /// bar with key hints that follow focus. Keeps a stack of screens for Esc (back). Ctrl+Q quits. Use it from the UI
    /// loop only; background work marshals through Post.
    /// </summary>
    public class WaffleTuiShell
    {
        /// <summary>
        /// Region id of the header line.
        /// </summary>
        public static string HeaderRegion
        {
            get { return "header"; }
        }

        /// <summary>
        /// Region id of the screen body.
        /// </summary>
        public static string BodyRegion
        {
            get { return "body"; }
        }

        /// <summary>
        /// Region id of the status bar.
        /// </summary>
        public static string StatusRegion
        {
            get { return "status"; }
        }

        private readonly List<ITuiScreen> _Stack = new List<ITuiScreen>();
        private readonly Label _Header = new Label(Text.From("Waffle"));
        private readonly StatusBar _Status = new StatusBar();

        /// <summary>
        /// The TUIKit application. Never null.
        /// </summary>
        public TuiApplication App { get; }

        /// <summary>
        /// Shared services. Never null.
        /// </summary>
        public TuiContext Context { get; }

        /// <summary>
        /// The screen on top of the stack, or null before the first Show.
        /// </summary>
        public ITuiScreen? Current
        {
            get { return _Stack.Count > 0 ? _Stack[_Stack.Count - 1] : null; }
        }

        /// <summary>
        /// Number of screens on the stack.
        /// </summary>
        public int Depth
        {
            get { return _Stack.Count; }
        }

        /// <summary>
        /// Build the shell over an application that has not been started.
        /// </summary>
        /// <param name="app">Application. Not null.</param>
        /// <param name="context">Context. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public WaffleTuiShell(TuiApplication app, TuiContext context)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(context);
            App = app;
            Context = context;
            App.Layout = Layout.Create()
                .DockTop(HeaderRegion, 1)
                .DockBottom(StatusRegion, 1)
                .Fill(BodyRegion)
                .Build();
            App.Bind(HeaderRegion, _Header);
            App.Bind(StatusRegion, _Status);
            App.BindKeyHints(_Status, null).AddAppHint("Esc", "Back", 0);
            App.Bind("ctrl+q", App.Quit);
            App.Bind("escape", HandleBack);
            ApplyTheme(context.Settings.Theme);
        }

        /// <summary>
        /// Push a screen and show it.
        /// </summary>
        /// <param name="screen">Screen. Not null.</param>
        /// <exception cref="ArgumentNullException">Screen is null.</exception>
        public void Show(ITuiScreen screen)
        {
            ArgumentNullException.ThrowIfNull(screen);
            _Stack.Add(screen);
            Activate(screen);
        }

        /// <summary>
        /// Replace the current screen (for example the wizard with the live run).
        /// </summary>
        /// <param name="screen">Screen. Not null.</param>
        /// <exception cref="ArgumentNullException">Screen is null.</exception>
        public void Replace(ITuiScreen screen)
        {
            ArgumentNullException.ThrowIfNull(screen);
            if (_Stack.Count > 0) _Stack.RemoveAt(_Stack.Count - 1);
            _Stack.Add(screen);
            Activate(screen);
        }

        /// <summary>
        /// Go back to the previous screen. The first screen stays.
        /// </summary>
        /// <returns>True when a screen was popped.</returns>
        public bool Back()
        {
            if (_Stack.Count < 2) return false;
            _Stack.RemoveAt(_Stack.Count - 1);
            Activate(_Stack[_Stack.Count - 1]);
            return true;
        }

        /// <summary>
        /// Run an action on the UI loop.
        /// </summary>
        /// <param name="action">Action. Not null.</param>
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
            App.Notify(TuiText.Plain(message), severity, (int?)null);
        }

        /// <summary>
        /// Apply a theme by name: default, dark, light or high-contrast. Unknown names keep the current theme.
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
        }

        /// <summary>
        /// Show a text prompt from any thread; the dialog runs on the UI loop.
        /// </summary>
        /// <param name="title">Title.</param>
        /// <param name="initial">Initial value.</param>
        /// <returns>The entered value, or null when cancelled.</returns>
        public Task<string?> PromptAsync(string title, string initial)
        {
            return OnLoopAsync<string?>(() => App.PromptAsync(title, initial));
        }

        /// <summary>
        /// Show a selection dialog from any thread; the dialog runs on the UI loop.
        /// </summary>
        /// <param name="title">Title.</param>
        /// <param name="options">Options, at least one.</param>
        /// <returns>The chosen index, or -1 when cancelled.</returns>
        public Task<int> SelectAsync(string title, string[] options)
        {
            return OnLoopAsync<int>(() => App.SelectAsync(title, options));
        }

        /// <summary>
        /// Show a confirmation dialog from any thread; the dialog runs on the UI loop.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="confirmLabel">Confirm button label.</param>
        /// <param name="cancelLabel">Cancel button label.</param>
        /// <returns>True when confirmed.</returns>
        public Task<bool> ConfirmAsync(string message, string confirmLabel, string cancelLabel)
        {
            return OnLoopAsync<bool>(() => App.ConfirmAsync(message, confirmLabel, cancelLabel));
        }

        /// <summary>
        /// Start a dialog on the UI loop and complete with its result.
        /// </summary>
        /// <typeparam name="T">Result type.</typeparam>
        /// <param name="show">Starts the dialog. Called on the UI loop.</param>
        /// <returns>The dialog result.</returns>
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

        private void Activate(ITuiScreen screen)
        {
            _Header.Content = Text.From("Waffle").Bold().Append("  " + TuiText.Plain(screen.Title));
            App.Bind(BodyRegion, screen.Root);
            if (screen.Root is IFocusable) App.Focus(BodyRegion);
            screen.OnShown();
            App.RequestRender();
        }

        private void HandleBack()
        {
            ITuiScreen? current = Current;
            if (current == null) return;
            if (current.OnBack()) return;
            Back();
        }
    }
}
