namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Security;

    /// <summary>
    /// A model endpoint, harness or command that can be evaluated.
    /// </summary>
    public class Subject : IEntity
    {
        private string _Id = Ids.New(Ids.Subject);
        private string _TenantId = "";
        private string _Name = "";
        private SubjectAccessEnum _Access = default;
        private string _Auth = "default";
        private Dictionary<string, string> _Headers = new Dictionary<string, string>();
        private Dictionary<string, string> _HeaderSecrets = new Dictionary<string, string>();
        private string? _Hardware = null;
        private int _TimeoutSeconds = 300;
        private decimal? _InputPricePerMillionTokens = null;
        private decimal? _OutputPricePerMillionTokens = null;
        private Dictionary<string, string> _Labels = new Dictionary<string, string>();
        private DateTime? _LastTestUtc = null;
        private DateTime _UpdatedUtc = Require.Now();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>sub_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Display name, unique within the tenant.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Require.NotBlank(value); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// How it is reached.
        /// </summary>
        public SubjectAccessEnum Access
        {
            get { return _Access; }
            set { _Access = Require.Defined(value); }
        }

        /// <summary>
        /// <c>openai</c>, <c>ollama</c>, <c>anthropic</c> or <c>gemini</c>. For <c>api</c> access.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Base URL. Null uses the provider's public endpoint.
        /// </summary>
        public string? Endpoint { get; set; }

        /// <summary>
        /// Model name.
        /// </summary>
        public string? Model { get; set; }

        /// <summary>
        /// <c>default</c>, <c>bearer</c>, <c>header</c>, <c>query</c> or <c>none</c>. Default default.
        /// </summary>
        public string Auth
        {
            get { return _Auth; }
            set { _Auth = value ?? "default"; }
        }

        /// <summary>
        /// Header name when <c>auth</c> is <c>header</c>.
        /// </summary>
        public string? AuthHeader { get; set; }

        /// <summary>
        /// Stored secret that holds the endpoint key.
        /// </summary>
        public string? SecretId { get; set; }

        /// <summary>
        /// Key held by the runner, such as <c>env:OPENAI_API_KEY</c>. The server never sees the key.
        /// </summary>
        public string? KeyReference { get; set; }

        /// <summary>
        /// Extra request headers with a readable value. Viewers do not see values that seem to be keys.
        /// </summary>
        public Dictionary<string, string> Headers
        {
            get { return _Headers; }
            set { _Headers = Require.NoNulls(value); }
        }

        /// <summary>
        /// Extra request headers that take their value from a stored secret: the id of the secret by header name.
        /// </summary>
        public Dictionary<string, string> HeaderSecrets
        {
            get { return _HeaderSecrets; }
            set { _HeaderSecrets = Require.NoNulls(value); }
        }

        /// <summary>
        /// Names of the headers whose readable value seems to be a key. It should be stored as a secret and named in <c>headerSecrets</c>.
        /// </summary>
        public IReadOnlyList<string> HeaderWarnings
        {
            get { return HeaderSecrecy.Suspicious(_Headers); }
        }

        /// <summary>
        /// Time allowed for one attempt. Minimum 1, maximum 3600. Default 300.
        /// </summary>
        public int TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Require.Range(value, 1, 3600); }
        }

        /// <summary>
        /// Whether the endpoint accepts tool definitions. Default true.
        /// </summary>
        public bool EnableTools { get; set; } = true;

        /// <summary>
        /// Harness name for <c>harness</c> access.
        /// </summary>
        public string? Harness { get; set; }

        /// <summary>
        /// Name of a command defined on the runner, for <c>command</c> access.
        /// </summary>
        public string? Command { get; set; }

        /// <summary>
        /// What the model runs on, such as <c>NVIDIA GB10</c>: the hardware or the service behind the endpoint. Each run keeps it. Null uses the name of a known service, such as <c>Ollama Cloud</c>.
        /// </summary>
        public string? Hardware
        {
            get { return _Hardware; }
            set { _Hardware = Require.MaxLength(value, 128); }
        }

        /// <summary>
        /// Whether only a runner may call it.
        /// </summary>
        public bool RunnerOnly { get; set; } = false;

        /// <summary>
        /// Price in US dollars per million input tokens.
        /// </summary>
        public decimal? InputPricePerMillionTokens
        {
            get { return _InputPricePerMillionTokens; }
            set { _InputPricePerMillionTokens = Require.Money(value); }
        }

        /// <summary>
        /// Price in US dollars per million output tokens.
        /// </summary>
        public decimal? OutputPricePerMillionTokens
        {
            get { return _OutputPricePerMillionTokens; }
            set { _OutputPricePerMillionTokens = Require.Money(value); }
        }

        /// <summary>
        /// Free labels.
        /// </summary>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether it can be used in new runs. Default true.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Last connection test.
        /// </summary>
        public DateTime? LastTestUtc
        {
            get { return _LastTestUtc; }
            set { _LastTestUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Result of the last connection test.
        /// </summary>
        public bool? LastTestSucceeded { get; set; }

        /// <summary>
        /// Message of the last connection test.
        /// </summary>
        public string? LastTestMessage { get; set; }

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }
    }
}
