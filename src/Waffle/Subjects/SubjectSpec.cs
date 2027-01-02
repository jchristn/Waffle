namespace Waffle.Subjects
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Hosting;

    /// <summary>
    /// A serializable description of how to reach a model, without secrets: used by the CLI, the TUI and saved profiles. Secrets are referenced by environment variable name.
    /// </summary>
    public class SubjectSpec
    {
        private int _TimeoutSeconds = 300;
        private int _EpisodeTimeoutSeconds = 900;

        private string _Access = "api";
        private string _Provider = "openai";
        private string _Model = "";
        private string _Auth = "default";
        private List<string> _Headers = new List<string>();
        private List<string> _HeaderEnv = new List<string>();
        private List<string> _HarnessArgs = new List<string>();
        private List<string> _HarnessEnv = new List<string>();
        private List<string> _CommandArgs = new List<string>();
        private string _CommandInput = "stdin";
        private string _CommandOutput = "text";

        /// <summary>
        /// api, harness or command. Default api.
        /// Null becomes the default.
        /// </summary>
        public string Access
        {
            get { return _Access; }
            set { _Access = value ?? "api"; }
        }

        /// <summary>
        /// openai, ollama, anthropic or gemini. Default openai.
        /// Null becomes the default.
        /// </summary>
        public string Provider
        {
            get { return _Provider; }
            set { _Provider = value ?? "openai"; }
        }

        /// <summary>
        /// Base URL, or null for the provider default. With ollama, an address without a path or with one that ends in /v1 is that of the
        /// OpenAI-compatible API, and any other path has Ollama's own API below it.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Model name.
        /// Null becomes the default.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// Environment variable holding the API key.
        /// </summary>
        public string? ApiKeyEnv { get; set; }

        /// <summary>
        /// Literal API key (not saved in profiles).
        /// </summary>
        public string? ApiKey { get; set; }

        /// <summary>
        /// default, bearer, header, query or none.
        /// Null becomes the default.
        /// </summary>
        public string Auth
        {
            get { return _Auth; }
            set { _Auth = value ?? "default"; }
        }

        /// <summary>
        /// Header name for header auth.
        /// </summary>
        public string? AuthHeader { get; set; }

        /// <summary>
        /// Extra headers as "Name: value" (literal values, not saved in profiles).
        /// Null becomes the default.
        /// </summary>
        public List<string> Headers
        {
            get { return _Headers; }
            set { _Headers = value ?? new List<string>(); }
        }

        /// <summary>
        /// Extra headers as "Name=ENV_VAR".
        /// Null becomes the default.
        /// </summary>
        public List<string> HeaderEnv
        {
            get { return _HeaderEnv; }
            set { _HeaderEnv = value ?? new List<string>(); }
        }

        /// <summary>
        /// Per-request timeout in seconds. Default 300.
        /// Minimum 1, maximum 3600.
        /// </summary>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.Setting(value, 1, 3600); }
        }

        /// <summary>
        /// Harness adapter name.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Harness executable.
        /// </summary>
        public string? HarnessPath { get; set; }

        /// <summary>
        /// Extra harness arguments.
        /// Null becomes the default.
        /// </summary>
        public List<string> HarnessArgs
        {
            get { return _HarnessArgs; }
            set { _HarnessArgs = value ?? new List<string>(); }
        }

        /// <summary>
        /// Harness config folder.
        /// </summary>
        public string? HarnessConfigDir { get; set; }

        /// <summary>
        /// When true, the harness gets a minimal environment plus HarnessEnv instead of inheriting everything.
        /// </summary>
        public bool HarnessCleanEnv { get; set; } = false;

        /// <summary>
        /// Harness environment as "NAME=ENV_VAR".
        /// Null becomes the default.
        /// </summary>
        public List<string> HarnessEnv
        {
            get { return _HarnessEnv; }
            set { _HarnessEnv = value ?? new List<string>(); }
        }

        /// <summary>
        /// Harness episode timeout in seconds. Default 900.
        /// Minimum 10, maximum 86400.
        /// </summary>
        public int EpisodeTimeoutSeconds
        {
            get { return _EpisodeTimeoutSeconds; }
            set { _EpisodeTimeoutSeconds = Guard.Setting(value, 10, 86400); }
        }

        /// <summary>
        /// Command executable.
        /// </summary>
        public string? Command { get; set; }

        /// <summary>
        /// Command arguments.
        /// Null becomes the default.
        /// </summary>
        public List<string> CommandArgs
        {
            get { return _CommandArgs; }
            set { _CommandArgs = value ?? new List<string>(); }
        }

        /// <summary>
        /// stdin, file or arg.
        /// Null becomes the default.
        /// </summary>
        public string CommandInput
        {
            get { return _CommandInput; }
            set { _CommandInput = value ?? "stdin"; }
        }

        /// <summary>
        /// text or json.
        /// Null becomes the default.
        /// </summary>
        public string CommandOutput
        {
            get { return _CommandOutput; }
            set { _CommandOutput = value ?? "text"; }
        }

        /// <summary>
        /// Dotted path into JSON output.
        /// </summary>
        public string? CommandOutputPath { get; set; }

        /// <summary>
        /// False to never offer tools (tool mode off).
        /// </summary>
        public bool EnableTools { get; set; } = true;

        /// <summary>
        /// HTTP transport for API access, or null for the shared one. Not serialized.
        /// </summary>
        [JsonIgnore]
        public IHttpTransport? Transport { get; set; }

        /// <summary>
        /// A copy that shares no lists with this spec.
        /// </summary>
        /// <returns>Copy.</returns>
        public SubjectSpec Clone()
        {
            SubjectSpec c = (SubjectSpec)MemberwiseClone();
            c.Headers = new List<string>(Headers);
            c.HeaderEnv = new List<string>(HeaderEnv);
            c.HarnessArgs = new List<string>(HarnessArgs);
            c.HarnessEnv = new List<string>(HarnessEnv);
            c.CommandArgs = new List<string>(CommandArgs);
            return c;
        }
    }
}
