namespace Waffle.Benchmarks
{
    using System;

    /// <summary>
    /// A rank correlation with its intervals.
    /// </summary>
    public sealed class AgreementCorrelation
    {
        private double? _Value = null;
        private double? _TestsLow = null;
        private double? _TestsHigh = null;
        private double? _ModelsLow = null;
        private double? _ModelsHigh = null;
        private double? _PValue = null;

        /// <summary>
        /// Correlation from -1 to 1, or null when one side ranks all models alike.
        /// </summary>
        public double? Value
        {
            get { return _Value; }
            set { _Value = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Lower end of the 95% interval when the tests are drawn again and the models stay.
        /// </summary>
        public double? TestsLow
        {
            get { return _TestsLow; }
            set { _TestsLow = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Upper end of that interval.
        /// </summary>
        public double? TestsHigh
        {
            get { return _TestsHigh; }
            set { _TestsHigh = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Lower end of the 95% interval when the models are drawn again too.
        /// </summary>
        public double? ModelsLow
        {
            get { return _ModelsLow; }
            set { _ModelsLow = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Upper end of that interval.
        /// </summary>
        public double? ModelsHigh
        {
            get { return _ModelsHigh; }
            set { _ModelsHigh = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }

        /// <summary>
        /// Share of all orders of the models with a correlation at least as strong, or null when it was not computed.
        /// </summary>
        public double? PValue
        {
            get { return _PValue; }
            set { _PValue = value == null || Double.IsFinite(value.Value) ? value : throw new ArgumentOutOfRangeException(nameof(value)); }
        }
    }
}
