namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Input;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// Add or edit a saved subject: name, access, provider, endpoint, model, key variable, harness and command. Stores
    /// the name of the key variable only, never a key. Ctrl+S or Save stores it; Esc goes back without saving.
    /// </summary>
    public class ModelEditScreen : ITuiScreen
    {
        private static readonly string[] _Access = new[] { "api", "harness", "command" };
        private static readonly string[] _Providers = ApiProviderNames.All.ToArray();

        private readonly WaffleTuiShell _Shell;
        private readonly SubjectSpec _Original;
        private readonly string? _OriginalName;
        private readonly Form _Form;
        private readonly TextField _Name;
        private readonly RadioGroup _AccessGroup;
        private readonly RadioGroup _Provider;
        private readonly TextField _Endpoint;
        private readonly TextField _Model;
        private readonly TextField _KeyEnv;
        private readonly TextField _Harness;
        private readonly TextField _Command;
        private readonly FramedStack _Root;

        /// <summary>
        /// Raised after a successful save, with the saved name.
        /// </summary>
        public event Action<string>? Saved;

        /// <inheritdoc />
        public string Title
        {
            get { return _OriginalName == null ? "Add model" : "Edit " + _OriginalName; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The form.
        /// </summary>
        public Form Form
        {
            get { return _Form; }
        }

        /// <summary>
        /// Build the editor.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="name">Saved name being edited, or null for a new subject.</param>
        /// <param name="spec">Starting values, or null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public ModelEditScreen(WaffleTuiShell shell, string? name, SubjectSpec? spec)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _OriginalName = name;
            _Original = spec != null ? spec.Clone() : new SubjectSpec();
            _Name = Field(name ?? "", "letters, digits, dots, dashes and underscores");
            _AccessGroup = Radio(_Access, _Original.Access);
            _Provider = Radio(_Providers, _Original.Provider);
            _Endpoint = Field(_Original.Endpoint ?? "", "provider default, e.g. http://127.0.0.1:11434/v1");
            _Model = Field(_Original.Model, "model name");
            _KeyEnv = Field(_Original.ApiKeyEnv ?? "", "e.g. OPENAI_API_KEY (the name, never the key)");
            _Harness = Field(_Original.Harness ?? "", "claude-code, codex, gemini, cursor, opencode, pi or mux");
            _Command = Field(_Original.Command ?? "", "executable that reads a prompt on stdin");
            _Form = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true, SubmitKey = KeyChord.Parse("ctrl+s"), ShowButtons = true, SubmitLabel = "Save", CancelLabel = "Cancel" };
            _Form.Add("Name", _Name, ValidateName);
            _Form.Add("Access", _AccessGroup, null);
            _Form.Add("Provider", _Provider, null);
            _Form.Add("Endpoint", _Endpoint, null);
            _Form.Add("Model", _Model, () => String.IsNullOrWhiteSpace(_Model.Value) ? "Enter a model name" : null);
            _Form.Add("Key variable", _KeyEnv, () => _KeyEnv.Value.Trim().StartsWith("sk-", StringComparison.Ordinal) ? "Enter the variable's name, not the key" : null);
            _Form.Add("Harness", _Harness, () => SelectedAccess() == "harness" && String.IsNullOrWhiteSpace(_Harness.Value) ? "Choose a harness" : null);
            _Form.Add("Command", _Command, () => SelectedAccess() == "command" && String.IsNullOrWhiteSpace(_Command.Value) ? "Enter a command" : null);
            _Form.SubmitRequested += (s, e) => Save();
            _Form.CancelRequested += (s, e) => _Shell.Back();
            LinesView note = new LinesView();
            note.SetText(new[] { "Only the key variable's name is stored, never the key." });
            ButtonRow buttons = new ButtonRow();
            buttons.Add("List models", () => _ = PickModelAsync(CancellationToken.None));
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Form), StackSize.Weighted(1, 10), Title)
                .Add(Pad.Of(buttons), StackSize.Fixed(1), null)
                .Add(Pad.Of(note), StackSize.Fixed(1), null);
        }

        /// <summary>
        /// The spec the form describes, without any key value.
        /// </summary>
        /// <returns>Spec.</returns>
        public SubjectSpec ToSpec()
        {
            SubjectSpec spec = _Original.Clone();
            spec.Access = SelectedAccess();
            spec.Provider = _Providers[Math.Max(0, _Provider.SelectedIndex)];
            spec.Endpoint = Blank(_Endpoint.Value);
            spec.Model = _Model.Value.Trim();
            spec.ApiKeyEnv = Blank(_KeyEnv.Value);
            spec.ApiKey = null;
            spec.Harness = Blank(_Harness.Value);
            spec.Command = Blank(_Command.Value);
            return spec;
        }

        /// <summary>
        /// List the models at the form's endpoint and put the chosen one into the form.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task PickModelAsync(CancellationToken token)
        {
            string? model = await ModelNamePicker.PickAsync(_Shell, ToSpec(), token).ConfigureAwait(false);
            if (model != null) _Shell.Post(() => _Model.Value = model);
        }

        /// <summary>
        /// Validate and store the subject. On success the screen goes back.
        /// </summary>
        /// <returns>True when saved.</returns>
        public bool Save()
        {
            if (_Form.ValidateAll().Count > 0) return false;
            string name = _Name.Value.Trim();
            try
            {
                _Shell.Context.Profiles.Save(name, ToSpec());
                if (_OriginalName != null && !String.Equals(_OriginalName, name, StringComparison.Ordinal)) _Shell.Context.Profiles.Delete(_OriginalName);
            }
            catch (ArgumentException ex)
            {
                _Shell.Notify(ex.Message, NotificationSeverity.Error);
                return false;
            }
            catch (IOException ex)
            {
                _Shell.Notify("Could not save: " + ex.Message, NotificationSeverity.Error);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                _Shell.Notify("Could not save: " + ex.Message, NotificationSeverity.Error);
                return false;
            }
            _Shell.Notify("Saved " + name + ".", NotificationSeverity.Success);
            Action<string>? h = Saved;
            if (h != null) h(name);
            _Shell.Back();
            return true;
        }

        /// <inheritdoc />
        public void OnShown()
        {
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            return false;
        }

        private string? ValidateName()
        {
            string name = _Name.Value.Trim();
            if (name.Length == 0) return "Enter a name";
            foreach (char c in name)
            {
                if (!(Char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_')) return "Use letters, digits, dots, dashes and underscores";
            }
            return null;
        }

        private string SelectedAccess()
        {
            return _Access[Math.Max(0, _AccessGroup.SelectedIndex)];
        }

        private static string? Blank(string value)
        {
            return String.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static RadioGroup Radio(string[] options, string selected)
        {
            RadioGroup group = new RadioGroup(options) { Orientation = RadioGroupOrientation.Horizontal };
            group.SelectedIndex = Math.Max(0, Array.IndexOf(options, selected));
            return group;
        }

        private static TextField Field(string value, string placeholder)
        {
            return new TextField { Value = value ?? "", Placeholder = placeholder, UseLineEditingKeys = true };
        }
    }
}
