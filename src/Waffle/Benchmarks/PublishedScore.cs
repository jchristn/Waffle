namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A score that somebody published for a model, with everything needed to judge a comparison. Not thread safe.
    /// </summary>
    public sealed class PublishedScore
    {
        private string _Id = "score";
        private string _Benchmark = "";
        private string _Model = "";
        private List<string> _Names = new List<string>();
        private string _Metric = "accuracy";
        private double _Value = 0;
        private string _Source = "";
        private string _Place = "";
        private string _Prompt = "";
        private string _Precision = "";

        /// <summary>
        /// Short name.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Guard.NotBlank(value); }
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
        /// Model as the source names it.
        /// </summary>
        public string Model
        {
            get { return _Model; }
            set { _Model = Guard.NotNull(value); }
        }

        /// <summary>
        /// Names under which the model may be served.
        /// </summary>
        public List<string> Names
        {
            get { return _Names; }
            set { _Names = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Whether the maker of the model published it.
        /// </summary>
        public bool Official { get; set; } = false;

        /// <summary>
        /// Metric of Waffle that is compared.
        /// </summary>
        public string Metric
        {
            get { return _Metric; }
            set { _Metric = Guard.NotNull(value); }
        }

        /// <summary>
        /// Whether the source says which metric it is. If not, the metric is an assumption.
        /// </summary>
        public bool MetricStated { get; set; } = false;

        /// <summary>
        /// Published score from 0 to 1.
        /// </summary>
        public double Value
        {
            get { return _Value; }
            set { _Value = Guard.Fraction(value); }
        }

        /// <summary>
        /// Address of the source.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = Guard.NotNull(value); }
        }

        /// <summary>
        /// Where in the source.
        /// </summary>
        public string Place
        {
            get { return _Place; }
            set { _Place = Guard.NotNull(value); }
        }

        /// <summary>
        /// Prompt style and number of examples, as far as they are stated.
        /// </summary>
        public string Prompt
        {
            get { return _Prompt; }
            set { _Prompt = Guard.NotNull(value); }
        }

        /// <summary>
        /// Precision of the weights, as far as it is stated.
        /// </summary>
        public string Precision
        {
            get { return _Precision; }
            set { _Precision = Guard.NotNull(value); }
        }

        /// <summary>
        /// Reasoning effort the score was measured with, or null for a model without one.
        /// </summary>
        public string? ReasoningEffort { get; set; } = null;
    }
}
