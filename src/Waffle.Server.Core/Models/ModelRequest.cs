namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One logical request to a model, including its retries.
    /// </summary>
    public class ModelRequest : IEntity
    {
        private string _Id = Ids.New(Ids.ModelRequest);
        private string _TenantId = "";
        private string _RunId = "";
        private string _Purpose = "";
        private int _MessageCount = 0;
        private int _ToolDefinitionCount = 0;
        private long _ToolDefinitionBytes = 0;
        private long? _EstimatedInputTokens = null;
        private Dictionary<string, string> _Sampling = new Dictionary<string, string>();
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private int _Attempts = 0;
        private string _Status = "";
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private long? _CachedInputTokens = null;
        private long? _CacheWriteTokens = null;
        private long? _ReasoningTokens = null;
        private decimal? _CostUsd = null;
        private Dictionary<string, string> _Missing = new Dictionary<string, string>();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>mrq_</c>.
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
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial.
        /// </summary>
        public string? TrialId { get; set; }

        /// <summary>
        /// Turn.
        /// </summary>
        public string? TurnId { get; set; }

        /// <summary>
        /// Check, for a judge request.
        /// </summary>
        public string? CheckId { get; set; }

        /// <summary>
        /// <c>subject</c>, <c>judge</c>, <c>performance</c> or <c>workspace</c>.
        /// </summary>
        public string Purpose
        {
            get { return _Purpose; }
            set { _Purpose = value ?? ""; }
        }

        /// <summary>
        /// Provider.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Model asked for.
        /// </summary>
        public string? RequestedModel { get; set; }

        /// <summary>
        /// Model that answered.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Endpoint host.
        /// </summary>
        public string? EndpointHost { get; set; }

        /// <summary>
        /// <c>auto</c>, <c>on</c> or <c>off</c>.
        /// </summary>
        public string? StreamingMode { get; set; }

        /// <summary>
        /// Whether the reply was streamed.
        /// </summary>
        public bool? Streamed { get; set; }

        /// <summary>
        /// Messages sent.
        /// </summary>
        public int MessageCount
        {
            get { return _MessageCount; }
            set { _MessageCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool definitions sent.
        /// </summary>
        public int ToolDefinitionCount
        {
            get { return _ToolDefinitionCount; }
            set { _ToolDefinitionCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the tool definitions.
        /// </summary>
        public long ToolDefinitionBytes
        {
            get { return _ToolDefinitionBytes; }
            set { _ToolDefinitionBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens.
        /// </summary>
        public long? EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Sampling settings sent.
        /// </summary>
        public Dictionary<string, string> Sampling
        {
            get { return _Sampling; }
            set { _Sampling = Require.NoNulls(value); }
        }

        /// <summary>
        /// Milliseconds from the start of the run.
        /// </summary>
        public double? StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration with retries.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts.
        /// </summary>
        public int Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>succeeded</c>, <c>failed</c> or <c>cancelled</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Why the model stopped.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// What kept the request from being sent, or null when it was sent.
        /// </summary>
        public string? RefusedBy { get; set; }

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens read from a cache.
        /// </summary>
        public long? CachedInputTokens
        {
            get { return _CachedInputTokens; }
            set { _CachedInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens written to a cache.
        /// </summary>
        public long? CacheWriteTokens
        {
            get { return _CacheWriteTokens; }
            set { _CacheWriteTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning tokens.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>reported</c> or <c>estimated</c>.
        /// </summary>
        public string? TokensSource { get; set; }

        /// <summary>
        /// Cost in US dollars.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Kind of error.
        /// </summary>
        public string? ErrorClass { get; set; }

        /// <summary>
        /// Request body.
        /// </summary>
        public string? RequestPayloadId { get; set; }

        /// <summary>
        /// Response body.
        /// </summary>
        public string? ResponsePayloadId { get; set; }

        /// <summary>
        /// Reasons for missing fields.
        /// </summary>
        public Dictionary<string, string> Missing
        {
            get { return _Missing; }
            set { _Missing = Require.NoNulls(value); }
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
