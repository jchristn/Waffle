namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// One score of a benchmark with its 95% interval. Not thread safe.
    /// </summary>
    public sealed class BenchmarkMetric
    {
        private string _Name = "";
        private string _Description = "";
        private int? _Correct = null;
        private int _Total = 0;
        private double _Accuracy = 0;
        private double? _Low = null;
        private double? _High = null;

        /// <summary>
        /// Name, for example promptStrict.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = Guard.NotNull(value); }
        }

        /// <summary>
        /// What it counts.
        /// </summary>
        public string Description
        {
            get { return _Description; }
            set { _Description = Guard.NotNull(value); }
        }

        /// <summary>
        /// Solved units, or null when the metric is a mean of other scores.
        /// </summary>
        public int? Correct
        {
            get { return _Correct; }
            set { _Correct = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Units: items, or instructions.
        /// </summary>
        public int Total
        {
            get { return _Total; }
            set { _Total = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Score from 0 to 1.
        /// </summary>
        public double Accuracy
        {
            get { return _Accuracy; }
            set { _Accuracy = Guard.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the 95% Wilson interval.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the 95% Wilson interval.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }
    }
}
