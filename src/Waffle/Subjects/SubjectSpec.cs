namespace Waffle.Subjects
{
    using System.Collections.Generic;

    /// <summary>
    /// A serializable description of how to reach a model, without secrets: used by the CLI, the TUI and saved profiles. Secrets are referenced by environment variable name.
    /// </summary>
    public class SubjectSpec
    {
        /// <summary>
        /// api, harness or command. Default api.
        /// </summary>
        public string Access { get; set; } = "api";

        /// <summary>
        /// openai, anthropic or gemini. Default openai.
        /// </summary>
        public string Provider { get; set; } = "openai";

        /// <summary>
        /// Base URL, or null for the provider default.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Model name.
        /// </summary>
        public string Model { get; set; } = "";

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
        /// </summary>
        public string Auth { get; set; } = "default";

        /// <summary>
        /// Header name for header auth.
        /// </summary>
        public string? AuthHeader { get; set; }

        /// <summary>
        /// Extra headers as "Name: value" (literal values, not saved in profiles).
        /// </summary>
        public List<string> Headers { get; set; } = new List<string>();

        /// <summary>
        /// Extra headers as "Name=ENV_VAR".
        /// </summary>
        public List<string> HeaderEnv { get; set; } = new List<string>();

        /// <summary>
        /// Per-request timeout in seconds. Default 300.
        /// </summary>
        public int TimeoutSeconds { get; set; } = 300;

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
        /// </summary>
        public List<string> HarnessArgs { get; set; } = new List<string>();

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
        /// </summary>
        public List<string> HarnessEnv { get; set; } = new List<string>();

        /// <summary>
        /// Harness episode timeout in seconds. Default 900.
        /// </summary>
        public int EpisodeTimeoutSeconds { get; set; } = 900;

        /// <summary>
        /// Command executable.
        /// </summary>
        public string? Command { get; set; }

        /// <summary>
        /// Command arguments.
        /// </summary>
        public List<string> CommandArgs { get; set; } = new List<string>();

        /// <summary>
        /// stdin, file or arg.
        /// </summary>
        public string CommandInput { get; set; } = "stdin";

        /// <summary>
        /// text or json.
        /// </summary>
        public string CommandOutput { get; set; } = "text";

        /// <summary>
        /// Dotted path into JSON output.
        /// </summary>
        public string? CommandOutputPath { get; set; }

        /// <summary>
        /// False to never offer tools (tool mode off).
        /// </summary>
        public bool EnableTools { get; set; } = true;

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
