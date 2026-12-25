namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One HTTP attempt of a model request.
    /// </summary>
    public class RequestAttempt : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.RequestAttempt);
        private string _TenantId = "";
        private string _RunId = "";
        private string _RequestId = "";
        private int _Number = 0;
        private double? _StartOffsetMs = null;
        private double? _LimiterWaitMs = null;
        private double? _RateLimitWaitMs = null;
        private double? _DnsMs = null;
        private double? _ConnectMs = null;
        private double? _TlsMs = null;
        private double? _HeadersMs = null;
        private double? _FirstByteMs = null;
        private double? _FirstReasoningMs = null;
        private double? _FirstTextMs = null;
        private double? _FirstToolCallMs = null;
        private double? _FirstOutputMs = null;
        private double? _LastOutputMs = null;
        private double? _TotalMs = null;
        private double? _GapMedianMs = null;
        private double? _GapP95Ms = null;
        private double? _GapMaxMs = null;
        private int? _OutputParts = null;
        private long? _RequestBytes = null;
        private long? _ResponseBytes = null;
        private int? _StatusCode = null;
        private Dictionary<string, string> _ResponseHeaders = new Dictionary<string, string>();
        private double? _RetryDelayMs = null;
        private Dictionary<string, string> _Missing = new Dictionary<string, string>();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>att_</c>.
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
        /// Model request.
        /// </summary>
        public string RequestId
        {
            get { return _RequestId; }
            set { _RequestId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial.
        /// </summary>
        public string? TrialId { get; set; }

        /// <summary>
        /// Attempt number, from 1.
        /// </summary>
        public int Number
        {
            get { return _Number; }
            set { _Number = Require.AtLeastZero(value); }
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
        /// Time waiting for a concurrency slot.
        /// </summary>
        public double? LimiterWaitMs
        {
            get { return _LimiterWaitMs; }
            set { _LimiterWaitMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time waiting for the rate limit.
        /// </summary>
        public double? RateLimitWaitMs
        {
            get { return _RateLimitWaitMs; }
            set { _RateLimitWaitMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether a new connection was opened.
        /// </summary>
        public bool? ConnectionOpened { get; set; }

        /// <summary>
        /// Name lookup.
        /// </summary>
        public double? DnsMs
        {
            get { return _DnsMs; }
            set { _DnsMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// TCP connection.
        /// </summary>
        public double? ConnectMs
        {
            get { return _ConnectMs; }
            set { _ConnectMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// TLS handshake.
        /// </summary>
        public double? TlsMs
        {
            get { return _TlsMs; }
            set { _TlsMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to response headers.
        /// </summary>
        public double? HeadersMs
        {
            get { return _HeadersMs; }
            set { _HeadersMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first byte.
        /// </summary>
        public double? FirstByteMs
        {
            get { return _FirstByteMs; }
            set { _FirstByteMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first reasoning.
        /// </summary>
        public double? FirstReasoningMs
        {
            get { return _FirstReasoningMs; }
            set { _FirstReasoningMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first text.
        /// </summary>
        public double? FirstTextMs
        {
            get { return _FirstTextMs; }
            set { _FirstTextMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first tool call.
        /// </summary>
        public double? FirstToolCallMs
        {
            get { return _FirstToolCallMs; }
            set { _FirstToolCallMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first output.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to last output.
        /// </summary>
        public double? LastOutputMs
        {
            get { return _LastOutputMs; }
            set { _LastOutputMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Total time.
        /// </summary>
        public double? TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median gap between outputs.
        /// </summary>
        public double? GapMedianMs
        {
            get { return _GapMedianMs; }
            set { _GapMedianMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile gap between outputs.
        /// </summary>
        public double? GapP95Ms
        {
            get { return _GapP95Ms; }
            set { _GapP95Ms = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Longest gap between outputs.
        /// </summary>
        public double? GapMaxMs
        {
            get { return _GapMaxMs; }
            set { _GapMaxMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Streamed parts.
        /// </summary>
        public int? OutputParts
        {
            get { return _OutputParts; }
            set { _OutputParts = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Bytes sent.
        /// </summary>
        public long? RequestBytes
        {
            get { return _RequestBytes; }
            set { _RequestBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Bytes received.
        /// </summary>
        public long? ResponseBytes
        {
            get { return _ResponseBytes; }
            set { _ResponseBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// HTTP version.
        /// </summary>
        public string? HttpVersion { get; set; }

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Allowed response headers.
        /// </summary>
        public Dictionary<string, string> ResponseHeaders
        {
            get { return _ResponseHeaders; }
            set { _ResponseHeaders = Require.NoNulls(value); }
        }

        /// <summary>
        /// Provider request id.
        /// </summary>
        public string? ProviderRequestId { get; set; }

        /// <summary>
        /// Kind of error.
        /// </summary>
        public string? ErrorClass { get; set; }

        /// <summary>
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// <c>retried</c>, <c>gaveUp</c> or <c>notRetryable</c>.
        /// </summary>
        public string? RetryDecision { get; set; }

        /// <summary>
        /// Delay before the next attempt.
        /// </summary>
        public double? RetryDelayMs
        {
            get { return _RetryDelayMs; }
            set { _RetryDelayMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Why the model stopped.
        /// </summary>
        public string? FinishReason { get; set; }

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

        /// <inheritdoc />
        public bool ContentWithheld { get; set; } = false;

        /// <inheritdoc />
        public void WithholdContent()
        {
            ContentWithheld = !String.IsNullOrEmpty(Error);
            Error = null;
        }
    }
}
