namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using TUIKit;
    using TUIKit.Rendering;
    using TUIKit.Hosting;
    using TUIKit.Terminal;
    using TUIKit.Testing;
    using Waffle.Cli;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui;

    /// <summary>
    /// A headless Waffle TUI for tests: a HeadlessBackend that does not claim the terminal, a started application and
    /// the shell. Dispose to stop it and delete the temporary folder.
    /// </summary>
    public sealed class TuiTestHost : IDisposable
    {
        private readonly HeadlessBackend _Backend;
        private readonly string _Directory;

        /// <summary>
        /// The application.
        /// </summary>
        public TuiApplication App { get; }

        /// <summary>
        /// The shell.
        /// </summary>
        public WaffleTuiShell Shell { get; }

        /// <summary>
        /// The context.
        /// </summary>
        public TuiContext Context { get; }

        /// <summary>
        /// Temporary folder used as current directory and results folder.
        /// </summary>
        public string Directory
        {
            get { return _Directory; }
        }

        /// <summary>
        /// Create a host.
        /// </summary>
        /// <param name="width">Terminal width.</param>
        /// <param name="height">Terminal height.</param>
        /// <param name="sidebar">Show the navigation sidebar. Off by default so screen tests see the full width.</param>
        public TuiTestHost(int width = 120, int height = 40, bool sidebar = false)
        {
            _Directory = Path.Combine(Path.GetTempPath(), "waffle-tui-test-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_Directory);
            TuiLaunchOptions options = new TuiLaunchOptions();
            options.Env = new CliEnvironment { CurrentDirectory = _Directory, ConfigDirectory = System.IO.Path.Combine(_Directory, "config"), GetEnvironmentVariable = n => null };
            options.ResultsDirectory = Path.Combine(_Directory, "results");
            options.Settings = new CliSettings();
            Context = new TuiContext(options, new ProfileStore(Path.Combine(_Directory, "profiles")), new CliSettingsStore(Path.Combine(_Directory, "profiles")), null);
            _Backend = new HeadlessBackend(width, height) { ClaimsTerminal = false };
            App = new TuiApplication(_Backend);
            Shell = new WaffleTuiShell(App, Context, sidebar);
            Waffle.Cli.Tui.Shell.ShellSetup.Configure(Shell);
        }

        /// <summary>
        /// Show a screen, start the application if needed, and render one frame.
        /// </summary>
        /// <param name="screen">Screen.</param>
        /// <returns>The frame as text.</returns>
        public string Show(ITuiScreen screen)
        {
            Shell.Show(screen);
            return Render();
        }

        /// <summary>
        /// The headless backend, for feeding input.
        /// </summary>
        public HeadlessBackend Backend
        {
            get { return _Backend; }
        }

        /// <summary>
        /// Press a key (TUIKit chord syntax, for example "tab", "ctrl+k", "enter" or "g"), then render.
        /// </summary>
        /// <param name="chord">Chord.</param>
        /// <returns>The frame as text.</returns>
        public string Press(string chord)
        {
            if (!App.IsRunning) App.Start();
            _Backend.FeedKey(chord);
            // A lone Escape is resolved on the next pump without input, as a real terminal's escape timeout does.
            App.PumpInputOnce();
            return Render();
        }

        /// <summary>
        /// Type text, then render.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>The frame as text.</returns>
        public string Type(string text)
        {
            if (!App.IsRunning) App.Start();
            _Backend.FeedInput(text);
            return Render();
        }

        /// <summary>
        /// Start the application if needed, run posted work, and render one frame.
        /// </summary>
        /// <returns>The frame as text.</returns>
        public string Render()
        {
            if (!App.IsRunning) App.Start();
            App.PumpInputOnce();
            App.RenderOnce();
            CellBuffer? frame = App.CaptureFrame();
            if (frame == null) throw new InvalidOperationException("No frame was captured.");
            return Snapshot.ToText(frame);
        }

        /// <summary>
        /// Render one frame and return it as ANSI-styled lines in true color (used for documentation screenshots).
        /// </summary>
        /// <returns>One string per row.</returns>
        public IReadOnlyList<string> RenderAnsi()
        {
            Render();
            CellBuffer? frame = App.CaptureFrame();
            if (frame == null) throw new InvalidOperationException("No frame was captured.");
            return InlineRenderer.ToAnsiLines(frame, TerminalColorDepth.TrueColor).ToList();
        }

        /// <summary>
        /// Run the focus audit on the current screen and throw with every problem listed.
        /// </summary>
        /// <param name="screenName">Screen name for the message.</param>
        public void AssertFocusClean(string screenName)
        {
            Render();
            FocusAuditResult result = FocusAudit.Run(App, null);
            if (!result.IsClean)
            {
                string problems = String.Join("; ", result.Problems.Select(p => p.ToString()));
                throw new InvalidOperationException("Focus audit found problems on " + screenName + ": " + problems);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            try
            {
                if (App.IsRunning) App.Stop();
            }
            catch (InvalidOperationException)
            {
            }
            App.Dispose();
            _Backend.Dispose();
            try
            {
                System.IO.Directory.Delete(_Directory, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
