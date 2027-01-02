namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Subject to create or change.
    /// </summary>
    public class SubjectRequest
    {
        private string? _Name = null;
        private string? _Description = null;
        private SubjectAccessEnum? _Access = null;
        private string? _Provider = null;
        private string? _Endpoint = null;
        private string? _Model = null;
        private string? _Auth = null;
        private string? _AuthHeader = null;
        private string? _SecretId = null;
        private string? _KeyReference = null;
        private Dictionary<string, string>? _Headers = null;
        private Dictionary<string, string>? _HeaderSecrets = null;
        private int? _TimeoutSeconds = null;
        private string? _Harness = null;
        private string? _Command = null;
        private string? _Hardware = null;
        private decimal? _InputPricePerMillionTokens = null;
        private decimal? _OutputPricePerMillionTokens = null;
        private Dictionary<string, string>? _Labels = null;

        /// <summary>
        /// Display name. Required to create.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = Require.MaxLength(value, 1024); }
        }

        /// <summary>
        /// How it is reached. Default <c>api</c>.
        /// </summary>
        public SubjectAccessEnum? Access
        {
            get { return _Access; }
            set { _Access = Require.Defined(value); }
        }

        /// <summary>
        /// <c>openai</c>, <c>ollama</c>, <c>anthropic</c> or <c>gemini</c>. Default <c>openai</c>.
        /// </summary>
        public string? Provider
        {
            get { return _Provider; }
            set { _Provider = Require.MaxLength(value, 32); }
        }

        /// <summary>
        /// Base URL, http or https. With <c>ollama</c>, any path other than <c>/v1</c> means that Ollama's own API is below it.
        /// Link-local and metadata addresses are refused.
        /// </summary>
        public string? Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = Require.MaxLength(value, 2048); }
        }

        /// <summary>
        /// Model name. Required for <c>api</c> access.
        /// </summary>
        public string? Model
        {
            get { return _Model; }
            set { _Model = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// <c>default</c>, <c>bearer</c>, <c>header</c>, <c>query</c> or <c>none</c>.
        /// </summary>
        public string? Auth
        {
            get { return _Auth; }
            set { _Auth = Require.MaxLength(value, 16); }
        }

        /// <summary>
        /// Header name when <c>auth</c> is <c>header</c>.
        /// </summary>
        public string? AuthHeader
        {
            get { return _AuthHeader; }
            set { _AuthHeader = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Stored secret of the same tenant. An empty string removes it.
        /// </summary>
        public string? SecretId
        {
            get { return _SecretId; }
            set { _SecretId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Key held by the runner, such as <c>env:NAME</c>. Needs <c>runnerOnly</c>.
        /// </summary>
        public string? KeyReference
        {
            get { return _KeyReference; }
            set { _KeyReference = Require.MaxLength(value, 256); }
        }

        /// <summary>
        /// Extra headers with a readable value, at most 32 together with <c>headerSecrets</c>. Headers that carry keys, such as <c>Authorization</c>, are refused; name them in <c>headerSecrets</c>.
        /// </summary>
        public Dictionary<string, string>? Headers
        {
            get { return _Headers; }
            set { _Headers = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Extra headers that take their value from a stored secret of the same tenant: the id of the secret by header name. The value is sent as it is
        /// stored, so a secret for <c>Authorization</c> starts with a word such as <c>Bearer</c>.
        /// </summary>
        public Dictionary<string, string>? HeaderSecrets
        {
            get { return _HeaderSecrets; }
            set { _HeaderSecrets = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Time allowed for one attempt. Minimum 1, maximum 3600.
        /// </summary>
        public int? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Require.Range(value, 1, 3600); }
        }

        /// <summary>
        /// Whether the endpoint accepts tool definitions.
        /// </summary>
        public bool? EnableTools { get; set; }

        /// <summary>
        /// Harness name. Required for <c>harness</c> access.
        /// </summary>
        public string? Harness
        {
            get { return _Harness; }
            set { _Harness = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Command name. Required for <c>command</c> access.
        /// </summary>
        public string? Command
        {
            get { return _Command; }
            set { _Command = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// What the model runs on, such as <c>NVIDIA GB10</c>. An empty string removes it, and then a known service such as <c>Ollama Cloud</c> is named.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Whether only a runner may call it. Always true for <c>harness</c> and <c>command</c>.
        /// </summary>
        public bool? RunnerOnly { get; set; }

        /// <summary>
        /// Price in US dollars. Minimum 0, maximum 1000000.
        /// </summary>
        public decimal? InputPricePerMillionTokens
        {
            get { return _InputPricePerMillionTokens; }
            set { _InputPricePerMillionTokens = Require.Range(value, 0, 1000000); }
        }

        /// <summary>
        /// Price in US dollars. Minimum 0, maximum 1000000.
        /// </summary>
        public decimal? OutputPricePerMillionTokens
        {
            get { return _OutputPricePerMillionTokens; }
            set { _OutputPricePerMillionTokens = Require.Range(value, 0, 1000000); }
        }

        /// <summary>
        /// Free labels, at most 32.
        /// </summary>
        public Dictionary<string, string>? Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Whether it can be used in new runs.
        /// </summary>
        public bool? Active { get; set; }
    }
}
