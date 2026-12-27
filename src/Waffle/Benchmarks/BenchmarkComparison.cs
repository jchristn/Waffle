namespace Waffle.Benchmarks
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A measured score beside a published one. Not thread safe.
    /// </summary>
    public sealed class BenchmarkComparison
    {
        private PublishedScore _Published = new PublishedScore();
        private double? _Measured = null;
        private double? _Low = null;
        private double? _High = null;
        private BenchmarkAgreementEnum _Agreement = BenchmarkAgreementEnum.NotComparable;
        private List<string> _Notes = new List<string>();

        /// <summary>
        /// The published score.
        /// </summary>
        public PublishedScore Published
        {
            get { return _Published; }
            set { _Published = Guard.NotNull(value); }
        }

        /// <summary>
        /// Measured score, or null when the result has no such metric.
        /// </summary>
        public double? Measured
        {
            get { return _Measured; }
            set { _Measured = Guard.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the measured interval, before it is widened.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound of the measured interval, before it is widened.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }

        /// <summary>
        /// Whether the scores agree.
        /// </summary>
        public BenchmarkAgreementEnum Agreement
        {
            get { return _Agreement; }
            set { _Agreement = Guard.Defined(value); }
        }

        /// <summary>
        /// Differences that can matter, and why scores cannot be compared.
        /// </summary>
        public List<string> Notes
        {
            get { return _Notes; }
            set { _Notes = Guard.NoNulls(value); }
        }
    }
}
