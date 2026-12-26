namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Subjects;

    /// <summary>
    /// One attempt to send a request. Offsets count from the moment it was sent.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class AttemptTelemetry : TelemetryUsage
    {
        private long? _Number = null;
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
        private long? _Chunks = null;
        private double? _OutputTokensPerSecond = null;
        private double? _EndToEndTokensPerSecond = null;
        private long? _RequestBytes = null;
        private long? _ResponseBytes = null;
        private long? _StatusCode = null;
        private long? _MalformedToolCalls = null;
        private SubjectFailureEnum? _ErrorClass = null;
        private TelemetryRetryEnum? _RetryDecision = null;
        private double? _RetryDelayMs = null;
        private double? _RetryAfterMs = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Attempt; }
        }

        /// <summary>
        /// Attempt number, from 1.
        /// Minimum 0.
        /// </summary>
        public long? Number
        {
            get { return _Number; }
            set { _Number = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// When the request was sent.
        /// </summary>
        public DateTime? SentUtc { get; set; }

        /// <summary>
        /// Wait for the shared concurrency limit and for room in a budget before sending.
        /// Minimum 0.
        /// </summary>
        public double? LimiterWaitMs
        {
            get { return _LimiterWaitMs; }
            set { _LimiterWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Wait for the request rate limit before sending.
        /// Minimum 0.
        /// </summary>
        public double? RateLimitWaitMs
        {
            get { return _RateLimitWaitMs; }
            set { _RateLimitWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Host and port.
        /// </summary>
        public string? EndpointHost { get; set; }

        /// <summary>
        /// Whether an open connection was used.
        /// </summary>
        public bool? ConnectionReused { get; set; }

        /// <summary>
        /// Name lookup time.
        /// Minimum 0.
        /// </summary>
        public double? DnsMs
        {
            get { return _DnsMs; }
            set { _DnsMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TCP connect time.
        /// Minimum 0.
        /// </summary>
        public double? ConnectMs
        {
            get { return _ConnectMs; }
            set { _ConnectMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TLS handshake time.
        /// Minimum 0.
        /// </summary>
        public double? TlsMs
        {
            get { return _TlsMs; }
            set { _TlsMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the response headers.
        /// Minimum 0.
        /// </summary>
        public double? HeadersMs
        {
            get { return _HeadersMs; }
            set { _HeadersMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first byte of the body.
        /// Minimum 0.
        /// </summary>
        public double? FirstByteMs
        {
            get { return _FirstByteMs; }
            set { _FirstByteMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first reasoning.
        /// Minimum 0.
        /// </summary>
        public double? FirstReasoningMs
        {
            get { return _FirstReasoningMs; }
            set { _FirstReasoningMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first answer text.
        /// Minimum 0.
        /// </summary>
        public double? FirstTextMs
        {
            get { return _FirstTextMs; }
            set { _FirstTextMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first part of a tool call.
        /// Minimum 0.
        /// </summary>
        public double? FirstToolCallMs
        {
            get { return _FirstToolCallMs; }
            set { _FirstToolCallMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to first output of any kind. Waffle cannot see how the provider spent it.
        /// Minimum 0.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the last output.
        /// Minimum 0.
        /// </summary>
        public double? LastOutputMs
        {
            get { return _LastOutputMs; }
            set { _LastOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the end of the response or to the failure.
        /// Minimum 0.
        /// </summary>
        public double? TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median time between two parts of the output.
        /// Minimum 0.
        /// </summary>
        public double? GapMedianMs
        {
            get { return _GapMedianMs; }
            set { _GapMedianMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile of the time between two parts.
        /// Minimum 0.
        /// </summary>
        public double? GapP95Ms
        {
            get { return _GapP95Ms; }
            set { _GapP95Ms = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Longest time between two parts.
        /// Minimum 0.
        /// </summary>
        public double? GapMaxMs
        {
            get { return _GapMaxMs; }
            set { _GapMaxMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Parts of the stream that carried output.
        /// Minimum 0.
        /// </summary>
        public long? Chunks
        {
            get { return _Chunks; }
            set { _Chunks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens after the first output, per second.
        /// Minimum 0.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens over the whole attempt, per second.
        /// Minimum 0.
        /// </summary>
        public double? EndToEndTokensPerSecond
        {
            get { return _EndToEndTokensPerSecond; }
            set { _EndToEndTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the request body.
        /// Minimum 0.
        /// </summary>
        public long? RequestBytes
        {
            get { return _RequestBytes; }
            set { _RequestBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the response body after decompression.
        /// Minimum 0.
        /// </summary>
        public long? ResponseBytes
        {
            get { return _ResponseBytes; }
            set { _ResponseBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// HTTP version of the response.
        /// </summary>
        public string? HttpVersion { get; set; }

        /// <summary>
        /// HTTP status.
        /// Minimum 0.
        /// </summary>
        public long? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether this attempt asked for a stream.
        /// </summary>
        public bool? StreamRequested { get; set; }

        /// <summary>
        /// Whether the response was streamed.
        /// </summary>
        public bool? Streamed { get; set; }

        /// <summary>
        /// Whether the endpoint refused streaming, so the request was sent again without it.
        /// </summary>
        public bool? StreamRefused { get; set; }

        /// <summary>
        /// Response headers from a fixed list.
        /// </summary>
        public Dictionary<string, string>? ResponseHeaders { get; set; }

        /// <summary>
        /// Rate limit headers.
        /// </summary>
        public Dictionary<string, string>? RateLimitHeaders { get; set; }

        /// <summary>
        /// The provider's id for the request.
        /// </summary>
        public string? ProviderRequestId { get; set; }

        /// <summary>
        /// Model the endpoint said it used.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Finish reason.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// Tool calls in the response that could not be read.
        /// Minimum 0.
        /// </summary>
        public long? MalformedToolCalls
        {
            get { return _MalformedToolCalls; }
            set { _MalformedToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Kind of failure.
        /// </summary>
        public SubjectFailureEnum? ErrorClass
        {
            get { return _ErrorClass; }
            set { _ErrorClass = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Whether the failure was worth a retry.
        /// </summary>
        public bool? Transient { get; set; }

        /// <summary>
        /// What was done after the attempt.
        /// </summary>
        public TelemetryRetryEnum? RetryDecision
        {
            get { return _RetryDecision; }
            set { _RetryDecision = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Wait before the next attempt.
        /// Minimum 0.
        /// </summary>
        public double? RetryDelayMs
        {
            get { return _RetryDelayMs; }
            set { _RetryDelayMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Wait the endpoint asked for.
        /// Minimum 0.
        /// </summary>
        public double? RetryAfterMs
        {
            get { return _RetryAfterMs; }
            set { _RetryAfterMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time, kind and size of each part of the stream.
        /// </summary>
        public List<StreamPart>? Parts { get; set; }

        /// <summary>
        /// Request body, when it differs from the one on the request.
        /// </summary>
        public string? RequestBody { get; set; }

        /// <summary>
        /// Response body. A stream is given as the equivalent complete response.
        /// </summary>
        public string? ResponseBody { get; set; }

        /// <summary>
        /// Reasoning text the provider returned.
        /// </summary>
        public string? Reasoning { get; set; }
    }
}
