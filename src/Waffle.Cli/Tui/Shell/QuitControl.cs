namespace Waffle.Cli.Tui.Shell
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit.Modals;
    using Waffle.Cli.Tui.Services;

    /// <summary>
    /// Ends the TUI. Runs that are active are canceled first, and the TUI stays until they have written their partial reports.
    /// Use on the UI thread, except for Request.
    /// </summary>
    public sealed class QuitControl
    {
        private readonly WaffleTuiShell _Shell;
        private readonly List<RunHandle> _Stopped = new List<RunHandle>();

        /// <summary>
        /// True while the question whether to quit is open. Default false.
        /// </summary>
        public bool Asking { get; private set; } = false;

        /// <summary>
        /// True once quitting was confirmed or requested, while runs write their partial reports. Default false.
        /// </summary>
        public bool Stopping { get; private set; } = false;

        /// <summary>
        /// True when the user did not want to wait for the partial reports. Default false.
        /// </summary>
        public bool AtOnce { get; private set; } = false;

        /// <summary>
        /// Runs that were active when the TUI began to quit. Never null.
        /// </summary>
        public IReadOnlyList<RunHandle> Stopped
        {
            get { return _Stopped; }
        }

        /// <summary>
        /// Create the control.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">shell is null.</exception>
        public QuitControl(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Shell.Runs.Finished += OnFinished;
        }

        /// <summary>
        /// Quit, asking first when runs are active or a template has unsaved changes.
        /// </summary>
        public void Ask()
        {
            if (Stopping || Asking) return;
            int active = _Shell.Runs.RunningCount + _Shell.Runs.QueuedCount;
            bool unsaved = _Shell.HasUnsavedChanges;
            if (active == 0 && !unsaved)
            {
                _Shell.App.Quit();
                return;
            }
            Asking = true;
            string message = active == 0 ? "A template has unsaved changes. Quit and discard them?"
                : active.ToString(CultureInfo.InvariantCulture) + (active == 1 ? " run is active" : " runs are active") + (unsaved ? " and a template has unsaved changes" : "") + ". Quit and cancel " + (active == 1 && !unsaved ? "it" : "them") + "?";
            _ = _Shell.ConfirmAsync(message, "Quit", active == 0 ? "Keep editing" : "Keep running").ContinueWith(t =>
            {
                bool yes = t.Status == TaskStatus.RanToCompletion && t.Result;
                _Shell.Post(() =>
                {
                    Asking = false;
                    if (yes) Stop();
                });
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Ctrl+C: the first asks like Quit, and a second one ends the TUI at once. Journals stay, so the runs can be resumed.
        /// </summary>
        public void Interrupt()
        {
            if (!Stopping && !Asking)
            {
                Ask();
                return;
            }
            Remember();
            AtOnce = true;
            _Shell.App.Quit();
        }

        /// <summary>
        /// Cancel all runs, wait until each has written its partial report, then end the TUI.
        /// </summary>
        public void Stop()
        {
            if (Stopping) return;
            Stopping = true;
            Remember();
            _Shell.Runs.CancelAll();
            if (!_Shell.Runs.Runs.Any(r => r.IsActive))
            {
                _Shell.App.Quit();
                return;
            }
            _Shell.Notify("Stopping and writing partial reports. Press Ctrl+C to quit at once.", NotificationSeverity.Warning);
        }

        /// <summary>
        /// Stop from any thread, for a signal from the system.
        /// </summary>
        public void Request()
        {
            _Shell.Post(Stop);
        }

        /// <summary>
        /// Cancel what still runs after the UI has ended. Nothing else uses the runs then.
        /// </summary>
        public void Abandon()
        {
            Remember();
            foreach (RunHandle run in _Shell.Runs.Runs.Where(r => r.State == RunStateEnum.Running)) run.Cancellation.Cancel();
        }

        private void Remember()
        {
            foreach (RunHandle run in _Shell.Runs.Runs.Where(r => r.IsActive && !_Stopped.Contains(r))) _Stopped.Add(run);
        }

        private void OnFinished(RunHandle run)
        {
            if (!Stopping) return;
            // One that was started in the meantime.
            Remember();
            _Shell.Runs.CancelAll();
            if (!_Shell.Runs.Runs.Any(r => r.IsActive)) _Shell.App.Quit();
        }
    }
}
