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

    /// <summary>
    /// Settings: results folder, default depth and theme (saved with Ctrl+S or the Save button), and the saved subjects
    /// (stored with environment variable names, never key values) with a button to delete the selected one.
    /// </summary>
    public class SettingsScreen : ITuiScreen
    {
        private static readonly string[] _Depths = new[] { "quick", "standard", "thorough" };
        private static readonly string[] _Themes = new[] { "default", "dark", "light", "high-contrast" };

        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly Form _Form;
        private readonly TextField _Results;
        private readonly RadioGroup _Depth;
        private readonly RadioGroup _Theme;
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
            _Depth = new RadioGroup(_Depths) { Orientation = RadioGroupOrientation.Horizontal };
            _Depth.SelectedIndex = Math.Max(0, Array.IndexOf(_Depths, settings.DefaultDepth));
            _Theme = new RadioGroup(_Themes) { Orientation = RadioGroupOrientation.Horizontal };
            _Theme.SelectedIndex = Math.Max(0, Array.IndexOf(_Themes, settings.Theme));

            _Form = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true, ShowButtons = true, SubmitLabel = "Save" };
            _Form.Add("Default results folder", _Results, () => String.IsNullOrWhiteSpace(_Results.Value) ? "Enter a folder" : null);
            _Form.Add("Default depth", _Depth, null);
            _Form.Add("Theme", _Theme, null);
            _Form.SubmitKey = KeyChord.Parse("ctrl+s");
            _Form.SubmitRequested += (s, e) => Save();

            _Subjects = new ListView<string>(n => n);
            ButtonRow buttons = new ButtonRow();
            buttons.Add("Delete selected subject", DeleteSelected);

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(_Form, StackSize.Weighted(1, 6), SessionNote(shell.Context, settings))
                .Add(_Subjects, StackSize.Weighted(1, 3), "Saved subjects (environment variable names only)")
                .Add(buttons, StackSize.Fixed(1), null);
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
            settings.ResultsDirectory = _Results.Value.Trim();
            settings.DefaultDepth = _Depths[Math.Max(0, _Depth.SelectedIndex)];
            settings.Theme = _Themes[Math.Max(0, _Theme.SelectedIndex)];
            _Shell.Context.SaveSettings();
            _Shell.ApplyTheme(settings.Theme);
            _Form.MarkClean();
            _Shell.Notify("Settings saved.", NotificationSeverity.Success);
        }

        /// <inheritdoc />
        public void OnShown()
        {
            _Subjects.SetItems(DescribeSubjects(_Shell.Context.Profiles));
        }

        /// <inheritdoc />
        public bool OnBack()
        {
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
