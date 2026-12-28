namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A public benchmark that Waffle can run: where its data comes from and how it is scored. Not thread safe.
    /// </summary>
    public sealed class BenchmarkDefinition
    {
        private string _Id = "benchmark";
        private string _Title = "";
        private string _Homepage = "";
        private string _License = "";
        private string _LicenseUrl = "";
        private string _Citation = "";
        private string _Prompting = "";
        private string _PrimaryMetric = "";
        private int _Items = 0;
        private int? _DefaultSample = null;
        private int _DefaultShots = 0;
        private List<BenchmarkFile> _Files = new List<BenchmarkFile>();

        /// <summary>
        /// Short name, which also selects the prompts and the scoring.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotBlank(value); }
        }

        /// <summary>
        /// Name for people.
        /// </summary>
        public string Title
        {
            get { return _Title; }
            set { _Title = Guard.NotNull(value); }
        }

        /// <summary>
        /// Official source.
        /// </summary>
        public string Homepage
        {
            get { return _Homepage; }
            set { _Homepage = Guard.NotNull(value); }
        }

        /// <summary>
        /// License of the data.
        /// </summary>
        public string License
        {
            get { return _License; }
            set { _License = Guard.NotNull(value); }
        }

        /// <summary>
        /// Page of the source that states the license.
        /// </summary>
        public string LicenseUrl
        {
            get { return _LicenseUrl; }
            set { _LicenseUrl = Guard.NotNull(value); }
        }

        /// <summary>
        /// How to cite the benchmark.
        /// </summary>
        public string Citation
        {
            get { return _Citation; }
            set { _Citation = Guard.NotNull(value); }
        }

        /// <summary>
        /// Prompt style, with its origin.
        /// </summary>
        public string Prompting
        {
            get { return _Prompting; }
            set { _Prompting = Guard.NotNull(value); }
        }

        /// <summary>
        /// The metric that comparisons use unless a published score names another.
        /// </summary>
        public string PrimaryMetric
        {
            get { return _PrimaryMetric; }
            set { _PrimaryMetric = Guard.NotNull(value); }
        }

        /// <summary>
        /// Number of items in the whole benchmark.
        /// </summary>
        public int Items
        {
            get { return _Items; }
            set { _Items = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Items that a run takes unless told otherwise, or null for all.
        /// </summary>
        public int? DefaultSample
        {
            get { return _DefaultSample; }
            set { _DefaultSample = Guard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// Worked examples before each question unless told otherwise.
        /// </summary>
        public int DefaultShots
        {
            get { return _DefaultShots; }
            set { _DefaultShots = Guard.Setting(value, 0, 5); }
        }

        /// <summary>
        /// Whether the source forbids showing the questions. Their text, and replies to them, are then never stored or printed.
        /// </summary>
        public bool Confidential { get; set; } = false;

        /// <summary>
        /// Whether the model gets tools and is scored by its calls.
        /// </summary>
        public bool UsesTools { get; set; } = false;

        /// <summary>
        /// Files the benchmark needs.
        /// </summary>
        public List<BenchmarkFile> Files
        {
            get { return _Files; }
            set { _Files = Guard.NoNulls(value); }
        }
    }
}
