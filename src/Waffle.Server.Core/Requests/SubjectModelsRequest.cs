namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Endpoint to list the models of, before a subject is saved for it. Nothing of it is stored.
    /// </summary>
    public class SubjectModelsRequest
    {
        private string? _Provider = null;
        private string? _Endpoint = null;
        private string? _Auth = null;
        private string? _AuthHeader = null;
        private string? _SecretId = null;
        private string? _ApiKey = null;
        private string? _KeyReference = null;
        private Dictionary<string, string>? _Headers = null;
        private Dictionary<string, string>? _HeaderSecrets = null;

        /// <summary>
        /// <c>openai</c>, <c>ollama</c>, <c>anthropic</c> or <c>gemini</c>. Default <c>openai</c>.
        /// </summary>
        public string? Provider
        {
            get { return _Provider; }
            set { _Provider = Require.MaxLength(value, 32); }
        }

        /// <summary>
        /// Base URL, http or https. Required. With <c>ollama</c>, any path other than <c>/v1</c> means that Ollama's own API is below it.
        /// Link-local and metadata addresses are refused.
        /// </summary>
        public string? Endpoint
        {
            get { return _Endpoint; }
            set { _Endpoint = Require.MaxLength(value, 2048); }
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
        /// Stored secret of the same tenant that holds the key.
        /// </summary>
        public string? SecretId
        {
            get { return _SecretId; }
            set { _SecretId = Require.MaxLength(value, 64); }
        }

        /// <summary>
        /// Key that is not stored yet, instead of <c>secretId</c>. It is used once and never stored, logged or returned.
        /// </summary>
        public string? ApiKey
        {
            get { return _ApiKey; }
            set { _ApiKey = Require.MaxLength(value, 65536); }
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
        /// Extra headers, as in <c>SubjectRequest</c>.
        /// </summary>
        public Dictionary<string, string>? Headers
        {
            get { return _Headers; }
            set { _Headers = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Extra headers from stored secrets, as in <c>SubjectRequest</c>.
        /// </summary>
        public Dictionary<string, string>? HeaderSecrets
        {
            get { return _HeaderSecrets; }
            set { _HeaderSecrets = Require.NoNullsIfGiven(value); }
        }

        /// <summary>
        /// Whether only a runner can reach the endpoint. A connected runner is asked then.
        /// </summary>
        public bool? RunnerOnly { get; set; }
    }
}
