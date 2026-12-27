namespace Waffle.Benchmarks
{
    using System;
    using Waffle.Subjects;

    /// <summary>
    /// The settings of a benchmark run, as they are kept in its result. Not thread safe.
    /// </summary>
    public sealed class BenchmarkSettings
    {
        private int? _Sample = null;
        private int _Shots = 0;
        private SamplingSettings _Sampling = new SamplingSettings();
        private int _Concurrency = 1;
        private int _MaxRetries = 4;

        /// <summary>
        /// Number of items drawn, or null for all.
        /// </summary>
        public int? Sample
        {
            get { return _Sample; }
            set { _Sample = Guard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Seed of the draw, or null. Any value is valid.
        /// </summary>
        public int? SampleSeed { get; set; } = null;

        /// <summary>
        /// Worked examples before each question.
        /// </summary>
        public int Shots
        {
            get { return _Shots; }
            set { _Shots = Guard.Setting(value, 0, 5); }
        }

        /// <summary>
        /// Sampling settings that were sent.
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = Guard.NotNull(value); }
        }

        /// <summary>
        /// Requests at the same time.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.Setting(value, 1, 64); }
        }

        /// <summary>
        /// Retries of a request.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Setting(value, 0, 20); }
        }
    }
}
