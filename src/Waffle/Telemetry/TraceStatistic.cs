namespace Waffle.Telemetry
{
    using System;

    /// <summary>
    /// How a measurement is spread.
    /// </summary>
    public class TraceStatistic
    {
        private long _Count = 0;
        private double _Median = 0;
        private double _P95 = 0;
        private double _Max = 0;
        private double _Sum = 0;

        /// <summary>
        /// Values. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public long Count
        {
            get { return _Count; }
            set { _Count = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Median. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double Median
        {
            get { return _Median; }
            set { _Median = Double.IsFinite(value) && value > 0 ? value : 0; }
        }

        /// <summary>
        /// 95th percentile. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double P95
        {
            get { return _P95; }
            set { _P95 = Double.IsFinite(value) && value > 0 ? value : 0; }
        }

        /// <summary>
        /// Largest value. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double Max
        {
            get { return _Max; }
            set { _Max = Double.IsFinite(value) && value > 0 ? value : 0; }
        }

        /// <summary>
        /// All values together. Default 0, minimum 0; lower values and values that are not a number become 0.
        /// </summary>
        public double Sum
        {
            get { return _Sum; }
            set { _Sum = Double.IsFinite(value) && value > 0 ? value : 0; }
        }
    }
}
