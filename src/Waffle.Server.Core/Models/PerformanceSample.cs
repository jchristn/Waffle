namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One timed request.
    /// </summary>
    public class PerformanceSample : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.PerformanceSample);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Probe = "";
        private int _Concurrency = 0;
        private int? _TargetInputTokens = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private double? _HeadersMs = null;
        private double? _FirstByteMs = null;
        private double? _FirstOutputMs = null;
        private double? _LastOutputMs = null;
        private double? _TotalMs = null;
        private double? _OutputTokensPerSecond = null;
        private double? _EndToEndTokensPerSecond = null;
        private string _Status = "";
        private Dictionary<string, string> _Missing = new Dictionary<string, string>();
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>psm_</c>.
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
        /// Order.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>latency</c>, <c>throughput</c>, <c>inputScaling</c>, <c>concurrency</c>, <c>contextWindow</c> or <c>cached</c>.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = Require.NotBlank(value); }
        }

        /// <summary>
        /// Workload.
        /// </summary>
        public string? Workload { get; set; }

        /// <summary>
        /// Whether it is a warm-up, left out of the statistics.
        /// </summary>
        public bool Warmup { get; set; } = false;

        /// <summary>
        /// Requests at the same time.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether other work was kept off the host, or null when that is not known.
        /// </summary>
        public bool? Exclusive { get; set; }

        /// <summary>
        /// Input size asked for.
        /// </summary>
        public int? TargetInputTokens
        {
            get { return _TargetInputTokens; }
            set { _TargetInputTokens = Require.AtLeastZero(value); }
        }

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
        /// <c>reported</c> or <c>estimated</c>.
        /// </summary>
        public string? TokensSource { get; set; }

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
        /// Output rate after first output.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output rate over the whole request.
        /// </summary>
        public double? EndToEndTokensPerSecond
        {
            get { return _EndToEndTokensPerSecond; }
            set { _EndToEndTokensPerSecond = Require.AtLeastZero(value); }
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
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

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
