namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TUIKit.Input;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Profiles;
    using Waffle.Subjects;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Settings: results folder, default depth and theme (saved with Ctrl+S or the Save button), and the saved subjects
    /// (stored with environment variable names, never key values) with a button to delete the selected one.
    /// </summary>
    public class SettingsScreen : ITuiScreen
    {
        private static readonly string[] _Depths = new[] { "quick", "standard", "thorough" };
        private static readonly string[] _Themes = new[] { "dark", "light", "high-contrast" };
        private static readonly string[] _ConcurrencyValues = new[] { "1", "2", "3", "4", "5", "6", "7", "8" };

        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly Form _Form;
        private readonly TextField _Results;
        private readonly TextField _SuiteFolders;
        private readonly RadioGroup _Depth;
        private readonly RadioGroup _Theme;
        private readonly RadioGroup _Concurrency;
        private readonly ListView<string> _Subjects;

        /// <inheritdoc />
        public string Title
        {
            get { return "Settings"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The settings form.
        /// </summary>
        public Form Form
        {
            get { return _Form; }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public SettingsScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            CliSettings settings = shell.Context.Settings;

            _Results = new TextField { Value = settings.ResultsDirectory, UseLineEditingKeys = true };
            _SuiteFolders = new TextField { Value = String.Join("; ", settings.SuiteDirectories ?? new List<string>()), UseLineEditingKeys = true, Placeholder = "none: built-in suites only (separate folders with ;)" };
            _Depth = new RadioGroup(_Depths) { Orientation = RadioGroupOrientation.Horizontal };
            _Depth.SelectedIndex = Math.Max(0, Array.IndexOf(_Depths, settings.DefaultDepth));
            _Theme = new RadioGroup(_Themes) { Orientation = RadioGroupOrientation.Horizontal };
            _Theme.SelectedIndex = ThemeIndex(settings.Theme);
            _Theme.SelectionChanged += (s, e) => _Shell.ApplyTheme(SelectedTheme);
            _Concurrency = new RadioGroup(_ConcurrencyValues) { Orientation = RadioGroupOrientation.Horizontal, Separator = " " };
            _Concurrency.SelectedIndex = Math.Clamp(settings.RunConcurrency, 1, _ConcurrencyValues.Length) - 1;

            _Form = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true, ShowButtons = true, SubmitLabel = "Save" };
            _Form.Add("Default results folder", _Results, () => String.IsNullOrWhiteSpace(_Results.Value) ? "Enter a folder" : null);
            _Form.Add("Suite folders", _SuiteFolders, null);
            _Form.Add("Default depth", _Depth, null);
            _Form.Add("Run concurrency", _Concurrency, null);
            _Form.Add("Theme", _Theme, null);
            _Form.SubmitKey = KeyChord.Parse("ctrl+s");
            _Form.SubmitRequested += (s, e) => Save();

            _Subjects = new ListView<string>(n => n);
            ButtonRow buttons = new ButtonRow();
            buttons.Add("Delete selected subject", DeleteSelected);

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Form), StackSize.Fixed(Math.Max(3, _Form.ContentHeight)), SessionNote(shell.Context, settings))
                .Add(Pad.Of(_Subjects), StackSize.Weighted(1, 3), "Saved subjects (environment variable names only)")
                .Add(Pad.Of(buttons), StackSize.Fixed(1), null);
        }

        /// <summary>
        /// The settings frame title, noting when this session shows a results folder other than the saved default.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="settings">Saved settings.</param>
        /// <returns>Title.</returns>
        public static string SessionNote(TuiContext context, CliSettings settings)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(settings);
            string saved = context.Options.Env.ResolvePath(String.IsNullOrEmpty(settings.ResultsDirectory) ? "results" : settings.ResultsDirectory);
            string session = context.ResultsDirectory;
            if (String.Equals(System.IO.Path.GetFullPath(saved), System.IO.Path.GetFullPath(session), StringComparison.Ordinal)) return "Settings (Ctrl+S saves)";
            return "Settings (Ctrl+S saves; this session shows " + session + ")";
        }

        /// <summary>
        /// Lines describing the saved subjects, for the list.
        /// </summary>
        /// <param name="profiles">Profile store.</param>
        /// <returns>One line per subject.</returns>
        public static List<string> DescribeSubjects(ProfileStore profiles)
        {
            ArgumentNullException.ThrowIfNull(profiles);
            List<string> lines = new List<string>();
            foreach (string name in profiles.List())
            {
                SubjectSpec? spec = profiles.Get(name);
                if (spec == null) continue;
                string key = String.IsNullOrEmpty(spec.ApiKeyEnv) ? "no key variable" : "key from env:" + spec.ApiKeyEnv;
                lines.Add(name + ": " + spec.Access + " " + (spec.Access == "api" ? spec.Provider + " " : "") + spec.Model + ", " + key);
            }
            return lines;
        }

        /// <summary>
        /// Apply the form to the settings, persist them and apply the theme.
        /// </summary>
        public void Save()
        {
            CliSettings settings = _Shell.Context.Settings;
            string results = _Results.Value.Trim();
            if (results.Length == 0)
            {
                _Shell.Notify("Enter a results folder.", NotificationSeverity.Warning);
                return;
            }
            List<string> folders = new List<string>();
            foreach (string part in _SuiteFolders.Value.Split(';'))
            {
                if (String.IsNullOrWhiteSpace(part)) continue;
                string full = _Shell.Context.Options.Env.ResolvePath(part.Trim());
                if (folders.Contains(full)) continue;
                try
                {
                    System.IO.Directory.CreateDirectory(full);
                }
                catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
                {
                    _Shell.Notify("The suite folder " + full + " could not be created: " + e.Message, NotificationSeverity.Error);
                    return;
                }
                folders.Add(full);
            }
            bool foldersChanged = !folders.SequenceEqual(settings.SuiteDirectories ?? new List<string>());
            bool resultsChanged = !String.Equals(results, settings.ResultsDirectory, StringComparison.Ordinal);
            settings.ResultsDirectory = results;
            settings.DefaultDepth = _Depths[Math.Max(0, _Depth.SelectedIndex)];
            settings.Theme = SelectedTheme;
            settings.RunConcurrency = SelectedConcurrency;
            settings.SuiteDirectories = folders;
            _SuiteFolders.Value = String.Join("; ", folders);
            _Shell.Context.SaveSettings();
            _Shell.ApplyTheme(settings.Theme);
            _Shell.Runs.Concurrency = settings.RunConcurrency;
            if (resultsChanged)
            {
                _Shell.Context.Options.ResultsDirectory = results;
                _ = _Shell.Reports.RefreshAsync();
            }
            if (foldersChanged) Catalog.CatalogData.Invalidate(_Shell.Context);
            _Shell.UpdateHeader();
            _Form.MarkClean();
            _Shell.Notify("Settings saved.", NotificationSeverity.Success);
        }

        /// <summary>
        /// The theme chosen in the form: dark, light or high-contrast.
        /// </summary>
        public string SelectedTheme
        {
            get { return _Themes[Math.Clamp(_Theme.SelectedIndex, 0, _Themes.Length - 1)]; }
        }

        /// <summary>
        /// The run concurrency chosen in the form, 1 to 8.
        /// </summary>
        public int SelectedConcurrency
        {
            get { return Math.Clamp(_Concurrency.SelectedIndex, 0, _ConcurrencyValues.Length - 1) + 1; }
        }

        /// <summary>
        /// The index of a saved theme name; "default" and unknown names map to dark.
        /// </summary>
        /// <param name="theme">Theme name.</param>
        /// <returns>Index.</returns>
        public static int ThemeIndex(string? theme)
        {
            string name = (theme ?? "").ToLowerInvariant();
            if (name == "highcontrast") name = "high-contrast";
            return Math.Max(0, Array.IndexOf(_Themes, name));
        }

        /// <summary>
        /// Select a run concurrency in the form (1 to 8), for tests and scripts.
        /// </summary>
        /// <param name="value">Concurrency.</param>
        public void SetConcurrency(int value)
        {
            _Concurrency.SelectedIndex = Math.Clamp(value, 1, _ConcurrencyValues.Length) - 1;
        }

        /// <summary>
        /// Select a theme in the form, which previews it at once.
        /// </summary>
        /// <param name="theme">Theme name.</param>
        public void SetTheme(string theme)
        {
            CliGuard.NotNull(theme, nameof(theme));
            _Theme.SelectedIndex = ThemeIndex(theme);
            _Shell.ApplyTheme(SelectedTheme);
        }

        /// <summary>
        /// Show the saved subjects.
        /// </summary>
        public void OnShown()
        {
            _Subjects.SetItems(DescribeSubjects(_Shell.Context.Profiles));
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            if (!String.Equals(SelectedTheme, _Themes[ThemeIndex(_Shell.Context.Settings.Theme)], StringComparison.Ordinal))
                _Shell.ApplyTheme(_Themes[ThemeIndex(_Shell.Context.Settings.Theme)]);
            return false;
        }

        private void DeleteSelected()
        {
            int index = _Subjects.SelectedIndex;
            List<string> names = _Shell.Context.Profiles.List();
            if (index < 0 || index >= names.Count) return;
            string name = names[index];
            _ = _Shell.ConfirmAsync("Delete the saved subject '" + name + "'?", "Delete", "Keep").ContinueWith(t =>
            {
                if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result)
                {
                    _Shell.Post(() =>
                    {
                        _Shell.Context.Profiles.Delete(name);
                        OnShown();
                    });
                }
            }, System.Threading.Tasks.TaskScheduler.Default);
        }
    }
}
