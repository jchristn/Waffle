namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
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
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;

    /// <summary>
    /// New evaluation: a Wizard with the steps Subject (access, provider, endpoint, model, key variable, plus a list of
    /// models: saved, discovered at the endpoint or typed; mark several to run them all), Connection (one tiny request),
    /// Dimensions (checkbox tree with presets), Depth and limits, Judge, Sandbox (harness subjects only: names the
    /// sandbox location and asks for confirmation) and Review (the plan per model and the dry-run estimate). Start
    /// queues one run per model with a shared seed and opens the Runs screen.
    /// </summary>
    public class NewEvaluationWizardScreen : ITuiScreen
    {
        private static readonly string[] _Access = new[] { "api", "harness", "command" };
        private static readonly string[] _Providers = ApiProviderNames.All.ToArray();
        private static readonly string[] _Presets = new[] { "quick", "ranking", "full", "agent", "coding-agent", "integrity", "custom" };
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

        private readonly List<ModelChoice> _Choices = new List<ModelChoice>();
        private readonly DataTable<ModelChoice> _ModelTable = new DataTable<ModelChoice> { MultiSelect = true, KeySelector = c => c.Key, EmptyText = "No saved or discovered models. Type a model above, or press Discover.", StretchLastColumn = true };
        private readonly LinesView _ModelStatus = new LinesView();

        private readonly LinesView _ConnectionStatus;

        private readonly RadioGroup _Preset;
        private readonly CheckTree<SelectionNode> _Tree;
        private readonly List<SelectionNode> _Roots;

        private readonly RadioGroup _Depth;
        private readonly TextField _Concurrency;
        private readonly TextField _MaxCost;
        private readonly TextField _PriceInput;
        private readonly TextField _PriceOutput;
        private readonly TextField _Label;
        private readonly TextField _RunProfile;

        private readonly Form _JudgeForm;
        private readonly Checkbox _JudgeEnabled;
        private readonly RadioGroup _JudgeProvider;
        private readonly TextField _JudgeModel;
        private readonly TextField _JudgeKeyEnv;
        private readonly TextField _JudgeEndpoint;
        private readonly TextField _JudgePriceInput;
        private readonly TextField _JudgePriceOutput;
        private readonly Checkbox _LimitsWithoutJudge;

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
        /// The models offered on the Subject step, in display order.
        /// </summary>
        public IReadOnlyList<ModelChoice> Choices
        {
            get { return _Choices; }
        }

        /// <summary>
        /// The model list of the Subject step.
        /// </summary>
        public DataTable<ModelChoice> ModelTable
        {
            get { return _ModelTable; }
        }

        /// <summary>
        /// The status line under the model list (discovery results and hints).
        /// </summary>
        public string ModelStatus
        {
            get { return _ModelStatus.PlainText(); }
        }

        /// <summary>
        /// Build the wizard for one model.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="prefill">A saved subject to start from, or null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public NewEvaluationWizardScreen(WaffleTuiShell shell, SubjectSpec? prefill)
            : this(shell, prefill, null)
        {
        }

        /// <summary>
        /// Build the wizard with several models marked (for example from the Models screen). The form starts from the
        /// first one.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="models">Models to mark. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <returns>The wizard.</returns>
        public static NewEvaluationWizardScreen ForModels(WaffleTuiShell shell, IEnumerable<SubjectSpec> models)
        {
            CliGuard.NotNull(shell, nameof(shell));
            ArgumentNullException.ThrowIfNull(models);
            List<SubjectSpec> list = models.ToList();
            return new NewEvaluationWizardScreen(shell, FirstOrNull(list), list);
        }

        private NewEvaluationWizardScreen(WaffleTuiShell shell, SubjectSpec? prefill, IEnumerable<SubjectSpec>? marked)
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
            Form subject = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true, WrapFocus = false };
            subject.Add("Access", _AccessGroup, null);
            subject.Add("Provider", _Provider, null);
            subject.Add("Endpoint", _Endpoint, null);
            subject.Add("Model", _Model, () => String.IsNullOrWhiteSpace(_Model.Value) && _ModelTable.MarkedCount == 0 ? "Enter a model name or mark models below" : null);
            subject.Add("Key variable", _KeyEnv, null);
            subject.Add("Harness", _Harness, () => SelectedAccess() == "harness" && String.IsNullOrWhiteSpace(_Harness.Value) ? "Choose a harness" : null);
            subject.Add("Command", _Command, () => SelectedAccess() == "command" && String.IsNullOrWhiteSpace(_Command.Value) ? "Enter a command" : null);
            subject.Add("Save as", _SaveAs, null);

            _ModelTable.Column(new DataColumn<ModelChoice>("Model", c => c.Spec.Model) { Weight = 3, MinWidth = 10 })
                .Column(new DataColumn<ModelChoice>("Where", c => c.Spec.Access == "api" ? c.Spec.Provider + (String.IsNullOrWhiteSpace(c.Spec.Endpoint) ? "" : " " + c.Spec.Endpoint) : c.Spec.Access + " " + (c.Spec.Harness ?? c.Spec.Command ?? "")) { Weight = 4, MinWidth = 10 })
                .Column(new DataColumn<ModelChoice>("Source", c => c.Source == "saved" && c.Name.Length > 0 ? "saved: " + c.Name : c.Source) { Weight = 2, MinWidth = 8 });
            _ModelTable.MarkedChanged += (s, e) => UpdateModelStatus(null);
            ButtonRow modelButtons = new ButtonRow();
            modelButtons.Add("Add typed model", AddTypedModel);
            modelButtons.Add("Discover", () => _ = DiscoverAsync(CancellationToken.None));
            FramedStack subjectStep = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(Pad.Of(subject), StackSize.Weighted(3, 6), null)
                .Add(Pad.Of(_ModelTable), StackSize.Weighted(1, 3), null)
                .Add(Pad.Of(_ModelStatus), StackSize.Fixed(1), null)
                .Add(Pad.Of(modelButtons), StackSize.Fixed(1), null);
            foreach (string name in shell.Context.Profiles.List())
            {
                SubjectSpec? saved = shell.Context.Profiles.Get(name);
                if (saved != null) AddChoice(new ModelChoice { Spec = saved, Source = "saved", Name = name }, false);
            }
            if (marked != null)
            {
                foreach (SubjectSpec m in marked) AddChoice(new ModelChoice { Spec = m.Clone(), Source = "typed" }, true);
            }
            UpdateModelStatus(null);

            _ConnectionStatus = new LinesView();
            _ConnectionStatus.SetText(new[] { "Not checked yet. Press the button to send one tiny request.", "This step is optional." });
            ButtonRow checkButtons = new ButtonRow();
            checkButtons.Add("Check connection", () => _ = CheckConnectionAsync());
            FramedStack connection = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(Pad.Of(checkButtons), StackSize.Fixed(1), null)
                .Add(Pad.Of(_ConnectionStatus), StackSize.Weighted(1, 2), null);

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
                .Add(Pad.Of(_Preset), StackSize.Fixed(1), null)
                .Add(Pad.Of(_Tree), StackSize.Weighted(1, 4), null);

            _Depth = Radio(_Depths, initial.Depth);
            _Concurrency = Field(initial.Concurrency.ToString(CultureInfo.InvariantCulture), "1 to 64");
            _MaxCost = Field("", "optional, USD");
            _PriceInput = Field("", "USD per 1M input tokens, needed for a cost cap");
            _PriceOutput = Field("", "USD per 1M output tokens");
            _Label = Field("", "optional run label");
            _RunProfile = Field("", "optional: " + String.Join(", ", RunProfileFiles.OwnNames(shell.Context.Options.Env).Concat(RunProfileLibrary.Names).Distinct()) + " or a file");
            Form limits = new Form { LabelPlacement = FormLabelPlacement.Left, ShowFieldErrors = true };
            limits.Add("Depth", _Depth, null);
            limits.Add("Concurrency", _Concurrency, () => ParseConcurrency() == null ? "Enter a whole number from 1 to 64" : null);
            limits.Add("Cost cap", _MaxCost, () => String.IsNullOrWhiteSpace(_MaxCost.Value) || ParseCost() != null ? null : "Enter an amount in USD or leave it empty");
            // The first price field also refuses a cap that has no price, in this step and not after the start.
            limits.Add("Input price", _PriceInput, () => PriceProblem(_PriceInput) ?? (PriceProblem(_PriceOutput) == null ? Collect().CostProblem() : null));
            limits.Add("Output price", _PriceOutput, () => PriceProblem(_PriceOutput));
            limits.Add("Label", _Label, null);
            limits.Add("Run profile", _RunProfile, () => ProfileProblem());
            limits.SetFieldHint(6, "a run profile replaces the depth and the concurrency above");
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
            _JudgePriceInput = Field("", "USD per 1M input tokens, for its part of the cost cap");
            _JudgePriceOutput = Field("", "USD per 1M output tokens");
            _JudgeForm.Add("Input price", _JudgePriceInput, () => PriceProblem(_JudgePriceInput));
            _JudgeForm.Add("Output price", _JudgePriceOutput, () => PriceProblem(_JudgePriceOutput));
            _LimitsWithoutJudge = _JudgeForm.AddCheckbox("Leave the judge out of the cost cap and other limits", false);
            ButtonRow judgeButtons = new ButtonRow();
            judgeButtons.Add("List models", () => _ = PickJudgeModelAsync(CancellationToken.None));
            FramedStack judgeStep = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(Pad.Of(_JudgeForm), StackSize.Weighted(1, 6), null)
                .Add(Pad.Of(judgeButtons), StackSize.Fixed(1), null);

            _SandboxText = new LinesView();
            _SandboxConfirm = new Checkbox("I understand: the harness runs a real agent with real tools in these sandboxes", false);
            FramedStack sandbox = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(Pad.Of(_SandboxText), StackSize.Weighted(1, 3), null)
                .Add(Pad.Of(_SandboxConfirm), StackSize.Fixed(1), null);

            _Review = new LinesView();
            _Estimate = new LinesView();
            _Estimate.SetText(new[] { "Estimate: computing..." });
            FramedStack review = new FramedStack(SplitOrientation.Vertical) { ShowFrames = false }
                .Add(Pad.Of(_Review), StackSize.Weighted(1, 4), null)
                .Add(Pad.Of(_Estimate), StackSize.Fixed(3), null);

            List<WizardStep> steps = new List<WizardStep>
            {
                new WizardStep("Subject", subjectStep) { Validate = () => subject.Validate() },
                new WizardStep("Connection", connection) { Optional = true },
                new WizardStep("Dimensions", dimensions) { Validate = () => Collect().Selection.Count > 0 ? null : "Select at least one dimension" },
                new WizardStep("Depth and limits", limits) { Validate = () => limits.Validate() },
                new WizardStep("Judge", judgeStep) { Optional = true, Validate = () => _JudgeForm.Validate() },
                new WizardStep("Sandbox", sandbox) { IsApplicable = () => CollectAll().Any(d => d.Access == "harness"), Validate = () => _SandboxConfirm.Checked ? null : "Confirm to run a harness" },
                new WizardStep("Review", review) { Validate = () => { List<string> errors = CollectAll().SelectMany(d => d.Validate()).ToList(); return errors.Count > 0 ? errors[0] : null; } }
            };
            _Wizard = new Wizard(steps) { FinishLabel = "Start" };
            _Wizard.StepChanged += (s, e) => OnStepChanged(e.To);
            _Wizard.Finished += (s, e) => Start();
            _Wizard.Cancelled += (s, e) => _Shell.Back();
            _Root = new FramedStack(SplitOrientation.Vertical).Add(Pad.Of(_Wizard), StackSize.Weighted(1, 10), "New evaluation");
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
            d.PriceInput = ParsePrice(_PriceInput);
            d.PriceOutput = ParsePrice(_PriceOutput);
            d.Label = _Label.Value;
            d.RunProfileName = _RunProfile.Value.Trim();
            string? problem;
            d.Profile = LoadProfile(out problem);
            d.JudgeEnabled = _JudgeEnabled.Checked;
            d.JudgeProvider = _Providers[Math.Max(0, _JudgeProvider.SelectedIndex)];
            d.JudgeModel = _JudgeModel.Value;
            d.JudgeApiKeyEnv = _JudgeKeyEnv.Value;
            d.JudgeEndpoint = _JudgeEndpoint.Value;
            d.JudgePriceInput = ParsePrice(_JudgePriceInput);
            d.JudgePriceOutput = ParsePrice(_JudgePriceOutput);
            d.LimitsWithoutJudge = _LimitsWithoutJudge.Checked;
            d.HarnessConfirmed = _SandboxConfirm.Checked;
            d.SuiteDirectories = _Shell.Context.SuiteFolders;
            return d;
        }

        /// <summary>
        /// One draft per model to run: one per marked model (the form's settings with that model's subject), or the
        /// form's model alone when none is marked.
        /// </summary>
        /// <returns>Drafts, at least one.</returns>
        public List<EvaluationDraft> CollectAll()
        {
            EvaluationDraft common = Collect();
            List<ModelChoice> marked = MarkedChoices();
            if (marked.Count == 0) return new List<EvaluationDraft> { common };
            List<EvaluationDraft> drafts = new List<EvaluationDraft>();
            foreach (ModelChoice c in marked)
            {
                EvaluationDraft d = common.Clone();
                d.SaveAs = "";
                d.ApplySpec(c.Spec);
                drafts.Add(d);
            }
            return drafts;
        }

        /// <summary>
        /// The marked models, in list order.
        /// </summary>
        /// <returns>Choices.</returns>
        public List<ModelChoice> MarkedChoices()
        {
            HashSet<string> keys = new HashSet<string>(_ModelTable.MarkedKeys, StringComparer.Ordinal);
            return _Choices.Where(c => keys.Contains(c.Key)).ToList();
        }

        /// <summary>
        /// Add a model to the list, or mark it when it is already there. Call on the UI loop.
        /// </summary>
        /// <param name="choice">Model. Not null.</param>
        /// <param name="mark">Mark it for evaluation.</param>
        /// <returns>True when it was added; false when it was already listed.</returns>
        /// <exception cref="ArgumentNullException">Choice is null.</exception>
        public bool AddChoice(ModelChoice choice, bool mark)
        {
            ArgumentNullException.ThrowIfNull(choice);
            int index = _Choices.FindIndex(c => c.Key == choice.Key);
            bool added = index < 0;
            if (added)
            {
                _Choices.Add(choice);
                index = _Choices.Count - 1;
                _ModelTable.Bind(_Choices.ToList());
            }
            if (mark) _ModelTable.SetMarked(index, true);
            return added;
        }

        /// <summary>
        /// List the models served at the form's endpoint (GET /models) and add them to the list, unmarked. The request
        /// runs off the UI loop; the list updates on the UI loop.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DiscoverAsync(CancellationToken token)
        {
            EvaluationDraft draft = Collect();
            SubjectSpec spec = draft.ToSubjectSpec();
            if (spec.Access != "api")
            {
                _Shell.Post(() => UpdateModelStatus("Discovery needs API access."));
                return;
            }
            _Shell.Post(() => UpdateModelStatus("Listing models at " + (spec.Endpoint ?? spec.Provider + " default endpoint") + "..."));
            Func<string, string?> env = _Shell.Context.Options.Env.GetEnvironmentVariable;
            List<string> ids;
            try
            {
                ids = await Task.Run(() => ModelDiscovery.ListAsync(spec, env, token), token).ConfigureAwait(false);
            }
            catch (WaffleException ex)
            {
                string message = "Discovery failed: " + ex.Message;
                _Shell.Post(() => UpdateModelStatus(message));
                return;
            }
            catch (OperationCanceledException)
            {
                _Shell.Post(() => UpdateModelStatus("Discovery canceled."));
                return;
            }
            _Shell.Post(() =>
            {
                int added = 0;
                foreach (string id in ids)
                {
                    SubjectSpec found = spec.Clone();
                    found.Model = id;
                    if (AddChoice(new ModelChoice { Spec = found, Source = "discovered" }, false)) added++;
                }
                UpdateModelStatus("Found " + ids.Count.ToString(CultureInfo.InvariantCulture) + " models (" + added.ToString(CultureInfo.InvariantCulture) + " new). Space marks a model.");
            });
        }

        /// <summary>
        /// Fill in where the judge is reached.
        /// </summary>
        /// <param name="provider">Name of the API style. One of ApiProviderNames.All.</param>
        /// <param name="endpoint">Base URL, or empty for the default.</param>
        /// <exception cref="ArgumentException">There is no such API style.</exception>
        public void SetJudgeEndpoint(string provider, string? endpoint)
        {
            int index = Array.IndexOf(_Providers, provider);
            if (index < 0) throw new ArgumentException("Unknown provider.", nameof(provider));
            _JudgeProvider.SelectedIndex = index;
            _JudgeEndpoint.Value = endpoint ?? "";
        }

        /// <summary>
        /// List the models at the judge's endpoint and put the chosen one into the form, which turns the judge on.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task PickJudgeModelAsync(CancellationToken token)
        {
            EvaluationDraft draft = Collect();
            draft.JudgeEnabled = true;
            string? model = await ModelNamePicker.PickAsync(_Shell, draft.ToJudgeSpec()!, token).ConfigureAwait(false);
            if (model == null) return;
            _Shell.Post(() =>
            {
                _JudgeModel.Value = model;
                _JudgeEnabled.Checked = true;
            });
        }

        private void AddTypedModel()
        {
            SubjectSpec spec = Collect().ToSubjectSpec();
            if (String.IsNullOrWhiteSpace(spec.Model))
            {
                UpdateModelStatus("Type a model name in the Model field first.");
                return;
            }
            AddChoice(new ModelChoice { Spec = spec, Source = "typed" }, true);
            UpdateModelStatus(null);
        }

        private void UpdateModelStatus(string? message)
        {
            int marked = _ModelTable.MarkedCount;
            string text = message ?? (marked == 0
                ? "None marked: the Model field is evaluated. Space marks models to run several."
                : marked.ToString(CultureInfo.InvariantCulture) + " marked: one run each with one seed, so the reports compare.");
            _ModelStatus.SetText(new[] { text });
        }

        private static SubjectSpec? FirstOrNull(IEnumerable<SubjectSpec> models)
        {
            ArgumentNullException.ThrowIfNull(models);
            return models.FirstOrDefault();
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
                List<EvaluationDraft> drafts = CollectAll();
                _Review.SetText(ReviewLines(drafts));
                _Estimate.SetText(new[] { "Estimate: computing..." });
                _ = EstimateAsync(drafts[0], drafts.Count);
            }
        }

        /// <summary>
        /// The Review step's text for a set of drafts: the plan per model, the shared settings and any problems.
        /// </summary>
        /// <param name="drafts">Drafts, one per model. Not null.</param>
        /// <returns>Lines.</returns>
        public static List<string> ReviewLines(List<EvaluationDraft> drafts)
        {
            ArgumentNullException.ThrowIfNull(drafts);
            if (drafts.Count == 0) return new List<string>();
            List<string> lines = new List<string>();
            if (drafts.Count == 1)
            {
                lines.AddRange(drafts[0].Describe());
            }
            else
            {
                lines.Add(drafts.Count.ToString(CultureInfo.InvariantCulture) + " models, one run each. They share one seed and the settings below, so their reports compare:");
                for (int i = 0; i < drafts.Count; i++)
                {
                    EvaluationDraft d = drafts[i];
                    string where = d.Access == "api" ? d.Provider + (String.IsNullOrWhiteSpace(d.Endpoint) ? "" : " at " + d.Endpoint) : d.Access + " " + (d.Access == "harness" ? d.Harness : d.Command);
                    lines.Add("  " + (i + 1).ToString(CultureInfo.InvariantCulture) + ". Model: " + d.Model + ", " + where + (String.IsNullOrWhiteSpace(d.ApiKeyEnv) ? "" : ", key env:" + d.ApiKeyEnv));
                }
                string[] perModel = new[] { "Access:", "Provider:", "Harness:", "Command:", "Model:", "API key:" };
                lines.AddRange(drafts[0].Describe().Where(l => !perModel.Any(p => l.StartsWith(p, StringComparison.Ordinal))));
            }
            foreach (string e in drafts.SelectMany(d => d.Validate()).Distinct()) lines.Add("Problem: " + e);
            return lines;
        }

        private async Task EstimateAsync(EvaluationDraft draft, int models)
        {
            string text;
            try
            {
                EvaluationRequest request = draft.ToRequest();
                if (draft.JudgeEnabled) request.Judge = new DraftJudge(draft.JudgeModel, draft.ToJudgeOptions().Pricing);
                EvaluationPlan plan = await _Shell.Context.Evaluator.PlanAsync(request, CancellationToken.None).ConfigureAwait(false);
                text = "Estimate: " + plan.ApplicableCases.ToString(CultureInfo.InvariantCulture) + " cases, "
                    + plan.Trials.ToString(CultureInfo.InvariantCulture) + " trials, about "
                    + TuiText.Count(plan.EstimatedRequests) + " requests and "
                    + TuiText.Count(plan.EstimatedInputTokens + plan.EstimatedOutputTokens) + " tokens"
                    + (plan.EstimatedCostUsd == null ? "" : ", about " + CliText.Usd(plan.EstimatedCostUsd.Value))
                    + (plan.EstimatedJudgeRequests < 1 ? "" : ", and " + TuiText.Count(plan.EstimatedJudgeRequests) + " requests and " + TuiText.Count(plan.EstimatedJudgeInputTokens + plan.EstimatedJudgeOutputTokens) + " tokens of the judge" + (plan.EstimatedJudgeCostUsd == null ? "" : ", about " + CliText.Usd(plan.EstimatedJudgeCostUsd.Value)))
                    + (models > 1 ? " per model, " + models.ToString(CultureInfo.InvariantCulture) + " models." : ".");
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
            ConnectionCheck check = await ConnectionProbe.CheckAsync(_Shell.Context.BuildSubject, draft.ToSubjectSpec(), CancellationToken.None).ConfigureAwait(false);
            List<string> lines = check.Lines(draft.Model);
            _Shell.Post(() => _ConnectionStatus.SetText(lines));
        }

        /// <summary>
        /// Queue the runs (the wizard's Start button). Problems are shown as a notification and nothing is queued.
        /// </summary>
        public void Start()
        {
            EvaluationDraft draft = Collect();
            List<EvaluationDraft> drafts = CollectAll();
            List<string> errors = drafts.SelectMany(d => d.Validate()).ToList();
            if (errors.Count > 0)
            {
                _Shell.Notify(errors[0], NotificationSeverity.Error);
                return;
            }
            if (!String.IsNullOrWhiteSpace(draft.SaveAs) && !String.IsNullOrWhiteSpace(draft.Model))
            {
                SubjectSpec spec = draft.ToSubjectSpec();
                spec.ApiKey = null;
                spec.Headers = new List<string>();
                _Shell.Context.Profiles.Save(draft.SaveAs.Trim(), spec);
            }
            List<RunHandle> runs = _Shell.Runs.EnqueueBatch(drafts);
            _Shell.Navigate("runs");
            string seed = runs[0].Draft.Seed == null ? "" : " with seed " + runs[0].Draft.Seed!.Value.ToString(CultureInfo.InvariantCulture);
            _Shell.Notify(runs.Count == 1
                ? "Queued run " + runs[0].Id.ToString(CultureInfo.InvariantCulture) + " for " + runs[0].Model + seed + "."
                : "Queued " + runs.Count.ToString(CultureInfo.InvariantCulture) + " runs" + seed + ": " + String.Join(", ", runs.Select(r => r.Model)) + ".", NotificationSeverity.Success);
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

        /// <summary>
        /// The run profile field.
        /// </summary>
        public TextField RunProfileField
        {
            get { return _RunProfile; }
        }

        private string? ProfileProblem()
        {
            string? problem;
            LoadProfile(out problem);
            return problem;
        }

        private RunProfile? LoadProfile(out string? problem)
        {
            problem = null;
            if (String.IsNullOrWhiteSpace(_RunProfile.Value)) return null;
            try
            {
                return RunProfileFiles.Load(_Shell.Context.Options.Env, _RunProfile.Value.Trim());
            }
            catch (CliUsageException e)
            {
                problem = e.Message;
            }
            catch (IOException e)
            {
                problem = e.Message;
            }
            catch (UnauthorizedAccessException e)
            {
                problem = e.Message;
            }
            return null;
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
            if (text.Length > 0 && Decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value > 0 && value <= 1000000000m) return value;
            return null;
        }

        private static decimal? ParsePrice(TextField field)
        {
            decimal value;
            string text = field.Value.Trim().TrimStart('$');
            if (text.Length > 0 && Decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value >= 0 && value <= 1000000000m) return value;
            return null;
        }

        private static string? PriceProblem(TextField field)
        {
            return String.IsNullOrWhiteSpace(field.Value) || ParsePrice(field) != null ? null : "Enter a price in USD or leave it empty";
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
