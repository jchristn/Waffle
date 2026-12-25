namespace Waffle.Subjects.Api
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hosting;

    /// <summary>
    /// Settings for an API subject.
    /// </summary>
    public class ApiSubjectOptions
    {
        private string _Model = "";
        private Dictionary<string, string> _Headers = new Dictionary<string, string>();

        /// <summary>
        /// Wire format. Default OpenAi.
        /// </summary>
        public ApiProviderEnum Provider { get; set; } = ApiProviderEnum.OpenAi;

        /// <summary>
        /// Base URL. Null uses the provider default (https://api.openai.com/v1, https://api.anthropic.com/v1, https://generativelanguage.googleapis.com/v1beta).
        /// </summary>
        public Uri? Endpoint { get; set; }

        /// <summary>
        /// Model name. Required.
        /// Null becomes the default.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = value ?? ""; }
        }

        /// <summary>
        /// API key, or null. Never written to reports or logs.
        /// </summary>
        public string? ApiKey { get; set; }

        /// <summary>
        /// Where the key came from, for the report (for example env:OPENAI_API_KEY).
        /// </summary>
        public string? ApiKeySource { get; set; }

        /// <summary>
        /// How the key is sent. Default follows the provider.
        /// </summary>
        public AuthModeEnum AuthMode { get; set; } = AuthModeEnum.Default;

        /// <summary>
        /// Header name when AuthMode is Header.
        /// </summary>
        public string? AuthHeader { get; set; }

        /// <summary>
        /// Extra headers (name to value). Values are treated as secrets.
        /// Null becomes the default.
        /// </summary>
        public Dictionary<string, string> Headers
        {
            get { return _Headers; }
            set { _Headers = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Per-request timeout in seconds, 1 to 3600. Default 300.
        /// </summary>
        public int TimeoutSeconds { get; set; } = 300;

        /// <summary>
        /// anthropic-version header. Default 2023-06-01.
        /// </summary>
        public string? AnthropicVersion { get; set; } = "2023-06-01";

        /// <summary>
        /// max_tokens sent to Anthropic when the sampling settings leave it null. Default 4096.
        /// </summary>
        public int DefaultMaxTokens { get; set; } = 4096;

        /// <summary>
        /// True to send tool definitions (native tool calling). Default true.
        /// </summary>
        public bool EnableTools { get; set; } = true;

        /// <summary>
        /// HTTP transport, or null for the shared one.
        /// </summary>
        public IHttpTransport? Transport { get; set; }
    }
}
