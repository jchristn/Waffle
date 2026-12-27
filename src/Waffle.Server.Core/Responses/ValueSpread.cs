namespace Waffle.Server.Core.Responses
{
    /// <summary>
    /// How a measurement is spread over the trials of a model.
    /// </summary>
    public class ValueSpread
    {
        private int _Count = 0;
        private double _Mean = 0;
        private double _Minimum = 0;
        private double? _P05 = null;
        private double _P25 = 0;
        private double _Median = 0;
        private double _P75 = 0;
        private double? _P95 = null;
        private double _Maximum = 0;

        /// <summary>
        /// Trials with the measurement. Below zero counts as zero. Default 0.
        /// </summary>
        public int Count
        {
            get { return _Count; }
            set { _Count = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Mean. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double Mean
        {
            get { return _Mean; }
            set { _Mean = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Smallest value. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double Minimum
        {
            get { return _Minimum; }
            set { _Minimum = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 5th percentile, or null below 20 trials. Minimum 0. Default null.
        /// </summary>
        public double? P05
        {
            get { return _P05; }
            set { _P05 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 25th percentile. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double P25
        {
            get { return _P25; }
            set { _P25 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double Median
        {
            get { return _Median; }
            set { _Median = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 75th percentile. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double P75
        {
            get { return _P75; }
            set { _P75 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// 95th percentile, or null below 20 trials. Minimum 0. Default null.
        /// </summary>
        public double? P95
        {
            get { return _P95; }
            set { _P95 = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Largest value. Minimum 0, values that are not finite count as 0. Default 0.
        /// </summary>
        public double Maximum
        {
            get { return _Maximum; }
            set { _Maximum = Require.AtLeastZero(value); }
        }
    }
}
