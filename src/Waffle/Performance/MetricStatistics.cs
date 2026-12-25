namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Statistics of one measured value. A value that cannot be given is null, and Missing says why.
    /// </summary>
    public class MetricStatistics
    {
        private string _Unit = "";
        private int _Count = 0;
        private double? _Minimum = null;
        private double? _Median = null;
        private double? _Mean = null;
        private double? _Maximum = null;
        private double? _StandardDeviation = null;
        private double? _P95 = null;
        private double? _P99 = null;
        private Dictionary<string, string> _Missing = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Unit: ms, tokens or tokens/s.
        /// Not null.
        /// </summary>
        public string Unit
        {
            get { return _Unit; }
            set { _Unit = Guard.NotNull(value); }
        }

        /// <summary>
        /// Samples that have the value. Minimum 0; a lower number becomes 0.
        /// </summary>
        public int Count
        {
            get { return _Count; }
            set { _Count = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Smallest value, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? Minimum
        {
            get { return _Minimum; }
            set { _Minimum = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median, or null. The mean of the two middle values for an even count. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? Median
        {
            get { return _Median; }
            set { _Median = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? Mean
        {
            get { return _Mean; }
            set { _Mean = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Largest value, or null. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? Maximum
        {
            get { return _Maximum; }
            set { _Maximum = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Sample standard deviation (n - 1), or null below two samples. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? StandardDeviation
        {
            get { return _StandardDeviation; }
            set { _StandardDeviation = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile by nearest rank, or null below 20 samples. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? P95
        {
            get { return _P95; }
            set { _P95 = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// 99th percentile by nearest rank, or null below 100 samples. Minimum 0; a lower number becomes 0.
        /// </summary>
        public double? P99
        {
            get { return _P99; }
            set { _P99 = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether any sample rests on an estimated token count.
        /// </summary>
        public bool Estimated { get; set; } = false;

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
