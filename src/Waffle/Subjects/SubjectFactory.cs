namespace Waffle.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using Waffle.Exceptions;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Command;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// Builds subjects from specs. Thread safe (stateless).
    /// </summary>
    public static class SubjectFactory
    {
        /// <summary>
        /// Fallback environment variable for the subject's API key.
        /// </summary>
        public const string FallbackApiKeyVariable = "WAFFLE_API_KEY";

        /// <summary>
        /// Build a subject from a spec. Secrets are read from the environment through the given lookup.
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <param name="environment">Environment variable lookup, for example Environment.GetEnvironmentVariable.</param>
        /// <returns>The subject, its secret values and warnings.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">The spec is invalid (for example harness access without a harness, or both ApiKey and ApiKeyEnv).</exception>
        public static SubjectBuildResult Create(SubjectSpec spec, Func<string, string?> environment)
        {
            return Create(spec, environment, FallbackApiKeyVariable);
        }

        /// <summary>
        /// Build a subject from a spec, with a chosen fallback key variable (WAFFLE_JUDGE_API_KEY for a judge).
        /// </summary>
        /// <param name="spec">Spec. Not null.</param>
        /// <param name="environment">Environment variable lookup.</param>
        /// <param name="fallbackKeyVariable">Variable read when the spec names no key, or null for none.</param>
        /// <returns>The subject, its secret values and warnings.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">The spec is invalid.</exception>
        public static SubjectBuildResult Create(SubjectSpec spec, Func<string, string?> environment, string? fallbackKeyVariable)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(environment);
            SubjectBuildResult result = new SubjectBuildResult();
            string access = (spec.Access ?? "api").Trim().ToLowerInvariant();
            switch (access)
            {
                case "api":
                    result.Subject = BuildApi(spec, environment, fallbackKeyVariable, result);
                    break;
                case "harness":
                    result.Subject = BuildHarness(spec, environment, result);
                    break;
                case "command":
                    result.Subject = BuildCommand(spec, result);
                    break;
                default:
                    throw new WaffleConfigurationException("Unknown access '" + spec.Access + "'. Valid values: api, harness, command.");
            }
            return result;
        }

        /// <summary>
        /// Parse a provider name.
        /// </summary>
        /// <param name="provider">openai, ollama, anthropic or gemini (case-insensitive).</param>
        /// <returns>Provider.</returns>
        /// <exception cref="WaffleConfigurationException">Unknown provider.</exception>
        public static ApiProviderEnum ParseProvider(string? provider)
        {
            switch ((provider ?? "openai").Trim().ToLowerInvariant())
            {
                case "openai": return ApiProviderEnum.OpenAi;
                case "ollama": return ApiProviderEnum.Ollama;
                case "anthropic": return ApiProviderEnum.Anthropic;
                case "gemini": return ApiProviderEnum.Gemini;
                default: throw new WaffleConfigurationException("Unknown provider '" + provider + "'. Valid values: " + String.Join(", ", ApiProviderNames.All) + ".");
            }
        }

        /// <summary>
        /// Parse an auth mode name.
        /// </summary>
        /// <param name="auth">default, bearer, header, query or none (case-insensitive).</param>
        /// <returns>Mode.</returns>
        /// <exception cref="WaffleConfigurationException">Unknown mode.</exception>
        public static AuthModeEnum ParseAuth(string? auth)
        {
            switch ((auth ?? "default").Trim().ToLowerInvariant())
            {
                case "":
                case "default": return AuthModeEnum.Default;
                case "bearer": return AuthModeEnum.Bearer;
                case "header": return AuthModeEnum.Header;
                case "query": return AuthModeEnum.Query;
                case "none": return AuthModeEnum.None;
                default: throw new WaffleConfigurationException("Unknown auth mode '" + auth + "'. Valid values: bearer, header, query, none.");
            }
        }

        private static ISubject BuildApi(SubjectSpec spec, Func<string, string?> env, string? fallbackKeyVariable, SubjectBuildResult result)
        {
            if (String.IsNullOrWhiteSpace(spec.Model)) throw new WaffleConfigurationException("A model name is required.");
            ApiProviderEnum provider = ParseProvider(spec.Provider);
            ApiSubjectOptions o = new ApiSubjectOptions();
            o.Provider = provider;
            o.Model = spec.Model;
            o.AuthMode = ParseAuth(spec.Auth);
            o.AuthHeader = spec.AuthHeader;
            o.TimeoutSeconds = spec.TimeoutSeconds;
            o.EnableTools = spec.EnableTools;
            o.Transport = spec.Transport;
            if (o.AuthMode == AuthModeEnum.Header && String.IsNullOrWhiteSpace(spec.AuthHeader))
                throw new WaffleConfigurationException("Header authentication needs an auth header name.");

            if (!String.IsNullOrWhiteSpace(spec.Endpoint))
            {
                Uri? uri;
                if (!Uri.TryCreate(spec.Endpoint, UriKind.Absolute, out uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    throw new WaffleConfigurationException("Endpoint '" + spec.Endpoint + "' is not an absolute http or https URL.");
                o.Endpoint = uri;
            }

            if (!String.IsNullOrEmpty(spec.ApiKey) && !String.IsNullOrEmpty(spec.ApiKeyEnv))
                throw new WaffleConfigurationException("Give either an API key or an API key environment variable, not both.");
            if (!String.IsNullOrEmpty(spec.ApiKey))
            {
                o.ApiKey = spec.ApiKey;
                o.ApiKeySource = "literal";
                result.Warnings.Add("A literal API key was given on the command line; it may be stored in shell history. Prefer --api-key-env.");
            }
            else if (!String.IsNullOrEmpty(spec.ApiKeyEnv))
            {
                string? value = env(spec.ApiKeyEnv);
                if (String.IsNullOrEmpty(value)) throw new WaffleConfigurationException("Environment variable " + spec.ApiKeyEnv + " is not set or is empty.");
                o.ApiKey = value;
                o.ApiKeySource = "env:" + spec.ApiKeyEnv;
            }
            else if (o.AuthMode != AuthModeEnum.None && !String.IsNullOrEmpty(fallbackKeyVariable))
            {
                string? value = env(fallbackKeyVariable);
                if (!String.IsNullOrEmpty(value))
                {
                    o.ApiKey = value;
                    o.ApiKeySource = "env:" + fallbackKeyVariable;
                }
            }
            if (o.AuthMode == AuthModeEnum.None) o.ApiKey = null;
            if (!String.IsNullOrEmpty(o.ApiKey)) result.SecretValues.Add(o.ApiKey);

            foreach (string h in spec.Headers)
            {
                int idx = h.IndexOf(':');
                if (idx < 1) throw new WaffleConfigurationException("Header '" + Redact(h) + "' must look like \"Name: value\".");
                string name = h.Substring(0, idx).Trim();
                string value = h.Substring(idx + 1).Trim();
                o.Headers[name] = value;
                if (value.Length > 0) result.SecretValues.Add(value);
            }
            foreach (string h in spec.HeaderEnv)
            {
                int idx = h.IndexOf('=');
                if (idx < 1 || idx == h.Length - 1) throw new WaffleConfigurationException("Header environment '" + h + "' must look like \"Name=ENV_VAR\".");
                string name = h.Substring(0, idx).Trim();
                string variable = h.Substring(idx + 1).Trim();
                string? value = env(variable);
                if (String.IsNullOrEmpty(value)) throw new WaffleConfigurationException("Environment variable " + variable + " for header " + name + " is not set or is empty.");
                o.Headers[name] = value;
                result.SecretValues.Add(value);
            }

            switch (provider)
            {
                case ApiProviderEnum.Anthropic: return new AnthropicSubject(o);
                case ApiProviderEnum.Gemini: return new GeminiSubject(o);
                case ApiProviderEnum.Ollama: return new OllamaSubject(o);
                default: return new OpenAiCompatibleSubject(o);
            }
        }

        private static ISubject BuildHarness(SubjectSpec spec, Func<string, string?> env, SubjectBuildResult result)
        {
            if (String.IsNullOrWhiteSpace(spec.Harness))
                throw new WaffleConfigurationException("Harness access needs a harness. Valid harnesses: claude-code, codex, gemini, cursor, opencode, pi, mux.");
            HarnessSubjectOptions o = new HarnessSubjectOptions();
            o.Harness = spec.Harness;
            o.ExecutablePath = spec.HarnessPath;
            o.Model = spec.Model ?? "";
            o.ExtraArguments = new List<string>(spec.HarnessArgs);
            o.ConfigDirectory = spec.HarnessConfigDir;
            o.EpisodeTimeoutSeconds = spec.EpisodeTimeoutSeconds;
            o.InheritEnvironment = !spec.HarnessCleanEnv;
            foreach (string pair in spec.HarnessEnv)
            {
                int idx = pair.IndexOf('=');
                if (idx < 1 || idx == pair.Length - 1) throw new WaffleConfigurationException("Harness environment '" + pair + "' must look like \"NAME=ENV_VAR\".");
                string name = pair.Substring(0, idx).Trim();
                string variable = pair.Substring(idx + 1).Trim();
                string? value = env(variable);
                if (value == null) throw new WaffleConfigurationException("Environment variable " + variable + " for harness variable " + name + " is not set.");
                o.Environment[name] = value;
                if (value.Length > 0) result.SecretValues.Add(value);
            }
            return new HarnessSubject(o);
        }

        private static ISubject BuildCommand(SubjectSpec spec, SubjectBuildResult result)
        {
            if (String.IsNullOrWhiteSpace(spec.Command)) throw new WaffleConfigurationException("Command access needs a command.");
            CommandSubjectOptions o = new CommandSubjectOptions();
            o.Command = spec.Command;
            o.Arguments = new List<string>(spec.CommandArgs);
            o.Model = String.IsNullOrWhiteSpace(spec.Model) ? Path.GetFileName(spec.Command) : spec.Model;
            o.TimeoutSeconds = spec.TimeoutSeconds;
            o.OutputPath = spec.CommandOutputPath;
            switch ((spec.CommandInput ?? "stdin").Trim().ToLowerInvariant())
            {
                case "stdin": o.InputMode = CommandInputModeEnum.Stdin; break;
                case "file": o.InputMode = CommandInputModeEnum.File; break;
                case "arg": o.InputMode = CommandInputModeEnum.Arg; break;
                default: throw new WaffleConfigurationException("Unknown command input '" + spec.CommandInput + "'. Valid values: stdin, file, arg.");
            }
            switch ((spec.CommandOutput ?? "text").Trim().ToLowerInvariant())
            {
                case "text": o.OutputMode = CommandOutputModeEnum.Text; break;
                case "json": o.OutputMode = CommandOutputModeEnum.Json; break;
                default: throw new WaffleConfigurationException("Unknown command output '" + spec.CommandOutput + "'. Valid values: text, json.");
            }
            if (o.InputMode == CommandInputModeEnum.Arg)
                result.Warnings.Add("The prompt is passed as a command argument; it is passed literally, without a shell, but may be visible in process listings.");
            return new CommandSubject(o);
        }

        private static string Redact(string header)
        {
            int idx = header.IndexOf(':');
            return idx < 0 ? "***" : header.Substring(0, idx) + ": ***";
        }
    }
}
