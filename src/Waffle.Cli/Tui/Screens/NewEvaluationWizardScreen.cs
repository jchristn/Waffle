namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Exceptions;
    using Waffle.Subjects;

    /// <summary>
    /// New evaluation: a Wizard with the steps Subject (access, provider, endpoint, model, key variable), Connection
    /// (one tiny request), Dimensions (checkbox tree with presets), Depth and limits, Judge, Sandbox (harness subjects
    /// only: names the sandbox location and asks for confirmation) and Review (with the dry-run estimate). Finish
    /// starts the run on the Live run screen.
    /// </summary>
    public class NewEvaluationWizardScreen : ITuiScreen
    {
        private static readonly string[] _Access = new[] { "api", "harness", "command" };
        private static readonly string[] _Providers = new[] { "openai", "anthropic", "gemini" };
        private static readonly string[] _Presets = new[] { "quick", "full", "agent", "integrity", "custom" };
        private static readonly string[] _Depths = new[] { "quick", "standard", "thorough" };

        private readonly WaffleTuiShell _Shell;
        private readonly Wizard _Wizard;
        private readonly FramedStack _Root;

        private readonly RadioGroup _AccessGroup;
        private readonly RadioGroup _Provider;
        private readonly TextField _Endpoint;
        private readonly TextField _Model;
        private readonly TextField _KeyEnv;
        private readonly TextField _Harness;
        private readonly TextField _Command;
        private readonly TextField _SaveAs;

        private readonly LinesView _ConnectionStatus;

        private readonly RadioGroup _Preset;
        private readonly CheckTree<SelectionNode> _Tree;
        private readonly List<SelectionNode> _Roots;

        private readonly RadioGroup _Depth;
        private readonly TextField _Concurrency;
        private readonly TextField _MaxCost;
        private readonly TextField _Label;

        private readonly Form _JudgeForm;
        private readonly Checkbox _JudgeEnabled;
        private readonly RadioGroup _JudgeProvider;
        private readonly TextField _JudgeModel;
        private readonly TextField _JudgeKeyEnv;
        private readonly TextField _JudgeEndpoint;

        private readonly LinesView _SandboxText;
        private readonly Checkbox _SandboxConfirm;

        private readonly LinesView _Review;
        private readonly LinesView _Estimate;
        private bool _ApplyingPreset = false;

        /// <inheritdoc />
        public string Title
        {
            get { return "New evaluation"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The wizard.
        /// </summary>
        public Wizard Wizard
        {
            get { return _Wizard; }
        }

        /// <summary>
        /// Index of the Review step.
        /// </summary>
        public int ReviewStepIndex
        {
            get { return _Wizard.Steps.Count - 1; }
        }

        /// <summary>
        /// Build the wizard.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="prefill">A saved subject to start from, or null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public NewEvaluationWizardScreen(WaffleTuiShell shell, SubjectSpec? prefill)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            EvaluationDraft initial = new EvaluationDraft();
            initial.Depth = shell.Context.Settings.DefaultDepth;
            if (prefill != null) initial.ApplySpec(prefill);

            _AccessGroup = Radio(_Access, initial.Access);
            _Provider = Radio(_Providers, initial.Provider);
            _Endpoint = Field(initial.Endpoint, "provider default, e.g. http://127.0.0.1:11434/v1");
            _Model = Field(initial.Model, "model name");
            _KeyEnv = Field(initial.ApiKeyEnv, "e.g. OPENAI_API_KEY (the name, never the key)");
            _Harness = Field(initial.Harness, "claude-code, codex, gemini, cursor, opencode, pi or mux");
            _Command = Field(initial.Command, "executable that reads a prompt on stdin");
            _SaveAs = Field("", "optional: save this subject under a name");
            Form subject = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true };
            subject.Add("Access", _AccessGroup, null);
            subject.Add("Provider", _Provider, null);
            subject.Add("Endpoint", _Endpoint, null);
            subject.Add("Model", _Model, () => String.IsNullOrWhiteSpace(_Model.Value) ? "Enter a model name" : null);
            subject.Add("Key variable", _KeyEnv, null);
            subject.Add("Harness", _Harness, () => SelectedAccess() == "harness" && String.IsNullOrWhiteSpace(_Harness.Value) ? "Choose a harness" : null);
            subject.Add("Command", _Command, () => SelectedAccess() == "command" && String.IsNullOrWhiteSpace(_Command.Value) ? "Enter a command" : null);
            subject.Add("Save as", _SaveAs, null);

            _ConnectionStatus = new LinesView();
            _ConnectionStatus.SetText(new[] { "Not checked yet. Press the button to send one tiny request.", "This step is optional." });
            ButtonRow checkButtons = new ButtonRow();
            checkButtons.Add("Check connection", () => _ = CheckConnectionAsync());
            FramedStack connection = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(checkButtons, StackSize.Fixed(1), null)
                .Add(_ConnectionStatus, StackSize.Weighted(1, 2), null);

            _Roots = BuildRoots();
            _Preset = Radio(_Presets, "quick");
            _Tree = new CheckTree<SelectionNode>(_Roots, n => n.Children, n => n.Id + "  " + n.Label, n => n.Children.Count > 0, null);
            ApplyPreset("quick");
            _Preset.SelectionChanged += (s, e) =>
            {
                string preset = _Presets[Math.Max(0, _Preset.SelectedIndex)];
                if (preset != "custom") ApplyPreset(preset);
            };
            _Tree.CheckChanged += () =>
            {
                if (!_ApplyingPreset) _Preset.SelectedIndex = Array.IndexOf(_Presets, "custom");
            };
            FramedStack dimensions = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(_Preset, StackSize.Fixed(1), null)
                .Add(_Tree, StackSize.Weighted(1, 4), null);

            _Depth = Radio(_Depths, initial.Depth);
            _Concurrency = Field(initial.Concurrency.ToString(CultureInfo.InvariantCulture), "1 to 64");
            _MaxCost = Field("", "optional, USD");
            _Label = Field("", "optional run label");
            Form limits = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true };
            limits.Add("Depth", _Depth, null);
            limits.Add("Concurrency", _Concurrency, () => ParseConcurrency() == null ? "Enter a whole number from 1 to 64" : null);
            limits.Add("Cost cap", _MaxCost, () => String.IsNullOrWhiteSpace(_MaxCost.Value) || ParseCost() != null ? null : "Enter an amount in USD or leave it empty");
            limits.Add("Label", _Label, null);
            limits.SetFieldHint(0, "quick: 1 variant x 1 trial, standard: 3 x 3, thorough: 5 x 5");

            _JudgeForm = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true };
            _JudgeEnabled = _JudgeForm.AddCheckbox("Use a judge for rubric checks", false);
            _JudgeProvider = Radio(_Providers, "openai");
            _JudgeModel = Field("", "judge model, ideally from another family");
            _JudgeKeyEnv = Field("", "e.g. OPENAI_API_KEY");
            _JudgeEndpoint = Field("", "provider default");
            _JudgeForm.Add("Provider", _JudgeProvider, null);
            _JudgeForm.Add("Model", _JudgeModel, () => _JudgeEnabled.Checked && String.IsNullOrWhiteSpace(_JudgeModel.Value) ? "Enter a judge model" : null);
            _JudgeForm.Add("Key variable", _JudgeKeyEnv, null);
            _JudgeForm.Add("Endpoint", _JudgeEndpoint, null);

            _SandboxText = new LinesView();
            _SandboxConfirm = new Checkbox("I understand: the harness runs a real agent with real tools in these sandboxes", false);
            FramedStack sandbox = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(_SandboxText, StackSize.Weighted(1, 3), null)
                .Add(_SandboxConfirm, StackSize.Fixed(1), null);

            _Review = new LinesView();
            _Estimate = new LinesView();
            _Estimate.SetText(new[] { "Estimate: computing..." });
            FramedStack review = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(_Review, StackSize.Weighted(1, 4), null)
                .Add(_Estimate, StackSize.Fixed(2), null);

            List<WizardStep> steps = new List<WizardStep>
            {
                new WizardStep("Subject", subject) { Validate = () => subject.Validate() },
                new WizardStep("Connection", connection) { Optional = true },
                new WizardStep("Dimensions", dimensions) { Validate = () => Collect().Selection.Count > 0 ? null : "Select at least one dimension" },
                new WizardStep("Depth and limits", limits) { Validate = () => limits.Validate() },
                new WizardStep("Judge", _JudgeForm) { Optional = true, Validate = () => _JudgeForm.Validate() },
                new WizardStep("Sandbox", sandbox) { IsApplicable = () => SelectedAccess() == "harness", Validate = () => _SandboxConfirm.Checked ? null : "Confirm to run a harness" },
                new WizardStep("Review", review) { Validate = () => { List<string> errors = Collect().Validate(); return errors.Count > 0 ? errors[0] : null; } }
            };
            _Wizard = new Wizard(steps) { FinishLabel = "Start" };
            _Wizard.StepChanged += (s, e) => OnStepChanged(e.To);
            _Wizard.Finished += (s, e) => Start();
            _Wizard.Cancelled += (s, e) => _Shell.Back();
            _Root = new FramedStack(SplitOrientation.Vertical).Add(_Wizard, StackSize.Weighted(1, 10), "New evaluation");
        }

        /// <summary>
        /// Read every answer into a draft.
        /// </summary>
        /// <returns>Draft.</returns>
        public EvaluationDraft Collect()
        {
            EvaluationDraft d = new EvaluationDraft();
            d.Access = SelectedAccess();
            d.Provider = _Providers[Math.Max(0, _Provider.SelectedIndex)];
            d.Endpoint = _Endpoint.Value;
            d.Model = _Model.Value;
            d.ApiKeyEnv = _KeyEnv.Value;
            d.Harness = _Harness.Value;
            d.Command = _Command.Value;
            d.SaveAs = _SaveAs.Value;
            d.Selection = SelectionItems();
            d.Depth = _Depths[Math.Max(0, _Depth.SelectedIndex)];
            d.Concurrency = ParseConcurrency() ?? 4;
            d.MaxCostUsd = ParseCost();
            d.Label = _Label.Value;
            d.JudgeEnabled = _JudgeEnabled.Checked;
            d.JudgeProvider = _Providers[Math.Max(0, _JudgeProvider.SelectedIndex)];
            d.JudgeModel = _JudgeModel.Value;
            d.JudgeApiKeyEnv = _JudgeKeyEnv.Value;
            d.JudgeEndpoint = _JudgeEndpoint.Value;
            d.HarnessConfirmed = _SandboxConfirm.Checked;
            return d;
        }

        /// <summary>
        /// The dimension selection as items: the preset name when the checks match a preset, otherwise the checked
        /// dimensions and sub-dimensions, with "-id" for sub-dimensions unchecked under a checked dimension.
        /// </summary>
        /// <returns>Selection items.</returns>
        public List<string> SelectionItems()
        {
            List<string> included = _Tree.IncludedRoots().Select(n => n.Id).ToList();
            List<string> holes = _Tree.ExcludedHoles().Select(n => n.Id).ToList();
            if (holes.Count == 0)
            {
                foreach (string preset in DimensionCatalog.PresetNames)
                {
                    List<string>? dims = DimensionCatalog.GetPreset(preset);
                    if (dims != null && dims.Count == included.Count && dims.All(included.Contains)) return new List<string> { preset };
                }
            }
            List<string> items = new List<string>(included);
            items.AddRange(holes.Select(h => "-" + h));
            return items;
        }

        /// <inheritdoc />
        public void OnShown()
        {
            OnStepChanged(_Wizard.CurrentIndex);
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            _Wizard.Cancel();
            return true;
        }

        private void OnStepChanged(int index)
        {
            if (index < 0 || index >= _Wizard.Steps.Count) return;
            string title = _Wizard.Steps[index].Title;
            if (title == "Sandbox")
            {
                string root = Collect().SandboxRoot ?? Path.GetTempPath();
                _SandboxText.SetText(new[]
                {
                    "The " + (String.IsNullOrWhiteSpace(_Harness.Value) ? "harness" : _Harness.Value.Trim()) + " harness will run a real agent with real tools.",
                    "Each trial runs in a fresh sandbox folder under:",
                    "  " + root,
                    "Never in the current directory. Sandboxes are deleted after each trial.",
                    "A harness result measures the model and the harness together."
                });
            }
            else if (title == "Review")
            {
                EvaluationDraft draft = Collect();
                List<string> lines = draft.Describe();
                List<string> errors = draft.Validate();
                foreach (string e in errors) lines.Add("Problem: " + e);
                _Review.SetText(lines);
                _Estimate.SetText(new[] { "Estimate: computing..." });
                _ = EstimateAsync(draft);
            }
        }

        private async Task EstimateAsync(EvaluationDraft draft)
        {
            string text;
            try
            {
                EvaluationRequest request = draft.ToRequest();
                EvaluationPlan plan = await _Shell.Context.Evaluator.PlanAsync(request, CancellationToken.None).ConfigureAwait(false);
                text = "Estimate: " + plan.ApplicableCases.ToString(CultureInfo.InvariantCulture) + " cases, "
                    + plan.Trials.ToString(CultureInfo.InvariantCulture) + " trials, about "
                    + TuiText.Count(plan.EstimatedRequests) + " requests and "
                    + TuiText.Count(plan.EstimatedInputTokens + plan.EstimatedOutputTokens) + " tokens"
                    + (plan.EstimatedCostUsd == null ? "." : ", about $" + plan.EstimatedCostUsd.Value.ToString("0.00", CultureInfo.InvariantCulture) + ".");
            }
            catch (WaffleException ex)
            {
                text = "Estimate unavailable: " + ex.Message;
            }
            string final = text;
            _Shell.Post(() => _Estimate.SetText(new[] { final }));
        }

        private async Task CheckConnectionAsync()
        {
            EvaluationDraft draft = Collect();
            _Shell.Post(() => _ConnectionStatus.SetText(new[] { "Checking " + draft.Model + "..." }));
            List<string> lines = new List<string>();
            try
            {
                SubjectBuildResult built = _Shell.Context.BuildSubject(draft.ToSubjectSpec());
                using (ISubject? subject = built.Subject)
                {
                    if (subject == null) throw new WaffleConfigurationException("The subject could not be built.");
                    SubjectRequest request = new SubjectRequest();
                    request.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Reply with the single word OK." });
                    request.Sampling = new SamplingSettings { MaxTokens = 16 };
                    Stopwatch sw = Stopwatch.StartNew();
                    using (CancellationTokenSource cts = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                    {
                        SubjectResponse response = await subject.SendAsync(request, cts.Token).ConfigureAwait(false);
                        sw.Stop();
                        lines.Add("Connected in " + sw.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms.");
                        lines.Add("Model: " + draft.Model + ", served model: " + (response.ServedModel ?? "not reported"));
                        lines.Add("Tool support: " + (subject.Capabilities.SimulatedTools ? "native tool calling" : subject.Capabilities.SandboxTools ? "sandbox tools" : "none"));
                        lines.Add("Reply: " + TuiText.Truncate(response.Content, 60));
                    }
                }
                foreach (string w in built.Warnings) lines.Add("Warning: " + w);
            }
            catch (WaffleException ex)
            {
                lines.Add("Check failed: " + ex.Message);
            }
            catch (OperationCanceledException)
            {
                lines.Add("Check failed: no reply within 60 seconds.");
            }
            _Shell.Post(() => _ConnectionStatus.SetText(lines));
        }

        private void Start()
        {
            EvaluationDraft draft = Collect();
            List<string> errors = draft.Validate();
            if (errors.Count > 0)
            {
                _Shell.Notify(errors[0], NotificationSeverity.Error);
                return;
            }
            if (!String.IsNullOrWhiteSpace(draft.SaveAs))
            {
                SubjectSpec spec = draft.ToSubjectSpec();
                spec.ApiKey = null;
                spec.Headers = new List<string>();
                _Shell.Context.Profiles.Save(draft.SaveAs.Trim(), spec);
            }
            LiveRunScreen live = new LiveRunScreen(_Shell, draft);
            _Shell.Replace(live);
            live.Start();
        }

        private void ApplyPreset(string preset)
        {
            List<string>? dims = DimensionCatalog.GetPreset(preset);
            if (dims == null) return;
            _ApplyingPreset = true;
            try
            {
                foreach (SelectionNode root in _Roots) _Tree.SetExplicit(root, dims.Contains(root.Id));
            }
            finally
            {
                _ApplyingPreset = false;
            }
        }

        private string SelectedAccess()
        {
            return _Access[Math.Max(0, _AccessGroup.SelectedIndex)];
        }

        private int? ParseConcurrency()
        {
            int value;
            if (Int32.TryParse(_Concurrency.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= 1 && value <= 64) return value;
            return null;
        }

        private decimal? ParseCost()
        {
            decimal value;
            string text = _MaxCost.Value.Trim().TrimStart('$');
            if (text.Length > 0 && Decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value > 0) return value;
            return null;
        }

        private static List<SelectionNode> BuildRoots()
        {
            return DimensionCatalog.Dimensions.Select(d => new SelectionNode { Id = d.Id, Label = d.Name }).ToList();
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
