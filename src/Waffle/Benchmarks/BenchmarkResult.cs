namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of a benchmark run. It is separate from evaluation reports and never changes a score of Waffle. Not thread safe.
    /// </summary>
    public sealed class BenchmarkResult
    {
        private string _SchemaVersion = "1.0";
        private string _Benchmark = "";
        private List<BenchmarkFile> _Files = new List<BenchmarkFile>();
        private string _Model = "";
        private BenchmarkSettings _Settings = new BenchmarkSettings();
        private string? _WeightsDigest = null;
        private int? _ContextTokens = null;
        private int _Planned = 0;
        private int _Answered = 0;
        private int _Errors = 0;
        private int _LeftOut = 0;
        private int _Repeated = 0;
        private int _Truncated = 0;
        private int _Empty = 0;
        private int _NotExtracted = 0;
        private List<BenchmarkMetric> _Metrics = new List<BenchmarkMetric>();
        private List<BenchmarkItemResult> _Items = new List<BenchmarkItemResult>();

        /// <summary>
        /// Version of this format.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = Guard.NotNull(value); }
        }

        /// <summary>
        /// Name of the benchmark.
        /// </summary>
        public string Benchmark
        {
            get { return _Benchmark; }
            set { _Benchmark = Guard.NotNull(value); }
        }

        /// <summary>
        /// The files that were used.
        /// </summary>
        public List<BenchmarkFile> Files
        {
            get { return _Files; }
            set { _Files = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Model as it was asked for.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = Guard.NotNull(value); }
        }

        /// <summary>
        /// Model that answered, as the provider names it.
        /// </summary>
        public string? ServedModel { get; set; } = null;

        /// <summary>
        /// Provider.
        /// </summary>
        public string? Provider { get; set; } = null;

        /// <summary>
        /// Address of the provider, or null when it is hidden.
        /// </summary>
        public string? Endpoint { get; set; } = null;

        /// <summary>
        /// Settings.
        /// </summary>
        public BenchmarkSettings Settings
        {
            get { return _Settings; }
            set { _Settings = Guard.NotNull(value); }
        }

        /// <summary>
        /// Start in UTC. Any value is valid.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End in UTC. Any value is valid.
        /// </summary>
        public DateTime EndedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Whether every item that fits the context window has a reply.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why the run ended early, or null.
        /// </summary>
        public string? StopReason { get; set; } = null;

        /// <summary>
        /// SHA-256 of the file with the weights, when the server says it. Two results belong to the same model when it is the same.
        /// </summary>
        public string? WeightsDigest
        {
            get { return _WeightsDigest; }
            set { _WeightsDigest = value == null ? null : Guard.NotBlank(value); }
        }

        /// <summary>
        /// Quantization of the weights, or null when unknown.
        /// </summary>
        public string? Quantization { get; set; } = null;

        /// <summary>
        /// Context window that the server gave the model, in tokens, or null when unknown.
        /// </summary>
        public int? ContextTokens
        {
            get { return _ContextTokens; }
            set { _ContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items of the run.
        /// </summary>
        public int Planned
        {
            get { return _Planned; }
            set { _Planned = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items with a reply.
        /// </summary>
        public int Answered
        {
            get { return _Answered; }
            set { _Answered = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items whose request failed.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items that were left out because their prompt did not fit the context window. A result with such items is not compared with others.
        /// </summary>
        public int LeftOut
        {
            get { return _LeftOut; }
            set { _LeftOut = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items with a reply whose request had failed in an earlier attempt of the same run, and was sent again when the run continued.
        /// </summary>
        public int Repeated
        {
            get { return _Repeated; }
            set { _Repeated = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Replies that were cut off.
        /// </summary>
        public int Truncated
        {
            get { return _Truncated; }
            set { _Truncated = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Replies without text.
        /// </summary>
        public int Empty
        {
            get { return _Empty; }
            set { _Empty = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Replies in which no answer was found. They count as wrong.
        /// </summary>
        public int NotExtracted
        {
            get { return _NotExtracted; }
            set { _NotExtracted = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Scores, the primary one first.
        /// </summary>
        public List<BenchmarkMetric> Metrics
        {
            get { return _Metrics; }
            set { _Metrics = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Every item, in the order of the data set.
        /// </summary>
        public List<BenchmarkItemResult> Items
        {
            get { return _Items; }
            set { _Items = Guard.NoNulls(value); }
        }
    }
}
