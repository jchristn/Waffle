namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One HTTP request to this server. Secrets are redacted.
    /// </summary>
    public class RequestHistoryEntry : IEntity
    {
        private string _Id = Ids.New(Ids.RequestHistoryEntry);
        private string _Method = "";
        private string _Path = "";
        private string _Url = "";
        private int _StatusCode = 0;
        private double _DurationMs = 0;
        private Dictionary<string, string> _RequestHeaders = new Dictionary<string, string>();
        private long _RequestBodyBytes = 0;
        private Dictionary<string, string> _ResponseHeaders = new Dictionary<string, string>();
        private long _ResponseBodyBytes = 0;
        private DateTime? _CompletedUtc = null;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>rqh_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant. Null for records of the server itself.
        /// </summary>
        public string? TenantId { get; set; }

        /// <summary>
        /// Caller.
        /// </summary>
        public string? UserId { get; set; }

        /// <summary>
        /// Credential used.
        /// </summary>
        public string? CredentialId { get; set; }

        /// <summary>
        /// Email address or access key of the caller.
        /// </summary>
        public string? Principal { get; set; }

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string Method
        {
            get { return _Method; }
            set { _Method = value ?? ""; }
        }

        /// <summary>
        /// Route template.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Path and query as received.
        /// </summary>
        public string Url
        {
            get { return _Url; }
            set { _Url = value ?? ""; }
        }

        /// <summary>
        /// Response status.
        /// </summary>
        public int StatusCode
        {
            get { return _StatusCode; }
            set { _StatusCode = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; }

        /// <summary>
        /// Request id.
        /// </summary>
        public string? RequestId { get; set; }

        /// <summary>
        /// Trace id.
        /// </summary>
        public string? TraceId { get; set; }

        /// <summary>
        /// Request headers.
        /// </summary>
        public Dictionary<string, string> RequestHeaders
        {
            get { return _RequestHeaders; }
            set { _RequestHeaders = Require.NoNulls(value); }
        }

        /// <summary>
        /// Request body, possibly cut.
        /// </summary>
        public string? RequestBody { get; set; }

        /// <summary>
        /// Size of the request body.
        /// </summary>
        public long RequestBodyBytes
        {
            get { return _RequestBodyBytes; }
            set { _RequestBodyBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the request body was cut.
        /// </summary>
        public bool RequestBodyTruncated { get; set; } = false;

        /// <summary>
        /// Response headers.
        /// </summary>
        public Dictionary<string, string> ResponseHeaders
        {
            get { return _ResponseHeaders; }
            set { _ResponseHeaders = Require.NoNulls(value); }
        }

        /// <summary>
        /// Response body, possibly cut.
        /// </summary>
        public string? ResponseBody { get; set; }

        /// <summary>
        /// Size of the response body.
        /// </summary>
        public long ResponseBodyBytes
        {
            get { return _ResponseBodyBytes; }
            set { _ResponseBodyBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the response body was cut.
        /// </summary>
        public bool ResponseBodyTruncated { get; set; } = false;

        /// <summary>
        /// When the response was sent.
        /// </summary>
        public DateTime? CompletedUtc
        {
            get { return _CompletedUtc; }
            set { _CompletedUtc = Require.Utc(value); }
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
