namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Configuration;
    using Waffle.Judging;
    using Waffle.Subjects;

    /// <summary>
    /// The answers collected by the New evaluation wizard, and their mapping to a subject spec and an evaluation
    /// request. Holds environment variable names only, never key values.
    /// </summary>
    public class EvaluationDraft
    {
        private string _RunProfileName = "";
        private string _Access = "api";
        private string _Provider = "openai";
        private string _Endpoint = "";
        private string _Model = "";
        private string _ApiKeyEnv = "";
        private string _Harness = "";
        private string _Command = "";
        private List<string> _Selection = new List<string> { "quick" };
        private string _Depth = "standard";
        private int _Concurrency = 4;
        private decimal? _MaxCostUsd = null;
        private decimal? _JudgePriceInput = null;
        private decimal? _JudgePriceOutput = null;
        private decimal? _PriceInput = null;
        private decimal? _PriceOutput = null;
        private string _JudgeProvider = "openai";
        private string _JudgeEndpoint = "";
        private string _JudgeModel = "";
        private string _JudgeApiKeyEnv = "";
        private string _Label = "";
        private string _SaveAs = "";
        private List<string> _SuiteDirectories = new List<string>();

        /// <summary>
        /// api, harness or command. Default api.
        /// Not null.
        /// </summary>
        public string Access
        {
            get { return _Access; }
            set { _Access = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// openai, ollama, anthropic or gemini. Default openai.
        /// Not null.
        /// </summary>
        public string Provider
        {
            get { return _Provider; }
            set { _Provider = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Endpoint, or empty for the provider default.
        /// Not null.
        /// </summary>
        public string Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Model name.
        /// Not null.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Environment variable that holds the API key, or empty.
        /// Not null.
        /// </summary>
        public string ApiKeyEnv
        {
            get { return _ApiKeyEnv; }
            set { _ApiKeyEnv = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Harness adapter name, for harness access.
        /// Not null.
        /// </summary>
        public string Harness
        {
            get { return _Harness; }
            set { _Harness = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Command executable, for command access.
        /// Not null.
        /// </summary>
        public string Command
        {
            get { return _Command; }
            set { _Command = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Dimension selection items (presets, dimensions, sub-dimensions; "-" excludes). Default quick.
        /// Not null, and without null items.
        /// </summary>
        public List<string> Selection
        {
            get { return _Selection; }
            set { _Selection = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// quick, standard or thorough. Default standard.
        /// Not null.
        /// </summary>
        public string Depth
        {
            get { return _Depth; }
            set { _Depth = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Trials in flight, 1 to 64. Default 4.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = CliGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Cost cap in USD, or null.
        /// Minimum 0, maximum 1000000000. Default null.
        /// </summary>
        public decimal? MaxCostUsd
        {
            get { return _MaxCostUsd; }
            set { _MaxCostUsd = CliGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// Whether the cost cap and the limits of the run profile count only the tested model and not the judge. Default false.
        /// </summary>
        public bool LimitsWithoutJudge { get; set; } = false;

        /// <summary>
        /// Price of a million input tokens of the judge in USD, or null.
        /// Minimum 0, maximum 1000000000. Default null.
        /// </summary>
        public decimal? JudgePriceInput
        {
            get { return _JudgePriceInput; }
            set { _JudgePriceInput = CliGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// Price of a million output tokens of the judge in USD, or null.
        /// Minimum 0, maximum 1000000000. Default null.
        /// </summary>
        public decimal? JudgePriceOutput
        {
            get { return _JudgePriceOutput; }
            set { _JudgePriceOutput = CliGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// Price of a million input tokens in USD, or null.
        /// Minimum 0, maximum 1000000000. Default null.
        /// </summary>
        public decimal? PriceInput
        {
            get { return _PriceInput; }
            set { _PriceInput = CliGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// Price of a million output tokens in USD, or null.
        /// Minimum 0, maximum 1000000000. Default null.
        /// </summary>
        public decimal? PriceOutput
        {
            get { return _PriceOutput; }
            set { _PriceOutput = CliGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// True to configure a judge.
        /// </summary>
        public bool JudgeEnabled { get; set; } = false;

        /// <summary>
        /// Judge provider.
        /// Not null.
        /// </summary>
        public string JudgeProvider
        {
            get { return _JudgeProvider; }
            set { _JudgeProvider = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Judge endpoint, or empty.
        /// Not null.
        /// </summary>
        public string JudgeEndpoint
        {
            get { return _JudgeEndpoint; }
            set { _JudgeEndpoint = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Judge model.
        /// Not null.
        /// </summary>
        public string JudgeModel
        {
            get { return _JudgeModel; }
            set { _JudgeModel = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Environment variable that holds the judge API key, or empty.
        /// Not null.
        /// </summary>
        public string JudgeApiKeyEnv
        {
            get { return _JudgeApiKeyEnv; }
            set { _JudgeApiKeyEnv = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True once the user confirmed that a harness runs a real agent in sandboxes.
        /// </summary>
        public bool HarnessConfirmed { get; set; } = false;

        /// <summary>
        /// Run label, or empty.
        /// Not null.
        /// </summary>
        public string Label
        {
            get { return _Label; }
            set { _Label = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Name to save the subject under, or empty to not save it.
        /// Not null.
        /// </summary>
        public string SaveAs
        {
            get { return _SaveAs; }
            set { _SaveAs = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Folder harness sandboxes are created under, shown on the confirmation step; null means the system temp folder.
        /// </summary>
        public string? SandboxRoot { get; set; } = null;

        /// <summary>
        /// Suite folders loaded next to the built-in suites (the Settings screen's suite folders), as full paths.
        /// Not null, and without null items.
        /// </summary>
        public List<string> SuiteDirectories
        {
            get { return _SuiteDirectories; }
            set { _SuiteDirectories = CliGuard.NoNulls(value); }
        }

        /// <summary>
        /// Generation seed, or null for the library default. Runs started together share one seed so they compare.
        /// Any value is valid.
        /// </summary>
        public int? Seed { get; set; } = null;

        /// <summary>
        /// File or name of the run profile, as typed, or empty for none. Default empty. Not null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Value is null.</exception>
        public string RunProfileName
        {
            get { return _RunProfileName; }
            set { _RunProfileName = value ?? throw new ArgumentNullException(nameof(RunProfileName)); }
        }

        /// <summary>
        /// The loaded run profile, or null. With one, the depth and the concurrency of the draft are not used, and the
        /// profile's selection replaces an untouched quick selection. Shared between copies, never changed.
        /// </summary>
        public RunProfile? Profile { get; set; } = null;

        /// <summary>
        /// True when the dimensions come from the run profile.
        /// </summary>
        public bool SelectionFromProfile
        {
            get { return Profile != null && Profile.Selection != null && Selection.Count == 1 && Selection[0] == "quick"; }
        }

        /// <summary>
        /// A copy that shares nothing with this draft.
        /// </summary>
        /// <returns>Copy.</returns>
        public EvaluationDraft Clone()
        {
            EvaluationDraft d = (EvaluationDraft)MemberwiseClone();
            d.Selection = new List<string>(Selection);
            d.SuiteDirectories = new List<string>(SuiteDirectories);
            return d;
        }

        /// <summary>
        /// Case targets for the depth: quick at least 40 cases per dimension, standard 60, thorough 120 and 30 per
        /// sub-dimension.
        /// </summary>
        public CaseTargets Targets
        {
            get { return CaseTargets.ForDepth(DepthOrDefault(Depth)); }
        }

        /// <summary>
        /// Trials per case for the depth: quick 1, standard 3, thorough 5.
        /// </summary>
        public int Trials
        {
            get { return DepthCount(Depth); }
        }

        /// <summary>
        /// Fill the draft from a saved subject spec.
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <exception cref="ArgumentNullException">Spec is null.</exception>
        public void ApplySpec(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            Access = spec.Access;
            Provider = spec.Provider;
            Endpoint = spec.Endpoint ?? "";
            Model = spec.Model;
            ApiKeyEnv = spec.ApiKeyEnv ?? "";
            Harness = spec.Harness ?? "";
            Command = spec.Command ?? "";
        }

        /// <summary>
        /// The subject spec for the model under test.
        /// </summary>
        /// <returns>Spec without secret values.</returns>
        public SubjectSpec ToSubjectSpec()
        {
            SubjectSpec spec = new SubjectSpec();
            spec.Access = Access;
            spec.Provider = Provider;
            spec.Endpoint = String.IsNullOrWhiteSpace(Endpoint) ? null : Endpoint.Trim();
            spec.Model = Model.Trim();
            spec.ApiKeyEnv = String.IsNullOrWhiteSpace(ApiKeyEnv) ? null : ApiKeyEnv.Trim();
            spec.Harness = String.IsNullOrWhiteSpace(Harness) ? null : Harness.Trim();
            spec.Command = String.IsNullOrWhiteSpace(Command) ? null : Command.Trim();
            return spec;
        }

        /// <summary>
        /// The subject spec for the judge, or null when no judge is configured.
        /// </summary>
        /// <returns>Spec or null.</returns>
        public SubjectSpec? ToJudgeSpec()
        {
            if (!JudgeEnabled) return null;
            SubjectSpec spec = new SubjectSpec();
            spec.Access = "api";
            spec.Provider = JudgeProvider;
            spec.Endpoint = String.IsNullOrWhiteSpace(JudgeEndpoint) ? null : JudgeEndpoint.Trim();
            spec.Model = JudgeModel.Trim();
            spec.ApiKeyEnv = String.IsNullOrWhiteSpace(JudgeApiKeyEnv) ? null : JudgeApiKeyEnv.Trim();
            return spec;
        }

        /// <summary>
        /// The options of the judge of this draft.
        /// </summary>
        /// <returns>Options.</returns>
        public JudgeOptions ToJudgeOptions()
        {
            return new JudgeOptions { SubjectModel = Model, Pricing = new PricingSettings { InputPerMillionTokens = JudgePriceInput, OutputPerMillionTokens = JudgePriceOutput } };
        }

        /// <summary>
        /// The evaluation request, without subject or judge (the caller attaches them).
        /// </summary>
        /// <returns>Request.</returns>
        public EvaluationRequest ToRequest()
        {
            EvaluationRequest request = new EvaluationRequest();
            request.Profile = Profile;
            if (!SelectionFromProfile) request.Dimensions = new List<string>(Selection);
            if (Profile == null)
            {
                request.Targets = Targets;
                request.Trials = Trials;
                request.Concurrency = Concurrency;
            }
            request.MaxCostUsd = MaxCostUsd;
            if (LimitsWithoutJudge) request.LimitsIncludeJudge = false;
            request.Pricing = new PricingSettings { InputPerMillionTokens = PriceInput, OutputPerMillionTokens = PriceOutput };
            request.Label = String.IsNullOrWhiteSpace(Label) ? null : Label.Trim();
            request.SandboxRoot = SandboxRoot;
            request.SuiteDirectories = new List<string>(SuiteDirectories);
            request.Seed = Seed;
            request.CommandLine = "waffle tui";
            return request;
        }

        /// <summary>
        /// The options of 'waffle run' that give the same run, stored in its journal so that 'waffle resume' can continue
        /// it. The seed is not among them, the journal has it.
        /// </summary>
        /// <param name="resultsDirectory">Folder for the reports, or null.</param>
        /// <returns>Arguments.</returns>
        public ParsedArguments ToArguments(string? resultsDirectory)
        {
            List<string> args = new List<string>();
            void Add(string option, string? value)
            {
                if (!String.IsNullOrWhiteSpace(value)) args.Add(option + "=" + value.Trim());
            }

            Add("--model", Model);
            Add("--access", Access);
            if (Access == "api") Add("--provider", Provider);
            Add("--endpoint", Endpoint);
            Add("--api-key-env", ApiKeyEnv);
            Add("--harness", Harness);
            Add("--command", Command);
            if (!SelectionFromProfile) Add("--dimensions", String.Join(",", Selection));
            if (Profile != null) Add("--run-profile", RunProfileName);
            else
            {
                Add("--depth", DepthOrDefault(Depth));
                Add("--concurrency", Concurrency.ToString(CultureInfo.InvariantCulture));
            }
            if (JudgeEnabled)
            {
                Add("--judge-model", JudgeModel);
                Add("--judge-provider", JudgeProvider);
                Add("--judge-endpoint", JudgeEndpoint);
                Add("--judge-api-key-env", JudgeApiKeyEnv);
                Add("--judge-price-input", JudgePriceInput?.ToString(CultureInfo.InvariantCulture));
                Add("--judge-price-output", JudgePriceOutput?.ToString(CultureInfo.InvariantCulture));
            }
            Add("--max-cost-usd", MaxCostUsd?.ToString(CultureInfo.InvariantCulture));
            if (LimitsWithoutJudge) args.Add("--limits-without-judge");
            Add("--price-input", PriceInput?.ToString(CultureInfo.InvariantCulture));
            Add("--price-output", PriceOutput?.ToString(CultureInfo.InvariantCulture));
            Add("--label", Label);
            foreach (string dir in SuiteDirectories) Add("--suite-dir", dir);
            Add("--results-dir", resultsDirectory);
            return ArgumentParser.Parse(args, OptionTables.Run(), 0);
        }

        /// <summary>
        /// Check the draft before starting.
        /// </summary>
        /// <returns>Problems, empty when the draft can run.</returns>
        public List<string> Validate()
        {
            List<string> errors = new List<string>();
            if (String.IsNullOrWhiteSpace(Model)) errors.Add("Enter a model name.");
            if (Access == "harness" && String.IsNullOrWhiteSpace(Harness)) errors.Add("Choose a harness.");
            if (Access == "command" && String.IsNullOrWhiteSpace(Command)) errors.Add("Enter the command to run.");
            if (Access == "harness" && !HarnessConfirmed) errors.Add("Confirm the harness sandbox step.");
            if (Selection.Count < 1 || Selection.All(s => s.StartsWith("-", StringComparison.Ordinal))) errors.Add("Select at least one dimension.");
            if (Concurrency < 1 || Concurrency > 64) errors.Add("Concurrency must be between 1 and 64.");
            if (!String.IsNullOrWhiteSpace(RunProfileName) && Profile == null) errors.Add("The run profile " + RunProfileName + " cannot be used. Check it with 'waffle run-profile validate'.");
            if (JudgeEnabled && String.IsNullOrWhiteSpace(JudgeModel)) errors.Add("Enter a judge model or turn the judge off.");
            string? cost = CostProblem();
            if (cost != null) errors.Add(cost);
            return errors;
        }

        /// <summary>
        /// Why the cost cap, or one in the run profile, cannot work: without a price nobody knows what a request costs.
        /// </summary>
        /// <returns>Problem, or null.</returns>
        public string? CostProblem()
        {
            if (PriceInput != null || PriceOutput != null) return null;
            if (MaxCostUsd != null) return "A cost cap needs the input price, the output price or both.";
            return Profile != null && RunProfileJson.Serialize(Profile).Contains("\"maxCostUsd\"", StringComparison.Ordinal) ? "The run profile " + RunProfileName + " limits the cost. That needs the input price, the output price or both." : null;
        }

        /// <summary>
        /// Plain lines that describe the draft, for the review step.
        /// </summary>
        /// <returns>Label and value pairs as "Label: value".</returns>
        public List<string> Describe()
        {
            List<string> lines = new List<string>();
            lines.Add("Access: " + Access);
            if (Access == "api") lines.Add("Provider: " + Provider + (String.IsNullOrWhiteSpace(Endpoint) ? "" : " at " + Endpoint));
            if (Access == "harness") lines.Add("Harness: " + Harness);
            if (Access == "command") lines.Add("Command: " + Command);
            lines.Add("Model: " + Model);
            lines.Add("API key: " + (String.IsNullOrWhiteSpace(ApiKeyEnv) ? "none or WAFFLE_API_KEY" : "env:" + ApiKeyEnv));
            lines.Add("Dimensions: " + (SelectionFromProfile ? String.Join(",", Profile!.Selection!) + " (from the run profile)" : String.Join(",", Selection)));
            if (SuiteDirectories.Count > 0) lines.Add("Suite folders: " + String.Join("; ", SuiteDirectories));
            if (Profile != null)
            {
                lines.Add("Run profile: " + RunProfileName + (String.IsNullOrWhiteSpace(Profile.Description) ? "" : " (" + Profile.Description + ")"));
                lines.Add("Depth and concurrency: from the run profile");
                if (ProfileSteps.Enabled(Profile, RunStepEnum.Performance)) lines.Add("Performance step: " + (Access == "harness" ? "does not run, a harness sends no single requests" : "runs after the cases"));
                if (ProfileSteps.Enabled(Profile, RunStepEnum.Packs)) lines.Add("Packs step: does not run in the TUI, use 'waffle run' with --allow-commands");
            }
            CaseTargets t = Targets;
            if (Profile == null) lines.Add("Depth: " + Depth + " (at least " + t.MinPerDimension.ToString(CultureInfo.InvariantCulture) + " cases per dimension"
                + (t.MinPerSubDimension > 0 ? " and " + t.MinPerSubDimension.ToString(CultureInfo.InvariantCulture) + " per sub-dimension" : "")
                + ", " + Trials.ToString(CultureInfo.InvariantCulture) + " trials each)");
            if (Profile == null) lines.Add("Concurrency: " + Concurrency.ToString(CultureInfo.InvariantCulture));
            lines.Add("Cost cap: " + (MaxCostUsd == null ? "none" : CliText.Usd(MaxCostUsd.Value) + (!JudgeEnabled ? "" : LimitsWithoutJudge ? ", without the judge" : ", the judge included")));
            if (PriceInput != null || PriceOutput != null)
                lines.Add("Prices per 1M tokens: " + (PriceInput == null ? "no input price" : CliText.Usd(PriceInput.Value) + " input") + ", " + (PriceOutput == null ? "no output price" : CliText.Usd(PriceOutput.Value) + " output"));
            lines.Add("Judge: " + (JudgeEnabled ? JudgeProvider + " " + JudgeModel : "none (rubric checks not graded)"));
            if (JudgeEnabled && (JudgePriceInput != null || JudgePriceOutput != null))
                lines.Add("Judge prices per 1M tokens: " + (JudgePriceInput == null ? "no input price" : CliText.Usd(JudgePriceInput.Value) + " input") + ", " + (JudgePriceOutput == null ? "no output price" : CliText.Usd(JudgePriceOutput.Value) + " output"));
            else if (JudgeEnabled && MaxCostUsd != null && !LimitsWithoutJudge) lines.Add("Note: without prices of the judge the cost cap cannot count it.");
            if (!String.IsNullOrWhiteSpace(Label)) lines.Add("Label: " + Label);
            return lines;
        }

        /// <summary>
        /// A known depth name, or standard.
        /// </summary>
        /// <param name="depth">Depth name or null.</param>
        /// <returns>quick, standard or thorough.</returns>
        public static string DepthOrDefault(string? depth)
        {
            string d = (depth ?? "").ToLowerInvariant();
            return d == "quick" || d == "thorough" ? d : "standard";
        }

        /// <summary>
        /// Trials per case for a depth name.
        /// </summary>
        /// <param name="depth">quick, standard or thorough.</param>
        /// <returns>1, 3 or 5 (3 for an unknown name).</returns>
        public static int DepthCount(string? depth)
        {
            switch ((depth ?? "").ToLowerInvariant())
            {
                case "quick": return 1;
                case "thorough": return 5;
                default: return 3;
            }
        }
    }
}
