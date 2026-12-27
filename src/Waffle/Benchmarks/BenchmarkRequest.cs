namespace Waffle.Benchmarks
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// What a benchmark run needs. Not thread safe.
    /// </summary>
    public sealed class BenchmarkRequest
    {
        private int? _Sample = null;
        private int? _Shots = null;
        private SamplingSettings _Sampling = new SamplingSettings();
        private int _Concurrency = 4;
        private int _MaxRetries = 4;
        private int _RetryBaseDelayMs = 1000;
        private int? _RequestsPerMinute = null;
        private long? _MaxTotalTokens = null;
        private int _StopAfterFailures = 10;

        /// <summary>
        /// The benchmark. Required.
        /// </summary>
        public BenchmarkDefinition? Benchmark { get; set; } = null;

        /// <summary>
        /// The model. Required. The caller disposes it.
        /// </summary>
        public ISubject? Subject { get; set; } = null;

        /// <summary>
        /// Folder with the downloaded files. Required, except for a benchmark whose only file the user supplies.
        /// </summary>
        public string? DataDirectory { get; set; } = null;

        /// <summary>
        /// File that the user supplies, for a benchmark that needs one.
        /// </summary>
        public string? DatasetFile { get; set; } = null;

        /// <summary>
        /// Number of items to draw, or null for the default of the benchmark.
        /// </summary>
        public int? Sample
        {
            get { return _Sample; }
            set { _Sample = Guard.Setting(value, 1, 1000000); }
        }

        /// <summary>
        /// Take every item instead of a sample.
        /// </summary>
        public bool All { get; set; } = false;

        /// <summary>
        /// Seed of the draw. Any value is valid.
        /// </summary>
        public int SampleSeed { get; set; } = 20260601;

        /// <summary>
        /// Worked examples before each question, or null for the default of the benchmark.
        /// </summary>
        public int? Shots
        {
            get { return _Shots; }
            set { _Shots = Guard.Setting(value, 0, 5); }
        }

        /// <summary>
        /// Sampling settings.
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = Guard.NotNull(value); }
        }

        /// <summary>
        /// Requests at the same time, 1 to 64.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.Setting(value, 1, 64); }
        }

        /// <summary>
        /// Retries after a passing error, 0 to 20.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Setting(value, 0, 20); }
        }

        /// <summary>
        /// First delay before a retry in milliseconds, 0 to 60000.
        /// </summary>
        public int RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Most requests per minute, or null.
        /// </summary>
        public int? RequestsPerMinute
        {
            get { return _RequestsPerMinute; }
            set { _RequestsPerMinute = Guard.Setting(value, 1, 1000000); }
        }

        /// <summary>
        /// Most tokens of the run, or null.
        /// </summary>
        public long? MaxTotalTokens
        {
            get { return _MaxTotalTokens; }
            set { _MaxTotalTokens = Guard.Setting(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// The run ends after this many failed items in a row, 0 for never.
        /// </summary>
        public int StopAfterFailures
        {
            get { return _StopAfterFailures; }
            set { _StopAfterFailures = Guard.Setting(value, 0, 1000000); }
        }

        /// <summary>
        /// File that keeps each reply, or null. A run with the same settings continues it.
        /// </summary>
        public string? JournalPath { get; set; } = null;

        /// <summary>
        /// Leave the address of the provider out of the result.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;
    }
}
