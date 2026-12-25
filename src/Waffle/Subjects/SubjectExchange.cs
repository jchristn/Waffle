namespace Waffle.Subjects
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Measurements of one HTTP attempt. Offsets are milliseconds after the request was sent, from a monotonic clock. A
    /// null value was not measured. Text never contains configured secrets.
    /// </summary>
    public class SubjectExchange
    {
        private int? _StatusCode = null;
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
        private double _TotalMs = 0;
        private int _OutputParts = 0;
        private double? _GapMedianMs = null;
        private double? _GapP95Ms = null;
        private double? _GapMaxMs = null;
        private long _RequestBytes = 0;
        private long _ResponseBytes = 0;
        private Dictionary<string, string> _ResponseHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// When the request was sent, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Endpoint host and port.
        /// </summary>
        public string? Host { get; set; }

        /// <summary>
        /// HTTP version of the response, for example 1.1.
        /// </summary>
        public string? HttpVersion { get; set; }

        /// <summary>
        /// HTTP status, or null when no response arrived.
        /// Minimum 100, maximum 999.
        /// </summary>
        public int? StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Guard.Range(value, 100, 999); }
        }

        /// <summary>
        /// Whether a streamed response was asked for.
        /// </summary>
        public bool StreamRequested { get; set; } = false;

        /// <summary>
        /// Whether the response was streamed.
        /// </summary>
        public bool Streamed { get; set; } = false;

        /// <summary>
        /// Whether the endpoint refused streaming, so this attempt was sent again without it.
        /// </summary>
        public bool StreamRefused { get; set; } = false;

        /// <summary>
        /// Whether this request opened a connection. Null when the transport does not report it.
        /// </summary>
        public bool? ConnectionOpened { get; set; }

        /// <summary>
        /// Name lookup time, when a connection was opened.
        /// </summary>
        public double? DnsMs
        {
            get { return _DnsMs; }
            set { _DnsMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TCP connect time, when a connection was opened.
        /// </summary>
        public double? ConnectMs
        {
            get { return _ConnectMs; }
            set { _ConnectMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// TLS handshake time, when a connection was opened over HTTPS.
        /// </summary>
        public double? TlsMs
        {
            get { return _TlsMs; }
            set { _TlsMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the response headers.
        /// </summary>
        public double? HeadersMs
        {
            get { return _HeadersMs; }
            set { _HeadersMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the first body byte.
        /// </summary>
        public double? FirstByteMs
        {
            get { return _FirstByteMs; }
            set { _FirstByteMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the first reasoning part of a stream.
        /// </summary>
        public double? FirstReasoningMs
        {
            get { return _FirstReasoningMs; }
            set { _FirstReasoningMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the first answer text of a stream.
        /// </summary>
        public double? FirstTextMs
        {
            get { return _FirstTextMs; }
            set { _FirstTextMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the first tool call part of a stream.
        /// </summary>
        public double? FirstToolCallMs
        {
            get { return _FirstToolCallMs; }
            set { _FirstToolCallMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the first output of any kind in a stream.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the last output of a stream.
        /// </summary>
        public double? LastOutputMs
        {
            get { return _LastOutputMs; }
            set { _LastOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Offset of the end of the response, or of the failure.
        /// </summary>
        public double TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Parts of the stream that carried output.
        /// </summary>
        public int OutputParts
        {
            get { return _OutputParts; }
            set { _OutputParts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median time between two output parts.
        /// </summary>
        public double? GapMedianMs
        {
            get { return _GapMedianMs; }
            set { _GapMedianMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile of the time between two output parts.
        /// </summary>
        public double? GapP95Ms
        {
            get { return _GapP95Ms; }
            set { _GapP95Ms = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Longest time between two output parts.
        /// </summary>
        public double? GapMaxMs
        {
            get { return _GapMaxMs; }
            set { _GapMaxMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the request body.
        /// </summary>
        public long RequestBytes
        {
            get { return _RequestBytes; }
            set { _RequestBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the response body, after decompression.
        /// </summary>
        public long ResponseBytes
        {
            get { return _ResponseBytes; }
            set { _ResponseBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The provider's id for the request, or null.
        /// </summary>
        public string? ProviderRequestId { get; set; }

        /// <summary>
        /// Response headers from a fixed list: request ids, rate limits, server timing and content type.
        /// Null becomes empty.
        /// </summary>
        public Dictionary<string, string> ResponseHeaders
        {
            get { return _ResponseHeaders; }
            set { _ResponseHeaders = value ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
        }

        /// <summary>
        /// Request body, when capture was asked for.
        /// </summary>
        public string? RequestBody { get; set; }

        /// <summary>
        /// Response body, when capture was asked for. A streamed response is given as the equivalent complete response.
        /// </summary>
        public string? ResponseBody { get; set; }

        /// <summary>
        /// Timing of each output part, when capture was asked for.
        /// </summary>
        public List<StreamPart>? Parts { get; set; }
    }
}
