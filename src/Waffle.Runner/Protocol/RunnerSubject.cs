namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Subjects.Api;

    /// <summary>
    /// A model and how to reach it. Harnesses and commands are named, never described: the runner knows what they
    /// run.
    /// </summary>
    public class RunnerSubject : IRunnerValidated
    {
        private RunnerAccessEnum _Access = RunnerAccessEnum.Api;
        private string _Provider = "openai";
        private string? _Endpoint = null;
        private string? _Model = null;
        private string _Auth = "default";
        private string? _AuthHeader = null;
        private string? _ApiKeyRef = null;
        private string? _ApiKey = null;
        private List<RunnerHeader> _Headers = new List<RunnerHeader>();
        private string? _Harness = null;
        private string? _Command = null;
        private int _TimeoutSeconds = 300;
        private int _EpisodeTimeoutSeconds = 900;

        /// <summary>
        /// How the model is reached.
        /// Values: api, harness, command; default api.
        /// </summary>
        public RunnerAccessEnum Access
        {
            get { return _Access; }
            set { _Access = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Wire format of an API endpoint.
        /// Values: openai, ollama, anthropic, gemini; default openai.
        /// </summary>
        public string Provider
        {
            get { return _Provider; }
            set { _Provider = RunnerGuard.OneOf(value, ApiProviderNames.All.ToArray()); }
        }

        /// <summary>
        /// Base URL of an API endpoint, or null for the default of the provider.
        /// Limits: at most 2048 characters.
        /// </summary>
        public string? Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = RunnerGuard.OptionalText(value, 2048); }
        }

        /// <summary>
        /// Model name. Required for api.
        /// Limits: at most 256 characters.
        /// </summary>
        public string? Model
        {
            get { return _Model; }
            set { _Model = RunnerGuard.OptionalText(value, 256); }
        }

        /// <summary>
        /// How the key is sent.
        /// Values: default, bearer, header, query, none; default default.
        /// </summary>
        public string Auth
        {
            get { return _Auth; }
            set { _Auth = RunnerGuard.OneOf(value, "default", "bearer", "header", "query", "none"); }
        }

        /// <summary>
        /// Header name when auth is header.
        /// Limits: at most 128 characters.
        /// </summary>
        public string? AuthHeader
        {
            get { return _AuthHeader; }
            set { _AuthHeader = value == null ? null : RunnerGuard.HeaderName(value); }
        }

        /// <summary>
        /// Reference to a key on the runner. The key never crosses the link.
        /// Limits: env:NAME.
        /// </summary>
        public string? ApiKeyRef
        {
            get { return _ApiKeyRef; }
            set { _ApiKeyRef = RunnerGuard.SecretRef(value); }
        }

        /// <summary>
        /// Literal key that the server holds. The runner keeps it in memory only. Not with apiKeyRef.
        /// Limits: at most 8192 characters, no line breaks.
        /// </summary>
        public string? ApiKey
        {
            get { return _ApiKey; }
            set { _ApiKey = RunnerGuard.HeaderValue(value); }
        }

        /// <summary>
        /// Extra headers.
        /// Limits: at most 32 items.
        /// </summary>
        public List<RunnerHeader> Headers
        {
            get { return _Headers; }
            set { _Headers = RunnerGuard.Items(value, 32); }
        }

        /// <summary>
        /// Harness name, for example claude-code, when access is harness.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Harness
        {
            get { return _Harness; }
            set { _Harness = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Name of a command defined on the runner, when access is command.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Command
        {
            get { return _Command; }
            set { _Command = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Time limit of one request.
        /// Limits: 1 to 3600.
        /// Default 300.
        /// </summary>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = RunnerGuard.Range(value, 1, 3600); }
        }

        /// <summary>
        /// Time limit of one harness episode.
        /// Limits: 10 to 86400.
        /// Default 900.
        /// </summary>
        public int EpisodeTimeoutSeconds
        {
            get { return _EpisodeTimeoutSeconds; }
            set { _EpisodeTimeoutSeconds = RunnerGuard.Range(value, 10, 86400); }
        }

        /// <summary>
        /// Whether tools are offered to the model.
        /// Default true.
        /// </summary>
        public bool EnableTools { get; set; } = true;

        /// <inheritdoc />
        public void Validate()
        {
            foreach (RunnerHeader item in Headers) item.Validate();
            if (Access == RunnerAccessEnum.Api) RunnerGuard.Required(Model, "subject.model");
            if (Access == RunnerAccessEnum.Harness) RunnerGuard.Required(Harness, "subject.harness");
            if (Access == RunnerAccessEnum.Command) RunnerGuard.Required(Command, "subject.command");
            if (Auth == "header") RunnerGuard.Required(AuthHeader, "subject.authHeader");
            if (ApiKey != null && ApiKeyRef != null) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "Give apiKey or apiKeyRef, not both.");
        }
    }
}
