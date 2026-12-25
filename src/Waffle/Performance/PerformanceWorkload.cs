namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of one workload: requests of the same size, sent the same way. Counts and statistics cover measured requests; warm-up
    /// requests are counted separately. Failed requests are counted and are not part of any statistic.
    /// </summary>
    public class PerformanceWorkload
    {
        private string _Probe = "";
        private string _Name = "";
        private int _TargetInputTokens = 0;
        private int _RequestedOutputTokens = 0;
        private int _Concurrency = 0;
        private int _PlannedIterations = 0;
        private int _WarmupRequests = 0;
        private int _Requests = 0;
        private int _Succeeded = 0;
        private int _Failed = 0;
        private int _Retries = 0;
        private int _Interrupted = 0;
        private double? _FailureRate = null;
        private Dictionary<string, int> _Failures = new Dictionary<string, int>(StringComparer.Ordinal);
        private int _PeakInFlight = 0;
        private double? _DurationMs = null;
        private double? _RequestsPerSecond = null;
        private double? _TotalOutputTokensPerSecond = null;
        private MetricStatistics _Headers = new MetricStatistics();
        private MetricStatistics _FirstByte = new MetricStatistics();
        private MetricStatistics _FirstOutput = new MetricStatistics();
        private MetricStatistics _LastOutput = new MetricStatistics();
        private MetricStatistics _Total = new MetricStatistics();
        private MetricStatistics _OutputRate = new MetricStatistics();
        private MetricStatistics _EndToEndRate = new MetricStatistics();
        private MetricStatistics _InputTokens = new MetricStatistics();
        private MetricStatistics _OutputTokens = new MetricStatistics();
        private Dictionary<string, string> _Missing = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Probe name.
        /// Not null; one of PerformanceProbes.All.
        /// </summary>
        public string Probe
        {
            get { return _Probe; }
            set { _Probe = PerformanceProbes.Checked(value, nameof(Probe)); }
        }

        /// <summary>
        /// Workload name, for example "input-scaling/32000".
        /// Not null.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotNull(value); }
        }

        /// <summary>
        /// Input tokens aimed for. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int TargetInputTokens
        {
            get { return _TargetInputTokens; }
            set { _TargetInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens asked for. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int RequestedOutputTokens
        {
            get { return _RequestedOutputTokens; }
            set { _RequestedOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Simultaneous clients. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the prompts shared their beginning, so that a prompt cache could help.
        /// </summary>
        public bool SharedPrompt { get; set; } = false;

        /// <summary>
        /// Measured iterations planned, for all clients together. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int PlannedIterations
        {
            get { return _PlannedIterations; }
            set { _PlannedIterations = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Warm-up requests sent, retries included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int WarmupRequests
        {
            get { return _WarmupRequests; }
            set { _WarmupRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Measured requests sent, retries included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Measured requests that succeeded. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Succeeded
        {
            get { return _Succeeded; }
            set { _Succeeded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Measured requests that failed. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Failed
        {
            get { return _Failed; }
            set { _Failed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed measured requests that were sent again. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests that were in flight when the measurement stopped. They are not failures and have no sample. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Interrupted
        {
            get { return _Interrupted; }
            set { _Interrupted = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed divided by measured requests, or null when none were sent. Clamped to 0 to 1.
        /// </summary>
        public double? FailureRate
        {
            get { return _FailureRate; }
            set { _FailureRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Failed measured requests by kind of failure.
        /// Not null.
        /// </summary>
        public Dictionary<string, int> Failures
        {
            get { return _Failures; }
            set { _Failures = Guard.NotNull(value); }
        }

        /// <summary>
        /// Whether every planned iteration ran and at least one request succeeded. False for a skipped workload.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why the workload was skipped on purpose, or null.
        /// </summary>
        public string? SkipReason { get; set; }

        /// <summary>
        /// Why the workload is incomplete, or null.
        /// </summary>
        public string? IncompleteReason { get; set; }

        /// <summary>
        /// Most measured requests in flight at the same time. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int PeakInFlight
        {
            get { return _PeakInFlight; }
            set { _PeakInFlight = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// From the first measured request to the end of the last one. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Successful requests per second of the concurrency probe. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? RequestsPerSecond
        {
            get { return _RequestsPerSecond; }
            set { _RequestsPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens per second of all clients together, for the concurrency probe. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? TotalOutputTokensPerSecond
        {
            get { return _TotalOutputTokensPerSecond; }
            set { _TotalOutputTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether TotalOutputTokensPerSecond rests on an estimated token count.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Time to the response headers.
        /// Not null.
        /// </summary>
        public MetricStatistics Headers
        {
            get { return _Headers; }
            set { _Headers = Guard.NotNull(value); }
        }

        /// <summary>
        /// Time to the first byte of the body.
        /// Not null.
        /// </summary>
        public MetricStatistics FirstByte
        {
            get { return _FirstByte; }
            set { _FirstByte = Guard.NotNull(value); }
        }

        /// <summary>
        /// Time to the first output.
        /// Not null.
        /// </summary>
        public MetricStatistics FirstOutput
        {
            get { return _FirstOutput; }
            set { _FirstOutput = Guard.NotNull(value); }
        }

        /// <summary>
        /// Time to the last output.
        /// Not null.
        /// </summary>
        public MetricStatistics LastOutput
        {
            get { return _LastOutput; }
            set { _LastOutput = Guard.NotNull(value); }
        }

        /// <summary>
        /// Time to the end of the response.
        /// Not null.
        /// </summary>
        public MetricStatistics Total
        {
            get { return _Total; }
            set { _Total = Guard.NotNull(value); }
        }

        /// <summary>
        /// Output tokens per second after the first output.
        /// Not null.
        /// </summary>
        public MetricStatistics OutputRate
        {
            get { return _OutputRate; }
            set { _OutputRate = Guard.NotNull(value); }
        }

        /// <summary>
        /// Output tokens per second over the whole request.
        /// Not null.
        /// </summary>
        public MetricStatistics EndToEndRate
        {
            get { return _EndToEndRate; }
            set { _EndToEndRate = Guard.NotNull(value); }
        }

        /// <summary>
        /// Input tokens of each request.
        /// Not null.
        /// </summary>
        public MetricStatistics InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.NotNull(value); }
        }

        /// <summary>
        /// Output tokens of each request.
        /// Not null.
        /// </summary>
        public MetricStatistics OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.NotNull(value); }
        }

        /// <summary>
        /// Reason for each null value, by property name in camel case.
        /// Not null.
        /// </summary>
        public Dictionary<string, string> Missing
        {
            get { return _Missing; }
            set { _Missing = Guard.NotNull(value); }
        }
    }
}
