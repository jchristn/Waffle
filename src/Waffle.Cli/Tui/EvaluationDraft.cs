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
    using Waffle.Subjects;

    /// <summary>
    /// The answers collected by the New evaluation wizard, and their mapping to a subject spec and an evaluation
    /// request. Holds environment variable names only, never key values.
    /// </summary>
    public class EvaluationDraft
    {
        private string _RunProfileName = "";

        /// <summary>
        /// api, harness or command. Default api.
        /// </summary>
        public string Access { get; set; } = "api";

        /// <summary>
        /// openai, anthropic or gemini. Default openai.
        /// </summary>
        public string Provider { get; set; } = "openai";

        /// <summary>
        /// Endpoint, or empty for the provider default.
        /// </summary>
        public string Endpoint { get; set; } = "";

        /// <summary>
        /// Model name.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Environment variable that holds the API key, or empty.
        /// </summary>
        public string ApiKeyEnv { get; set; } = "";

        /// <summary>
        /// Harness adapter name, for harness access.
        /// </summary>
        public string Harness { get; set; } = "";

        /// <summary>
        /// Command executable, for command access.
        /// </summary>
        public string Command { get; set; } = "";

        /// <summary>
        /// Dimension selection items (presets, dimensions, sub-dimensions; "-" excludes). Default quick.
        /// </summary>
        public List<string> Selection { get; set; } = new List<string> { "quick" };

        /// <summary>
        /// quick, standard or thorough. Default standard.
        /// </summary>
        public string Depth { get; set; } = "standard";

        /// <summary>
        /// Trials in flight, 1 to 64. Default 4.
        /// </summary>
        public int Concurrency { get; set; } = 4;

        /// <summary>
        /// Cost cap in USD, or null.
        /// </summary>
        public decimal? MaxCostUsd { get; set; } = null;

        /// <summary>
        /// True to configure a judge.
        /// </summary>
        public bool JudgeEnabled { get; set; } = false;

        /// <summary>
        /// Judge provider.
        /// </summary>
        public string JudgeProvider { get; set; } = "openai";

        /// <summary>
        /// Judge endpoint, or empty.
        /// </summary>
        public string JudgeEndpoint { get; set; } = "";

        /// <summary>
        /// Judge model.
        /// </summary>
        public string JudgeModel { get; set; } = "";

        /// <summary>
        /// Environment variable that holds the judge API key, or empty.
        /// </summary>
        public string JudgeApiKeyEnv { get; set; } = "";

        /// <summary>
        /// True once the user confirmed that a harness runs a real agent in sandboxes.
        /// </summary>
        public bool HarnessConfirmed { get; set; } = false;

        /// <summary>
        /// Run label, or empty.
        /// </summary>
        public string Label { get; set; } = "";

        /// <summary>
        /// Name to save the subject under, or empty to not save it.
        /// </summary>
        public string SaveAs { get; set; } = "";

        /// <summary>
        /// Folder harness sandboxes are created under, shown on the confirmation step; null means the system temp folder.
        /// </summary>
        public string? SandboxRoot { get; set; } = null;

        /// <summary>
        /// Suite folders loaded next to the built-in suites (the Settings screen's suite folders), as full paths.
        /// </summary>
        public List<string> SuiteDirectories { get; set; } = new List<string>();

        /// <summary>
        /// Generation seed, or null for the library default. Runs started together share one seed so they compare.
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
            }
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
            return errors;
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
            lines.Add("Cost cap: " + (MaxCostUsd == null ? "none" : "$" + MaxCostUsd.Value.ToString("0.00", CultureInfo.InvariantCulture)));
            lines.Add("Judge: " + (JudgeEnabled ? JudgeProvider + " " + JudgeModel : "none (rubric checks not graded)"));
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
