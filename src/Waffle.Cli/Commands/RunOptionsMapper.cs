namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Configuration;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Maps parsed command line options to a SubjectSpec, a judge SubjectSpec and an EvaluationRequest. Public so
    /// tests can check the mapping without running anything. Thread safe (stateless).
    /// </summary>
    public static class RunOptionsMapper
    {
        /// <summary>
        /// Parse run arguments (everything after "run").
        /// </summary>
        /// <param name="args">Arguments.</param>
        /// <returns>Parsed arguments.</returns>
        /// <exception cref="CliUsageException">Invalid arguments.</exception>
        public static ParsedArguments ParseRun(IReadOnlyList<string> args)
        {
            CliGuard.NotNull(args, nameof(args));
            return ArgumentParser.Parse(args, OptionTables.Run());
        }

        /// <summary>
        /// Build the subject spec. Options given on the command line override the base spec (a saved profile).
        /// </summary>
        /// <param name="a">Parsed arguments.</param>
        /// <param name="baseSpec">Base spec from a profile, or null.</param>
        /// <param name="environment">Environment lookup, for the WAFFLE_API_KEY fallback.</param>
        /// <returns>Spec.</returns>
        /// <exception cref="CliUsageException">Missing or conflicting options.</exception>
        public static SubjectSpec ToSubjectSpec(ParsedArguments a, SubjectSpec? baseSpec, Func<string, string?> environment)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(environment);
            SubjectSpec spec = baseSpec != null ? ProfileStore.Clone(baseSpec) : new SubjectSpec();

            if (a.Has("--api-key") && a.Has("--api-key-env"))
                throw new CliUsageException("Use either --api-key or --api-key-env, not both.");

            bool named = !String.Equals(spec.Access, "command", StringComparison.Ordinal) || !String.Equals(spec.Model, CommandName(spec.Command), StringComparison.Ordinal);
            if (a.Has("--model")) spec.Model = a.GetString("--model") ?? "";
            if (a.Has("--access")) spec.Access = a.GetString("--access") ?? "api";
            if (a.Has("--provider")) spec.Provider = a.GetString("--provider") ?? "openai";
            if (a.Has("--endpoint")) spec.Endpoint = a.GetString("--endpoint");
            if (a.Has("--api-key-env"))
            {
                spec.ApiKeyEnv = a.GetString("--api-key-env");
                spec.ApiKey = null;
            }
            if (a.Has("--api-key"))
            {
                spec.ApiKey = a.GetString("--api-key");
                spec.ApiKeyEnv = null;
            }
            if (a.Has("--auth")) spec.Auth = a.GetString("--auth") ?? "default";
            if (a.Has("--auth-header")) spec.AuthHeader = a.GetString("--auth-header");
            if (a.Has("--header")) spec.Headers = a.GetStrings("--header");
            if (a.Has("--header-env")) spec.HeaderEnv = a.GetStrings("--header-env");
            if (a.Has("--tools")) spec.EnableTools = !String.Equals(a.GetString("--tools"), "off", StringComparison.Ordinal);
            if (a.Has("--harness")) spec.Harness = a.GetString("--harness");
            if (a.Has("--harness-path")) spec.HarnessPath = a.GetString("--harness-path");
            if (a.Has("--harness-arg")) spec.HarnessArgs = a.GetStrings("--harness-arg");
            if (a.Has("--harness-config-dir")) spec.HarnessConfigDir = a.GetString("--harness-config-dir");
            if (a.Has("--harness-env")) spec.HarnessEnv = a.GetStrings("--harness-env");
            if (a.GetFlag("--harness-clean-env")) spec.HarnessCleanEnv = true;
            if (a.Has("--command")) spec.Command = a.GetString("--command");
            // The reports of a command without a model name carry the name of its program, also when a profile had another one.
            if (String.Equals(spec.Access, "command", StringComparison.Ordinal) && (String.IsNullOrWhiteSpace(spec.Model) || (!named && !a.Has("--model")))) spec.Model = CommandName(spec.Command);
            if (a.Has("--command-arg")) spec.CommandArgs = a.GetStrings("--command-arg");
            if (a.Has("--command-input")) spec.CommandInput = a.GetString("--command-input") ?? "stdin";
            if (a.Has("--command-output")) spec.CommandOutput = a.GetString("--command-output") ?? "text";
            if (a.Has("--command-output-path")) spec.CommandOutputPath = a.GetString("--command-output-path");
            if (a.Has("--timeout")) spec.TimeoutSeconds = a.GetInt("--timeout") ?? 300;
            if (a.Has("--episode-timeout")) spec.EpisodeTimeoutSeconds = a.GetInt("--episode-timeout") ?? 900;

            if (String.IsNullOrEmpty(spec.ApiKey) && String.IsNullOrEmpty(spec.ApiKeyEnv) && !String.IsNullOrEmpty(environment("WAFFLE_API_KEY")))
                spec.ApiKeyEnv = "WAFFLE_API_KEY";

            Validate(spec);
            return spec;
        }

        private static string CommandName(string? command)
        {
            return String.IsNullOrWhiteSpace(command) ? "" : System.IO.Path.GetFileName(command.Trim());
        }

        /// <summary>
        /// Check a spec for missing or conflicting values.
        /// </summary>
        /// <param name="spec">Spec.</param>
        /// <exception cref="CliUsageException">Invalid spec.</exception>
        public static void Validate(SubjectSpec spec)
        {
            ArgumentNullException.ThrowIfNull(spec);
            if (String.IsNullOrWhiteSpace(spec.Model) && !String.Equals(spec.Access, "command", StringComparison.Ordinal))
                throw new CliUsageException(String.Equals(spec.Access, "harness", StringComparison.Ordinal) ? "--model is required, also for a harness: its own default can change, and the report has to say which model it is about." : "--model is required.");
            if (!String.IsNullOrEmpty(spec.ApiKey) && !String.IsNullOrEmpty(spec.ApiKeyEnv))
                throw new CliUsageException("Use either --api-key or --api-key-env, not both.");
            switch (spec.Access)
            {
                case "api":
                    break;
                case "harness":
                    if (String.IsNullOrWhiteSpace(spec.Harness)) throw new CliUsageException("--access harness needs --harness <name>.");
                    break;
                case "command":
                    if (String.IsNullOrWhiteSpace(spec.Command)) throw new CliUsageException("--access command needs --command <file>.");
                    if (String.IsNullOrWhiteSpace(spec.Model)) throw new CliUsageException("--model is required, because --command has no file name to use instead.");
                    break;
                default:
                    throw new CliUsageException("--access must be api, harness or command, got '" + spec.Access + "'.");
            }
            if (String.Equals(spec.Auth, "header", StringComparison.Ordinal) && String.IsNullOrWhiteSpace(spec.AuthHeader))
                throw new CliUsageException("--auth header needs --auth-header <name>.");
            foreach (string h in spec.Headers)
            {
                if (h.IndexOf(':') < 1) throw new CliUsageException("--header must look like \"Name: value\", got '" + RedactHeader(h) + "'.");
            }
            foreach (string h in spec.HeaderEnv)
            {
                if (h.IndexOf('=') < 1) throw new CliUsageException("--header-env must look like \"Name=ENV_VAR\", got '" + h + "'.");
            }
            foreach (string h in spec.HarnessEnv)
            {
                if (h.IndexOf('=') < 1) throw new CliUsageException("--harness-env must look like NAME=ENV_VAR, got '" + h + "'.");
            }
        }

        /// <summary>
        /// Build the judge spec, or null when no --judge-model is given.
        /// </summary>
        /// <param name="a">Parsed arguments.</param>
        /// <param name="environment">Environment lookup, for the WAFFLE_JUDGE_API_KEY fallback.</param>
        /// <returns>Spec or null.</returns>
        public static SubjectSpec? ToJudgeSpec(ParsedArguments a, Func<string, string?> environment)
        {
            ArgumentNullException.ThrowIfNull(a);
            ArgumentNullException.ThrowIfNull(environment);
            string? model = a.GetString("--judge-model");
            if (String.IsNullOrWhiteSpace(model)) return null;
            SubjectSpec spec = new SubjectSpec();
            spec.Access = "api";
            spec.Model = model;
            spec.Provider = a.GetString("--judge-provider") ?? "openai";
            spec.Endpoint = a.GetString("--judge-endpoint");
            spec.ApiKeyEnv = a.GetString("--judge-api-key-env");
            if (String.IsNullOrEmpty(spec.ApiKeyEnv) && !String.IsNullOrEmpty(environment("WAFFLE_JUDGE_API_KEY"))) spec.ApiKeyEnv = "WAFFLE_JUDGE_API_KEY";
            spec.EnableTools = false;
            if (a.Has("--timeout")) spec.TimeoutSeconds = a.GetInt("--timeout") ?? 300;
            return spec;
        }

        /// <summary>
        /// Build the evaluation request (without subject or judge).
        /// </summary>
        /// <param name="a">Parsed arguments.</param>
        /// <param name="settings">CLI settings (default depth), or null.</param>
        /// <returns>Request.</returns>
        /// <exception cref="CliUsageException">Invalid values.</exception>
        public static EvaluationRequest ToRequest(ParsedArguments a, CliSettings? settings)
        {
            return ToRequest(a, settings, null);
        }

        /// <summary>
        /// Build the evaluation request (without subject or judge) for a run profile. With a profile only the options that
        /// were given are set, so that they alone replace the profile's values; there is no default depth.
        /// </summary>
        /// <param name="a">Parsed arguments.</param>
        /// <param name="settings">CLI settings (default depth), or null.</param>
        /// <param name="profile">Run profile, or null.</param>
        /// <returns>Request.</returns>
        /// <exception cref="CliUsageException">Invalid values.</exception>
        public static EvaluationRequest ToRequest(ParsedArguments a, CliSettings? settings, RunProfile? profile)
        {
            ArgumentNullException.ThrowIfNull(a);
            EvaluationRequest r = new EvaluationRequest();
            r.Profile = profile;
            List<string> dims = a.GetStrings("--dimensions");
            if (dims.Count > 0) r.Dimensions = dims;

            string? depth = a.GetString("--depth") ?? (profile != null ? null : settings != null ? settings.DefaultDepth : "standard");
            CaseTargets targets = depth == null ? new CaseTargets() : CaseTargets.ForDepth(depth);
            int? variants = a.GetInt("--variants");
            int? cases = a.GetInt("--cases");
            int? subCases = a.GetInt("--sub-cases");
            if (variants != null && (cases != null || subCases != null))
                throw new CliUsageException("--variants sets a fixed number of variants per template and cannot be combined with --cases or --sub-cases.");
            if (cases != null) targets.MinPerDimension = cases.Value;
            if (subCases != null) targets.MinPerSubDimension = subCases.Value;
            r.Variants = variants;
            r.Targets = targets;
            if (a.Has("--trials")) r.Trials = a.GetInt("--trials") ?? r.Trials;
            else if (depth != null) r.Trials = DepthValue(depth);
            r.Seed = a.GetInt("--seed");

            r.Sampling = new SamplingSettings
            {
                Temperature = a.GetDouble("--temperature"),
                TopP = a.GetDouble("--top-p"),
                MaxTokens = a.GetInt("--max-tokens"),
                ReasoningEffort = a.GetString("--reasoning-effort"),
                Seed = a.GetInt("--seed")
            };
            switch (a.GetString("--tools"))
            {
                case null: break;
                case "native": r.ToolMode = ToolModeEnum.Native; break;
                case "off": r.ToolMode = ToolModeEnum.Off; break;
                default: r.ToolMode = ToolModeEnum.Auto; break;
            }
            switch (a.GetString("--streaming"))
            {
                case null: break;
                case "on": r.Streaming = StreamingModeEnum.On; break;
                case "auto": r.Streaming = StreamingModeEnum.Auto; break;
                default: r.Streaming = StreamingModeEnum.Off; break;
            }
            // --timeout belongs to the subject. A profile's attempt limit would replace it, so with a profile it is a setting too.
            r.AttemptTimeoutSeconds = a.GetInt("--attempt-timeout") ?? (profile != null ? a.GetInt("--timeout") : null);
            r.FirstOutputTimeoutSeconds = a.GetInt("--first-output-timeout");
            r.IdleTimeoutSeconds = a.GetInt("--idle-timeout");
            r.TrialTimeoutSeconds = a.GetInt("--trial-timeout");
            r.OnTrialTimeout = a.GetString("--on-trial-timeout");
            r.RunTimeoutSeconds = a.GetInt("--run-timeout");
            r.PauseBetweenTrialsMs = a.GetInt("--pause");
            r.MaxRequests = a.GetLong("--max-requests");
            r.VotePolicy = a.GetString("--judge-vote-policy");
            int? votes = a.GetInt("--judge-votes");
            if (votes != null && votes.Value % 2 == 0) throw new CliUsageException("--judge-votes must be an odd number, got " + votes.Value.ToString(CultureInfo.InvariantCulture) + ".");
            r.Votes = votes;
            r.Labels = ParseTags(a.GetStrings("--tag"));
            if (a.Has("--max-context")) r.MaxContextTokens = a.GetInt("--max-context") ?? r.MaxContextTokens;
            if (a.Has("--concurrency")) r.Concurrency = a.GetInt("--concurrency") ?? r.Concurrency;
            r.RequestsPerMinute = a.GetInt("--rpm");
            if (a.Has("--max-retries")) r.MaxRetries = a.GetInt("--max-retries") ?? r.MaxRetries;
            if (a.Has("--max-tool-iterations")) r.MaxToolIterations = a.GetInt("--max-tool-iterations") ?? r.MaxToolIterations;
            if (a.Has("--max-error-rate")) r.MaxErrorRate = a.GetDouble("--max-error-rate") ?? r.MaxErrorRate;
            if (a.Has("--stop-after-errors")) r.StopAfterIdenticalErrors = a.GetInt("--stop-after-errors") ?? r.StopAfterIdenticalErrors;
            r.MaxTokensTotal = a.GetLong("--max-tokens-total");
            r.MaxCostUsd = a.GetDecimal("--max-cost-usd");
            if (a.GetFlag("--limits-without-judge")) r.LimitsIncludeJudge = false;
            r.Pricing = new PricingSettings { InputPerMillionTokens = a.GetDecimal("--price-input"), OutputPerMillionTokens = a.GetDecimal("--price-output") };
            if (r.MaxCostUsd != null && r.Pricing.InputPerMillionTokens == null && r.Pricing.OutputPerMillionTokens == null)
                throw new CliUsageException("--max-cost-usd needs --price-input and/or --price-output.");
            r.SuiteDirectories = a.GetStrings("--suite-dir");
            switch (a.GetString("--transcripts") ?? "failed")
            {
                case "none": r.Transcripts = TranscriptRetentionEnum.None; break;
                case "all": r.Transcripts = TranscriptRetentionEnum.All; break;
                default: r.Transcripts = TranscriptRetentionEnum.Failed; break;
            }
            r.RedactEndpoint = a.GetFlag("--redact-endpoint");
            r.Label = a.GetString("--label");
            r.KeepSandboxes = a.GetFlag("--keep-sandboxes");
            r.Scoring.CapacityThreshold = 0.9;
            ParseFailUnder(a.GetStrings("--fail-under"));
            return r;
        }

        /// <summary>
        /// Parse --tag values ("name=value").
        /// </summary>
        /// <param name="values">Option values, or null for none.</param>
        /// <returns>Name to value.</returns>
        /// <exception cref="CliUsageException">Malformed value, or a name given twice.</exception>
        public static Dictionary<string, string> ParseTags(List<string>? values)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string v in values ?? new List<string>())
            {
                int eq = v.IndexOf('=');
                string name = eq < 0 ? "" : v.Substring(0, eq).Trim();
                if (name.Length < 1) throw new CliUsageException("--tag must look like name=value, got '" + v + "'.");
                if (!ret.TryAdd(name, v.Substring(eq + 1).Trim())) throw new CliUsageException("--tag " + name + " was given more than once.");
            }
            return ret;
        }

        /// <summary>
        /// Trials per case for a depth. The depth also sets the case targets (CaseTargets.ForDepth).
        /// </summary>
        /// <param name="depth">quick, standard or thorough.</param>
        /// <returns>1, 3 or 5.</returns>
        /// <exception cref="CliUsageException">Unknown depth.</exception>
        public static int DepthValue(string depth)
        {
            CliGuard.NotNull(depth, nameof(depth));
            switch (depth)
            {
                case "quick": return 1;
                case "standard": return 3;
                case "thorough": return 5;
                default: throw new CliUsageException("--depth must be quick, standard or thorough, got '" + depth + "'.");
            }
        }

        /// <summary>
        /// Parse --fail-under values ("dim=score,dim2=score").
        /// </summary>
        /// <param name="values">Option values.</param>
        /// <returns>Id to threshold.</returns>
        /// <exception cref="CliUsageException">Malformed value.</exception>
        public static Dictionary<string, double> ParseFailUnder(List<string>? values)
        {
            Dictionary<string, double> ret = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (string v in values ?? new List<string>())
            {
                foreach (string part in v.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = part.IndexOf('=');
                    double t;
                    if (eq < 1 || !Double.TryParse(part.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out t) || t < 0 || t > 1)
                        throw new CliUsageException("--fail-under entries must look like dimension=score with score from 0 to 1, got '" + part + "'.");
                    ret[part.Substring(0, eq).Trim()] = t;
                }
            }
            return ret;
        }

        /// <summary>
        /// Check selection items against the catalog without loading suites: presets and dimensions must exist, and
        /// a sub-dimension or template id must start with a known dimension id and a dot. The evaluator checks the
        /// rest.
        /// </summary>
        /// <param name="items">Selection items.</param>
        /// <exception cref="CliUsageException">An item is unknown; the message lists valid names.</exception>
        public static void PrevalidateDimensions(IEnumerable<string>? items)
        {
            List<string> unknown = new List<string>();
            List<string> dimensionIds = DimensionCatalog.Dimensions.Select(d => d.Id).ToList();
            foreach (string item in items ?? new List<string>())
            {
                foreach (string raw in item.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string name = raw.Trim();
                    if (name.StartsWith("-", StringComparison.Ordinal)) name = name.Substring(1);
                    if (name.Length < 1) continue;
                    if (DimensionCatalog.GetPreset(name) != null || DimensionCatalog.Get(name) != null) continue;
                    int dot = name.IndexOf('.');
                    if (dot > 0 && dimensionIds.Contains(name.Substring(0, dot)) && dot < name.Length - 1) continue;
                    unknown.Add(name);
                }
            }
            if (unknown.Count > 0)
            {
                throw new CliUsageException("Unknown dimension selection item(s): " + String.Join(", ", unknown) + ". Valid presets: "
                    + String.Join(", ", DimensionCatalog.PresetNames) + ". Valid dimensions: " + String.Join(", ", dimensionIds)
                    + ". Sub-dimensions and template ids are listed by 'waffle list dimensions' and 'waffle list cases'.");
            }
        }

        private static string RedactHeader(string h)
        {
            int colon = h.IndexOf(':');
            return colon < 0 ? "***" : h.Substring(0, colon) + ": ***";
        }
    }
}
