namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using Waffle.Subjects;

    /// <summary>
    /// One attempt of a performance request. Failed attempts and warm-up attempts are kept as well; Succeeded and Warmup tell
    /// them apart. Offsets are milliseconds from a monotonic clock. A null value has a reason in Missing.
    /// </summary>
    public class PerformanceSample
    {
        private string _Probe = "";
        private string _Workload = "";
        private int _Client = 0;
        private int _Iteration = 0;
        private int _Attempt = 1;
        private int _TargetInputTokens = 0;
        private int _Concurrency = 0;
        private double _WaitMs = 0;
        private double _StartOffsetMs = 0;
        private double _EndOffsetMs = 0;
        private double? _HeadersMs = null;
        private double? _FirstByteMs = null;
        private double? _FirstOutputMs = null;
        private double? _LastOutputMs = null;
        private double? _TotalMs = null;
        private long? _InputTokens = null;
        private TokenCountSourceEnum? _InputTokensSource = null;
        private long? _CachedInputTokens = null;
        private long? _OutputTokens = null;
        private TokenCountSourceEnum? _OutputTokensSource = null;
        private long? _ReasoningTokens = null;
        private double? _OutputTokensPerSecond = null;
        private double? _EndToEndTokensPerSecond = null;
        private SubjectFailureEnum? _Failure = null;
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
        /// Workload name.
        /// Not null.
        /// </summary>
        public string Workload
        {
            get { return _Workload; }
            set { _Workload = Guard.NotNull(value); }
        }

        /// <summary>
        /// Whether this was a warm-up. Warm-up samples are left out of the statistics.
        /// </summary>
        public bool Warmup { get; set; } = false;

        /// <summary>
        /// Client that sent it, from 0. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Client
        {
            get { return _Client; }
            set { _Client = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Iteration of the client within the warm-up or the measurement, from 0. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Iteration
        {
            get { return _Iteration; }
            set { _Iteration = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempt within the iteration, from 1. Minimum 1; a lower number becomes 1.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = Math.Max(value, 1); }
        }

        /// <summary>
        /// Whether a complete response arrived.
        /// </summary>
        public bool Succeeded { get; set; } = false;

        /// <summary>
        /// Whether another attempt followed this failure.
        /// </summary>
        public bool Retried { get; set; } = false;

        /// <summary>
        /// Input tokens aimed for. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int TargetInputTokens
        {
            get { return _TargetInputTokens; }
            set { _TargetInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Simultaneous clients of the workload. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Wait for the rate limit and the shared limiter before the request was sent. It is not part of any other time. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double WaitMs
        {
            get { return _WaitMs; }
            set { _WaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// When the request was sent, after the start of the measurement. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// When the request ended, after the start of the measurement. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double EndOffsetMs
        {
            get { return _EndOffsetMs; }
            set { _EndOffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the response headers. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? HeadersMs
        {
            get { return _HeadersMs; }
            set { _HeadersMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first byte of the body. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? FirstByteMs
        {
            get { return _FirstByteMs; }
            set { _FirstByteMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first output of a stream, reasoning included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the last output of a stream. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? LastOutputMs
        {
            get { return _LastOutputMs; }
            set { _LastOutputMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the end of the response, or to the failure. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens, cached ones included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Where InputTokens came from, or null.
        /// </summary>
        public TokenCountSourceEnum? InputTokensSource
        {
            get { return _InputTokensSource; }
            set { _InputTokensSource = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Input tokens read from a prompt cache, as reported. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long? CachedInputTokens
        {
            get { return _CachedInputTokens; }
            set { _CachedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens, reasoning included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Where OutputTokens came from, or null. The rates rest on the same count.
        /// </summary>
        public TokenCountSourceEnum? OutputTokensSource
        {
            get { return _OutputTokensSource; }
            set { _OutputTokensSource = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Output tokens spent on reasoning, as reported. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens after the first one, divided by the time from first to last output. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens divided by the total time. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? EndToEndTokensPerSecond
        {
            get { return _EndToEndTokensPerSecond; }
            set { _EndToEndTokensPerSecond = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Finish reason reported by the endpoint, or null.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// Why the attempt failed, or null.
        /// </summary>
        public SubjectFailureEnum? Failure
        {
            get { return _Failure; }
            set { _Failure = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Error message without secrets, or null.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Everything the subject measured about the HTTP attempt, or null when it does not measure.
        /// </summary>
        public SubjectExchange? Exchange { get; set; }

        /// <summary>
        /// Reason for each null measurement, by property name in camel case.
        /// Not null.
        /// </summary>
        public Dictionary<string, string> Missing
        {
            get { return _Missing; }
            set { _Missing = Guard.NotNull(value); }
        }
    }
}
